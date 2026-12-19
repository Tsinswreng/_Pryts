namespace Pryts.Ui.Views.Chat;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;

// 實現文件（會話／跟隨／串流）：模型清單、會話切換、Follow 與增量回呼；聲明見 VmChat.cs。
public partial class VmChat {

	private partial async Task<nil> UpdateModelAsync(str ModelRef, CT Ct) {
		if (Store is null || str.IsNullOrWhiteSpace(SessionId)) {
			return NIL;
		}
		try {
			var Meta = await Store.Get(SessionId, Ct);
			if (Meta is null) {
				return NIL;
			}
			// 存完整模型引用（供應商/模型id），保留供應商歸屬；不能只存裸 id（settings-subagent 回報）。
			Meta.Model = ModelRef;
			await Store.UpdateMeta(Meta, Ct);
			StatusText = Todo.I18n($"模型已切換：{ModelRef}（下一輪生效）");
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	[Doc("依配置與當前會話載入模型清單與選中項（多供應商攤平後的清單）。")]
	public partial async Task<nil> LoadModelsAsync(CT Ct) {
		Models.Clear();
		// 1: 優先用按會話工作目錄解析的有效配置（工作目錄層白名單重疊）；
		//    沒有解析器時退回全局讀者；兩者都沒有（純單元測試）就給空清單。
		ICfgReader? reader = Cfg;
		if (CfgResolver is not null) {
			str? cwd = null;
			if (Store is not null && !str.IsNullOrWhiteSpace(SessionId)) {
				try {
					var meta = await Store.Get(SessionId, Ct);
					cwd = meta?.Cwd;
				}
				catch (Exception Ex) when (Ex is not OperationCanceledException) {
					AppLog.Warn($"[VmChat] 讀會話工作目錄失敗（會話 {SessionId}）：{Ex.Message}");
				}
			}
			reader = CfgResolver.ForSess(SessionId ?? "", cwd);
		}
		if (reader is not null) {
			var Ctx = ModelCatalog.Load(reader);
			foreach (var One in ModelCatalog.Flatten(Ctx)) {
				Models.Add(One);
			}
		}
		OnPropertyChanged(nameof(HasModels));
		var Cur = "";
		if (Store is not null && !str.IsNullOrWhiteSpace(SessionId)) {
			var Meta = await Store.Get(SessionId, Ct);
			Cur = Meta?.Model ?? "";
		}
		// 比對口徑（lead 裁決）：「供應商/模型id」格式優先——Flatten 後的條目
		// 可組出該格式的完整引用；裸 id 回退比對，兼容存量會話 Meta.Model 只存裸 id。
		// 都落空再退顯示名，最後退第一個（未配置模型時保持空選）。
		// 程式化選中不寫回中繼資料（LoadingModels 抑制 setter）。
		LoadingModels = true;
		try {
			SelectedModel = Models.FirstOrDefault(x => ModelEntryRef.Of(x) == Cur)
				?? Models.FirstOrDefault(x => x.Id == Cur)
				?? Models.FirstOrDefault(x => x.Name == Cur)
				?? Models.FirstOrDefault();
		}
		finally {
			LoadingModels = false;
		}
		return NIL;
	}

	public partial void OpenSession(str SessId) {
		// 測-2: 同步入口仍立即完成狀態重置；準備工作（模型清單載入）以背景任務進行。
		var Load = BeginOpenSession(SessId);
		if (Load is not null) {
			Fire(Load);
		}
	}

	public partial async Task<nil> OpenSessionAsync(str SessId, CT Ct) {
		// 測-2: 可等待版本——等模型清單等準備工作完成後才返回；跟隨仍在背景持續。
		var Load = BeginOpenSession(SessId);
		if (Load is not null) {
			await Load.WaitAsync(Ct);
		}
		return NIL;
	}

	private partial Task<nil>? BeginOpenSession(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return null;
		}

		// 1: 切斷舊會話的跟隨串流。不先取消的話，上一條 Follow 會一直活著並把舊事件送進來。
		StopFollow();

		// 2: 清空本會話的顯示狀態。投影器的中間狀態跟着重置（效-8 的另一半）。
		SessionId = SessId;
		Projector.Reset();
		IsRunning = false;
		ItemsChanged?.Invoke();

		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return null;
		}

		// 3: 開始跟隨：先回放既有事件，再收本輪實時事件。
		//    工作目錄配置不再掛全局層（審查架-3／功-6）：引擎按本會話 Meta.Cwd
		//    經 ISessCfgResolver 解析，故不必也不可在這裡改全局配置。
		StatusText = Todo.I18n("載入歷史…");
		AppLog.Debug($"[VmChat.OpenSession] sess={SessId} IsTurnRunning={Agent.IsTurnRunning(SessId)}");
		var Cts = new CancellationTokenSource();
		FollowCts = Cts;
		Slash.SessId = SessId;
		// 4: 模型清單準備（讀有效配置＋會話模型）以 Task 回傳，供可等待版等它完成。
		var LoadTask = LoadModelsAsync(default);
		Fire(FollowAsync(SessId, Cts.Token));
		return LoadTask;
	}

