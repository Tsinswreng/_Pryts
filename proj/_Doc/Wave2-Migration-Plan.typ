// 歷史文件：此稿寫於 IAppPaths/Data 改造之前，內文保留當時的 AppCfg 位置與 I_GetBaseDir/AppDirBaseDirMgr 等舊名作為決策紀錄；
// 實際落地方案已由 22e2c93／dbfed78 等提交取代，請勿按此稿再遷移。
// 第二波遷移方案: AppCfg 下沉 Pryts.Client ＋ 前端 props 引用下移 ＋ Domains/User 全鏈清空。
// 作者: fixer-cfg。狀態: 方案稿, 待 lead 排程。

= 目標與範圍

三件事一次排程, 因爲它們共享同一批檔案的機械改動:

. 工-1/劃-1: `AppCfg` 從 Pryts.Biz.LocalClient 下沉到 Pryts.Client,
   `Avalonia/Directory.Build.props` 的 Biz.LocalClient 目錄級引用下移到桌面頭各自 csproj。
. 工-5 餘項: 模板用戶域全鏈清空（Core/Domains/User、Biz.Server、Biz/Domains、ClientUser、GenAppJsonCtx）。
. Server 留殼的徹底化（Biz.Server 清空後, Server.csproj 的 Biz.Server/CsSql 引用一併摘除）。

= 第一步: AppCfg 下沉（先行, 因爲後續清空依賴它改變的依賴圖）

*動的檔案*:

.. `git mv` 三檔:
   `Pryts.Biz.LocalClient/Infra/Cfg/AppCfg.cs` → `Pryts.Client/Infra/Cfg/AppCfg.cs`
   `Pryts.Biz.LocalClient/Infra/Cfg/AppCfg.Impl.cs` → 同目錄
   （`KeysAppCfg`/`ModelCatalog`/`SvcAgentCfgSrc`/`SvcMcpCfgSrc`/`AcpRuntimeCfg`/`SvcModelCapSrc` 不動:
   前兩者本就在 Client; 後四者是「裝配」職責, 留 LocalClient 合理。）
.. namespace 機械替換: `Pryts.Biz.LocalClient.Infra.Cfg.AppCfg` → `Pryts.Client.Infra.Cfg.AppCfg`。
   受影響的 using 清單（全庫掃描得）:
   `Pryts.Biz.LocalClient/DiLocalClient.Impl.cs`、`LocalClientBoot.Impl.cs`、`Infra/*`、
   `Pryts.Headless/Program.cs`＋`Headless/*.cs`（約 7 檔）、`Pryts.Server/Program.cs`（已無 ACP,
   僅日志）、`Avalonia/Pryts.Ui/DiUi.cs`、`VmChat.Impl.cs`、`VmMain.Impl.cs`、`VmSettings.Impl.cs`、
   `Test/Pryts.Test/**`（約 15 檔）。
.. `Pryts.Client.csproj`: 無需改（AppCfg 只依賴 CsCfg 與 Core, 都已在引用面）。
.. `Pryts.Biz.LocalClient.csproj`: 無需改（改後仍引用 Client, 用新 namespace 照常）。

*順序*: mv → 全庫 namespace 替換 → build Biz.LocalClient → build 全樹。

*風險點*:
- `AppCfg.Impl.cs` 裏 `using Pryts.Biz.LocalClient.Infra;`（AppDirBaseDirMgr 用於類型嗎?）——
  檢查過: 只在參數類型 `I_GetBaseDir`（Core）, 無 LocalClient 依賴, 下沉安全。
- 與 fixer-tools 的 SvcAgentCfgSrc 改動（若他在其頭上加過 AppCfg 引用）可能衝突——
  合併時以其新代碼爲準重放 namespace 替換。

= 第二步: 前端 props 引用下移

*動的檔案*:

.. `Avalonia/Directory.Build.props`: 刪 73-78 行的三個 ProjectReference（Client/Client.Net/Biz.LocalClient）,
   保留 Avalonia 套件與 StackGrid（五頭真正共用的部分）; 67-71 行的過時註釋一併修正。
