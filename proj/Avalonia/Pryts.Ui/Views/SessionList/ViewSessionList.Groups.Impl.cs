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

// 實現文件（分組）：把 SessionGroupProjector 的投影資料變成控件樹；聲明見 ViewSessionList.cs。
public partial class ViewSessionList {

	public partial void RebuildGroups() {
		if (_GroupsHost is null) {
			return;
		}
		// 重建只發生在資料／搜尋／排序真的變動時；保存捲動位置，避免清空再加入時跳回頂端。
		var oldOffset = _Scroll?.Offset ?? default;
		// Children(...) 是附加語義；整批重建前先清掉上一輪的控件樹，避免重複列。
		_GroupsHost.Children.Clear();
		_RowBtns.Clear();
		_GroupControls.Clear();
		var selectedKey = SessionGroupProjector.GroupKeyOf(Vm.Selected, Vm.Workspaces);
		// dsh 語義：選中會話所在的組，只在「從未觸碰」時自動展開一次。
		// 使用者明確收起過的組（即使含有選中會話）不許被這裏彈開——
		// 舊版無條件 Add 正是「收起的組切一圈回來又自己展開」的病根。
		if (selectedKey.Length > 0 && !_GroupExpanded.ContainsKey(selectedKey)) {
			_GroupExpanded[selectedKey] = true;
		}
		var groups = SessionGroupProjector.Project(
			Vm.Sessions,
			Vm.Workspaces,
			Vm.SearchText,
			Vm.SortMode,
			Vm.IsArchived,
			Vm.IsPinned
		);
		var controls = new List<Control>();
		foreach (var group in groups) {
			controls.AddRange(MkWorkspaceGroupControls(group));
		}
		if (groups.Count == 0) {
			controls.Add(MkEmptyState(Vm.SearchText.Trim()));
		}
		_GroupsHost.Children(controls.ToArray());
		if (_Scroll is not null && oldOffset.Y > 0) {
			_Scroll.Offset = new Vector(_Scroll.Offset.X, oldOffset.Y);
		}
	}

	private partial IList<Control> MkWorkspaceGroupControls(SessionGroupView Group) {
		var controls = new List<Control>();
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		var expanded = IsGroupExpanded(key);
		var ui = new GroupControls();
		controls.Add(MkWorkspaceHead(Group, expanded, ui));
		// dsh 語義：展開＝該組全部會話可見；收起＝整組隱藏、只留組頭。
		// 沒有「前 N 條釘死＋展開其餘」的分級——那會讓 ≤N 條的組永遠收不起。
		// 行的歸屬列在 ui.Rows，ToggleExpanded 原地切 IsVisible，不重建。
		foreach (var meta in Group.All) {
			var row = MkSessionRow(meta, Vm.Selected?.Id == meta.Id);
			row.IsVisible = expanded;
			ui.Rows.Add(row);
			controls.Add(row);
		}
		_GroupControls[key] = ui;
		return controls;
	}

	private partial Grid MkWorkspaceHead(SessionGroupView Group, bool Expanded, GroupControls Ui) {
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		var headRow = new Grid {
			Height = AppTheme.SidebarGroupHeadHeight,
			Background = Brushes.Transparent,
		};
		headRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		headRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		headRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var displayName = Group.IsUngrouped ? Todo.I18n("未分組") : SessionGroupProjector.DirName(Group.Cwd);
		if (!Group.IsUngrouped && displayName.Length > 18) {
			displayName = displayName[..18] + "…";
		}
		var headContent = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = AppTheme.SidebarGroupSpacing,
			VerticalAlignment = VAlign.Center,
		};
		var arrow = new TextBlock {
			Text = Expanded ? "▾" : "▸",
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Ui.Arrow = arrow;
		headContent.Children(
			arrow,
			new TextBlock {
				Text = Group.IsUngrouped ? $"🗂 {displayName}" : $"📁 {displayName}",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				VerticalAlignment = VAlign.Center,
			},
			new TextBlock {
				Text = Group.All.Count.ToString(),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			}
		);
		var head = new Button {
			Content = headContent,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarGroupHeadMargin,
			Margin = new Thickness(0),
			ContextMenu = MkWorkspaceMenu(Group),
		};
		ToolTip.SetTip(head, Group.IsUngrouped
			? Todo.I18n("未分組會話：沒有對應的已註冊工作區")
			: Todo.I18n("右鍵：新建會話／新建工作區／在資料夾顯示／刪除工作區"));
		Grid.SetColumnSpan(head, 3);
		head.OnClick(_ => ToggleExpanded(key));
		headRow.Children(head);
		return headRow;
	}

