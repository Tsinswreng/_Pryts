namespace Pryts.Test.Ui;

using System.Runtime.CompilerServices;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Client.Infra.Workspace;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Views.Main;
using Pryts.Ui.Views.SessionList;
using Tsinswreng.CsTreeTest;

// 實現文件：只放主窗體與會話清單用例的實現，聲明見 TestMainVm.cs。
public partial class TestUi {
	public partial void RegisterMainVm() {
		this.AddTestCase(nameof(MainVm_Load_PopulatesAndSelectsFirst), MainVm_Load_PopulatesAndSelectsFirst!);
		this.AddTestCase(nameof(MainVm_NewSession_AddsAndSelects), MainVm_NewSession_AddsAndSelects!);
		this.AddTestCase(nameof(MainVm_NotReady_ShowsNotReady), MainVm_NotReady_ShowsNotReady!);
		this.AddTestCase(nameof(MainVm_TogglePerm_UpdatesText), MainVm_TogglePerm_UpdatesText!);
		this.AddTestCase(nameof(SessionList_SelectSilently_DoesNotOpen), SessionList_SelectSilently_DoesNotOpen!);
		this.AddTestCase(nameof(MainVm_OnSessionSwitched_UpdatesSelection), MainVm_OnSessionSwitched_UpdatesSelection!);
		this.AddTestCase(nameof(SessionList_SelectById_ReloadsWhenMissing), SessionList_SelectById_ReloadsWhenMissing!);
		this.AddTestCase(nameof(SessionList_Delete_CurrentNotifies), SessionList_Delete_CurrentNotifies!);
		this.AddTestCase(nameof(SessionList_Delete_NonCurrentReloads), SessionList_Delete_NonCurrentReloads!);
		this.AddTestCase(nameof(MainVm_DeleteCurrent_SelectsNext), MainVm_DeleteCurrent_SelectsNext!);
		this.AddTestCase(nameof(MainVm_ModelNameAndId_UsesId), MainVm_ModelNameAndId_UsesId!);
		this.AddTestCase(nameof(MainVm_NewSession_ActivatesOnce), MainVm_NewSession_ActivatesOnce!);
		this.AddTestCase(nameof(MainVm_NewSession_PickerUsedWhenNoCwd), MainVm_NewSession_PickerUsedWhenNoCwd!);
		this.AddTestCase(nameof(MainVm_NewSession_PickerCancel_ShowsStatus), MainVm_NewSession_PickerCancel_ShowsStatus!);
		this.AddTestCase(nameof(MainVm_NewSession_PickerUnsupported_ShowsStatus), MainVm_NewSession_PickerUnsupported_ShowsStatus!);
		this.AddTestCase(nameof(MainVm_NewWorkspace_RegistersAndCreates), MainVm_NewWorkspace_RegistersAndCreates!);
		this.AddTestCase(nameof(MainVm_OnSessionMetaChanged_UpdatesMeta), MainVm_OnSessionMetaChanged_UpdatesMeta!);
		this.AddTestCase(nameof(SessionList_DeleteWorkspace_UnregistersKeepsSessions), SessionList_DeleteWorkspace_UnregistersKeepsSessions!);
		this.AddTestCase(nameof(MainVm_FeedStat_AccumulatesAndFormats), MainVm_FeedStat_AccumulatesAndFormats!);
		this.AddTestCase(nameof(MainVm_SelectedModel_UsesProviderRef), MainVm_SelectedModel_UsesProviderRef!);
		this.AddTestCase(nameof(MainVm_LoadCfg_UsesProviderCatalog), MainVm_LoadCfg_UsesProviderCatalog!);
		this.AddTestCase(nameof(Projector_RegisteredWorkspaces_AndUngrouped), Projector_RegisteredWorkspaces_AndUngrouped!);
		this.AddTestCase(nameof(Projector_Search_FiltersTitleAndCwd), Projector_Search_FiltersTitleAndCwd!);
		this.AddTestCase(nameof(Projector_SortByNameAndRecent_PinsFirst), Projector_SortByNameAndRecent_PinsFirst!);
		this.AddTestCase(nameof(Projector_ArchivedExcluded), Projector_ArchivedExcluded!);
		this.AddTestCase(nameof(Projector_NoService_FallsBackToCwd), Projector_NoService_FallsBackToCwd!);
	}