	public partial async Task<nil> FollowAsync(str SessId, CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		try {
			// 回放時成批套用, 不要一條事件排一次 UI 調度。
			// 每條都 Post 的話, 一百條歷史就是一百次「排隊→喚醒→佈局」, 切會話會卡一下;
			// 成批之後一次回調套完整批, 佈局只跑一次。
			var Batch = new List<SessEv>(64);

			// 真正把一批事件套到 UI。回放界線和滿批、流結束都會呼叫。
			void FlushBatch() {
				if (Batch.Count == 0) {
					return;
				}
				var Chunk = Batch.ToArray();
				Batch.Clear();
				RunOnUi(() => {
					foreach (var One in Chunk) {
						ApplyEv(One);
					}
				});
			}

			// 效-8 的回放後清理與 stale-running 對賬。
			// Follow 回放完不會結束，故不能等 foreach 結束才做；這兩個動作必須排在尾批套用之後，
			// 否則尾段的 ToolResult/TurnEnd 還沒進來就被當成未完成、或去重集合先收成小窗。
			void OnReplayEnd() {
				FlushBatch();
				var Running = Agent.IsTurnRunning(SessId);
				RunOnUi(() => {
					Projector.CompactSeen();
					if (!Running) {
						Projector.MarkUnfinishedToolsInterrupted();
					}
				});
			}

			await foreach (var Ev in Agent.Follow(SessId, Ct, OnReplayEnd).WithCancellation(Ct)) {
				Batch.Add(Ev);
				if (Batch.Count < 64) {
					continue;
				}
				FlushBatch();
				await Task.Yield();
			}
			// 沒有實作回放回呼的流（例如測試假件）仍會在結束時走到這裡；真實 Follow 不會。
			FlushBatch();
			Projector.CompactSeen();
		}
		catch (OperationCanceledException) {
			// 切換會話或關閉視圖：正常結束，不改狀態列。
		}
		catch (Exception Ex) {
			AppLog.Error(Ex, $"[VmChat.Follow] 例外 sess={SessId}");
			RunOnUi(() => ReportErr(Ex.Message));
		}
		return NIL;
	}

	public partial void ApplyEv(SessEv Ev) {
		// 委派給投影器；氣泡增刪在鎖內做（測試與無界面宿主可能就地並行）。
		lock (UiLock) {
			Projector.Apply(Ev);
		}
		// 套用後通知統計消費端（主窗體的增量累計）；接收端出錯不該影響投影。
		try {
			EvApplied?.Invoke(Ev);
		} catch (Exception Ex) {
			AppLog.Warn($"[VmChat] EvApplied 接收端拋出：{Ex.Message}");
		}
	}

	public partial void RunOnUi(Action Act) {
		// 所有改動都經過同一把鎖：UI 線程本來就是串行的，但在測試或無界面宿主裡
		// 可能有多條來源就地執行；不加鎖會讓 ObservableCollection 被同時改。
		void Locked() {
			lock (UiLock) {
				Act();
			}
		}

		if (IsOnUi?.Invoke() == true) {
			Locked();
			return;
		}
		if (PostToUi is not null) {
			PostToUi(Locked);
			return;
		}
		// 沒有調度器（測試、無界面）：就地執行，順序與呼叫順序一致。
		Locked();
	}

	public partial void OnAssistantStart() {
		// 同一輪裡連續兩個 AssistantStart 只可能是前一顆氣泡沒收尾；先收掉再開新的。
		Projector.Streaming?.MarkStreamEnded();
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			// 串流氣泡也要記得自己屬於哪一輪，收尾時才有 TurnStart 可刪。
			TurnStartId = Projector.CurTurnStartIdAccessor,
		};
		Projector.Streaming = Bubble;
		AddItem(Bubble);
	}

	public partial void OnAssistantText(str Delta) {
		EnsureStreaming().AppendText(Delta);
	}

	public partial void OnAssistantThinking(str Delta) {
		EnsureStreaming().AppendThinking(Delta);
	}

	public partial void OnAssistantEnd() {
		// 不把 Streaming 清掉：串流結束後緊接著會來一條已提交的 AssistantMsg，
		// 那條要用同一個氣泡收尾。若這一輪根本沒有提交（取消／錯誤），
		// 由 Err 事件或下一輪的 AssistantStart 負責收掉，不會留下懸空引用。
		Projector.Streaming?.MarkStreamEnded();
	}

	public static partial str StopText(str? StopReason) {
		// 停止原因是運行期字串，不是編譯期常量，故不能用 switch 的常量模式；
		// 用相等比較才能直接引用 SvcStopReason 這個單一出處。
		if (str.IsNullOrEmpty(StopReason) || StopReason == SvcStopReason.EndTurn) {
			return Todo.I18n("完成");
		}
		if (StopReason == SvcStopReason.Cancelled) {
			return Todo.I18n("已停止");
		}
		if (StopReason == SvcStopReason.MaxSteps) {
			return Todo.I18n("已達步數上限");
		}
		if (StopReason == SvcStopReason.Error) {
			return Todo.I18n("失敗");
		}
		return Todo.I18n($"結束：{StopReason}");
	}

	[Doc("取得當前助手氣泡；沒有的話先建一個（少數供應商不發開始片段）。")]
	VmChatAssistantItem EnsureStreaming() {
		if (Projector.Streaming is not null) {
			return Projector.Streaming;
		}
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			TurnStartId = Projector.CurTurnStartIdAccessor,
		};
		Projector.Streaming = Bubble;
		AddItem(Bubble);
		return Bubble;
	}
}
