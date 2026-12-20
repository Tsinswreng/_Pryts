namespace Pryts.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Pryts.Core.Infra;
using Pryts.Ui.Infra.Shell;
using Pryts.Ui.Views.Main;

[Doc(@$"應用實例：四個入口層（Windows／Linux／Android／Browser）共用同一份。

這裡是全項目唯一需要判斷「生命週期型別」的地方：
桌面（Windows／Linux）走 {nameof(IClassicDesktopStyleApplicationLifetime)}，
Android／Browser 走 {nameof(ISingleViewApplicationLifetime)}。
兩種生命週期掛的是同一個 `ViewMain`，故視圖層完全不必知道自己在哪個平臺。

但**入口層**仍然各平臺一份（`Program.cs` / `Application.cs`），
因為啟動方式（可執行檔、Android Application、WASM 主機）本質上不同。
")]
public partial class App : Application{

	[Doc("應用名稱：視窗標題用它，各入口層不再各寫一份。")]
	public const str AppName = "Pryts";

	[Doc("應用圖標的 Avalonia 資源 URI；桌面視窗與自繪標題欄共用。")]
	public const str IconAssetUri = "avares://Pryts.Ui/Assets/Icon.png";

	[Doc("取應用圖標的點陣圖；自繪標題欄等需要 Bitmap 的地方用。")]
	public static partial Bitmap MkAppBitmap();

	[Doc("取應用圖標的視窗圖標；所有桌面視窗共用同一個快取實例。")]
	public static partial WindowIcon MkAppWindowIcon();

	[Doc($$"""
	視窗工廠；由桌面入口層（Windows／Linux）在啟動前注入。

	*為何 Ui 不自己 new Window*: `Window` 只在桌面存在；Android／Browser 用單視圖生命週期，
	`new Window` 在那些平臺不能用。故 Ui 只保留這個注入點, 由知道自己在哪個平臺的入口層建立視窗。
	""")]
	public static IWindowFactory? WindowFactory { get; set; }

	[Doc(@$"建立主視窗（只有走桌面生命週期的入口層會用到）。

*工廠必須先注入*: 沒有的話這裡拋明確例外, 而不是在 Ui 裡偷偷 new 一個 `Window`;
那會讓 Android 之類的入口在執行期才炸。
#Rtn[尚未顯示、內容已掛好 `ViewMain` 的視窗。]
#Throw[{{nameof(InvalidOperationException)}}][桌面入口沒有注入 {{nameof(WindowFactory)}} 時。]
")]
	public static partial Window MkMainWindow();

	[Doc(@$"建立對話框視窗（設定、配額等）。

*為何對話框也走工廠*: Ui 同樣不能 new `Window`; 桌面入口給的工廠知道怎麼建對話框
（系統標題列、置中於擁有者）。Android 目前沒有視窗對話框, 呼叫到這裡會得到明確例外。
#Prm[內容控件]
#Rtn[尚未顯示的對話框視窗]
#Throw[{{nameof(InvalidOperationException)}}][桌面入口沒有注入 {{nameof(WindowFactory)}} 時。]
")]
	public static partial Window MkDialogWindow(Control Content);

	[Doc(@"初始化全局樣式與主題。取代 Avalonia 模板中的 App.axaml——本專案不寫任何 XAML。
這裡也是「主題的唯一入口」：換主題包時只改本方法。
")]
	public override partial void Initialize();

	[Doc(@"框架初始化完成：依當下的生命週期把根視圖掛上去。

*為何集中在 App 而不是各入口層*：入口層各自掛根視圖的話，
「桌面開視窗、單視圖掛控件」這件差異就會在三、四個地方各寫一遍，改一處漏三處。
")]
	public override partial void OnFrameworkInitializationCompleted();
}