	public partial async Task<nil> MainVm_Load_PopulatesAndSelectsFirst(obj? O) {
		var T = Assert.IsTrue;

		// 1: 假存儲預置兩個會話。
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp/a", Title = "第一個" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp/b", Title = "第二個" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));

		// 2: 接上視圖層會用的兩個通知。
		str? Activated = null;
		var Changed = false;
		Vm.SessionActivated = Id => Activated = Id;
		Vm.SessionsChanged = () => Changed = true;

		await Vm.Load(CancellationToken.None);

		T(Vm.Sessions.Count == 2, $"應載入 2 個會話，實際 {Vm.Sessions.Count}");
		T(Vm.SelectedSession?.Id == "s1", $"應選中第一個，實際 {Vm.SelectedSession?.Id}");
		T(Activated == "s1", $"應通知對話區開啟 s1，實際 {Activated}");
		T(Changed, "應發出清單變更通知");
		T(Vm.StatusText.Contains("當前會話"), $"狀態列應顯示當前會話，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_AddsAndSelects(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Agent = new FakeAgentSvc(Store);
		var Vm = VmMain.Mk(Store, Agent);
		await Vm.Load(CancellationToken.None);
		Vm.Cwd = "/tmp/base";
		Vm.SelectedModel = "deepseek-chat";

		await Vm.NewSessionAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, $"存儲應有 1 個會話，實際 {Store.Metas.Count}");
		T(Vm.Sessions.Count == 1, $"清單應有 1 個會話，實際 {Vm.Sessions.Count}");
		T(!str.IsNullOrWhiteSpace(Vm.SelectedSession?.Id), "應選中新建的會話");
		T(Agent.LastCwd == "/tmp/base", $"應使用會話指定的工作目錄，實際 {Agent.LastCwd}");
		T(Agent.LastModel == "deepseek-chat", $"應帶上選中的模型，實際 {Agent.LastModel}");
		T(Vm.StatusText.Contains("已新建會話"), $"狀態列應說明已新建，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NotReady_ShowsNotReady(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmMain.Mk(null, null);

		T(!Vm.IsReady, "沒有服務時不該宣稱就緒");
		T(Vm.StatusText.Contains("未就緒"), $"狀態列應顯示未就緒，實際：{Vm.StatusText}");

		// 沒有存儲時 Load 應是空操作，不得拋出。
		await Vm.Load(CancellationToken.None);
		T(Vm.Sessions.Count == 0, "不該憑空生成會話");
		return NIL;
	}

	public partial Task<nil> MainVm_TogglePerm_UpdatesText(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		var Before = Vm.IsReadOnly;

		Vm.TogglePerm();

		T(Vm.IsReadOnly != Before, "權限模式應被翻轉");
		T(Vm.PermText.Contains(Vm.IsReadOnly ? "只讀" : "完全"), $"顯示文字應跟著變，實際：{Vm.PermText}");
		return Task.FromResult<nil>(NIL);
	}

	public partial async Task<nil> MainVm_OnSessionSwitched_UpdatesSelection(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		await Vm.Load(CancellationToken.None);

		str? Activated = null;
		var Changed = false;
		Vm.SessionActivated = Id => Activated = Id;
		Vm.SessionsChanged = () => Changed = true;

		Vm.OnSessionSwitched("s2");

		T(Vm.SelectedSession?.Id == "s2", $"應選中 s2，實際 {Vm.SelectedSession?.Id}");
		T(Changed, "應通知清單同步");
		T(Activated is null, "對話區已經切過去了，不該再回呼開啟");
		return NIL;
	}

	public partial Task<nil> SessionList_SelectById_ReloadsWhenMissing(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmSessionList.Mk();
		Vm.Sessions.Add(new SessMeta { Id = "s1" });
		var Opened = 0;
		var Reloaded = false;
		Vm.OnOpen = _ => Opened++;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.SelectById("s1");
		T(Vm.Selected?.Id == "s1", "應選中 s1");
		T(Opened == 0, "程式化選中不該回呼");
		T(!Reloaded, "找到時不該重載");

		Vm.SelectById("missing");
		T(Reloaded, "找不到時應要求重載");
		return Task.FromResult<nil>(NIL);
	}

	public partial async Task<nil> SessionList_Delete_CurrentNotifies(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmSessionList.Mk();
		Vm.Store = Store;
		Vm.Sessions.Add(Store.Metas[0]);
		Vm.Sessions.Add(Store.Metas[1]);
		Vm.Selected = Store.Metas[1];
		str? Deleted = null;
		var Reloaded = false;
		Vm.SessionDeleted = Id => Deleted = Id;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.RequestDelete(Store.Metas[1]);
		T(Vm.IsConfirmingDelete, "應打開二次確認");
		T(Vm.DeleteConfirmText.Contains("s2"), $"確認文字應帶會話，實際：{Vm.DeleteConfirmText}");

		await Vm.ConfirmDeleteAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, "存儲應刪掉一個會話");
		T(Deleted == "s2", $"刪除當前會話應通知主窗體，實際：{Deleted}");
		T(!Reloaded, "當前會話由主窗體接手切換，不該只重讀");
		T(!Vm.IsConfirmingDelete, "確認面板應收起");
		return NIL;
	}

	public partial async Task<nil> SessionList_Delete_NonCurrentReloads(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmSessionList.Mk();
		Vm.Store = Store;
		Vm.Sessions.Add(Store.Metas[0]);
		Vm.Sessions.Add(Store.Metas[1]);
		Vm.Selected = Store.Metas[1];
		str? Deleted = null;
		var Reloaded = false;
		Vm.SessionDeleted = Id => Deleted = Id;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.RequestDelete(Store.Metas[0]);
		await Vm.ConfirmDeleteAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, "存儲應刪掉一個會話");
		T(Deleted is null, "刪非當前會話不該通知切換");
		T(Reloaded, "應重讀清單");
		return NIL;
	}

	public partial async Task<nil> MainVm_DeleteCurrent_SelectsNext(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s3", Cwd = "/tmp" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		await Vm.Load(CancellationToken.None);
		Vm.ActivateSession(Store.Metas[0]);

		str? Activated = null;
		Vm.SessionActivated = Id => Activated = Id;
		await Vm.OnSessionDeletedAsync("s1", CancellationToken.None);

		T(Vm.SelectedSession?.Id == "s2", $"應選中下一個 s2，實際 {Vm.SelectedSession?.Id}");
		T(Activated == "s2", $"對話區應切到 s2，實際 {Activated}");
		return NIL;
	}

	public partial Task<nil> SessionList_SelectSilently_DoesNotOpen(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmSessionList.Mk();
		var First = new SessMeta { Id = "s1", Title = "第一個" };
		var Second = new SessMeta { Id = "s2", Title = "第二個" };
		Vm.Sessions.Add(First);
		Vm.Sessions.Add(Second);

		SessMeta? Opened = null;
		Vm.OnOpen = Meta => Opened = Meta;

		// 1: 程式化選中不應回呼。
		Vm.SelectSilently("s1");
		T(Vm.Selected?.Id == "s1", $"應選中 s1，實際 {Vm.Selected?.Id}");
		T(Opened is null, "程式化選中不該觸發開啟回呼");

		// 2: 使用者選中（直接設屬性）才回呼。
		Vm.Selected = Second;
		T(Opened?.Id == "s2", $"使用者選中應觸發回呼，實際 {Opened?.Id}");
		return Task.FromResult<nil>(NIL);
	}
	public partial async Task<nil> MainVm_ModelNameAndId_UsesId(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Agent = new FakeAgentSvc(Store);
		var Vm = VmMain.Mk(Store, Agent);
		Vm.Cwd = "/tmp/model-test";
		Vm.Models.Clear();
		var Entry = new ModelEntry { Id = "model-id-1", Name = "Display Name" };
		Vm.Models.Add(Entry);
		Vm.SelectedModelEntry = Entry;

		T(Vm.SelectedModel == "model-id-1", $"選中值應取 Id，實際：{Vm.SelectedModel}");
		T(Vm.SelectedModelEntry?.Name == "Display Name", "下拉應保留 Name");

		await Vm.NewSessionAsync(CancellationToken.None);
		T(Agent.LastModel == "model-id-1", $"請求應帶 Id，實際：{Agent.LastModel}");
		T(Store.Metas.Count == 1 && Store.Metas[0].Model == "model-id-1", "會話中繼資料應存 Id");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_ActivatesOnce(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		var agent = new FakeAgentSvc(store);
		var vm = VmMain.Mk(store, agent);
		var activated = new List<str>();
		vm.SessionActivated = id => activated.Add(id);
		vm.Cwd = "/tmp/once";

		await vm.NewSessionAsync(CancellationToken.None);

		T(activated.Count == 1, $"新建會話只該開啟一次，實際 {activated.Count} 次");
		T(activated.Count == 1 && activated[0] == vm.SelectedSession?.Id, "開啟的 id 應是新建的會話");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_PickerUsedWhenNoCwd(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		var agent = new FakeAgentSvc(store);
		var vm = VmMain.Mk(store, agent);
		vm.Cwd = "";
		var picked = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-picked-session");
		vm.PickFolder = _ => Task.FromResult<str?>(picked);

		await vm.NewSessionAsync(CancellationToken.None);

		T(store.Metas.Count == 1, $"應創建 1 個會話，實際 {store.Metas.Count}");
		T(agent.LastCwd == System.IO.Path.GetFullPath(picked), $"應使用選擇的目錄，實際 {agent.LastCwd}");
		T(vm.StatusText.Contains("已新建會話"), $"狀態列應說明已新建，實際：{vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_PickerCancel_ShowsStatus(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		var agent = new FakeAgentSvc(store);
		var vm = VmMain.Mk(store, agent);
		vm.Cwd = "";
		vm.PickFolder = _ => Task.FromResult<str?>(null);

		await vm.NewSessionAsync(CancellationToken.None);

		T(store.Metas.Count == 0, "取消選擇器不該創建會話");
		T(vm.StatusText.Contains("取消"), $"狀態列應提示已取消，實際：{vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_PickerUnsupported_ShowsStatus(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		var agent = new FakeAgentSvc(store);
		var vm = VmMain.Mk(store, agent);
		vm.Cwd = "";
		vm.PickFolder = null;

		await vm.NewSessionAsync(CancellationToken.None);

		T(store.Metas.Count == 0, "沒有選擇器時不該創建會話");
		T(vm.StatusText.Contains("不支援"), $"狀態列應提示不支援，實際：{vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewWorkspace_RegistersAndCreates(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		var agent = new FakeAgentSvc(store);
		var vm = VmMain.Mk(store, agent);
		var workspaces = new FakeWorkspaceSvc();
		vm.Workspaces = workspaces;
		var picked = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-new-workspace");
		var full = System.IO.Path.GetFullPath(picked);
		vm.PickFolder = _ => Task.FromResult<str?>(picked);

		await vm.NewWorkspaceAsync(CancellationToken.None);

		T(workspaces.Items.Any(x => x.Path == full), $"應註冊選中的目錄，實際清單：{string.Join(",", workspaces.Items.Select(x => x.Path))}");
		T(agent.LastCwd == full, $"第一個會話應建在選中目錄，實際 {agent.LastCwd}");
		T(store.Metas.Count == 1, $"應創建 1 個會話，實際 {store.Metas.Count}");
		T(vm.SelectedSession?.Id == store.Metas.FirstOrDefault()?.Id, "應選中新建的會話");
		T(vm.StatusText.Contains("已新建會話"), $"狀態列應說明已新建，實際：{vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_OnSessionMetaChanged_UpdatesMeta(obj? O) {
		var T = Assert.IsTrue;
		var store = new FakeSessionStore();
		store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp/a", Title = "舊" });
		var vm = VmMain.Mk(store, new FakeAgentSvc(store));
		await vm.Load(CancellationToken.None);
		var activated = 0;
		vm.SessionActivated = _ => activated++;

		// 模擬 /cwd：存儲裡被換成新的 meta，Vm 舊資料必須靠通知重讀。
		store.Metas[0] = new SessMeta { Id = "s1", Cwd = "/tmp/b", Title = "新" };
		await vm.OnSessionMetaChangedAsync("s1", CancellationToken.None);

		T(vm.SelectedSession?.Id == "s1", "選中會話不應改變");
		T(vm.SelectedSession?.Cwd == "/tmp/b", $"選中 meta 應更新為新 Cwd，實際 {vm.SelectedSession?.Cwd}");
		T(vm.Sessions.Count == 1 && vm.Sessions[0].Cwd == "/tmp/b", "清單應換成新的 meta");
		T(vm.Cwd == "/tmp/b", $"VmMain.Cwd 應同步，實際 {vm.Cwd}");
		T(activated == 0, "中繼資料更新不該重新開啟對話區");
		return NIL;
	}

	public partial async Task<nil> SessionList_DeleteWorkspace_UnregistersKeepsSessions(obj? O) {
		var T = Assert.IsTrue;
		var workspaces = new FakeWorkspaceSvc();
		var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-delete-workspace");
		var full = System.IO.Path.GetFullPath(path);
		await workspaces.RegisterAsync(full, null, CancellationToken.None);
		var vm = VmSessionList.Mk();
		vm.Workspaces = workspaces;
		var changed = 0;
		vm.WorkspacesChanged = () => changed++;
		var store = new FakeSessionStore();
		store.Metas.Add(new SessMeta { Id = "s1", Cwd = full, Title = "留在未分組" });
		vm.Store = store;
		vm.Sessions.Add(store.Metas[0]);

		vm.RequestDeleteWorkspace(full);
		T(vm.IsConfirmingDeleteWorkspace, "應先開二次確認");
		T(vm.DeleteWorkspaceConfirmText.Contains("只移除工作區註冊"), "確認文字應說明只移除註冊");
		T(workspaces.Items.Count == 1, "確認前不該移除");
		T(vm.Sessions.Count == 1, "確認前不該動會話");

		await vm.ConfirmDeleteWorkspaceAsync(CancellationToken.None);

		T(workspaces.Items.Count == 0, "確認後應移除註冊");
		T(changed >= 1, "工作區變更要通知側欄重建");
		T(vm.Sessions.Count == 1, "刪工作區不該刪會話");
		T(store.Metas.Count == 1, "刪工作區不該動存儲");
		T(!vm.IsConfirmingDeleteWorkspace, "確認面板應收起");
		T(vm.StatusText.Contains("已刪除工作區"), $"狀態列應提示已刪除，實際：{vm.StatusText}");
		return NIL;
	}

	public partial Task<nil> MainVm_FeedStat_AccumulatesAndFormats(obj? O) {
		var T = Assert.IsTrue;
		var vm = VmMain.Mk(null, null);
		vm.FeedStat(new SessEv { Type = ESessEvType.TurnStart, Ts = 1000 });
		vm.FeedStat(new SessEv { Type = ESessEvType.AssistantMsg, Ts = 2000 });
		vm.FeedStat(new SessEv {
			Type = ESessEvType.Usage,
			Ts = 3000,
			InTokens = 1000,
			OutTokens = 500,
			CacheHitTokens = 250,
		});
		vm.RefreshStats();

		T(vm.TurnStepsText.Contains("1 輪 1 步"), $"應累加輪數與步數，實際：{vm.TurnStepsText}");
		T(vm.UsageText.Contains("1.5K"), $"應格式化總 token，實際：{vm.UsageText}");
		T(vm.UsageText.Contains("25%"), $"應算快取命中率，實際：{vm.UsageText}");
		return Task.FromResult<nil>(NIL);
	}

	public partial Task<nil> MainVm_SelectedModel_UsesProviderRef(obj? O) {
		var T = Assert.IsTrue;
		var vm = VmMain.Mk(null, null);
		var entry = new ModelEntry { Id = "m1", Name = "Model 1", Provider = "p1" };
		vm.Models.Add(entry);

		vm.SelectedModelEntry = entry;
		T(vm.SelectedModel == "p1/m1", $"選中條目應寫完整引用，實際：{vm.SelectedModel}");

		vm.SelectedModel = "p1/m1";
		T(vm.SelectedModelEntry?.Provider == "p1", "完整引用應找回供應商條目");

		vm.SelectedModel = "m1";
		T(vm.SelectedModel == "p1/m1", $"裸 id 應收斂到完整引用，實際：{vm.SelectedModel}");
		return Task.FromResult<nil>(NIL);
	}

	public partial Task<nil> MainVm_LoadCfg_UsesProviderCatalog(obj? O) {
		var T = Assert.IsTrue;
		var cfg = new FakeCfgReader();
		cfg.Values["Providers"] = Client.SettingsTestKit.JsonToDict("""
			{
			  "p1": { "baseUrl": "https://p1.test", "models": [ { "id": "m1", "name": "M One" } ] },
			  "p2": { "baseUrl": "https://p2.test", "models": [ { "id": "m2", "name": "M Two" }, { "id": "m3", "name": "M Three" } ] }
			}
			""")!;
		cfg.Values["DefaultProvider"] = "p1";
		cfg.Values["Model"] = "p2/m3";
		cfg.Values["Cwd"] = "/tmp/cfg";
		var vm = VmMain.Mk(null, null);
		vm.Cfg = cfg;
		vm.RefreshCfg();

		T(vm.Models.Count == 3, $"應攤平 3 個模型，實際 {vm.Models.Count}");
		T(vm.Models.Any(x => x.Provider == "p2" && x.Id == "m3"), "模型條目應保留供應商");
		T(vm.SelectedModel == "p2/m3", $"應按完整引用選中，實際：{vm.SelectedModel}");
		T(vm.SelectedModelEntry?.Id == "m3", $"選中條目應是 m3，實際：{vm.SelectedModelEntry?.Id}");
		return Task.FromResult<nil>(NIL);
	}
}

[Doc("內存版會話存儲；只實作 ViewModel 會用到的 List／Create。")]
public sealed class FakeSessionStore : ISessionStore {
	[Doc("全部會話。")]
	public List<SessMeta> Metas {get;} = [];

	[Doc("按 id 的事件日誌；本組測試不驗日誌。")]
	public Dictionary<str, List<SessEv>> Evs {get;} = new(StringComparer.Ordinal);

	public Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		if (str.IsNullOrWhiteSpace(Meta.Id)) {
			Meta.Id = Guid.NewGuid().ToString("N");
		}
		Metas.Add(Meta);
		return Task.FromResult(Meta);
	}

	public Task<IList<SessMeta>> List(CT Ct) {
		return Task.FromResult<IList<SessMeta>>(Metas.ToList());
	}

	public Task<SessMeta?> Get(str SessId, CT Ct) {
		return Task.FromResult(Metas.FirstOrDefault(One => One.Id == SessId));
	}

	public Task Delete(str SessId, CT Ct) {
		Metas.RemoveAll(One => One.Id == SessId);
		Evs.Remove(SessId);
		return Task.CompletedTask;
	}

	public Task UpdateMeta(SessMeta Meta, CT Ct) {
		var Index = Metas.FindIndex(One => One.Id == Meta.Id);
		if (Index >= 0) {
			Metas[Index] = Meta;
		}
		return Task.CompletedTask;
	}

	public Task Append(str SessId, SessEv Ev, CT Ct) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			List = [];
			Evs[SessId] = List;
		}
		List.Add(Ev);
		return Task.CompletedTask;
	}

	public Task<IList<AttachmentRef>> AppendAttachments(
		str SessId
		,IList<ImgIn> Images
		,CT Ct
	) {
		var R = new List<AttachmentRef>(Images.Count);
		for (var i = 0; i < Images.Count; i++) {
			R.Add(new AttachmentRef {
				Id = $"att-{i}",
				MediaType = Images[i].MediaType,
				RelPath = $"attachments/att-{i}",
				SizeBytes = 0,
			});
		}
		return Task.FromResult<IList<AttachmentRef>>(R);
	}

	public Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		throw new FileNotFoundException(Ref.RelPath);
	}

	public async IAsyncEnumerable<SessEv> Read(
		str SessId
		,[EnumeratorCancellation] CT Ct
	) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			yield break;
		}
		foreach (var Ev in List) {
			await Task.Yield();
			yield return Ev;
		}
	}
}

