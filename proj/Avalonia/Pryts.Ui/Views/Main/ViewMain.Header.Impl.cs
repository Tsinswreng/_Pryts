namespace Pryts.Ui.Views.Main;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Pryts.Ui.Views.Settings;
using Tsinswreng.Avln.Grid;

// 實現文件（主區）：標題列、頁籤、軌跡、狀態列與配額對話框；聲明見 ViewMain.cs。
public partial class ViewMain {
	public partial Control MkMainColumn(VmMain Vm) {
		var main = new Grid { Background = AppTheme.WindowBg };
		main.RowDefinitions = new RowDefinitions("Auto,*,Auto");

		_ViewChat = new ViewChat();
		// 對話區（重新生成／fork）切到新會話時，同步左側清單的選中項。
		_ViewChat.Vm.SessionSwitched = Vm.OnSessionSwitched;
		// 效-7 接線：對話區每套用一條事件，轉發給主窗 Vm 的增量統計器。
		_ViewChat.Vm.EvApplied = Ev => Vm.FeedStat(Ev);
		// 功-5：`/cwd` 或 `/model` 改了會話中繼資料，刷新主窗體的選中 meta 與側欄分組。
		_ViewChat.Vm.SessionMetaChanged = Id => Vm.OnSessionMetaChanged(Id);

		var header = MkMainHeader(Vm);
		var body = new Grid();
		var trail = MkTrailPanel(Vm);
		body.Children(_ViewChat, trail);
		_ViewChat.IsVisible(Vm, x => x.IsChatTab);
		var status = MkBottomStatus(Vm);
		Grid.SetRow(header, 0);
		Grid.SetRow(body, 1);
		Grid.SetRow(status, 2);
		main.Children(header, body, status);
		return main;
	}

	private partial Control MkMainHeader(VmMain Vm) {
		var header = MkHeader(Vm);
		var tabs = MkTabs(Vm);
		var headerGrid = new Grid();
		headerGrid.RowDefinitions = new RowDefinitions("30,38");
		Grid.SetRow(header, 0);
		Grid.SetRow(tabs, 1);
		headerGrid.Children(header, tabs);
		return new Border {
			MinHeight = AppTheme.HeaderMinHeight,
			Padding = AppTheme.HeaderPadding,
			Background = AppTheme.WindowBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = AppTheme.HeaderBorderThickness,
			Child = headerGrid,
		};
	}

