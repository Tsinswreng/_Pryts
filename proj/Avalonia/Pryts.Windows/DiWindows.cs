namespace Pryts.Windows;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Pryts.Core.Infra;
using Pryts.Core.Infra.I18n;
using Pryts.Core.Infra.Log;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.Infra.Log;
using Pryts.Ui;

[Doc($$"""
Windows 入口層的依賴注入裝配（程序集 `Pryts.Core.Windows` → {nameof(DiWindows)}）。

*寫法照文檔約定*：`public static class DiXxx` ＋ `SetupXxx(this IServiceCollection z)`。
一個程序集一處裝配，入口的 `MkServices` 只剩「呼叫它」。
""")]
public static class DiWindows {
	[Doc("註冊本宿主需要的服務：儲存區、日誌出口，以及共用的 UI 層。")]
	public static IServiceCollection SetupWindows(
		this IServiceCollection z
	) {
		// 1: 應用路徑。程式根目錄取可執行檔所在目錄；可寫用戶資料在 Data/。
		z.AddSingleton<IAppPaths>(AppPathsDirBase.Inst);

		// 2: 日誌出口。「主控台 ＋ 檔案」雙寫：從終端跑能當場看到，
		//    雙擊啟動（WinExe 沒有終端）則留下 Data/logs/<應用名>.log 事後查。
		z.AddAppLog(MkrLoggerFile.ConsoleEtFile(App.AppName));

		// 2.5: i18n 來源——暫不接線（2026-12-17 使用者拍板方案一）。
		//      現況：界面文案全部經 Todo.I18n 透傳（見 Pryts.Core/Todo.cs，270 處），
		//      唯一消費 AppI18n.Inst 的 Account 模塊是模板帶來的死代碼（無導航入口），
		//      故運行時其實不依賴 i18n；而語言包建置管線在乾淨環境下不會生成
		//      （LangPack.targets 的 MkLangPack 用萬用字元當 Outputs，_gen 為空時目標被跳過），
		//      兩者相乘＝一道無人需要的檢查攔住 GUI 啟動。
		//      真採用 i18n 時：先修 LangPack.targets 的自舉問題，再把下面這行解開。
		//AppI18n.Setup(new DirLangPackSrc(AppPathsDirBase.Inst), AppCfg.Inst.Get(KeysAppCfg.Lang));

		// 3: 本地客戶端的轡裝配（配置門面、模型接入、引擎與工具、工作區服務）。
		//    必須早於 SetupUi: 視圖解析 Vm 時就會向容器要 IAgentSvc 之類的服務。
		z.SetupLocalClient();

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore）。
		z.SetupUi();

		return z;
	}
}
