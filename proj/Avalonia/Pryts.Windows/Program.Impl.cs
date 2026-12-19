namespace Pryts.Windows;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

using Microsoft.Extensions.DependencyInjection;

using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Pryts.Core.Infra.Log;
using Pryts.Ui;
using Pryts.Ui.Infra.Shell;

public static partial class Program{

	[STAThread]
	public static partial void Main(str[] Args){
		// step 1: 先建容器並交給業務層的 Di 門面。
		//         Ui 層的視圖透過 Di.DiOrMk<T>() 取得 ViewModel，
		//         故這一步必須早於任何視圖被建立。
		// 配置是啟動期事實：先讀 --cfg、把兩個源接起來，再建容器。
		// 其餘參數照舊交給 Avalonia。
		var RoCfgPath = AppCfg.ParseRoCfgPath(Args);
		AppCfg.Inst.Setup(AppDirBaseDirMgr.Inst, RoCfgPath);

		Di.SvcProvider = MkServices();

		// step 1.5: 接上 MCP 伺服器——在後臺接, 不在 STA Main 上同步等。
		//         為何非同步不可: 清單裡的伺服器要逐個起子進程、走 stdio 握手,
		//         慢伺服器會把「雙擊圖示到看見視窗」拖長成白屏等待;
		//         而在 STA 執行緒上同步等異步(GetAwaiter().GetResult)是有死鎖面的寫法,
		//         一旦 MCP 傳輸層某天漏了 ConfigureAwait 就會挂死在啟動路上。
		//         視窗出來再接, 使用者看到界面的時間與 MCP 無關;
		//         工具清單是啟動後「模型第一次要工具」才讀的, 晚幾百毫秒無感知。
		var McpHost = Di.SvcProvider.GetRequiredService<IMcpHost>();
		var McpBoot = Task.Run(() => LocalClientBoot.Start(McpHost, default));

		// step 1.8: 視窗工廠。Ui 不能 new Window（Android／Browser 沒有這個型別），
		//           故由桌面入口注入；主視窗要自繪標題欄，所以選 BorderOnly + 延伸到標題列。
		App.WindowFactory = new WindowsWindowFactory();

		// step 2: 桌面生命週期。本應用只有一個視窗，關掉它就等於退出。
		var lifetime = new ClassicDesktopStyleApplicationLifetime{
			Args = Args,
			ShutdownMode = ShutdownMode.OnMainWindowClose,
		};

		// step 3: 配置 Avalonia 並啟動。
		//         主視窗不在這裡建立，而是由 App.OnFrameworkInitializationCompleted
		//         依生命週期掛載——這樣同一份 App 在 Android／Browser 的單視圖
		//         生命週期下也能用。
		AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace()
			.SetupWithLifetime(lifetime);

		lifetime.Start(Args);

		// step 4: 視窗關閉、生命週期結束後收掉 MCP 子進程。
		//         這裡允許同步等: 視窗已關, STA 上沒有別的續體可能與它互等;
		//         啟動那一半(McpBoot)若還沒完(使用者秒關視窗)也一併觀察掉,
		//         免得留下一個未觀察的任務例外。
		ObserveBoot(McpBoot);
		LocalClientBoot.Stop(McpHost, default).GetAwaiter().GetResult();
	}

	private static partial void ObserveBoot(Task Boot){
		// 聲明見 Program.cs; 這裡只兜「警告路徑自己也拋了」的殘餘,
		// 不讓它變成未觀察的任務例外。
		_ = Boot.ContinueWith(
			T => {
				if (T.IsFaulted) {
					AppLog.Error(T.Exception!, "MCP 啟動任務意外失敗。");
				}
			}
			,CancellationToken.None
			,TaskContinuationOptions.ExecuteSynchronously
			,TaskScheduler.Default
		);
	}

	private static partial IServiceProvider MkServices(){
		var Svc = new ServiceCollection();

		// 本平臺的全部註冊都集中在 DiWindows（依賴注入裝配的約定：一處裝配、入口只呼叫）。
		Svc.SetupWindows();

		return Svc.BuildServiceProvider();
	}

}
