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
				Text = Todo.I18n("供應商列只顯示摘要，一次只編輯一張卡；套用供應商後再按「保存」寫入配置。"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);

		var Form = new StackPanel {
			Spacing = 14,
			Margin = new Thickness(16, 8, 16, 12),
		};
		Form.Children(
			MkModelSection(Vm),
			MkGlobalSection(Vm),
			MkSubagentModelSection(Vm)
		);

		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = Form,
			Background = AppTheme.WindowBg,
		};

		// 確認列：只在有 pending 動作時出現；不搶焦點也不擋住表單（比 Window 對話框更適合 headless 與窄視窗）。
		var ConfirmGrid = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("*,Auto,Auto");
		_TxtConfirmMessage = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
			VerticalAlignment = VerticalAlignment.Center,
		};
		_TxtConfirmMessage.Text(Vm, x => x.ConfirmMessage);
		_BtnConfirmYes = new Button {
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(12, 0),
		};
		_BtnConfirmYes.Content(new TextBlock().Text(Vm, x => x.ConfirmAcceptLabel));
		_BtnConfirmYes.OnClick(_ => Vm.ConfirmYes());
		_BtnConfirmYes.Classes.Add(AppTheme.Cls.Danger);
		_BtnConfirmNo = new Button {
			Content = Todo.I18n("取消"),
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(12, 0),
		};
		_BtnConfirmNo.OnClick(_ => Vm.ConfirmNo());
		ConfirmGrid.Children(_TxtConfirmMessage, _BtnConfirmYes, _BtnConfirmNo);
		_ConfirmPanel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(0, 1, 0, 0),
			Padding = new Thickness(12, 8),
			Child = ConfirmGrid,
		};
		_ConfirmPanel.IsVisible(Vm, x => x.IsConfirmVisible);

		var Buttons = new StackGrid(IsRow: false) { Margin = new Thickness(0) }.Cols("*,*");
		_BtnSave = new Button { Content = Todo.I18n("保存") };
		_BtnSave.OnClick(_ => Vm.Save());
		_BtnSave.Classes.Add(AppTheme.Cls.Primary);
		_BtnClose = new Button { Content = Todo.I18n("關閉") };
		_BtnClose.OnClick(_ => CloseWindow());
		ToolTip.SetTip(_BtnClose, Todo.I18n("關閉設定；有未保存變更時會先詢問"));
		Buttons.Children(_BtnSave, _BtnClose);

		_TxtStatus = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			Margin = new Thickness(16, 6, 16, 10),
			TextWrapping = TextWrapping.Wrap,
		};
		_TxtStatus.Text(Vm, x => x.StatusText);

		var Footer = new StackGrid(IsRow: true);
		Footer.Rows("Auto,Auto").Children(Buttons, _TxtStatus);

		Root.Rows("Auto,*,Auto,Auto")
			.Background(AppTheme.WindowBg)
			.Children(Header, Scroll, _ConfirmPanel, Footer);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		// 1: 與舊版相同，初始化後從配置重讀；避免 View 建立前的空 Vm 被誤用。
		Vm.LoadFromCfg();

		// 2: 掛上視窗級未保存確認；單元測試使用 ShowDialog/Window 時同樣生效。
		if (TopLevel.GetTopLevel(this) is Window Window) {
			Window.Closing += (_, E) => {
				if (_AllowClose || !Vm.HasUnsavedChanges) {
					return;
				}
				E.Cancel = true;
				Vm.RequestConfirm(
					Todo.I18n("有未保存的變更，確定放棄並關閉設定頁？")
					,Todo.I18n("放棄並關閉")
					,() => {
						_AllowClose = true;
						Window.Close();
					}
				);
			};
		}
	}

	private bool _AllowClose;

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

	private static partial StackPanel MkLabeledField(str Label, Control Input, Control? Error) {
		var Panel = new StackPanel { Spacing = 4 };
		Panel.Children(
			new TextBlock {
				Text = Label,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			},
			Input
		);
		Input.HorizontalAlignment = HorizontalAlignment.Stretch;
		if (Error is not null) {
			Panel.Children(Error);
		}
		return Panel;
	}

	private static partial TextBlock MkErrorTextBlock() {
		return new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.DangerText,
			TextWrapping = TextWrapping.Wrap,
		};
	}

	private partial Control MkModelSection(VmSettings Vm) {
		var Section = new StackPanel { Spacing = 8 };
		Section.Children(
			new TextBlock {
				Text = Todo.I18n("模型供應商"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Todo.I18n("供應商列只顯示摘要；按「編輯」一次開啟一張編輯卡。未套用的草稿不會改動其他供應商。"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);

		var List = new ItemsControl();
		_ListProviders = List;
		List.ItemsSource(Vm, x => x.DisplayProviders);
		List.ItemTemplate(new FuncDataTemplate<VmProviderEdit>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return Item.IsEditing ? MkProviderEditor(Vm, Item) : MkProviderRow(Vm, Item);
		}));
		Section.Children(List);

		_BtnAddProvider = new Button {
			Content = Todo.I18n("＋ 新增供應商"),
			MinHeight = AppTheme.ControlHeight,
			HorizontalAlignment = HorizontalAlignment.Stretch,
		};
		_BtnAddProvider.OnClick(_ => Vm.BeginAddProvider());
		ToolTip.SetTip(_BtnAddProvider, Todo.I18n("以新增卡開啟空白供應商草稿"));
		Section.Children(_BtnAddProvider);

		// 默認引用：兩個下拉都由已套用的實際供應商／模型產生，不接受自由文字。
		var Defaults = new WrapPanel {
			Orientation = Orientation.Horizontal,
		};
		var ProviderBox = new StackPanel { Spacing = 4, MinWidth = 240, Margin = new Thickness(0, 0, 8, 8) };
		var ProviderError = MkErrorTextBlock();
		ProviderError.Text(Vm, x => x.DefaultProviderError);
		ProviderError.IsVisible(Vm, x => x.HasDefaultProviderError);
		_CmbDefaultProvider = new ComboBox {
			PlaceholderText = Todo.I18n("請選擇默認供應商"),
			MinWidth = 220,
			HorizontalAlignment = HorizontalAlignment.Stretch,
		};
		_CmbDefaultProvider.ItemsSource(Vm, x => x.DefaultProviderOptions);
		_CmbDefaultProvider.SelectedItem(Vm, x => x.DefaultProvider, BindingMode.TwoWay);
		ProviderBox.Children(
			new TextBlock {
				Text = Todo.I18n("默認供應商"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			_CmbDefaultProvider,
			ProviderError
		);
		Defaults.Children(ProviderBox);

		var ModelBox = new StackPanel { Spacing = 4, MinWidth = 240, Margin = new Thickness(0, 0, 8, 8) };
		var ModelError = MkErrorTextBlock();
		ModelError.Text(Vm, x => x.ModelError);
		ModelError.IsVisible(Vm, x => x.HasModelError);
		_CmbModel = new ComboBox {
			PlaceholderText = Todo.I18n("請選擇默認模型（供應商/模型id）"),
			MinWidth = 220,
			HorizontalAlignment = HorizontalAlignment.Stretch,
		};
		_CmbModel.ItemsSource(Vm, x => x.ModelOptions);
		_CmbModel.SelectedItem(Vm, x => x.Model, BindingMode.TwoWay);
		ModelBox.Children(
			new TextBlock {
				Text = Todo.I18n("默認模型（供應商/模型 id）"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			},
			_CmbModel,
			ModelError
		);
		Defaults.Children(ModelBox);
		Section.Children(
			new TextBlock {
				Text = Todo.I18n("默認模型與供應商"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			Defaults
		);
		return new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Child = Section,
		};
	}

	private partial Control MkProviderRow(VmSettings Vm, VmProviderEdit Provider) {
		var Title = str.IsNullOrWhiteSpace(Provider.DisplayName) ? Provider.Name : Provider.DisplayName;
		var Info = new StackPanel { Spacing = 2 };
		Info.Children(
			new TextBlock {
				Text = Title,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				TextWrapping = TextWrapping.Wrap,
			},
			new TextBlock {
				Text = $"{Provider.Name} · {Provider.BaseUrl}",
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);
		var KeyRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
		KeyRow.Children(
			new TextBlock {
				Text = Todo.I18n("API 金鑰："),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			new TextBlock {
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			}.Text(Provider, x => x.KeyStatusText)
		);
		var ModelsText = new TextBlock {
			Text = Todo.I18n($"模型數：{Provider.Models.Count}"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		Info.Children(KeyRow, ModelsText);

		var Edit = new Button {
			Content = Todo.I18n("編輯"),
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(12, 0),
		};
		Edit.OnClick(_ => Vm.BeginEditProvider(Provider));
		ToolTip.SetTip(Edit, Todo.I18n("開啟此供應商的編輯卡"));
		var Row = new StackGrid(IsRow: false) { ColumnSpacing = 8 }.Cols("*,Auto");
		Row.Children(Info, Edit);
		return new Border {
			Background = AppTheme.InputBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10, 8),
			Margin = new Thickness(0, 0, 0, 6),
			Child = Row,
		};
	}

	private partial Control MkProviderEditor(VmSettings Vm, VmProviderEdit Draft) {
		var Panel = new StackPanel { Spacing = 10 };
		Panel.Children(
			new TextBlock {
				Text = Draft.IsNew ? Todo.I18n("新增供應商（草稿）") : Todo.I18n("編輯供應商（未套用）"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			MkProviderFields(Vm, Draft)
		);

		Panel.Children(new TextBlock {
			Text = Todo.I18n("模型清單"),
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
		});
		Panel.Children(new TextBlock {
			Text = Todo.I18n("每列欄位都有標籤；模型 ID 欄位保留最小寬度，視窗變窄時整列換行，不會被截短。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		});
		var Models = new ItemsControl();
		Models.ItemsSource(Draft.Models);
		Models.ItemTemplate(new FuncDataTemplate<VmModelEdit>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return MkModelEditorRow(Vm, Draft, Item);
		}));
		Panel.Children(Models);

		var AddModel = new Button {
			Content = Todo.I18n("＋ 新增模型"),
			MinHeight = AppTheme.ControlHeight,
		};
		AddModel.OnClick(_ => Vm.AddDraftModel(Draft));
		ToolTip.SetTip(AddModel, Todo.I18n("在目前草稿新增一個模型列"));
		Panel.Children(AddModel);

		var Buttons = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("*,*,*");
		var Delete = new Button {
			Content = Draft.IsNew ? Todo.I18n("放棄新增") : Todo.I18n("刪除供應商"),
			MinHeight = AppTheme.ControlHeight,
		};
		Delete.OnClick(_ => Vm.RequestDeleteProvider(Draft));
		Delete.Classes.Add(AppTheme.Cls.Danger);
		ToolTip.SetTip(Delete, Todo.I18n("刪除前會先確認"));
		var Cancel = new Button {
			Content = Todo.I18n("取消"),
			MinHeight = AppTheme.ControlHeight,
		};
		Cancel.OnClick(_ => Vm.RequestCancelProviderEdit());
		ToolTip.SetTip(Cancel, Todo.I18n("放棄草稿；有變更時會先確認"));
		var Apply = new Button {
			Content = Todo.I18n("套用"),
			MinHeight = AppTheme.ControlHeight,
		};
		Apply.OnClick(_ => Vm.ApplyProviderEdit());
		Apply.Classes.Add(AppTheme.Cls.Primary);
		ToolTip.SetTip(Apply, Todo.I18n("驗證並套用此供應商草稿；非法值不會提交"));
		Buttons.Children(Delete, Cancel, Apply);
		Panel.Children(Buttons);

		return new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Margin = new Thickness(0, 0, 0, 8),
			Child = Panel,
		};
	}

	private partial Control MkProviderFields(VmSettings Vm, VmProviderEdit Draft) {
		var Wrap = new WrapPanel { Orientation = Orientation.Horizontal };

		var Name = new TextBox {
			PlaceholderText = Todo.I18n("供應商識別名（必填，清單不可重複）"),
			MinWidth = 240,
		};
		Name.Text(Draft, x => x.Name, BindingMode.TwoWay);
		var NameError = MkErrorTextBlock();
		NameError.Text(Draft, x => x.NameError);
		NameError.IsVisible(Draft, x => x.HasNameError);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("供應商名（識別名）"), Name, NameError),
		});

		var DisplayName = new TextBox {
			PlaceholderText = Todo.I18n("顯示名（可省；留空顯示識別名）"),
			MinWidth = 240,
		};
		DisplayName.Text(Draft, x => x.DisplayName, BindingMode.TwoWay);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("顯示名"), DisplayName, null),
		});

		var BaseUrl = new TextBox {
			PlaceholderText = Todo.I18n("接口基地址，例如 https://api.deepseek.com"),
			MinWidth = 280,
		};
		BaseUrl.Text(Draft, x => x.BaseUrl, BindingMode.TwoWay);
		var BaseUrlError = MkErrorTextBlock();
		BaseUrlError.Text(Draft, x => x.BaseUrlError);
		BaseUrlError.IsVisible(Draft, x => x.HasBaseUrlError);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("接口基地址（OpenAI 兼容）"), BaseUrl, BaseUrlError),
		});

		var Dcw = new TextBox {
			PlaceholderText = Todo.I18n("供應商窗口回退（token，可省）"),
			MinWidth = 180,
		};
		Dcw.Text(Draft, x => x.DefaultContextWindowText, BindingMode.TwoWay);
		var DcwError = MkErrorTextBlock();
		DcwError.Text(Draft, x => x.DefaultContextWindowError);
		DcwError.IsVisible(Draft, x => x.HasDefaultContextWindowError);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("供應商上下文窗口（token）"), Dcw, DcwError),
		});

		// API Key：只寫不讀。TextBox 只綁 NewApiKey（留空＝不改），絕不綁已存秘密。
		var KeyPanel = new StackPanel { Spacing = 4, MinWidth = 280 };
		var KeyStatus = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		};
		KeyStatus.Text(Draft, x => x.KeyStatusText);
		var KeyInput = new TextBox {
			PasswordChar = '●',
			PlaceholderText = Todo.I18n("留空＝不改；輸入新值會覆蓋已存金鑰"),
			MinWidth = 260,
		};
		KeyInput.Text(Draft, x => x.NewApiKey, BindingMode.TwoWay);
		var ClearKey = new CheckBox {
			Content = Todo.I18n("清除已儲存的金鑰"),
			Foreground = AppTheme.TextPrimary,
		};
		ClearKey.IsChecked(Draft, x => x.ClearCredential, BindingMode.TwoWay);
		ClearKey.IsVisible(Draft, x => x.HasStoredKey);
		var KeyHint = new TextBlock {
			Text = Todo.I18n("金鑰只寫不讀；配置只記 apiKeyEnv 引用，秘密存於 Data/credentials.json。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		};
		var KeyError = MkErrorTextBlock();
		KeyError.Text(Draft, x => x.KeyError);
		KeyError.IsVisible(Draft, x => x.HasKeyError);
		KeyPanel.Children(
			new TextBlock {
				Text = Todo.I18n("API 金鑰（只寫不讀）"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			},
			new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 }.Children(
				new TextBlock {
					Text = Todo.I18n("狀態："),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
				},
				KeyStatus
			),
			KeyInput,
			ClearKey,
			KeyHint,
			KeyError
		);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = KeyPanel,
		});
		return Wrap;
	}

	private partial Control MkModelEditorRow(VmSettings Vm, VmProviderEdit Draft, VmModelEdit Model) {
		var Wrap = new WrapPanel { Orientation = Orientation.Horizontal };

		var Id = new TextBox {
			PlaceholderText = Todo.I18n("模型 id（送給供應商的 model 欄位）"),
			MinWidth = 240,
		};
		Id.Text(Model, x => x.Id, BindingMode.TwoWay);
		var IdError = MkErrorTextBlock();
		IdError.Text(Model, x => x.IdError);
		IdError.IsVisible(Model, x => x.HasIdError);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("模型 ID"), Id, IdError),
		});

		var Name = new TextBox {
			PlaceholderText = Todo.I18n("顯示名（可省）"),
			MinWidth = 200,
		};
		Name.Text(Model, x => x.Name, BindingMode.TwoWay);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("模型顯示名"), Name, null),
		});

		var Cw = new TextBox {
			PlaceholderText = Todo.I18n("模型窗口（token，可省）"),
			MinWidth = 160,
		};
		Cw.Text(Model, x => x.ContextWindowText, BindingMode.TwoWay);
		var CwError = MkErrorTextBlock();
		CwError.Text(Model, x => x.ContextWindowError);
		CwError.IsVisible(Model, x => x.HasContextWindowError);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = MkLabeledField(Todo.I18n("模型上下文窗口（token）"), Cw, CwError),
		});

		var Capabilities = new StackPanel { Spacing = 4, MinWidth = 220 };
		Capabilities.Children(
			new TextBlock {
				Text = Todo.I18n("能力"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			}
		);
		var Tools = new CheckBox { Content = Todo.I18n("工具呼叫"), Foreground = AppTheme.TextPrimary };
		Tools.IsChecked(Model, x => x.SupportsTools, BindingMode.TwoWay);
		var Images = new CheckBox { Content = Todo.I18n("圖片輸入"), Foreground = AppTheme.TextPrimary };
		Images.IsChecked(Model, x => x.SupportsImages, BindingMode.TwoWay);
		var Thinking = new CheckBox { Content = Todo.I18n("思考"), Foreground = AppTheme.TextPrimary };
		Thinking.IsChecked(Model, x => x.SupportsThinking, BindingMode.TwoWay);
		var CapRow = new WrapPanel { Orientation = Orientation.Horizontal };
		CapRow.Children(Tools, Images, Thinking);
		Capabilities.Children(CapRow);
		Wrap.Children(new Border {
			Margin = new Thickness(0, 0, 8, 8),
			Child = Capabilities,
		});

		var Remove = new Button {
			Content = Todo.I18n("刪除模型"),
			MinHeight = AppTheme.ControlHeight,
			Foreground = AppTheme.DangerText,
		};
		Remove.OnClick(_ => Vm.RequestRemoveDraftModel(Draft, Model));
		ToolTip.SetTip(Remove, Todo.I18n("從草稿移除此模型（會先確認）"));

		var Panel = new StackPanel { Spacing = 4 };
		Panel.Children(Wrap, Remove);
		return new Border {
			Background = AppTheme.InputBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(8),
			Margin = new Thickness(0, 0, 0, 6),
			Child = Panel,
		};
	}

	private partial Control MkGlobalSection(VmSettings Vm) {
		var Section = new StackPanel { Spacing = 8 };
		Section.Children(
			new TextBlock {
				Text = Todo.I18n("全域模型與工作區"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Todo.I18n("下列欄位全域生效；與下方「子智能體模型選擇」分開設定。"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.Wrap,
			}
		);

		var TxtContextWindow = new TextBox();
		_TxtContextWindow = TxtContextWindow;
		TxtContextWindow.Text(Vm, x => x.ContextWindowText, BindingMode.TwoWay);
		var ContextError = MkErrorTextBlock();
		ContextError.Text(Vm, x => x.ContextWindowError);
		ContextError.IsVisible(Vm, x => x.HasContextWindowError);
		Section.Children(MkLabeledField(
			Todo.I18n("全域上下文窗口（token，模型與供應商都未設定時的回退）")
			,TxtContextWindow
			,ContextError
		));

		var TxtMaxToolParallel = new TextBox();
		_TxtMaxToolParallel = TxtMaxToolParallel;
		TxtMaxToolParallel.Text(Vm, x => x.MaxToolParallelText, BindingMode.TwoWay);
		var ParallelError = MkErrorTextBlock();
		ParallelError.Text(Vm, x => x.MaxToolParallelError);
		ParallelError.IsVisible(Vm, x => x.HasMaxToolParallelError);
		Section.Children(MkLabeledField(
			Todo.I18n("工具並行上限（小於 1 按 1 處理）")
			,TxtMaxToolParallel
			,ParallelError
		));

		var TxtCwd = new TextBox { PlaceholderText = Todo.I18n("留空表示新建會話時選擇資料夾") };
		_TxtCwd = TxtCwd;
		TxtCwd.Text(Vm, x => x.Cwd, BindingMode.TwoWay);
		Section.Children(MkLabeledField(Todo.I18n("工作目錄"), TxtCwd, null));

		var ChkReadOnly = new CheckBox {
			Content = Todo.I18n("只讀模式（禁止寫檔、改檔與執行命令）"),
			Foreground = AppTheme.TextPrimary,
		};
		_ChkReadOnly = ChkReadOnly;
		ChkReadOnly.IsChecked(Vm, x => x.IsReadOnly, BindingMode.TwoWay);
		Section.Children(ChkReadOnly);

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
		Section.Children(McpLabel, new Border {
			Background = AppTheme.InputBg,
			Padding = new Thickness(8, 6),
			Child = McpText,
		});

		return new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Child = Section,
		};
	}

	private partial Control MkSubagentModelSection(VmSettings Vm) {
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
		return new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Child = Section,
		};
	}

	private static partial Control MkSubagentCandidateRow(VmSubagentModelCandidate Candidate) {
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

	public partial void CloseWindow() {
		if (Vm.HasUnsavedChanges) {
			Vm.RequestConfirm(
				Todo.I18n("有未保存的變更，確定放棄並關閉設定頁？")
				,Todo.I18n("放棄並關閉")
				,CloseWindowForced
			);
			return;
		}
		CloseWindowForced();
	}

	public partial void CloseWindowForced() {
		_AllowClose = true;
		var Window = TopLevel.GetTopLevel(this) as Window;
		Window?.Close();
	}
}
