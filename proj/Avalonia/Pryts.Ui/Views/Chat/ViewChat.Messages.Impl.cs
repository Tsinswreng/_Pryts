namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using LiveMarkdown.Avalonia;
using Pryts.Core.Llm;
using Tsinswreng.Avln.Grid;

using Vm = VmChat;

// 實現文件（消息區）：待辦、消息流、用戶／助手／系統／錯誤項、思考區塊與底部操作列。
public partial class ViewChat {

	public partial Control MkTodoPanel(Vm Vm) {
		// 1: 標頭與清單各自成形；沒有待辦時整區收起，不佔高度。
		var stack = new StackPanel { Spacing = 4 };
		stack.Children(MkTodoHeader(Vm), MkTodoList(Vm));

		var panel = new Border {
			Background = ChatStyles.ToolCardBg,
			BorderBrush = ChatStyles.ToolCardBorder,
			BorderThickness = new Thickness(1),
			Padding = ChatStyles.CardPadding,
			Margin = new Thickness(12, 8, 12, 0),
			Child = stack,
		};
		panel.IsVisible(Vm, x => x.HasTodos);
		return panel;
	}

	private partial Control MkTodoHeader(Vm Vm) {
		// 標頭：左邊是「待辦 1/3」，右邊是可折疊的切換鈕。
		// 用 StackGrid 自動給子項落列號。原生 Grid 的 .Cols(...) 只設列定義,
		// 不會替子項寫 Grid.Column, 子項會全擠在第 0 列而疊字。
		var header = new StackGrid(IsRow: false).Cols("*,Auto");
		var title = new TextBlock {
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
		};
		title.Text(Vm, x => x.TodoTitle);

		var toggle = new Button()
			.With(B => {
				B.OnClick(_ => Vm.ToggleTodo());
			})
			.Content(Todo.I18n("展開／收起"));
		header.Children(title, toggle);
		return header;
	}

	private partial Control MkTodoList(Vm Vm) {
		// 清單本體。唯讀文字，沒有勾選框；項目多時由內層 ScrollViewer 滾動。
		var list = new ItemsControl();
		list.ItemsSource(Vm, x => x.Todos);
		list.ItemTemplate(new FuncDataTemplate<VmChatTodoItem>((Item, _) => {
			if (Item is null) {
				return null;
			}
			var mark = new TextBlock {
				FontSize = AppTheme.FontNormal,
				VerticalAlignment = VAlign.Top,
				MinWidth = 18,
			};
			mark.Text(Item, x => x.Mark);
			mark.Foreground(Item, x => x.MarkBrush);

			var text = new TextBlock {
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				TextWrapping = TextWrapping.Wrap,
			};
			text.Text(Item, x => x.Text);

			return new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 6,
				Margin = new Thickness(0, 1),
			}.Children(mark, text);
		}));

