namespace Pryts.Ui.Views.Chat;

using Avalonia.Media;
using Pryts.Client.Infra.Tools;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

// 實現文件：只放各項目 Vm 的建構子、計算屬性與行為，聲明見 VmChatItem.cs。

public partial class VmChatUserItem {
	public partial VmChatUserItem() {
		Kind = EChatItemKind.User;
	}

	public partial void BeginEdit() {
		EditText = Text;
		IsEditing = true;
	}

	public partial void CancelEdit() {
		IsEditing = false;
	}

	public partial bool HasImages {
		get {
			return ImageCount > 0;
		}
	}

	public partial str ImageNote {
		get {
			return ImageCount > 0 ? Todo.I18n($"圖片 {ImageCount} 張") : "";
		}
	}

	public partial str DisplayText {
		get {
			return str.IsNullOrWhiteSpace(Text)
				? Todo.I18n("（僅圖片）")
				: Text;
		}
	}

	public partial str WrappedText {
		get {
			return Display.BreakLongRuns(DisplayText);
		}
	}
}

public partial class VmChatAssistantItem {
	public partial VmChatAssistantItem() {
		Kind = EChatItemKind.Assistant;
	}

	public partial str StreamingMark {
		get {
			return IsStreaming ? "▍" : "";
		}
	}

	public partial bool HasThinking {
		get {
			return !str.IsNullOrWhiteSpace(Thinking);
		}
	}

	public partial str DisplayText {
		get {
			return Text.Length == 0 && IsStreaming
				? "…"
				: Text;
		}
	}

	public partial str WrappedText {
		get {
			return Display.BreakLongRuns(DisplayText);
		}
	}

	[Doc("是否有正文；空字串或空白都算沒有。")]
	public partial bool HasBody {
		get {
			return !str.IsNullOrWhiteSpace(WrappedText);
		}
	}

	public partial IList<VmChatAction> BuildAssistantActions() {
		// 1: 每次讀取都依當下狀態現算，狀態後到時清單自然跟著更新。
		var actions = new List<VmChatAction>();
		if (HasThinking) {
			actions.Add(new VmChatAction {
				Kind = EChatActionKind.CopyThinking,
				Title = Todo.I18n("複製思考"),
				CopySource = () => Thinking,
			});
		}
		if (HasBody) {
			actions.Add(new VmChatAction {
				Kind = EChatActionKind.CopyReply,
				Title = Todo.I18n("複製回覆"),
				CopySource = () => Text,
			});
		}
		actions.Add(new VmChatAction { Kind = EChatActionKind.Delete, Title = Todo.I18n("刪除") });
		actions.Add(new VmChatAction { Kind = EChatActionKind.Regenerate, Title = Todo.I18n("重新生成") });
		if (!str.IsNullOrWhiteSpace(MetaText)) {
			actions.Add(new VmChatAction {
				Kind = EChatActionKind.Meta,
				Title = MetaText,
				IsEnabled = false,
			});
		}
		return actions;
	}

	public partial str ThinkingHeader {
		get {
			// DSH 的思考列: 圖標 + Think + 2px 分隔點 + 第一行預覽。
			// 箭頭另由 ThinkingChevron 控制並固定在列尾；預覽取快取，不在每次求值時重掃全文。
			var title = Todo.I18n("✦ 思考");
			var line = _ThinkingPreview;
			if (!ThinkingExpanded && line.Length > 0) {
				return $"{title}  ·  {line}";
			}
			if (!ThinkingExpanded && IsStreaming) {
				return $"{title}  ·  {Todo.I18n("進行中…")}";
			}
			return title;
		}
	}

	public partial str ThinkingChevron {
		get {
			return ThinkingExpanded ? "▾" : "▸";
		}
	}

	private partial void UpdateThinkingPreview(str Previous, str Value) {
		// 1: 清空或覆寫（非純追加）：一次算好首行快取與是否閉合。
		if (str.IsNullOrWhiteSpace(Value)) {
			_ThinkingPreview = "";
			_ThinkingFirstLineClosed = false;
			return;
		}
		var old = Previous ?? "";
		var isAppend = old.Length > 0 && Value.StartsWith(old, StringComparison.Ordinal);
		if (!isAppend) {
			_ThinkingPreview = CleanThinkingFirstLine(Value);
			_ThinkingFirstLineClosed = Value.IndexOf('\n') >= 0;
			return;
		}

		// 2: 首行已閉合（已出現換行）：後續追加不影響首行，維持快取。
		if (_ThinkingFirstLineClosed) {
			return;
		}

		// 3: 仍在首行：只處理新增片段；遇到換行時才一次算完整首行。
		var delta = Value[old.Length..];
		if (delta.IndexOf('\n') >= 0) {
			_ThinkingPreview = CleanThinkingFirstLine(Value);
			_ThinkingFirstLineClosed = true;
			return;
		}
		var cleaned = delta.Replace("**", "", StringComparison.Ordinal);
		// 粗體記號可能跨增量切成兩個 '*'；接合時把它們一併去掉。
		if (_ThinkingPreview.EndsWith("*", StringComparison.Ordinal)
			&& cleaned.StartsWith("*", StringComparison.Ordinal)) {
			_ThinkingPreview = _ThinkingPreview[..^1] + cleaned[1..];
		}
		else {
			_ThinkingPreview += cleaned;
		}
	}

	private static partial str CleanThinkingFirstLine(str Text) {
		if (str.IsNullOrWhiteSpace(Text)) {
			return "";
		}
		var newLine = Text.IndexOf('\n');
		var line = (newLine < 0 ? Text : Text[..newLine]).Trim();
		// 思考正文可能有 Markdown 粗體記號；預覽不需要這些符號，與 dsh 一致地清掉。
		return line.Replace("**", "", StringComparison.Ordinal);
	}

