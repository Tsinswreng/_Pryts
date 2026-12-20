namespace Pryts.Ui.Views.Chat;

using Avalonia.Controls;
using Avalonia.Interactivity;
using Pryts.Core.Llm;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

using Vm = VmChat;

[Doc("""
對話區視圖：消息流、工具卡片、輸入區。

*版面*：上列是消息清單（吃掉剩餘高度），下列是固定高度感的輸入區。
清單本身用 `ListBox`，它的內部 `ScrollViewer` 就是滾動容器；
工具卡片的參數／結果與多行輸入框各自再套一層 `ScrollViewer`，
故「內容再長」與「卡片內再長」都有得滾，不會出現看得到卻捲不動的區塊。

*清單不用虛擬化面板*：`VirtualizingStackPanel` 在展開／收起改變單項高度時，會用新的
平均高度重估未實現項目的座標；同一個 `ScrollViewer.Offset` 下標頭仍會跳走，導致
同座標第二次點擊落到別的控件（headless probe 已重現）。改用 `StackPanel` 換取位置穩定。
代價是長會話一次建立全部訊息容器：換來可預測的展開位置；若日後要恢復虛擬化，
必須先有能固定錨點或保留內容座標的自訂面板，不能只關 `BringIntoViewOnFocusChange`。

*串流*：文字增量只改助手氣泡的 `Text`，不重建控件樹；消息清單只在新增一項時變動。

*位置穩定*：除上述面板外，內層 ScrollViewer 的
`BringIntoViewOnFocusChange` 也要關掉（必須設在實際 ScrollViewer，不是 ListBox），
作為焦點捲動的防線；但實測真正的主因是虛擬化面板的高度重估，兩者都要處理。

*與 Vm 的分工*：視圖只做「控件、事件、把 UI 線程調度器交給 Vm」；
哪些事件變成哪種氣泡、什麼時候可以發送，全在 `VmChat` 裡。
""")]
public partial class ViewChat : AppViewBase<Vm> {

	[Doc("唯一的無參構造器。")]
	public partial ViewChat();