		var scroll = new ScrollViewer {
			MaxHeight = 160,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = list,
		};
		scroll.IsVisible(Vm, x => x.TodoExpanded);
		return scroll;
	}

	public partial Control MkTranscript(Vm Vm) {
		var list = MkTranscriptList(Vm);
		AttachTranscriptScrollTracking(list);
		return list;
	}

	private partial ListBox MkTranscriptList(Vm Vm) {
		var list = new ListBox {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
			// 選中一則訊息沒有語義；稍後把選中項清掉，避免整列反白。
			SelectionMode = SelectionMode.Single,
			// 不用 VirtualizingStackPanel：真實 headless probe 證實，展開／收起改變單項高度後，
			// 它會用新的平均高度重估尚未實現項的座標（同一個 Scroll.Offset 下 item 的 content Y
			// 也會變），標頭因此跳走，第二次點擊就落到別的控件。對話區改用非虛擬化 StackPanel
			// 換取位置穩定；代價是長會話會一次建立全部項目容器（見類文檔的取捨說明）。
			ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel()),
		};
		list.Classes.Add(Cls.Transcript);
		_ListTranscript = list;

		// 點工具列／思考列的展開按鈕時，按鈕會取得焦點：
		// 1. 內層 ScrollViewer 預設會把取得焦點的控件 BringIntoView；
		// 2. ListBox 預設會把選中項自動滾到可見位置。
		// 兩者都會讓剛點的那一列跳走，使用者得追著滑鼠才能收起。
		// ListBox 的選中自動捲動在這裡關掉；內層 ScrollViewer 的焦點捲動由
		// AttachTranscriptScrollTracking 找到實際 ScrollViewer 後關（附加屬性設在 ListBox 上不生效）。
		list.AutoScrollToSelectedItem = false;

		// 讓每一列的容器撐滿寬度：氣泡才能靠左右對齊，文字也才有正確的換行寬度。
		list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) {
			Setters = {
				new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
				new Setter(Layoutable.MarginProperty, new Thickness(0)),
				new Setter(ContentControl.HorizontalContentAlignmentProperty, HAlign.Stretch),
				new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
				new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
			},
		});

		list.ItemsSource(Vm, x => x.Items);
		list.ItemTemplate(new FuncDataTemplate<VmChatItem>((Item, _) => {
			// 容器建立／回收時模板可能被以 null 呼叫；判空後回 null 是約定。
			if (Item is null) {
				return null;
			}
			return MkItem(Item);
		}));
		list.SelectionChanged += (_, _) => {
			if (list.SelectedItem is not null) {
				list.SelectedItem = null;
			}
		};

		// 清單自己就是滾動容器；水平方向不需要滾動條，文字會換行。
		ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
		ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Auto);
		list.ClipToBounds = true;
		return list;
	}

	private partial void AttachTranscriptScrollTracking(ListBox List) {
		// 1: ListBox 的模板子項才是實際的 ScrollViewer；模板套用、掛上視覺樹與初次建立時
		//    都要找到它（換模板時會換一個 ScrollViewer）。
		List.TemplateApplied += (_, _) => ConfigureTranscriptScrollViewer(List);
		List.AttachedToVisualTree += (_, _) => ConfigureTranscriptScrollViewer(List);
		ConfigureTranscriptScrollViewer(List);
	}

	private partial void ConfigureTranscriptScrollViewer(ListBox List) {
		var sv = List.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
		if (sv is null) {
			return;
		}
		// 1: 焦點落在切換按鈕時不自動 BringIntoView。BringIntoViewOnFocusChange 是
		//    ScrollViewer 讀「自己」的附加屬性；設在 ListBox 上不會影響內層 ScrollViewer，
		//    必須設在這個實際的 ScrollViewer 上，否則點展開／收起會把該列捲走。
		DisableBringIntoViewOnFocusChange(sv);

		// 2: 同一個 ScrollViewer 只掛一次 ScrollChanged；追蹤「是否停在底部」。
		if (ReferenceEquals(_TranscriptScrollViewer, sv)) {
			return;
		}
		_TranscriptScrollViewer = sv;
		sv.ScrollChanged += (_, _) => {
			_AtBottom = sv.Offset.Y + sv.Viewport.Height >= sv.Extent.Height - 8;
		};
		_AtBottom = sv.Offset.Y + sv.Viewport.Height >= sv.Extent.Height - 8;
	}

	public static partial void DisableBringIntoViewOnFocusChange(ScrollViewer Sv) {
		// 附加屬性必須寫在「實際接收 GotFocus 的 ScrollViewer」上；只寫在它的 Content/宿主
		// （例如 ListBox）不會被內層 ScrollViewer 的 OnGotFocus 讀到。
		ScrollViewer.SetBringIntoViewOnFocusChange(Sv, false);
	}

	public partial Control MkItem(VmChatItem Item) {
		var inner = MkItemContent(Item);
		var row = MkItemRow(Item, inner);
		// 一條訊息內的思考、正文、工具、操作列要讀成一塊: 它們之間只留 2px,
		// 真正的段距放在用戶訊息與助手正文之前。全部用同一個 ItemMargin 時,
		// 每個附屬行上下各 8px, 一條訊息會看起來像三條。
		var margin = Item switch {
			VmChatUserItem => new Thickness(16, 14, 16, 6),
			VmChatAssistantItem => new Thickness(16, 10, 16, 2),
			VmChatToolItem => new Thickness(16, 2, 16, 2),
			VmChatErrItem => new Thickness(16, 6, 16, 6),
			_ => new Thickness(16, 2, 16, 2),
		};
		// 每項自帶上下間距；外層不再加 Margin，容器重排時才不會出現雙倍間距。
		var box = new Border {
			Margin = margin,
			MaxWidth = ChatStyles.ContentMaxWidth,
			// 內容置中: dsh 的對話是一條固定寬度的閱讀欄, 不是鋪滿整個視窗。
			HorizontalAlignment = HAlign.Stretch,
			Child = row,
		};
		// 折疊收起時整行不占位；過程摘要行本身不折疊。
		if (Item is VmChatToolItem) {
			box.IsVisible(Item, x => x.ShowRow);
		}
		return box;
	}

	private partial Control MkItemContent(VmChatItem Item) {
		return Item switch {
			VmChatUserItem user => MkUserBubble(user),
			VmChatAssistantItem assistant => MkAssistantBubble(assistant),
			VmChatToolItem tool => MkToolCard(tool),
			VmChatErrItem err => MkErrBox(err),
			VmChatInfoItem info => MkInfoLine(info),
			VmChatProcessItem process => MkProcessRow(process),
			_ => new TextBlock { Text = "" },
		};
	}

	private partial Control MkItemRow(VmChatItem Item, Control Inner) {
		// 只有用戶氣泡用「72%／28%」兩欄靠右並限制寬度；助手、工具、錯誤與系統提示
		// 都撐滿整列。助手思考列若也吃 72% 欄位，右邊 28% 會整條空着，思考預覽也會
		// 被提早省略；dsh 的 reasoning 行是用滿整個內容寬度的。
		var row = new Grid();
		if (Item is VmChatUserItem) {
			row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1 - ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Grid.SetColumn(Inner, 1);
			// 撐滿泡泡欄位：短訊息也與長訊息同寬，左右陣營才對稱。
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		else if (Item is VmChatInfoItem) {
			// 系統提示是整列的一行灰字，不當成對話氣泡。
		}
		else {
			// 助手、工具、錯誤行都整列撐滿，右緣與對話區內距對齊。
			row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		row.Children(Inner);
		return row;
	}

	public partial Control MkProcessRow(VmChatProcessItem Item) {
		var label = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		label.Text(Item, x => x.Label);
		var arrow = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		arrow.Text(Item, x => x.Glyph);
		// 同 MkTodoPanel：這個列佈局靠 StackGrid 自動落列號，否則標題與箭頭會疊在一起。
		var row = new StackGrid(IsRow: false) {
			MinHeight = 24,
		}.Cols("*,Auto");
		row.Children(label, arrow);
		var btn = new Button {
			Content = row,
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
		btn.OnClick(_ => _Vm?.ToggleProcess(Item));
		return btn;
	}

	public partial Control MkUserBubble(VmChatUserItem Item) {
		var stack = new StackPanel { Spacing = 4 };
		stack.Children(MkUserDisplay(Item), MkUserEditor(Item), MkUserEditBar(Item));
		return new Border {
			Background = ChatStyles.BubbleUserBg,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			MaxWidth = 560,
			Child = stack,
		};
	}

	private partial Control MkUserDisplay(VmChatUserItem Item) {
		// 訊息是使用者要複製的東西; 用 SelectableTextBlock, 不可選取等於只能看不能帶走。
		var text = new SelectableTextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		text.Text(Item, x => x.WrappedText);

		var note = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingFg,
		};
		note.Text(Item, x => x.ImageNote);
		note.IsVisible(Item, x => x.HasImages);

		var display = new StackPanel { Spacing = 4 };
		display.IsVisible(Item, x => x.ShowDisplay);
		display.Children(text, note, MkMsgFooter(Item, false));
		return display;
	}

	private partial Control MkUserEditor(VmChatUserItem Item) {
		// 就地編輯：原文字帶入，游標在末端；儲存才截斷重送，取消恢復原樣。
		var editor = new TextBox {
			TextWrapping = TextWrapping.Wrap,
			AcceptsReturn = true,
			MinHeight = 40,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(6),
		};
		editor.Text(Item, x => x.EditText, BindingMode.TwoWay);
		editor.IsVisible(Item, x => x.IsEditing);
		editor.AttachedToVisualTree += (_, _) => editor.Focus();
		return editor;
	}

	private partial Control MkUserEditBar(VmChatUserItem Item) {
		var save = new Button {
			Content = Todo.I18n("儲存"),
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
		};
		save.Classes.Add(AppTheme.Cls.Primary);
		save.OnClick(_ => _Vm?.CommitEdit(Item));
		var cancel = new Button {
			Content = Todo.I18n("取消"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
		};
		cancel.OnClick(_ => _Vm?.CancelEdit(Item));
		var editBar = new StackPanel { Orientation = Orientation.Horizontal };
		editBar.Children(save, cancel);
		editBar.IsVisible(Item, x => x.IsEditing);
		return editBar;
	}

	public partial Control MkAssistantBubble(VmChatAssistantItem Item) {
		// 组内行距要小: 思考、正文、操作列是同一條回覆的一部分, 不是三段訊息。
		var stack = new StackPanel { Spacing = 2 };
		stack.Children(MkThinking(Item));

		// 只改助手正文為 MarkdownRenderer；思考列／工具行／操作列原樣。
		// 串流來源是項目持有的 ObservableStringBuilder：增量追加時渲染器只更新受影響節點，
		// 歷史回放與重新建立視圖時同一份 builder 已含完整正文。
		var text = new MarkdownRenderer {
			MarkdownBuilder = Item.MarkdownBuilder,
		};
		// 沒有正文時不要留一個空行的高度; 只在真的有文字時才佔位。
		text.IsVisible(Item, x => x.HasBody);
		AttachAssistantContextMenu(text, Item, RoutingStrategies.Tunnel);

		// 串流游標：只有串流中才出現，提示「還在長」。
		var mark = new TextBlock {
			Text = "▍",
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.Accent,
		};
		mark.IsVisible(Item, x => x.IsStreaming);

		stack.Children(text, mark, MkMsgFooter(Item, true));
		// 助手正文不再套框: DSH 的行形態是「文字直接排在行裡」, 只有用戶訊息才有底色。
		return new Border {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0, 2, 0, 2),
			HorizontalAlignment = HAlign.Stretch,
			Child = stack,
		};
	}

	public partial Control MkThinking(VmChatAssistantItem Item) {
		var stack = new StackPanel { Spacing = 2 };
		stack.Children(MkThinkingHeaderLine(Item), MkThinkingBody(Item));
		return stack;
	}

	private partial Control MkThinkingHeaderLine(VmChatAssistantItem Item) {
		// 1.5: 最左側是操作按鈕；複製、刪除、重新生成與用量時間都收進飛出選單，
		//      不再每條思考下面另佔一整列。兩個按鈕直接相接，中間不放 ColumnSpacing，
		//      否則那條縫就是點了沒反應的判斷死區。
		var headerLine = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("Auto,*");
		headerLine.Children(MkAssistantActionButton(Item), MkThinkingHeaderButton(Item));
		headerLine.IsVisible(Item, x => x.HasThinking);
		AttachAssistantContextMenu(headerLine, Item, RoutingStrategies.Bubble);
		return headerLine;
	}

	private partial Control MkThinkingHeaderButton(VmChatAssistantItem Item) {
		// 1: 標題列：一行小字，點一下就展開／收起。默認收起，
		//    否則整段 reasoning 會把對話淹掉。
		var headerText = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = ChatStyles.ThinkingHeaderFg,
			TextWrapping = TextWrapping.NoWrap,
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VAlign.Center,
		};
		headerText.Text(Item, x => x.ThinkingHeader);
		var chevron = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingHeaderFg,
			VerticalAlignment = VAlign.Center,
		};
		chevron.Text(Item, x => x.ThinkingChevron);
		// 摘要佔滿左欄，箭頭固定在列尾；文字不再手動截斷，空間用多少看實際寬度。
		var headerRow = new StackGrid(IsRow: false) { ColumnSpacing = 6 }.Cols("*,Auto");
		headerRow.Children(headerText, chevron);

		var header = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
			MinHeight = 24,
			MaxHeight = 24,
			// 撐滿氣泡寬：標題只是一行字，但整列都可點，視覺上也不會縮成一個小方塊。
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Cursor = new Cursor(StandardCursorType.Hand),
			Content = headerRow,
		};
		header.OnClick(_ => Item.ToggleThinking());
		return header;
	}

	private partial Control MkThinkingBody(VmChatAssistantItem Item) {
		// 2: 正文：與正文同字號、次要文字色、不用斜體；只有展開時才在樹上佔位。
		var body = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = ChatStyles.ThinkingFg,
			Margin = new Thickness(0, 2, 0, 2),
		};
		body.Text(Item, x => x.Thinking);
		// TextBlock 沒有背景時不一定能成為右鍵 hit target；外面包一層透明 Border，
		// 讓展開後的思考正文也能穩定接到 context menu，且不改變文字排版。
		var host = new Border {
			Background = Brushes.Transparent,
			Child = body,
		};
		host.IsVisible(Item, x => x.ShowThinkingBody);
		AttachAssistantContextMenu(host, Item, RoutingStrategies.Bubble);
		return host;
	}

	private partial Control MkAssistantActionButton(VmChatAssistantItem Item) {
		var glyph = new TextBlock {
			Text = "⋯",
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};

		// 原本顯示在每條助手訊息底部的操作列，這裡收進這個按鈕的飛出選單。
		// 選單不在建樹時一次定形：在 Click 裡先依 Item.Actions 重建、再以 ShowAt 開啟，
		// 確保重建一定早於顯示，串流後到達的思考／正文／用量才不會缺項；
		// 複製動作的來源也是點擊當下才讀（不把選單掛在 Button.Flyout 上，避免自動開啟時機脫鉤）。
		var menu = new MenuFlyout();
		var btn = new Button {
			Content = glyph,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Width = 22,
			Height = 24,
			MinHeight = 24,
			Padding = new Thickness(0),
			HorizontalAlignment = HAlign.Left,
			HorizontalContentAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};
		btn.Click += (_, _) => {
			RebuildAssistantActionMenu(menu, Item);
			menu.ShowAt(btn);
		};
		ToolTip.SetTip(btn, Todo.I18n("訊息操作"));
		btn.PointerEntered += (_, _) => {
			btn.Background = AppTheme.IconHoverBg;
			glyph.Foreground = AppTheme.Accent;
		};
		btn.PointerExited += (_, _) => {
			btn.Background = Brushes.Transparent;
			glyph.Foreground = AppTheme.TextMuted;
		};
		return btn;
	}

	private partial void AttachAssistantContextMenu(Control Target, VmChatAssistantItem Item, RoutingStrategies Strategies) {
		// 用右鍵 release 統一處理：ContextRequested 在 Markdown 內部不一定冒泡到氣泡層。
		// Markdown 內的 code block／Link 沒有預設 context menu（實測 presenter 不存在），
		// 所以右鍵仍直接顯示同一份完整助手選單；左鍵選取、連結與 code block 自身操作不受影響。
		Target.AddHandler(InputElement.PointerReleasedEvent, (_, e) => {
			if (e.GetCurrentPoint(Target).Properties.PointerUpdateKind != PointerUpdateKind.RightButtonReleased) {
				return;
			}
			var menu = new MenuFlyout();
			RebuildAssistantActionMenu(menu, Item);
			// true: 依 pointer 位置擺放，而不是貼在控件左上方；三個右鍵入口都走同一份選單。
			menu.ShowAt(Target, true);
			e.Handled = true;
		}, Strategies, handledEventsToo: true);
	}

	private partial void RebuildAssistantActionMenu(MenuFlyout Menu, VmChatAssistantItem Item) {
		// 1: 每次重建都先清空，依助手項當下的動作明細現建 MenuItem。
		Menu.Items.Clear();
		var actions = Item.Actions;
		foreach (var action in actions) {
			if (action.Kind == EChatActionKind.Meta) {
				if (Menu.Items.Count > 0) {
					Menu.Items.Add(new Separator());
				}
				Menu.Items.Add(new MenuItem { Header = action.Title, IsEnabled = false });
				continue;
			}

			// 2: 一般動作；複製來源與刪除目標都在點擊時才讀，不捕獲建單當下的值。
			var menuItem = new MenuItem { Header = action.Title, IsEnabled = action.IsEnabled };
			var source = action.CopySource;
			switch (action.Kind) {
				case EChatActionKind.CopyThinking:
				case EChatActionKind.CopyReply:
					menuItem.OnClick(_ => CopyText(source?.Invoke() ?? ""));
					break;
				case EChatActionKind.Delete:
					menuItem.OnClick(_ => _Vm?.DeleteTurnOf(Item.TurnStartId));
					break;
				case EChatActionKind.Regenerate:
					menuItem.OnClick(_ => _Vm?.Regenerate());
					break;
			}
			Menu.Items.Add(menuItem);
		}
	}

	public partial Control MkErrBox(VmChatErrItem Item) {
		var text = new TextBlock {
			Text = Item.Text,
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		return new Border {
			Background = ChatStyles.ErrBg,
			BorderBrush = ChatStyles.ErrBorder,
			BorderThickness = new Thickness(1),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			Child = text,
		};
	}

	public partial Control MkInfoLine(VmChatInfoItem Item) {
		// 系統提示只是一行小字：無邊框、次要色、靠左；不要做成灰色方塊，
		// 那看起來像錯誤或停用中的控件。
		return new TextBlock {
			Text = Item.Text,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Left,
			Margin = new Thickness(0, 2, 0, 2),
			TextWrapping = TextWrapping.Wrap,
		};
	}

	public partial void ScrollToEnd() {
		var list = _ListTranscript;
		if (list is null || Vm.Items.Count == 0) {
			return;
		}
		// 使用者往上翻閱時不要把他拽回底部；只有原本就在底部才跟隨新訊息。
		if (!_AtBottom) {
			return;
		}
		// ScrollIntoView 會讓清單把目標項捲到可見位置。
		list.ScrollIntoView(Vm.Items[^1]);
	}

	[Doc("""
	訊息底部的操作列: 複製、編輯; 助手另有重新生成。

	*為何放這裡而不是每種氣泡各寫一份*: 兩種氣泡的操作一樣, 只差重新生成;
	抽成一個方法, 以後加「分支」之類的動作只改一處。
	*為何按鈕常駐*: hover 才出現需要額外的樣式與命中測試;
	文字用次要文字色維持層級，但不再靠低透明度淡出；滑入時轉強調色。
	""")]
	public partial Control MkMsgFooter(VmChatItem Item, bool IsAssistant) {
		var bar = new StackPanel {
			Orientation = Orientation.Horizontal,
			// 相鄰按鈕不留點擊判定上的縫隙；視覺間隔由按鈕自己的 Padding 提供。
			Spacing = 0,
			Margin = new Thickness(0, 6, 0, 0),
		};
		// 編輯模式中整條操作列收起；助手只要有正文就顯示，思考列不再把正文複製入口藏掉。
		bar.IsVisible(Item, x => x.ShowActions);
		// 複製來源在點擊當下才讀 Item.CopyContent；助手是原始 Markdown，不是渲染後純文字。
		bar.Children(MkFootBtn(Todo.I18n("複製"), () => CopyText(Item.CopyContent)));
		// 助手沒有「編輯」：它走截斷重發，語義不同；只有用戶訊息能編輯。
		if (!IsAssistant) {
			bar.Children(MkFootBtn(Todo.I18n("編輯"), () => _Vm?.BeginEdit((VmChatUserItem)Item)));
		}
		bar.Children(MkFootBtn(Todo.I18n("刪除"), () => _Vm?.DeleteTurnOf(Item.TurnStartId)));
		if (IsAssistant) {
			bar.Children(MkFootBtn(Todo.I18n("重新生成"), () => _Vm?.Regenerate()));
		}
		// 右側時間: 與 DSH 一樣, 每條訊息都能看出是哪一刻。
		var time = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(8, 0, 0, 0),
		};
		time.Text(Item, x => x.MetaText);
		bar.Children(time);
		// 操作列恆常可讀，不再用低透明度淡出；滑入時只把按鈕文字提亮，避免整條訊息看起來殘廢。
		return bar;
	}

	public partial Button MkFootBtn(str Label, Action OnClick) {
		var btn = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(6, 2, 6, 2),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextSecondary,
			Content = Label,
		};
		btn.OnClick(_ => OnClick());
		btn.PointerEntered += (_, _) => btn.Foreground = AppTheme.Accent;
		btn.PointerExited += (_, _) => btn.Foreground = AppTheme.TextSecondary;
		return btn;
	}

	public partial void CopyText(str Text) {
		var top = TopLevel.GetTopLevel(this);
		if (top?.Clipboard is null || str.IsNullOrEmpty(Text)) {
			return;
		}
		_ = top.Clipboard.SetTextAsync(Text);
	}

	public partial void BeginEdit(str Text) {
		if (_InputBox is null) {
			return;
		}
		_InputBox.Text = Text;
		_InputBox.Focus();
		// 截斷重發要引擎的 Rewind; 還沒有時只把文字放回輸入框, 不假裝已經截斷。
		_Vm?.NotifyEditLoaded();
	}
}