	public partial bool ShowThinkingBody {
		get {
			return HasThinking && ThinkingExpanded;
		}
	}

	public partial void ToggleThinking() {
		ThinkingExpanded = !ThinkingExpanded;
	}

	public partial void AppendText(str Delta) {
		if (str.IsNullOrEmpty(Delta)) {
			return;
		}
		// 逐段追加而不是每次整串重設：TextBlock 只需要重排尾部，長回覆才不會每來一個片段就重排全文。
		Text += Delta;
	}

	public partial void AppendThinking(str Delta) {
		if (str.IsNullOrEmpty(Delta)) {
			return;
		}
		Thinking += Delta;
	}

	public partial void MarkStreamEnded() {
		IsStreaming = false;
		// 空回覆不在氣泡裡塞佔位字：由 Vm 改成一條灰色提示行，
		// 否則會留下一顆看起來像灰色錯誤框的空氣泡。
	}
}

public partial class VmChatToolItem {
	public partial VmChatToolItem() {
		Kind = EChatItemKind.Tool;
	}

	public partial str ArgsDisplay {
		get {
			return Display.Truncate(ArgsJson, ChatStyles.ArgsPreviewMaxChars, out _);
		}
	}

	public partial str Title {
		get {
			return _Title;
		}
	}

	public partial str Summary {
		get {
			return _Summary;
		}
	}

	private partial void RefreshDisplay() {
		// 1: 標題與摘要都在輸入變更時算一次並快取；讀屬性不再重複解析 ArgsJson。
		_Title = ToolDisplay.TitleOf(Name);
		_Summary = ToolDisplay.SummaryOf(Name, ArgsJson);
	}

	public partial str StateText {
		get {
			return State switch {
				EToolState.Running => Todo.I18n("執行中"),
				EToolState.Ok => Todo.I18n("成功"),
				_ => Todo.I18n("失敗"),
			};
		}
	}

	public partial IBrush StateBrush {
		get {
			return State switch {
				EToolState.Running => ChatStyles.StateRunning,
				EToolState.Ok => ChatStyles.StateOk,
				_ => ChatStyles.StateFailed,
			};
		}
	}

	public partial bool IsRunning {
		get {
			return State == EToolState.Running;
		}
	}

	public partial bool IsFailed {
		get {
			return State == EToolState.Failed;
		}
	}

	public partial str ResultDisplay {
		get {
			var truncated = false;
			var text = Display.Truncate(Result, ChatStyles.ResultPreviewMaxChars, out truncated);
			return text + (truncated ? "\n" + Todo.I18n($"（已截斷，原文共 {Result.Length} 字）") : "");
		}
	}

	public partial str ResultHeader {
		get {
			return IsFailed
				? Todo.I18n("結果（失敗）")
				: Todo.I18n("結果");
		}
	}

	public partial bool HasElapsed {
		get {
			return ElapsedMs >= 0;
		}
	}

	public partial str ElapsedText {
		get {
			if (ElapsedMs < 0) {
				return "";
			}
			return ElapsedMs < 1000
				? $"{ElapsedMs} ms"
				: $"{ElapsedMs / 1000.0:0.0} s";
		}
	}

	public partial void SetResult(str? Content, bool IsError) {
		// 1: 先存正文，ResultDisplay 是由它推出來的。
		Result = Content ?? "";
		HasResult = true;

		// 2: 狀態只有兩種終態；失敗時連顏色與標題一起換，不讓人以為是成功輸出。
		State = IsError ? EToolState.Failed : EToolState.Ok;

		// 3: 結果不自動展開；訊息流保持一行一行，要看結果再點開整張卡。
		//    （狀態與耗時在標題列已經看得到，不必為了顯示成敗而展開正文。）
		ResultExpanded = false;
	}

	public partial void ToggleArgs() {
		ArgsExpanded = !ArgsExpanded;
	}

	public partial void ToggleResult() {
		ResultExpanded = !ResultExpanded;
	}

	public partial void ToggleCard() {
		// 卡與結果同一開關：整行點擊就是「看／不看這個工具做了甚麼」，兩者沒有理由分頭行動。
		CardExpanded = !CardExpanded;
		ResultExpanded = CardExpanded;
	}
}

public partial class VmChatErrItem {
	public partial VmChatErrItem() {
		Kind = EChatItemKind.Error;
	}
}

public partial class VmChatInfoItem {
	public partial VmChatInfoItem() {
		Kind = EChatItemKind.Info;
	}
}

public partial class VmChatTodoItem {
	public partial str Mark {
		get {
			return Done ? "✓" : "○";
		}
	}

	public partial IBrush MarkBrush {
		get {
			return Done ? ChatStyles.StateOk : AppTheme.TextMuted;
		}
	}
}

public partial class VmChatToolItem {
	[Doc("結果區的顯示條件；複合運算放在這裡，綁定端只看到一個布林。")]
	public partial bool ShowResult {
		get {
			return ResultExpanded && HasResult;
		}
	}
}

public partial class VmChatToolItem {
	[Doc("折疊指示符；展開時朝下，收起時朝右。")]
	public partial bool ShowBody {
		get {
			return CardExpanded && HasResult;
		}
	}

	public partial str HeaderGlyph {
		get {
			return CardExpanded ? "▾" : "▸";
		}
	}
}

public partial class VmChatProcessItem {
	public partial VmChatProcessItem() {
		Kind = EChatItemKind.Info;
	}
}
