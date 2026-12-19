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

	private static partial str Relative(i64 Ms) {
		if (Ms <= 0) {
			return "";
		}
		var delta = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Ms;
		var min = delta / 60000;
		if (min < 1) {
			return Todo.I18n("剛剛");
		}
		if (min < 60) {
			return Todo.I18n($"{min} 分鐘");
		}
		var hour = min / 60;
		if (hour < 24) {
			return Todo.I18n($"{hour} 小時");
		}
		var day = hour / 24;
		return Todo.I18n($"{day} 天");
	}

	private static partial Button MkIconBtn(str Glyph, str Tip, Action Act) {
		var label = new TextBlock {
			Text = Glyph,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};
		var btn = new Button {
			Content = label,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Width = AppTheme.IconButtonSize,
			Height = AppTheme.IconButtonSize,
			Padding = AppTheme.IconButtonPadding,
			HorizontalContentAlignment = HAlign.Center,
		};
		btn.PointerEntered += (_, _) => {
			btn.Background = AppTheme.IconHoverBg;
			label.Foreground = AppTheme.Accent;
		};
		btn.PointerExited += (_, _) => {
			btn.Background = Brushes.Transparent;
			label.Foreground = AppTheme.TextMuted;
		};
		ToolTip.SetTip(btn, Tip);
		btn.OnClick(_ => Act());
		return btn;
	}

	private partial Button MkSessionRow(SessMeta Meta, bool Selected) {
		var titleText = str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
		var row = new Grid { Height = AppTheme.SidebarSessionRowHeight };
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var title = new TextBlock {
			Text = titleText,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap,
			VerticalAlignment = VAlign.Center,
			Margin = AppTheme.SidebarSessionTitleMargin,
			// 星號欄要能縮到 0, 標題才會被省略而不是壓在時間上。
			MinWidth = 0,
			ClipToBounds = true,
		};
		var ago = new TextBlock {
			Text = Relative(Meta.UpdatedAt),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			MinWidth = 44,
			TextAlignment = TextAlignment.Right,
			Margin = new Thickness(6, 0, 4, 0),
		};
		var pinMark = new TextBlock {
			Text = "📌",
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			IsVisible = Vm.IsPinned(Meta),
			Margin = AppTheme.SidebarPinMargin,
		};
		var actions = new StackPanel {
			Orientation = Orientation.Horizontal,
			// 兩個圖標按鈕直接相接，不留點擊空洞。
			Spacing = 0,
			IsVisible = false,
		};
		var flyout = MkSessionFlyout(Meta);
		Button? moreBtn = null;
		moreBtn = MkIconBtn("⋯", Todo.I18n("會話選單"), () => {
			if (moreBtn is not null) {
				flyout.ShowAt(moreBtn);
			}
		});
		var del = MkIconBtn("✕", Todo.I18n("刪除會話"), () => Vm.RequestDelete(Meta));
		actions.Children(moreBtn, del);

		Grid.SetColumn(title, 0);
		Grid.SetColumn(ago, 1);
		Grid.SetColumn(pinMark, 2);
		Grid.SetColumn(actions, 3);
		row.Children(title, ago, pinMark, actions);

		var btn = new Button {
			Content = row,
			Background = Selected ? AppTheme.SelectedBg : Brushes.Transparent,
			BorderBrush = Selected ? AppTheme.Accent : Brushes.Transparent,
			BorderThickness = new Thickness(3, 0, 0, 0),
			CornerRadius = new CornerRadius(0),
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Padding = new Thickness(0),
			ContextFlyout = flyout,
		};
		btn.OnClick(_ => Vm.Selected = Meta);
		btn.PointerEntered += (_, _) => {
			if (Vm.Selected?.Id != Meta.Id) {
				btn.Background = AppTheme.HoverBg;
			}
			actions.IsVisible = true;
		};
		btn.PointerExited += (_, _) => {
			if (Vm.Selected?.Id != Meta.Id) {
				btn.Background = Brushes.Transparent;
			}
			actions.IsVisible = false;
		};
		_RowBtns[Meta.Id] = btn;
		return btn;
	}

	private partial MenuFlyout MkSessionFlyout(SessMeta Meta) {
		var flyout = new MenuFlyout();
		foreach (var item in MkSessionMenuItems(Meta)) {
			flyout.Items.Add(item);
		}
		return flyout;
	}

	private partial IList<MenuItem> MkSessionMenuItems(SessMeta Meta) {
		var pin = new MenuItem {
			Header = Vm.IsPinned(Meta) ? Todo.I18n("📌 取消置頂") : Todo.I18n("📌 置頂會話"),
		};
		pin.Click += (_, _) => Vm.TogglePin(Meta);

		var rename = new MenuItem { Header = Todo.I18n("✎ 重命名") };
		rename.IsEnabled = Vm.Store is not null;
		if (!rename.IsEnabled) {
			ToolTip.SetTip(rename, Todo.I18n("會話存儲尚未註冊"));
		}
		rename.Click += (_, _) => Vm.BeginRename(Meta);

		var fork = new MenuItem { Header = Todo.I18n("⑂ 分叉會話") };
		fork.IsEnabled = Vm.ForkRequested is not null
			&& (Vm.CanFork?.Invoke() ?? true);
		if (!fork.IsEnabled) {
			ToolTip.SetTip(fork, Todo.I18n("會話服務尚未就緒，無法分叉"));
		}
		fork.Click += (_, _) => Vm.ForkRequested?.Invoke(Meta);

		var copy = new MenuItem { Header = Todo.I18n("⧉ 複製 Session ID") };
		copy.Click += (_, _) => Vm.CopyId(Meta);

		var archive = new MenuItem { Header = Todo.I18n("▣ 歸檔會話") };
		archive.Click += (_, _) => Vm.Archive(Meta);

		var delete = new MenuItem { Header = Todo.I18n("🗑 刪除會話") };
		delete.IsEnabled = Vm.Store is not null;
		if (!delete.IsEnabled) {
			ToolTip.SetTip(delete, Todo.I18n("會話存儲尚未註冊"));
		}
		delete.Click += (_, _) => Vm.RequestDelete(Meta);
		return [pin, rename, fork, copy, archive, delete];
	}

}
