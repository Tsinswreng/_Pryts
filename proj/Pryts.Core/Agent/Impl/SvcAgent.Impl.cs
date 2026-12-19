namespace Pryts.Core.Agent;

using System.Threading.Channels;
using Pryts.Core.Infra.Json;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 SvcAgent 的函數實現，聲明見 SvcAgent.cs。

public partial class SvcAgent {

	public partial SvcAgent(
		ISessionStore Store,
		IPromptBuilder PromptBuilder,
		ICompactor Compactor,
		ILLM Llm,
		IToolRegistry Tools,
		ISvcPerm Perm,
		IAgentCfgSrc Cfg,
		IModelCapSrc? ModelCaps = null
	) {
		this.Store = Store;
		this.PromptBuilder = PromptBuilder;
		this.Compactor = Compactor;
		this.Llm = Llm;
		this.Tools = Tools;
		this.Perm = Perm;
		this.Cfg = Cfg;
		this.ModelCaps = ModelCaps;
		// 默認裝上真的生成器；這是「默認行為」，測試要改用固定值時再換掉它。
		this.TitleGen = new SvcTitleGen(Store, Llm, Cfg);
		// 會話建立時快照子智能體模型策略（dsh 語義）：設定頁之後的修改只影響新會話。
		if (Cfg is ISubagentModelPolicySrc PolicySrc) {
			this.SessCreatedHook = async (Meta, HookCt) => {
				try {
					await SubagentModelPolicyResolver.ResolveAsync(Store, Meta.Id, PolicySrc, HookCt);
				}
				catch (OperationCanceledException) {
					throw;
				}
				catch (Exception Ex) {
					// 策略快照失敗不該讓建立會話失敗；首次派子時解析器仍會補記。
					AppLog.Warn($"會話 '{Meta.Id}' 記錄子智能體模型策略失敗：{Ex.Message}");
				}
			};
		}
		// 三步門面綁定本引擎的存儲與 Hub; 之後引擎、工具門面、旁路通知全走它。
		this.Broadcaster = new SessEvBroadcaster { Store = Store, Hub = Hub };
		this.Rewriter = new SessRewriter(Store);
		this.DeclCache = new ToolDeclCache(Tools);
	}

