namespace Pryts.Server;

using Pryts.Core;
using Pryts.Biz.Server;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Log;
using Pryts.Biz.Server.Db.Migrations;
using Pryts.Biz.Server.Infra.Cfg;

[Doc($$"""
服務端進程入口（模板留殼）。

*本專案本期不承載轡的任何入口*: 轡的 ACP stdio 與無界面命令已遷至
Pryts.Headless（獨立入口, 不攜 Web 棧）; 模板的示範用戶端點已清空
（見 Http/HttpStuff.cs 的說明）。
這裏保留模板 HTTP 服務端的最小形態——Kestrel＋遷移子命令——
使專案可編譯、可啓動、待日後真正的服務端需求從這裏生長。

*兩個子命令*：
- 無參數：啓動空的 HTTP 服務（無路由）；
- `--migrate`：只跑遷移然後退出（部署腳本用，避免「服務起來了但表沒建」）。

*帶轡參數時*: `--acp`／`--run` 等在本專案沒有實作, 印一句指向新入口的提示
並回參數錯, 不靜默假裝支援。
""")]
public static class Program {
	[Doc("進程入口。")]
	public static async Task Main(str[] Args) {
		// 0: 轡的入口參數提示改道。本專案不是它們的宿主（職責已遷 Pryts.Headless）。
		if (Args.Contains("--acp", StringComparer.OrdinalIgnoreCase)
			|| IsHeadlessArg(Args)
		) {
			Console.Error.WriteLine(Todo.I18n(
				"此執行檔不再承載 --acp/--run/--list/--delete; 請改用 pryts-headless 入口。"
			));
			Environment.ExitCode = 2;
			return;
		}

		// 1: 日誌。宿主有終端，故用主控台。
		AppLog.Inst.InnerLogger = MkrLogger.Console(nameof(Pryts.Server));

		// 2: 配置門面先接上，之後 ServerDb 才能讀 Pg 鍵。
		//    必須早於建 Builder：Kestrel 的監聽端口就是從配置讀的。
		//    配置檔放執行檔旁的 Data/；從服務管理器或捷徑啓動時，工作目錄可以是任何地方。
		ServerCfg.Inst.Setup(AppPathsServer.Inst);

		// 3: 不把命令列參數交給 ASP.NET 的配置系統：本服務端不用 IConfiguration，
		//    `--migrate` 由下面的 Args 自己判斷。傳空集合是刻意的，避免出現「兩套配置」的錯覺。
		var Builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });
		Builder.Services.AddSingleton<IAppPaths>(AppPathsServer.Inst);

		Builder.WebHost.UseKestrel(o => {
			o.ListenAnyIP(ServerCfg.Inst.Get(KeysServerCfg.Http.Port));
		});

		// 4: 服務端自身的裝配（本期只有遷移）。
		Builder.Services.SetupServer();

		var App = Builder.Build();

		// 5: 遷移子命令。
		if (Args.Contains("--migrate", StringComparer.OrdinalIgnoreCase)) {
			await App.Services.GetRequiredService<FullInit>().Up(default);
			AppLog.Info("遷移完成。");
			return;
		}

		// 6: 空服務。沒有路由——示範端點已清, 真正的端點出現時從這裏掛。
		AppLog.Info($"服務啓動（留殼）：http://0.0.0.0:{ServerCfg.Inst.Get(KeysServerCfg.Http.Port)}");
		await App.RunAsync();
	}

	[Doc("辨識轡的無界面參數; 與 Pryts.Headless 的 HeadlessHost.IsHeadless 同一清單。")]
	static bool IsHeadlessArg(IList<str> Args) {
		foreach (var Raw in Args) {
			if (str.IsNullOrWhiteSpace(Raw)) {
				continue;
			}
			var Name = Raw;
			var Eq = Raw.IndexOf('=');
			if (Eq > 2) {
				Name = Raw[..Eq];
			}
			if (string.Equals(Name, "--run", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(Name, "--list", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(Name, "--delete", StringComparison.OrdinalIgnoreCase)
			) {
				return true;
			}
		}
		return false;
	}
}
