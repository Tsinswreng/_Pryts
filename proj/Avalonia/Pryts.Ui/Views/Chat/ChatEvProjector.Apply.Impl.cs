namespace Pryts.Ui.Views.Chat;

using Pryts.Core.Session;

// 實現文件：只放 ChatEvProjector 的 Apply 家族實現，其餘聲明見 ChatEvProjector.cs。
public partial class ChatEvProjector {
	public partial void Apply(SessEv Ev) {
		// 1: 去重。跟隨（回放＋實時）與本輪接收端都可能送同一條事件。
		if (!Seen.Add(Ev.Id)) {
			return;
		}
		// 記錄去重的滾動順序；CompactSeen 收縮時按它丟最舊。
		SeenOrder.Enqueue(Ev.Id);

		// 2: 軌跡與順序記錄（重新生成靠 AppliedIds 定位分叉點）。
		AppendTrail(Ev);
		AppliedIds.Add(Ev.Id);
		if (AppliedIds.Count > MaxTrailEntries) {
			// 與 Trail 同步的滾動窗口：AppliedIds 只需要「最後一條用戶訊息之前」那個 id，
			// 窗口外的歷史不再參與任何計算。
			AppliedIds.RemoveAt(0);
			if (LastUserIdx >= 0) {
				LastUserIdx--;
			}
		}
		if (Ev.Type == ESessEvType.UserMsg) {
			LastUserIdx = AppliedIds.Count - 1;
		}

		// 3: 分種類投影。
		switch (Ev.Type) {
			case ESessEvType.TurnStart:
				CurTurnStartId = Ev.Id;
				Streaming?.MarkStreamEnded();
				Streaming = null;
				break;

			case ESessEvType.UserMsg:
				LastUserText = Ev.Text ?? "";
				Items.Add(new VmChatUserItem {
					Text = Ev.Text ?? "",
					ImageCount = Ev.Attachments?.Count ?? 0,
					EvId = Ev.Id,
					TurnStartId = CurTurnStartId,
					TimeText = MkTime(Ev.Ts),
				});
				break;

			case ESessEvType.AssistantMsg: {
				// 串流已建好氣泡時就用它；沒有（歷史回放）就新建。
				var Bubble = Streaming ?? new VmChatAssistantItem();
				Bubble.EvId = Ev.Id;
				Bubble.TurnStartId = CurTurnStartId;
				Bubble.TimeText = MkTime(Ev.Ts);
				if (Streaming is null) {
					Items.Add(Bubble);
				}
				// 完整回覆優先：串流碎片可能少最後一段。
				if (!str.IsNullOrEmpty(Ev.Text)) {
					Bubble.Text = Ev.Text;
				}
				if (!str.IsNullOrEmpty(Ev.Thinking)) {
					Bubble.Thinking = Ev.Thinking;
				}
				Bubble.MarkStreamEnded();
				Streaming = null;
				LastAssistant = Bubble;
				// 這一步完全沒有正文也沒有思考：不留空氣泡，改成一行灰色提示。
				if (str.IsNullOrWhiteSpace(Bubble.Text) && str.IsNullOrWhiteSpace(Bubble.Thinking)) {
					Items.Remove(Bubble);
					if (ReferenceEquals(LastAssistant, Bubble)) {
						LastAssistant = null;
					}
					Items.Add(new VmChatInfoItem { Text = Todo.I18n("（本步沒有文字回覆）") });
				}
				break;
			}

			case ESessEvType.ToolCall: {
				var Id = Ev.ToolCallId ?? "";
				var Card = new VmChatToolItem {
					ToolCallId = Id,
					Name = Ev.ToolName ?? "",
					ArgsJson = Ev.ArgsJson ?? "{}",
					StartedTs = Ev.Ts,
					TurnStartId = CurTurnStartId,
				};
				ToolCards[Id] = Card;
				Items.Add(Card);
				break;
			}

			case ESessEvType.ToolResult: {
				var Id = Ev.ToolCallId ?? "";
				if (ToolCards.TryGetValue(Id, out var Card)) {
					Card.SetResult(Ev.Result, Ev.IsError ?? false);
					// 耗時用事件時間算：卡片的生命週期就是這兩個事件的間隔。
					if (Card.StartedTs > 0 && Ev.Ts >= Card.StartedTs) {
						Card.ElapsedMs = Ev.Ts - Card.StartedTs;
					}
				} else {
					AppLog.Warn($"[ChatEvProjector] ToolResult 找不到對應 ToolCall：id={Id} ev={Ev.Id}（將建立孤兒卡片）");
					// 找不到對應的調用（日誌被截斷或舊格式）：仍然顯示結果。
					var Orphan = new VmChatToolItem {
						ToolCallId = Id,
						Name = Ev.ToolName ?? "",
						TurnStartId = CurTurnStartId,
					};
					Orphan.SetResult(Ev.Result, Ev.IsError ?? false);
					Items.Add(Orphan);
				}
				break;
			}

			case ESessEvType.Usage:
				ApplyUsage(Ev);
				break;

			case ESessEvType.TurnEnd:
				ApplyTurnEnd();
				break;

			case ESessEvType.Err: {
				// 取消或中斷時，助手氣泡停在半途；先收尾，再顯示錯誤。
				if (Streaming is not null) {
					Streaming.MarkStreamEnded();
					Streaming = null;
				}
				var Msg = Ev.ErrMsg ?? Ev.Text ?? "";
				if (!str.IsNullOrWhiteSpace(Msg)) {
					Items.Add(new VmChatErrItem { Text = Msg });
				}
				break;
			}

			case ESessEvType.Todo:
				// 待辦清單是覆蓋式：投影器不直接持有 Todos 集合，交給回呼。
				TodoArrived?.Invoke(Ev.TodoJson);
				break;

			case ESessEvType.Compact:
				Items.Add(new VmChatInfoItem {
					Text = Todo.I18n($"上下文已壓縮（摘要 {Ev.Text?.Length ?? 0} 字）"),
				});
				break;

			case ESessEvType.Subagent: {
				// 子智能體只做「看得到」：名稱／狀態／提示詞摘要一行。
				var Name = Ev.SubagentId ?? Todo.I18n("子智能體");
				var State = Ev.SubagentState ?? "";
				var Summary = Ev.Text ?? "";
				Items.Add(new VmChatInfoItem {
					Text = Todo.I18n($"◈ {Name} · {State} {Summary}").Trim(),
				});
				break;
			}

			default:
				break;
		}
	}

