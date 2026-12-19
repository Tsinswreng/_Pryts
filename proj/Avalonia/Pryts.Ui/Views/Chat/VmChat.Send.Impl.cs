namespace Pryts.Ui.Views.Chat;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;

// 實現文件（發送／回覆操作）：送出、停止、編輯重發、重新生成、圖片與待辦；聲明見 VmChat.cs。
public partial class VmChat {

	public partial void Send() {
		Fire(SendAsync(InputText, default));
	}

	public partial void Stop() {
		// 只停當前顯示會話的輪次：切走之後按停止，不該去停別的會話正在跑的工作。
		if (!str.IsNullOrEmpty(TurnSessId) && TurnSessId != SessionId) {
			StatusText = Todo.I18n("此會話沒有進行中的回覆");
			return;
		}

		// 兩條路一起斷：本輪自己的令牌讓 Prompt 立刻結束，會話服務的 Cancel 則負責
		// 中止它那邊正在跑的工具與串流。任何一條都不該單獨依賴。
		try {
			TurnCts?.Cancel();
		}
		catch (ObjectDisposedException) {
			// 這一輪剛好收尾：沒有可取消的輪次。
		}
		Agent?.Cancel(SessionId);
		StatusText = Todo.I18n("停止中…");
	}

	public partial void BeginEdit(VmChatUserItem Item) {
		// 同時只能編輯一條：先把其他條退出編輯模式。
		foreach (var Other in Items.OfType<VmChatUserItem>()) {
			if (!ReferenceEquals(Other, Item)) {
				Other.CancelEdit();
			}
		}
		Item.BeginEdit();
	}

	public partial void CancelEdit(VmChatUserItem Item) {
		Item.CancelEdit();
	}

	public partial void CommitEdit(VmChatUserItem Item) {
		var Text = (Item.EditText ?? "").Trim();
		if (str.IsNullOrWhiteSpace(Text)) {
			ReportErr(Todo.I18n("編輯後的訊息不能是空的。"));
			return;
		}
		Item.CancelEdit();
		Fire(CommitEditAsync(Item.TurnStartId, Text, default));
	}

