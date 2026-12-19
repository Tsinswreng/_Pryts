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
		// Children(...) 是附加語義；整批重建前先清掉上一輪的控件樹，避免重複列。
		_GroupsHost.Children.Clear();
		_RowBtns.Clear();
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
		_LastSelectedCwd = selectedKey;
	}

	private partial IList<Control> MkWorkspaceGroupControls(SessionGroupView Group, str SelectedKey, bool SelectionChanged) {
		var controls = new List<Control>();
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		if (SelectionChanged && key == SelectedKey) {
			_ExpandedCwds.Add(key);
		}
		var expanded = _ExpandedCwds.Contains(key);
		controls.Add(MkWorkspaceHead(Group, expanded));
		var shown = expanded ? Group.All : Group.All.Take(8).ToList();
		for (var i = 0; i < shown.Count; i++) {
			var meta = shown[i];
			controls.Add(MkSessionRow(meta, Vm.Selected?.Id == meta.Id));
		}
		if (Group.All.Count > 8) {
			var more = MkExpandMoreButton(Group, expanded);
			if (expanded) {
				// 展開後把「收起」按鈕固定在第 8 列之後、其餘會話之前；滑鼠不用追著它跑。
				controls.Insert(9, more);
			} else {
				controls.Add(more);
			}
		}
		return controls;
	}

	private partial Grid MkWorkspaceHead(SessionGroupView Group, bool Expanded) {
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
		headContent.Children(
			new TextBlock {
				Text = Expanded ? "▾" : "▸",
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			},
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
		head.OnClick(_ => {
			ToggleExpanded(key);
			RebuildGroups();
		});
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

	private partial Button MkExpandMoreButton(SessionGroupView Group, bool Expanded) {
		var key = SessionGroupProjector.GroupKeyOfGroup(Group);
		var text = new TextBlock {
			Text = Expanded
				? Todo.I18n("收起")
				: Todo.I18n($"展開其餘 {Group.All.Count - 8} 個會話"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		var btn = new Button {
			Content = text,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarGroupMoreMargin,
		};
		btn.OnClick(_ => {
			ToggleExpanded(key);
			RebuildGroups();
		});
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
		panel.Children(
			new TextBlock {
				Text = Todo.I18n("尚無工作區"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			new TextBlock {
				Text = Todo.I18n("右鍵上方「工作區」標題，選「新建工作區…」開始。"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);
		return panel;
	}

	private partial void ToggleExpanded(str Key) {
		if (!_ExpandedCwds.Remove(Key)) {
			_ExpandedCwds.Add(Key);
		}
	}

}
