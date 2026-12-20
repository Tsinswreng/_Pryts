namespace Pryts.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using LiveMarkdown.Avalonia;
using Pryts.Ui.Infra.Shell;
using Pryts.Ui.Views.Main;
using System.Diagnostics.CodeAnalysis;

public partial class App{

	static Bitmap? AppBitmap;
	static WindowIcon? AppWindowIcon;

	public static partial Bitmap MkAppBitmap(){
		AppBitmap ??= new Bitmap(AssetLoader.Open(new Uri(IconAssetUri)));
		return AppBitmap;
	}

	public static partial WindowIcon MkAppWindowIcon(){
		AppWindowIcon ??= new WindowIcon(AssetLoader.Open(new Uri(IconAssetUri)));
		return AppWindowIcon;
	}

	public static partial Window MkMainWindow(){
		// 根視圖由 Declarative 的 ViewBase 組出來，它本身就是一個 Control，
		// 故桌面的 Window.Content 與單視圖的 MainView 掛的是同一個東西。
		// 視窗本身由桌面入口注入的工廠建立：Ui 不認識 `Window` 的平臺差異。
		var Factory = WindowFactory ?? throw new InvalidOperationException(
			"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
		);
		var Window = Factory.MkMain(new ViewMain());
		Window.Icon = MkAppWindowIcon();
		return Window;
	}

	public static partial Window MkDialogWindow(Control Content){
		var Factory = WindowFactory ?? throw new InvalidOperationException(
			"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
		);
		var Window = Factory.MkDialog(Content);
		Window.Icon = MkAppWindowIcon();
		return Window;
	}

	[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "LiveMarkdown.Avalonia 由 Directory.Build.props 的 TrimmerRootAssembly 保留；已用 Windows NativeAOT 實測載入其 Styles／Defaults 成功。")]
	public override partial void Initialize(){
		// 純 C# 掛主題，取代 Avalonia 模板的 App.axaml（本專案不建任何 .axaml）。
		Styles.Add(new FluentTheme());

		// 助手正文的 Markdown 樣式：套件只發佈內嵌的已編譯資源、沒有任何可直接複製的 .axaml 檔。
		// 先觸碰套件型別以確保其組件已載入（AvaloniaXamlLoader 由已載入組件尋找這些資源），
		// 再用 C# StyleInclude／ResourceInclude 載入；此路徑標了 RequiresUnreferencedCode，
		// 故以 TrimmerRootAssembly 保留整個套件（見 ../Directory.Build.props）並在此明確壓抑警告。
		_ = typeof(MarkdownRenderer);
		Styles.Add(new StyleInclude(new Uri("avares://LiveMarkdown.Avalonia/")) {
			Source = new Uri("avares://LiveMarkdown.Avalonia/Styles.axaml"),
		});
		Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://LiveMarkdown.Avalonia/")) {
			Source = new Uri("avares://LiveMarkdown.Avalonia/Defaults.axaml"),
		});

		// 明確關閉自動語法高亮（預設 true）：其餘排版、表格、程式碼區塊外框仍由套件樣式呈現，
		// 但不初始化 TextMateSharp／呼叫 Onigwrap 原生庫（Browser／Android 沒有該原生依賴，
		// NativeAOT 也少一組 P/Invoke）；若使用者要求完整高亮再另案評估。
		Styles.Add(new Style(selector => selector.OfType<CodeBlock>()) {
			Setters = {
				new Setter(CodeBlock.AutoSyntaxHighlightProperty, false),
			},
		});
	}

	public override partial void OnFrameworkInitializationCompleted(){
		switch(ApplicationLifetime){
			case IClassicDesktopStyleApplicationLifetime Desktop:
				// 桌面（Windows／Linux）：關掉主視窗即退出。
				// 沒有工廠就代表入口層接錯了；這裡先拋, 不要等到視窗顯示才發現。
				if (WindowFactory is null) {
					throw new InvalidOperationException(
						"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
					);
				}
				Desktop.MainWindow = MkMainWindow();
				break;

			case ISingleViewApplicationLifetime Single:
				// Android／Browser：沒有視窗，直接把根控件掛到唯一的視圖上。
				Single.MainView = new ViewMain();
				break;
		}

		base.OnFrameworkInitializationCompleted();
	}
}
