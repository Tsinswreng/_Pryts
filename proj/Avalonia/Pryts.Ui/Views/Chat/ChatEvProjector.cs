namespace Pryts.Ui.Views.Chat;

using System.Collections.ObjectModel;
using Pryts.Core.Session;

[Doc("""
會話事件 → 對話流項目的投影器。

*爲何抽成獨立類*: 這是純投影邏輯（SessEv 進、Items/Todos/Trail 出），
不牽 UI 線程與引擎調度；與 Biz 側的 `AcpEvProjector` 對稱——
同一份事件，兩個消費端各自投影成自己的形狀。
抽出來後 VmChat 只剩編排，投影規則可在不啟動 Avalonia 的測試裏直接斷言。

*與 VmChat 的分工*: 本類持有投影過程的中間狀態（去重集合、工具卡索引、
當前輪指針）；VmChat 持有顯示集合與命令。投影器寫入的集合就是 Vm 的顯示集合，
故兩者共用同一份 `ObservableCollection` 實例。
""")]
public partial class ChatEvProjector {
	[Doc("對話流；與 VmChat.Items 同一實例。")]
	public ObservableCollection<VmChatItem> Items {
		get;
		set;
	} = [];

	[Doc("軌跡；與 VmChat.Trail 同一實例。")]
	public ObservableCollection<VmTrailItem> Trail {
		get;
		set;
	} = [];

	[Doc("當前會話 id；空表示未掛到任何會話。投影器用它寫 Vm 的用量顯示回呼。")]
	public str SessId {
		get;
		set;
	} = "";

	[Doc($$"""
	軌跡保留的條數上限。
	*爲何要上限*: 軌跡是排查用的摘要視圖，不是第二份日誌；
	全文隨時可從會話日誌回讀，界面沒有理由跟着會話長度無界佔記憶體。
	""")]
	public const i32 MaxTrailEntries = 500;

	[Doc("軌跡 Detail 的截斷長度；全文從日誌回讀，不進控件樹。")]
	public const i32 MaxTrailDetailChars = 2000;

	[Doc($$"""
	回放完成：去重集合收縮成滾動窗口。
	*爲何不整份清空*: Follow 回放結束後，本輪接收端（Sink）仍會送回放期間
	已出現過的最後幾條事件（例如 TurnStart／UserMsg 在回放尾、又在 Prompt 開頭），
	整份清空會讓它們重複顯示。保留最近 {{nameof(SeenKeepWindow)}} 條足以擋住這段重疊，
	同時把長會話回放的常駐記憶體壓到固定上限。
	""")]
	public const i32 SeenKeepWindow = 256;

	[Doc("已套用事件 id 的去重；回放完成後由 {{nameof(CompactSeen)}} 收縮。")]
	readonly HashSet<str> Seen = new();

	[Doc("去重的滾動順序；收縮時要知道丟哪些舊 id。")]
	readonly Queue<str> SeenOrder = new();

	[Doc("已套用事件 id，按日誌順序；重新生成靠它定位分叉點。")]
	readonly List<str> AppliedIds = [];

	[Doc("最後一條用戶訊息在 AppliedIds 的下標；-1 表示還沒有。")]
	i32 LastUserIdx = -1;

	[Doc("工具調用 id → 卡片；工具結果靠它 O(1) 找回。")]
	readonly Dictionary<str, VmChatToolItem> ToolCards = new(StringComparer.Ordinal);

	[Doc("當前這一輪最後一條助手項；Usage 事件歸屬到它，O(1) 不掃清單。")]
	VmChatAssistantItem? LastAssistant;

	[Doc("當前輪的 TurnStart 事件 id。")]
	str CurTurnStartId = "";

	[Doc("當前輪 TurnStart id 的唯讀訪問；串流氣泡建立時要記自己屬於哪一輪。")]
	public str CurTurnStartIdAccessor => CurTurnStartId;

	[Doc("串流中的助手氣泡；由 VmChat 的增量路徑共用。")]
	public VmChatAssistantItem? Streaming;

	[Doc("最後一條用戶訊息文字；VmChat 的重新生成用它。")]
	public str LastUserText {
		get {
			return Field;
		}
		set {
			Field = value;
		}
	}

	str Field = "";

	[Doc("把一條已提交事件套用到對話流；重複 id 直接忽略。")]
	public partial void Apply(SessEv Ev);

	[Doc("套用 Usage 事件：用量歸屬到當前輪最後一條助手項（O(1) 指針，不掃清單）。")]
	partial void ApplyUsage(SessEv Ev);

	[Doc("套用 TurnEnd：收過程行。")]
	partial void ApplyTurnEnd();

	[Doc("一輪結束後把過程行收起來（「已工作 · N 步」摘要行）。")]
	partial void FoldTurnProcess();

	[Doc("把所有仍顯示「執行中」的工具卡收成失敗；用於重啟後確認沒有任何輪在跑的回放。")]
	public partial void MarkUnfinishedToolsInterrupted();

	[Doc("把指定輪（null 為全部）仍顯示「執行中」的工具卡收成失敗；TurnEnd 到時也走這裡。")]
	partial void MarkRunningToolsInterrupted(str? TurnId);

	[Doc("Todo 事件到達時的回呼；VmChat 用它覆蓋待辦集合（投影器不持有顯示集合）。")]
	public Action<str?>? TodoArrived { get; set; }

	[Doc("整份（會話累計）用量文字到達時的回呼；VmChat 顯示在輸入區上方。")]
	public Action<SessEv>? UsageArrived { get; set; }

	[Doc("切換會話時清空全部投影狀態（顯示集合由 VmChat 負責清）。")]
	public partial void Reset();

	[Doc("回放完成：去重集合只在回放期有用，整份丟棄（跟隨長會話不再佔記憶體）。")]
	public partial void CompactSeen();

	[Doc($$"""
	定位「最後一條用戶訊息之前」的事件 id，供重新生成分叉。
	#Rtn[前綴截止事件 id；用戶訊息是日誌第一條時回 null（沒有「之前」）。]
	""")]
	public partial str? PrefixOfLastUser();

	[Doc("把事件追加到軌跡；超上限時丟最舊（撤離而非硬截，滾動窗口）。")]
	partial void AppendTrail(SessEv Ev);

	[Doc("時間戳轉 HH:mm 的本地顯示。")]
	private static partial str MkTime(i64 UnixMs);

	[Doc("事件的一行摘要（軌跡頁用）。")]
	private static partial str MkTrailSummary(SessEv Ev);
}
