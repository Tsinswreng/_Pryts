namespace Pryts.Test.Agent.Tools;

using System.Text.Json.Nodes;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

// 實現文件：只放子智能體系列用例的實現，聲明見 TestSubagents.cs。
public partial class TestTools {
	public partial void RegisterSubagents() {
		this.AddTestCase(nameof(Subagent_CreatesChildAndReturnsReply), Subagent_CreatesChildAndReturnsReply!);
		this.AddTestCase(nameof(Subagent_DepthLimit_Rejected), Subagent_DepthLimit_Rejected!);
		this.AddTestCase(nameof(Subagent_ReadOnly_Rejected), Subagent_ReadOnly_Rejected!);
		this.AddTestCase(nameof(Subagent_Limit_Rejected), Subagent_Limit_Rejected!);
		this.AddTestCase(nameof(Subagent_Limit_Below_Allows), Subagent_Limit_Below_Allows!);
		this.AddTestCase(nameof(Subagent_Limit_Zero_Unlimited), Subagent_Limit_Zero_Unlimited!);
		this.AddTestCase(nameof(Subagent_ParallelLimit_RejectsFifth), Subagent_ParallelLimit_RejectsFifth!);
		this.AddTestCase(nameof(Subagent_Failure_ReturnsError), Subagent_Failure_ReturnsError!);
		this.AddTestCase(nameof(ListAgents_FiltersChildren), ListAgents_FiltersChildren!);
		this.AddTestCase(nameof(InterruptAgent_CancelsChild), InterruptAgent_CancelsChild!);
		this.AddTestCase(nameof(InterruptAgent_NotChild_Rejected), InterruptAgent_NotChild_Rejected!);
		this.AddTestCase(nameof(AskUser_NullHost_Skipped), AskUser_NullHost_Skipped!);
		this.AddTestCase(nameof(AskUser_ReturnsAnswer), AskUser_ReturnsAnswer!);
		RegisterSubagentModelSelection();
	}

	public partial async Task<nil> Subagent_CreatesChildAndReturnsReply(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta {
			Id = "p1",
			Cwd = Tmp.Path,
			Model = "parent-model",
		});
		var Agent = new FakeAgentSvc(Store) { Reply = "child final text" };
		var Tool = new SubagentTool(Store, Agent);

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "do the thing"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(!Out.IsError, $"派子不該失敗：{Out.Content}");
		T(Out.Content.Contains("child final text"), $"應回填子的最終回覆，實際：{Out.Content}");
		T(Out.Content.Contains("end_turn"), $"應帶停止原因，實際：{Out.Content}");
		T(Store.Metas.Count == 2, $"存儲應多出一個子會話，實際 {Store.Metas.Count}");

