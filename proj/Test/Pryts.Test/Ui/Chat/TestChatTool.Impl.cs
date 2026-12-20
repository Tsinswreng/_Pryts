using Avalonia.Controls;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatTool 分片的實現，聲明見 TestChatTool.cs。

public partial class TestVmChat {
	public partial void RegisterChatTool() {
		this.AddTestCase(nameof(Chat_ToolCard_TransitionsToFailed), Chat_ToolCard_TransitionsToFailed!);
		this.AddTestCase(nameof(Chat_ToolCard_TogglesArgsAndResult), Chat_ToolCard_TogglesArgsAndResult!);
		this.AddTestCase(nameof(Chat_ToolRow_TitleAndSummary), Chat_ToolRow_TitleAndSummary!);
		this.AddTestCase(nameof(Chat_Assistant_ThinkingPreviewAndActions), Chat_Assistant_ThinkingPreviewAndActions!);
		this.AddTestCase(nameof(Chat_Assistant_ActionsTrackStreaming), Chat_Assistant_ActionsTrackStreaming!);
		this.AddTestCase(nameof(Chat_Assistant_StreamingChangeNotifiesDerived), Chat_Assistant_StreamingChangeNotifiesDerived!);
		this.AddTestCase(nameof(Chat_Assistant_ThinkingPreviewIncremental), Chat_Assistant_ThinkingPreviewIncremental!);
		this.AddTestCase(nameof(Chat_Assistant_ThinkingStreamingPreview), Chat_Assistant_ThinkingStreamingPreview!);
		this.AddTestCase(nameof(Chat_Assistant_ThinkingTailChunkAndWidth), Chat_Assistant_ThinkingTailChunkAndWidth!);
		this.AddTestCase(nameof(Chat_Assistant_MarkdownBuilderSync), Chat_Assistant_MarkdownBuilderSync!);
		this.AddTestCase(nameof(Chat_TranscriptScrollPolicy_DisablesFocusBringIntoView), Chat_TranscriptScrollPolicy_DisablesFocusBringIntoView!);
		this.AddTestCase(nameof(Chat_ImageSniff_RecognizesMagicBytes), Chat_ImageSniff_RecognizesMagicBytes!);
	}

