namespace Pryts.Ui;

using Pryts.Client.Infra;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Net;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Pryts.Core.Domains.User.Svc;
using Pryts.Ui.Views.Main;

[Doc($$"""
UI 層的依賴注入裝配（程序集 `Pryts.Core.Ui` → {nameof(DiUi)}）。

*寫法照文檔約定*：`public static class DiXxx` ＋ `SetupXxx(this IServiceCollection z)`。

*為何集中在 Ui 而不是各入口層*：界面要什麼依賴，只有 UI 層自己知道；
入口層只負責「本平臺服務 ＋ 呼叫 {nameof(SetupUi)}」。這樣四份入口的差異只剩日誌與儲存區實現。

*配置契約（審查架-1）*: 本層不引用 `Pryts.Biz.LocalClient` 的具體配置實現；
配置讀者 `ICfgReader`／訪問器 `ICfgAccessor`／會話解析器 `ISessCfgResolver`／
工作區服務 `IWorkspaceSvc` 由宿主裝配（`SetupLocalClient` 或 Browser 的內存實現）提供。
此處只用契約介面，故 Ui 可在純 Core／Client 的宿主中重用。

*生命週期*：{nameof(UserSession)}、{nameof(IHttpCaller)}、{nameof(ISvcUser)} 都是單例——
令牌與 HttpClient 都必須跨頁共用；Vm 則是每次建立視圖一份。
""")]
public static class DiUi {
	[Doc($$"""
	註冊 UI 層需要的全部服務，並先把共享層的服務接上。
	#Rtn[同一個 {nameof(IServiceCollection)}，便於串接。]
	""")]
	public static IServiceCollection SetupUi(
		this IServiceCollection z
	) {
		// 1: 共享層（I18n、型別元資料）。
		z.SetupCore();

		// 2: 服務端位址。默認本機；配置裡寫了就聽配置——
		//    移動端連不到 localhost，這一項一定要能被配置覆寫。
		//    經容器延遲取 ICfgReader：配置契約由宿主註冊，Ui 不認識具體 AppCfg。
		z.AddSingleton<I_GetBaseUrl>(Sp => {
			var Config = Sp.GetService<ICfgReader>();
			var BaseUrl = Config?.Get(KeysAppCfg.ServerBaseUrl) ?? "";
			if (!str.IsNullOrWhiteSpace(BaseUrl)) {
				DfltBaseUrl.Inst._BaseUrl = BaseUrl;
			}
			return DfltBaseUrl.Inst;
		});

		// 3: 會話狀態與 HTTP 門面：必須單例，否則換頁就丟登錄。
		z.AddSingleton<UserSession>();
		z.AddSingleton<IHttpCaller, HttpCaller>();
		z.AddSingleton<ISvcUser, ClientUser>();

		// 4: 轡的視圖模型: 有依賴, 必須由容器建, 不能走 Mk() 退回。
		//    主窗體要會話存儲與引擎; 對話區要引擎。
		//    VmMain/VmChat 註冊爲瞬時: 每次建立視圖一份, 避免上一頁的輸入殘留到下一頁。
		z.AddTransient<Pryts.Ui.Views.Main.VmMain>();
		z.AddTransient<Pryts.Ui.Views.Chat.VmChat>();
		z.AddTransient<Pryts.Ui.Views.Settings.VmSettings>();
		// 會話清單 Vm 沒有依賴注入構造器（它只接主窗體推來的集合與工作區服務）；用工廠補上服務。
		z.AddTransient<Pryts.Ui.Views.SessionList.VmSessionList>(Sp => {
			var Vm = Pryts.Ui.Views.SessionList.VmSessionList.Mk();
			Vm.Workspaces = Sp.GetService<Pryts.Client.Infra.Workspace.IWorkspaceSvc>();
			return Vm;
		});

		return z;
	}
}
