namespace Pryts.Ui.Views.Main;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.CsCfg;

// 實現文件：只放 VmMain 的函數實現，聲明見 VmMain.cs。
public partial class VmMain {
	protected partial VmMain() {
		// 1: 先解析服務。容器可能尚未註冊（單獨預覽視圖、單元測試），
		//    取不到就留 null，狀態列顯示「未就緒」，不可讓構造器拋。
		Store = TryGetSvc<ISessionStore>();
		Agent = TryGetSvc<IAgentSvc>();
		Workspaces = TryGetSvc<IWorkspaceSvc>();
		CfgResolver = TryGetSvc<ISessCfgResolver>();
		Cfg = TryGetSvc<ICfgReader>();
		CfgAccessor = TryGetSvc<ILayeredCfgAccessor>();

		// 2: 配置經契約注入；缺失時回空門面，仍可取鍵上的默認值。
		LoadCfg();
		StatusText = IsReady
			? Todo.I18n("就緒")
			: Todo.I18n("未就緒：會話服務尚未註冊");
	}

	public partial VmMain(
		ISessionStore Store
		,IAgentSvc Agent
		,ICfgReader? Cfg
		,ILayeredCfgAccessor? CfgAccessor
		,ISessCfgResolver? CfgResolver
		,IWorkspaceSvc? Workspaces
	) : this() {
		this.Store = Store;
		this.Agent = Agent;
		this.Cfg = Cfg ?? this.Cfg;
		this.CfgAccessor = CfgAccessor ?? this.CfgAccessor;
		this.CfgResolver = CfgResolver ?? this.CfgResolver;
		this.Workspaces = Workspaces ?? this.Workspaces;
		StatusText = Todo.I18n("就緒");
		Init();
	}

	public static partial VmMain Mk() {
		var vm = new VmMain();
		vm.Init();
		return vm;
	}

	public static partial VmMain Mk(ISessionStore? Store, IAgentSvc? Agent) {
		var vm = new VmMain();
		vm.Store = Store;
		vm.Agent = Agent;
		vm.StatusText = vm.IsReady
			? Todo.I18n("就緒")
			: Todo.I18n("未就緒：會話服務尚未註冊");
		vm.Init();
		return vm;
	}

	public partial void Reload() {
		Fire(Load(default));
	}

	public partial void NewSession() {
		Fire(NewSessionAsync(default));
	}

	public partial void NewSessionAt(str Cwd) {
		Fire(NewSessionAtAsync(Cwd, default));
	}

	public partial void ForkSession(SessMeta Meta) {
		Fire(ForkSessionAsync(Meta, default));
	}