	[Doc("截斷整輪後用新文字重送；截斷成功才送出。")]
	private partial async Task<nil> CommitEditAsync(str TurnStartId, str Text, CT Ct) {
		if (Agent is null || str.IsNullOrEmpty(SessionId)) {
			ReportErr(Todo.I18n("引擎尚未就緒，無法編輯重發。"));
			return NIL;
		}
		if (str.IsNullOrEmpty(TurnStartId)) {
			ReportErr(Todo.I18n("這條訊息不屬於任何一輪，無法編輯。"));
			return NIL;
		}
		try {
			await Agent.RewindTurn(SessionId, TurnStartId, Ct);
			OpenSession(SessionId);
			await SendAsync(Text, Ct);
		} catch (OperationCanceledException) {
			throw;
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	[Doc("刪掉一整輪, 然後重讀會話。")]
	private partial async Task<nil> DeleteTurnAsync(str TurnStartId, CT Ct) {
		if (Agent is null || str.IsNullOrEmpty(SessionId)) {
			ReportErr(Todo.I18n("引擎尚未就緒，無法刪除。"));
			return NIL;
		}
		if (str.IsNullOrEmpty(TurnStartId)) {
			ReportErr(Todo.I18n("這條訊息不屬於任何一輪，無法刪除。"));
			return NIL;
		}
		try {
			await Agent.DeleteTurn(SessionId, TurnStartId, Ct);
			OpenSession(SessionId);
			StatusText = Todo.I18n("已刪除該輪。");
		} catch (OperationCanceledException) {
			throw;
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	public partial void NotifyEditLoaded() {
		StatusText = Todo.I18n("訊息已放回輸入框；修改後送出即為新的一輪（自動截斷待引擎支援）");
	}

	public partial void Regenerate() {
		Fire(RegenerateAsync(default));
	}

	public partial void AddImage(ImgIn Image) {
		PendingImages.Add(Image);
		OnPropertyChanged(nameof(HasImages));
		StatusText = ImageSummary;
	}

	public partial void ClearImages() {
		PendingImages.Clear();
		OnPropertyChanged(nameof(HasImages));
	}

	public partial void ToggleTodo() {
		TodoExpanded = !TodoExpanded;
	}

	public partial void ApplyTodos(str? TodoJson) {
		var Parsed = TodoJsonReader.Parse(TodoJson);
		Todos.Clear();
		foreach (var One in Parsed) {
			Todos.Add(new VmChatTodoItem { Text = One.Text, Done = One.Done });
		}
		OnPropertyChanged(nameof(HasTodos));
		OnPropertyChanged(nameof(TodoTitle));
	}

	public partial void ReportErr(str Message) {
		// 調-2: 界面錯誤不只上畫面，也要進日誌——使用者事後回報「剛才出錯了」時，
		// 日誌檔裡必須查得到痕跡，而不是只能靠復現。
		AppLog.Warn($"[VmChat] {Message}");
		AddItem(new VmChatErrItem { Text = Message });
		StatusText = Message;
	}

	public partial void AddInfo(str Text) {
		AddItem(new VmChatInfoItem { Text = Text });
	}

	public partial async Task<nil> SendAsync(str? Text, CT Ct) {
		// 1: 前置條件。任何一條不成立都只改狀態列，不拋到 UI 事件處理器裡。
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		if (str.IsNullOrWhiteSpace(SessionId)) {
			StatusText = Todo.I18n("尚未選擇會話");
			return NIL;
		}
		if (IsRunning) {
			StatusText = Todo.I18n("上一輪尚未結束");
			return NIL;
		}

		var Body = (Text ?? InputText).Trim();
		var Images = PendingImages.ToList();
		if (Body.Length == 0 && Images.Count == 0) {
			StatusText = Todo.I18n("請輸入內容或附上一張圖片");
			return NIL;
		}

		// 2: 斜線命令：不進日誌、不送模型。命令自己負責把結果顯示成提示氣泡。
		var Cmd = SlashCmd.Parse(Body);
		if (Cmd.Kind != ESlashCmdKind.None) {
			InputText = "";
			await RunSlashAsync(Cmd, Ct);
			return NIL;
		}

		// 3: 立刻清掉輸入區，讓使用者能繼續打字；送出失敗時狀態列會說明。
		LastUserText = Body;
		InputText = "";
		ClearImages();
		IsRunning = true;
		UsageText = "";
		StatusText = Todo.I18n("生成中…");

		// 本輪的取消源。外部令牌與 Stop 都能中止它。
		// 記住本輪屬於哪個會話：跑完之前使用者可能已切走，收尾時不能去改別的會話的畫面。
		var TurnSess = SessionId;
		using var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		TurnCts = Cts;
		TurnSessId = TurnSess;
		var Sink = new ChatEvSink(this, TurnSess);
		try {
			var Stop = await Agent.Prompt(
				new PromptReq {
					SessId = SessionId,
					Text = Body.Length == 0 ? null : Body,
					Images = Images.Count > 0 ? Images : null,
				},
				Sink,
				Cts.Token
			);
			// 續體可能不在 UI 線程（無同步上下文的宿主）；狀態與集合的改動一律排回去。
			RunOnUi(() => StatusText = StopText(Stop));
		}
		catch (OperationCanceledException) {
			// 取消不是錯誤：把已生成的內容留在畫面上，狀態列講清楚就好。
			RunOnUi(() => StatusText = Todo.I18n("已停止"));
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		finally {
			// 收尾前把緩衝的增量刷乾淨，否則最後幾個字會停在緩衝區裡。
			Sink.FlushNow();
			// 期間可能已經開了新的一輪（切會話後重新發送）：那時的 TurnCts 是別人的，
			// 只有它還指向本輪時才清掉，否則 Stop 會突然失去目標。
			RunOnUi(() => {
				if (ReferenceEquals(TurnCts, Cts)) {
					TurnCts = null;
					TurnSessId = "";
				}
				// 已經切到別的會話時，這些狀態屬於舊會話，不能拿來覆蓋新會話的畫面。
				if (SessionId == TurnSess) {
					IsRunning = false;
					Projector.Streaming = null;
				}
			});
		}
		return NIL;
	}

	public partial async Task<nil> RegenerateAsync(CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		if (str.IsNullOrWhiteSpace(SessionId)) {
			StatusText = Todo.I18n("尚未選擇會話");
			return NIL;
		}
		if (!CanRegenerate) {
			StatusText = Todo.I18n("沒有可重新生成的內容");
			return NIL;
		}

		var SrcId = SessionId;
		var Body = LastUserText;
		try {
			// 1: 分叉出「最後一條用戶訊息之前」的歷史（分叉點由投影器定位，不掃界面集合）。
			//    這樣新會話的日誌不會多出一條重複的輸入，模型看到的歷史也與當時一致。
			SessMeta NewMeta;
			var FromEvId = Projector.PrefixOfLastUser();
			if (FromEvId is not null) {
				NewMeta = await Agent.Fork(SrcId, FromEvId, Ct);
			}
			else {
				// 功-4: 沒有「之前」可截時開空會話，但工作目錄與模型沿用原會話——
				// 重新生成不該把使用者悄悄換到另一個目錄或全局默認模型上。
				if (Store is null) {
					StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
					return NIL;
				}
				var Src = await Store.Get(SrcId, Ct) ?? throw new InvalidOperationException(
					Todo.I18n($"找不到來源會話：{SrcId}")
				);
				NewMeta = await Agent.CreateSess(Src.Cwd, Src.Model, Ct);
			}

			// 2: 切到新會話並在它上面重發。切換會清空畫面並由 Follow 回放前綴。
			OpenSession(NewMeta.Id);
			SessionSwitched?.Invoke(NewMeta.Id);
			await SendAsync(Body, Ct);
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		return NIL;
	}

	public partial void DeleteTurnOf(str TurnStartId) {
		Fire(DeleteTurnAsync(TurnStartId, default));
	}

	public partial void ToggleProcess(VmChatProcessItem Item) {
		if (Item is null) {
			return;
		}
		Item.IsOpen = !Item.IsOpen;
		var Tools = Items.OfType<VmChatToolItem>()
			.Where(One => One.TurnStartId == Item.TurnStartId)
			.ToList();
		foreach (var One in Tools) {
			One.Collapsed = !Item.IsOpen;
		}
		Item.Label = Item.IsOpen
			? Todo.I18n($"已工作 · {Tools.Count} 步（收起）")
			: Todo.I18n($"已工作 · {Tools.Count} 步");
	}
}
