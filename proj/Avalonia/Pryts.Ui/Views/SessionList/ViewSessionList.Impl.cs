namespace Pryts.Ui.Views.SessionList;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Threading;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewSessionList 的函數實現，聲明見 ViewSessionList.cs。
public partial class ViewSessionList {

	public partial ViewSessionList() {
		try {
			vm = Di.DiOrMk<VmSessionList>();
		} catch (Exception) {
			vm = VmSessionList.Mk();
		}
		// 剪貼簿是視圖層能力：Vm 不引用 Avalonia，經委託注入（測試可換假件）。
		Vm.ClipboardSetText = async Text => {
			var top = TopLevel.GetTopLevel(this);
			if (top?.Clipboard is null) {
				return;
			}
			await top.Clipboard.SetTextAsync(Text);
		};
	}

	protected override partial obj Build(VmSessionList Vm) {
		// 1: 說明列。左邊是標題、右邊是數量；用 Grid 讓右邊靠右且不撐開。
		var header = new Grid { Margin = AppTheme.SidebarHeaderMargin };
		header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var title = new TextBlock {
			Text = Todo.I18n("會話"),
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
		};
		var status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		}.Text(Vm, x => x.StatusText);
		Grid.SetColumn(title, 0);
		Grid.SetColumn(status, 1);
		header.Children(title, status);

		// 2: 二次確認面板。不用阻塞對話框：面板就長在清單上方，點確認才真的刪。
		var workspaceConfirmPanel = MkDeleteWorkspaceConfirmPanel(Vm);
		var confirmPanel = MkDeleteSessionConfirmPanel(Vm);

		// 3: 工作區分組清單。資料來自 Vm.Sessions 與工作區服務；分組與展開狀態只活在視圖層。
		var areaHead = new Grid {
			Margin = new Thickness(12, 6, 8, 4),
			// 沒有背景的 Grid 空白區不參與命中測試；右鍵兜底入口要整列可命中。
			Background = Brushes.Transparent,
		};
		areaHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		areaHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var areaTitle = new TextBlock {
			Text = Todo.I18n("工作區"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		ToolTip.SetTip(areaTitle, Todo.I18n("右鍵此處可新建工作區"));
		_SearchBox = new TextBox {
			PlaceholderText = Todo.I18n("搜尋標題或 Cwd"),
			FontSize = AppTheme.FontSmall,
			Height = AppTheme.ControlHeight,
			MinHeight = AppTheme.ControlHeight,
			Margin = AppTheme.SidebarSearchMargin,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
			IsVisible = false,
		};
		_SearchBox.TextChanged += (_, _) => Vm.SearchText = _SearchBox.Text ?? "";

		var icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.SidebarIconSpacing };
		// 「新建工作區」不再放這裏：與新建會話同一個右鍵選單（工作區頭部），
		// 入口唯一化（用戶拍板）。清單頂部只留搜尋與排序。
		var searchBtn = MkIconBtn("⌕", Todo.I18n("搜尋會話"), () => {
			_SearchBox.IsVisible = !_SearchBox.IsVisible;
			if (_SearchBox.IsVisible) {
				_SearchBox.Focus();
			}
		});
		var sortBtn = MkIconBtn("⇅", Todo.I18n("排序"), () => { });
		var sortFlyout = new MenuFlyout();
		var sortRecent = new MenuItem { Header = Todo.I18n("最近更新") };
		sortRecent.Click += (_, _) => {
			Vm.SortMode = ESessionSort.Recent;
			Vm.StatusText = Todo.I18n("排序：最近更新");
		};
		var sortName = new MenuItem { Header = Todo.I18n("名稱") };
		sortName.Click += (_, _) => {
			Vm.SortMode = ESessionSort.Name;
			Vm.StatusText = Todo.I18n("排序：名稱");
		};
		sortFlyout.Items.Add(sortRecent);
		sortFlyout.Items.Add(sortName);
		sortBtn.OnClick(_ => sortFlyout.ShowAt(sortBtn));
		icons.Children(searchBtn, sortBtn);
		Grid.SetColumn(areaTitle, 0);
		Grid.SetColumn(icons, 1);
		areaHead.Children(areaTitle, icons);
		// 「工作區」標題列的右鍵選單：沒有任何工作區時（首次啟動）是「新建工作區」的兜底入口。
		var emptyMenu = new ContextMenu();
		var itemNewWsEmpty = new MenuItem { Header = Todo.I18n("新建工作區…") };
		itemNewWsEmpty.Click += (_, _) => Vm.NewWorkspaceRequested?.Invoke();
		emptyMenu.Items.Add(itemNewWsEmpty);
		areaHead.ContextMenu = emptyMenu;

		_RenameBox = new TextBox {
			Text = Vm.RenameText,
			FontSize = AppTheme.FontSmall,
			Height = AppTheme.ControlHeight,
			MinHeight = AppTheme.ControlHeight,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
		}.Text(Vm, x => x.RenameText, BindingMode.TwoWay);
		_RenameBox.TextChanged += (_, _) => Vm.RenameText = _RenameBox.Text ?? "";
		var renameSave = new Button {
			Content = Todo.I18n("保存"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			CornerRadius = new CornerRadius(0),
		}.OnClick(_ => Vm.ConfirmRename());
		renameSave.Classes.Add(AppTheme.Cls.Primary);
		var renameCancel = new Button {
			Content = Todo.I18n("取消"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			CornerRadius = new CornerRadius(0),
		}.OnClick(_ => Vm.CancelRename());
		var renameRow = new Grid();
		renameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		renameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		renameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Grid.SetColumn(_RenameBox, 0);
		Grid.SetColumn(renameSave, 1);
		Grid.SetColumn(renameCancel, 2);
		renameRow.Children(_RenameBox, renameSave, renameCancel);
		var renamePanel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = AppTheme.SidebarRenamePadding,
			Margin = AppTheme.SidebarRenameMargin,
			Child = new StackPanel { Spacing = AppTheme.SidebarRenameSpacing }.Children(
				new TextBlock {
					Text = Todo.I18n("重命名會話"),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
				},
				renameRow
			),
		};
		renamePanel.IsVisible(Vm, x => x.IsRenaming);

		// 會話列與組頭都是可點擊按鈕；相鄰列之間不留判定上的縫隙，視覺間隔由列高與底色提供。
		_GroupsHost = new StackPanel { Spacing = 0 };
		var scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _GroupsHost,
		};
		// 點側欄的展開／收起、選中列或按鈕時不要因取得焦點而自動 BringIntoView；
		// 屬性要設在實際捲動的 ScrollViewer 本體，否則按鈕取得焦點時仍會被捲動。
		ScrollViewer.SetBringIntoViewOnFocusChange(scroll, false);
		_Scroll = scroll;

		Vm.Sessions.CollectionChanged += (_, _) => RequestRebuild();
		Vm.PropertyChanged += (_, e) => {
			if (e.PropertyName == nameof(VmSessionList.Selected)) {
				// 只換底色: 重建整棵樹是切會話卡一下的主因。
				ApplySelection();
				return;
			}
			if (e.PropertyName == nameof(VmSessionList.SearchText)
				|| e.PropertyName == nameof(VmSessionList.SortMode)
				|| e.PropertyName == nameof(VmSessionList.Renaming)) {
				RequestRebuild();
			}
		};
		Vm.FilterChanged = RequestRebuild;
		// 工作區服務變更可能在背景執行緒；切回 UI 執行緒後排一次重建。
		Vm.WorkspacesChanged = () => Dispatcher.UIThread.Post(RequestRebuild);
		RebuildGroups();

		Root.Children.Clear();
		Root.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,*");
		Root.Children(workspaceConfirmPanel, confirmPanel, areaHead, _SearchBox, renamePanel, scroll);
		return Root;
	}

