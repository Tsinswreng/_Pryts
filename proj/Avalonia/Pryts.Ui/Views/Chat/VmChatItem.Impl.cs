namespace Pryts.Ui.Views.Chat;

using Avalonia.Media;
using LiveMarkdown.Avalonia;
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

	[Doc("助手正文的 Markdown 串流建構器；與項目同壽命，跨視圖重建仍保留內容。")]
	readonly ObservableStringBuilder _MarkdownBuilder = new();

	public partial ObservableStringBuilder MarkdownBuilder => _MarkdownBuilder;

	private partial void SyncMarkdownBuilder(str Previous, str Value) {
		// 1: 串流／追加：新文字只是舊文字延長，只把新增片段送進 builder，
		//    讓 MarkdownRenderer 走增量更新而不是整份重解析。
		if (Value.StartsWith(Previous, StringComparison.Ordinal)) {
			if (Value.Length > Previous.Length) {
				MarkdownBuilder.Append(Value[Previous.Length..]);
			}
			return;
		}

		// 2: 歷史回覆、重新生成或截斷把整段換掉：builder 沒有 SetText，只能清空再重填。
		MarkdownBuilder.Clear();
		if (Value.Length > 0) {
			MarkdownBuilder.Append(Value);
		}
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
			// DSH 的思考列: 圖標 + Think + 2px 分隔點 + 預覽。
			// 串流中折疊時看最後一個非空行的尾端（讓使用者看到正在產生的最新內容）；
			// 串流完成後改回首行預覽。兩者都取增量維護的快取，不在求值時重掃全文。
			var title = Todo.I18n("✦ 思考");
			if (!ThinkingExpanded) {
				if (IsStreaming) {
					if (_ThinkingTailPreview.Length > 0) {
						var tail = _ThinkingTailPreviewTruncated
							? "…" + _ThinkingTailPreview
							: _ThinkingTailPreview;
						return $"{title}  ·  {tail}";
					}
					return $"{title}  ·  {Todo.I18n("進行中…")}";
				}
				if (_ThinkingPreview.Length > 0) {
					return $"{title}  ·  {_ThinkingPreview}";
				}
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
		// 1: 清空：首行與尾部快取一起歸零。
		if (str.IsNullOrWhiteSpace(Value)) {
			_ThinkingPreview = "";
			_ThinkingFirstLineClosed = false;
			ResetThinkingTailState();
			return;
		}
		var old = Previous ?? "";
		var isAppend = old.Length > 0 && Value.StartsWith(old, StringComparison.Ordinal);
		if (!isAppend) {
			// 覆寫（初始片段、完整思考覆蓋）：首行與尾部各重算一次。
			_ThinkingPreview = CleanThinkingFirstLine(Value);
			_ThinkingFirstLineClosed = Value.IndexOf('\n') >= 0;
			RebuildThinkingTail(Value);
			return;
		}

		var delta = Value[old.Length..];
		// 2: 首行已閉合（已出現換行）：後續追加不影響首行，維持快取；尾部仍要更新。
		if (!_ThinkingFirstLineClosed) {
			// 3: 仍在首行：只處理新增片段；遇到換行時才一次算完整首行。
			if (delta.IndexOf('\n') >= 0) {
				_ThinkingPreview = CleanThinkingFirstLine(Value);
				_ThinkingFirstLineClosed = true;
			}
			else {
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
		}
		// 4: 尾部預覽只攤銷新增片段。
		UpdateThinkingTail(delta);
	}

	private partial void UpdateThinkingTail(str Delta) {
		if (str.IsNullOrEmpty(Delta)) {
			return;
		}
		var start = 0;
		while (true) {
			var nl = Delta.IndexOf('\n', start);
			if (nl < 0) {
				AppendThinkingTailSegment(Delta[start..]);
				break;
			}
			AppendThinkingTailSegment(Delta[start..nl]);
			CloseThinkingTailLine();
			start = nl + 1;
		}
		PromoteThinkingTailLine();
	}

	private partial void RebuildThinkingTail(str Value) {
		ResetThinkingTailState();
		UpdateThinkingTail(Value);
	}

	private partial void ResetThinkingTailState() {
		ResetThinkingTailLine();
		_ThinkingTailPreview = "";
		_ThinkingTailPreviewTruncated = false;
	}

	private partial void ResetThinkingTailLine() {
		_ThinkingTailCurLine = "";
		_ThinkingTailCurTruncated = false;
		_ThinkingTailCurHasContent = false;
		_ThinkingTailPendingStar = false;
	}

	private partial void AppendThinkingTailSegment(str Segment) {
		var i = 0;
		// 1: 上一段結尾落單的 '*' 與這一段開頭配對：開頭是 '*' 就消去一對，
		//    否則把那顆星補回輸出（它不是粗體的一部分）。
		if (_ThinkingTailPendingStar) {
			if (Segment.Length > 0 && Segment[0] == '*') {
				i = 1;
			}
			else {
				AppendThinkingTailCur("*");
			}
			_ThinkingTailPendingStar = false;
		}

		// 2: 逐段掃描：`**` 成對消去；結尾單獨一顆星先暫存等下一段判定。
		var runStart = i;
		while (i < Segment.Length) {
			if (Segment[i] != '*') {
				i++;
				continue;
			}
			if (i + 1 < Segment.Length && Segment[i + 1] == '*') {
				if (i > runStart) {
					AppendThinkingTailCur(Segment[runStart..i]);
				}
				i += 2;
				runStart = i;
				continue;
			}
			if (i + 1 == Segment.Length) {
				if (i > runStart) {
					AppendThinkingTailCur(Segment[runStart..i]);
				}
				_ThinkingTailPendingStar = true;
				runStart = Segment.Length;
				break;
			}
			i++;
		}
		if (runStart < Segment.Length) {
			AppendThinkingTailCur(Segment[runStart..]);
		}
	}

	private partial void AppendThinkingTailCur(str Text) {
		if (str.IsNullOrEmpty(Text)) {
			return;
		}
		if (!str.IsNullOrWhiteSpace(Text)) {
			_ThinkingTailCurHasContent = true;
		}
		_ThinkingTailCurLine += Text;
		var max = ChatStyles.ThinkingTailPreviewMaxChars;
		if (_ThinkingTailCurLine.Length > max) {
			_ThinkingTailCurLine = SafeTailChars(_ThinkingTailCurLine, max);
			_ThinkingTailCurTruncated = true;
		}
	}

	private partial void CloseThinkingTailLine() {
		// 行尾仍落單的 '*' 屬於這一行本身（粗體不跨行配對）：補回再升級。
		if (_ThinkingTailPendingStar) {
			_ThinkingTailPendingStar = false;
			AppendThinkingTailCur("*");
		}
		PromoteThinkingTailLine();
		ResetThinkingTailLine();
	}

	private partial void PromoteThinkingTailLine() {
		if (!_ThinkingTailCurHasContent) {
			return;
		}
		var line = _ThinkingTailCurLine.Trim();
		if (line.Length == 0) {
			return;
		}
		_ThinkingTailPreview = line;
		_ThinkingTailPreviewTruncated = _ThinkingTailCurTruncated;
	}

	private static partial str SafeTailChars(str Text, i32 MaxChars) {
		if (MaxChars <= 0) {
			return "";
		}
		if (Text.Length <= MaxChars) {
			return Text;
		}
		var start = Text.Length - MaxChars;
		// 不把 UTF-16 代理對切一半：起點落在低位代理時往前多取一個字元。
		if (start > 0 && char.IsLowSurrogate(Text[start])) {
			start--;
		}
		return Text[start..];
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
