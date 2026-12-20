namespace Pryts.Headless;

using Pryts.Biz.Agent.Acp;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Log;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

[Doc($$"""
無界面入口的進程 Main: 只做分流, 不含業務。

*兩條路徑*:
- 帶 `--acp`: 作爲 ACP agent 端跑在 stdio 上, 由編輯器或其他 ACP 客戶端驅動。
  此路徑不得初始化任何會往標準輸出寫字的日誌器, 否則協議流會被污染。
- 帶 `--run`／`--list`／`--delete`: 一次性命令, 跑完即退, 退出碼表達成敗。
- 都不帶: 印用法, 回參數錯——這個入口沒有「正常啓動成常駐服務」的形態。

*與 Pryts.Server 的分工*: 那邊是模板的 HTTP 服務端(本期留殼);
轡的對外驅動界面(ACP 與一次性命令)都在這裏。
""")]
public static class Program {

	[Doc("進程入口。")]
	public static async Task Main(str[] Args) {
		// 0: ACP 模式先於一切。它不建任何宿主, 也不往 stdout 寫任何非協議內容。
		if (Args.Contains("--acp", StringComparer.OrdinalIgnoreCase)) {
			await RunAcp(Args, default);
			return;
		}

		// 0.5: 一次性命令。同樣不建宿主、不碰數據庫; 只裝配本地客戶端。
		if (HeadlessHost.IsHeadless(Args)) {
			Environment.ExitCode = await HeadlessHost.Run(Args, default);
			return;
		}

		// 1: 都不帶: 這個入口沒有常駐形態, 印用法回參數錯。
		Console.Error.WriteLine(Todo.I18n(
			"用法: pryts-headless --acp | --run <提示詞> | --list | --delete <會話id>"
		));
		Environment.ExitCode = 2;
	}

	[Doc("""
	跑 ACP 模式: 裝配轡的服務, 把 stdin/stdout 交給協議宿主。

	*爲何不呼叫 SetupUi*: 這條路徑沒有界面; 裝配只到本地客戶端那一層。
	*日誌*: 一律走 stderr, 標準輸出只承載 JSON-RPC。
	""")]
	static async Task<nil> RunAcp(IList<str> Args, CT Ct) {
		// 1: 日誌只能去 stderr: 標準輸出整個留給 JSON-RPC。
		//    把 Console.Out 導向 stderr, 任何走主控台日誌的元件都不會污染協議流;
		//    AcpStdioHost 用 Console.OpenStandardOutput() 直接拿作業系統句柄, 不受這一行影響。
		Console.SetOut(Console.Error);
		AppLog.Inst.InnerLogger = MkrLogger.Console(nameof(Pryts.Headless));

		// 2: 配置是啓動期事實: 先接上配置門面, 引擎與接入器都向它取值。
		//    `--cfg <路徑>` 指定只讀那份; 沒給時用用戶資料目錄（Data）下的 App.jsonc。
		AppCfg.Inst.Setup(AppPathsDirBase.Inst, AppCfg.ParseRoCfgPath(Args));

		// 3: 裝配本地客戶端並把容器交給 Di 門面(視圖與服務都從它取)。
		var SvcColct = new ServiceCollection();
		SvcColct.SetupCore();
		SvcColct.AddSingleton<IAppPaths>(AppPathsDirBase.Inst);
		SvcColct.SetupLocalClient();
		// MCP 宿主只實作 IAsyncDisposable, 容器必須異步釋放, 否則退出時會在 Dispose 拋例外。
		await using var Provider = SvcColct.BuildServiceProvider();
		Di.SvcProvider = Provider;

		var Svc = Provider.GetRequiredService<IAgentSvc>();
		var Store = Provider.GetRequiredService<ISessionStore>();

		// 4: MCP 伺服器跟隨 ACP 連線的生命週期: 進場載入, 離場回收。
		var McpHost = Provider.GetRequiredService<Pryts.Biz.Agent.Mcp.IMcpHost>();
		try {
			await LocalClientBoot.Start(McpHost, Ct);

			// 5: ACP 行爲設定由配置生成: 模型清單走目錄攤平, 當前模型不在清單時附加保留
			//    (與 UI 下拉同一規則, 客戶端才不會把有效模型顯示成未知)。
			//    門面在 Biz.LocalClient(裝配層), 這裏用便捷重載直讀全局配置。
			var Cfg = Pryts.Biz.LocalClient.Infra.Cfg.AcpRuntimeCfg.MkFromAppCfg();
			await AcpStdioHost.Run(
				Console.OpenStandardInput(),
				Console.OpenStandardOutput(),
				Svc, Store, Cfg, Ct
			);
		}
		finally {
			// 不論協議正常結束或被中斷, 子進程都要收掉, 否則會留下孤兒。
			await LocalClientBoot.Stop(McpHost, Ct);
		}
		return NIL;
	}
}
