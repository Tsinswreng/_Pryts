namespace Pryts.Biz.LocalClient;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Infra;
using Tsinswreng.CsCore;

[Doc($$"""
本地客戶端的裝配: 把轡的引擎、模型接入與配置接起來。

*為何集中在一處*: 桌面外殼、無界面入口、未來的其他頭都要跑同一套轡;
裝配散在各頭就會出現「某個頭少註冊一個服務」這種只在該平臺炸的問題。
*前提*: 宿主必須先註冊 {nameof(IAppPaths)}，並呼叫 {nameof(AppCfg)}.Inst.Setup(...) 接好配置源。

*配置契約*: 註冊 `ICfgReader`／`ICfgAccessor`／`ILayeredCfgAccessor`（全局唯一實例）與
`ISessCfgResolver`（按會話工作目錄解析全局＋白名單覆蓋）；引擎與 UI 都只依賴介面（審查擴-2／架-3）。

*服務端基地址*: `IServerUrl` 由本層註冊（`DfltBaseUrl`，可被 `KeysAppCfg.ServerBaseUrl` 覆寫）；
Browser 沒有本地配置，由 Browser 宿主自行註冊 `BrowserBaseUrl`。Ui 只依賴契約，不自行註冊。
""")]
public static partial class DiLocalClient{
	[Doc($$"""
	註冊本地客戶端所需的轡服務。
	#Rtn[同一個 {nameof(IServiceCollection)}, 便於串接。]
	""")]
	public static partial IServiceCollection SetupLocalClient(this IServiceCollection z);
}