	partial void ApplyUsage(SessEv Ev) {
		// 步級用量歸到當前輪最後一條助手項：指針直取，不掃清單（效-9）。
		if (LastAssistant is not null && Ev.InTokens is not null) {
			var K = (Ev.InTokens.Value + (Ev.OutTokens ?? 0)) / 1000.0;
			LastAssistant.UsageText = K >= 1
				? Todo.I18n($"用量 {K:0.#}K tok")
				: Todo.I18n($"用量 {Ev.InTokens + (Ev.OutTokens ?? 0)} tok");
		}
		UsageArrived?.Invoke(Ev);
	}

	partial void ApplyTurnEnd() {
		// 收掉串流殘留；一輪已結束，仍未拿到結果的工具只能是中斷，不能永遠顯示執行中。
		Streaming?.MarkStreamEnded();
		Streaming = null;
		MarkRunningToolsInterrupted(CurTurnStartId);
		FoldTurnProcess();
	}

	public partial void MarkUnfinishedToolsInterrupted() {
		MarkRunningToolsInterrupted(null);
	}

	/// <summary>
	/// 把執行中的工具卡轉成失敗；TurnId 非 null 時只處理該輪，null 表示整段歷史。
	/// 只用於「已確認沒有輪在跑」或「TurnEnd 已到」的情況。
	/// </summary>
	partial void MarkRunningToolsInterrupted(str? TurnId) {
		foreach (var Tool in Items.OfType<VmChatToolItem>()) {
			if (Tool.State != EToolState.Running) {
				continue;
			}
			if (TurnId is not null && Tool.TurnStartId != TurnId) {
				continue;
			}
			Tool.SetResult(Todo.I18n("工具執行被中斷，未取得結果。"), true);
		}
	}

	partial void FoldTurnProcess() {
		var Tid = CurTurnStartId;
		if (str.IsNullOrEmpty(Tid)) {
			return;
		}
		// 已有摘要行（重複 TurnEnd）就不再插。
		if (Items.OfType<VmChatProcessItem>().Any(One => One.TurnStartId == Tid)) {
			return;
		}
		var Tools = Items.OfType<VmChatToolItem>()
			.Where(One => One.TurnStartId == Tid)
			.ToList();
		if (Tools.Count == 0) {
			return;
		}
		var Idx = Items.IndexOf(Tools[0]);
		if (Idx < 0) {
			return;
		}
		foreach (var One in Tools) {
			One.Collapsed = true;
		}
		Items.Insert(Idx, new VmChatProcessItem {
			TurnStartId = Tid,
			Label = Todo.I18n($"已工作 · {Tools.Count} 步"),
		});
	}
}
