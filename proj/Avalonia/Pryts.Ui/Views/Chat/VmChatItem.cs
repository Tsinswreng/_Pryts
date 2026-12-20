namespace Pryts.Ui.Views.Chat;

using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using LiveMarkdown.Avalonia;
using Pryts.Client.Infra.Tools;
using Tsinswreng.CsCore;

[Doc("對話流中一項的種類；視圖據此選版式，測試據此斷言。")]
public enum EChatItemKind {
	[Doc("用戶訊息。")]
	User,
	[Doc("助手訊息（可能正在串流）。")]
	Assistant,
	[Doc("工具調用卡片。")]
	Tool,
	[Doc("錯誤。")]
	Error,
	[Doc("系統提示（壓縮、輪次結束等）。")]
	Info,
}

[Doc("工具卡片的狀態。")]
public enum EToolState {
	[Doc("已開始執行，尚無結果。")]
	Running,
	[Doc("執行成功。")]
	Ok,
	[Doc("執行失敗；結果正文是給人看的錯誤說明。")]
	Failed,
}

[Doc("助手操作選單的一項動作種類；View 依此決定點擊語義。")]
public enum EChatActionKind {
	[Doc("複製思考內容。")]
	CopyThinking,
	[Doc("複製回覆正文。")]
	CopyReply,
	[Doc("刪除所屬輪次。")]
	Delete,
	[Doc("重新生成最後一回覆。")]
	Regenerate,
	[Doc("只作資訊顯示的用量／時間列（不可點）。")]
	Meta,
}

[Doc("助手操作選單的一項呈現資料；由助手項的狀態現算，View 只負責渲染。")]
public partial class VmChatAction {
	[Doc("動作種類；決定 View 點擊時要做的命令。")]
	public EChatActionKind Kind { get; set; }

	[Doc("選單顯示文字（已本地化）。")]
	public str Title { get; set; } = "";

	[Doc("是否可點；用量／時間資訊列為 false。")]
	public bool IsEnabled { get; set; } = true;

	[Doc("複製動作的內容來源；點擊時才呼叫，故拿到的是當下最新文字而不是建單時的快照。")]
	public Func<str>? CopySource { get; set; }
}

[Doc($$"""
對話流中一項的基類。

*為何用一個基類＋幾個具體子類*: 版式差異大（氣泡、卡片、錯誤框），但列表要放在同一個
{{nameof(IList<>)}} 裡；用型別分支比在單一類上堆一堆「哪種才有值」的欄位乾淨。

*為何屬性都在這裡宣告*: 綁定是逐項建立的（`ItemTemplate` 每次給一個實例），
故每個實例自己帶通知；不共用一份「當前選中項」的狀態。
""")]
public abstract partial class VmChatItem : ObservableObject {
	[Doc("項目種類；建立後不變。")]
	public EChatItemKind Kind { get; set; }

	[Doc("對應的會話事件 id；編輯重發要靠它截斷。")]
	public str EvId { get; set; } = "";

	[Doc("所屬那一輪的 TurnStart 事件 id；刪除訊息要刪整輪。")]
	public str TurnStartId { get; set; } = "";

	[Doc("過程行是否被整輪折疊收起；只對工具行有意義。")]
	public bool Collapsed {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ShowRow));
			}
		}
	}

	[Doc("這一行現在是否可見；折疊收起時為假。")]
	public virtual bool ShowRow => !Collapsed;

	[Doc("是否顯示正常內容（非編輯模式）；操作列靠它隱藏。")]
	public virtual bool ShowDisplay => true;

	[Doc("是否顯示訊息底部的操作列。預設跟隨 ShowDisplay；助手只在有正文時顯示，避免純思考的過程行白佔一列。")]
	public virtual bool ShowActions => ShowDisplay;

	[Doc("本項可複製的當前文字；用戶為訊息文字，助手為當前正文。底部操作列點擊時才讀取，避免捕獲建立控件時的快照。")]
	public virtual str CopyContent => "";

	[Doc("本項可用的動作清單；預設為空，助手覆寫成隨串流狀態變化的清單。")]
	public virtual IList<VmChatAction> Actions => [];

	[Doc("行首圖標：助手／用戶／工具各自不同。")]
	public virtual str Glyph => "•";

	[Doc("本輪用量摘要（例如「用量 12.3K tok」）；沒有時為空。")]
	public str UsageText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(MetaText));
				OnPropertyChanged(nameof(Actions));
			}
		}
	} = "";

	[Doc("底部右側文字：有用量時「用量 … · 時間」，否則只有時間。")]
	public str MetaText => str.IsNullOrWhiteSpace(UsageText)
		? TimeText
		: $"{UsageText} · {TimeText}";

	[Doc("事件時刻的顯示文字（HH:mm）；串流補上時要通知底部操作列。")]
	public str TimeText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(TimeText));
				OnPropertyChanged(nameof(MetaText));
				OnPropertyChanged(nameof(Actions));
			}
		}
	} = "";
}