	[Doc("根容器：消息流／輸入區。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("消息流清單；內部 ScrollViewer 提供滾動，清單本身用非虛擬化 StackPanel 換取展開位置穩定。")]
	public ListBox? _ListTranscript;

	[Doc("已設定好的實際內層 ScrollViewer；用來避免重複掛 ScrollChanged 與重複設焦點捲動開關。")]
	ScrollViewer? _TranscriptScrollViewer;

	[Doc("多行輸入框；Enter 發送、Shift+Enter 換行。")]
	public TextBox? _InputBox;

	[Doc("發送按鈕。")]
	public Button? _BtnSend;

	[Doc("停止按鈕；執行中才可用。")]
	public Button? _BtnStop;

	[Doc("附加圖片按鈕；開啟系統選檔。")]
	public Button? _BtnAttach;

	[Doc("上次量到的「是否在底部」；使用者往上翻時，新增訊息不再把畫面拽回去。")]
	bool _AtBottom = true;

	[Doc("單張圖片檔大小上限（位元組）；預設 8 MB。")]
	public const i64 MaxImageBytes = 8 * 1024 * 1024;

	[Doc("待送圖片總量上限（位元組，按解碼後大小估算）；預設 24 MB。")]
	public const i64 MaxTotalImageBytes = 24 * 1024 * 1024;

	[Doc("建立控件樹。")]
	protected override partial obj Build(Vm Vm);

	[Doc("生命週期回調：控件樹建好之後把首次焦點放到輸入框。")]
	protected override partial void OnAfterInitialized();

	[Doc("建立消息流區塊。")]
	public partial Control MkTranscript(Vm Vm);

	[Doc("消息流清單本體：樣式、模板、面板與選中清理。")]
	private partial ListBox MkTranscriptList(Vm Vm);

	[Doc("把消息清單的滾動容器與「是否停在底部」追蹤掛上。")]
	private partial void AttachTranscriptScrollTracking(ListBox List);

	[Doc("找到消息清單實際的內層 ScrollViewer：關掉焦點自動 BringIntoView，並掛一次 ScrollChanged。")]
	private partial void ConfigureTranscriptScrollViewer(ListBox List);

	[Doc("建立待辦區塊：可折疊、唯讀，顯示本會話最後一份待辦清單。")]
	public partial Control MkTodoPanel(Vm Vm);

	[Doc("待辦區塊的標頭列：待辦數量與展開／收起按鈕。")]
	private partial Control MkTodoHeader(Vm Vm);

	[Doc("待辦區塊的清單本體（含內層滾動）。")]
	private partial Control MkTodoList(Vm Vm);

	[Doc("建立輸入區塊。")]
	public partial Control MkInputArea(Vm Vm);

	[Doc("輸入卡片頂部的提示行。")]
	private partial Control MkInputHint(Vm Vm);

	[Doc("多行輸入框：雙向綁定輸入文字，Enter 發送、Shift+Enter 換行。")]
	private partial TextBox MkInputBox(Vm Vm);

	[Doc("輸入卡片底部按鈕列：附加、權限、用量、模型、發送、停止。")]
	private partial Control MkInputBottomBar(Vm Vm);

	[Doc("附加圖片按鈕。")]
	private partial Button MkAttachButton(Vm Vm);

	[Doc("權限切換按鈕與其選單。")]
	private partial Button MkPermButton(Vm Vm);

	[Doc("輸入區的用量說明文字。")]
	private partial TextBlock MkMetricsText(Vm Vm);

	[Doc("模型下拉與「未配置模型」提示互斥的槽位。")]
	private partial Control MkModelSlot(Vm Vm);

	[Doc("發送按鈕。")]
	private partial Button MkSendButton(Vm Vm);

	[Doc("停止按鈕。")]
	private partial Button MkStopButton(Vm Vm);

	[Doc("輸入框的按鍵處理：Enter 發送、Shift+Enter 換行、Ctrl+V 嘗試貼上圖片。")]
	public partial void OnInputKeyDown(Avalonia.Input.KeyEventArgs E);

	[Doc("依項目種類建立對應控件。")]
	public partial Control MkItem(VmChatItem Item);

	[Doc("依項目種類取出內層控件。")]
	private partial Control MkItemContent(VmChatItem Item);

	[Doc("把項目控件包進對齊／限寬用的列容器。")]
	private partial Control MkItemRow(VmChatItem Item, Control Inner);

	[Doc("用戶氣泡：靠右、藍底。")]
	[Doc("一輪的過程摘要行；整行可點，切換該輪過程行的可見性。")]
	public partial Control MkProcessRow(VmChatProcessItem Item);

	public partial Control MkUserBubble(VmChatUserItem Item);

	[Doc("用戶氣泡的顯示內容：正文、圖片提示與底部操作列。")]
	private partial Control MkUserDisplay(VmChatUserItem Item);

	[Doc("用戶氣泡的就地編輯輸入框。")]
	private partial Control MkUserEditor(VmChatUserItem Item);

	[Doc("用戶氣泡就地編輯時的儲存／取消按鈕列。")]
	private partial Control MkUserEditBar(VmChatUserItem Item);

	[Doc("助手氣泡：靠左、含可折疊的思考區塊與串流游標。")]
	public partial Control MkAssistantBubble(VmChatAssistantItem Item);

	[Doc("可折疊的思考區塊：一行標題，展開後才顯示正文。")]
	public partial Control MkThinking(VmChatAssistantItem Item);

	[Doc("思考列標題列：左側操作按鈕＋可點整行的思考標題。")]
	private partial Control MkThinkingHeaderLine(VmChatAssistantItem Item);

	[Doc("思考列的標題按鈕（預覽文字＋折疊箭頭）；整列可點。")]
	private partial Control MkThinkingHeaderButton(VmChatAssistantItem Item);

	[Doc("思考正文區塊；只有展開且有內容時才顯示。")]
	private partial Control MkThinkingBody(VmChatAssistantItem Item);

	[Doc("思考列最左側的操作按鈕；把複製、刪除、重新生成與用量時間收進飛出選單。")]
	private partial Control MkAssistantActionButton(VmChatAssistantItem Item);

	[Doc("依助手項當前的動作清單重建飛出選單內容；每次點擊開啟前都呼叫，避免建立時快照過期。")]
	private partial void RebuildAssistantActionMenu(MenuFlyout Menu, VmChatAssistantItem Item);

	[Doc("在思考標頭、展開的思考正文與助手正文上掛右鍵選單；三處共用同一個完整助手動作選單，並在 pointer 位置彈出。")]
	private partial void AttachAssistantContextMenu(Control Target, VmChatAssistantItem Item, RoutingStrategies Strategies);

	[Doc("工具卡片：名稱、狀態、可折疊的參數與結果。")]
	public partial Control MkToolCard(VmChatToolItem Item);

	[Doc("工具卡的標頭列：狀態色塊、名稱、摘要、狀態、耗時與折疊箭頭。")]
	private partial Control MkToolHead(VmChatToolItem Item);

	[Doc("工具卡的展開體：參數與結果區塊。")]
	private partial Control MkToolBody(VmChatToolItem Item);

	[Doc("工具行左側的狀態色塊；運行／成功／失敗各一色。")]
	private partial Control MkToolDot(VmChatToolItem Item);

	[Doc("工具行的動作標題（例如「運行命令」「載入技能」）；置左、過長省略。")]
	private partial Control MkToolName(VmChatToolItem Item);

	[Doc("工具行摘要（例如 bash 的 description、skill 的名稱）；撐滿剩餘寬度、過長省略。")]
	private partial Control MkToolSummary(VmChatToolItem Item);

	[Doc("工具狀態文字；色隨狀態。")]
	private partial Control MkToolState(VmChatToolItem Item);

	[Doc("工具耗時文字；有結果才顯示。")]
	private partial Control MkToolElapsed(VmChatToolItem Item);

	[Doc("""
	右側的折疊指示箭頭。純指示器：點擊區是整行（dsh DisclosureRow 的
	expandOnRowClick 模式），箭頭只標示展開方向；運行中尚無結果可看時隱藏。
	""")]
	private partial Control MkToolChevron(VmChatToolItem Item);

	[Doc("展開體裡的參數區塊；等寬字、超高由內層 ScrollViewer 滾動。")]
	private partial Control MkToolArgsBox(VmChatToolItem Item);

	[Doc("展開體裡的結果區塊；標題隨成敗，正文可選取複製。")]
	private partial Control MkToolResultBox(VmChatToolItem Item);

	[Doc("錯誤氣泡。")]
	public partial Control MkErrBox(VmChatErrItem Item);

	[Doc("系統提示行。")]
	public partial Control MkInfoLine(VmChatInfoItem Item);

	[Doc("把消息清單滾到最新一項。")]
	public partial void ScrollToEnd();

	[Doc("開啟選檔對話框，把選中的圖片轉成 `ImgIn` 加進待送清單。")]
	public partial void PickImages();

	[Doc("選檔的異步本體；例外一律轉成畫面提示，不讓它變成未觀察的例外。")]
	public partial Task<nil> PickImagesAsync(CT Ct);

	[Doc("嘗試從剪貼板貼上一張圖片（先找檔案，再找位圖）。")]
	public partial Task<nil> TryPasteImageAsync(CT Ct);

	[Doc("把一個 Storage 圖片檔驗過大小與總量後讀成待送圖片；失敗只寫錯誤提示並略過該檔。")]
	private partial Task<nil> TryAddStorageImageAsync(Avalonia.Platform.Storage.IStorageFile File, CT Ct);

	[Doc("讀取剪貼板位圖並轉成 PNG 待送圖片；不支援或超限時靜默／提示後略過。")]
	private partial Task<nil> AddClipboardBitmapAsync(CT Ct);

	[Doc("從 Storage 串流讀取圖片：單檔上限內讀入、以魔數判斷實際 MIME 並轉 Base64。")]
	private partial Task<ImgIn?> ReadStorageImageAsync(Avalonia.Platform.Storage.IStorageFile File, CT Ct);

	[Doc("目前待送圖片的解碼後大小估算總和。")]
	private partial i64 PendingImageBytes();

	[Doc("由 Base64 長度估算原圖位元組數。")]
	private static partial i64 EstimateDecodedImageBytes(str Base64);

	[Doc("以檔頭魔數判斷圖片 MIME 型別；不是支援的 PNG／JPEG／GIF／WebP 時回 null，不看副檔名。")]
	public static partial str? SniffImageMediaType(byte[] Bytes);

	[Doc("關掉指定 ScrollViewer 在焦點變更時的自動 BringIntoView；供消息流的實際內層 ScrollViewer 與測試共用。")]
	public static partial void DisableBringIntoViewOnFocusChange(ScrollViewer Sv);

	[Doc("樣式類名常量；禁止在代碼裡寫裸字串。")]
	public static partial class Cls {
		[Doc("消息流清單的類名。")]
		public const str Transcript = nameof(Transcript);
	}

	[Doc("""
	訊息底部的操作列（複製、編輯；助手另有重新生成）。
	複製按鈕在點擊時才讀 `Item.CopyContent`，故不會複製建立控件當下的舊正文。
	#Prm[Item][訊息項目。]
	#Prm[IsAssistant][是否為助手訊息。]
	#Rtn[操作列的控件。]
	""")]
	public partial Control MkMsgFooter(VmChatItem Item, bool IsAssistant);

	[Doc("操作列裡的一顆小按鈕。")]
	public partial Button MkFootBtn(str Label, Action OnClick);

	[Doc("把文字放進系統剪貼簿。")]
	public partial void CopyText(str Text);

	[Doc("把訊息文字帶回輸入框，供使用者修改後重送。")]
	public partial void BeginEdit(str Text);
}
