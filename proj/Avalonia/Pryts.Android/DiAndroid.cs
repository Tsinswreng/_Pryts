namespace Pryts.Android;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Pryts.Biz.LocalClient;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Log;

[Doc($$"""
Android 入口層的依賴注入裝配（程序集 `Pryts.Core.Android` → {nameof(DiAndroid)}）。

*與桌面兩頭的差異*：儲存區是應用的外部私有目錄（`GetExternalFilesDir`，不需權限、卸載即清），
日誌進 logcat（固定 tag 便於 `adb logcat -s` 單獨過濾）。
""")]
public static class DiAndroid {
	[Doc("註冊本宿主需要的服務：外部私有儲存區、logcat 日誌，以及共用的 UI 層。")]
	public static IServiceCollection SetupAndroid(
		this IServiceCollection z
	) {
		// 1: 儲存區根目錄。Context 由 Application 建構子交給了 ExternalFilesBaseDirMgr。
		z.AddSingleton<I_GetBaseDir>(ExternalFilesBaseDirMgr.Inst);

		// 2: 日誌出口：logcat。tag 用全名寫出，避免與 Android 的命名空間混淆。
		z.AddAppLog(new AndroidLogger(Pryts.Ui.App.AppName));

		// 2.5: i18n 來源——暫不接線（2026-12-17 使用者拍板方案一）。
		//      緣由與接回條件見 DiWindows 同號步驟的說明，各頭保持一致。
		//AppI18n.Setup(
		//	new DirLangPackSrc(ExternalFilesBaseDirMgr.Inst),
		//	AppCfg.Inst.Get(KeysAppCfg.Lang)
		//);

		// 3: 本地客戶端的轡裝配。Android 的應用儲存區根目錄是外部私有目錄，
		//    故把 ExternalFilesBaseDirMgr 顯式傳入，避免用到桌面的可執行檔目錄實現。
		z.SetupLocalClient(ExternalFilesBaseDirMgr.Inst);

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore）。
		Pryts.Ui.DiUi.SetupUi(z);

		return z;
	}
}
