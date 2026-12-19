namespace Pryts.Ui.Infra;

using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Tsinswreng.CsCore;

[Doc("""
全應用的主題與樣式常量。

*為何集中在這裡*：字號、顏色、圓角、控件內距若散在各個 View 裡，
換一次深色主題就要逐個檔案找；集中之後「改一處、全域生效」。

*深色為預設*：本產品長期在終端機旁邊使用，淺色背景在夜間過亮。
主題變體由 {nameof(EnsureApplied)} 設成 {nameof(ThemeVariant.Dark)}。

*全域不用圓角*：設計規範要求；本類對常用控件統一設 `CornerRadius = 0`。
需要的話可以用圓形（例如頭像），但不用圓角矩形。

*按鈕撐滿父容器*：`Button` 的水平對齊與內容對齊都設為 Stretch，
相鄰按鈕之間不另加 Margin，點擊判定不會出現空隙。

*本類只碰 {nameof(Application)} 的全域樣式表*：不引用任何視圖，
故可被任何入口層呼叫，也不阻斷其他平臺。
""")]
public static partial class AppTheme {
	[Doc("主視窗背景色。")]
	public static readonly IBrush WindowBg = new SolidColorBrush(Color.Parse("#101318"));

	[Doc("面板／工具列背景色。")]
	public static readonly IBrush PanelBg = new SolidColorBrush(Color.Parse("#1B222B"));

	[Doc("輸入框背景色。")]
	public static readonly IBrush InputBg = new SolidColorBrush(Color.Parse("#0B0E12"));

	[Doc("分隔線與邊框色。比底色亮兩階，讓區塊邊界看得出來。")]
	public static readonly IBrush BorderColor = new SolidColorBrush(Color.Parse("#3B4756"));

	[Doc("主要文字色。")]
	public static readonly IBrush TextPrimary = new SolidColorBrush(Color.Parse("#F8FAFC"));

	[Doc("次要文字色（說明、狀態列）；同時是未選中頁籤與底部「更多」的文字色。")]
	public static readonly IBrush TextSecondary = new SolidColorBrush(Color.Parse("#DDE5EF"));

	[Doc("危險動作按鈕的底色值；同時供 Fluent 資源與畫筆使用，避免兩份十六進位字面量。")]
	public static readonly Color DangerBgColor = Color.Parse("#9B2424");

	[Doc("危險動作按鈕 hover 的底色值。")]
	public static readonly Color DangerHoverBgColor = Color.Parse("#B83030");

	[Doc("危險動作按鈕按下時的底色值。")]
	public static readonly Color DangerPressedBgColor = Color.Parse("#7A1818");

	[Doc("危險動作按鈕的底色；白字壓上去要看得清。")]
	public static readonly IBrush DangerBg = new SolidColorBrush(DangerBgColor);

	[Doc("危險動作按鈕 hover 的底色。")]
	public static readonly IBrush DangerHoverBg = new SolidColorBrush(DangerHoverBgColor);

	[Doc("危險動作按鈕按下時的底色。")]
	public static readonly IBrush DangerPressedBg = new SolidColorBrush(DangerPressedBgColor);

	[Doc("輔助文字色；提升對比後在深色底上仍清楚可讀。")]
	public static readonly IBrush TextMuted = new SolidColorBrush(Color.Parse("#C3CDDB"));

	[Doc("成功狀態的文字色。")]
	public static readonly IBrush Success = new SolidColorBrush(Color.Parse("#4ADE80"));

	[Doc("警告狀態的文字色。")]
	public static readonly IBrush Warning = new SolidColorBrush(Color.Parse("#FBBF24"));

	[Doc("危險狀態的文字色（刪除、失敗提示等）。")]
	public static readonly IBrush DangerText = new SolidColorBrush(Color.Parse("#FF9B9B"));

	[Doc("強調色：用於文字、焦點框、選中指示與連結，不用於大面積填色。")]
	public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#69B4FF"));

