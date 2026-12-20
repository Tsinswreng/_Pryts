namespace Pryts.Headless;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

// 實現文件：只放 HeadlessHost 的實現，聲明見 HeadlessHost.cs。

public static partial class HeadlessHost {
	public static partial bool IsHeadless(IList<str> Args) {
		foreach (var Raw in Args) {
			if (str.IsNullOrWhiteSpace(Raw)) {
				continue;
			}
			// 只比對選項名，故 `--run=...` 也算；`--acp` 不含這兩個名字。
			var Name = Raw;
			var Eq = Raw.IndexOf('=');
			if (Eq > 2) {
				Name = Raw[..Eq];
			}
			if (string.Equals(Name, "--run", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(Name, "--list", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(Name, "--delete", StringComparison.OrdinalIgnoreCase)) {
				return true;
			}
		}
		return false;
	}

	public static partial async Task<i32> Run(IList<str> Args, CT Ct) {
		// 1: 先解析。參數錯不裝配任何東西，直接印用法。
		if (!HeadlessArgs.TryParse(Args, out var Parsed, out var ParseErr)) {
			Console.Error.WriteLine(ParseErr);
			Console.Error.WriteLine(HeadlessArgs.Usage());
			return HeadlessExit.BadArgs;
		}

		// 2: 日誌一律走 stderr。標準輸出只承載正文／JSONL。
		// 默認把引擎日誌整條關掉：命令行使用者要的是「一句為什麼失敗」，
		// 不是堆棧；`--verbose` 才把日誌（含堆棧）放出來。
		// 這只影響本進程的日誌出口，引擎內部的日誌行為不變。
		AppLog.Inst.InnerLogger = LoggerFactory
			.Create(B => {
				B.SetMinimumLevel(Parsed.Verbose ? LogLevel.Debug : LogLevel.None);
				// 這一個設定就是「把主控台日誌搬到 stderr」：Trace 以上全部改寫標準錯誤。
				B.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
			})
			.CreateLogger("Pryts.Headless");

		// 3: 配置門面先接上；引擎與模型接入都向它取值（與 ACP 路徑同一順序）。
		//    `--cfg` 指向出廠／專用配置檔（例如放 API 金鑰的那一份）。
		AppCfg.Inst.Setup(AppPathsDirBase.Inst, Parsed.CfgPath);

		// 4: 裝配本地客戶端：配置、模型接入、引擎、工具、會話存儲。
		var SvcColct = new ServiceCollection();
		SvcColct.SetupCore();
		SvcColct.AddSingleton<IAppPaths>(AppPathsDirBase.Inst);
		SvcColct.SetupLocalClient();
		// MCP 宿主只實作 IAsyncDisposable, 容器必須異步釋放, 否則退出時會在 Dispose 拋例外。
		await using var Provider = SvcColct.BuildServiceProvider();
		Di.SvcProvider = Provider;

		var Output = new HeadlessOutput { Json = Parsed.Json };
		try {
			// 4.1: 列表只需要存儲。不解析 IAgentSvc 是刻意的：它會連帶建出工具集與模型接入，
			//      對「看一下有哪些會話」來說是白費，也讓工具註冊的依賴問題波及列表。
			var Store = Provider.GetRequiredService<ISessionStore>();
			if (Parsed.Mode == EHeadlessMode.List) {
				return await new HeadlessRunner(Store, null, Output).ListAsync(Parsed, Ct);
			}
			if (Parsed.Mode == EHeadlessMode.Delete) {
				return await new HeadlessRunner(Store, null, Output).DeleteAsync(Parsed, Ct);
			}

			// 4.2: 跑一輪才需要引擎。
			var Agent = Provider.GetRequiredService<IAgentSvc>();
			return await new HeadlessRunner(Store, Agent, Output).RunAsync(Parsed, Ct);
		}
		catch (Exception Ex) {
			// 裝配失敗（例如服務未註冊、依賴循環）不該吐一整份堆棧到終端；
			// 給一句人能讀的話，並用「失敗」而不是「參數錯」的退出碼。
			Output.EmitErr("服務裝配失敗：" + Ex.Message);
			return HeadlessExit.Failure;
		}
	}
}