[Doc("用戶訊息氣泡。")]
public partial class VmChatUserItem : VmChatItem {
	[Doc("建構子：把種類固定成用戶訊息。")]
	public partial VmChatUserItem();

	[Doc("用戶文字；可為空（只帶圖片時）。")]
	public str Text {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(DisplayText));
				// WrappedText 是衍生值；歷史回放時先建空氣泡再填字，少了這一行文字永遠不會出現。
				OnPropertyChanged(nameof(WrappedText));
				OnPropertyChanged(nameof(CopyContent));
			}
		}
	} = "";

	[Doc("隨訊息送出的圖片張數；只顯示張數，不在氣泡裡解碼縮圖。")]
	public i32 ImageCount {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ImageNote));
				OnPropertyChanged(nameof(HasImages));
			}
		}
	}

	[Doc("是否處於就地編輯模式。")]
	public bool IsEditing {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ShowDisplay));
				OnPropertyChanged(nameof(ShowActions));
			}
		}
	}

	[Doc("編輯中的文字。")]
	public str EditText {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("是否顯示正常內容；編輯中為 false。")]
	public override bool ShowDisplay => !IsEditing;

	[Doc("進入編輯模式，帶入原文字。")]
	public partial void BeginEdit();

	[Doc("取消編輯，恢復顯示。")]
	public partial void CancelEdit();

	[Doc("是否有圖片；供視圖控制圖片說明那一行的可見性。")]
	public partial bool HasImages { get; }

	[Doc("圖片說明文字，例如「圖片 2 張」。")]
	public partial str ImageNote { get; }

	[Doc("顯示用文字：沒有文字只有圖片時給一句佔位，避免氣泡是空的。")]
	public partial str DisplayText { get; }

	[Doc("顯示用文字加上斷行機會；氣泡綁這一個，長 token 才不會溢出色塊。")]
	public partial str WrappedText { get; }

	[Doc("用戶訊息的行首圖標。")]
	public override str Glyph => "▸";

	[Doc("用戶訊息的複製來源就是原文。")]
	public override str CopyContent => Text;
}

[Doc("助手訊息氣泡；串流期間由增量不斷追加。")]
public partial class VmChatAssistantItem : VmChatItem {
	[Doc("建構子：把種類固定成助手訊息。")]
	public partial VmChatAssistantItem();

	[Doc("正文。串流時由增量追加，結束後被完整回覆覆蓋。")]
	public str Text {
		get;
		set {
			var Previous = field ?? "";
			if (SetProperty(ref field, value)) {
				SyncMarkdownBuilder(Previous, field ?? "");
				OnPropertyChanged(nameof(DisplayText));
				OnPropertyChanged(nameof(WrappedText));
				OnPropertyChanged(nameof(HasBody));
				OnPropertyChanged(nameof(ShowActions));
				OnPropertyChanged(nameof(CopyContent));
				OnPropertyChanged(nameof(Actions));
			}
		}
	} = "";

	[Doc($$"""
	助手正文的 Markdown 串流來源；{{nameof(MarkdownRenderer)}} 直接綁這一個。
	*為何不每次重建*: 每個助手項目持有自己的 {{nameof(ObservableStringBuilder)}}，
	{{nameof(Text)}} 的增量追加會轉成 {{nameof(ObservableStringBuilder.Append)}}，
	渲染器只重建受影響的 Markdown 節點；整段覆寫（歷史回覆／重新生成）才 Clear 後重填。
	""")]
	public partial ObservableStringBuilder MarkdownBuilder { get; }

