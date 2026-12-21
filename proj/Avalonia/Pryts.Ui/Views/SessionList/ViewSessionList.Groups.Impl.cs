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
		var selectionChanged = !str.Equals(_LastSelectedCwd, selectedKey, StringComparison.Ordinal);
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
			controls.AddRange(MkWorkspaceGroupControls(group, selectedKey, selectionChanged));
		}
		if (groups.Count == 0) {
			controls.Add(MkEmptyState(Vm.SearchText.Trim()));
		}
		_GroupsHost.Children(controls.ToArray());
		if (_Scroll is not null && oldOffset.Y > 0) {
			_Scroll.Offset = new Vector(_Scroll.Offset.X, oldOffset.Y);
		}
		_LastSelectedCwd = selectedKey;
	}

	private partial IList<Control> MkWorkspaceGroupControls(SessionGroupView Group, str SelectedKey, bool SelectionChanged) {
		var controls = new List<Control>();
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		if (SelectionChanged && key == SelectedKey) {
			_ExpandedCwds.Add(key);
		}
		var expanded = _ExpandedCwds.Contains(key);
		var ui = new GroupControls {
			ExtraCount = Math.Max(0, Group.All.Count - 8),
		};
		controls.Add(MkWorkspaceHead(Group, expanded, ui));
		var first = Group.All.Take(8).ToList();
		for (var i = 0; i < first.Count; i++) {
			var meta = first[i];
			controls.Add(MkSessionRow(meta, Vm.Selected?.Id == meta.Id));
		}
		if (Group.All.Count > 8) {
			// 「展開／收起」固定在第 8 列之後、其餘會話之前；展開只切換可見性，不換位置。
			controls.Add(MkExpandMoreButton(Group, expanded, ui));
			for (var i = 8; i < Group.All.Count; i++) {
				var meta = Group.All[i];
				var row = MkSessionRow(meta, Vm.Selected?.Id == meta.Id);
				row.IsVisible = expanded;
				ui.ExtraRows.Add(row);
				controls.Add(row);
			}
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

	private partial Button MkExpandMoreButton(SessionGroupView Group, bool Expanded, GroupControls Ui) {
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		var text = new TextBlock {
			Text = Expanded
				? Todo.I18n("收起")
				: Todo.I18n($"展開其餘 {Group.All.Count - 8} 個會話"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		Ui.MoreLabel = text;
		var btn = new Button {
			Content = text,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarGroupMoreMargin,
		};
		Ui.More = btn;
		btn.OnClick(_ => ToggleExpanded(key));
		ToolTip.SetTip(btn, Expanded ? Todo.I18n("收起此工作區的其餘會話") : Todo.I18n("展開此工作區的其餘會話"));
		return btn;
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

	private partial void ToggleExpanded(str Key) {
		// 原地切換可見性與文字：同一顆按鈕留在同一位置，焦點不轉移，
		// 第二次點同一座標仍是同一顆按鈕，能立即收起／再展開。
		var expanded = !_ExpandedCwds.Remove(Key);
		if (expanded) {
			_ExpandedCwds.Add(Key);
		}
		if (!_GroupControls.TryGetValue(Key, out var ui)) {
			return;
		}
		foreach (var row in ui.ExtraRows) {
			row.IsVisible = expanded;
		}
		if (ui.Arrow is not null) {
			ui.Arrow.Text = expanded ? "▾" : "▸";
		}
		if (ui.MoreLabel is not null) {
			ui.MoreLabel.Text = expanded
				? Todo.I18n("收起")
				: Todo.I18n($"展開其餘 {ui.ExtraCount} 個會話");
		}
		if (ui.More is not null) {
			ToolTip.SetTip(ui.More, expanded
				? Todo.I18n("收起此工作區的其餘會話")
				: Todo.I18n("展開此工作區的其餘會話"));
		}
	}

}
