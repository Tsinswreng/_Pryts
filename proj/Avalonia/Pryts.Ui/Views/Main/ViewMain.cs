namespace Pryts.Ui.Views.Main;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Declarative;
using Avalonia.Styling;
using Avalonia.Threading;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
主窗體：自繪標題欄、左側會話清單、右側主區、底部狀態列。

*版面*：根容器是兩欄的 `Grid`：左邊放會話清單，右邊放主區；
側邊欄可收合，收合後寬度為 0，主區自動填滿剩餘空間。

*為何標題欄與主區用 `Grid` 而不是 `StackGrid`*：`StackGrid` 的每一列都是 Auto，
中間需要一條 `*` 把左右兩組按鈕推開；`Grid` 才能表達這件事。

*按鈕無縫*：全域樣式（`AppTheme`）已把按鈕的圓角歸零、對齊設為 Stretch；
相鄰按鈕之間不設 Margin，故點擊判定不會出現不屬於任何按鈕的空隙。

*與對話區的接縫*：`ViewChat` 只暴露 `Vm.OpenSession(str)` 等 Vm 接口，本視圖在選中會話時呼叫它，
不碰對話區內部的任何控件。

*只有一條建樹路徑*：死掉的 `MkTopBar`／`MkContent`／`MkStatusBar` 已移除；所有接線集中在
`Build`、`MkSessionListView` 與 `MkMainColumn`，避免死路徑與活路徑漏接。
""")]
public partial class ViewMain : AppViewBase<VmMain> {
	[Doc("唯一的無參構造器。")]
	public partial ViewMain();

	[Doc("根容器：側邊欄／主區兩欄。")]
	public Grid Root = new();

	[Doc("側邊欄那一欄；「折疊」按鈕會把寬度在 0 與上次寬度之間切換。")]
	public ColumnDefinition? _SidebarCol;

	[Doc("側欄與主區之間的拖動分隔條那一欄。")]
	public ColumnDefinition? _SplitterCol;

	[Doc("垂直分隔條；折疊時隱藏。")]
	public GridSplitter? _SidebarSplitter;

	[Doc("標題欄左側的側欄開關；同一顆按鈕在收合與展開間切換，座標保持不變。")]
	public Button? _BtnExpandSidebar;

	[Doc("左側會話清單子視圖。")]
	public ViewSessionList? _ViewSessions;

	[Doc("右側對話區子視圖；切換會話時呼叫它的 `Vm.OpenSession`。")]
	public ViewChat? _ViewChat;

	[Doc("側邊欄是否收合；實例欄位讓同一視圖重畫時保持狀態。")]
	bool SidebarCollapsed;

	[Doc("側邊欄上次的寬度；折疊再展開時還原。")]
	f64 SidebarWidth = AppTheme.SidebarWidthPx;

	[Doc("全域快捷鍵是否已掛上；避免 Build 重入時重複註冊。")]
	bool ShortcutsWired;

	[Doc("狀態列的低頻刷新計時器。")]
	DispatcherTimer? StatsTimer;

	[Doc("最大化按鈕；切換狀態時要換圖標。")]
	Button? BtnMax;

	[Doc("建立側邊欄：會話清單＋底部「更多」。")]
	public partial Control MkSidebar(VmMain Vm);

	[Doc("建立並接好左側會話清單子視圖；同時把工作區服務轉交給它的 Vm。")]
	private partial ViewSessionList MkSessionListView(VmMain Vm);

	[Doc("建立側欄底部的「更多」展開區塊。")]
	private partial Control MkMoreArea(VmMain Vm);

	[Doc("設定側邊欄收合狀態；同時更新欄寬與展開按鈕。")]
	private partial void SetSidebarCollapsed(bool Collapsed);

	[Doc("建立主區：標題列、頁籤、對話區、軌跡頁、狀態列。")]
	public partial Control MkMainColumn(VmMain Vm);

	[Doc("建立主區表頭外殼（標題列＋頁籤列）。")]
	private partial Control MkMainHeader(VmMain Vm);

	[Doc("建立軌跡頁：左清單、右詳情（詳情可捲動）。")]
	private partial Control MkTrailPanel(VmMain Vm);

	[Doc("建立軌跡清單的一列。")]
	private static partial Control MkTrailRow(VmTrailItem Item);

	[Doc("建立主區標題列與右側狀態膠囊。")]
	public partial Control MkHeader(VmMain Vm);

	[Doc("建立標題列左側的展開側欄與標題。")]
	private partial Control MkHeaderLeft(VmMain Vm);

	[Doc("建立標題列右側的狀態膠囊。")]
	private partial Control MkHeaderCaps(VmMain Vm);

	[Doc("建立標題列膠囊外框。")]
	private static partial Border MkCapsuleBorder(Control Child);

	[Doc("建立標題列膠囊文字。")]
	private static partial TextBlock MkCapsuleText();

	[Doc("建立自繪標題欄：左側應用名與側欄開關、中間拖曳區、右側三顆視窗按鈕。")]
	public partial Control MkTitleBar(VmMain Vm);

	[Doc("建立標題欄右側的三顆視窗按鈕。")]
	private partial StackPanel MkWindowButtons();

	[Doc("建立一顆方形視窗按鈕；關閉鈕 hover 紅底，其餘用統一 hover 底色。純圖標按鈕必須帶懸浮提示。")]
	public partial Button MkWindowButton(str Glyph, Action Do, bool IsClose, str Tip);

	[Doc("最大化／還原當前視窗；沒有視窗（單視圖）時是空操作。")]
	public partial void ToggleMaximize();

	[Doc("取當前視窗；單視圖生命週期回 null。")]
	public partial Window? MkTopLevelWindow();

	[Doc("依當前視窗狀態更新最大化按鈕的圖標。")]
	public partial void UpdateMaximizeGlyph();

	[Doc("建立「對話／軌跡」頁籤列。")]
	public partial Control MkTabs(VmMain Vm);

	[Doc("建立底部狀態列。")]
	public partial Control MkBottomStatus(VmMain Vm);

	[Doc("把 `VmMain.Sessions` 同步到左側清單，並保持選中項。")]
	public partial void SyncSessions();

	[Doc("全域快捷鍵：Ctrl+Shift+F 分叉；失敗時寫狀態列。")]
	private partial void OnGlobalKeyDown(object? Sender, KeyEventArgs E);

	[Doc("在系統檔案管理器顯示指定目錄；失敗寫狀態列與日誌。")]
	private partial void RevealFolder(str Cwd);

	[Doc("開啟系統檔案管理器的異步本體。")]
	private partial Task<nil> RevealFolderCore(str Cwd, CT Ct);

	[Doc("開啟設定視窗（經注入的 IWindowFactory）。")]
	public partial void OpenSettings();

	[Doc("開啟子智能體配額對話框（經注入的 IWindowFactory）。")]
	public partial void OpenQuotaDialog();

	[Doc("以注入的視窗工廠建立對話框；非桌面環境回 null 並寫狀態列。")]
	private partial Window? MkOwnedDialog(Control Panel, str Title, f64 Width, f64 Height);

	[Doc("顯示已建立的對話框；有宿主視窗則模態，否則普通顯示。")]
	private partial void ShowOwnedDialog(Window Window);

	[Doc($$"""
	開系統資料夾選擇器，回選中目錄的路徑。

	*回 null 的三种情況*: 使用者取消、環境不支援（無 TopLevel）、
	選中項取不出本地路徑——交給 VmMain 的選擇器處理函數寫狀態列與日誌。
	本方法就是 {{nameof(VmMain)}}.{{nameof(VmMain.PickFolder)}} 的系統實現，注入給 Vm 用。
	#Prm[{{nameof(Ct)}}][取消權杖；開啟前後都檢查。]
	""")]
	public partial Task<str?> PickFolderWithDialog(CT Ct);

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmMain Vm);

	[Doc("生命週期回調：控件樹建好之後啟動首次載入。")]
	protected override partial void OnAfterInitialized();
}
