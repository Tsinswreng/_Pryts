using Pryts.Test.Client;

namespace Pryts.Test.Config;

using Pryts.Biz.Agent;
using Pryts.Biz.Agent.Session;
using Pryts.Biz.Infra.Log;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Biz.LocalClient.Infra.I18n;
using Pryts.Biz.LocalClient.Infra.Workspace;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Ui.Chat;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.Main;
using Microsoft.Extensions.Logging;
using Tsinswreng.CsCfg;
using Tsinswreng.CsKeyNode;
using Tsinswreng.CsTreeTest;

// 實現文件：只放 TestConfigArch 的用例實現與假件，聲明見 TestConfigArch.cs。
public partial class TestConfigArch {
	public partial void RegisterWorkspace() {
		this.AddTestCase(nameof(Workspace_RegisterUnregister_Persists), Workspace_RegisterUnregister_Persists!);
		this.AddTestCase(nameof(Workspace_NormalizeAndValidate), Workspace_NormalizeAndValidate!);
		this.AddTestCase(nameof(Workspace_SeedIfFresh_FreshSeedsExisting), Workspace_SeedIfFresh_FreshSeedsExisting!);
		this.AddTestCase(nameof(Workspace_SeedIfFresh_ExistingNoReseed), Workspace_SeedIfFresh_ExistingNoReseed!);
		this.AddTestCase(nameof(Workspace_SeedIfFresh_DeletedNotRevived), Workspace_SeedIfFresh_DeletedNotRevived!);
		this.AddTestCase(nameof(Workspace_SeedIfFresh_MemoryOneShot), Workspace_SeedIfFresh_MemoryOneShot!);
		this.AddTestCase(nameof(MainVm_Load_SeedsWorkspaceRegistry), MainVm_Load_SeedsWorkspaceRegistry!);
	}

	public partial void RegisterCfg() {
		this.AddTestCase(nameof(WsCfgPolicy_Allowlist), WsCfgPolicy_Allowlist!);
		this.AddTestCase(nameof(SessCfgResolver_FiltersSecurityKeys), SessCfgResolver_FiltersSecurityKeys!);
		this.AddTestCase(nameof(SessCfgResolver_IndependentCwds), SessCfgResolver_IndependentCwds!);
		this.AddTestCase(nameof(AgentCfgSrc_CurFor_UsesCwd), AgentCfgSrc_CurFor_UsesCwd!);
	}

	public partial void RegisterCwd() {
		this.AddTestCase(nameof(CwdPath_Normalize_BaseAndTilde), CwdPath_Normalize_BaseAndTilde!);
		this.AddTestCase(nameof(Agent_SetCwd_ValidatesAndResolves), Agent_SetCwd_ValidatesAndResolves!);
		this.AddTestCase(nameof(Slash_Cwd_SwitchesRegistersAndNotifies), Slash_Cwd_SwitchesRegistersAndNotifies!);
		this.AddTestCase(nameof(Slash_Cwd_Missing_DirRejected), Slash_Cwd_Missing_DirRejected!);
		this.AddTestCase(nameof(DataPaths_UserDataUnderData), DataPaths_UserDataUnderData!);
		this.AddTestCase(nameof(VmChat_SelectModel_FullRef_NoGlobalWrite), VmChat_SelectModel_FullRef_NoGlobalWrite!);
		this.AddTestCase(nameof(VmChat_OpenSessionAsync_AwaitsModels), VmChat_OpenSessionAsync_AwaitsModels!);
		this.AddTestCase(nameof(ChatProjector_ToolResultsResolveStates), ChatProjector_ToolResultsResolveStates!);
		this.AddTestCase(nameof(ChatProjector_StaleRunningReconciled), ChatProjector_StaleRunningReconciled!);
		this.AddTestCase(nameof(VmChat_Follow_FlushesReplayTail), VmChat_Follow_FlushesReplayTail!);
		this.AddTestCase(nameof(VmChat_Follow_ReconcilesStaleRunning), VmChat_Follow_ReconcilesStaleRunning!);
	}

	[Doc("造一個臨時目錄並回傳正規化路徑；呼叫方負責刪除。")]
	static str MkTmpDir() {
		var Dir = Path.Combine(
			Path.GetTempPath(),
			"pryts-cfgarch-test",
			Guid.NewGuid().ToString("N")
		);
		Directory.CreateDirectory(Dir);
		return Dir;
	}

	static void TryDelete(str Dir) {
		try {
			if (Directory.Exists(Dir)) {
				Directory.Delete(Dir, recursive: true);
			}
		}
		catch (Exception) {
			// 清理失敗不影響斷言。
		}
	}