	[Doc("把 Text 的變更同步進 MarkdownBuilder：前綴延長走增量 Append，其餘（截斷／換整段）重填。")]
	private partial void SyncMarkdownBuilder(str Previous, str Value);

	[Doc("思考內容；供應商沒給時為空。")]
	public str Thinking {
		get;
		set {
			var previous = field;
			if (SetProperty(ref field, value)) {
				UpdateThinkingPreview(previous, value);
				OnPropertyChanged(nameof(HasThinking));
				OnPropertyChanged(nameof(ShowThinkingBody));
				OnPropertyChanged(nameof(ShowActions));
				OnPropertyChanged(nameof(Actions));
				OnPropertyChanged(nameof(ThinkingHeader));
			}
		}
	} = "";

	[Doc("思考首行預覽的快取（已去 Markdown 粗體記號）；由 Thinking setter 維護，避免每個增量重掃全文。")]
	str _ThinkingPreview = "";

	[Doc("思考首行是否已閉合（已看到換行或被覆寫成含換行的值）；閉合後首行不再變。")]
	bool _ThinkingFirstLineClosed;

	[Doc("串流中折疊標頭顯示的尾部預覽（最後一個非空行的尾端，已清粗體記號；串流完成後標頭改回首行預覽）。")]
	str _ThinkingTailPreview = "";

	[Doc("尾部預覽是否截去了開頭；為真時顯示加省略號前綴。")]
	bool _ThinkingTailPreviewTruncated;

	[Doc("目前最後一行（可能尚未閉合）的清理後尾端快取；超過顯示上限只保留最新尾端。")]
	str _ThinkingTailCurLine = "";

	[Doc("目前最後一行的尾端快取是否已截去開頭。")]
	bool _ThinkingTailCurTruncated;

	[Doc("目前最後一行是否已出現非空白內容（只有空白的新行還不算最後一個非空行）。")]
	bool _ThinkingTailCurHasContent;

	[Doc("跨 chunk 的粗體記號：上個片段結尾落單的 `*` 先暫存，下個片段開頭是 `*` 時成對消去。")]
	bool _ThinkingTailPendingStar;

