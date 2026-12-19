namespace Pryts.Client.Infra.Workspace;

using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IWorkspaceSvc)}} 的預設實現：行程內註冊表 ＋ 可選的持久化。

*刪除語義（照 dsh）*: {{nameof(UnregisterAsync)}} 只從註冊表移除路徑，
不觸碰檔案系統、會話存儲或日誌；既有會話的 `Cwd` 不變，之後查 `IsRegistered` 為 false，
界面上自然歸入「未分組」。

*持久化失敗*: 讀寫儲存介質失敗只記警告，服務仍以記憶體內註冊表運作——
工作區分組掛掉不該讓整個應用起不來。
""")]
public partial class WorkspaceSvc : IWorkspaceSvc {
	[Doc("持久化實現；null 表示行程內有效（Browser 等沒有檔案系統的宿主）。")]
	public IWorkspaceStore? Store { get; set; }

	[Doc("註冊表變更通知；註冊／移除／重載成功後觸發。")]
	public event Action? Changed;

	[Doc("保護註冊表與載入狀態的鎖。")]
	readonly obj Gate = new();

	[Doc("已註冊工作區；只由本物件內部維護，對外一律回傳複本。")]
	readonly List<Workspace> _Items = [];

	[Doc("是否已從持久化介質載入過；首次查詢時延遲載入。")]
	bool _Loaded;

	[Doc("本次生命週期是否已警告過保存失敗，避免每次操作都重複刷警告。")]
	bool _PersistWarned;

	[Doc("無持久化介質（Browser／測試）時的一次性遷移旗標：seed 過就不再自動註冊。")]
	bool _InMemorySeeded;

	[Doc($$"""
	建構子。
	#Prm[{{nameof(Store)}}][持久化實現；null 表示只存內存。]
	""")]
	public partial WorkspaceSvc(IWorkspaceStore? Store = null);

	public partial IList<Workspace> GetAll();
	public partial Workspace? Find(str? Raw);
	public partial bool IsRegistered(str? Raw);
	public partial bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err);
	public partial bool TryValidateDir(str? Raw, str? BaseDir, out str Full, out str? Err);
	public partial Task<Workspace> RegisterAsync(str? Raw, str? BaseDir, CT Ct);
	public partial Task<bool> UnregisterAsync(str? Raw, CT Ct);
	public partial Task<nil> ReloadAsync(CT Ct);
	public partial Task<nil> SeedIfFreshAsync(IEnumerable<str> Cwds, CT Ct);

	[Doc("延遲載入持久化註冊表；必須在持有 Gate 時呼叫。")]
	private partial void EnsureLoadedLocked();

	[Doc("在持有 Gate 時按正規化路徑查找。")]
	private partial Workspace? FindLocked(str Full);

	[Doc("把註冊表寫回持久化介質；失敗只警告。必須在持有 Gate 時呼叫。")]
	private partial void SaveLocked();

	[Doc("複製一個工作區項目，避免呼叫方改到內部狀態。")]
	private static partial Workspace Clone(Workspace Src);

	[Doc("觸發 Changed，個別訂閱者拋出只記警告。")]
	private partial void RaiseChanged();
}