	public partial async Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		var Meta = new SessMeta {
			// Cwd 給 null 時用進程的當前目錄：這是引擎唯一碰「進程狀態」的地方，
			// 因為會話建立時還沒有任何宿主上下文可問。
			Cwd = str.IsNullOrWhiteSpace(Cwd) ? Environment.CurrentDirectory : Path.GetFullPath(Cwd),
			Model = str.IsNullOrWhiteSpace(Model) ? null : Model,
			Title = "",
		};
		// id 與時間戳由存儲層補；標題留空，等第一條用戶訊息或界面再決定。
		var Created = await Store.Create(Meta, Ct);
		// 建立完成後跑策略快照等會話級 hook。
		await RunSessCreatedHook(Created, Ct);
		return Created;
	}

	public partial async Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct) {
		// 種子裏缺的欄位按 CreateSess 的規則補; 有 ParentId／預生成 id 時原樣採用
		// ——子智能體的名額預留需要先佔 id 再建會話（見 SubagentTool）。
		Seed.Cwd = str.IsNullOrWhiteSpace(Seed.Cwd) ? Environment.CurrentDirectory : Path.GetFullPath(Seed.Cwd);
		Seed.Model = str.IsNullOrWhiteSpace(Seed.Model) ? null : Seed.Model;
		var Created = await Store.Create(Seed, Ct);
		// 子會話也走同一 hook：沿 ParentId 鏈會找到父會話已記的策略，不重複記。
		await RunSessCreatedHook(Created, Ct);
		return Created;
	}

	private partial async Task RunSessCreatedHook(SessMeta Meta, CT Ct) {
		var Hook = SessCreatedHook;
		if (Hook is null) {
			return;
		}
		await Hook(Meta, Ct);
	}

	public partial async Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		// 1: 前置校驗（鍵化的錯誤; 不寫進會話日誌）＋圖片能力檢查。
		var Meta = await CheckPromptReq(Req, Ct);
		var SessId = Req.SessId;

		// 2: 佔位。TryAdd 是原子的，兩個並發 Prompt 只會有一個成功。
		var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		if (!_Running.TryAdd(SessId, Cts)) {
			Cts.Dispose();
			throw AgentErr.State(KeysErr.Agent.TurnBusy__, AgentMsgs.TurnBusy, SessId);
		}
		// 完成信號與佔位同時建立: 等它的人才不會看到「佔位了但沒有信號」的縫隙。
		_TurnDone[SessId] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		// 3: 跑一輪。收尾（TurnEnd／補齊／信號）在 RunTurn 的 finally 裏。
		var Consumed = new List<MsgQueueItem>();
		var StopReason = await RunTurn(SessId, Meta, Req, Sink, Consumed, Cts.Token);

		// 4: 首輪正常結束後補一次標題（不等待; 失敗只留警告）。
		if (StopReason == SvcStopReason.EndTurn && TitleGen is not null) {
			LaunchTitleGen(SessId);
		}
		return StopReason;
	}

	public partial async Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct) {
		// 1: 校驗與 Prompt 同一套（含圖片能力）。
		var Meta = await CheckPromptReq(Req, Ct);
		var SessId = Req.SessId;

		// 2: 空閒→成爲驅動者: 先跑本體那一輪, 再認領佇列裏的 NextTurn 項。
		var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		if (_Running.TryAdd(SessId, Cts)) {
			_TurnDone[SessId] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var Seed = new MsgQueueItem { Req = Req };
			// 本體訊息的完成信號掛在「消費它的那一輪」（即下面這一輪）上。
			var Consumed = new List<MsgQueueItem> { Seed };
			var First = await RunTurn(SessId, Meta, Req, Sink, Consumed, Cts.Token);
			// 驅動後續輪（每輪各自佔位）; 非自然結束時驅動循環會把剩餘項收尾。
			await DriveQueue(SessId, Meta, First, Sink, Ct);
			// 契約: 回「消費本訊息的那一輪」的停止原因, 後續輪的結果屬於各自的 Send 呼叫端。
			return First;
		}

		// 3: 忙→按時機排隊, 等消費它的那一輪完成自己的信號。
		Cts.Dispose();
		var Item = new MsgQueueItem { Req = Req, Sink = Sink };
		QueueOf(SessId).Enqueue(Item, Slot);
		return await Item.Done.Task;
	}

	public partial async Task SetCwd(str SessId, str NewCwd, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptySessId__, AgentMsgs.EmptySessId, SessId ?? "");
		}
		if (str.IsNullOrWhiteSpace(NewCwd)) {
			throw AgentErr.Arg(KeysErr.Common.ArgErr__, Todo.I18n("新的工作目錄不能為空。"), nameof(NewCwd));
		}
		// 1: 解析該會話自己的工作目錄（審查架-3／功-6）: 工作目錄層配置按本會話 Cwd 解析,
		//    不再依賴全域「最後一次切換」的狀態，並行會話互不影響。
		var Meta = await Store.Get(SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, SessId);
		// 2: 路徑規則與工作區服務、/cwd 共用 CwdPath：相對路徑以會話當前 Cwd 為基準，
		//    並要求目錄真的存在（審查功-4）——不存在的目錄不入中繼資料，避免之後工具全失敗。
		if (!CwdPath.TryResolveDir(NewCwd, Meta.Cwd, out var Full, out var PathErr)) {
			AppLog.Warn($"會話 '{SessId}' 切換工作目錄被拒：{NewCwd}（當前 {Meta.Cwd}）→ {PathErr}");
			throw AgentErr.Arg(KeysErr.Common.ArgErr__, PathErr ?? Todo.I18n("工作目錄無效。"), nameof(NewCwd));
		}
		// 同值不記事件: 日誌裏的「變更」必須是真的變更, 免得切換按鈕連點把日誌灌滿。
		if (CwdPath.SameDir(Meta.Cwd, Full)) {
			return;
		}
		var OldCwd = Meta.Cwd;
		// 3: 中繼資料先落地——之後任何新輪（含正在跑的下一步）讀到的都是新目錄。
		Meta.Cwd = Full;
		await Store.UpdateMeta(Meta, Ct);
		// 4: 事件只記事實（攜帶新 Cwd）, 廣播照三步門面走。
		await EmitEv(SessId, SessEvMk.CfgChangeEv(null, null, Full), null, Ct);
		// 5: 調試留痕（審查調-2）: 會話 id、舊目錄與新目錄都記進日誌。
		AppLog.Info($"會話 '{SessId}' 工作目錄已切換：'{OldCwd}' → '{Full}'");
	}

	public partial async Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptySessId__, AgentMsgs.EmptySessId, SessId);
		}
		_ = await Store.Get(SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, SessId);

		// 單遍掃描: 記住最後一條 UserMsg 與「它之前那條事件」的 id。
		SessEv? LastUser = null;
		str? PrevId = null;
		str? Before = null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			if (Ev.Type == ESessEvType.UserMsg) {
				LastUser = Ev;
				PrevId = Before;
			}
			Before = Ev.Id;
		}
		if (LastUser is null) {
			return null;
		}
		return new LastUserMsgLoc { UserEv = LastUser, PrevEvId = PrevId };
	}

	public partial bool IsTurnRunning(str SessId) {
		// 記憶體登記直答（審查效-5）: 配額與列表類查詢不再反推日誌。
		return _Running.ContainsKey(SessId);
	}

	public partial void Cancel(str SessId) {
		// 沒有進行中的輪就是空操作：界面可能連按兩下停止，不該因此報錯。
		if (_Running.TryGetValue(SessId, out var Cts)) {
			try {
				Cts.Cancel();
			}
			catch (ObjectDisposedException) {
				// 這一輪剛好在收尾：取消源已釋放，等於沒有可取消的輪次。
			}
		}
	}

	public partial async Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		// 1: 來源會話必須存在。不存在就是呼叫方給錯 id，直接拋。
		var Src = await Store.Get(SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, SessId);

		// 2: 讀出前綴。FromEvId 為 null 表示全部；否則讀到該事件（含）為止。
		//    SessMeta 事件不複製：新會話的 Create 會寫一份屬於它自己的中繼資料。
		var Prefix = new List<SessEv>();
		var Found = FromEvId is null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Ct.ThrowIfCancellationRequested();
			if (Ev.Type != ESessEvType.SessMeta) {
				Prefix.Add(Ev);
			}
			if (FromEvId is not null && Ev.Id == FromEvId) {
				Found = true;
				break;
			}
		}
		if (!Found) {
			throw AgentErr.Arg(KeysErr.Agent.EvNotFound__, AgentMsgs.EvNotFound, FromEvId ?? "");
		}

		// 3: 建新會話。ParentId 指向來源，故任何時候都看得出它是從哪裡長出來的。
		var NewMeta = await Store.Create(new SessMeta {
			Cwd = Src.Cwd,
			Model = Src.Model,
			Title = Src.Title,
			ParentId = SessId,
		}, Ct);

		// 4: 批量複製（審查效-4）。
		//    *事件 id 與時間戳原樣保留*：id 是穩定標識（日誌、界面、ACP 都可能引用它），
		//    重編號會讓「引用某事件」全部失效；時間戳保留才能看出這些事實原本發生在何時。
		//    *為何分批*: 帶附件的事件要先複製附件檔（讀源寫目標, 無法批量）,
		//    故以它們爲界把其餘事件攢成盡量大的批次走 AppendBatch——一次開檔逐行寫。
		//    *失敗時不刪新會話*：存儲沒有刪除方法；半成品會出現在列表裏，
		//    但它有自己的 id、ParentId 與日誌，看得出來是哪次分叉失敗留下的。
		var Batch = new List<SessEv>();
		foreach (var Ev in Prefix) {
			Ct.ThrowIfCancellationRequested();
			var Copy = CloneEv(Ev);

			// 附件要一併複製：事件只記引用，引用指向來源會話的檔案；
			// 換機器或清理來源之後，新會話的歷史就會讀不到圖。
			if (Ev.Attachments is { Count: > 0 }) {
				if (Batch.Count > 0) {
					await Store.AppendBatch(NewMeta.Id, Batch, Ct);
					Batch = [];
				}
				var Imgs = new List<ImgIn>(Ev.Attachments.Count);
				foreach (var Ref in Ev.Attachments) {
					Imgs.Add(await Store.ReadAttachment(SessId, Ref, Ct));
				}
				Copy.Attachments = await Store.AppendAttachments(NewMeta.Id, Imgs, Ct);
				await Store.Append(NewMeta.Id, Copy, Ct);
			}
			else {
				Batch.Add(Copy);
			}
		}
		if (Batch.Count > 0) {
			await Store.AppendBatch(NewMeta.Id, Batch, Ct);
		}
		return NewMeta;
	}

	public partial async Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptySessId__, AgentMsgs.EmptySessId, SessId);
		}
		if (str.IsNullOrWhiteSpace(BeforeEvId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptyEvId__, AgentMsgs.EmptyEvId, BeforeEvId);
		}
		_ = await Store.Get(SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, SessId);
		// 先等在跑的輪收尾（引擎的重入控制）, 再交給改寫器（審查三性-1 的職責分工）。
		await CancelAndWaitIdle(SessId, Ct);
		await Rewriter.TruncateBefore(SessId, BeforeEvId, Ct);
		// 系統提示的去重鍵是相對於舊日誌的; 歷史變了, 下一次要重新記一條。
		_LastSysPromptKey.TryRemove(SessId, out _);
	}

	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		return RemoveTurnImpl(SessId, TurnStartEvId, Ct);
	}

	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		// 與 DeleteTurn 同一實現; 兩個名字是給呼叫端表達意圖用的（見接口 Doc）。
		return RemoveTurnImpl(SessId, TurnStartId, Ct);
	}

	async Task RemoveTurnImpl(str SessId, str TurnStartEvId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptySessId__, AgentMsgs.EmptySessId, SessId);
		}
		if (str.IsNullOrWhiteSpace(TurnStartEvId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptyEvId__, AgentMsgs.EmptyEvId, TurnStartEvId);
		}
		_ = await Store.Get(SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, SessId);
		await CancelAndWaitIdle(SessId, Ct);
		await Rewriter.RemoveTurn(SessId, TurnStartEvId, Ct);
		_LastSysPromptKey.TryRemove(SessId, out _);
	}

	private partial async Task<str> RunTurn(
		str SessId, SessMeta Meta, PromptReq Req, IAgentEvSink? Sink,
		IList<MsgQueueItem> Consumed, CT Ct
	) {
		var Step = new TurnStepState();
		var StopReason = SvcStopReason.EndTurn;
		// 本會話的有效配置（含工作目錄層白名單覆蓋）—每輪取一次快照。
		var CfgNow = Cfg.CurFor(SessId, Meta.Cwd);
		var MaxSteps = CfgNow.MaxSteps;

		try {
			await EmitEv(SessId, SessEvMk.TurnStart(), Sink, Ct);

			// 1: 開步前壓縮。Compact 事件一旦追加，投影就以摘要為起點，
			//    故本輪的用戶訊息要排在它之後才不會被摘要吞掉。
			//    壓縮是優化而不是前置條件：它自己失敗時記一條警告繼續走，
			//    不能因為「摘要生成不出來」就讓整輪開不起來；取消例外照樣往外拋。
			try {
				// 事件版契約（審查擴-1）: 壓縮器回傳剛追加的事件, 引擎免全量回讀（審查效-6）。
				var CompactEv = await Compactor.MaybeCompactEv(SessId, Ct);
				if (CompactEv is not null) {
					await Broadcaster.Announce(SessId, CompactEv, Sink, Ct);
				}
			}
			catch (OperationCanceledException) {
				throw;
			}
			catch (Exception Ex) {
				AppLog.Warn($"會話 '{SessId}' 的上下文壓縮失敗，本輪繼續：{Ex.Message}");
			}

			// 2: 用戶訊息（附件先落盤, 事件只記引用）, 然後把開輪前就排隊的 NextStep 項一併送進來。
			await AppendUserMsg(SessId, Req, Sink, Ct);
			await FlushNextStepMsgs(SessId, Meta, Sink, Consumed, Ct);

			// 3: 主循環。每一步重組提示：時間會變、歷史剛長了一截、配置可能被改。
			var Steps = 0;
			while (true) {
				if (Steps >= MaxSteps) {
					StopReason = SvcStopReason.MaxSteps;
					break;
				}
				Steps++;
				Step.Reset();
				Step.Model = ModelResolve.Resolve(Req.Model, Meta, Cfg);
				var ReqLlm = await MkLlmReq(SessId, Meta, Step.Model, Ct);

				var Acc = await StreamStep(SessId, ReqLlm, Step, Sink, CfgNow, Ct);
				await CommitAssistant(SessId, Acc, Step.Model, Sink, Ct);

				var Calls = Acc.Calls();
				if (Calls.Count == 0) {
					// 沒有工具調用就是本輪自然結束；供應商的停止原因只影響記錄用語。
					StopReason = SvcStopReason.MapFromProvider(Acc.ProviderStopReason);
					break;
				}

				// 4: 工具步驟。先把調用全部寫進日誌，再並行執行，最後按調用順序回填結果；
				//    這樣即使執行到一半取消，日誌裏也看得出「哪些調用已經開始」。
				Step.Calls = Calls;
				Step.Outs = new ToolOut?[Calls.Count];
				Step.Done = new bool[Calls.Count];
				await AnnounceToolCalls(SessId, Calls, Step, Sink, Ct);
				await RunToolStep(SessId, Meta.Cwd, Calls, Step.Outs, Sink, Ct);
				for (var i = 0; i < Calls.Count; i++) {
					// RunToolStep 保證每個位置都有結果（工具拋例外也轉成失敗結果）。
					await EmitEv(SessId, SessEvMk.ToolResultEv(Calls[i], Step.Outs[i]!), Sink, Ct);
					Step.Done[i] = true;
				}
				// 結果回填完畢, 步驟級的收尾狀態清空——只剩取消發生在「下一輪公告前」的窗口,
				// 那個窗口裏沒有未回填的調用, 收尾補齊自然是空操作。
				Step.Calls = null;
				Step.Outs = null;
				Step.Done = null;
				Step.Announced = 0;

				// 5: 本步工具之後消費 NextStep 排隊訊息（審查需-2 的第一種時機）:
				//    下一步的模型請求立刻看到補充指示, 不必打斷當前輪。
				await FlushNextStepMsgs(SessId, Meta, Sink, Consumed, Ct);
			}
		}
		catch (OperationCanceledException) {
			// 取消：已生成的正文留日誌但不進模型歷史，停止原因記 cancelled。
			StopReason = SvcStopReason.Cancelled;
			await TryAppendCancel(SessId, Sink, Step.Acc);
		}
		catch (Exception Ex) {
			StopReason = SvcStopReason.Error;
			AppLog.Error(Ex, $"會話 '{SessId}' 的這一輪失敗。");
			// 錯誤事件用寬容版: 本輪的令牌很可能已經失效，但錯誤本身必須寫得進去。
			await Broadcaster.TryWriteEv(SessId, SessEvMk.ErrEv(Ex.Message, Step.Acc?.Text), Sink);
		}
		finally {
			await FinalizeTurn(SessId, Sink, Step, StopReason, Consumed);
		}
		return StopReason;
	}

	private partial async Task<str> DriveQueue(
		str SessId, SessMeta Meta, str StopReason, IAgentEvSink? Sink, CT Ct
	) {
		var Q = QueueOf(SessId);
		// 自然結束才續跑（審查需-2）: 取消／錯誤的輪不再自動開新輪。
		while (StopReason == SvcStopReason.EndTurn || StopReason == SvcStopReason.MaxSteps) {
			// 認領順序: 錯過步邊界的 NextStep 項先補投遞（照 dsh: 回到輪級）, 再取真正的 NextTurn 項。
			var Item = Q.TryTakeNextForTurn();
			if (Item is null) {
				break;
			}
			// 每一輪各自佔位（上一輪的收尾已釋放）: Cancel／IsTurnRunning 在輪間窗口保持準確。
			var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
			if (!_Running.TryAdd(SessId, Cts)) {
				// 極窄的併發窗口有人搶先佔位（例如另一個 Prompt）: 這條訊息等那個世界收編——
				// 已從佇列取出, 只能以當前停止原因完成並記警告（訊息未投遞, 呼叫端據停止原因可知）。
				Cts.Dispose();
				AppLog.Warn($"會話 '{SessId}' 的驅動循環讓位: 排隊訊息未被投遞即完成。");
				Item.Done.TrySetResult(StopReason);
				break;
			}
			_TurnDone[SessId] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			var Consumed = new List<MsgQueueItem> { Item };
			StopReason = await RunTurn(SessId, Meta, Item.Req, Item.Sink ?? Sink, Consumed, Cts.Token);
			// 每一個自然結束的輪都有機會補標題（生成器自己會跳過已有標題／二輪之後的會話）。
			if (StopReason == SvcStopReason.EndTurn && TitleGen is not null) {
				LaunchTitleGen(SessId);
			}
		}

		// 非自然結束時收尾剩餘項: 以當前停止原因完成, 訊息未投遞——
		// 呼叫端拿到 cancelled／error 就知道自己的訊息沒送出去, 不會懸空等待。
		if (StopReason != SvcStopReason.EndTurn && StopReason != SvcStopReason.MaxSteps) {
			foreach (var Left in Q.DrainNextStep()) {
				Left.Done.TrySetResult(StopReason);
			}
			while (Q.TryTakeNextTurn() is { } Left) {
				Left.Done.TrySetResult(StopReason);
			}
		}
		return StopReason;
	}

	private partial async Task<AssistantAcc> StreamStep(
		str SessId, LlmReq ReqLlm, TurnStepState Step, IAgentEvSink? Sink, AgentCfg CfgNow, CT Ct
	) {
		// 有上限的整步重試（審查功-1）: 只對「可重試且尚未提交」的失敗生效。
		var MaxRetries = Math.Max(0, CfgNow.MaxStreamRetries);
		for (var Attempt = 0; ; Attempt++) {
			var Acc = new AssistantAcc();
			// 累積器掛到步狀態: 串流中途取消時, 收尾仍拿得到已生成的正文。
			Step.Acc = Acc;
			await EmitDelta(Sink, new AgentDelta {
				SessId = SessId,
				Kind = EAgentDeltaKind.AssistantStart,
			}, Ct);

			var ShouldRetry = false;
			try {
				await foreach (var Chunk in Llm.Stream(ReqLlm, Ct)) {
					Ct.ThrowIfCancellationRequested();
					if (Chunk.Kind == ELlmChunk.Error) {
						// 供應商的失敗以片段回報。可重試且還有名額→整步重來;
						// 否則轉成例外統一走本輪的錯誤路徑。
						if (Chunk.Retryable == true && Attempt < MaxRetries) {
							ShouldRetry = true;
							AppLog.Warn(
								$"會話 '{SessId}' 的串流可重試失敗（第 {Attempt + 1} 次）：{Chunk.ErrMsg ?? ""}"
							);
							break;
						}
						throw new InvalidOperationException(
							Todo.I18n("模型串流失敗：") + (Chunk.ErrMsg ?? "")
						);
					}
					Acc.Accept(Chunk);
					// 文字／思考增量邊收邊發：界面要即時看到，日誌只留最終版本。
					if (Chunk.Kind == ELlmChunk.Text && Chunk.Text is not null) {
						await EmitDelta(Sink, new AgentDelta {
							SessId = SessId,
							Kind = EAgentDeltaKind.Text,
							Text = Chunk.Text,
						}, Ct);
					}
					else if (Chunk.Kind == ELlmChunk.Thinking && Chunk.Text is not null) {
						await EmitDelta(Sink, new AgentDelta {
							SessId = SessId,
							Kind = EAgentDeltaKind.Thinking,
							Text = Chunk.Text,
						}, Ct);
					}
					if (Chunk.Kind == ELlmChunk.Done) {
						break;
					}
				}
			}
			finally {
				await EmitDelta(Sink, new AgentDelta {
					SessId = SessId,
					Kind = EAgentDeltaKind.AssistantEnd,
				}, Ct);
			}
			if (!ShouldRetry) {
				return Acc;
			}
			// 重試從乾淨的累積器開始; 前一次的半截內容不提交（AssistantMsg 尚未寫, 歷史乾淨）。
		}
	}

	private partial async Task CommitAssistant(
		str SessId, AssistantAcc Acc, str Model, IAgentEvSink? Sink, CT Ct
	) {
		// 模型回覆必須完整進日誌，即使正文為空而只有工具調用。
		// 完全空白的回覆（沒有正文、思考、工具調用）不提交：供應商一般不接受
		// 內容為空的 assistant 訊息，寫進歷史只會讓下一輪請求被拒。
		var HasCalls = Acc.ToolCallMap.Count > 0;
		var HasAnyContent = !str.IsNullOrEmpty(Acc.Text) || Acc.Thinking is not null || HasCalls;
		if (HasAnyContent) {
			await EmitEv(SessId, SessEvMk.AssistantMsg(Acc.Text, Acc.Thinking, Model), Sink, Ct);
		}
		if (Acc.HasUsage) {
			await EmitEv(
				SessId,
				SessEvMk.UsageEv(Model, Acc.InTokens, Acc.OutTokens, Acc.CacheHitTokens),
				Sink, Ct
			);
		}
	}

	private partial async Task AnnounceToolCalls(
		str SessId, IList<ToolCall> Calls, TurnStepState Step, IAgentEvSink? Sink, CT Ct
	) {
		// 逐條順序寫（不批量也不並行）: 取消發生在中間時, Step.Announced 只數「已落盤」的,
		// 收尾補齊才不會漏掉已公告的調用、也不會補出孤立的 ToolResult。
		foreach (var Call in Calls) {
			await EmitEv(SessId, SessEvMk.ToolCallEv(Call), Sink, Ct);
			Step.Announced++;
		}
	}

	private partial async Task RunToolStep(
		str SessId, str Cwd, IList<ToolCall> Calls, ToolOut?[] Outs, IAgentEvSink? Sink, CT Ct
	) {
		// 權限模式在開跑前取一次：整批工具看到同一種模式，語義上比較好解釋。
		// 事件門面也在此注入（審查功-2）: 工具經它寫的事件自動「追加即廣播」。
		// 權限與並行上限都按本會話的 Cwd 解析（工作目錄白名單層），不讀全局游標。
		var CfgCur = Cfg.CurFor(SessId, Cwd);
		var Ctx = new SvcToolCtx {
			SessId = SessId,
			Cwd = Cwd,
			Perm = Perm.CurFor(Cwd),
			EvWriter = new ToolEvWriter(Broadcaster, SessId, Sink),
		};
		// 並行上限走配置（審查需-5）; 小於 1 按 1 對待——上限是保護, 不是並行開關。
		var Par = Math.Max(1, CfgCur.MaxToolParallel);
		using var Gate = new SemaphoreSlim(Par, Par);
		var Tasks = new List<Task>(Calls.Count);
		for (var i = 0; i < Calls.Count; i++) {
			var Idx = i;
			Tasks.Add(RunOneGated(Idx));
		}
		await Task.WhenAll(Tasks);
		return;

		async Task RunOneGated(i32 Idx) {
			await Gate.WaitAsync(Ct);
			try {
				Outs[Idx] = await RunOne(Calls[Idx], Ctx, Ct);
			}
			finally {
				Gate.Release();
			}
		}
	}

	private partial async Task FlushNextStepMsgs(
		str SessId, SessMeta Meta, IAgentEvSink? Sink, IList<MsgQueueItem> Consumed, CT Ct
	) {
		var Items = QueueOf(SessId).DrainNextStep();
		foreach (var Item in Items) {
			// 能力校驗（審查需-1）: 不支援圖片的模型收到帶圖訊息只會換來協議錯,
			// 在投遞點明確回絕; 這條訊息不進日誌, 以例外完成它的 Send。
			var Bad = FindImageCapViolation(Item.Req, Meta);
			if (Bad is not null) {
				Item.Done.TrySetException(Bad);
				continue;
			}
			await AppendUserMsg(SessId, Item.Req, Sink, Ct);
			// 登記進本輪消費清單: 輪結束時以停止原因完成它。
			Consumed.Add(Item);
		}
	}

	private partial async Task FinalizeTurn(
		str SessId, IAgentEvSink? Sink, TurnStepState Step, str StopReason, IList<MsgQueueItem> Consumed
	) {
		// 1: 補齊缺失的工具結果。取消或出錯時可能只寫了 ToolCall 而沒有結果，
		//    留著空洞會讓下一次請求直接不合協議；補一條失敗結果是最小修復。
		if (Step.Calls is { } Calls && Step.Outs is { } Outs && Step.Done is { } Done) {
			// 只補已經公告過的調用：連 ToolCall 事件都沒寫進去的那些，補了反而是孤立的 Tool 訊息。
			var Count = Math.Min(Step.Announced, Calls.Count);
			for (var i = 0; i < Count; i++) {
				if (Done[i]) {
					continue;
				}
				var Out = Outs[i] ?? new ToolOut {
					Content = "工具未執行完：本輪已中止。",
					IsError = true,
				};
				await Broadcaster.TryWriteEv(SessId, SessEvMk.ToolResultEv(Calls[i], Out), Sink);
			}
		}

		// 2: TurnEnd 一定落盤（寬容版＋None）; 沒有它，恢復時就看不出這一輪是結束了還是崩了。
		await Broadcaster.TryWriteEv(SessId, SessEvMk.TurnEnd(StopReason), Sink);

		// 3: 本輪消費的排隊項以停止原因完成——Send 的呼叫端拿的就是這個值。
		foreach (var Item in Consumed) {
			Item.Done.TrySetResult(StopReason);
		}

		// 4: 佔位與信號。TurnEnd 已落盤之後才發完成信號: 等信號的人看到的就是「日誌已經收完」。
		//    令牌源跟著佔位一起釋放; Cancel 端對已釋放的源有 ObjectDisposedException 兜底。
		if (_Running.TryRemove(SessId, out var Cts)) {
			if (_TurnDone.TryRemove(SessId, out var DoneCtx)) {
				DoneCtx.TrySetResult();
			}
			Cts.Dispose();
		}
	}

	private partial async Task CancelAndWaitIdle(str SessId, CT Ct) {
		while (true) {
			if (!_TurnDone.TryGetValue(SessId, out var Done)) {
				return;
			}
			if (_Running.TryGetValue(SessId, out var Cts)) {
				try {
					Cts.Cancel();
				}
				catch (ObjectDisposedException) {
					// 這一輪剛好收尾完並釋放了令牌源; 繼續等完成信號即可。
				}
			}

			// 1: 等待要有上限: 工具不理會取消時, 不能讓呼叫方永遠等下去。
			var Finished = await Task.WhenAny(
				Done.Task
				, Task.Delay(TurnWaitTimeout, Ct)
			).ConfigureAwait(false);
			if (!ReferenceEquals(Finished, Done.Task)) {
				// 2: 外部取消與逾時都是「這條 Task.Delay 先完成」，用 Ct 區分。
				Ct.ThrowIfCancellationRequested();
				throw AgentErr.State(KeysErr.Agent.TurnStillRunning__, AgentMsgs.TurnStillRunning, SessId);
			}
		}
	}

	private partial void LaunchTitleGen(str SessId) {
		// 1: 先啟動再登記；任務可能瞬間完成，但登記的仍是同一個已完成任務，讀取端不受影響。
		var Task = GenTitleSafe(SessId);
		_LastTitleTask = Task;
	}

	private partial async Task GenTitleSafe(str SessId) {
		var Gen = TitleGen;
		if (Gen is null) {
			return;
		}
		try {
			await Gen.GenTitle(SessId, _LifetimeCts.Token);
		}
		catch (OperationCanceledException) when (_LifetimeCts.IsCancellationRequested) {
			// 服務正在收尾：這是預期結束，不必留下警告。
		}
		catch (Exception Ex) {
			AppLog.Warn($"會話 '{SessId}' 的標題生成失敗（已忽略）：{Ex.Message}");
		}
	}

	private partial async Task<LlmReq> MkLlmReq(str SessId, SessMeta Meta, str Model, CT Ct) {
		var Sys = await PromptBuilder.BuildSystem(SessId, Meta.Cwd, Ct);
		// 系統提示是模型可見的輸入, 必須能從日誌回答「當時看到什麼」;
		// 內容沒變就不重寫, 否則每步一條會把會話日誌撐大。
		await TryRecordSystemPrompt(SessId, Sys);
		var Hist = await PromptBuilder.BuildHistory(SessId, Ct);
		var Msgs = new List<LlmMsg>(Hist.Count + 1) {
			new LlmMsg { Role = EMsgRole.System, Text = Sys },
		};
		Msgs.AddRange(Hist);
		// 工具聲明按能力過濾＋按版本快取（審查需-1／效-12）。
		var Cap = ModelCaps?.Find(Model);
		return new LlmReq {
			Model = Model,
			Msgs = Msgs,
			Tools = DeclCache.GetDecls(Cap),
		};
	}

	private partial async Task TryRecordSystemPrompt(str SessId, str Sys) {
		var Key = MkSysPromptKey(Sys);
		if (_LastSysPromptKey.TryGetValue(SessId, out var Last) && str.Equals(Last, Key, StringComparison.Ordinal)) {
			return;
		}
		await Broadcaster.TryWriteEv(SessId, SessEvMk.SystemPromptEv(Sys), null);
		_LastSysPromptKey[SessId] = Key;
	}

	private static partial str MkSysPromptKey(str Sys) {
		var Lines = Sys.Split('\n');
		for (var i = 0; i < Lines.Length; i++) {
			var Line = Lines[i];
			// 前綴常量與組裝端共用一份（審查工-2）: 改措辭不會再讓去重靜默失效。
			foreach (var Prefix in SysPromptVolatileLines.Prefixes) {
				if (Line.StartsWith(Prefix, StringComparison.Ordinal)) {
					Lines[i] = "";
					break;
				}
			}
		}
		return string.Join('\n', Lines);
	}

	private partial Task EmitEv(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct) {
		// 常規路徑走嚴格版: 追加失敗讓本輪走錯誤路徑, 不帶着缺口繼續。
		return Broadcaster.WriteEv(SessId, Ev, Sink, Ct);
	}

	private static partial Task EmitDelta(IAgentEvSink? Sink, AgentDelta Delta, CT Ct) {
		if (Sink is null) {
			return Task.CompletedTask;
		}
		return NotifyDelta(Sink, Delta, Ct);
	}

	static async Task NotifyDelta(IAgentEvSink Sink, AgentDelta Delta, CT Ct) {
		try {
			await Sink.OnDelta(Delta, Ct);
		}
		catch (Exception Ex) {
			AppLog.Warn($"事件接收端在處理增量 {Delta.Kind} 時拋出：{Ex.Message}");
		}
	}

	private static partial SessEv CloneEv(SessEv Ev) {
		var Json = AppJson.Inst.Serialize(Ev, AppJsonCtx.Default.SessEv);
		return AppJson.Inst.Deserialize(Json, AppJsonCtx.Default.SessEv)
			?? throw AgentErr.Arg(KeysErr.Agent.CopyEvFail__, AgentMsgs.CopyEvFail, Ev.Id);
	}

	public partial async IAsyncEnumerable<SessEv> Follow(
		str SessId,
		CT Ct,
		Action? OnReplayEnd
	) {
		// 1: 先訂閱再回放，才不會漏掉「回放與訂閱之間」追加的事件。
		var Reader = Hub.Subscribe(SessId, out var Ch);
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		try {
			await foreach (var Ev in Store.Read(SessId, Ct)) {
				Seen.Add(Ev.Id);
				yield return Ev;
			}

			// 2: 回放界線。UI 批次要把不足一批的尾段在界線套完；它不能靠這個流結束來判斷。
			//    呼叫端拋例外不該拆掉整條跟隨，故只記警告、繼續接實時事件。
			try {
				OnReplayEnd?.Invoke();
			}
			catch (Exception Ex) {
				AppLog.Warn($"[SvcAgent.Follow] sess={SessId} 的 OnReplayEnd 回呼失敗：{Ex.Message}");
			}

			// 3: 回放結束。先把「回放期間已排隊且已回放過」的事件吃掉：
			//    它們是重複的，且必須在下一個 await 之前處理，否則會被當成新事件送出去。
			while (Reader.TryRead(out var Queued)) {
				if (Seen.Contains(Queued.Id)) {
					continue;
				}
				yield return Queued;
			}
			// 4: 去重集合只在回放期有用，現在整份丟掉，跟隨一段長會話不再額外佔記憶體。
			Seen.Clear();

			// 5: 之後接上實時事件；此時 channel 裏只會有回放之後新追加的事件。
			while (true) {
				SessEv Ev;
				try {
					Ev = await Reader.ReadAsync(Ct);
				}
				catch (ChannelClosedException) {
					yield break;
				}
				yield return Ev;
			}
		}
		finally {
			Seen.Clear();
			Hub.Unsubscribe(SessId, Ch);
		}
	}

	public partial void Dispose() {
		// 1: 生命週期令牌：背景標題生成以它為父。
		_LifetimeCts.Cancel();
		// 2: 各會話在跑的一輪。
		foreach (var Pair in _Running) {
			try {
				Pair.Value.Cancel();
			}
			catch (ObjectDisposedException) {
				// 這一輪剛好收尾完並釋放了令牌源；沒有可取消的東西。
			}
		}
		// 3: 把手與令牌源一併放掉；之後不會再有新的背景工作。
		_LastTitleTask = null;
		_LifetimeCts.Dispose();
	}

	/// <summary>入口共用的參數與能力校驗; 回會話中繼資料。</summary>
	async Task<SessMeta> CheckPromptReq(PromptReq Req, CT Ct) {
		if (str.IsNullOrWhiteSpace(Req.SessId)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptySessId__, AgentMsgs.EmptySessId, Req.SessId ?? "");
		}
		if (str.IsNullOrWhiteSpace(Req.Text) && (Req.Images is null || Req.Images.Count == 0)) {
			throw AgentErr.Arg(KeysErr.Agent.EmptyPrompt__, AgentMsgs.EmptyPrompt);
		}
		var Meta = await Store.Get(Req.SessId, Ct)
			?? throw AgentErr.Arg(KeysErr.Agent.SessNotFound__, AgentMsgs.SessNotFound, Req.SessId);
		// 圖片能力（審查需-1）: 模型目錄說不支援就明確回絕, 不讓請求打到供應商才失敗。
		if (FindImageCapViolation(Req, Meta) is { } Err) {
			throw Err;
		}
		return Meta;
	}

	/// <summary>帶圖訊息遇到不支援圖片的模型時造錯; 合法回 null。來源未接（null）時不校驗。</summary>
	AgentStateErr? FindImageCapViolation(PromptReq Req, SessMeta Meta) {
		if (Req.Images is not { Count: > 0 } || ModelCaps is null) {
			return null;
		}
		var Model = ModelResolve.TryResolve(Req.Model, Meta, Cfg);
		if (Model is null) {
			return null;
		}
		var Cap = ModelCaps.Find(Model);
		if (Cap is null || Cap.SupportsImages) {
			return null;
		}
		return AgentErr.State(KeysErr.Agent.ModelNoImages__, AgentMsgs.ModelNoImages, Model);
	}

	/// <summary>附件落盤後寫 UserMsg 事件; 主訊息與排隊訊息共用同一規則。</summary>
	async Task AppendUserMsg(str SessId, PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		IList<AttachmentRef>? Refs = null;
		if (Req.Images is { Count: > 0 }) {
			// 順序照存儲層契約：先 AppendAttachments 再寫 UserMsg。
			Refs = await Store.AppendAttachments(SessId, Req.Images, Ct);
		}
		var UserEv = SessEvMk.UserMsg(Req.Text);
		UserEv.Attachments = Refs;
		await EmitEv(SessId, UserEv, Sink, Ct);
	}

	/// <summary>執行單個工具; 可預期失敗包成 ToolOut, 只有取消才往外拋。</summary>
	async Task<ToolOut> RunOne(ToolCall Call, IToolCtx Ctx, CT Ct) {
		var Tool = Tools.Find(Call.Name);
		if (Tool is null) {
			// 模型可能調用一個不存在或已被移除的工具；回填明確訊息讓它改調別的工具。
			return new ToolOut {
				Content = $"找不到名為「{Call.Name}」的工具。請依【工具清單】改用可用的工具。",
				IsError = true,
			};
		}
		try {
			return await Tool.Run(Call, Ctx, Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			// 工具契約說「只有程式缺陷才拋」；真的拋了也不能讓整輪陪葬，
			// 記一條錯誤日誌並把失敗回填，模型還有機會換做法。
			AppLog.Error(Ex, $"工具 '{Call.Name}' 執行時拋出例外。");
			return new ToolOut {
				Content = "工具執行失敗：" + Ex.Message,
				IsError = true,
			};
		}
	}

	/// <summary>追加取消事件：只有確實生成過正文時才留 Err，避免為一個空輪次寫錯誤。</summary>
	async Task TryAppendCancel(str SessId, IAgentEvSink? Sink, AssistantAcc? Acc) {
		var Partial = Acc?.Text;
		if (str.IsNullOrEmpty(Partial)) {
			return;
		}
		await Broadcaster.TryWriteEv(SessId, SessEvMk.ErrEv(Todo.I18n("本輪已取消。"), Partial), Sink);
	}
}