	private partial Control MkTrailPanel(VmMain Vm) {
		// 軌跡頁: 左邊列出本會話的事件行, 右邊看選中項的詳情（詳情可捲動）。
		var trailGrid = new Grid();
		trailGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(340, GridUnitType.Pixel)));
		trailGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		var trailList = new ListBox { Background = AppTheme.PanelBg };
		trailList.ItemsSource(_ViewChat!.Vm, x => x.Trail);
		trailList.ItemTemplate(new FuncDataTemplate<VmTrailItem>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return new Border { Padding = new Thickness(8, 4), Child = MkTrailRow(Item) };
		}));
		var detail = new SelectableTextBlock {
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
			Padding = new Thickness(12),
		};
		trailList.SelectionChanged += (_, _) => {
			detail.Text = trailList.SelectedItem is VmTrailItem one ? one.Detail : "";
		};
		var detailScroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = detail,
		};

		Grid.SetColumn(trailList, 0);
		Grid.SetColumn(detailScroll, 1);
		trailGrid.Children(trailList, detailScroll);
		trailGrid.IsVisible(Vm, x => x.IsTrailTab);
		return trailGrid;
	}

	private static partial Control MkTrailRow(VmTrailItem Item) {
		var row = new Grid();
		row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(48, GridUnitType.Pixel)));
		row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(96, GridUnitType.Pixel)));
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		var time = new TextBlock {
			Text = Item.TimeText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		var kind = new TextBlock {
			Text = Item.KindText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		var snippet = new TextBlock {
			Text = Item.Summary,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VAlign.Center,
		};
		Grid.SetColumn(time, 0);
		Grid.SetColumn(kind, 1);
		Grid.SetColumn(snippet, 2);
		row.Children(time, kind, snippet);
		return row;
	}

	public partial Control MkHeader(VmMain Vm) {
		var bar = new Grid {
			Height = AppTheme.HeaderHeight,
			Background = Brushes.Transparent,
			Margin = AppTheme.HeaderMargin,
		};
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var left = MkHeaderLeft(Vm);
		var caps = MkHeaderCaps(Vm);
		Grid.SetColumn(left, 0);
		Grid.SetColumn(caps, 1);
		bar.Children(left, caps);
		return bar;
	}

	private partial Control MkHeaderLeft(VmMain Vm) {
		var left = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = AppTheme.HeaderLeftSpacing,
			VerticalAlignment = VAlign.Center,
		};
		_BtnExpandSidebar = new Button {
			Content = new TextBlock {
				Text = "▶",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextMuted,
			},
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = AppTheme.ExpandButtonPadding,
			VerticalAlignment = VAlign.Center,
			IsVisible = SidebarCollapsed,
		};
		_BtnExpandSidebar.OnClick(_ => SetSidebarCollapsed(false));
		ToolTip.SetTip(_BtnExpandSidebar, Todo.I18n("展開側欄"));
		var title = new TextBlock {
			FontSize = AppTheme.FontLarge,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		title.Text(Vm, x => x.TitleText);
		left.Children(_BtnExpandSidebar, title);
		return left;
	}

	private partial Control MkHeaderCaps(VmMain Vm) {
		var caps = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 0,
			Height = AppTheme.HeaderCapsuleHeight,
			VerticalAlignment = VAlign.Center,
		};
		var perm = MkCapsuleText();
		perm.Text(Vm, x => x.ModeText);
		var job = MkCapsuleText();
		job.Text(Vm, x => x.JobText);
		var jobCap = MkCapsuleBorder(job);
		ToolTip.SetTip(jobCap, Todo.I18n("後台任務"));
		var quota = MkCapsuleText();
		quota.Text(Vm, x => x.QuotaText);
		var quotaCap = new Button {
			Content = quota,
			Background = AppTheme.CapsuleBg,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = AppTheme.CapsulePadding,
			Height = AppTheme.HeaderCapsuleHeight,
			MinHeight = AppTheme.HeaderCapsuleHeight,
			Margin = new Thickness(0),
		};
		quotaCap.OnClick(_ => OpenQuotaDialog());
		ToolTip.SetTip(quotaCap, Todo.I18n("子智能體配額"));
		caps.Children(MkCapsuleBorder(perm), jobCap, quotaCap);
		return new Border {
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(0),
			Child = caps,
			VerticalAlignment = VAlign.Center,
		};
	}

	private static partial Border MkCapsuleBorder(Control Child) {
		return new Border {
			Background = AppTheme.CapsuleBg,
			CornerRadius = new CornerRadius(0),
			Padding = AppTheme.CapsulePadding,
			Height = AppTheme.HeaderCapsuleHeight,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(0, 0, 1, 0),
			Child = Child,
		};
	}

	private static partial TextBlock MkCapsuleText() {
		return new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
	}

	public partial Control MkTabs(VmMain Vm) {
		// 列佈局用 StackGrid：兩個頁籤自動落號，右側留白欄手動指定（Star 佔位）。
		var bar = new StackGrid(IsRow: false) {
			Height = AppTheme.TabHeight,
			Margin = AppTheme.TabsMargin,
		};
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		Control MkTab(ETab Tab, bool Chat) {
			var label = new TextBlock {
				// 顯示文本經 Vm.TabText 翻譯；邏輯值是枚舉，文案改動不影響判斷。
				Text = Vm.TabText(Tab),
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextSecondary,
				VerticalAlignment = VAlign.Center,
				HorizontalAlignment = HAlign.Center,
			};
			void ApplyTabColor() {
				label.Foreground = (Chat ? Vm.IsChatTab : Vm.IsTrailTab)
					? AppTheme.Accent
					: AppTheme.TextSecondary;
			}
			ApplyTabColor();
			Vm.PropertyChanged += (_, E) => {
				if (E.PropertyName is nameof(VmMain.ActiveTab)
					or nameof(VmMain.IsChatTab)
					or nameof(VmMain.IsTrailTab)) {
					ApplyTabColor();
				}
			};
			var ind = new Border {
				Height = 2,
				Background = AppTheme.TabIndicator,
				HorizontalAlignment = HAlign.Stretch,
			};
			if (Chat) {
				ind.IsVisible(Vm, x => x.IsChatTab);
			} else {
				ind.IsVisible(Vm, x => x.IsTrailTab);
			}
			var stack = new Grid { Height = AppTheme.TabHeight };
			stack.RowDefinitions = new RowDefinitions("*,Auto");
			Grid.SetRow(label, 0);
			Grid.SetRow(ind, 1);
			stack.Children(label, ind);

			var btn = new Button {
				Content = stack,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Padding = new Thickness(16, 0),
				Height = AppTheme.TabHeight,
			};
			btn.OnClick(_ => Vm.SelectTab(Tab));
			btn.PointerEntered += (_, _) => label.Foreground = AppTheme.TextPrimary;
			btn.PointerExited += (_, _) => ApplyTabColor();
			return btn;
		}

		var chatTab = MkTab(ETab.Chat, Chat: true);
		var trailTab = MkTab(ETab.Trail, Chat: false);
		bar.Children(chatTab, trailTab);
		return bar;
	}

	public partial Control MkBottomStatus(VmMain Vm) {
		var bar = new Grid {
			Height = AppTheme.StatusHeight,
			Background = AppTheme.PanelBg,
			Margin = AppTheme.StatusBarMargin,
		};
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var left = new TextBlock {
			Text = Vm.TurnStepsText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = AppTheme.StatusLeftMargin,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		left.Text(Vm, x => x.TurnStepsText);
		ToolTip.SetTip(left, Todo.I18n("本會話輪數、助手步數與輸出速度"));

		var center = new TextBlock {
			Text = Vm.UsageText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Center,
			Margin = AppTheme.StatusCenterMargin,
		};
		center.Text(Vm, x => x.UsageText);
		ToolTip.SetTip(center, Todo.I18n("累計 token 與快取命中率"));

		var context = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = AppTheme.StatusContextSpacing,
			VerticalAlignment = VAlign.Center,
			Margin = AppTheme.StatusRightMargin,
		};
		var pct = new TextBlock {
			Text = Vm.ContextText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		pct.Text(Vm, x => x.ContextText);
		var progress = new ProgressBar {
			Minimum = 0,
			Maximum = 100,
			Width = AppTheme.ContextBarWidth,
			Height = AppTheme.ContextBarHeight,
			VerticalAlignment = VAlign.Center,
			Foreground = AppTheme.Accent,
			Background = AppTheme.BorderColor,
		};
		progress.Value(Vm, x => x.ContextPercent);
		context.Children(pct, progress);

		Grid.SetColumn(left, 0);
		Grid.SetColumn(center, 1);
		Grid.SetColumn(context, 2);
		bar.Children(left, center, context);
		return bar;
	}

	public partial void OpenQuotaDialog() {
		Vm.BeginQuotaEdit();
		var panel = new StackPanel { Spacing = AppTheme.QuotaDialogSpacing, Margin = AppTheme.QuotaDialogPadding };
		panel.Children(
			new TextBlock {
				Text = Todo.I18n("子智能體額度"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Todo.I18n($"已建立 {Vm.QuotaUsed} · 上限 {Vm.QuotaLimit}"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			}
		);

		var draft = new TextBlock {
			Text = Vm.QuotaLimitDraft.ToString(),
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Center,
			MinWidth = 36,
		};
		var minus = new Button { Content = "－", Width = 32, Height = 28, Padding = new Thickness(0) };
		minus.OnClick(_ => {
			Vm.DecreaseQuotaDraft();
			draft.Text = Vm.QuotaLimitDraft.ToString();
		});
		ToolTip.SetTip(minus, Todo.I18n("減少"));
		var plus = new Button { Content = "＋", Width = 32, Height = 28, Padding = new Thickness(0) };
		plus.OnClick(_ => {
			Vm.IncreaseQuotaDraft();
			draft.Text = Vm.QuotaLimitDraft.ToString();
		});
		ToolTip.SetTip(plus, Todo.I18n("增加"));
		var stepper = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
		stepper.Children(
			new TextBlock {
				Text = Todo.I18n("本會話上限"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
				Width = 90,
			},
			minus,
			draft,
			plus
		);
		panel.Children(stepper);
		panel.Children(new TextBlock {
			Text = Todo.I18n("0 表示不限；只有你能改，模型沒有修改工具。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		});

		var buttons = new Grid();
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		var cancel = new Button { Content = Todo.I18n("取消"), Height = 32 };
		var ok = new Button { Content = Todo.I18n("確定"), Height = 32 };
		ok.Classes.Add(AppTheme.Cls.Primary);
		Grid.SetColumn(cancel, 0);
		Grid.SetColumn(ok, 1);
		buttons.Children(cancel, ok);
		panel.Children(buttons);

		var window = MkOwnedDialog(panel, Todo.I18n("子智能體額度"), 360, 260);
		if (window is null) {
			return;
		}
		window.CanResize = false;
		cancel.OnClick(_ => window.Close());
		ok.OnClick(_ => {
			Vm.ConfirmQuota();
			window.Close();
		});
		ShowOwnedDialog(window);
	}
}
