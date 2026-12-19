namespace Pryts.Linux;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Pryts.Core.Infra;
using Pryts.Core.Infra.I18n;
using Pryts.Core.Infra.Log;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Ui;

[Doc($$"""
Linux 入口層的依賴注入裝配（程序集 `Pryts.Core.Linux` → {nameof(DiLinux)}）。

*與 Windows 的差異只有日誌*：Linux 從終端啟動，stdout 就是控制台，故不必另寫檔案。
""")]
public static class DiLinux {
	[Doc("註冊本宿主需要的服務：儲存區、主控台日誌，以及共用的 UI 層。")]
	public static IServiceCollection SetupLinux(
		this IServiceCollection z
	) {
		// 1: 應用儲存區根目錄。桌面取可執行檔所在目錄（與 Windows 同一個實現）。
		z.AddSingleton<I_GetBaseDir>(AppDirBaseDirMgr.Inst);

		// 2: 日誌出口：主控台。
		z.AddAppLog(MkrLogger.Console(App.AppName));

		// 2.5: i18n 來源——暫不接線（2026-12-17 使用者拍板方案一）。
		//      緣由與接回條件見 DiWindows 同號步驟的說明，兩頭保持一致。
		//AppI18n.Setup(new DirLangPackSrc(AppDirBaseDirMgr.Inst), AppCfg.Inst.Get(KeysAppCfg.Lang));

		// 3: 本地客戶端的轡裝配（配置契約、模型接入、引擎與工作區服務）。
		//    必須早於 SetupUi: 視圖解析 Vm 時就會向容器要配置與引擎服務。
		z.SetupLocalClient(AppDirBaseDirMgr.Inst);

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore）。
		z.SetupUi();

		return z;
	}
}