	[Doc("是否仍在串流；串流中在氣泡尾部顯示一個游標記號。")]
	public bool IsStreaming {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(StreamingMark));
				OnPropertyChanged(nameof(DisplayText));
				OnPropertyChanged(nameof(WrappedText));
				OnPropertyChanged(nameof(HasBody));
				OnPropertyChanged(nameof(ShowActions));
				OnPropertyChanged(nameof(Actions));
				OnPropertyChanged(nameof(ThinkingHeader));
			}
		}
	}

	[Doc("串流中的游標；不串流時是空字串。")]
	public partial str StreamingMark { get; }

	[Doc("是否有思考內容。")]
	public partial bool HasThinking { get; }

	[Doc("是否有正文；空正文時不顯示文字方塊，避免留一個空行的高度。")]
	public partial bool HasBody { get; }

	[Doc("助手有正文時底部操作列就顯示；不再被 HasThinking 藏掉，確保正文複製永遠有就地入口。")]
	public override bool ShowActions => ShowDisplay && HasBody;

	[Doc("助手的複製來源是當下正文的原始 Markdown（Text），不是渲染後純文字。")]
	public override str CopyContent => Text;

	[Doc("助手操作選單的動作明細；由目前思考／正文／用量／時間狀態現算，View 只渲染。")]
	public override IList<VmChatAction> Actions => BuildAssistantActions();

	[Doc("依目前狀態組出助手動作清單；每次讀取都反映最新的思考、正文與用量時間。")]
	public partial IList<VmChatAction> BuildAssistantActions();

	[Doc("依新舊 Thinking 維護首行與尾部預覽快取；追加時只處理新增片段。")]
	private partial void UpdateThinkingPreview(str Previous, str Value);

	[Doc("依追加片段維護尾部預覽快取（最後一個非空行的尾端）；只處理新增片段，不重掃全文。")]
	private partial void UpdateThinkingTail(str Delta);

	[Doc("由完整文字重建尾部預覽快取（覆寫或初始化時一次）。")]
	private partial void RebuildThinkingTail(str Value);

	[Doc("清空尾部預覽與目前行的全部狀態（空思考或重建前）。")]
	private partial void ResetThinkingTailState();

	[Doc("處理一段不含換行的文字：清掉粗體 `**`（含跨 chunk 落單星號）並加入目前行尾端快取。")]
	private partial void AppendThinkingTailSegment(str Segment);

	[Doc("把清理後文字加入目前行尾端快取，超過顯示上限只留最新尾端。")]
	private partial void AppendThinkingTailCur(str Text);

	[Doc("目前行結束（遇到換行或重建收尾）：補回落單星號、升級非空行並清空行快取。")]
	private partial void CloseThinkingTailLine();

	[Doc("目前行有非空白內容時，把它的尾端升級成顯示用的尾部預覽。")]
	private partial void PromoteThinkingTailLine();

	[Doc("清空目前行快取，準備開始新的一行。")]
	private partial void ResetThinkingTailLine();

	[Doc("取字串最後 N 個字元，不切開代理對。")]
	private static partial str SafeTailChars(str Text, i32 MaxChars);

	[Doc("取文字第一行並清掉 Markdown 粗體記號（`**`）。")]
	private static partial str CleanThinkingFirstLine(str Text);

	[Doc("思考列的折疊箭頭；展開時朝下，收起時朝右。")]
	public partial str ThinkingChevron { get; }

	[Doc("顯示用正文；空且串流中時顯示一個省略號，讓空白氣泡看起來不是壞掉。")]
	public partial str DisplayText { get; }

	[Doc("顯示用正文加上斷行機會；氣泡綁這一個。")]
	public partial str WrappedText { get; }

	[Doc("助手訊息的行首圖標。")]
	public override str Glyph => "✦";

	[Doc("思考區塊是否展開；默認收起，避免整段 reasoning 鋪滿畫面。")]
	public bool ThinkingExpanded {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ThinkingHeader));
				OnPropertyChanged(nameof(ThinkingChevron));
				OnPropertyChanged(nameof(ShowThinkingBody));
			}
		}
	}

	[Doc("思考列的標題：串流中收起顯示最後非空行的尾端（尾端快取）；完成後收起顯示首行預覽（首行快取）；展開時只顯示「思考」。")]
	public partial str ThinkingHeader { get; }

	[Doc("是否顯示思考正文；只有展開且有內容時才顯示。")]
	public partial bool ShowThinkingBody { get; }

	[Doc("切換思考區塊的展開狀態。")]
	public partial void ToggleThinking();

	[Doc($$"""
	追加一段正文增量。
	#Prm[{{nameof(Delta)}}][本次到達的文字。]
	""")]
	public partial void AppendText(str Delta);

	[Doc("追加一段思考增量。")]
	public partial void AppendThinking(str Delta);

	[Doc("串流結束：標記停止；若正文為空則填一句說明，避免留下一顆空氣泡。")]
	public partial void MarkStreamEnded();
}

[Doc("工具調用卡片：名稱、參數、狀態、結果都可折疊。")]
public partial class VmChatToolItem : VmChatItem {
	[Doc("建構子：把種類固定成工具卡片。")]
	public partial VmChatToolItem();

	[Doc("工具調用標識；工具結果靠它對回本卡片。")]
	public str ToolCallId { get; set; } = "";

	[Doc("工具名；原始工具名，供事件與測試識別。")]
	public str Name {
		get;
		set {
			if (SetProperty(ref field, value)) {
				RefreshDisplay();
				OnPropertyChanged(nameof(Title));
				OnPropertyChanged(nameof(Summary));
				OnPropertyChanged(nameof(Glyph));
			}
		}
	} = "";

	[Doc("參數的原始 JSON。")]
	public str ArgsJson {
		get;
		set {
			if (SetProperty(ref field, value)) {
				RefreshDisplay();
				OnPropertyChanged(nameof(Summary));
				OnPropertyChanged(nameof(ArgsDisplay));
			}
		}
	} = "{}";