[Doc("假會話服務；記下 CreateSess 的參數供斷言。")]
public sealed class FakeAgentSvc : IAgentSvc {
	[Doc("建立會話時用的存儲。")]
	public FakeSessionStore Store {get;set;}

	[Doc("最近一次 CreateSess 的工作目錄。")]
	public str LastCwd {get;set;} = "";

	[Doc("最近一次 CreateSess 的模型。")]
	public str? LastModel {get;set;}

	public FakeAgentSvc(FakeSessionStore Store) {
		this.Store = Store;
	}

	public Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		LastCwd = Cwd ?? "";
		LastModel = Model;
		return Store.Create(new SessMeta {
			Cwd = Cwd ?? "",
			Model = Model,
			Title = "",
		}, Ct);
	}

	[Doc("收到的 SetCwd 呼叫記錄：(會話 id, 新目錄)。")]
	public List<(str SessId, str Cwd)> SetCwds { get; } = [];

	public Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct) {
		return Store.Create(Seed, Ct);
	}

	public Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援排隊投遞。");
	}

	public async Task SetCwd(str SessId, str NewCwd, CT Ct) {
		// 記錄並更新中繼資料，讓 /cwd 的測試可斷言副作用。
		SetCwds.Add((SessId, NewCwd));
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is not null) {
			Meta.Cwd = NewCwd;
			await Store.UpdateMeta(Meta, Ct);
		}
	}

	public Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct) {
		return Task.FromResult<LastUserMsgLoc?>(null);
	}

	public bool IsTurnRunning(str SessId) {
		return false;
	}

	public Task? LastTitleWork => null;

	public Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 Rewind。");
	}

	public Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 RewindTurn。");
	}

	public Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 DeleteTurn。");
	}

	public Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		return Task.FromResult("end_turn");
	}

	public void Cancel(str SessId) {
	}

	public Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		var Parent = Store.Metas.FirstOrDefault(One => One.Id == SessId)
			?? throw new InvalidOperationException($"Session `{SessId}` was not found.");
		return Store.Create(new SessMeta {
			Cwd = Parent.Cwd,
			Model = Parent.Model,
			Title = Parent.Title,
			ParentId = Parent.Id,
		}, Ct);
	}

	public IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd = null) {
		return Store.Read(SessId, Ct);
	}


}

