namespace Pryts.Client.Infra.Workspace;

using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc($$"""
工作區服務：工作區註冊表（持久化）＋路徑規則的唯一入口。

*生命週期（照 dsh 語義）*:
- 新建工作區／`/cwd` 到新目錄 → {{nameof(RegisterAsync)}} 註冊該目錄（已註冊則冪等回既有項）。
- 側欄刪除工作區 → {{nameof(UnregisterAsync)}} *只移除註冊*：
  不刪目錄、不刪該目錄下的會話、不刪日誌；那些會話仍在存儲裡，
  只是 `IsRegistered(meta.Cwd)` 變 false，界面上歸入「未分組」。

*分組規則（給側欄與 VmMain）*: 會話的 `SessMeta.Cwd` 經 {{nameof(Find)}} 命中已註冊工作區
就歸在該工作區；找不到（包括工作區已被刪除、或 Cwd 從未註冊）就歸「未分組」。
查詢前不必自己正規化路徑——本服務的 {{nameof(Find)}}／{{nameof(IsRegistered)}} 會先正規化。

*變更通知*: 註冊／移除／重新載入成功後在呼叫執行緒上同步觸發 {{nameof(Changed)}}；
訂閱者在 UI 上使用時自行切回 UI 執行緒。觸發時註冊表已更新完畢，可安全重讀。

*持久化*: 實現（`Pryts.Biz.LocalClient` 的 `SvcWorkspace`）把註冊表寫到用戶資料目錄（`Data/`）下，
重啟後保留；沒有檔案系統的宿主（Browser）只能在內存中保存。
""")]
public interface IWorkspaceSvc {
	[Doc(@"註冊表變更通知：註冊、移除或重新載入成功後觸發。")]
	event Action? Changed;

	[Doc(@"已註冊工作區的快照（按註冊順序）；呼叫方改動回傳清單不影響服務內部。")]
	IList<Workspace> GetAll();

	[Doc($$"""
	查找路徑對應的已註冊工作區；未註冊或路徑無效時回 null。
	#Prm[{{nameof(Raw)}}][原始路徑；相對路徑以進程當前目錄為基準（會話 Cwd 本應是絕對路徑）。]
	""")]
	Workspace? Find(str? Raw);

	[Doc(@"路徑是否已註冊（等價於 Find(Raw) is not null）。")]
	bool IsRegistered(str? Raw);

	[Doc($$"""
	純路徑正規化（不要求目錄存在）：展開 `~`、相對路徑以 {{nameof(BaseDir)}} 為基準、
	去尾分隔符。與引擎 `CwdPath.TryNormalize` 同一套規則。
	#Prm[{{nameof(Raw)}}][原始路徑。]
	#Prm[{{nameof(BaseDir)}}][相對基準目錄；null／空串時以進程當前目錄為準。]
	#Prm[{{nameof(Full)}}][正規化後的絕對路徑；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[成功與否。]
	""")]
	bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err);

	[Doc($$"""
	正規化並驗證目錄存在；規則同 {{nameof(TryNormalize)}}，另要求 `Directory.Exists`。
	#Prm[{{nameof(Raw)}}][原始路徑。]
	#Prm[{{nameof(BaseDir)}}][相對基準目錄。]
	#Prm[{{nameof(Full)}}][正規化後的絕對路徑；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[目錄存在且可正規化時為 true。]
	""")]
	bool TryValidateDir(str? Raw, str? BaseDir, out str Full, out str? Err);

	[Doc($$"""
	註冊一個目錄為工作區；已註冊則回既有項目（冪等，不重複加入）。
	會先正規化並驗證目錄存在，成功後持久化並觸發 {{nameof(Changed)}}。
	#Prm[{{nameof(Raw)}}][原始目錄路徑。]
	#Prm[{{nameof(BaseDir)}}][相對路徑的基準目錄。]
	#Throw[{{nameof(ArgumentException)}}][路徑無效或目錄不存在時；訊息可直接顯示給使用者。]
	#Rtn[註冊後的項目。]
	""")]
	Task<Workspace> RegisterAsync(str? Raw, str? BaseDir, CT Ct);

	[Doc($$"""
	移除工作區註冊（照 dsh：只移除註冊，不刪目錄、會話、日誌）。
	成功移除並持久化後觸發 {{nameof(Changed)}}；本來就沒註冊時回 false，不觸發變更。
	#Prm[{{nameof(Raw)}}][目錄路徑；可為原始或已正規化路徑。]
	#Rtn[是否真的移除了一條註冊。]
	""")]
	Task<bool> UnregisterAsync(str? Raw, CT Ct);

	[Doc(@"從持久化介質重新讀取註冊表（例如外部修改了註冊檔）；成功後觸發 Changed。")]
	Task<nil> ReloadAsync(CT Ct);

	[Doc($$"""
	一次性遷移：首次升級時把既有會話的 Cwd 補註冊為工作區（新功能上線前的舊會話）。

	*只在全新註冊表時執行*: 有持久化介質時看 {{nameof(IWorkspaceStore.Exists)}}；
	無介質（Browser）時用行程內一次性旗標。註冊表已存在——即使是空檔（使用者已把工作區刪空）
	——一律不重新註冊，所以刪除後重啓不會復活。

	*內容*: 只納入經 {{nameof(CwdPath.TryResolveDir)}} 驗證存在的目錄，去重後註冊；
	不存在的目錄跳過。即使沒有可註冊項，有持久化介質時也寫出空檔作為初始化標記。
	#Prm[{{nameof(Cwds)}}][既有會話的工作目錄集合；可含重複、空白或不存在者。]
	""")]
	Task<nil> SeedIfFreshAsync(IEnumerable<str> Cwds, CT Ct);
}