	private partial Control MkDeleteWorkspaceConfirmPanel(VmSessionList Vm) {
		var text = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
		}.Text(Vm, x => x.DeleteWorkspaceConfirmText);
		var confirm = new Button {
			Content = Todo.I18n("確認刪除"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.ConfirmDeleteWorkspace());
		confirm.Classes.Add(AppTheme.Cls.Danger);
		var cancel = new Button {
			Content = Todo.I18n("取消"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.CancelDeleteWorkspace());
		var buttons = new Grid();
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Grid.SetColumn(confirm, 0);
		Grid.SetColumn(cancel, 1);
		buttons.Children(confirm, cancel);
		var panel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Margin = new Thickness(8, 0, 8, 8),
			Child = new StackPanel { Spacing = 8 }.Children(text, buttons),
		};
		panel.IsVisible(Vm, x => x.IsConfirmingDeleteWorkspace);
		return panel;
	}

	private partial Control MkDeleteSessionConfirmPanel(VmSessionList Vm) {
		var text = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
		}.Text(Vm, x => x.DeleteConfirmText);
		var confirm = new Button {
			Content = Todo.I18n("確認刪除"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.ConfirmDelete());
		confirm.Classes.Add(AppTheme.Cls.Danger);
		var cancel = new Button {
			Content = Todo.I18n("取消"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.CancelDelete());
		var buttons = new Grid();
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Grid.SetColumn(confirm, 0);
		Grid.SetColumn(cancel, 1);
		buttons.Children(confirm, cancel);
		var panel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Margin = new Thickness(8, 0, 8, 8),
			Child = new StackPanel { Spacing = 8 }.Children(text, buttons),
		};
		panel.IsVisible(Vm, x => x.IsConfirmingDelete);
		return panel;
	}

	[Doc("""
	請求重建左欄, 但把同一輪的多個請求合併成一次。

	*為何需要*: `SyncSessions` 會先清空再加回全部會話, 每次 Add 都觸發
	`CollectionChanged`; 直接重建的話, 二十條會話就是二十次整棵樹重建,
	切一次會話就卡一下。排到 Background 優先級後, 同一輪只重建一次。
	""")]
	public partial void RequestRebuild() {
		if (_RebuildQueued) {
			return;
		}
		_RebuildQueued = true;
		Dispatcher.UIThread.Post(() => {
			_RebuildQueued = false;
			RebuildGroups();
		}, DispatcherPriority.Background);
	}

	[Doc("只更新選中列的底色與強調色邊條, 不重建清單。")]
	public partial void ApplySelection() {
		foreach (var pair in _RowBtns) {
			var selected = Vm.Selected is { } sel && sel.Id == pair.Key;
			pair.Value.Background = selected ? AppTheme.SelectedBg : Brushes.Transparent;
			pair.Value.BorderBrush = selected ? AppTheme.Accent : Brushes.Transparent;
		}
	}

}