	[Doc("主要按鈕的填色；與 OnAccent 搭配，對比達 4.5 以上。")]
	public static readonly Color AccentBgColor = Color.Parse("#2563EB");

	[Doc("主要按鈕 hover 的填色值。")]
	public static readonly Color AccentHoverBgColor = Color.Parse("#1D4ED8");

	[Doc("主要按鈕按下時的填色值。")]
	public static readonly Color AccentPressedBgColor = Color.Parse("#1E40AF");

	[Doc("Fluent 系統強調色資源：深色第三階；由同一個色值表派生。")]
	public static readonly Color SystemAccentDark3Color = Color.Parse("#172E7A");

	[Doc("Fluent 系統強調色資源：淺色第一階。")]
	public static readonly Color SystemAccentLight1Color = Color.Parse("#3B82F6");

	[Doc("Fluent 系統強調色資源：淺色第二階。")]
	public static readonly Color SystemAccentLight2Color = Color.Parse("#60A5FA");

	[Doc("Fluent 系統強調色資源：淺色第三階。")]
	public static readonly Color SystemAccentLight3Color = Color.Parse("#93C5FD");

	[Doc("主要按鈕的填色；與 OnAccent 搭配，對比達 4.5 以上。")]
	public static readonly IBrush AccentBg = new SolidColorBrush(AccentBgColor);

	[Doc("主要按鈕 hover 的填色。")]
	public static readonly IBrush AccentHoverBg = new SolidColorBrush(AccentHoverBgColor);

	[Doc("主要按鈕按下時的填色。")]
	public static readonly IBrush AccentPressedBg = new SolidColorBrush(AccentPressedBgColor);

	[Doc("壓在 AccentBg／DangerBg 上的文字色。")]
	public static readonly IBrush OnAccent = new SolidColorBrush(Color.Parse("#FFFFFF"));

	[Doc("會話清單選中項的底色；比面板亮一階，選中要一眼看出來。")]
	public static readonly IBrush SelectedBg = new SolidColorBrush(Color.Parse("#263B56"));

	[Doc("會話清單 hover 的底色；比選中弱，但要有回饋。")]
	public static readonly IBrush HoverBg = new SolidColorBrush(Color.Parse("#222C38"));

	[Doc("標題字號。")]
	public const f64 FontTitle = 20;

	[Doc("小標題字號。")]
	public const f64 FontSubTitle = 14;

	[Doc("正文字號。")]
	public const f64 FontNormal = 13;

	[Doc("輔助文字字號。")]
	public const f64 FontSmall = 11;

	[Doc("側邊欄寬度。")]
	public const f64 SidebarWidthPx = 300;

	[Doc("主區標題列高度；DSH 的 titleRow 是 30px。")]
	public const f64 HeaderHeight = 30;

	[Doc("主區表頭最小高度；含 10px 上內距、30px 標題列與 38px 頁籤帶。")]
	public const f64 HeaderMinHeight = 76;

	[Doc("頁籤帶高度。")]
	public const f64 TabHeight = 38;

	[Doc("狀態列高度。")]
	public const f64 StatusHeight = 28;

	[Doc("側邊欄底色。")]
	public static readonly IBrush SidebarBg = new SolidColorBrush(Color.Parse("#14181E"));

	[Doc("輸入卡片底色。")]
	public static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#181E26"));

	[Doc("狀態膠囊底色。")]
	public static readonly IBrush CapsuleBg = new SolidColorBrush(Color.Parse("#2A323D"));

	[Doc("選中頁籤的指示條顏色。")]
	public static readonly IBrush TabIndicator = Accent;

	[Doc("較大字號，用於標題與圖標。")]
	public const f64 FontLarge = 16;


	[Doc("工具列與狀態列的統一高度。")]
	public const f64 BarHeight = 38;

	[Doc("一般控件的最小高度。")]
	public const f64 ControlHeight = 32;