[Doc("假的配置讀者；用鍵名索引提供設定值，供 LoadCfg 測試注入。")]
public sealed class FakeCfgReader : Tsinswreng.CsCfg.ICfgReader {
	[Doc("配置鍵名稱 → 原始值。")]
	public Dictionary<str, obj?> Values {get;} = new(StringComparer.Ordinal);

	public str Name {get;set;} = "fake";

	public bool TryGet(IReadOnlyList<str> Path, out obj? Got, out Tsinswreng.CsCfg.ICfgReader? Src) {
		if (Path.Count > 0 && Values.TryGetValue(Path[^1], out Got)) {
			Src = this;
			return true;
		}
		Got = null;
		Src = null;
		return false;
	}

	public void Reload() {
	}

	public Task<nil> Reload(CT Ct) {
		return Task.FromResult<nil>(NIL);
	}
}

[Doc("假工作區服務：記憶體註冊表，變更時同步觸發 Changed，供側欄與 VmMain 測試注入。")]
public sealed class FakeWorkspaceSvc : IWorkspaceSvc {
	[Doc("已註冊的工作區。")]
	public List<Workspace> Items {get;} = [];

	[Doc("收到的註冊呼叫路徑。")]
	public List<str> RegisteredCalls {get;} = [];

	[Doc("收到的移除呼叫路徑。")]
	public List<str> UnregisteredCalls {get;} = [];

