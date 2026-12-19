namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Pryts.Core.Llm;
using Tsinswreng.Avln.Grid;

using Vm = VmChat;

// 實現文件（工具卡片）：工具行的狀態、摘要、折疊與展開體的參數／結果區塊。
public partial class ViewChat {

	public partial Control MkToolCard(VmChatToolItem Item) {
		// 標頭與展開體各自成形；標頭本身就是折疊開關，展開體只在展開時掛在樹上。
		var stack = new StackPanel { Spacing = 4 };
		stack.Children(MkToolHead(Item), MkToolBody(Item));
		return new Border {
			Background = Brushes.Transparent,
			Padding = new Thickness(0, 0, 0, 2),
			HorizontalAlignment = HAlign.Stretch,
			Child = stack,
		};
	}

	private partial Control MkToolHead(VmChatToolItem Item) {
		// 1: 標頭內容：狀態色塊＋動作標題＋摘要＋狀態＋耗時＋箭頭，排成一行。
		// 照 dsh 的過程行: 24 高、無卡片底、只有一條 0.5px 下邊線；摘要撐滿剩餘寬度。
		// 用 StackGrid 依加入順序自動落列。原生 Grid 的 .Cols(...) 只設列定義,
		// 不替子項寫 Grid.Column, 狀態色塊、標題、摘要、狀態、耗時、箭頭會全擠在第 0 列而疊字。
		var headContent = new StackGrid(IsRow: false) {
			ColumnSpacing = 8,
			MinHeight = 24,
		}.Cols("Auto,Auto,*,Auto,Auto,Auto");
		headContent.Children(
			MkToolDot(Item),
			MkToolName(Item),
			MkToolSummary(Item),
			MkToolState(Item),
			MkToolElapsed(Item),
			MkToolChevron(Item)
		);

		// 2: 標頭本身就是折疊開關：整行可點（dsh DisclosureRow 的 expandOnRowClick），
		//    箭頭只是指示器、不是唯一點擊區；運行中不可收起（沒有內容可收）。
		var head = new Button {
			Content = headContent,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0, 0, 0, 0.5),
			BorderBrush = ChatStyles.ToolCardBorder,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(0),
			MinHeight = 24,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Cursor = new Cursor(StandardCursorType.Hand),
		};
		head.OnClick(_ => Item.ToggleCard());
		// 運行中尚無結果可看，整行仍可點但先不給「已展開」的視覺；到達結果後第一次點擊展開。
		head.IsEnabled(Item, x => x.HasResult);
		return head;
	}

	private partial Control MkToolBody(VmChatToolItem Item) {
		// 展開體：參數與結果。只有展開時才掛在樹上（dsh 的 `{open && children}`）。
		var body = new StackPanel { Spacing = 4 };
		body.IsVisible(Item, x => x.ShowBody);
		body.Children(MkToolArgsBox(Item), MkToolResultBox(Item));
		return body;
	}

	private partial Control MkToolDot(VmChatToolItem Item) {
		var dot = new Border {
			Width = 8,
			Height = 8,
			CornerRadius = ChatStyles.ZeroRadius,
			VerticalAlignment = VAlign.Center,
		};
		dot.Background(Item, x => x.StateBrush);
		return dot;
	}

	private partial Control MkToolName(VmChatToolItem Item) {
		var name = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap,
		};
		name.Text(Item, x => x.Title);
		return name;
	}

	private partial Control MkToolSummary(VmChatToolItem Item) {
		// 摘要佔 star 欄：長 description 或命令由 TextBlock 按實際寬度省略，不用再手動截短。
		var summary = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap,
		};
		summary.Text(Item, x => x.Summary);
		return summary;
	}

	private partial Control MkToolState(VmChatToolItem Item) {
		var state = new TextBlock {
			FontSize = AppTheme.FontSmall,
			VerticalAlignment = VAlign.Center,
		};
		state.Text(Item, x => x.StateText);
		state.Foreground(Item, x => x.StateBrush);
		return state;
	}

	private partial Control MkToolElapsed(VmChatToolItem Item) {
		var elapsed = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		elapsed.Text(Item, x => x.ElapsedText);
		elapsed.IsVisible(Item, x => x.HasElapsed);
		return elapsed;
	}

	[Doc("""
	右側的折疊指示箭頭。
	*純指示器*: 點擊區是整行（dsh DisclosureRow 的 expandOnRowClick），
	箭頭只告訴使用者「點了會展開還是收起」，不是唯一可點的地方。
	運行中還沒有結果可看，箭頭藏起來以免誤導。
	""")]
	private partial Control MkToolChevron(VmChatToolItem Item) {
		var chevron = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		chevron.Text(Item, x => x.HeaderGlyph);
		chevron.IsVisible(Item, x => x.HasResult);
		return chevron;
	}

	private partial Control MkToolArgsBox(VmChatToolItem Item) {
		var argsText = new TextBlock {
			Text = Item.ArgsDisplay,
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		var argsScroll = new ScrollViewer {
			MaxHeight = ChatStyles.MaxToolBoxHeight,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Background = AppTheme.InputBg,
			Padding = new Thickness(6),
			Content = argsText,
		};
		return argsScroll;
	}

	private partial Control MkToolResultBox(VmChatToolItem Item) {
		var resultTitle = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		resultTitle.Text(Item, x => x.ResultHeader);

		var resultText = new SelectableTextBlock {
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		resultText.Text(Item, x => x.ResultDisplay);

		var resultScroll = new ScrollViewer {
			MaxHeight = ChatStyles.MaxToolBoxHeight,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Background = AppTheme.InputBg,
			Padding = new Thickness(6),
			Content = resultText,
		};
		var box = new StackPanel { Spacing = 4 };
		box.Children(resultTitle, resultScroll);
		return box;
	}
}