	[Doc("左側會話清單的寬度。")]
	public const f64 SidebarWidth = 300;

	[Doc("側欄可拖動的最小寬度。")]
	public const f64 SidebarMinWidth = 220;

	[Doc("側欄可拖動的最大寬度。")]
	public const f64 SidebarMaxWidth = 480;

	[Doc("側欄與主區之間分隔條的寬度。")]
	public const f64 SidebarSplitterWidth = 4;

	[Doc("工作區組頭的高度。")]
	public const f64 SidebarGroupHeadHeight = 30;

	[Doc("工作區組頭內容的間距。")]
	public const f64 SidebarGroupSpacing = 4;

	[Doc("側欄圖標列相鄰按鈕不留點擊縫隙；視覺間隔由按鈕自身的內距與底色提供。")]
	public const f64 SidebarIconSpacing = 0;

	[Doc("標題列左側內容的間距。")]
	public const f64 HeaderLeftSpacing = 8;

	[Doc("展開側欄按鈕的內距。")]
	public static readonly Thickness ExpandButtonPadding = new(6, 2);

	[Doc("工作區組頭動作按鈕的尺寸。")]
	public const f64 SidebarGroupActionSize = 22;

	[Doc("工作區組頭動作按鈕的外距；相鄰的加號與選單按鈕直接相接，不留點擊縫隙。")]
	public static readonly Thickness SidebarGroupActionMargin = new(0);

	[Doc("圖標按鈕的尺寸。")]
	public const f64 IconButtonSize = 22;

	[Doc("圖標按鈕的內距。")]
	public static readonly Thickness IconButtonPadding = new(0);

	[Doc("圖標按鈕 hover 時的底色。")]
	public static readonly IBrush IconHoverBg = new SolidColorBrush(Color.Parse("#2E3945"));

	[Doc("工作區組頭 hover 時的底色。")]
	public static readonly IBrush GroupHoverBg = new SolidColorBrush(Color.Parse("#232C37"));

	[Doc("搜尋框外距。")]
	public static readonly Thickness SidebarSearchMargin = new(12, 2, 12, 6);

	[Doc("重命名面板內距。")]
	public static readonly Thickness SidebarRenamePadding = new(10);

	[Doc("重命名面板外距。")]
	public static readonly Thickness SidebarRenameMargin = new(8, 0, 8, 8);

	[Doc("重命名面板內容間距。")]
	public const f64 SidebarRenameSpacing = 6;

	[Doc("置頂圖標的外距。")]
	public static readonly Thickness SidebarPinMargin = new(2, 0, 4, 0);

	[Doc("搜尋無結果提示的外距。")]
	public static readonly Thickness SidebarEmptyMargin = new(12, 8);

	[Doc("標題列分段膠囊的高度。")]
	public const f64 HeaderCapsuleHeight = 26;

	[Doc("會話清單單列的固定高度。")]
	public const f64 SessionRowHeight = 56;

	[Doc("自繪標題欄高度（DIP）；同時交給視窗的 ExtendClientAreaTitleBarHeightHint。")]
	public const f64 TitleBarHeight = 36;

	[Doc("標題欄底色；比內容區深一階，讓它看起來是視窗的一層而不是內容的一部分。")]
	public static readonly IBrush TitleBarBg = new SolidColorBrush(Color.Parse("#0C1015"));

	[Doc("標題欄視窗按鈕的寬度；方形按鈕。")]
	public const f64 WindowButtonWidth = 46;

	[Doc("視窗按鈕 hover 底色（最小化／最大化）。")]
	public static readonly IBrush WindowBtnHoverBg = new SolidColorBrush(Color.Parse("#27303B"));

	[Doc("關閉鈕 hover 底色；紅底是桌面應用的通行語義。")]
	public static readonly IBrush WindowBtnCloseHoverBg = new SolidColorBrush(Color.Parse("#C42B1C"));

