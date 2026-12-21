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

*分組收起*（dsh 語義）：點組頭收起**整組**——所有會話列隱藏、只留組頭，再點展開全部；
沒有「前 N 條釘死」的分級展開。默認收起；選中會話所在的組在從未觸碰時自動展開一次，
使用者明確收起過的組不被自動展開覆蓋。搜尋期間全部強制展開（僅顯示層）。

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

	[Doc("""
	分組鍵 → 使用者明確設定過的展開狀態（true=展開、false=收起）。
	不在表中的分組視爲「從未觸碰」：默認收起，但選中會話所在的組會自動展開一次（dsh 語義）。
	*爲何用字典而非 HashSet*: 要區分「從未觸碰」與「明確收起」——
	後者是使用者的意志，不許被「選中變更」再次自動展開，否則收起的組會自己彈開。
	""")]
	readonly Dictionary<str, bool> _GroupExpanded = new(StringComparer.Ordinal);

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
		[Doc("該組的全部會話列；收起時整批切 IsVisible=false，組頭本身仍可見可點。")]
		public List<Control> Rows = [];
	}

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

	[Doc("把一個分組投影成控件列（組頭＋該組全部會話列）。")]
	private partial IList<Control> MkWorkspaceGroupControls(SessionGroupView Group);

	[Doc("建立工作區組頭按鈕與右鍵選單，並登錄箭頭參照供原地切換。")]
	private partial Grid MkWorkspaceHead(SessionGroupView Group, bool Expanded, GroupControls Ui);

	[Doc("建立工作區組頭右鍵選單：新建會話、新建工作區、在資料夾顯示、刪除工作區。")]
	private partial ContextMenu MkWorkspaceMenu(SessionGroupView Group);

	[Doc("建立一列會話按鈕並登錄到選中樣式表。")]
	private partial Button MkSessionRow(SessMeta Meta, bool Selected);

	[Doc("建立會話列的單一選單（More 按鈕與右鍵共用同一實例）。")]
	private partial MenuFlyout MkSessionFlyout(SessMeta Meta);

	[Doc("建立空清單引導；區分搜尋無結果與尚無工作區。")]
	private partial Control MkEmptyState(str Query);

	[Doc("""
	求一個分組當前的有效展開狀態。
	搜尋進行中一律回 true（僅顯示層覆蓋，不改動使用者存的狀態）——
	否則命中會話的分組會因處於收起態而只剩組頭，看起來像「搜不到」。
	非搜尋時查 `_GroupExpanded`，從未觸碰的組默認收起（dsh 語義）。
	""")]
	private partial bool IsGroupExpanded(str Key);

	[Doc("原地切換一個分組的展開狀態：不重建控件、不更換被點按鈕；整組所有列一起顯隱。")]
	private partial void ToggleExpanded(str Key);

	[Doc("建立會話選單的項目。")]
	private partial IList<MenuItem> MkSessionMenuItems(SessMeta Meta);

	[Doc("建立小圖標按鈕；圖標按鈕必帶懸浮提示。")]
	private static partial Button MkIconBtn(str Glyph, str Tip, Action Act);

	[Doc("建立相對於現在的簡短時間文字。")]
	private static partial str Relative(i64 Ms);
}