	private partial ContextMenu MkWorkspaceMenu(SessionGroupView Group) {
		var menu = new ContextMenu();
		var cwd = Group.IsUngrouped || Group.Cwd == "—" ? "" : Group.Cwd;
		var itemNew = new MenuItem { Header = Todo.I18n(Group.IsUngrouped ? "新建會話…" : "新建會話") };
		itemNew.Click += (_, _) => Vm.NewSessionRequested?.Invoke(cwd);
		var itemNewWs = new MenuItem { Header = Todo.I18n("新建工作區…") };
		itemNewWs.Click += (_, _) => Vm.NewWorkspaceRequested?.Invoke();
		var itemReveal = new MenuItem {
			Header = Todo.I18n("在資料夾顯示"),
			IsEnabled = !Group.IsUngrouped && cwd.Length > 0,
		};
		itemReveal.Click += (_, _) => Vm.RevealRequested?.Invoke(cwd);
		var itemDelete = new MenuItem {
			Header = Todo.I18n("刪除工作區"),
			IsEnabled = Group.IsRegistered && Vm.Workspaces is not null && cwd.Length > 0,
		};
		if (!itemDelete.IsEnabled) {
			ToolTip.SetTip(itemDelete, Todo.I18n("只有已註冊的工作區可以刪除"));
		}
		itemDelete.Click += (_, _) => Vm.RequestDeleteWorkspace(cwd);
		menu.Items.Add(itemNew);
		menu.Items.Add(itemNewWs);
		menu.Items.Add(itemReveal);
		menu.Items.Add(itemDelete);
		return menu;
	}

	private partial bool IsGroupExpanded(str Key) {
		// 搜尋期間一律展開（僅顯示層覆蓋）：若仍按收起態隱藏行，
		// 命中會話的分組只剩組頭、結果看不見，看起來像「搜不到」。
		// 退出搜尋後各自恢復 `_GroupExpanded` 存的狀態，覆蓋不落盤。
		if (Vm.SearchText.Trim().Length > 0) {
			return true;
		}
		// 從未觸碰的組默認收起（dsh 語義）；選中組由 RebuildGroups 補一次自動展開。
		return _GroupExpanded.TryGetValue(Key, out var expanded) && expanded;
	}

	private partial void ToggleExpanded(str Key) {
		// 搜尋進行中組頭不收起：此時顯示被覆蓋爲全展開，點擊若仍改內部狀態，
		// 箭頭與行列都不動，看起來像按鈕失靈；退出搜尋後再允許收起。
		if (Vm.SearchText.Trim().Length > 0) {
			return;
		}
		// 原地翻轉並落進明細表：翻轉過的組即爲「使用者明確設定」，
		// 之後不會再被「選中自動展開」覆蓋。同一顆組頭留在同一位置，
		// 第二次點同一座標仍是同一顆按鈕，能立即再展開。
		var expanded = !IsGroupExpanded(Key);
		_GroupExpanded[Key] = expanded;
		if (!_GroupControls.TryGetValue(Key, out var ui)) {
			return;
		}
		foreach (var row in ui.Rows) {
			row.IsVisible = expanded;
		}
		if (ui.Arrow is not null) {
			ui.Arrow.Text = expanded ? "▾" : "▸";
		}
	}

	private partial Control MkEmptyState(str Query) {
		var panel = new StackPanel { Spacing = 4, Margin = AppTheme.SidebarEmptyMargin };
		if (Query.Length > 0) {
			panel.Children(new TextBlock {
				Text = Todo.I18n("沒有符合的會話"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			});
			return panel;
		}
		// 零工作區（首次啟動）：直接給一顆可點的「新建工作區」按鈕。
		// 只靠「右鍵標題列」的隱藏入口＋一行提示文字, 新使用者根本無從發現——
		// 這裏是唯一的出生場景, 按鈕必須顯眼; 有工作區後此狀態不再出現, 不會多入口。
		panel.Children(
			new TextBlock {
				Text = Todo.I18n("尚無工作區"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			new Button {
				Content = Todo.I18n("＋ 新建工作區"),
				FontSize = AppTheme.FontSmall,
				MinHeight = AppTheme.ControlHeight,
				CornerRadius = new CornerRadius(0),
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Left,
				Padding = AppTheme.SidebarNewPadding,
				Background = AppTheme.CapsuleBg,
				Foreground = AppTheme.TextPrimary,
				BorderThickness = new Thickness(0),
			}.OnClick(_ => Vm.NewWorkspaceRequested?.Invoke())
		);
		return panel;
	}

}