	[Doc("標題欄左側圖標槽的固定寬度；折疊側欄時放展開按鈕，展開時留白，兩者不互相遮蓋。")]
	public const f64 TitleBarIconSlot = 28;

	[Doc("頂欄模型下拉的最小寬度；要放得下完整模型名。")]
	public const f64 ModelComboMinWidth = 260;

	[Doc("狀態列與工具列的統一向內距。")]
	public static readonly Thickness BarPadding = new(16, 0);

	[Doc("主區標題列的左右內距。")]
	public static readonly Thickness HeaderMargin = new(0);

	[Doc("頁籤列的左內距；右側留空讓指示條自然結束。")]
	public static readonly Thickness TabsMargin = new(0);

	[Doc("底部狀態列的外距。")]
	public static readonly Thickness StatusBarMargin = new(16, 0, 16, 0);

	[Doc("狀態列左段的右內距。")]
	public static readonly Thickness StatusLeftMargin = new(0, 0, 12, 0);

	[Doc("狀態列右段的左內距。")]
	public static readonly Thickness StatusRightMargin = new(12, 0, 0, 0);

	[Doc("側欄 logo 列的外距。")]
	public static readonly Thickness SidebarLogoMargin = new(16, 12, 8, 8);

	[Doc("側欄新建按鈕的外距。")]
	public static readonly Thickness SidebarNewMargin = new(12, 4, 12, 10);

	[Doc("側欄導航列的外距。")]
	public static readonly Thickness SidebarNavMargin = new(8, 0, 8, 10);

	[Doc("工作區組頭的外距。")]
	public static readonly Thickness SidebarGroupHeadMargin = new(12, 4);

	[Doc("工作區「展開其餘」的外距；比組頭多縮一級。")]
	public static readonly Thickness SidebarGroupMoreMargin = new(24, 4);

	[Doc("主區表頭的外距；DSH 為 10px 28px 0 20px。")]
	public static readonly Thickness HeaderPadding = new(20, 10, 28, 0);

	[Doc("主區表頭底部的 0.5px 分隔線。")]
	public static readonly Thickness HeaderBorderThickness = new(0, 0, 0, 0.5);

	[Doc("標題列膠囊的內距。")]
	public static readonly Thickness CapsulePadding = new(8, 3);

	[Doc("標題列膠囊之間的間距。")]
	public const f64 CapsuleSpacing = 8;

	[Doc("狀態列上下文進度條的寬度。")]
	public const f64 ContextBarWidth = 64;

	[Doc("狀態列上下文進度條的高度。")]
	public const f64 ContextBarHeight = 4;

	[Doc("會話清單標題列的外距。")]
	public static readonly Thickness SidebarHeaderMargin = new(12, 10, 12, 6);

	[Doc("側欄新建按鈕的高度。")]
	public const f64 SidebarNewHeight = 34;

	[Doc("側欄新建按鈕的內距。")]
	public static readonly Thickness SidebarNewPadding = new(12, 0);

	[Doc("側欄導航列單列高度。")]
	public const f64 SidebarNavRowHeight = 30;

	[Doc("側欄導航列單列內距。")]
	public static readonly Thickness SidebarNavRowPadding = new(8, 0);

	[Doc("側欄「更多」按鈕高度。")]
	public const f64 SidebarMoreHeight = 32;

	[Doc("側欄「更多」按鈕內距。")]
	public static readonly Thickness SidebarMorePadding = new(16, 0);

	[Doc("工作區會話列高度。")]
	public const f64 SidebarSessionRowHeight = 32;

	[Doc("工作區會話標題的左內距。")]
	public static readonly Thickness SidebarSessionTitleMargin = new(24, 0, 6, 0);

	[Doc("工作區刪除按鈕的內距。")]
	public static readonly Thickness SidebarDeletePadding = new(8, 2);

	[Doc("狀態列中段的外距。")]
	public static readonly Thickness StatusCenterMargin = new(12, 0);