	public partial async Task<nil> Chat_ToolRow_TitleAndSummary(obj? O) {
		var T = Assert.IsTrue;

		// 1: skill 行顯示「載入技能 · 技能名」，不再只有原始工具名。
		var Skill = new VmChatToolItem {
			Name = "skill",
			ArgsJson = """{"name":"tsinswreng-ui-design"}""",
		};
		T(Skill.Title == Todo.I18n("載入技能"), $"skill 的標題應為載入技能，實際 '{Skill.Title}'");
		T(Skill.Summary == "tsinswreng-ui-design", $"skill 摘要應是技能名，實際 '{Skill.Summary}'");

		// 2: bash 有 description 用 description，舊事件沒有 description 才退回 command 第一行。
		var Bash = new VmChatToolItem {
			Name = "bash",
			ArgsJson = """{"description":"Read app theme color declarations","command":"cat foo"}""",
		};
		T(Bash.Title == Todo.I18n("運行命令"), $"bash 的標題應為運行命令，實際 '{Bash.Title}'");
		T(Bash.Summary == "Read app theme color declarations", $"bash 摘要應取 description，實際 '{Bash.Summary}'");
		var OldBash = new VmChatToolItem {
			Name = "bash",
			ArgsJson = """{"command":"echo hi"}""",
		};
		T(OldBash.Summary == "echo hi", $"缺 description 時應退回 command，實際 '{OldBash.Summary}'");

		// 3: 檔類工具取路徑，不各自再寫一套摘要規則。
		var Read = new VmChatToolItem {
			Name = "read",
			ArgsJson = """{"path":"src/a.cs"}""",
		};
		T(Read.Title == Todo.I18n("讀取檔案"), $"read 的標題應為讀取檔案，實際 '{Read.Title}'");
		T(Read.Summary == "src/a.cs", $"read 摘要應為路徑，實際 '{Read.Summary}'");

		// 4: 變更 Name／ArgsJson 後快取標題與摘要要跟著更新，不能留下舊值。
		Read.Name = "bash";
		Read.ArgsJson = """{"description":"Run tests","command":"dotnet test"}""";
		T(Read.Title == Todo.I18n("運行命令"), $"改名後標題應更新，實際 '{Read.Title}'");
		T(Read.Summary == "Run tests", $"改 ArgsJson 後摘要應更新，實際 '{Read.Summary}'");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ActionsTrackStreaming(obj? O) {
		var T = Assert.IsTrue;
		var Item = new VmChatAssistantItem { ThinkingExpanded = true };
		var Changed = new List<str>();
		Item.PropertyChanged += (_, E) => {
			if (E.PropertyName is not null) {
				Changed.Add(E.PropertyName);
			}
		};

		// 1: 空氣泡：尚無思考／正文，所以沒有複製動作；刪除與重新生成一直在。
		T(!Item.Actions.Any(x => x.Kind == EChatActionKind.CopyThinking), "空氣泡不該有複製思考");
		T(!Item.Actions.Any(x => x.Kind == EChatActionKind.CopyReply), "空氣泡不該有複製回覆");
		T(Item.Actions.Any(x => x.Kind == EChatActionKind.Delete), "應一直有刪除動作");
		T(Item.Actions.Any(x => x.Kind == EChatActionKind.Regenerate), "應一直有重新生成動作");

		// 2: 思考稍後才到：動作明細要跟著出現，且 Thinking 變更要通知 ShowThinkingBody 等衍生屬性。
		Item.Thinking = "**思考**\n第二行";
		T(Changed.Contains(nameof(VmChatAssistantItem.ShowThinkingBody)), "Thinking 變更應通知 ShowThinkingBody");
		T(Changed.Contains(nameof(VmChatAssistantItem.Actions)), "Thinking 變更應通知 Actions");
		T(Item.ShowThinkingBody, "展開狀態下思考正文應可見");
		T(Item.ThinkingHeader.Contains("思考", StringComparison.Ordinal), $"預覽應為思考，實際 '{Item.ThinkingHeader}'");
		T(!Item.ThinkingHeader.Contains("**", StringComparison.Ordinal), "預覽應移除 Markdown 粗體記號");
		var CopyThinking = Item.Actions.FirstOrDefault(x => x.Kind == EChatActionKind.CopyThinking);
		T(CopyThinking?.CopySource?.Invoke() == Item.Thinking, "複製思考來源應為當下 Thinking");

		// 3: 正文稍後才到；複製來源必須讀當下最新正文，不是建動作時的舊值。
		Item.Text = "正文";
		var CopyReply = Item.Actions.FirstOrDefault(x => x.Kind == EChatActionKind.CopyReply);
		T(CopyReply?.CopySource?.Invoke() == "正文", "複製回覆來源應為當下正文");
		Item.Text += "更新";
		T(CopyReply?.CopySource?.Invoke() == "正文更新", $"複製來源應讀最新正文，實際 '{CopyReply?.CopySource?.Invoke()}'");
		T(Item.CopyContent == "正文更新", $"CopyContent 應為最新正文，實際 '{Item.CopyContent}'");
		T(Changed.Contains(nameof(VmChatAssistantItem.CopyContent)), "正文變更應通知 CopyContent");

		// 4: 用量與時間最晚到：動作明細也要出現 Meta 列。
		Item.UsageText = "用量 12 tok";
		Item.TimeText = "12:00";
		var Meta = Item.Actions.FirstOrDefault(x => x.Kind == EChatActionKind.Meta);
		T(Meta is not null, "用量時間到達後應有 Meta 動作");
		T(Meta is not null && Meta.Title == Item.MetaText, "Meta 標題應等於 MetaText");
		T(Meta is not null && !Meta.IsEnabled, "Meta 動作不可點");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_StreamingChangeNotifiesDerived(obj? O) {
		var T = Assert.IsTrue;
		var Item = new VmChatAssistantItem { IsStreaming = true };
		var Changed = new List<str>();
		Item.PropertyChanged += (_, E) => {
			if (E.PropertyName is not null) {
				Changed.Add(E.PropertyName);
			}
		};
		Item.MarkStreamEnded();
		T(Changed.Contains(nameof(VmChatAssistantItem.WrappedText)), "IsStreaming 變更應通知 WrappedText");
		T(Changed.Contains(nameof(VmChatAssistantItem.HasBody)), "IsStreaming 變更應通知 HasBody");
		T(Changed.Contains(nameof(VmChatAssistantItem.ShowActions)), "IsStreaming 變更應通知 ShowActions");
		T(Changed.Contains(nameof(VmChatAssistantItem.Actions)), "IsStreaming 變更應通知 Actions");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ThinkingPreviewIncremental(obj? O) {
		var T = Assert.IsTrue;
		var Item = new VmChatAssistantItem { Text = "正文" };
		// 1: 逐段追加思考：首行未閉合時累加預覽，跨增量拆開的粗體記號也要被清掉。
		Item.AppendThinking("*");
		Item.AppendThinking("*標");
		Item.AppendThinking("題**");
		T(Item.ThinkingHeader.Contains("標題", StringComparison.Ordinal), $"預覽應含標題，實際 '{Item.ThinkingHeader}'");
		T(!Item.ThinkingHeader.Contains("**", StringComparison.Ordinal), "跨增量的粗體記號應被清掉");
		// 2: 換行閉合首行後，後續增量不得改變首行預覽。
		Item.AppendThinking("\n第二行");
		var Preview = Item.ThinkingHeader;
		Item.AppendThinking("再追加");
		T(Item.ThinkingHeader == Preview, "首行閉合後追加內容不應重算首行預覽");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ThinkingStreamingPreview(obj? O) {
		var T = Assert.IsTrue;
		var Item = new VmChatAssistantItem { IsStreaming = true };

		// 1: 串流中折疊：標頭跟隨最後一個非空行，而不是停在首行。
		Item.AppendThinking("第一行");
		T(Item.ThinkingHeader.Contains("第一行", StringComparison.Ordinal), $"串流中應顯示最新行，實際 '{Item.ThinkingHeader}'");
		Item.AppendThinking("\n第二");
		T(Item.ThinkingHeader.Contains("第二", StringComparison.Ordinal), $"換行後應顯示新行，實際 '{Item.ThinkingHeader}'");
		T(!Item.ThinkingHeader.Contains("第一行", StringComparison.Ordinal), "換行後標頭不應停在首行");
		Item.AppendThinking("行尾");
		T(Item.ThinkingHeader.Contains("第二行尾", StringComparison.Ordinal), $"標頭應跟隨最新尾部，實際 '{Item.ThinkingHeader}'");
		// 行尾空白／空行不應把最後一個非空行蓋掉。
		Item.AppendThinking("\n");
		T(Item.ThinkingHeader.Contains("第二行尾", StringComparison.Ordinal), "端點換行後仍應顯示最後非空行");

		// 2: 展開時標頭只顯示標題，正文仍是完整 Thinking。
		Item.ThinkingExpanded = true;
		T(!Item.ThinkingHeader.Contains("第二行尾", StringComparison.Ordinal), "展開時標頭不應塞尾部預覽");
		T(Item.ShowThinkingBody, "展開且有思考時應顯示正文");
		T(Item.Thinking == "第一行\n第二行尾\n", $"Thinking 正文不應被預覽改寫，實際 '{Item.Thinking}'");
		Item.ThinkingExpanded = false;
		T(Item.ThinkingHeader.Contains("第二行尾", StringComparison.Ordinal), "收起後應恢復尾部預覽");

		// 3: 串流完成後，折疊單行改回首行預覽。
		Item.MarkStreamEnded();
		T(!Item.IsStreaming, "串流應已結束");
		T(Item.ThinkingHeader.Contains("第一行", StringComparison.Ordinal), $"完成後應回首行，實際 '{Item.ThinkingHeader}'");
		T(!Item.ThinkingHeader.Contains("第二行尾", StringComparison.Ordinal), "完成後不應再顯示尾部預覽");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ThinkingTailChunkAndWidth(obj? O) {
		var T = Assert.IsTrue;
		var Item = new VmChatAssistantItem { IsStreaming = true };

		// 1: `**` 跨增量切成兩個片段，仍應成對消去。
		Item.AppendThinking("前");
		Item.AppendThinking("*");
		Item.AppendThinking("*粗");
		Item.AppendThinking("體**後尾");
		T(!Item.ThinkingHeader.Contains("**", StringComparison.Ordinal), $"粗體記號應被清掉，實際 '{Item.ThinkingHeader}'");
		T(Item.ThinkingHeader.Contains("粗體後尾", StringComparison.Ordinal), $"尾部預覽應保留粗體內容，實際 '{Item.ThinkingHeader}'");

		// 2: 最後一行超寬：顯示最新尾端並加省略號前綴，不把整段長行塞進標頭。
		var LongPrefix = new string('a', 200);
		Item.AppendThinking("\n" + LongPrefix + "最新尾端");
		T(Item.ThinkingHeader.Contains("最新尾端", StringComparison.Ordinal), $"超寬行應優先顯示最新尾端，實際 '{Item.ThinkingHeader}'");
		T(!Item.ThinkingHeader.Contains(LongPrefix, StringComparison.Ordinal), "超寬行不應把整段長行塞進標頭");
		T(Item.ThinkingHeader.Contains("…", StringComparison.Ordinal), $"截去開頭的尾端預覽應加省略號前綴，實際 '{Item.ThinkingHeader}'");

		// 3: 長行繼續追加時尾部快取仍會更新，且不會重新出現粗體記號。
		Item.AppendThinking("*");
		Item.AppendThinking("*新");
		T(!Item.ThinkingHeader.Contains("**", StringComparison.Ordinal), "長行跨片段粗體記號也應清掉");
		T(Item.ThinkingHeader.Contains("最新尾端新", StringComparison.Ordinal), $"長行追加後仍應看見最新尾端，實際 '{Item.ThinkingHeader}'");
		return NIL;
	}

	public partial async Task<nil> Chat_TranscriptScrollPolicy_DisablesFocusBringIntoView(obj? O) {
		var T = Assert.IsTrue;
		var Sv = new ScrollViewer();
		ViewChat.DisableBringIntoViewOnFocusChange(Sv);
		T(!ScrollViewer.GetBringIntoViewOnFocusChange(Sv), "實際 ScrollViewer 的焦點變更自動 BringIntoView 應被關掉");
		return NIL;
	}

	public partial async Task<nil> Chat_ImageSniff_RecognizesMagicBytes(obj? O) {
		var T = Assert.IsTrue;
		T(ViewChat.SniffImageMediaType([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) == "image/png", "PNG 魔數應判為 image/png");
		T(ViewChat.SniffImageMediaType([0xFF, 0xD8, 0xFF, 0xE0]) == "image/jpeg", "JPEG 魔數應判為 image/jpeg");
		T(ViewChat.SniffImageMediaType([0x47, 0x49, 0x46, 0x38, 0x39, 0x61]) == "image/gif", "GIF89a 應判為 image/gif");
		T(ViewChat.SniffImageMediaType([0x52, 0x49, 0x46, 0x46, 0, 0, 0, 0, 0x57, 0x45, 0x42, 0x50]) == "image/webp", "RIFF…WEBP 應判為 image/webp");
		T(ViewChat.SniffImageMediaType([0x00, 0x01, 0x02, 0x03]) is null, "未知魔數應回 null，不假裝是圖片");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ThinkingPreviewAndActions(obj? O) {
		var T = Assert.IsTrue;
		var LongLine = new string('x', 80);
		var Item = new VmChatAssistantItem { Thinking = LongLine + "\nsecond line" };

		// 1: 預覽由 TextBlock 依實際寬度省略，不在 60 字處先手動截掉。
		T(Item.ThinkingHeader.Contains(LongLine, StringComparison.Ordinal), "思考預覽不應手動截在 60 字");
		T(!Item.ThinkingHeader.Contains("▸", StringComparison.Ordinal), "箭頭應由獨立控件顯示");

		// 2: 只有思考、尚無正文時底部操作列收起；一旦有正文，即使有思考也要留就地複製入口。
		T(!Item.ShowActions, "只有思考、尚無正文時底部操作列應收起");
		Item.Text = "正文";
		T(Item.ShowActions, "有正文時即使有思考，底部操作列仍應顯示（正文複製入口不可被藏掉）");
		var BodyOnly = new VmChatAssistantItem { Text = "只有正文" };
		T(BodyOnly.ShowActions, "沒有思考的助手正文仍應顯示底部操作列");

		// 2.5: 助手複製來源是原始 Markdown，不是渲染後的純文字。
		var Raw = new VmChatAssistantItem { Text = "# 原始標題\n\n**粗體**" };
		T(Raw.CopyContent == Raw.Text, "CopyContent 應保留原始 Markdown");
		var RawCopyReply = Raw.Actions.FirstOrDefault(x => x.Kind == EChatActionKind.CopyReply);
		T(RawCopyReply?.CopySource?.Invoke() == Raw.Text, "複製回覆動作應回傳原始 Markdown");

		// 3: 箭頭狀態跟隨展開。
		T(Item.ThinkingChevron == "▸", "預設收起時箭頭應朝右");
		Item.ThinkingExpanded = true;
		T(Item.ThinkingChevron == "▾", "展開後箭頭應朝下");
		return NIL;
	}

	public partial async Task<nil> Chat_ToolCard_TransitionsToFailed(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();

		// 1: 用戶訊息 → 工具調用 → 失敗結果 → 輪次結束。
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "{\"x\":1}" };
		var Evs = new List<SessEv> {
			SessEvMk.UserMsg("跑工具"),
			SessEvMk.ToolCallEv(Call),
			SessEvMk.ToolResultEv(Call, new ToolOut { Content = "參數不合法：缺少 x", IsError = true }),
			SessEvMk.TurnEnd(SvcStopReason.EndTurn),
		};
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			foreach (var Ev in Evs) {
				await Sink!.OnEv(Ev, Ct);
			}
			return SvcStopReason.EndTurn;
		};

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.SendAsync("跑工具", CT.None);

		// 2: 一張工具卡片，狀態已從「執行中」轉成「失敗」。
		var Cards = Vm.Items.OfType<VmChatToolItem>().ToList();
		T(Cards.Count == 1, $"應有 1 張工具卡片，實際 {Cards.Count}");
		var Card = Cards[0];
		T(Card.ToolCallId == "c1", "卡片應記住調用 id");
		T(Card.Name == "echo", "卡片應顯示工具名");
		T(Card.State == EToolState.Failed, $"狀態應為失敗，實際 {Card.State}");
		T(Card.HasResult, "應有結果");
		T(Card.Result.Contains("參數不合法", StringComparison.Ordinal), "結果正文應原樣保留");
		T(Card.IsFailed, "IsFailed 應為真");
		T(Card.StateText == Todo.I18n("失敗"), $"狀態文字應為失敗，實際 '{Card.StateText}'");
		T(ReferenceEquals(Card.StateBrush, ChatStyles.StateFailed), "狀態顏色應是失敗色");
		return NIL;
	}

	public partial async Task<nil> Chat_ToolCard_TogglesArgsAndResult(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Call = new ToolCall { Id = "c2", Name = "echo", ArgsJson = "{\"y\":2}" };
		var Evs = new List<SessEv> {
			SessEvMk.ToolCallEv(Call),
			SessEvMk.ToolResultEv(Call, new ToolOut { Content = "ok" }),
		};
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			foreach (var Ev in Evs) {
				await Sink!.OnEv(Ev, Ct);
			}
			return SvcStopReason.EndTurn;
		};

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.SendAsync("跑", CT.None);

		var Card = Vm.Items.OfType<VmChatToolItem>().Single();
		// 1: 預設全收起：訊息流是一行一行的，要看再點開（與 DSH 的行形態一致）。
		T(!Card.ArgsExpanded, "參數預設應收起");
		T(!Card.ResultExpanded, "結果預設應收起");
		T(Card.ArgsDisplay.Contains("\"y\":2", StringComparison.Ordinal), "參數文字應可取得");

		// 2: 切換後狀態翻轉。
		Card.ToggleArgs();
		T(Card.ArgsExpanded, "切換後參數應展開");
		Card.ToggleResult();
		T(Card.ResultExpanded, "切換後結果應展開");
		Card.ToggleArgs();
		T(!Card.ArgsExpanded, "再切換一次應回到收起");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_MarkdownBuilderSync(obj? O) {
		var T = Assert.IsTrue;

		// 1: 串流增量：每次 AppendText 延長 Text，builder 只做一次 Append（版本 +1），不是整份重建。
		var Item = new VmChatAssistantItem();
		T(Item.MarkdownBuilder.Length == 0, "初始 MarkdownBuilder 應為空");
		Item.AppendText("# 標題\n\n");
		Item.AppendText("**粗體** 與 `code`");
		T(Item.MarkdownBuilder.ToString() == Item.Text, "builder 內容應與 Text 同步");
		var Before = Item.MarkdownBuilder.Version;
		Item.AppendText("\n\n```csharp\nvar x = 1;\n```");
		T(
			Item.MarkdownBuilder.Version == Before + 1,
			$"增量追加應只 Append 一次，版本從 {Before} 到 {Item.MarkdownBuilder.Version}"
		);
		T(Item.MarkdownBuilder.ToString() == Item.Text, "追加後 builder 內容應與 Text 同步");

		// 2: 歷史回放／完整回覆覆蓋：初始化時 Text 一次帶入，builder 重填。
		var History = new VmChatAssistantItem {
			Text = "# 歷史\n\n| A | B |\n|---|---|\n| 1 | 2 |",
		};
		T(History.MarkdownBuilder.ToString() == History.Text, "歷史訊息載入後 builder 應有完整內容");

		// 3: 重新生成／截斷：builder 清空後重填；清空成空字串也要同步。
		History.Text = "較短的回覆";
		T(History.MarkdownBuilder.ToString() == "較短的回覆", "整段覆寫後 builder 應同步新內容");
		History.Text = "";
		T(History.MarkdownBuilder.Length == 0, "清空 Text 後 builder 也應為空");
		History.Text = "最後";
		T(History.MarkdownBuilder.ToString() == "最後", "清空後重填應恢復同步");
		return NIL;
	}
}
