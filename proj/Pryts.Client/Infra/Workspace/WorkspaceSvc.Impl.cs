namespace Pryts.Client.Infra.Workspace;

using Pryts.Core;
using Pryts.Core.Agent;
using Tsinswreng.CsCore;

// 實現文件：只放 WorkspaceSvc 的函數實現，聲明見 WorkspaceSvc.cs。
public partial class WorkspaceSvc {
	public partial WorkspaceSvc(IWorkspaceStore? Store) {
		this.Store = Store;
	}

	public partial IList<Workspace> GetAll() {
		lock (Gate) {
			EnsureLoadedLocked();
			// 對外給快照：呼叫方依界面分組改清單不該改壞註冊表。
			var Result = new List<Workspace>(_Items.Count);
			foreach (var One in _Items) {
				Result.Add(Clone(One));
			}
			return Result;
		}
	}

	public partial Workspace? Find(str? Raw) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return null;
		}
		if (!CwdPath.TryNormalize(Raw, null, out var Full, out _)) {
			return null;
		}
		lock (Gate) {
			EnsureLoadedLocked();
			var Hit = FindLocked(Full);
			return Hit is null ? null : Clone(Hit);
		}
	}

	public partial bool IsRegistered(str? Raw) {
		return Find(Raw) is not null;
	}

	public partial bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err) {
		return CwdPath.TryNormalize(Raw, BaseDir, out Full, out Err);
	}

	public partial bool TryValidateDir(str? Raw, str? BaseDir, out str Full, out str? Err) {
		return CwdPath.TryResolveDir(Raw, BaseDir, out Full, out Err);
	}

	public partial Task<Workspace> RegisterAsync(str? Raw, str? BaseDir, CT Ct) {
		Ct.ThrowIfCancellationRequested();
		// 1: 先驗證目錄存在；路徑規則與引擎、/cwd 共用 CwdPath。
		if (!CwdPath.TryResolveDir(Raw, BaseDir, out var Full, out var Err)) {
			throw new ArgumentException(Err ?? Todo.I18n("工作區路徑無效。"), nameof(Raw));
		}

		// 2: 已註冊則冪等回既有項目，不重複加入也不觸發變更。
		Workspace Result;
		lock (Gate) {
			EnsureLoadedLocked();
			var Existing = FindLocked(Full);
			if (Existing is not null) {
				return Task.FromResult(Clone(Existing));
			}
			Result = new Workspace {
				Path = Full,
				RegisteredAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
			};
			_Items.Add(Result);
			SaveLocked();
		}
		// 3: 事件在鎖外觸發，訂閱者可以安全重入查詢或顯示。
		RaiseChanged();
		return Task.FromResult(Clone(Result));
	}

	public partial Task<bool> UnregisterAsync(str? Raw, CT Ct) {
		Ct.ThrowIfCancellationRequested();
		// 1: 路徑只做語法正規化，不要求目錄仍存在——目錄已刪也要能移除註冊。
		if (str.IsNullOrWhiteSpace(Raw) || !CwdPath.TryNormalize(Raw, null, out var Full, out _)) {
			return Task.FromResult(false);
		}
		lock (Gate) {
			EnsureLoadedLocked();
			var Index = -1;
			for (var i = 0; i < _Items.Count; i++) {
				if (CwdPath.SameDir(_Items[i].Path, Full)) {
					Index = i;
					break;
				}
			}
			if (Index < 0) {
				return Task.FromResult(false);
			}
			// 2: 只移除註冊；目錄、會話、日誌一律不動。
			_Items.RemoveAt(Index);
			SaveLocked();
		}
		RaiseChanged();
		return Task.FromResult(true);
	}

	public partial Task<nil> ReloadAsync(CT Ct) {
		Ct.ThrowIfCancellationRequested();
		lock (Gate) {
			_Loaded = false;
			_Items.Clear();
			EnsureLoadedLocked();
		}
		RaiseChanged();
		return Task.FromResult<nil>(NIL);
	}

	public partial Task<nil> SeedIfFreshAsync(IEnumerable<str> Cwds, CT Ct) {
		Ct.ThrowIfCancellationRequested();

		var changed = false;
		lock (Gate) {
			// 1: 判斷是不是全新註冊表。有持久化介質看檔案／實現存在性（空檔也算已初始化）；
			//    無介質用行程內一次性旗標。
			bool fresh;
			if (Store is not null) {
				try {
					fresh = !Store.Exists();
				}
				catch (Exception Ex) when (Ex is not OperationCanceledException) {
					// 連存在性都問不到時寧可不遷移，也不要冒著復活已刪工作區的風險。
					AppLog.Warn($"工作區註冊表存在性檢查失敗，跳過一次性遷移：{Ex.Message}");
					return Task.FromResult<nil>(NIL);
				}
			}
			else {
				fresh = !_InMemorySeeded;
			}
			if (!fresh) {
				return Task.FromResult<nil>(NIL);
			}

			EnsureLoadedLocked();
			var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			if (Cwds is not null) {
				foreach (var raw in Cwds) {
					// 2: 只納入真的存在的目錄；舊會話的 Cwd 可能已被使用者搬走或刪掉。
					if (str.IsNullOrWhiteSpace(raw)) {
						continue;
					}
					if (!CwdPath.TryResolveDir(raw, null, out var full, out _)) {
						continue;
					}
					if (FindLocked(full) is not null) {
						continue;
					}
					_Items.Add(new Workspace {
						Path = full,
						RegisteredAt = now,
					});
					changed = true;
				}
			}

			// 3: 有介質就落盤（沒有可註冊項也寫空檔當初始化標記，讓下次不再遷移）；
			//    無介質只記行程內旗標。
			if (Store is not null) {
				SaveLocked();
			}
			else {
				_InMemorySeeded = true;
			}
		}
		if (changed) {
			RaiseChanged();
		}
		return Task.FromResult<nil>(NIL);
	}

	private partial void EnsureLoadedLocked() {
		if (_Loaded) {
			return;
		}
		_Loaded = true;
		if (Store is null) {
			return;
		}
		try {
			var Loaded = Store.Load();
			if (Loaded is null) {
				return;
			}
			foreach (var One in Loaded) {
				// 1: 壞項目（空路徑／無法正規化）跳過；正規化讓舊檔的寫法差異收斂。
				if (One is null || str.IsNullOrWhiteSpace(One.Path)) {
					continue;
				}
				if (!CwdPath.TryNormalize(One.Path, null, out var Full, out _)) {
					continue;
				}
				// 2: 去重（不分大小寫／尾斜線，由 SameDir 決定）。
				if (FindLocked(Full) is not null) {
					continue;
				}
				_Items.Add(new Workspace {
					Path = Full,
					RegisteredAt = One.RegisteredAt,
				});
			}
		}
		catch (Exception Ex) when (Ex is not OperationCanceledException) {
			AppLog.Warn($"工作區註冊表載入失敗，按空表處理：{Ex.Message}");
		}
	}

	private partial Workspace? FindLocked(str Full) {
		foreach (var One in _Items) {
			if (CwdPath.SameDir(One.Path, Full)) {
				return One;
			}
		}
		return null;
	}

	private partial void SaveLocked() {
		if (Store is null) {
			return;
		}
		try {
			var Snapshot = new List<Workspace>(_Items.Count);
			foreach (var One in _Items) {
				Snapshot.Add(Clone(One));
			}
			Store.Save(Snapshot);
		}
		catch (Exception Ex) when (Ex is not OperationCanceledException) {
			if (!_PersistWarned) {
				_PersistWarned = true;
				AppLog.Warn($"工作區註冊表保存失敗（仍保留本行程記憶體）：{Ex.Message}");
			}
		}
	}

	private static partial Workspace Clone(Workspace Src) {
		return new Workspace {
			Path = Src.Path,
			RegisteredAt = Src.RegisteredAt,
		};
	}

	private partial void RaiseChanged() {
		var Handler = Changed;
		if (Handler is null) {
			return;
		}
		// 個別訂閱者出錯不該打斷註冊流程或下一個訂閱者。
		foreach (var One in Handler.GetInvocationList()) {
			try {
				((Action)One)();
			}
			catch (Exception Ex) {
				AppLog.Warn($"工作區變更通知的接收端拋出：{Ex.Message}");
			}
		}
	}
}