	[Doc("狀態列上下文段的間距。")]
	public const f64 StatusContextSpacing = 6;

	[Doc("配額對話框的內距。")]
	public static readonly Thickness QuotaDialogPadding = new(16);

	[Doc("配額對話框的欄距。")]
	public const f64 QuotaDialogSpacing = 10;

	[Doc("會話清單單列的外距；與固定列高一起決定行距。")]
	public static readonly Thickness SessionRowMargin = new(8, 4);

	[Doc("狀態列豎分隔線的外距。")]
	public static readonly Thickness StatusDividerMargin = new(8, 10);

	[Doc("是否已套用過；全域樣式只能加一次，重複加會讓同一條 Setter 生效多次。")]
	static bool _Applied;

	[Doc($$"""
	套用深色主題與全域樣式；可重複呼叫，只有第一次有效果。
	#Rtn[無]
	""")]
	public static partial void EnsureApplied();

	[Doc("建立「所有按鈕」的全域樣式。")]
	private static partial Style BuildButtonStyle();

	[Doc("建立按鈕 hover 的全域樣式；預設按鈕滑過要有明顯回饋。")]
	private static partial Style BuildButtonHoverStyle();

	[Doc("建立按鈕按下的全域樣式。")]
	private static partial Style BuildButtonPressedStyle();

	[Doc("加入指定按鈕類別的填色、hover 與按下樣式；三者形狀相同，集中由一個方法建立。")]
	private static partial void AddFilledButtonStyles(str ClassName, IBrush Bg, IBrush HoverBg, IBrush PressedBg);

	[Doc("建立停用按鈕的樣式；保留可讀文字，不用低透明度把字淡掉。")]
	private static partial Style BuildButtonDisabledStyle();

	[Doc("建立勾選框標籤的全域樣式。")]
	private static partial Style BuildCheckBoxStyle();

	[Doc("建立「所有輸入類控件」的全域樣式（去圓角、深色底、高對比提示文字）。")]
	private static partial Style BuildInputStyle();

	[Doc("建立輸入框取得焦點時的樣式；邊框改用強調色。")]
	private static partial Style BuildInputFocusStyle();

	[Doc("建立「下拉框」的全域樣式（去圓角、深色底、高對比提示文字）。")]
	private static partial Style BuildComboStyle();

	[Doc("建立下拉框取得焦點時的樣式；邊框改用強調色。")]
	private static partial Style BuildComboFocusStyle();

	[Doc("建立焦點樣式：邊框改用強調色；輸入框與下拉框共用同一形狀。")]
	private static partial Style MkFocusStyle(Func<Selector?, Selector> SelectorFn, AvaloniaProperty BorderBrushProperty, AvaloniaProperty BorderThicknessProperty);

	[Doc("""
	全域樣式使用的類名常量。
	*為何用類名*: 主要與危險按鈕的填色、hover、pressed 都要由樣式統一管，
	若各視圖直接寫 Background，優先級會壓過樣式而破壞 hover 回饋。
	""")]
	public static partial class Cls {
		[Doc("主要動作按鈕的類名。")]
		public const str Primary = nameof(Primary);

		[Doc("危險動作按鈕的類名。")]
		public const str Danger = nameof(Danger);
	}

	[Doc("建立「清單項」的全域樣式（去圓角、撐滿寬度）。")]
	private static partial Style BuildListItemStyle();

	[Doc("建立清單選中項的樣式；顏色集中在主題，不在各視圖重複。")]
	private static partial Style BuildListItemSelectedStyle();

	[Doc("建立清單 hover 項的樣式；顏色集中在主題，不在各視圖重複。")]
	private static partial Style BuildListItemHoverStyle();

	[Doc("建立選單外觀樣式；統一 0 圓角，不跟隨 Fluent 的圓角。")]
	private static partial Style BuildMenuStyle();
}