.. `Avalonia/Pryts.Ui/Pryts.Ui.csproj`: 加 Client＋Client.Net 引用（Ui 是調用方, 依模板該引這兩個）;
   不引 Biz.LocalClient（這正是本次修復的重點）。
.. `Avalonia/Pryts.Windows/Pryts.Windows.csproj`＋`Pryts.Linux.csproj`: 各加 Biz.LocalClient（本地裝配入口）。
.. `Pryts.Android.csproj`＋`Pryts.Browser.csproj`: Android 加 Biz.LocalClient; Browser *不加*
   （模板規矩: Browser 不依賴 Biz 系; 它的本地装配等 RemoteClient 形態出現再議, 本期 Browser 頭本就未驗）。

*順序*: 必須在第一步之後（Ui 引 AppCfg 已指向 Client, 才摘得掉 Biz.LocalClient）。

*風險點*:
- `VmChat.Impl.cs` 的 `using Pryts.Biz.LocalClient.Infra.Cfg;` 在第一步已消滅（AppCfg 走新路徑）;
  但 `DiUi.cs` 若還有 LocalClient 型（檢查過: 只有 I_GetBaseUrl 在 Core.Infra）, 無礙。
- Windows/Linux 頭的 `Program` 呼叫 `AppCfg.Inst.Setup(AppDirBaseDirMgr.Inst, ...)`:
  AppDirBaseDirMgr 在 Biz.LocalClient——下沉後入口層引用它仍成立（桌面頭加了引用）。

= 第三步: Domains/User 全鏈清空

*前置*: 第一步完成後, `Pryts.Client.Net/ClientUser.cs` 對 `Pryts.Core.Infra.Url.KeysUrl`（Core/Infra,
不在清空面）與 `Domains.User` 的依賴纔好動。

*動的檔案（按清空順序）*:

.. `Test/Pryts.Test/**`: 刪 Domains/Calculator 相關與引用 User 域的用例（`PrytsTest.cs` 同步摘註冊）。
.. `Pryts.Scripts/GenAppJsonCtx.cs`: 摘除 `Domains.User` 的 JsonSerializable 條目。
.. `Pryts.Client.Net/ClientUser.cs`＋`ClientUser` 註冊（DiUi/DiLocalClient 的 `ISvcUser`/`UserSession`/`IHttpCaller`）:
   整檔刪（轡不用遠端用戶服務）, DiUi/DiWindows 同步摘除。
.. `Pryts.Biz/Domains/User/Dao/Daos.cs`: 整個 Domains 資料夾刪。
.. `Pryts.Biz.Server/`: 刪 Db/、Domains/、Infra/Cfg 的用戶部分（ServerCfg 保留——Server 留殼還要端口鍵）,
   DiServer 縮到只注冊 FullInit（或者連遷移都不留, Server 只剩空 Kestrel; 建議留 FullInit, 部署腳本佔位）。
.. `Pryts.Server/Pryts.Server.csproj`: 摘 Biz.Server 的 CsSql.Postgres 引用（若 DiServer 留 FullInit 則保留 CsSql）。
.. `Pryts.Core/Domains/User/`: 整個資料夾刪（含我加的 Mark.cs）; `Pryts.Core/Infra/Url/KeysUrl.cs` 的 User 段一併清。
.. `Pryts.Core/KeysErr.cs`: 檢查 User 域錯誤鍵組（若有）一併清。

*順序*: 從葉到根（Test → Scripts → Client.Net → Biz → Biz.Server → Server → Core）,
每步 build 一次, 錯在哪一層立刻可見。

*驗收*: 全樹 build 零錯＋全樹 test 通過＋`grep -r "Domains.User"` 零命中。

= 排程建議

. 時點: 四路第一波全部合併、全樹綠燈之後。
. 執行者: 建議 lead 親自或單獨開一個 fixer（避免與任何並行寫入同時進行;
   這三步都是「一動全樹」的機械改動, 任何並行都會衝突）。
. 估時: 第一步 30 分鐘（機械替換＋兩輪 build）; 第二步 15 分鐘;
   第三步 60-90 分鐘（清空面大, 逐層驗證）; 全程含驗證約兩小時。
. 回滾: 每步一個 commit（lead 提交）, 出問題逐步回退。
