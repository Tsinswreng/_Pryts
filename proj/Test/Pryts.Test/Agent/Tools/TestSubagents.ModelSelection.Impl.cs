namespace Pryts.Test.Agent.Tools;

using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

// 實現文件：子智能體模型選擇（dsh 語義）的用例與假策略來源。
public partial class TestTools {
	[Doc("測試用策略來源：可設定當前偏好、引用解析表與模型目錄。")]
	sealed class FakeSubagentModelPolicySrc : ISubagentModelPolicySrc {
		public SubagentModelSelectionCfg Setting {get;set;} = new();
		public Dictionary<str, SubagentModelRoute> Routes {get;} = new(StringComparer.Ordinal);
		public List<SubagentModelCatalogEntry> Catalog {get;} = [];

		public SubagentModelSelectionCfg Current => Setting.Clone();

		public SubagentModelRoute? ResolveRoute(str ModelRef) {
			return Routes.TryGetValue(ModelRef, out var Route) ? Route.Clone() : null;
		}

		public IList<SubagentModelCatalogEntry> CatalogModels() => Catalog;
	}

	static SubagentModelRoute Route(str Provider, str Model) {
		return new SubagentModelRoute { Provider = Provider, Model = Model };
	}

	public partial void RegisterSubagentModelSelection() {
		this.AddTestCase(nameof(Subagent_ModelSelectionDisabled_ExplicitRejected), Subagent_ModelSelectionDisabled_ExplicitRejected!);
		this.AddTestCase(nameof(Subagent_ModelSelectionDisabled_DefaultInheritsParent), Subagent_ModelSelectionDisabled_DefaultInheritsParent!);
		this.AddTestCase(nameof(Subagent_ModelSelectionEnabled_AllowsListedModel), Subagent_ModelSelectionEnabled_AllowsListedModel!);
		this.AddTestCase(nameof(Subagent_ModelSelectionEnabled_NotListedRejected), Subagent_ModelSelectionEnabled_NotListedRejected!);
		this.AddTestCase(nameof(Subagent_ModelSelectionEnabled_EmptyListRejected), Subagent_ModelSelectionEnabled_EmptyListRejected!);
		this.AddTestCase(nameof(Subagent_ModelSelectionEnabled_UnresolvedRejected), Subagent_ModelSelectionEnabled_UnresolvedRejected!);
		this.AddTestCase(nameof(Subagent_ModelSelection_NewSessionOnlyAndChildInherits), Subagent_ModelSelection_NewSessionOnlyAndChildInherits!);
		this.AddTestCase(nameof(SubagentModelPolicy_Codec_RoundTrip), SubagentModelPolicy_Codec_RoundTrip!);
		this.AddTestCase(nameof(SubagentModelPolicyResolver_ExistingPolicy_NotDuplicated), SubagentModelPolicyResolver_ExistingPolicy_NotDuplicated!);
		this.AddTestCase(nameof(ListSubagentModels_ListsAllowedProviders), ListSubagentModels_ListsAllowedProviders!);
		this.AddTestCase(nameof(ListSubagentModels_ListsProviderModels), ListSubagentModels_ListsProviderModels!);
		this.AddTestCase(nameof(ListSubagentModels_ModelInfo_NoFakeEffort), ListSubagentModels_ModelInfo_NoFakeEffort!);
		this.AddTestCase(nameof(ListSubagentModels_RejectsBadRequests), ListSubagentModels_RejectsBadRequests!);
		this.AddTestCase(nameof(ListSubagentModels_Disabled_ReportsOff), ListSubagentModels_Disabled_ReportsOff!);
	}

