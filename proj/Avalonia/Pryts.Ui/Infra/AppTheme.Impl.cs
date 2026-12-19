namespace Pryts.Ui.Infra;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

// 實現文件：只放 AppTheme 的函數實現，聲明見 AppTheme.cs。
public static partial class AppTheme {
	public static partial void EnsureApplied() {
		// 1: 沒有 Application（單元測試、設計時）就只設定常量，碰不到全域樣式表。
		var App = Application.Current;
		if (App is null || _Applied) {
			return;
		}
		_Applied = true;

		// 2: 深色變體。Fluent 主題會依這個變體挑對應的資源。
		App.RequestedThemeVariant = ThemeVariant.Dark;

		// 3: Fluent 主題的圓角資源一併歸零；有些模板直接吃這兩個資源，不會經過下面控件的 Setter。
		App.Resources["ControlCornerRadius"] = new CornerRadius(0);
		App.Resources["OverlayCornerRadius"] = new CornerRadius(0);

		// 3.5: 系統強調色資源。勾選框、焦點與部分選取高亮吃這組色，
		//      改過之後與 AppTheme.Accent／AccentBg 一致，不再出現 Fluent 預設藍。
		App.Resources["SystemAccentColor"] = AccentBgColor;
		App.Resources["SystemAccentColorDark1"] = AccentHoverBgColor;
		App.Resources["SystemAccentColorDark2"] = AccentPressedBgColor;
		App.Resources["SystemAccentColorDark3"] = SystemAccentDark3Color;
		App.Resources["SystemAccentColorLight1"] = SystemAccentLight1Color;
		App.Resources["SystemAccentColorLight2"] = SystemAccentLight2Color;
		App.Resources["SystemAccentColorLight3"] = SystemAccentLight3Color;

		// 3.6: 輸入框提示文字。Fluent 預設再乘 0.5 透明度，會把已設好的高對比前景色壓暗。
		//      這裡把提示文字的不透明度拉回 1，實際顏色由 TextBox/ComboBox 樣式的 PlaceholderForeground 決定。
		App.Resources["TextControlPlaceholderOpacity"] = 1.0d;

		// 4: 全域樣式。只加一次，故不必擔心重複。
		//    先加一般按鈕與 hover，再加 Primary／Danger；後兩者選擇器更具體，會蓋過一般樣式。
		App.Styles.Add(BuildButtonStyle());
		App.Styles.Add(BuildButtonHoverStyle());
		App.Styles.Add(BuildButtonPressedStyle());
		AddFilledButtonStyles(Cls.Primary, AccentBg, AccentHoverBg, AccentPressedBg);
		AddFilledButtonStyles(Cls.Danger, DangerBg, DangerHoverBg, DangerPressedBg);
		App.Styles.Add(BuildButtonDisabledStyle());
		App.Styles.Add(BuildCheckBoxStyle());
		App.Styles.Add(BuildInputStyle());
		App.Styles.Add(BuildInputFocusStyle());
		App.Styles.Add(BuildComboStyle());
		App.Styles.Add(BuildComboFocusStyle());
		App.Styles.Add(BuildListItemStyle());
		App.Styles.Add(BuildListItemSelectedStyle());
		App.Styles.Add(BuildListItemHoverStyle());
		App.Styles.Add(BuildMenuStyle());
	}

