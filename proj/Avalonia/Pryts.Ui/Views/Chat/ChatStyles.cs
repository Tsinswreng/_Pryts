namespace Pryts.Ui.Views.Chat;

using Avalonia;
using Pryts.Ui.Infra;
using Avalonia.Media;
using Tsinswreng.CsCore;

[Doc("""
對話區的樣式常量：字號、顏色、間距、尺寸都收在這一處。

*為何不直接用 AppTheme*: `AppTheme` 是全應用共用的（視窗底色、按鈕、輸入框）；
對話區有自己的語義（用戶氣泡、助手氣泡、工具卡片、錯誤），把它們塞進 `AppTheme`
會讓「主題」與「某一頁的版式」混在一起。共用色仍從 `AppTheme` 取，不重複宣告。

*為何全部是常量而不是樣式表*: 這些值在建立控件時直接讀，不需要 Avalonia 的 Style 選擇器；
用常量比 `Style` 少一層間接，也讓測試不必啟動 Avalonia 就能檢查。
真正需要「按類別批次設定」的（例如按鈕）仍走 `AppTheme` 的全域樣式。
""")]
public static partial class ChatStyles {

	[Doc("用戶氣泡底色：偏藍，與助手氣泡分得開。")]
	public static readonly IBrush BubbleUserBg = new SolidColorBrush(Color.Parse("#1E3852"));

	[Doc("助手氣泡底色：比視窗底色亮一階，靠左對齊，與頁面分得開。")]
	public static readonly IBrush BubbleAssistantBg = new SolidColorBrush(Color.Parse("#1C232C"));

	[Doc("助手氣泡的細邊框；深色底上只靠明度差有時不夠。")]
	public static readonly IBrush BubbleAssistantBorder = new SolidColorBrush(Color.Parse("#33404F"));

	[Doc("工具卡片底色：比面板再深一階，讓卡片邊界看得出來。")]
	public static readonly IBrush ToolCardBg = new SolidColorBrush(Color.Parse("#171D25"));

	[Doc("工具卡片的邊框色。")]
	public static readonly IBrush ToolCardBorder = AppTheme.BorderColor;

	[Doc("錯誤氣泡底色。")]
	public static readonly IBrush ErrBg = new SolidColorBrush(Color.Parse("#3B1F24"));

	[Doc("錯誤氣泡邊框色。")]
	public static readonly IBrush ErrBorder = new SolidColorBrush(Color.Parse("#A53B3B"));

	[Doc("思考內容與次要提示的文字色；用次要文字色，思考正文讀起來不再像灰霧。")]
	public static readonly IBrush ThinkingFg = AppTheme.TextSecondary;

	[Doc("工具狀態「執行中」的顏色。")]
	public static readonly IBrush StateRunning = AppTheme.Accent;

	[Doc("工具狀態「成功」的顏色。")]
	public static readonly IBrush StateOk = AppTheme.Success;

	[Doc("工具狀態「失敗」的顏色。")]
	public static readonly IBrush StateFailed = AppTheme.DangerText;

	[Doc("等寬字族：工具參數與結果用它，縮排才對得齊。")]
	public static readonly FontFamily MonoFont = new("Cascadia Mono,Consolas,DejaVu Sans Mono,monospace");

	[Doc("氣泡內距。")]
	public static readonly Thickness BubblePadding = new(12, 8, 12, 8);

	[Doc("一律直角：整個對話區不用圓角。")]
	public static readonly CornerRadius ZeroRadius = new(0);

	[Doc("用戶氣泡最多佔對話區寬度的比例；助手與工具行不套這個比例，整列撐滿。")]
	public const f64 BubbleWidthRatio = 0.72;

	[Doc("對話內容最大寬（DIP）。對齊 dsh 的單欄閱讀寬度；視窗更寬時置中，不讓一行橫貫整個螢幕。")]
	public const f64 ContentMaxWidth = 900;

	[Doc("思考列（可折疊標題）的文字色；用次要文字色，與內容列拉開一階但仍清楚可讀。")]
	public static readonly IBrush ThinkingHeaderFg = AppTheme.TextSecondary;

	[Doc("氣泡之間的垂直間距；左右各 16，氣泡不貼視窗邊。")]
	public static readonly Thickness ItemMargin = new(16, 8, 16, 8);

	[Doc("工具卡片內距。")]
	public static readonly Thickness CardPadding = new(10);

	[Doc("氣泡最大寬度；太寬的一行字很難讀。")]
	public const f64 MaxBubbleWidth = 760;

	[Doc("工具卡片內參數／結果區塊的最大高度；超過時由內層 ScrollViewer 滾動。")]
	public const f64 MaxToolBoxHeight = 180;

	[Doc("輸入框最小高度（約三行）。")]
	public const f64 InputMinHeight = 64;

	[Doc("輸入框最大高度；再高就由輸入框自己的滾動區處理。")]
	public const f64 InputMaxHeight = 180;

	[Doc("多行輸入框的內距。")]
	public static readonly Thickness InputPadding = new(8, 6, 8, 6);

	[Doc("輸入區整體的內距。")]
	public static readonly Thickness InputAreaPadding = new(12, 8, 12, 10);

	[Doc("結果正文的截斷長度；超過就截斷並註明，全文不入控件樹。")]
	public const i32 ResultPreviewMaxChars = 8000;

	[Doc("工具參數的截斷長度。")]
	public const i32 ArgsPreviewMaxChars = 4000;

	[Doc($$"""
	思考列（串流中折疊）尾部預覽保留的字數上限。
	*為何有上限*: 思考可能是一整條沒有換行的長串；若把最後一行整段塞進標頭，
	文字方塊的末端省略號會先裁掉尾端，反而看不到最新內容。保留最新尾端
	並加省略號前綴，讓使用者優先看到正在產生的部分。以 {{nameof(ContentMaxWidth)}} 的
	閱讀欄寬與標頭字級估算，取留有餘裕的 64 字（中英混排都不至於被再次截掉尾端）。
	""")]
	public const i32 ThinkingTailPreviewMaxChars = 64;
}