		var Child = Store.Metas[1];
		T(Child.ParentId == "p1", $"子的 ParentId 應為父會話，實際 {Child.ParentId}");
		T(Child.Cwd == Tmp.Path, $"子應沿用父的工作目錄，實際 {Child.Cwd}");
		T(Child.Model == "parent-model", $"子應沿用父的模型，實際 {Child.Model}");
		T(Agent.Prompts.Count == 1, $"應發一輪提示，實際 {Agent.Prompts.Count}");
		T(Agent.Prompts[0].SessId == Child.Id, "提示應發給子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_DepthLimit_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		Store.Metas.Add(new SessMeta { Id = "p2", Cwd = Tmp.Path, ParentId = "p1" });
		Store.Metas.Add(new SessMeta { Id = "p3", Cwd = Tmp.Path, ParentId = "p2" });
		Store.Metas.Add(new SessMeta { Id = "p4", Cwd = Tmp.Path, ParentId = "p3" });
		var Agent = new FakeAgentSvc(Store);
		var Tool = new SubagentTool(Store, Agent);

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "too deep"))
			,Tmp.Path
			,SessId: "p4"
		);

		T(Out.IsError, "達到深度上限應為錯誤");
		T(Out.Content.Contains("depth limit"), $"應說明深度上限，實際：{Out.Content}");
		T(Store.Metas.Count == 4, "不該建立新會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ReadOnly_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store));

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"))
			,Tmp.Path
			,EPermMode.ReadOnly
			,"p1"
		);

		T(Out.IsError, "只讀模式應拒絕派子");
		T(Out.Content.Contains("ReadOnly"), $"應說明權限模式，實際：{Out.Content}");
		T(Store.Metas.Count == 1, "不該建立新會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_Limit_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		Store.Metas.Add(new SessMeta {
			Id = "c1", Cwd = Tmp.Path, Title = "跑著的子", ParentId = "p1",
		});

		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.SubagentMaxPerSess = 1;
		// 審查效-5 後 running 以引擎的記憶體登記爲準（不再掃日誌反推）,
		// 故這裏把 c1 登記成在跑, 而不是靠日誌殘缺（TurnStart 無 TurnEnd）推導。
		var Agent = new FakeAgentSvc(Store) { Reply = "" };
		Agent.RunningSessions.Add("c1");
		var Tool = new SubagentTool(Store, Agent) { Cfg = Cfg };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "one too many"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "到上限應拒絕");
		T(Out.Content.Contains("Subagent limit reached"), $"應說明上限，實際：{Out.Content}");
		T(Out.Content.Contains("c1"), $"應列出目前子智能體，實際：{Out.Content}");
		T(Store.Metas.Count == 2, "不該建立新會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_Limit_Below_Allows(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		Store.Metas.Add(new SessMeta {
			Id = "c1", Cwd = Tmp.Path, Title = "空閒的子", ParentId = "p1",
		});

		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.SubagentMaxPerSess = 1;
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { Cfg = Cfg };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "still allowed"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(!Out.IsError, $"未到上限應放行：{Out.Content}");
		T(Store.Metas.Count == 3, "應建立新子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_Limit_Zero_Unlimited(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		Store.Metas.Add(new SessMeta { Id = "c1", Cwd = Tmp.Path, ParentId = "p1" });
		await Store.Append("c1", SessEvMk.TurnStart(), CancellationToken.None);

		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.SubagentMaxPerSess = 0;
		var Tool = new SubagentTool(Store, new FakeAgentSvc(Store)) { Cfg = Cfg };

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "unlimited"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(!Out.IsError, $"0 表示不限，應放行：{Out.Content}");
		T(Store.Metas.Count == 3, "應建立新子會話");
		return NIL;
	}

	public partial async Task<nil> Subagent_ParallelLimit_RejectsFifth(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var Agent = new FakeAgentSvc(Store) { PromptGate = Gate };
		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.SubagentMaxPerSess = 4;
		var Tool = new SubagentTool(Store, Agent) { Cfg = Cfg };

		var Tasks = Enumerable.Range(0, 5)
			.Select(_ => ToolTestKit.Run(
				Tool
				,ToolTestKit.J(("prompt", "parallel"))
				,Tmp.Path
				,SessId: "p1"
			))
			.ToArray();

		// 等到前 4 個都進 Prompt（即都已預留名額）再放行；第 5 個應該在預留階段被拒。
		var Deadline = DateTime.UtcNow.AddSeconds(5);
		while (Agent.Prompts.Count < 4 && DateTime.UtcNow < Deadline) {
			await Task.Delay(10);
		}
		T(Agent.Prompts.Count == 4, $"應只放行 4 個 Prompt，實際 {Agent.Prompts.Count}");
		Gate.SetResult(true);

		var Outs = await Task.WhenAll(Tasks);
		T(Outs.Count(One => !One.IsError) == 4, $"應成功 4 個，實際 {Outs.Count(One => !One.IsError)}");
		var Rejected = Outs.Where(One => One.IsError).ToList();
		T(Rejected.Count == 1, $"應拒絕 1 個，實際 {Rejected.Count}");
		T(
			Rejected[0].Content.Contains("Subagent limit reached")
			,$"拒絕訊息應說明上限，實際：{Rejected[0].Content}"
		);
		T(Store.Metas.Count == 5, $"應只有父＋4 個子，實際 {Store.Metas.Count}");
		return NIL;
	}

	public partial async Task<nil> Subagent_Failure_ReturnsError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = Tmp.Path });
		var Agent = new FakeAgentSvc(Store) { ThrowOnPrompt = true };
		var Tool = new SubagentTool(Store, Agent);

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("prompt", "x"))
			,Tmp.Path
			,SessId: "p1"
		);

		T(Out.IsError, "子的提示失敗應為錯誤");
		T(Out.Content.Contains("failed"), $"應帶失敗原因，實際：{Out.Content}");
		T(Store.Metas.Count == 2, "子會話已建立");
		T(Agent.Cancelled.Contains(Store.Metas[1].Id), "應順手終止失敗的子會話");
		return NIL;
	}

	public partial async Task<nil> ListAgents_FiltersChildren(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp", Title = "父" });
		Store.Metas.Add(new SessMeta {
			Id = "c1", Cwd = "/tmp", Title = "子一", ParentId = "p1",
		});
		Store.Metas.Add(new SessMeta {
			Id = "c2", Cwd = "/tmp", Title = "別人的子", ParentId = "other",
		});
		await Store.Append("c1", SessEvMk.TurnStart(), CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new ListAgentsTool(Store)
			,"{}"
			,"/tmp"
			,SessId: "p1"
		);

		T(!Out.IsError, $"列子智能體不該失敗：{Out.Content}");
		T(Out.Content.Contains("c1"), $"應列出 c1，實際：{Out.Content}");
		T(Out.Content.Contains("running"), $"應推導為 running，實際：{Out.Content}");
		T(!Out.Content.Contains("c2"), "不該列出別人的子");
		return NIL;
	}

	public partial async Task<nil> InterruptAgent_CancelsChild(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "c1", Cwd = "/tmp", ParentId = "p1" });
		var Agent = new FakeAgentSvc(Store);
		var Tool = new InterruptAgentTool(Agent, Store);

		var Out = await ToolTestKit.Run(
			Tool
			,ToolTestKit.J(("agent_id", "c1"), ("reason", "test"))
			,"/tmp"
			,SessId: "p1"
		);

		T(!Out.IsError, $"中斷子智能體不該失敗：{Out.Content}");
		T(Agent.Cancelled.Contains("c1"), "應對子會話呼叫 Cancel");
		T(Out.Content.Contains("test"), $"應回傳原因，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> InterruptAgent_NotChild_Rejected(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "p1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "c1", Cwd = "/tmp", ParentId = "other" });
		var Agent = new FakeAgentSvc(Store);

		var Out = await ToolTestKit.Run(
			new InterruptAgentTool(Agent, Store)
			,ToolTestKit.J(("agent_id", "c1"))
			,"/tmp"
			,SessId: "p1"
		);

		T(Out.IsError, "非直接子應被拒絕");
		T(Agent.Cancelled.Count == 0, "不該呼叫 Cancel");
		return NIL;
	}

	public partial async Task<nil> AskUser_NullHost_Skipped(obj? O) {
		var T = Assert.IsTrue;
		var Out = await ToolTestKit.Run(
			new AskUserTool(null)
			,ToolTestKit.J(("question", "continue?"))
			,"/tmp"
		);

		T(!Out.IsError, $"沒有提問能力不該是錯誤：{Out.Content}");
		T(Out.Content.Contains("Skipped"), $"應回 Skipped，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> AskUser_ReturnsAnswer(obj? O) {
		var T = Assert.IsTrue;
		var UserAsk = new FakeUserAsk {
			Answer = new AskAns { Selected = "A" },
		};
		var Args = new JsonObject {
			["question"] = "pick one",
			["options"] = new JsonArray("A", "B"),
		}.ToJsonString();

		var Out = await ToolTestKit.Run(new AskUserTool(UserAsk), Args, "/tmp");

		T(!Out.IsError, $"提問不該失敗：{Out.Content}");
		T(Out.Content.Contains("Selected: A"), $"應回傳選中項，實際：{Out.Content}");
		T(UserAsk.Last is not null, "應收到提問請求");
		T(UserAsk.Last!.Options.Count == 2, $"應帶兩個選項，實際 {UserAsk.Last.Options.Count}");
		return NIL;
	}
}
