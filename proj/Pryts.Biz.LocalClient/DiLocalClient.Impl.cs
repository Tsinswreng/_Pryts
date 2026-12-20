namespace Pryts.Biz.LocalClient;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Biz.Agent;
using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.Agent.Web;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Biz.LocalClient.Infra.Workspace;
using Pryts.Client.Infra;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Client.Net.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Tsinswreng.CsCfg;

public static partial class DiLocalClient{

	public static partial IServiceCollection SetupLocalClient(this IServiceCollection z){
		// 1: 配置門面: 三個寬度都指向 AppCfg.Inst 那一個實例（全局兩層）。
		z.SetupCfg(AppCfg.Inst);

		// 1.5: 服務端基地址。配置裡寫了就聽配置；沒寫就沿用 DfltBaseUrl 的內建預設。
		//      以 Client 的契約寬度註冊，調用方只依賴 IServerUrl。
		var BaseUrl = AppCfg.Inst.Get(KeysAppCfg.ServerBaseUrl);
		if (!str.IsNullOrWhiteSpace(BaseUrl)) {
			DfltBaseUrl.Inst._BaseUrl = BaseUrl;
		}
		z.AddSingleton<IServerUrl>(DfltBaseUrl.Inst);

		// 2: 會話範圍配置解析器與工作區服務。
		//    工作目錄層不再掛到全局門面; 解析器按會話 Cwd 疊上白名單覆蓋（審查架-3／安-1）。
		var CfgResolver = new SessCfgResolver(AppCfg.Inst);
		z.AddSingleton<ISessCfgResolver>(CfgResolver);
		z.AddSingleton<IWorkspaceSvc>(Sp =>
			new WorkspaceSvc(new JsonWorkspaceStore(Sp.GetRequiredService<IAppPaths>()))
		);

		// 2.5: 本地憑證儲存。秘密放 IAppPaths 的 Data 目錄，設定頁只在配置記 apiKeyEnv 引用。
		z.AddSingleton<ICredentialStore>(Sp =>
			new FileCredentialStore(Sp.GetRequiredService<IAppPaths>())
		);

		// 3: 模型接入。接入器每次請求自己從配置快照參數, 故改配置即時生效。
		z.SetupLlm(AppCfg.Inst);

		// 4: 引擎(含工具、會話存儲、提示詞、壓縮、權限、循環)。
		//    模型能力來源(IModelCapSrc)先進容器: SvcAgent 的構造器以可選參數消費它,
		//    DI 見容器有注冊就注入——引擎按它過濾工具與校驗圖片,
		//    配置改了(加供應商、改能力)下一次請求即生效(見 SvcModelCapSrc.Find)。
		z.AddSingleton<Pryts.Core.Agent.IModelCapSrc>(new SvcModelCapSrc(AppCfg.Inst));
		z.SetupAgent(new SvcAgentCfgSrc(CfgResolver));

		// 5: Web 工具(web_fetch／web_search)。必須在解析 IToolRegistry 之前註冊,
		//    否則模型看不到這兩個工具。
		z.SetupWeb(AppCfg.Inst.Get(KeysAppCfg.WebAllowPrivate));

		// 6: MCP 伺服器。清單從配置解析; 工具在啟動流程載入(見 LocalClientBoot),
		//    因為它們是執行期向伺服器問來的, 不能在註冊容器時就固定。
		z.SetupMcp(new SvcMcpCfgSrc(AppCfg.Inst));
		return z;
	}
}