	[Doc("工具行的動作標題（人類可讀）；例如「運行命令」「載入技能」。")]
	public partial str Title { get; }

	[Doc("工具行摘要；bash 用 description 或 command，skill 用技能名，其餘從參數取路徑／模式等。")]
	public partial str Summary { get; }

	[Doc("快取的工具行標題；由 RefreshDisplay 在 Name／ArgsJson 變更時更新。")]
	str _Title = "";

	[Doc("快取的工具行摘要；只於 Name／ArgsJson 變更時解析一次 ArgsJson，讀取屬性不再重複解析。")]
	str _Summary = "";

	[Doc("依 Name 與 ArgsJson 重算並快取標題與摘要；由兩個輸入屬性的 setter 呼叫。")]
	private partial void RefreshDisplay();

	[Doc("參數的顯示用文字；過長時截斷，避免一次把幾百 KB 塞進控件樹。")]
	public partial str ArgsDisplay { get; }

	[Doc("狀態；由工具結果事件轉換。")]
	public EToolState State {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(StateText));
				OnPropertyChanged(nameof(StateBrush));
				OnPropertyChanged(nameof(IsRunning));
				OnPropertyChanged(nameof(IsFailed));
			}
		}
	}

	[Doc("狀態的顯示文字。")]
	public partial str StateText { get; }

	[Doc("狀態的顯示顏色。")]
	public partial IBrush StateBrush { get; }

	[Doc("是否仍在執行；供視圖顯示「執行中」的樣式。")]
	public partial bool IsRunning { get; }

	[Doc("是否失敗。")]
	public partial bool IsFailed { get; }

	[Doc("是否已有結果。")]
	public bool HasResult {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ResultDisplay));
				OnPropertyChanged(nameof(ResultHeader));
				OnPropertyChanged(nameof(ShowResult));
				OnPropertyChanged(nameof(ShowBody));
			}
		}
	}

	[Doc("結果的完整正文；保留全文是為了讓使用者能複製，不進控件樹。")]
	public str Result {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ResultDisplay));
				OnPropertyChanged(nameof(ResultHeader));
				OnPropertyChanged(nameof(ShowResult));
				OnPropertyChanged(nameof(ShowBody));
			}
		}
	} = "";

	[Doc("結果的顯示用文字；過長時截斷並附註原長度。")]
	public partial str ResultDisplay { get; }

	[Doc("結果區塊的標題；失敗時明講，不讓人以為是成功輸出。")]
	public partial str ResultHeader { get; }

	[Doc("""
	結果區是否要顯示：已展開且確有結果。
	*為何要這個屬性*: Avalonia 的編譯期綁定不支援 `&&` 這類複合運算式，
	把它壓成單一布林屬性再綁 `IsVisible` 才不會在執行期丟 ViewBuildingException。
	""")]
	public partial bool ShowResult { get; }

	[Doc("工具行的行首圖標：讀檔類用 ▤，其餘命令用 ›。")]
	public override str Glyph => Name.Contains(ToolDisplay.Read, StringComparison.Ordinal)
		|| Name.Contains(ToolDisplay.Glob, StringComparison.Ordinal)
		|| Name.Contains(ToolDisplay.Grep, StringComparison.Ordinal)
		? "▤" : "›";

	[Doc("工具開始執行的時刻（Unix 毫秒）；來自調用事件。")]
	public i64 StartedTs { get; set; }

	[Doc("耗時（毫秒）；-1 表示還沒有結果。")]
	public i64 ElapsedMs {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ElapsedText));
				OnPropertyChanged(nameof(HasElapsed));
			}
		}
	} = -1;

	[Doc("是否有耗時可顯示。")]
	public partial bool HasElapsed { get; }

	[Doc("耗時的顯示文字，例如「1.2 s」或「320 ms」。")]
	public partial str ElapsedText { get; }

	[Doc("參數區塊是否展開；預設收起，清單才不會一進來就被參數淹沒。")]
	public bool ArgsExpanded {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("整張工具卡是否展開；預設收起，訊息流才是一行一行的。")]
	public bool CardExpanded {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HeaderGlyph));
				OnPropertyChanged(nameof(ShowBody));
			}
		}
	}

	[Doc("折疊指示符；展開時朝下，收起時朝右。")]
	public partial str HeaderGlyph { get; }

	[Doc("""
	展開且確有結果時才顯示結果區。
	*為何不寫在綁定裡*: Avalonia 的編譯期綁定不支援 `&&` 這類複合運算式,
	寫成 `x => x.A && x.B` 會在執行期丟 ViewBuildingException。
	""")]
	public partial bool ShowBody { get; }

	[Doc("結果區塊是否展開；預設收起，訊息流才是一行一行的，要看再點開。")]
	public bool ResultExpanded {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ShowResult));
			}
		}
	} = false;

	[Doc($$"""
	設定工具結果。
	#Prm[{{nameof(Content)}}][結果正文。]
	#Prm[{{nameof(IsError)}}][是否失敗。]
	""")]
	public partial void SetResult(str? Content, bool IsError);

	[Doc("切換參數區塊的展開狀態。")]
	public partial void ToggleArgs();

	[Doc("切換結果區塊的展開狀態。")]
	public partial void ToggleResult();

	[Doc($$"""
	整行折疊開關：把卡與結果一起切換。
	*為何收斂成這一個入口*: 標頭整行是點擊區（照 dsh 的 DisclosureRow），
	視圖只呼叫它，不再各自改 CardExpanded／ResultExpanded 兩個屬性——
	兩處分開寫運氣差時會出現「卡開着、結果收着」的中間態。
	""")]
	public partial void ToggleCard();
}