	public event Action? Changed;

	static str Normalize(str Raw) {
		return System.IO.Path.GetFullPath(Raw.Trim());
	}

	public IList<Workspace> GetAll() {
		return Items.Select(x => new Workspace { Path = x.Path, RegisteredAt = x.RegisteredAt }).ToList();
	}

	public Workspace? Find(str? Raw) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return null;
		}
		var full = Normalize(Raw);
		return Items.FirstOrDefault(x => str.Equals(x.Path, full, StringComparison.OrdinalIgnoreCase));
	}

	public bool IsRegistered(str? Raw) {
		return Find(Raw) is not null;
	}

	public bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err) {
		try {
			Full = System.IO.Path.GetFullPath(Raw?.Trim() ?? "");
			Err = null;
			return Full.Length > 0;
		} catch (Exception ex) {
			Full = "";
			Err = ex.Message;
			return false;
		}
	}

	public bool TryValidateDir(str? Raw, str? BaseDir, out str Full, out str? Err) {
		return TryNormalize(Raw, BaseDir, out Full, out Err);
	}

	public Task<Workspace> RegisterAsync(str? Raw, str? BaseDir, CT Ct) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			throw new ArgumentException("工作區路徑無效。", nameof(Raw));
		}
		var full = Normalize(Raw);
		RegisteredCalls.Add(full);
		var existing = Find(full);
		if (existing is not null) {
			return Task.FromResult(existing);
		}
		var ws = new Workspace { Path = full, RegisteredAt = 1 };
		Items.Add(ws);
		Changed?.Invoke();
		return Task.FromResult(ws);
	}

	public Task<bool> UnregisterAsync(str? Raw, CT Ct) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return Task.FromResult(false);
		}
		var full = Normalize(Raw);
		UnregisteredCalls.Add(full);
		var hit = Items.FirstOrDefault(x => str.Equals(x.Path, full, StringComparison.OrdinalIgnoreCase));
		if (hit is null) {
			return Task.FromResult(false);
		}
		Items.Remove(hit);
		Changed?.Invoke();
		return Task.FromResult(true);
	}

	public Task<nil> ReloadAsync(CT Ct) {
		Changed?.Invoke();
		return Task.FromResult<nil>(NIL);
	}

	[Doc("收到的 SeedIfFreshAsync 呼叫（每次的 cwd 清單）；假件不自動註冊。")]
	public List<IList<str>> SeedCalls {get;} = [];

	public Task<nil> SeedIfFreshAsync(IEnumerable<str> Cwds, CT Ct) {
		SeedCalls.Add(Cwds?.ToList() ?? []);
		return Task.FromResult<nil>(NIL);
	}
}