	private static partial Style BuildButtonStyle() {
		return new Style(Selector => Selector.OfType<Button>()) {
			Setters = {
				// 按鈕本身撐滿父容器；內容依 ui-design 置中。列表列的按鈕另外明設 Left 或 Stretch。
				new Setter(Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
				new Setter(Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
				// 去圓角與統一字距；相鄰按鈕因此可以無縫相接。
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(Button.PaddingProperty, new Thickness(12, 6)),
				new Setter(Button.MinHeightProperty, ControlHeight),
				new Setter(Button.BackgroundProperty, InputBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
				new Setter(Button.BorderBrushProperty, BorderColor),
			},
		};
	}

	private static partial Style BuildButtonHoverStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":pointerover")) {
			Setters = {
				new Setter(Button.BackgroundProperty, HoverBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial Style BuildButtonPressedStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":pressed")) {
			Setters = {
				new Setter(Button.BackgroundProperty, SelectedBg),
				new Setter(Button.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial void AddFilledButtonStyles(str ClassName, IBrush Bg, IBrush HoverBg, IBrush PressedBg) {
		var app = Application.Current;
		if (app is null) {
			return;
		}
		// 1: 一般態：填色、白字、無邊框。
		app.Styles.Add(new Style(Selector => Selector.OfType<Button>().Class(ClassName)) {
			Setters = {
				new Setter(Button.BackgroundProperty, Bg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, Bg),
				new Setter(Button.BorderThicknessProperty, new Thickness(0)),
			},
		});
		// 2: hover：同色系亮階；文字仍用 OnAccent 保持對比。
		app.Styles.Add(new Style(Selector => Selector.OfType<Button>().Class(ClassName).Class(":pointerover")) {
			Setters = {
				new Setter(Button.BackgroundProperty, HoverBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, HoverBg),
			},
		});
		// 3: pressed：同色系暗階。
		app.Styles.Add(new Style(Selector => Selector.OfType<Button>().Class(ClassName).Class(":pressed")) {
			Setters = {
				new Setter(Button.BackgroundProperty, PressedBg),
				new Setter(Button.ForegroundProperty, OnAccent),
				new Setter(Button.BorderBrushProperty, PressedBg),
			},
		});
	}

	private static partial Style BuildButtonDisabledStyle() {
		return new Style(Selector => Selector.OfType<Button>().Class(":disabled")) {
			Setters = {
				new Setter(Button.BackgroundProperty, CapsuleBg),
				new Setter(Button.ForegroundProperty, TextMuted),
				new Setter(Button.BorderBrushProperty, BorderColor),
				// Fluent 預設把停用控件整體降透明度；這裡保留一點層級但不再把文字淡到看不清。
				new Setter(Visual.OpacityProperty, 1.0),
			},
		};
	}

	private static partial Style BuildCheckBoxStyle() {
		return new Style(Selector => Selector.OfType<CheckBox>()) {
			Setters = {
				new Setter(TemplatedControl.ForegroundProperty, TextPrimary),
			},
		};
	}

	private static partial Style BuildInputStyle() {
		return new Style(Selector => Selector.OfType<TextBox>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(TextBox.PaddingProperty, new Thickness(8, 6)),
				new Setter(TextBox.MinHeightProperty, ControlHeight),
				new Setter(TextBox.BackgroundProperty, InputBg),
				new Setter(TextBox.ForegroundProperty, TextPrimary),
				new Setter(TextBox.BorderBrushProperty, BorderColor),
				new Setter(TextBox.BorderThicknessProperty, new Thickness(1)),
				// 提示文字原本交給 Fluent 主題的灰色；這裡改成本主題的輔助文字色，避免輸入前看不清。
				new Setter(TextBox.PlaceholderForegroundProperty, TextMuted),
				// 選取與游標使用強調色，讓編輯位置在深色底上更醒目。
				new Setter(TextBox.SelectionBrushProperty, AccentBg),
				new Setter(TextBox.SelectionForegroundBrushProperty, OnAccent),
				new Setter(TextBox.CaretBrushProperty, Accent),
			},
		};
	}

	private static partial Style BuildInputFocusStyle() {
		return MkFocusStyle(
			selector => selector!.OfType<TextBox>().Class(":focus"),
			TextBox.BorderBrushProperty,
			TextBox.BorderThicknessProperty
		);
	}

	private static partial Style BuildComboStyle() {
		return new Style(Selector => Selector.OfType<ComboBox>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(ComboBox.PaddingProperty, new Thickness(8, 4)),
				new Setter(ComboBox.MinHeightProperty, ControlHeight),
				new Setter(ComboBox.BackgroundProperty, InputBg),
				new Setter(ComboBox.ForegroundProperty, TextPrimary),
				new Setter(ComboBox.BorderBrushProperty, BorderColor),
				new Setter(ComboBox.PlaceholderForegroundProperty, TextMuted),
			},
		};
	}

	private static partial Style BuildComboFocusStyle() {
		return MkFocusStyle(
			selector => selector!.OfType<ComboBox>().Class(":focus"),
			ComboBox.BorderBrushProperty,
			ComboBox.BorderThicknessProperty
		);
	}

	private static partial Style MkFocusStyle(Func<Selector?, Selector> SelectorFn, AvaloniaProperty BorderBrushProperty, AvaloniaProperty BorderThicknessProperty) {
		return new Style(SelectorFn) {
			Setters = {
				new Setter(BorderBrushProperty, Accent),
				new Setter(BorderThicknessProperty, new Thickness(1)),
			},
		};
	}

	private static partial Style BuildListItemStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(ListBoxItem.PaddingProperty, new Thickness(4)),
				new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
				new Setter(ListBoxItem.BackgroundProperty, Brushes.Transparent),
			},
		};
	}

	private static partial Style BuildListItemSelectedStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>().Class(":selected")) {
			Setters = {
				new Setter(ListBoxItem.BackgroundProperty, SelectedBg),
				new Setter(ListBoxItem.ForegroundProperty, TextPrimary),
				new Setter(ListBoxItem.BorderBrushProperty, Accent),
				new Setter(ListBoxItem.BorderThicknessProperty, new Thickness(3, 0, 0, 0)),
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
			},
		};
	}

	private static partial Style BuildListItemHoverStyle() {
		return new Style(Selector => Selector.OfType<ListBoxItem>().Class(":pointerover")) {
			Setters = {
				new Setter(ListBoxItem.BackgroundProperty, HoverBg),
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
			},
		};
	}

	private static partial Style BuildMenuStyle() {
		return new Style(Selector => Selector.OfType<MenuFlyoutPresenter>()) {
			Setters = {
				new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)),
				new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(1)),
				new Setter(TemplatedControl.BorderBrushProperty, BorderColor),
				new Setter(TemplatedControl.BackgroundProperty, PanelBg),
			},
		};
	}
}