[Doc("錯誤氣泡。")]
public partial class VmChatErrItem : VmChatItem {
	[Doc("建構子：把種類固定成錯誤。")]
	public partial VmChatErrItem();

	[Doc("錯誤訊息。")]
	public str Text { get; set; } = "";
}

[Doc("待辦清單中的一項；唯讀顯示，不提供勾選。")]
public partial class VmChatTodoItem : ObservableObject {
	[Doc("待辦文字。")]
	public str Text { get; set; } = "";

	[Doc("是否已完成。")]
	public bool Done { get; set; }

	[Doc("完成狀態的符號；用符號而不是控件，讓整列都是唯讀文字。")]
	public partial str Mark { get; }

	[Doc("符號的顏色：完成用成功色，未完成用次要文字色。")]
	public partial IBrush MarkBrush { get; }
}

[Doc("系統提示（例如上下文已壓縮、本輪結束原因）。")]
public partial class VmChatInfoItem : VmChatItem {
	[Doc("建構子：把種類固定成系統提示。")]
	public partial VmChatInfoItem();

	[Doc("提示文字。")]
	public str Text { get; set; } = "";
}


[Doc("軌跡頁的一列：一條會話事件的投影。")]
public partial class VmTrailItem {
	[Doc("事件時刻。")]
	public str TimeText { get; set; } = "";
	[Doc("事件種類名。")]
	public str KindText { get; set; } = "";
	[Doc("一行摘要。")]
	public str Summary { get; set; } = "";
	[Doc("完整內容。")]
	public str Detail { get; set; } = "";
}

[Doc("""
一輪的過程摘要行。

*為何要有這一層*: dsh 在一輪結束後把整輪的思考與工具行收在一條
「已工作 Ns」後面, 只留最終回答; 我們的列表原本是一條事件一行, 沒有地方放這個開關。
*為何放在第一條過程行之前*: 折疊的是它下面的過程行, 放在末尾會讓使用者先看到一堆
已收起的行再看到開關。
""")]
public partial class VmChatProcessItem : VmChatItem {
	[Doc("建構子：種類固定成系統提示，但它有自己的版式。")]
	public partial VmChatProcessItem();

	[Doc("顯示文字，例如「已工作 1m 20s · 2 步」。")]
	public str Label {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(Label));
			}
		}
	} = "";

	[Doc("是否展開；展開時該輪的過程行可見。")]
	public bool IsOpen {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(Label));
			}
		}
	}

	[Doc("行首圖標；展開時朝下，收起時朝右。")]
	public override str Glyph => IsOpen ? "▾" : "▸";
}
