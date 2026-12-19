namespace Pryts.Ui.Views.Settings;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewSettings 的函數實現，聲明見 ViewSettings.cs。
public partial class ViewSettings {
	public partial ViewSettings() {
		try {
			vm = Di.DiOrMk<VmSettings>();
		} catch (Exception) {
			vm = VmSettings.Mk();
		}
	}

	protected override partial obj Build(VmSettings Vm) {
		// 1: 標題與說明。說明用次要色，避免與欄位標籤搶注意力。
		var Header = new StackPanel {
			Spacing = 4,
			Margin = new Thickness(16, 16, 16, 8),
		};
		Header.Children(
			new TextBlock {
				Text = Todo.I18n("設定"),
				FontSize = AppTheme.FontTitle,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Todo.I18n("修改後按「保存」寫入配置檔。"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			}
		);

		// 2: 表單。
		var Form = new StackPanel {
			Spacing = 10,
			Margin = new Thickness(16, 8),
		};

		// 2.1: 供應商卡清單（增刪改都在卡上）。
		var List = new ItemsControl();
		_ListProviders = List;
		List.ItemsSource(Vm, x => x.Providers);
		List.ItemTemplate(new FuncDataTemplate<VmProviderEdit>((Item, _) => {
			// 虛擬化回收容器時模板會被以 null 呼叫；判空回 null 是約定。
			if (Item is null) {
				return null;
			}
			return MkProviderCard(Item);
		}));
		Form.Children(
			new TextBlock {
				Text = Todo.I18n("供應商"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			List,
			new Button()
				.With(B => B.OnClick(_ => Vm.AddProvider()))
				.Content(Todo.I18n("＋ 添加供應商"))
		);

		// 2.2: 其餘單值欄位。
		var TxtModel = new TextBox {
			PlaceholderText = Todo.I18n("供應商名/模型id，或純模型id"),
		};
		_TxtModel = TxtModel;
		TxtModel.Text(Vm, x => x.Model, BindingMode.TwoWay);
		Form.Children(Field(Todo.I18n("默認模型"), TxtModel));

		var TxtDefaultProvider = new TextBox {
			PlaceholderText = Todo.I18n("留空表示用清單第一個"),
		};
		_TxtDefaultProvider = TxtDefaultProvider;
		TxtDefaultProvider.Text(Vm, x => x.DefaultProvider, BindingMode.TwoWay);
		Form.Children(Field(Todo.I18n("默認供應商"), TxtDefaultProvider));

		// 2.21: 子智能體模型選擇（照 dsh 的開關＋精確模型清單）。
		Form.Children(MkSubagentModelSection(Vm));

		var TxtContextWindow = new TextBox();
		_TxtContextWindow = TxtContextWindow;
		TxtContextWindow.Text(Vm, x => x.ContextWindowText, BindingMode.TwoWay);
		Form.Children(Field(Todo.I18n("上下文窗口（token，全局回退）"), TxtContextWindow));

		var TxtMaxToolParallel = new TextBox();
		_TxtMaxToolParallel = TxtMaxToolParallel;
		TxtMaxToolParallel.Text(Vm, x => x.MaxToolParallelText, BindingMode.TwoWay);
		Form.Children(Field(Todo.I18n("工具並行上限（小於 1 按 1 處理）"), TxtMaxToolParallel));

		var TxtCwd = new TextBox {
			PlaceholderText = Todo.I18n("留空表示新建會話時選擇資料夾"),
		};
		_TxtCwd = TxtCwd;
		TxtCwd.Text(Vm, x => x.Cwd, BindingMode.TwoWay);
		Form.Children(Field(Todo.I18n("工作目錄"), TxtCwd));

		var ChkReadOnly = new CheckBox {
			Content = Todo.I18n("只讀模式（禁止寫檔、改檔與執行命令）"),
			Foreground = AppTheme.TextPrimary,
		};
		_ChkReadOnly = ChkReadOnly;
		ChkReadOnly.IsChecked(Vm, x => x.IsReadOnly, BindingMode.TwoWay);
		Form.Children(ChkReadOnly);

		// MCP 伺服器：只讀顯示，避免設定頁與 MCP 啟動接線各改一份設定。
		var McpLabel = new TextBlock {
			Text = Todo.I18n("MCP 伺服器（只讀）"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		var McpText = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		_TxtMcpServers = McpText;
		McpText.Text(Vm, x => x.McpServersText);
		Form.Children(McpLabel);
		Form.Children(new Border {
			Background = AppTheme.InputBg,
			Padding = new Thickness(8, 6),
			Child = McpText,
		});

		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = Form,
			Background = AppTheme.WindowBg,
		};

		// 3: 按鈕列：保存、關閉。兩顆按鈕等寬撐滿，中間無空隙。
		var Buttons = new StackGrid(IsRow: false) { Margin = new Thickness(0) }.Cols("*,*");
		Buttons.Children(
			new Button()
				.With(B => {
					B.OnClick(_ => Vm.Save());
					B.Classes.Add(AppTheme.Cls.Primary);
				})
				.Content(Todo.I18n("保存")),
			new Button()
				.With(B => B.OnClick(_ => CloseWindow()))
				.Content(Todo.I18n("關閉"))
		);

		// 4: 底部狀態列，顯示保存結果。
		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			Margin = new Thickness(16, 6, 16, 10),
		};
		_TxtStatus = Status;
		Status.Text(Vm, x => x.StatusText);

		var Footer = new StackGrid(IsRow: true);
		Footer.Rows("Auto,Auto").Children(Buttons, Status);

		Root.Rows("Auto,*,Auto")
			.Background(AppTheme.WindowBg)
			.Children(Header, Scroll, Footer);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		Vm.LoadFromCfg();
	}

	private static partial Control Field(str Label, Control Input) {
		var Panel = new StackPanel {
			Spacing = 4,
		};
		Panel.Children(
			new TextBlock {
				Text = Label,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			Input
		);
		Input.HorizontalAlignment = HorizontalAlignment.Stretch;
		return Panel;
	}

	private partial Control MkSubagentModelSection(VmSettings Vm) {
		// 1: 標題、開關與說明（說明文字隨開關切換，照 dsh）。
		var Section = new StackPanel { Spacing = 6 };
		var Chk = new CheckBox {
			Content = Todo.I18n("允許 Agent 為子智能體選擇模型"),
			Foreground = AppTheme.TextPrimary,
		};
		_ChkSubagentModelSelection = Chk;
		Chk.IsChecked(Vm, x => x.SubagentModelSelectionEnabled, BindingMode.TwoWay);
		var Hint = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		};
		Hint.Text(Vm, x => x.SubagentSelectionHint);
		Section.Children(
			new TextBlock {
				Text = Todo.I18n("子智能體模型選擇"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			Chk,
			Hint
		);

		// 2: 只有開啟時顯示模型清單區（關閉時已保存的勾選仍留在 Vm 中，開回來不會丟）。
		var Selection = new StackPanel { Spacing = 6 };
		Selection.IsVisible(Vm, x => x.SubagentModelSelectionEnabled);

		var Loading = new TextBlock {
			Text = Todo.I18n("正在載入模型…"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		_TxtSubagentCatalogLoading = Loading;
		Loading.IsVisible(Vm, x => x.IsSubagentCatalogLoading);

		var Notice = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		};
		_TxtSubagentCatalogNotice = Notice;
		Notice.Text(Vm, x => x.SubagentCatalogNotice);
		Notice.IsVisible(Vm, x => x.HasSubagentCatalogNotice);

		// 2.1: 失敗時顯示錯誤與「重試」；與 dsh 的 retry 同語義。
		var Err = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.DangerText,
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_TxtSubagentCatalogError = Err;
		Err.Text(Vm, x => x.SubagentCatalogError);
		var Retry = new Button {
			Content = Todo.I18n("重試"),
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(10, 0),
		};
		_BtnSubagentRetry = Retry;
		Retry.OnClick(_ => Vm.RetrySubagentModelCatalog());
		ToolTip.SetTip(Retry, Todo.I18n("重新載入模型目錄"));
		var ErrorRow = new StackGrid(IsRow: false) { ColumnSpacing = 8 }.Cols("*,Auto");
		ErrorRow.Children(Err, Retry);
		ErrorRow.IsVisible(Vm, x => x.HasSubagentCatalogError);

		// 2.2: 候選清單（可用模型＋已保存但目前不可用者），每列可勾選。
		var List = new ItemsControl();
		_ListSubagentModels = List;
		List.ItemsSource(Vm, x => x.SubagentModelCandidates);
		List.ItemTemplate(new FuncDataTemplate<VmSubagentModelCandidate>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return MkSubagentCandidateRow(Item);
		}));
		var ListBox = new Border {
			Background = AppTheme.InputBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(8, 4),
			Child = List,
		};

		var Invalid = new TextBlock {
			Text = Todo.I18n("保存前請至少選擇一個模型。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.DangerText,
			TextWrapping = TextWrapping.Wrap,
		};
		_TxtSubagentSelectionError = Invalid;
		Invalid.IsVisible(Vm, x => x.HasSubagentSelectionError);

		Selection.Children(
			Loading,
			Notice,
			ErrorRow,
			new TextBlock {
				Text = Todo.I18n("Agent 可選擇的模型"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			ListBox,
			Invalid
		);
		Section.Children(Selection);
		return Section;
	}

	private static partial Control MkSubagentCandidateRow(VmSubagentModelCandidate Candidate) {
		// 一列：勾選框內容＝模型名＋路由；不可用者多一行提示，仍可取消勾選移除。
		var Box = new CheckBox {
			Foreground = AppTheme.TextPrimary,
			MinHeight = AppTheme.ControlHeight,
		};
		Box.IsChecked(Candidate, x => x.Selected, BindingMode.TwoWay);
		var Panel = new StackPanel { Spacing = 0 };
		Panel.Children(
			new TextBlock {
				Text = Candidate.ModelName,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Candidate.RouteText,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);
		if (!Candidate.IsAvailable) {
			Panel.Children(new TextBlock {
				Text = Candidate.AvailabilityText,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.Warning,
			});
		}
		Box.Content = Panel;
		return Box;
	}

	private partial Control MkProviderCard(VmProviderEdit Provider) {
		var Card = new StackPanel { Spacing = 8 };
		Card.Children(
			MkProviderHead(vm, Provider),
			MkProviderFields(Provider)
		);
		var Models = new ItemsControl();
		Models.ItemsSource(Provider.Models);
		Models.ItemTemplate(new FuncDataTemplate<VmModelEdit>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return MkModelRow(Provider, Item);
		}));
		Card.Children(Models);
		Card.Children(MkAddModelRow(vm, Provider));

		return new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Margin = new Thickness(0, 0, 0, 8),
			Child = Card,
		};
	}

	private partial Control MkProviderHead(VmSettings Vm, VmProviderEdit Provider) {
		// 名字與刪除鈕同行無縫：名字吃掉剩餘寬，刪除鈕固定窄欄。
		var Name = new TextBox { PlaceholderText = Todo.I18n("供應商名") };
		Name.Text(Provider, x => x.Name, BindingMode.TwoWay);

		var Remove = new Button {
			Content = Todo.I18n("刪除"),
			Foreground = AppTheme.DangerText,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(10, 0),
		};
		Remove.OnClick(_ => Vm.RemoveProvider(Provider));
		ToolTip.SetTip(Remove, Todo.I18n("刪除此供應商"));

		var Row = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("*,Auto");
		Row.Children(Name, Remove);
		return Row;
	}

	private static partial Control MkProviderFields(VmProviderEdit Provider) {
		var BaseUrl = new TextBox { PlaceholderText = Todo.I18n("接口基地址（OpenAI 兼容）") };
		BaseUrl.Text(Provider, x => x.BaseUrl, BindingMode.TwoWay);
		var ApiKey = new TextBox {
			PasswordChar = '●',
			PlaceholderText = Todo.I18n("API 金鑰（可省）"),
		};
		ApiKey.Text(Provider, x => x.ApiKey, BindingMode.TwoWay);
		var DisplayName = new TextBox { PlaceholderText = Todo.I18n("顯示名（可省）") };
		DisplayName.Text(Provider, x => x.DisplayName, BindingMode.TwoWay);
		var Dcw = new TextBox { PlaceholderText = Todo.I18n("窗口回退（可省）") };
		Dcw.Text(Provider, x => x.DefaultContextWindowText, BindingMode.TwoWay);

		var Grid = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("*,*,Auto");
		Grid.Children(
			new StackPanel { Spacing = 4 }.Children(BaseUrl),
			new StackPanel { Spacing = 4 }.Children(ApiKey),
			new StackPanel { Spacing = 4 }.Children(Dcw)
		);
		return Grid;
	}

	private partial Control MkModelRow(VmProviderEdit Provider, VmModelEdit Model) {
		// 一列：id ／ 名稱 ／ 窗口 ／ 三開關 ／ 刪除；控件間無縫（ui-design 條三）。
		var Id = new TextBox { PlaceholderText = Todo.I18n("模型id") };
		Id.Text(Model, x => x.Id, BindingMode.TwoWay);
		var Name = new TextBox { PlaceholderText = Todo.I18n("顯示名（可省）") };
		Name.Text(Model, x => x.Name, BindingMode.TwoWay);
		var Cw = new TextBox { PlaceholderText = Todo.I18n("窗口"), MinWidth = 64 };
		Cw.Text(Model, x => x.ContextWindowText, BindingMode.TwoWay);
		var Tools = new CheckBox { Content = Todo.I18n("工具"), Foreground = AppTheme.TextPrimary };
		Tools.IsChecked(Model, x => x.SupportsTools, BindingMode.TwoWay);
		var Images = new CheckBox { Content = Todo.I18n("圖片"), Foreground = AppTheme.TextPrimary };
		Images.IsChecked(Model, x => x.SupportsImages, BindingMode.TwoWay);
		var Thinking = new CheckBox { Content = Todo.I18n("思考"), Foreground = AppTheme.TextPrimary };
		Thinking.IsChecked(Model, x => x.SupportsThinking, BindingMode.TwoWay);
		var Remove = new Button {
			Content = Todo.I18n("✕"),
			Foreground = AppTheme.DangerText,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 0),
		};
		Remove.OnClick(_ => vm.RemoveModel(Model));
		ToolTip.SetTip(Remove, Todo.I18n("刪除模型"));

		var Row = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("*,*,Auto,Auto,Auto,Auto,Auto");
		Row.Children(Id, Name, Cw, Tools, Images, Thinking, Remove);
		return Row;
	}

	private partial Control MkAddModelRow(VmSettings Vm, VmProviderEdit Provider) {
		var Btn = new Button {
			Content = Todo.I18n("＋ 添加模型"),
			MinHeight = AppTheme.ControlHeight,
		};
		Btn.OnClick(_ => Vm.AddModel(Provider));
		return Btn;
	}

	public partial void CloseWindow() {
		var Window = TopLevel.GetTopLevel(this) as Window;
		Window?.Close();
	}
}
