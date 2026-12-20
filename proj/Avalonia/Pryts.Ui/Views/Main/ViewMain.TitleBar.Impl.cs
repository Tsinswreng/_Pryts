namespace Pryts.Ui.Views.Main;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Tsinswreng.Avln.Grid;

// 實現文件（標題欄）：自繪標題欄與視窗控制按鈕；聲明見 ViewMain.cs。
public partial class ViewMain {
	public partial Control MkTitleBar(VmMain Vm) {
		// 自繪標題欄：系統標題列在黑底上會留下淺色邊框與圓角，與整體視覺不一致。
		var bar = new Grid {
			Height = AppTheme.TitleBarHeight,
			Background = AppTheme.WindowBg,
		};
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var left = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 8,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 0, 0),
		};
		var sideToggle = new Button {
			Content = new TextBlock {
				Text = "◧",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextMuted,
			},
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = new Thickness(6, 2),
			VerticalAlignment = VAlign.Center,
		};
		sideToggle.OnClick(_ => SetSidebarCollapsed(!SidebarCollapsed));
		ToolTip.SetTip(sideToggle, Todo.I18n("收合或展開側欄"));
		// 側欄開關常駐在標題欄：收合／展開都點同一顆，座標不隨主區位移而改變。
		_BtnExpandSidebar = sideToggle;
		left.Children(
			sideToggle,
			new Image {
				Source = App.MkAppBitmap(),
				Width = 20,
				Height = 20,
				Stretch = Stretch.Uniform,
				VerticalAlignment = VAlign.Center,
			},
			new TextBlock {
				Text = "Pryts",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				VerticalAlignment = VAlign.Center,
			}
		);
		Grid.SetColumn(left, 0);
		bar.Children(left);

		// 中間空白是拖曳區: 只在按到 Bar 本身（不是按鈕）時才拖。
		var drag = new Border { Background = Brushes.Transparent };
		Grid.SetColumn(drag, 1);
		bar.Children(drag);

		var right = MkWindowButtons();
		Grid.SetColumn(right, 2);
		bar.Children(right);

		drag.PointerPressed += (_, E) => {
			if (E.GetCurrentPoint(drag).Properties.IsLeftButtonPressed) {
				MkTopLevelWindow()?.BeginMoveDrag(E);
			}
		};
		drag.DoubleTapped += (_, _) => ToggleMaximize();
		return bar;
	}

	private partial StackPanel MkWindowButtons() {
		var right = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 0,
			HorizontalAlignment = HAlign.Right,
		};
		var max = MkWindowButton("□", ToggleMaximize, false, Todo.I18n("最大化／還原"));
		BtnMax = max;
		right.Children(
			MkWindowButton("—", () => {
				if (MkTopLevelWindow() is { } window) {
					window.WindowState = WindowState.Minimized;
				}
			}, false, Todo.I18n("最小化")),
			max,
			MkWindowButton("✕", () => MkTopLevelWindow()?.Close(), true, Todo.I18n("關閉"))
		);
		return right;
	}

	public partial Button MkWindowButton(str Glyph, Action Do, bool IsClose, str Tip) {
		var btn = new Button {
			Content = new TextBlock {
				Text = Glyph,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				HorizontalAlignment = HAlign.Center,
				VerticalAlignment = VAlign.Center,
			},
			Width = 46,
			Height = AppTheme.TitleBarHeight,
			Padding = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			BorderThickness = new Thickness(0),
			Background = Brushes.Transparent,
			HorizontalContentAlignment = HAlign.Center,
			VerticalContentAlignment = VAlign.Center,
		};
		btn.PointerEntered += (_, _) => {
			btn.Background = IsClose ? AppTheme.DangerBg : AppTheme.CapsuleBg;
		};
		btn.PointerExited += (_, _) => {
			btn.Background = Brushes.Transparent;
		};
		btn.OnClick(_ => Do());
		ToolTip.SetTip(btn, Tip);
		return btn;
	}

	public partial void ToggleMaximize() {
		var window = MkTopLevelWindow();
		if (window is null) {
			return;
		}
		window.WindowState = window.WindowState == WindowState.Maximized
			? WindowState.Normal
			: WindowState.Maximized;
		UpdateMaximizeGlyph();
	}

	public partial Window? MkTopLevelWindow() {
		return TopLevel.GetTopLevel(this) as Window;
	}

	public partial void UpdateMaximizeGlyph() {
		if (BtnMax?.Content is TextBlock text) {
			text.Text = MkTopLevelWindow()?.WindowState == WindowState.Maximized ? "❐" : "□";
		}
	}
}