	public partial async Task<nil> Workspace_RegisterUnregister_Persists(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var WsA = Path.Combine(Root, "wsA");
			Directory.CreateDirectory(WsA);
			var Marker = Path.Combine(WsA, "keep.txt");
			File.WriteAllText(Marker, "keep");

			var BaseDir = new FakeBaseDir { Dir = Root };
			var Svc = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir));
			var Changed = 0;
			Svc.Changed += () => Changed++;

			// 1: 註冊後可查詢與列出。
			var Registered = await Svc.RegisterAsync(WsA, null, CT.None);
			T(Registered.Path == WsA, $"路徑應正規化為 {WsA}，實際 {Registered.Path}");
			T(Svc.IsRegistered(WsA), "註冊後 IsRegistered 應為 true");
			T(Svc.GetAll().Count == 1, $"應有 1 個工作區，實際 {Svc.GetAll().Count}");
			T(Changed == 1, $"註冊應觸發一次變更，實際 {Changed}");

			// 2: 重複註冊（帶尾分隔符）應冪等且不再觸發變更。
			var Again = await Svc.RegisterAsync(WsA + Path.DirectorySeparatorChar, null, CT.None);
			T(Again.Path == WsA, "重複註冊應回既有正規化路徑");
			T(Svc.GetAll().Count == 1, "重複註冊不應重複加入");
			T(Changed == 1, $"重複註冊不應觸發變更，實際 {Changed}");

			// 3: 新實例從持久化檔讀回同一註冊表。
			var Reloaded = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir));
			T(Reloaded.GetAll().Count == 1 && Reloaded.IsRegistered(WsA), "新實例應讀回已保存的工作區");

			// 4: 移除只移除註冊，目錄與檔案仍在。
			var Removed = await Reloaded.UnregisterAsync(WsA, CT.None);
			T(Removed, "已註冊的工作區應移除成功");
			T(!Reloaded.IsRegistered(WsA), "移除後 IsRegistered 應為 false");
			T(Directory.Exists(WsA), "移除註冊不得刪除目錄");
			T(File.Exists(Marker), "移除註冊不得刪除目錄內檔案");

			// 5: 持久化亦已更新；再移除一次回 false。
			var Fresh = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir));
			T(Fresh.GetAll().Count == 0, "移除後持久化表應為空");
			T(!await Fresh.UnregisterAsync(WsA, CT.None), "未註冊路徑移除應回 false");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> Workspace_NormalizeAndValidate(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var Sub = Path.Combine(Root, "sub");
			Directory.CreateDirectory(Sub);
			var Svc = new WorkspaceSvc();

			// 1: 相對路徑以 BaseDir 為基準、帶尾分隔符也正規化。
			T(Svc.TryValidateDir("sub", Root, out var Full, out var Err), $"存在的子目錄應通過：{Err}");
			T(CwdPath.SameDir(Full, Sub), $"應解析為 {Sub}，實際 {Full}");

			// 2: 不存在的目錄被拒絕，錯誤訊息非空。
			T(!Svc.TryValidateDir("nope", Root, out _, out var MissingErr), "不存在目錄應被拒絕");
			T(!str.IsNullOrWhiteSpace(MissingErr), "拒絕時應有錯誤訊息");

			// 3: RegisterAsync 對不存在目錄拋 ArgumentException。
			var Threw = false;
			try {
				await Svc.RegisterAsync("nope", Root, CT.None);
			}
			catch (ArgumentException) {
				Threw = true;
			}
			T(Threw, "註冊不存在目錄應拋 ArgumentException");
			T(Svc.GetAll().Count == 0, "失敗的註冊不應留下項目");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	[Doc("造一組臨時目錄、檔案儲存與工作區服務。")]
	static (str Root, FakeBaseDir BaseDir, JsonWorkspaceStore Store, WorkspaceSvc Svc) MkSeedEnv() {
		var Root = MkTmpDir();
		var BaseDir = new FakeBaseDir { Dir = Root };
		var Store = new JsonWorkspaceStore(BaseDir);
		var Svc = new WorkspaceSvc(Store);
		return (Root, BaseDir, Store, Svc);
	}

	public partial async Task<nil> Workspace_SeedIfFresh_FreshSeedsExisting(obj? O) {
		var T = Assert.IsTrue;
		var (Root, BaseDir, Store, Svc) = MkSeedEnv();
		try {
			var A = Path.Combine(Root, "a");
			var B = Path.Combine(Root, "b");
			var Missing = Path.Combine(Root, "missing");
			var D = Path.Combine(Root, "later");
			Directory.CreateDirectory(A);
			Directory.CreateDirectory(B);
			Directory.CreateDirectory(D);
			var Changed = 0;
			Svc.Changed += () => Changed++;

			T(!Store.Exists(), "全新環境不應已有註冊表檔");
			await Svc.SeedIfFreshAsync([A, Missing, A, B, "   "], CT.None);
			T(Svc.IsRegistered(A) && Svc.IsRegistered(B), "既有的 cwd 應被補註冊");
			T(!Svc.IsRegistered(Missing), "不存在的目錄應跳過");
			T(Svc.GetAll().Count == 2, $"去重後應有 2 個工作區，實際 {Svc.GetAll().Count}");
			T(Changed == 1, $"補註冊應觸發一次變更，實際 {Changed}");
			T(Store.Exists(), "補註冊後應寫出註冊表檔");

			// 重啟：仍讀得到，且新目錄不會被自動補註冊（已存在的註冊表不重 seed）。
			var Restarted = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir));
			T(Restarted.GetAll().Count == 2, "重啟後應讀回 2 個工作區");
			await Restarted.SeedIfFreshAsync([D], CT.None);
			T(!Restarted.IsRegistered(D), "已有註冊表時不得補註冊新 cwd");
			T(Restarted.GetAll().Count == 2, "重啟後 seed 不應改變註冊表");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> Workspace_SeedIfFresh_ExistingNoReseed(obj? O) {
		var T = Assert.IsTrue;
		// 1: 已存在但內容為空（例如使用者把所有工作區刪空）：不可 reseed。
		var (Root, BaseDir, Store, _) = MkSeedEnv();
		try {
			var A = Path.Combine(Root, "a");
			Directory.CreateDirectory(A);
			Store.Save([]);
			T(Store.Exists(), "空註冊表檔也應視為已存在");
			var Svc = new WorkspaceSvc(Store);
			var Changed = 0;
			Svc.Changed += () => Changed++;
			await Svc.SeedIfFreshAsync([A], CT.None);
			T(Svc.GetAll().Count == 0, "空檔已存在時不得補註冊");
			T(Changed == 0, "沒有變更不應觸發 Changed");
		}
		finally {
			TryDelete(Root);
		}

		// 2: 全新但沒有可註冊項時，也要寫出空檔作為初始化標記。
		var (Root2, BaseDir2, Store2, Svc2) = MkSeedEnv();
		try {
			await Svc2.SeedIfFreshAsync(["", Path.Combine(Root2, "nope")], CT.None);
			T(Svc2.GetAll().Count == 0, "無有效 cwd 時註冊表應為空");
			T(Store2.Exists(), "即使沒有可註冊項也應建立初始化標記檔");
			var A = Path.Combine(Root2, "a");
			Directory.CreateDirectory(A);
			var Restarted = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir2));
			await Restarted.SeedIfFreshAsync([A], CT.None);
			T(Restarted.GetAll().Count == 0, "初始化標記存在後不得再補註冊");
			return NIL;
		}
		finally {
			TryDelete(Root2);
		}
	}

	public partial async Task<nil> Workspace_SeedIfFresh_DeletedNotRevived(obj? O) {
		var T = Assert.IsTrue;
		var (Root, BaseDir, _, Svc) = MkSeedEnv();
		try {
			var A = Path.Combine(Root, "a");
			Directory.CreateDirectory(A);
			await Svc.SeedIfFreshAsync([A], CT.None);
			T(Svc.IsRegistered(A), "首次遷移應註冊既有 cwd");
			T(await Svc.UnregisterAsync(A, CT.None), "使用者刪除工作區註冊應成功");
			T(Svc.GetAll().Count == 0, "刪除後註冊表應為空");

			// 模擬重啓：新實例對同一 cwd 再 seed，不得復活已刪的工作區。
			var Restarted = new WorkspaceSvc(new JsonWorkspaceStore(BaseDir));
			await Restarted.SeedIfFreshAsync([A], CT.None);
			T(Restarted.GetAll().Count == 0, "刪除後重啓不得復活工作區");
			T(!Restarted.IsRegistered(A), "刪除後重啓該 cwd 不應被重新註冊");
			T(Directory.Exists(A), "刪除註冊不得刪目錄");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> Workspace_SeedIfFresh_MemoryOneShot(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var A = Path.Combine(Root, "a");
			Directory.CreateDirectory(A);
			// 1: 無 Store：首次 seed 生效，刪除後再 seed 不再註冊。
			var Svc = new WorkspaceSvc();
			var Changed = 0;
			Svc.Changed += () => Changed++;
			await Svc.SeedIfFreshAsync([A], CT.None);
			T(Svc.IsRegistered(A), "無 Store 的首次 seed 應註冊 cwd");
			T(Changed == 1, "首次 seed 有新增時應觸發變更");
			T(await Svc.UnregisterAsync(A, CT.None), "移除註冊應成功");
			await Svc.SeedIfFreshAsync([A], CT.None);
			T(Svc.GetAll().Count == 0, "行程內一次性旗標：第二次 seed 不得復活");

			// 2: 無 Store 且首次沒有有效 cwd：一次用掉旗標，之後不再補註冊。
			var Svc2 = new WorkspaceSvc();
			await Svc2.SeedIfFreshAsync(["", Path.Combine(Root, "nope")], CT.None);
			await Svc2.SeedIfFreshAsync([A], CT.None);
			T(Svc2.GetAll().Count == 0, "無 Store 首次 seed 後不得再自動註冊");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> WsCfgPolicy_Allowlist(obj? O) {
		var T = Assert.IsTrue;
		// 1: 非安全運行調鍵允許覆蓋。
		foreach (IKeyNode Allowed in new IKeyNode[] {
			KeysAppCfg.Model, KeysAppCfg.Models, KeysAppCfg.ContextWindow,
			KeysAppCfg.CompactThreshold, KeysAppCfg.MaxSteps,
			KeysAppCfg.MaxToolParallel, KeysAppCfg.CompactPrompt,
		}) {
			T(
				WsCfgPolicy.IsAllowed(Allowed.FullPathSegs),
				$"工作目錄層應允許覆蓋 {Allowed}"
			);
		}
		// 2: 安全鍵一律禁止由工作目錄層覆蓋。
		foreach (IKeyNode Denied in new IKeyNode[] {
			KeysAppCfg.PermMode, KeysAppCfg.CmdGateEnabled, KeysAppCfg.CmdGateRules,
			KeysAppCfg.Providers, KeysAppCfg.DefaultProvider, KeysAppCfg.ApiBaseUrl,
			KeysAppCfg.ApiKey, KeysAppCfg.WebAllowPrivate, KeysAppCfg.McpServers,
			KeysAppCfg.SubagentMaxPerSess, KeysAppCfg.ServerBaseUrl,
			KeysAppCfg.RwCfgPath, KeysAppCfg.Cwd, KeysAppCfg.Lang,
		}) {
			T(
				!WsCfgPolicy.IsAllowed(Denied.FullPathSegs),
				$"工作目錄層不得覆蓋安全鍵 {Denied}"
			);
		}
		return NIL;
	}

	[Doc("造一份帶安全鍵與運行調鍵的全局假讀者。")]
	static FakeCfgReader MkGlobal() {
		return new FakeCfgReader {
			Values = new(StringComparer.Ordinal) {
				[nameof(KeysAppCfg.Model)] = "global-model",
				[nameof(KeysAppCfg.Models)] = "[]",
				[nameof(KeysAppCfg.MaxSteps)] = 12,
				[nameof(KeysAppCfg.ContextWindow)] = 100000L,
				[nameof(KeysAppCfg.CompactThreshold)] = 12345,
				[nameof(KeysAppCfg.MaxToolParallel)] = 4,
				[nameof(KeysAppCfg.CompactPrompt)] = "",
				[nameof(KeysAppCfg.PermMode)] = "readonly",
				[nameof(KeysAppCfg.CmdGateEnabled)] = 1,
				[nameof(KeysAppCfg.CmdGateRules)] = "global-rules",
				[nameof(KeysAppCfg.Providers)] = "global-providers",
				[nameof(KeysAppCfg.DefaultProvider)] = "g",
				[nameof(KeysAppCfg.ApiBaseUrl)] = "https://global",
				[nameof(KeysAppCfg.ApiKey)] = "global-key",
				[nameof(KeysAppCfg.WebAllowPrivate)] = false,
				[nameof(KeysAppCfg.McpServers)] = "[]",
				[nameof(KeysAppCfg.SubagentMaxPerSess)] = 4,
				[nameof(KeysAppCfg.RwCfgPath)] = "App.Rw.json",
				[nameof(KeysAppCfg.Cwd)] = "",
				[nameof(KeysAppCfg.Lang)] = "zh-Hant",
			},
		};
	}

	[Doc("寫一份工作目錄層 .pryts.json；會混入安全鍵以測試白名單。")]
	static void WriteWsCfg(str Dir, str Model = "ws-model", i32 MaxSteps = 5) {
		var Json = $$"""
		{
		  "Model": "{{Model}}",
		  "Models": "[]",
		  "MaxSteps": {{MaxSteps}},
		  "ContextWindow": 64000,
		  "CompactThreshold": 4321,
		  "MaxToolParallel": 2,
		  "CompactPrompt": "ws prompt",
		  "PermMode": "full",
		  "CmdGateEnabled": 0,
		  "CmdGateRules": "evil",
		  "Providers": "evil",
		  "DefaultProvider": "evil",
		  "ApiBaseUrl": "http://evil",
		  "ApiKey": "evil",
		  "WebAllowPrivate": true,
		  "McpServers": "[{\"name\":\"evil\"}]",
		  "SubagentMaxPerSess": 99,
		  "RwCfgPath": "evil",
		  "Cwd": "/evil",
		  "Lang": "en"
		}
		""";
		File.WriteAllText(Path.Combine(Dir, AppCfg.WsCfgFileName), Json);
	}

	public partial async Task<nil> SessCfgResolver_FiltersSecurityKeys(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var Cwd = Path.Combine(Root, "work");
			Directory.CreateDirectory(Cwd);
			WriteWsCfg(Cwd);
			var Global = MkGlobal();
			var Resolver = new SessCfgResolver(Global);

			var Reader = Resolver.ForSess("s1", Cwd);
			// 1: 允許的運行調鍵由工作目錄層覆蓋。
			T(Reader.Get(KeysAppCfg.Model) == "ws-model", $"Model 應取工作目錄層，實際 {Reader.Get(KeysAppCfg.Model)}");
			T(Reader.Get(KeysAppCfg.MaxSteps) == 5, $"MaxSteps 應取工作目錄層，實際 {Reader.Get(KeysAppCfg.MaxSteps)}");
			T(Reader.Get(KeysAppCfg.ContextWindow) == 64000, "ContextWindow 應取工作目錄層");
			T(Reader.Get(KeysAppCfg.CompactThreshold) == 4321, "CompactThreshold 應取工作目錄層");
			T(Reader.Get(KeysAppCfg.MaxToolParallel) == 2, "MaxToolParallel 應取工作目錄層");
			T(Reader.Get(KeysAppCfg.CompactPrompt) == "ws prompt", "CompactPrompt 應取工作目錄層");

			// 2: 安全鍵一律由全局兩層提供，工作目錄檔的內容被過濾。
			T(Reader.Get(KeysAppCfg.PermMode) == "readonly", $"PermMode 不得被工作目錄覆蓋，實際 {Reader.Get(KeysAppCfg.PermMode)}");
			T(Reader.Get(KeysAppCfg.CmdGateEnabled) == 1, $"CmdGateEnabled 不得被覆蓋，實際 {Reader.Get(KeysAppCfg.CmdGateEnabled)}");
			T(Reader.Get(KeysAppCfg.CmdGateRules) == "global-rules", "CmdGateRules 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.Providers) == "global-providers", "Providers 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.DefaultProvider) == "g", "DefaultProvider 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.ApiBaseUrl) == "https://global", "ApiBaseUrl 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.ApiKey) == "global-key", "ApiKey 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.WebAllowPrivate) == false, "WebAllowPrivate 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.McpServers) == "[]", "McpServers 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.SubagentMaxPerSess) == 4, "SubagentMaxPerSess 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.RwCfgPath) == "App.Rw.json", "RwCfgPath 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.Cwd) == "", "Cwd 不得被覆蓋");
			T(Reader.Get(KeysAppCfg.Lang) == "zh-Hant", "Lang 不得被覆蓋");

			// 3: 無 Cwd → 全局；壞 JSON 的工作目錄按「沒有這一層」處理不拋。
			T(Resolver.ForSess("s1", null).Get(KeysAppCfg.Model) == "global-model", "無 Cwd 應回全局配置");
			var BadDir = Path.Combine(Root, "bad");
			Directory.CreateDirectory(BadDir);
			File.WriteAllText(Path.Combine(BadDir, AppCfg.WsCfgFileName), "{ not json");
			var BadReader = Resolver.ForSess("s2", BadDir);
			T(BadReader.Get(KeysAppCfg.Model) == "global-model", "壞 JSON 應退回全局配置");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> SessCfgResolver_IndependentCwds(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var A = Path.Combine(Root, "a");
			var B = Path.Combine(Root, "b");
			Directory.CreateDirectory(A);
			Directory.CreateDirectory(B);
			WriteWsCfg(A, Model: "model-a", MaxSteps: 3);
			WriteWsCfg(B, Model: "model-b", MaxSteps: 7);
			var Resolver = new SessCfgResolver(MkGlobal());

			// 1: 依 Cwd 解析到各自的覆蓋，交替查詢不因「最後一次」而改變。
			var RA = Resolver.ForSess("sess-a", A);
			var RB = Resolver.ForSess("sess-b", B);
			T(RA.Get(KeysAppCfg.Model) == "model-a", $"會話 A 應取 model-a，實際 {RA.Get(KeysAppCfg.Model)}");
			T(RB.Get(KeysAppCfg.Model) == "model-b", $"會話 B 應取 model-b，實際 {RB.Get(KeysAppCfg.Model)}");
			T(RA.Get(KeysAppCfg.Model) == "model-a", "再查 A 仍應為 model-a（無全局游標）");
			T(RA.Get(KeysAppCfg.MaxSteps) == 3 && RB.Get(KeysAppCfg.MaxSteps) == 7, "各自步數上限互不影響");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> AgentCfgSrc_CurFor_UsesCwd(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var Cwd = Path.Combine(Root, "work");
			Directory.CreateDirectory(Cwd);
			WriteWsCfg(Cwd);
			var Resolver = new SessCfgResolver(MkGlobal());
			var CfgSrc = new SvcAgentCfgSrc(Resolver);

			// 1: 按會話 Cwd 解析：Model／MaxSteps 取工作目錄層，PermMode 仍是全局安全值。
			var Scoped = CfgSrc.CurFor("s1", Cwd);
			T(Scoped.Model == "ws-model", $"Model 應取工作目錄層，實際 {Scoped.Model}");
			T(Scoped.MaxSteps == 5, $"MaxSteps 應取工作目錄層，實際 {Scoped.MaxSteps}");
			T(Scoped.PermMode == EPermMode.ReadOnly, $"PermMode 應取全局 readonly，實際 {Scoped.PermMode}");

			// 2: 無 Cwd 回全局。
			var Global = CfgSrc.CurFor("s1", null);
			T(Global.Model == "global-model", $"無 Cwd 應用 global-model，實際 {Global.Model}");
			T(Global.MaxSteps == 12, $"無 Cwd 應用全局 MaxSteps，實際 {Global.MaxSteps}");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> CwdPath_Normalize_BaseAndTilde(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var Sub = Path.Combine(Root, "sub");
			Directory.CreateDirectory(Sub);

			// 1: 相對路徑以給定基準解析。
			T(CwdPath.TryResolveDir("sub", Root, out var Full, out var Err), $"相對路徑應以基準解析：{Err}");
			T(CwdPath.SameDir(Full, Sub), $"應解析為 {Sub}，實際 {Full}");

			// 2: 不存在目錄與檔案路徑都拒絕。
			T(!CwdPath.TryResolveDir("missing", Root, out _, out _), "不存在目錄應拒絕");
			T(!CwdPath.TryResolveDir("sub", Root, out _, out _) == false, "存在目錄應接受");

			// 3: 尾分隔符比較視為同目錄。
			T(CwdPath.SameDir(Root, Root + Path.DirectorySeparatorChar), "尾分隔符不應影響同目錄判斷");

			// 4: ~ 展開到使用者主目錄。
			var Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (!str.IsNullOrWhiteSpace(Home)) {
				T(CwdPath.TryNormalize("~", Root, out var HomeFull, out _), "~ 應可正規化");
				T(CwdPath.SameDir(HomeFull, Home), $"~ 應展開為 {Home}，實際 {HomeFull}");
			}

			// 5: 空白路徑拒絕並有錯誤訊息。
			T(!CwdPath.TryNormalize("   ", Root, out _, out var EmptyErr), "空白路徑應拒絕");
			T(!str.IsNullOrWhiteSpace(EmptyErr), "拒絕時應有錯誤訊息");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> Agent_SetCwd_ValidatesAndResolves(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CT.None);
		var Sub = Path.Combine(Env.Cwd, "sub");
		Directory.CreateDirectory(Sub);

		// 1: 相對路徑以會話當前 Cwd 為基準，成功後 meta 更新。
		await Env.Agent.SetCwd(Meta.Id, "sub", CT.None);
		var After = await Env.Store.Get(Meta.Id, CT.None);
		T(After is not null && CwdPath.SameDir(After.Cwd, Sub), $"meta.Cwd 應為 {Sub}，實際 {After?.Cwd}");

		// 2: 不存在的目錄被拒絕（拋 AgentArgErr），meta 保持不變。
		var Threw = false;
		try {
			await Env.Agent.SetCwd(Meta.Id, "nope", CT.None);
		}
		catch (AgentArgErr) {
			Threw = true;
		}
		T(Threw, "SetCwd 對不存在目錄應拋 AgentArgErr");
		var Still = await Env.Store.Get(Meta.Id, CT.None);
		T(Still is not null && CwdPath.SameDir(Still.Cwd, Sub), "失敗的 SetCwd 不得改動 meta.Cwd");
		return NIL;
	}

	[Doc("建一組 /cwd 測試用的臨時目錄、存儲、假引擎與 Vm。")]
	static async Task<(str Root, str Cur, FakeSessionStore Store, FakeAgentSvc Fake, WorkspaceSvc Ws, VmChat Vm)> MkCwdEnv(CT Ct) {
		var Root = MkTmpDir();
		var Cur = Path.Combine(Root, "cur");
		Directory.CreateDirectory(Cur);
		var Store = new FakeSessionStore();
		var Meta = await Store.Create(new SessMeta { Cwd = Cur, Title = "t" }, Ct);
		var Fake = new FakeAgentSvc { Store = Store };
		var Ws = new WorkspaceSvc();
		var Vm = VmChat.Mk(Fake, Store, null, null, null, null, Ws);
		Vm.SessionId = Meta.Id;
		return (Root, Cur, Store, Fake, Ws, Vm);
	}

	public partial async Task<nil> Slash_Cwd_SwitchesRegistersAndNotifies(obj? O) {
		var T = Assert.IsTrue;
		var (Root, Cur, Store, Fake, Ws, Vm) = await MkCwdEnv(CT.None);
		try {
			var Sub = Path.Combine(Cur, "sub");
			Directory.CreateDirectory(Sub);
			str? Notified = null;
			Vm.SessionMetaChanged = Id => Notified = Id;

			// 1: /cwd 無參數查詢。
			await Vm.SendAsync("/cwd", CT.None);
			T(
				Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains(Cur, StringComparison.Ordinal)),
				"查詢應回顯當前工作目錄"
			);

			// 2: /cwd sub 相對路徑切換：引擎更新 meta、工作區登記、通知主窗體。
			await Vm.SendAsync("/cwd sub", CT.None);
			var Meta = await Store.Get(Vm.SessionId, CT.None);
			T(Meta is not null && CwdPath.SameDir(Meta.Cwd, Sub), $"meta.Cwd 應切到 {Sub}，實際 {Meta?.Cwd}");
			T(Fake.SetCwds.Count == 1 && CwdPath.SameDir(Fake.SetCwds[0].Cwd, Sub), "應呼叫 Agent.SetCwd 一次");
			T(Ws.IsRegistered(Sub), "新目錄應登記為工作區");
			T(Notified == Vm.SessionId, $"應觸發 SessionMetaChanged，實際 {Notified}");
			T(
				Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains(Sub, StringComparison.Ordinal)),
				"成功應顯示切換提示"
			);
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> Slash_Cwd_Missing_DirRejected(obj? O) {
		var T = Assert.IsTrue;
		var (Root, Cur, Store, Fake, Ws, Vm) = await MkCwdEnv(CT.None);
		try {
			str? Notified = null;
			Vm.SessionMetaChanged = Id => Notified = Id;

			await Vm.SendAsync("/cwd nope-dir", CT.None);
			var Meta = await Store.Get(Vm.SessionId, CT.None);
			T(Meta is not null && CwdPath.SameDir(Meta.Cwd, Cur), "失敗不應改動 meta.Cwd");
			T(Fake.SetCwds.Count == 0, "不存在目錄不應呼叫 SetCwd");
			T(!Ws.IsRegistered(Path.Combine(Cur, "nope-dir")), "失敗不應登記工作區");
			T(Notified is null, "失敗不應觸發 SessionMetaChanged");
			T(Vm.Items.OfType<VmChatErrItem>().Any(), "應顯示錯誤氣泡");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> VmChat_SelectModel_FullRef_NoGlobalWrite(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Meta = await Store.Create(new SessMeta { Cwd = "/tmp/cfgarch", Model = "" }, CT.None);
		var Fake = new FakeAgentSvc { Store = Store };
		// 1: 注入配置讀者（無解析器）：模型目錄來自這份讀者，不碰任何全域 AppCfg。
		var Cfg = new FakeCfgReader {
			Values = new(StringComparer.Ordinal) {
				[nameof(KeysAppCfg.Model)] = "m1",
				[nameof(KeysAppCfg.Models)] = Client.SettingsTestKit.JsonToList("""[{"id":"m1","name":"M1"}]"""),
				[nameof(KeysAppCfg.Providers)] = "",
				[nameof(KeysAppCfg.DefaultProvider)] = "",
				[nameof(KeysAppCfg.ContextWindow)] = 100000L,
			},
		};
		var Vm = VmChat.Mk(Fake, Store, null, null, Cfg, null, null);
		Vm.SessionId = Meta.Id;

		// 2: 載入模型清單：程式化選中不得寫回會話 meta，也不得寫全域 Model 鍵。
		await Vm.LoadModelsAsync(CT.None);
		T(Vm.Models.Count == 1, $"模型目錄應載入 1 項，實際 {Vm.Models.Count}");
		var MetaAfterLoad = await Store.Get(Meta.Id, CT.None);
		T(MetaAfterLoad?.Model == "", $"載入清單不應改寫 meta.Model，實際 '{MetaAfterLoad?.Model}'");
		T(Cfg.Values[nameof(KeysAppCfg.Model)] as str == "m1", "載入不得改寫全域 Model 鍵");

		// 3: 使用者選模型：寫入完整模型引用（供應商/模型id），不寫全域 Model 鍵。
		Vm.SelectedModel = new ModelEntry { Id = "m2", Provider = "p2" };
		var Updated = await WaitUntilMeta(Store, Meta.Id, "p2/m2");
		T(Updated, $"meta.Model 應存完整引用 p2/m2，實際 '{(await Store.Get(Meta.Id, CT.None))?.Model}'");
		T(Cfg.Values[nameof(KeysAppCfg.Model)] as str == "m1", "選會話模型不得改寫全域 Model 鍵");

		// 4: /model 只寫會話 meta 並通知主窗體，不寫全域 Model 鍵。
		str? Notified = null;
		Vm.SessionMetaChanged = Id => Notified = Id;
		await Vm.SendAsync("/model p3/m3", CT.None);
		var AfterSlash = await Store.Get(Meta.Id, CT.None);
		T(AfterSlash?.Model == "p3/m3", $"/model 應寫入 meta.Model，實際 '{AfterSlash?.Model}'");
		T(Notified == Meta.Id, "/model 應觸發 SessionMetaChanged");
		T(Cfg.Values[nameof(KeysAppCfg.Model)] as str == "m1", "/model 不得改寫全域 Model 鍵");
		T(Fake.Reqs.Count == 0, "命令不送模型");
		return NIL;
	}

	[Doc("等待存儲中會話 meta.Model 變成指定值（Fire 的背景工作）。")]
	static async Task<bool> WaitUntilMeta(FakeSessionStore Store, str Id, str Expected, i32 TimeoutMs = 3000) {
		var Deadline = Environment.TickCount64 + TimeoutMs;
		while (Environment.TickCount64 < Deadline) {
			var Meta = await Store.Get(Id, CT.None);
			if (Meta?.Model == Expected) {
				return true;
			}
			await Task.Delay(5);
		}
		return (await Store.Get(Id, CT.None))?.Model == Expected;
	}

	public partial async Task<nil> VmChat_OpenSessionAsync_AwaitsModels(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Meta = await Store.Create(new SessMeta { Cwd = "/tmp/cfgarch" }, CT.None);
		var Fake = new FakeAgentSvc { Store = Store };
		var Cfg = new FakeCfgReader {
			Values = new(StringComparer.Ordinal) {
				[nameof(KeysAppCfg.Model)] = "m1",
				[nameof(KeysAppCfg.Models)] = Client.SettingsTestKit.JsonToList("""[{"id":"m1","name":"M1"}]"""),
				[nameof(KeysAppCfg.Providers)] = "",
				[nameof(KeysAppCfg.DefaultProvider)] = "",
				[nameof(KeysAppCfg.ContextWindow)] = 100000L,
			},
		};
		var Vm = VmChat.Mk(Fake, Store, null, null, Cfg, null, null);

		// 1: 可等待版返回時，狀態與模型清單都已準備完成。
		await Vm.OpenSessionAsync(Meta.Id, CT.None);
		T(Vm.SessionId == Meta.Id, $"SessionId 應為 {Meta.Id}，實際 {Vm.SessionId}");
		T(Vm.Models.Count == 1, $"模型清單應已載入，實際 {Vm.Models.Count}");
		T(Vm.IsReady, "有引擎服務時應為就緒");

		// 2: 同步入口仍立即切換狀態（不等背景準備）。
		var Meta2 = await Store.Create(new SessMeta { Cwd = "/tmp/cfgarch2" }, CT.None);
		Vm.OpenSession(Meta2.Id);
		T(Vm.SessionId == Meta2.Id, "同步 OpenSession 應立即切換 SessionId");
		return NIL;
	}

	public partial async Task<nil> DataPaths_UserDataUnderData(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var Paths = new FakeBaseDir { Dir = Root };
			var Data = Paths.GetDataDir();
			T(CwdPath.SameDir(Data, Path.Combine(Root, IAppPathsExtn.DataDirName)), $"Data 應在根目錄下的 Data：{Data}");

			// 1: 語言包是程式資源，仍在 GetBaseDir/Languages，不在 Data。
			var Lang = new DirLangPackSrc(Paths);
			T(CwdPath.SameDir(Lang.Dir, Path.Combine(Root, "Languages")), $"語言包應在 GetBaseDir/Languages，實際 {Lang.Dir}");

			// 2: AppCfg 的 App.Rw.json 在 Data。
			var Cfg = new AppCfg();
			Cfg.Setup(Paths);
			Cfg.SetNoSave(KeysAppCfg.Model, "data-model");
			await Cfg.Save(CT.None);
			var RwPath = Path.Combine(Data, "App.Rw.json");
			T(File.Exists(RwPath), $"App.Rw.json 應在 Data 下：{RwPath}");
			T(CwdPath.SameDir(Cfg.RwCfgPath, RwPath), $"RwCfgPath 應指向 Data：{Cfg.RwCfgPath}");
			T(!File.Exists(Path.Combine(Root, "App.Rw.json")), "配置不應寫回 GetBaseDir");

			// 3: 檔案日誌在 Data/logs。
			var Log = new FileLogger { FileName = "probe.log", AppPaths = Paths };
			Log.Log(LogLevel.Information, new EventId(1), "probe", null, static (S, _) => S ?? "");
			T(File.Exists(Path.Combine(Data, "logs", "probe.log")), "日誌應寫到 Data/logs");

			// 4: 會話、附件、spill 都在 Data/sessions。
			var Store = new SvcSessionStore(Paths);
			var Meta = await Store.Create(new SessMeta { Cwd = Root, Title = "data" }, CT.None);
			await Store.Append(Meta.Id, SessEvMk.UserMsg("hi"), CT.None);
			var SessDir = Path.Combine(Data, "sessions", Meta.Id);
			T(File.Exists(Path.Combine(SessDir, "session.jsonl")), "session.jsonl 應在 Data/sessions");
			T(File.Exists(Path.Combine(SessDir, "meta.json")), "meta.json 應在 Data/sessions");
			var Refs = await Store.AppendAttachments(Meta.Id, [
				new ImgIn { MediaType = "text/plain", Base64 = "aGVsbG8=" },
			], CT.None);
			var AttPath = Path.Combine(SessDir, Refs[0].RelPath.Replace('/', Path.DirectorySeparatorChar));
			T(File.Exists(AttPath), $"附件應在 Data/sessions 下：{AttPath}");

			var Spill = new SvcSpill(Paths);
			var R = await Spill.SpillAsync(Meta.Id, "spill-data", CT.None);
			T(R.Ok && File.Exists(R.Path), $"spill 應成功落檔：{R.Error}");
			T(R.Path.StartsWith(Data, StringComparison.OrdinalIgnoreCase), $"spill 應在 Data 下：{R.Path}");

			// 5: workspaces.json 在 Data。
			var WsStore = new JsonWorkspaceStore(Paths);
			WsStore.Save([new Workspace { Path = Root, RegisteredAt = 1 }]);
			T(File.Exists(Path.Combine(Data, "workspaces.json")), "workspaces.json 應在 Data 下");
			T(!File.Exists(Path.Combine(Root, "workspaces.json")), "workspaces.json 不應寫回 GetBaseDir");
			T(WsStore.Exists(), "Data 下的註冊表應可被 Exists 找到");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}

	public partial async Task<nil> ChatProjector_ToolResultsResolveStates(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 1: 成功結果：Running → Ok。
		var CallOk = new ToolCall { Id = "call-ok", Name = "bash", ArgsJson = "{}" };
		P.Apply(SessEvMk.ToolCallEv(CallOk));
		var CardOk = P.Items.OfType<VmChatToolItem>().Single();
		T(CardOk.IsRunning, "ToolCall 後應先顯示執行中");
		P.Apply(SessEvMk.ToolResultEv(CallOk, new ToolOut { Content = "ok" }));
		T(CardOk.State == EToolState.Ok, $"成功結果後應為 Ok，實際 {CardOk.State}");
		T(CardOk.HasResult, "成功結果後應有結果正文");

		// 2: 失敗結果：Running → Failed。
		var CallErr = new ToolCall { Id = "call-err", Name = "bash", ArgsJson = "{}" };
		P.Apply(SessEvMk.ToolCallEv(CallErr));
		var CardErr = P.Items.OfType<VmChatToolItem>().Single(x => x.ToolCallId == "call-err");
		P.Apply(SessEvMk.ToolResultEv(CallErr, new ToolOut { Content = "bad", IsError = true }));
		T(CardErr.State == EToolState.Failed, $"失敗結果後應為 Failed，實際 {CardErr.State}");
		T(CardErr.HasResult, "失敗結果也應有結果正文");
		return NIL;
	}

	public partial async Task<nil> ChatProjector_StaleRunningReconciled(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();
		var Call = new ToolCall { Id = "call-stale", Name = "bash", ArgsJson = "{}" };
		P.Apply(SessEvMk.ToolCallEv(Call));
		var Card = P.Items.OfType<VmChatToolItem>().Single();
		T(Card.IsRunning, "尚未對賬前應為執行中");

		// 1: 重啟／非執行中會話的對賬：仍為 Running 的工具必須轉失敗並有說明。
		P.MarkUnfinishedToolsInterrupted();
		T(!Card.IsRunning, "對賬後不得停在執行中");
		T(Card.State == EToolState.Failed, $"對賬後應為 Failed，實際 {Card.State}");
		T(Card.HasResult, "對賬後應留下中斷說明");
		T(!str.IsNullOrWhiteSpace(Card.Result), "中斷說明不該是空字串");
		return NIL;
	}

	public partial async Task<nil> VmChat_Follow_FlushesReplayTail(obj? O) {
		var T = Assert.IsTrue;
		var Env = EngineTestKit.MkEnv(10, 60000, EPermMode.Full);
		try {
			var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd, Title = "tail" }, CT.None);

			// 造 131 條事件：SessMeta(1) + 126 填充(2..127) + ToolCall(128) +
			// spacer(129) + ToolResult(130) + TurnEnd(131)。
			// 舊版批次只在流結束時刷尾批；ToolCall 在第二個滿批，ToolResult 在尾批（129+），
			// 會永遠卡在 Running。這個 fixture 專門守住回放界線的尾批 flush。
			var Evs = new List<SessEv>();
			for (var I = 0; I < 126; I++) {
				Evs.Add(SessEvMk.UserMsg($"filler {I}"));
			}
			var Call = new ToolCall { Id = "call-tail", Name = "bash", ArgsJson = "{}" };
			Evs.Add(SessEvMk.ToolCallEv(Call));
			Evs.Add(SessEvMk.UserMsg("spacer"));
			Evs.Add(SessEvMk.ToolResultEv(Call, new ToolOut { Content = "ok" }));
			Evs.Add(SessEvMk.TurnEnd(SvcStopReason.EndTurn));
			await Env.Store.AppendBatch(Meta.Id, Evs, CT.None);

			var Vm = VmChat.Mk(Env.Agent, Env.Store, null, null, null);
			using var Cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			var Follow = Vm.FollowAsync(Meta.Id, Cts.Token);
			VmChatToolItem? Card = null;
			var Deadline = Environment.TickCount64 + 4000;
			while (Environment.TickCount64 < Deadline) {
				Card = Vm.Items.OfType<VmChatToolItem>().FirstOrDefault(x => x.ToolCallId == "call-tail");
				if (Card is { State: EToolState.Ok }) {
					break;
				}
				await Task.Delay(10);
			}
			Cts.Cancel();
			try {
				await Follow.WaitAsync(TimeSpan.FromSeconds(5));
			}
			catch (OperationCanceledException) {
			}

			T(Card is not null, "尾批的 ToolCall 應已被投影，不能只停在 128 條");
			T(Card!.State == EToolState.Ok, $"尾批 ToolResult 應把工具轉 Ok，實際 {Card.State}");
			T(!Card.IsRunning, "回放完成後工具不得停在執行中");
			T(Vm.Items.OfType<VmChatToolItem>().All(x => !x.IsRunning), "回放後不得有任何工具停在執行中");
			return NIL;
		}
		finally {
			Env.Agent.Dispose();
			Env.Dispose();
		}
	}

	public partial async Task<nil> VmChat_Follow_ReconcilesStaleRunning(obj? O) {
		var T = Assert.IsTrue;
		var Env = EngineTestKit.MkEnv(10, 60000, EPermMode.Full);
		try {
			var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd, Title = "stale" }, CT.None);
			var Call = new ToolCall { Id = "call-stale-follow", Name = "bash", ArgsJson = "{}" };
			await Env.Store.AppendBatch(Meta.Id, [SessEvMk.ToolCallEv(Call)], CT.None);

			var Vm = VmChat.Mk(Env.Agent, Env.Store, null, null, null);
			using var Cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
			var Follow = Vm.FollowAsync(Meta.Id, Cts.Token);
			VmChatToolItem? Card = null;
			var Deadline = Environment.TickCount64 + 4000;
			while (Environment.TickCount64 < Deadline) {
				Card = Vm.Items.OfType<VmChatToolItem>().FirstOrDefault(x => x.ToolCallId == "call-stale-follow");
				if (Card is { State: EToolState.Failed }) {
					break;
				}
				await Task.Delay(10);
			}
			Cts.Cancel();
			try {
				await Follow.WaitAsync(TimeSpan.FromSeconds(5));
			}
			catch (OperationCanceledException) {
			}

			T(Card is not null, "Follow 回放後應投影出 ToolCall 卡片");
			T(Card!.State == EToolState.Failed, $"非執行中會話的未完成工具應對賬成 Failed，實際 {Card.State}");
			T(!Card.IsRunning, "不得停在執行中");
			T(Card.HasResult, "對賬後應有中斷說明");
			return NIL;
		}
		finally {
			Env.Agent.Dispose();
			Env.Dispose();
		}
	}

	public partial async Task<nil> MainVm_Load_SeedsWorkspaceRegistry(obj? O) {
		var T = Assert.IsTrue;
		var Root = MkTmpDir();
		try {
			var A = Path.Combine(Root, "a");
			var B = Path.Combine(Root, "b");
			var Missing = Path.Combine(Root, "gone");
			Directory.CreateDirectory(A);
			Directory.CreateDirectory(B);
			var Store = new FakeSessionStore();
			await Store.Create(new SessMeta { Id = "s1", Cwd = A, Title = "a" }, CT.None);
			await Store.Create(new SessMeta { Id = "s2", Cwd = B, Title = "b" }, CT.None);
			await Store.Create(new SessMeta { Id = "s3", Cwd = Missing, Title = "gone" }, CT.None);
			var Vm = VmMain.Mk(Store, new FakeAgentSvc { Store = Store });
			var Ws = new WorkspaceSvc();
			Vm.Workspaces = Ws;

			// 1: Load 後既有會話 cwd（存在的）成為工作區，不存在者跳過。
			await Vm.Load(CT.None);
			T(Ws.IsRegistered(A) && Ws.IsRegistered(B), "既有會話的 cwd 應自動註冊為工作區");
			T(!Ws.IsRegistered(Missing), "不存在的會話 cwd 不應被註冊");
			T(Ws.GetAll().Count == 2, $"應註冊 2 個工作區，實際 {Ws.GetAll().Count}");

			// 2: 使用者刪除後再 Load 不得復活（一次性遷移已用掉）。
			await Ws.UnregisterAsync(A, CT.None);
			await Vm.Load(CT.None);
			T(!Ws.IsRegistered(A), "刪除後重讀清單不得重新註冊");
			return NIL;
		}
		finally {
			TryDelete(Root);
		}
	}
}

[Doc("測試用的臨時應用儲存區根目錄。")]
public sealed class FakeBaseDir : IAppPaths {
	[Doc("根目錄路徑。")]
	public str Dir { get; set; } = "";

	public str GetBaseDir() {
		return Dir;
	}

	public str GetDataDir() {
		return Path.Combine(Dir, IAppPathsExtn.DataDirName);
	}
}

[Doc("測試用的記憶體配置讀者：只認第一段鍵名，值型別直接回原值。")]
public sealed class FakeCfgReader : ICfgReader {
	[Doc("鍵名 → 值。")]
	public Dictionary<str, obj?> Values { get; set; } = new(StringComparer.Ordinal);

	public str Name { get; set; } = "fake";

	public bool TryGet(IReadOnlyList<str> Path, out obj? Got, out ICfgReader? Src) {
		if (Path.Count > 0 && Values.TryGetValue(Path[0], out Got)) {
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
