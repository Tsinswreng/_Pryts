namespace Pryts.Browser;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;
using Pryts.Client.Infra;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Pryts.Core.Infra.Log;
using Pryts.Ui;

[Doc($$"""
Browser 入口層的依賴注入裝配（程序集 `Pryts.Core.Browser` → {nameof(DiBrowser)}）。

*沒有檔案系統*：本宿主不註冊 IAppPaths、也不接配置檔案源；日誌走主控台——WASM 的 stdout 被導向開發者工具。

*配置也不接檔案源*：雙源是兩份 JSON 檔案，WASM 上沒有可寫的檔案系統，
故這裡不呼叫 `AppCfg.Inst.Setup(...)`。門面照樣註冊進容器，
只是沒有任何源——取值一律退回鍵上宣告的默認值，寫入一律回 false。
要讓瀏覽器版也能配，得另外給一個「內嵌資源」或「同源 HTTP」的源，那是另一件事。
""")]
public static class DiBrowser {
	[Doc("註冊本宿主需要的服務：明確拒絕的儲存區、主控台日誌，以及共用的 UI 層。")]
	public static IServiceCollection SetupBrowser(
		this IServiceCollection z
	) {
		// 1: Browser 沒有檔案系統，故不註冊 IAppPaths，也不接配置檔案源。
		//    服務端基地址由本宿主自己的 BrowserBaseUrl 提供；Ui 只依賴 IServerUrl 契約。
		z.AddSingleton<IServerUrl>(BrowserBaseUrl.Inst);

		// 2: 配置源不接（見類別說明）：注入一個沒有任何源的內存門面，
		//    讓 Ui 的 ICfgReader／ICfgAccessor 契約仍可解析（取值全走鍵上默認值）。
		z.SetupCfg(new LayeredCfgAccessor());

		// 2.5: 工作區服務：Browser 沒有檔案系統，不注入持久化實現，
		//      只用行程內註冊表（重啓即清空，與配置一樣不落檔）。
		z.AddSingleton<IWorkspaceSvc>(_ => new WorkspaceSvc());

		// 3: 日誌出口：主控台（開發者工具的 Console）。
		z.AddAppLog(MkrLogger.Console(App.AppName));

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore，其中含配置門面的註冊）。
		z.SetupUi();

		return z;
	}
}
