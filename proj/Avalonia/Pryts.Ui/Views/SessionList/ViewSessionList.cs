namespace Pryts.Ui.Views.SessionList;

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
左側會話清單視圖。

*版面*：上方說明文字、工作區標題列、清單、底部。清單外再包一層 `ScrollViewer`；
清單內容是工作區分組的 `StackPanel`，所以長清單也能捲動且選中只改底色、不重建整棵樹。

*工作區分組*：優先向 `IWorkspaceSvc` 查註冊表——已註冊目錄各成一組，
找不到註冊的會話歸「未分組」且仍可見；服務未注入時退回以 `Cwd` 為鍵的舊分組。
刪除工作區只移除註冊，不刪會話；確認流程也走同一個 `VmSessionList` 服務入口。

*選中行為*：由 `VmSessionList.Selected` 回呼主窗體；視圖不自行決定要開哪個對話區。
""")]
public partial class ViewSessionList : AppViewBase<VmSessionList> {
	[Doc("唯一的無參構造器。")]
	public partial ViewSessionList();

	[Doc("根容器：工作區確認／會話確認／說明列／搜尋／重命名／清單列。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("會話清單分組容器；選中項或清單變動後按投影資料重建。")]
	StackPanel? _GroupsHost;

	[Doc("分組清單外層 ScrollViewer；重建時保存並還原捲動位置。")]
	ScrollViewer? _Scroll;

	[Doc("重建請求是否已排隊；多次請求合併成一次，避免整批替換會話時每加一條就重建整棵樹。")]
	bool _RebuildQueued;

	[Doc("會話 id → 該列的按鈕；切換選中時只改底色，不重建。")]
	readonly Dictionary<str, Button> _RowBtns = new(StringComparer.Ordinal);

	[Doc("已展開的工作區分組鍵；組內會話顯示超過前 8 條。")]
	readonly HashSet<str> _ExpandedCwds = new(StringComparer.Ordinal);

	[Doc("分組鍵 → 該組的持久控件束；展開／收起只切換其列的可見性與文字，不整樹重建。")]
	readonly Dictionary<str, GroupControls> _GroupControls = new(StringComparer.Ordinal);

	[Doc("""
	一個工作區分組的持久控件束。
	*為何保留控件參照*: 展開／收起若重建整棵樹，被點的按鈕會被刪除、焦點遺失且
	ScrollViewer 可能重排位置；保留同一顆按鈕與控制項，原地切換可見性即可保持座標。
	""")]
	sealed class GroupControls {
		[Doc("組頭箭頭文字（▾／▸）。")]
		public TextBlock? Arrow;
		[Doc("展開其餘會話／收起按鈕；組內不超過 8 條時為 null。")]
		public Button? More;
		[Doc("展開其餘會話／收起按鈕的文字。")]
		public TextBlock? MoreLabel;
		[Doc("展開時才顯示的其餘會話列。")]
		public List<Control> ExtraRows = [];
		[Doc("被收起的其餘會話數。")]
		public i32 ExtraCount;
	}

	[Doc("上一次選中的分組鍵；用來只在選中變更時自動展開，不阻止使用者手動收起。")]
	str _LastSelectedCwd = "";

	[Doc("搜尋輸入框；搜尋圖標切換顯示與焦點。")]
	TextBox? _SearchBox;

	[Doc("重命名輸入框。")]
	TextBox? _RenameBox;

	[Doc("建立工作區／會話的刪除確認面板。")]
	private partial Control MkDeleteWorkspaceConfirmPanel(VmSessionList Vm);
	private partial Control MkDeleteSessionConfirmPanel(VmSessionList Vm);

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmSessionList Vm);

	[Doc("重建工作區分組。")]
	public partial void RebuildGroups();

	[Doc("請求重建左欄；同一輪的多個請求會合併成一次。")]
	public partial void RequestRebuild();

	[Doc("只更新選中列的底色，不重建清單。")]
	public partial void ApplySelection();

	[Doc("把一個分組投影成控件列（組頭＋會話列＋展開按鈕）。")]
	private partial IList<Control> MkWorkspaceGroupControls(SessionGroupView Group, str SelectedKey, bool SelectionChanged);

	[Doc("建立工作區組頭按鈕與右鍵選單，並登錄箭頭參照供原地切換。")]
	private partial Grid MkWorkspaceHead(SessionGroupView Group, bool Expanded, GroupControls Ui);

	[Doc("建立工作區組頭右鍵選單：新建會話、新建工作區、在資料夾顯示、刪除工作區。")]
	private partial ContextMenu MkWorkspaceMenu(SessionGroupView Group);

	[Doc("建立一列會話按鈕並登錄到選中樣式表。")]
	private partial Button MkSessionRow(SessMeta Meta, bool Selected);

	[Doc("建立會話列的單一選單（More 按鈕與右鍵共用同一實例）。")]
	private partial MenuFlyout MkSessionFlyout(SessMeta Meta);

	[Doc("建立展開其餘會話／收起的按鈕，並登錄按鈕與文字參照供原地切換。")]
	private partial Button MkExpandMoreButton(SessionGroupView Group, bool Expanded, GroupControls Ui);

	[Doc("建立空清單引導；區分搜尋無結果與尚無工作區。")]
	private partial Control MkEmptyState(str Query);

	[Doc("原地切換一個分組的展開狀態：不重建控件、不更換被點按鈕。")]
	private partial void ToggleExpanded(str Key);

	[Doc("建立會話選單的項目。")]
	private partial IList<MenuItem> MkSessionMenuItems(SessMeta Meta);

	[Doc("建立小圖標按鈕；圖標按鈕必帶懸浮提示。")]
	private static partial Button MkIconBtn(str Glyph, str Tip, Action Act);

	[Doc("建立相對於現在的簡短時間文字。")]
	private static partial str Relative(i64 Ms);
}