	public partial async Task<nil> Subagent_ModelSelectionDisabled_ExplicitRejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path, Model = "parent-model" });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = false;
		Policy.Routes["deepseek/chat"] = Route("deepseek", "chat");
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"), ("model", "deepseek/chat"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "關閉模型選擇時顯式 model 應被拒絕");
		T(Out.Content.Contains("disabled"), $"應說明開關關閉，實際：{Out.Content}");
		T(Store.Metas.Count == 1, "被拒絕時不該建立子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelectionDisabled_DefaultInheritsParent(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path, Model = "parent-model" });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = false;
		var Agent = new FakeAgentSvc(Store);
		var Tool = new SubagentTool(Store, Agent) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(Tool, ToolTestKit.J(("prompt", "x")), Tmp.Path, SessId: "p1");

		T(!Out.IsError, $"不帶 model 應照常放行：{Out.Content}");
		T(Store.Metas.Count == 2, "應建立子會話");
		T(Store.Metas[1].Model == "parent-model", $"子應繼承父模型，實際 {Store.Metas[1].Model}");
		T(Agent.Prompts.Count == 1, "應呼叫一次 Prompt");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelectionEnabled_AllowsListedModel(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path, Model = "parent-model" });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("deepseek", "chat"));
		Policy.Routes["chat"] = Route("deepseek", "chat");
		var Agent = new FakeAgentSvc(Store);
		var Tool = new SubagentTool(Store, Agent) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"), ("model", "chat"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(!Out.IsError, $"允許清單內的模型應放行：{Out.Content}");
		T(Store.Metas.Count == 2, "應建立子會話");
		T(Store.Metas[1].Model == "deepseek/chat", $"應以精確路由存入，實際 {Store.Metas[1].Model}");
		T(Agent.Prompts.Count == 1 && Agent.Prompts[0].Model == "deepseek/chat", "Prompt 應帶精確路由");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelectionEnabled_NotListedRejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("deepseek", "chat"));
		Policy.Routes["local/qwen"] = Route("local", "qwen");
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"), ("model", "local/qwen"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "不在允許清單的模型應被拒絕");
		T(Out.Content.Contains("not in the allowed model list"), $"應說明不在允許清單，實際：{Out.Content}");
		T(Store.Metas.Count == 1, "被拒絕時不該建立子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelectionEnabled_EmptyListRejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Routes["deepseek/chat"] = Route("deepseek", "chat");
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"), ("model", "deepseek/chat"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "開啟但清單為空時顯式選擇應被拒絕");
		T(Out.Content.Contains("no models are allowed"), $"應說明沒有允許模型，實際：{Out.Content}");
		T(Store.Metas.Count == 1, "被拒絕時不該建立子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelectionEnabled_UnresolvedRejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("deepseek", "chat"));
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { ModelPolicy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"), ("model", "ghost"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "目錄解析不到的模型應被拒絕");
		T(Out.Content.Contains("not found in the current model catalog"), $"應說明目錄找不到，實際：{Out.Content}");
		T(Store.Metas.Count == 1, "被拒絕時不該建立子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ModelSelection_NewSessionOnlyAndChildInherits(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("deepseek", "chat"));
		Policy.Routes["deepseek/chat"] = Route("deepseek", "chat");
		Policy.Routes["local/qwen"] = Route("local", "qwen");
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { ModelPolicy = Policy };

		// 1: 根會話 p1 快照 A 路由，建立子 c1。
		var OutA = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "a"), ("model", "deepseek/chat"))
			,Tmp.Path
			,SessId: "p1"
		);
		T(!OutA.IsError, $"p1 應允許 A 路由：{OutA.Content}");
		T(Store.Metas.Count == 2, "應建立子會話");
		var ChildId = Store.Metas[1].Id;

		// 2: 改宿主設定成只允許 B 路由（只影響之後的新會話）。
		Policy.Setting.AllowedModels.Clear();
		Policy.Setting.AllowedModels.Add(Route("local", "qwen"));

		// 3: 子會話 c1 繼承 p1 的 A 授權：A 仍允許，B 被拒。
		var ChildA = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "a2"), ("model", "deepseek/chat"))
			,Tmp.Path
			,SessId: ChildId
		);
		T(!ChildA.IsError, $"子會話應繼承 A 授權：{ChildA.Content}");
		var ChildB = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "b"), ("model", "local/qwen"))
			,Tmp.Path
			,SessId: ChildId
		);
		T(ChildB.IsError, "子會話不該取得父會話建立後新增的 B 授權");

		// 4: 新根會話 p2 才拿到新設定（B 允許、A 拒絕）。
		await Store.Create(new SessMeta { Id = "p2", Cwd = Tmp.Path }, CancellationToken.None);
		var NewB = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "b2"), ("model", "local/qwen"))
			,Tmp.Path
			,SessId: "p2"
		);
		T(!NewB.IsError, $"新會話應取得新設定 B：{NewB.Content}");
		var NewA = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "a3"), ("model", "deepseek/chat"))
			,Tmp.Path
			,SessId: "p2"
		);
		T(NewA.IsError, "新會話不該再允許舊設定 A");
		return NIL;
	}

	public partial async Task<nil> SubagentModelPolicy_Codec_RoundTrip(obj? O) {
		var T = Assert.IsTrue;
		var Routes = SubagentModelPolicyJson.ParseRoutes("""
			[
			  {"provider":"deepseek","model":"chat"},
			  {"provider":"deepseek","model":"chat"},
			  {"provider":"","model":"x"},
			  {"provider":"local","model":"qwen"},
			  42
			]
			""");
		T(Routes.Count == 2, $"應去重並跳過壞項，實際 {Routes.Count}");
		T(Routes[0].Provider == "deepseek" && Routes[1].Model == "qwen", "路由內容錯");
		var Json = SubagentModelPolicyJson.SerializeRoutes([Route("p", "m")]);
		var Back = SubagentModelPolicyJson.ParseRoutes(Json);
		T(Back.Count == 1 && Back[0].Provider == "p" && Back[0].Model == "m", "序列化往返錯");
		T(SubagentModelPolicyJson.ParseRoutes("{").Count == 0, "壞 JSON 應回空清單");

		var Policy = new SubagentModelSessionPolicy { Enabled = true };
		Policy.AllowedRoutes.Add(Route("deepseek", "chat"));
		var Ev = SubagentModelPolicyEv.MkEv(Policy);
		T(Ev.Type == ESessEvType.CfgChange, "應包成 CfgChange 事件");
		var Read = SubagentModelPolicyEv.TryRead(Ev);
		T(Read is not null && Read.Enabled && Read.Allows(Route("deepseek", "chat")), "策略事件應可讀回");
		T(!Read!.Allows(Route("local", "qwen")), "未列路由不該被允許");
		return NIL;
	}

	public partial async Task<nil> SubagentModelPolicyResolver_ExistingPolicy_NotDuplicated(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		// 模擬建立 hook 已記下 A 路由策略。
		var Policy = new FakeSubagentModelPolicySrc();
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("deepseek", "chat"));
		var First = await SubagentModelPolicyResolver.ResolveAsync(Store, "p1", Policy, CancellationToken.None);
		T(First.Enabled && First.Allows(Route("deepseek", "chat")), "首次應快照當前策略");
		var CountAfterFirst = Store.Evs["p1"].Count(One => One.Type == ESessEvType.CfgChange);
		T(CountAfterFirst == 1, $"應只記一條策略事件，實際 {CountAfterFirst}");

		// 改設定後再解析同一會話：必須沿用既有快照，不再追加事件。
		Policy.Setting.AllowedModels.Clear();
		Policy.Setting.AllowedModels.Add(Route("local", "qwen"));
		var Second = await SubagentModelPolicyResolver.ResolveAsync(Store, "p1", Policy, CancellationToken.None);
		T(Second.Allows(Route("deepseek", "chat")), "已有策略的會話應沿用原快照");
		T(!Second.Allows(Route("local", "qwen")), "新設定不該覆蓋既有會話策略");
		var CountAfterSecond = Store.Evs["p1"].Count(One => One.Type == ESessEvType.CfgChange);
		T(CountAfterSecond == CountAfterFirst, "已有策略時不該再追加事件");
		return NIL;
	}

	static void SeedListPolicy(FakeSubagentModelPolicySrc Policy) {
		Policy.Setting.Enabled = true;
		Policy.Setting.AllowedModels.Add(Route("p", "m1"));
		Policy.Setting.AllowedModels.Add(Route("q", "m2"));
		Policy.Catalog.Add(new SubagentModelCatalogEntry { Provider = "p", ProviderName = "Provider P", Model = "m1", ModelName = "Model One" });
		Policy.Catalog.Add(new SubagentModelCatalogEntry { Provider = "p", ProviderName = "Provider P", Model = "unlisted", ModelName = "Unlisted" });
		Policy.Catalog.Add(new SubagentModelCatalogEntry { Provider = "q", ProviderName = "Provider Q", Model = "m2", ModelName = "Model Two" });
	}

	public partial async Task<nil> ListSubagentModels_ListsAllowedProviders(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		var Policy = new FakeSubagentModelPolicySrc();
		SeedListPolicy(Policy);
		var Tool = new ListSubagentModelsTool(Store) { Policy = Policy };

		var Out = await ToolTestKit.Run(Tool, "{}", "/tmp", SessId: "p1");

		T(!Out.IsError, $"查詢不該失敗：{Out.Content}");
		T(Out.Content.Contains("p — Provider P"), $"應列 p 供應商，實際：{Out.Content}");
		T(Out.Content.Contains("q — Provider Q"), $"應列 q 供應商，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> ListSubagentModels_ListsProviderModels(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		var Policy = new FakeSubagentModelPolicySrc();
		SeedListPolicy(Policy);
		var Tool = new ListSubagentModelsTool(Store) { Policy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("provider", "p"))
			,"/tmp"
			,SessId: "p1"
		);

		T(!Out.IsError, $"查詢不該失敗：{Out.Content}");
		T(Out.Content.Contains("p/m1 — Model One"), $"應列允許且目錄有的模型，實際：{Out.Content}");
		T(!Out.Content.Contains("unlisted"), "目錄有但未允許的模型不該列出");
		T(!Out.Content.Contains("q/m2"), "別家供應商的模型不該列出");
		return NIL;
	}

	public partial async Task<nil> ListSubagentModels_ModelInfo_NoFakeEffort(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		var Policy = new FakeSubagentModelPolicySrc();
		SeedListPolicy(Policy);
		var Tool = new ListSubagentModelsTool(Store) { Policy = Policy };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("provider", "p"), ("model", "m1"))
			,"/tmp"
			,SessId: "p1"
		);

		T(!Out.IsError, $"查詢不該失敗：{Out.Content}");
		T(Out.Content.Contains("p/m1 — Model One"), $"應回模型資訊，實際：{Out.Content}");
		T(Out.Content.Contains("Reasoning efforts"), "應說明 reasoning effort 不提供");
		T(Out.Content.Contains("not available"), "不得虛構 reasoning effort 清單");
		return NIL;
	}

	public partial async Task<nil> ListSubagentModels_RejectsBadRequests(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		var Policy = new FakeSubagentModelPolicySrc();
		SeedListPolicy(Policy);
		var Tool = new ListSubagentModelsTool(Store) { Policy = Policy };

		var NoProvider = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("model", "m1"))
			,"/tmp"
			,SessId: "p1"
		);
		T(NoProvider.IsError && NoProvider.Content.Contains("requires `provider`"), $"model 無 provider 應報錯：{NoProvider.Content}");

		var NotAllowed = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("provider", "nope"))
			,"/tmp"
			,SessId: "p1"
		);
		T(NotAllowed.IsError && NotAllowed.Content.Contains("not allowed"), $"未允許供應商應報錯：{NotAllowed.Content}");

		var EmptyProvider = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("provider", ""))
			,"/tmp"
			,SessId: "p1"
		);
		T(EmptyProvider.IsError && EmptyProvider.Content.Contains("non-empty"), $"空 provider 應報錯：{EmptyProvider.Content}");

		var NotAllowedModel = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("provider", "p"), ("model", "unlisted"))
			,"/tmp"
			,SessId: "p1"
		);
		T(NotAllowedModel.IsError && NotAllowedModel.Content.Contains("not allowed"), $"未允許模型應報錯：{NotAllowedModel.Content}");
		return NIL;
	}

	public partial async Task<nil> ListSubagentModels_Disabled_ReportsOff(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		var Policy = new FakeSubagentModelPolicySrc();
		SeedListPolicy(Policy);
		Policy.Setting.Enabled = false;
		var Tool = new ListSubagentModelsTool(Store) { Policy = Policy };

		var Out = await ToolTestKit.Run(Tool, "{}", "/tmp", SessId: "p1");

		T(!Out.IsError, $"關閉時查詢不該是錯誤：{Out.Content}");
		T(Out.Content.Contains("disabled"), $"應如實回報開關關閉：{Out.Content}");
		T(!Out.Content.Contains("p/m1"), "關閉時不該列出模型路由");
		return NIL;
	}
}