	private partial async Task<nil> ForkSessionAsync(SessMeta Meta, CT Ct) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			StatusText = Todo.I18n("分叉失敗：沒有選中會話");
			return NIL;
		}
		if (Agent is null) {
			StatusText = Todo.I18n("分叉失敗：會話服務尚未註冊");
			return NIL;
		}
		try {
			var created = await Agent.Fork(Meta.Id, null, Ct);
			await LoadCore(Ct, created.Id, true);
			if (SelectedSession?.Id == created.Id) {
				StatusText = Todo.I18n($"已分叉會話：{TitleOf(Meta)}");
			} else {
				PendingSelectId = created.Id;
				Reload();
			}
		} catch (Exception ex) {
			StatusText = Todo.I18n($"分叉失敗：{ex.Message}");
		}
		return NIL;
	}

	public partial void TogglePerm() {
		IsReadOnly = !IsReadOnly;
		StatusText = PermText;
	}

	[Doc("清單重讀後，若有等待中的會話 id 就選中它；找不到就丟棄。回傳是否套用了。")]
	private partial bool TryApplyPendingSelection() {
		if (str.IsNullOrWhiteSpace(PendingSelectId)) {
			return false;
		}

		var meta = Sessions.FirstOrDefault(one => one.Id == PendingSelectId);
		PendingSelectId = "";
		if (meta is null) {
			return false;
		}
		SelectedSession = meta;
		Cwd = str.IsNullOrWhiteSpace(meta.Cwd) ? Cwd : meta.Cwd;
		StatusText = Todo.I18n($"當前會話：{TitleOf(meta)}");
		SessionsChanged?.Invoke();
		return true;
	}

	[Doc("清單重讀後若有指定的會話 id 就選中它；Activate 為真時通知對話區開啟。回傳是否找到並選中。")]
	private partial bool TrySelectPreferred(str PreferredSessId, bool Activate) {
		if (str.IsNullOrWhiteSpace(PreferredSessId)) {
			return false;
		}
		var preferred = Sessions.FirstOrDefault(one => one.Id == PreferredSessId);
		if (preferred is null) {
			return false;
		}
		if (Activate) {
			ActivateSession(preferred);
			return true;
		}
		SelectedSession = preferred;
		Cwd = str.IsNullOrWhiteSpace(preferred.Cwd) ? Cwd : preferred.Cwd;
		StatusText = Todo.I18n($"當前會話：{TitleOf(preferred)}");
		SessionsChanged?.Invoke();
		return true;
	}

	public partial void RefreshCfg() {
		LoadCfg();
		StatusText = IsReady
			? Todo.I18n("設定已更新")
			: Todo.I18n("未就緒：會話服務尚未註冊");
	}

	public partial void ActivateSession(SessMeta Meta) {
		SelectedSession = Meta;
		Cwd = str.IsNullOrWhiteSpace(Meta.Cwd) ? Cwd : Meta.Cwd;
		StatusText = Todo.I18n($"當前會話：{TitleOf(Meta)}");
		// 同步左側清單的選中項；否則程式化選中（載入、新建）只改 Vm、不動 ListBox。
		SessionsChanged?.Invoke();
		SessionActivated?.Invoke(Meta.Id);
	}

	public partial async Task<nil> Load(CT Ct) {
		await LoadCore(Ct, "", false);
		return NIL;
	}

	[Doc($$"""
	載入會話清單的共用實現。
	#Prm[{{nameof(PreferredSessId)}}][要優先選中的會話 id；空串表示沿用既有選中／待選規則。]
	#Prm[{{nameof(ActivatePreferred)}}][找到指定會話時是否通知對話區開啟。]
	""")]
	private partial async Task<nil> LoadCore(CT Ct, str PreferredSessId, bool ActivatePreferred) {
		if (Store is null) {
			StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
			return NIL;
		}

		try {
			// 1: 讀清單。存儲本身是非同步的，故這裡直接 await；
			//    Avalonia 的 UI 線程有同步上下文，續體會回到 UI 線程，集合更新是安全的。
			var list = await Store.List(Ct);

			// 1.5: 工作區註冊表一次性遷移（新功能首次升級）：既有會話的 cwd 若尚未有註冊表，
			//      就把存在的目錄補註冊為工作區；註冊表已存在（含使用者已刪成空）時不重註冊。
			if (Workspaces is not null) {
				try {
					await Workspaces.SeedIfFreshAsync(list.Select(one => one.Cwd), Ct);
				}
				catch (OperationCanceledException) {
					throw;
				}
				catch (Exception ex) {
					// 遷移失敗不該擋住會話清單載入；下次啟動會再試。
					AppLog.Warn($"[VmMain] 工作區註冊表遷移失敗：{ex.Message}");
				}
			}

			// 2: 整批替換。先清再填，避免舊會話與新清單交錯。
			Sessions.Clear();
			foreach (var meta in list) {
				Sessions.Add(meta);
			}
			SessionsChanged?.Invoke();

			// 3: 有指定要選中的會話（新建／分叉）時，一次選中並通知對話區，避免先選第一個再覆蓋。
			if (TrySelectPreferred(PreferredSessId, ActivatePreferred)) {
				return NIL;
			}

			// 4: 選中項若已不存在就退回第一個；一個會話都沒有時清空狀態。
			var current = SelectedSession is null
				? null
				: Sessions.FirstOrDefault(one => one.Id == SelectedSession.Id);
			if (current is not null) {
				StatusText = Todo.I18n($"已載入 {Sessions.Count} 個會話");
				TryApplyPendingSelection();
				return NIL;
			}

			// 5: 有待選中的新會話時先套用它，避免先自動選第一個、再被覆蓋。
			if (TryApplyPendingSelection()) {
				// 刪除當前會話後，清單已重讀；這時才把對話區切到下一個。
				if (ActivateAfterDelete) {
					ActivateAfterDelete = false;
					if (SelectedSession is not null) {
						SessionActivated?.Invoke(SelectedSession.Id);
					}
				}
				return NIL;
			}
			if (Sessions.Count > 0) {
				ActivateSession(Sessions[0]);
			} else {
				SelectedSession = null;
				StatusText = Todo.I18n("尚無會話");
			}
			return NIL;
		} catch (Exception ex) {
			HandleErr(ex);
			return NIL;
		}
	}

	public partial void OnSessionSwitched(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}

		// 1: 已在清單裡：只換選中項，不觸發 `SessionActivated`（對話區已經切過去了，
		//    再呼叫一次會變成兩邊互相打開）。
		var meta = Sessions.FirstOrDefault(one => one.Id == SessId);
		if (meta is not null) {
			SelectedSession = meta;
			Cwd = str.IsNullOrWhiteSpace(meta.Cwd) ? Cwd : meta.Cwd;
			StatusText = Todo.I18n($"當前會話：{TitleOf(meta)}");
			SessionsChanged?.Invoke();
			return;
		}

		// 2: 新會話還沒進清單（fork／重新生成剛建立）：記下 id，重讀後再選。
		PendingSelectId = SessId;
		Reload();
	}

	public partial void OnSessionMetaChanged(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}
		Fire(OnSessionMetaChangedAsync(SessId, default));
	}

	public partial async Task<nil> OnSessionMetaChangedAsync(str SessId, CT Ct) {
		if (Store is null) {
			return NIL;
		}
		try {
			// 選中的就是被改的會話時，以同一 id 重讀並保持選中；否則只重讀清單不搶選中。
			if (str.Equals(SelectedSession?.Id, SessId, StringComparison.Ordinal)) {
				await LoadCore(Ct, SessId, false);
			} else {
				await LoadCore(Ct, "", false);
			}
		} catch (Exception ex) {
			HandleErr(ex);
		}
		return NIL;
	}

	public partial void OnSessionDeleted(str SessId) {
		Fire(OnSessionDeletedAsync(SessId, default));
	}

	public partial async Task<nil> OnSessionDeletedAsync(str SessId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return NIL;
		}

		// 1: 以舊清單決定「下一個」；刪掉最後一個就回到開頭。
		var index = -1;
		for (var i = 0; i < Sessions.Count; i++) {
			if (Sessions[i].Id == SessId) {
				index = i;
				break;
			}
		}
		var next = index >= 0 && Sessions.Count > 1
			? Sessions[(index + 1) % Sessions.Count]
			: null;

		// 2: 清掉選中項，重讀後由 pending 選中；再通知對話區開啟。
		PendingSelectId = next?.Id ?? "";
		ActivateAfterDelete = next is not null;
		SelectedSession = null;
		await Load(Ct);
		return NIL;
	}

	public partial async Task<nil> NewSessionAsync(CT Ct) {
		return await NewSessionAtAsync(null, Ct);
	}

	private partial async Task<nil> NewSessionAtAsync(str? Cwd, CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}

		try {
			// 1: 決定工作目錄。指定了就用指定的；沒指定時看配置有沒有默認目錄。
			//    配置也沒有 → 彈資料夾選擇器讓使用者挑（新建工作區），
			//    不再退回 exe 目錄——把 bin\Debug 當工作區是部署錯，不是合理默認。
			var targetCwd = str.IsNullOrWhiteSpace(Cwd) ? ResolveCwd() : Cwd;
			if (str.IsNullOrWhiteSpace(targetCwd)) {
				var picked = await PickFolderOrReport(Ct);
				if (picked is null) {
					return NIL;
				}
				targetCwd = picked;
			}

			// 2: 註冊工作區（已註冊則冪等），再建會話；時間與 id 由存儲層補。
			if (Workspaces is { } workspaces) {
				var registered = await workspaces.RegisterAsync(targetCwd, null, Ct);
				targetCwd = registered.Path;
			}
			var meta = await Agent.CreateSess(targetCwd, SelectedModel, Ct);

			// 3: 重讀清單並直接選中新建的會話；LoadCore 的指定會話路徑只開啟一次對話區。
			await LoadCore(Ct, meta.Id, true);
			if (SelectedSession?.Id == meta.Id) {
				StatusText = Todo.I18n($"已新建會話：{TitleOf(meta)}");
			}
			return NIL;
		} catch (Exception ex) {
			HandleErr(ex);
			return NIL;
		}
	}

	public partial void NewWorkspace() {
		Fire(NewWorkspaceAsync(default));
	}

	public partial async Task<nil> NewWorkspaceAsync(CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		// 新建工作區＝選一個目錄＋把第一個會話建在裡面。
		// 選擇器回 null（取消／不支援）時已由 PickFolderOrReport 寫狀態列與日誌。
		var picked = await PickFolderOrReport(Ct);
		if (picked is null) {
			return NIL;
		}
		return await NewSessionAtAsync(picked, Ct);
	}

	[Doc("從可替換的 PickFolder 取得目錄，並報告取消／不支援；回傳規整後的絕對路徑或 null。")]
	private partial async Task<str?> PickFolderOrReport(CT Ct) {
		var picker = PickFolder;
		if (picker is null) {
			StatusText = Todo.I18n("此環境不支援資料夾選擇器");
			AppLog.Warn("[VmMain] 資料夾選擇器未注入（環境不支援）");
			return null;
		}
		try {
			var picked = await picker(Ct);
			if (str.IsNullOrWhiteSpace(picked)) {
				StatusText = Todo.I18n("已取消選擇資料夾");
				AppLog.Debug("[VmMain] 資料夾選擇已取消");
				return null;
			}
			// 選出來的是目錄路徑；規整絕對路徑，讓側欄分組鍵穩定。
			return System.IO.Path.GetFullPath(picked.Trim());
		} catch (OperationCanceledException) {
			StatusText = Todo.I18n("已取消選擇資料夾");
			AppLog.Debug("[VmMain] 資料夾選擇已取消");
			return null;
		} catch (Exception ex) {
			HandleErr(ex);
			return null;
		}
	}

	private partial void LoadCfg() {
		// 1: 全局配置讀者；容器沒注入時退回進程配置門面。
		ICfgReader baseReader = Cfg ?? (ICfgReader?)CfgAccessor ?? new LayeredCfgAccessor();
		var configuredCwd = baseReader.Get(KeysAppCfg.Cwd);
		// 2: 模型目錄要吃「工作目錄優先」的有效配置（與 VmChat 的 LoadModels 同一條路）。
		var effectiveReader = CfgResolver?.ForCwd(configuredCwd) ?? baseReader;
		Models.Clear();
		foreach (var one in ModelCatalog.Flatten(ModelCatalog.Load(effectiveReader))) {
			var modelRef = ModelEntryRef.Of(one);
			if (str.IsNullOrWhiteSpace(modelRef)
				|| Models.Any(x => str.Equals(ModelEntryRef.Of(x), modelRef, StringComparison.Ordinal))) {
				continue;
			}
			Models.Add(one);
		}

		// 3: 選中模型按完整引用（供應商/模型id）比對；退裸 id、再退顯示名，兼容舊配置。
		var configuredModel = effectiveReader.Get(KeysAppCfg.Model);
		var match = Models.FirstOrDefault(x => str.Equals(ModelEntryRef.Of(x), configuredModel, StringComparison.Ordinal))
			?? Models.FirstOrDefault(x => str.Equals(x.Id, configuredModel, StringComparison.Ordinal))
			?? Models.FirstOrDefault(x => str.Equals(x.Name, configuredModel, StringComparison.Ordinal));
		SelectedModelEntry = match ?? Models.FirstOrDefault();
		if (match is null && !str.IsNullOrWhiteSpace(configuredModel)) {
			// 配置引用不在目錄裡（例如供應商尚未配置）：保留原文交由引擎解析，不偽造條目。
			if (!str.Equals(SelectedModel, configuredModel, StringComparison.Ordinal)) {
				SelectedModel = configuredModel;
			}
		} else {
			var selectedRef = SelectedModelEntry is null ? "" : ModelEntryRef.Of(SelectedModelEntry);
			if (!str.Equals(SelectedModel, selectedRef, StringComparison.Ordinal)) {
				SelectedModel = selectedRef;
			}
		}

		// 4: 權限模式。配置只認 `full`／`readonly`，其他值退回完全權限。
		var mode = baseReader.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(mode, PermReadOnly, StringComparison.OrdinalIgnoreCase);

		// 5: 工作目錄；空串表示由 ResolveCwd 在建立會話時再決定。
		Cwd = configuredCwd;
	}

	private partial void WriteCfg<T>(Tsinswreng.CsKeyNode.IKeyNode<T> Key, T Value) {
		try {
			// 寫入只落可寫源；沒有可寫源時不寫，不拋。
			CfgAccessor?.SetNoSave(Key, Value);
		} catch (Exception) {
			// 配置尚未 Setup 或存檔失敗不該讓 UI 命令崩掉；下一次保存還會再試。
		}
	}

	private partial str ResolveCwd() {
		// 配置的默認工作目錄；沒有就回空串，由呼叫方彈資料夾選擇器。
		// 舊版曾退回應用儲存區（exe 目錄）——那會把 bin\Debug 變成工作區，
		// 每個新建會話的工具都在建置輸出裡跑，屬部署事故而非合理默認，已廢除。
		if (!str.IsNullOrWhiteSpace(Cwd)) {
			return Cwd;
		}
		return "";
	}

	private static partial str TitleOf(SessMeta Meta) {
		return str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
	}

	protected override partial void HandleErr(Exception Ex) {
		// 所有由 Fire 啟動的主窗體例外都經這裡；先留日誌再顯示，否則關窗後無從追查。
		AppLog.Warn($"[VmMain] {Ex}");
		StatusText = Todo.I18n($"錯誤：{Ex.Message}");
	}

	[Doc("從全域容器取服務；未初始化或未註冊時回 null。")]
	static T? TryGetSvc<T>() where T : class {
		try {
			return Di.SvcProvider.GetService<T>();
		} catch (Exception) {
			return null;
		}
	}
}


public partial class VmMain {
	public partial str TitleText {
		get {
			return str.IsNullOrWhiteSpace(SelectedSession?.Title)
				? Todo.I18n("新對話")
				: SelectedSession!.Title;
		}
	}

	public partial str SubagentText => Todo.I18n($"子智能體 {SubagentCount}");

	public partial str JobText => Todo.I18n("▣ 0");

	public partial str QuotaText {
		get {
			var limit = QuotaLimit <= 0 ? "∞" : QuotaLimit.ToString();
			return Todo.I18n($"配額 {QuotaUsed}/{limit}");
		}
	}

	public partial bool IsChatTab => ActiveTab == ETab.Chat;

	public partial bool IsTrailTab => ActiveTab == ETab.Trail;

	public partial void SelectTab(ETab Tab) {
		ActiveTab = Tab;
	}
}


