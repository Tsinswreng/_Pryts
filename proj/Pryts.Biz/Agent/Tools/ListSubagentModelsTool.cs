namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
列出本會話允許為子智能體顯式選擇的模型路由（{{nameof(ToolNames.ListSubagentModels)}}，照 dsh 的發現工具）。

*用途*: 模型在派子前查詢可選的供應商／模型，再拿回來的 id 去調 {{nameof(ToolNames.Subagent)}}。
無參數：允許的供應商；給 `provider`：該供應商允許的模型；給 `provider`＋`model`：
該模型資訊（Pryts 模型目錄沒有 reasoning effort，會如實說明沒有而不虛構）。

*授權*: 讀本會話已記錄的策略（沒有就由 {{nameof(SubagentModelPolicyResolver)}} 依
宿主當前偏好記錄），所以開關關閉時只會回「已關閉」提示，不會洩漏未授權模型。

*權限*: 只讀，不寫會話狀態（除首次策略快照外），只讀模式可呼叫。
""")]
public partial class ListSubagentModelsTool : ITool {
	[Doc("會話存儲；容器未註冊時為 null。")]
	public ISessionStore? Store {get;set;}

	[Doc("子智能體模型策略來源；null 時退化為看 Cfg 是否實作該介面。")]
	public ISubagentModelPolicySrc? Policy {get;set;}

	[Doc("引擎配置來源；只用來在 Policy 為 null 時嘗試取得策略來源（本地客戶端的 SvcAgentCfgSrc）。")]
	public IAgentCfgSrc? Cfg {get;set;}

	[Doc("構造子；存儲可為 null。")]
	public partial ListSubagentModelsTool(ISessionStore? Store);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.ListSubagentModels,
		Description = """
			Inspect the LLM routes available for explicit subagent model selection in this session. No arguments: authorized providers. `provider`: that provider's authorized models. `provider` + `model`: that model's catalog info (Pryts' model catalog has no reasoning-effort data, which is stated rather than invented). Query this before choosing `provider`/`model` for `subagent`. Omit optional fields rather than sending empty strings.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "provider": {
			      "type": "string",
			      "description": "Registered LLM provider id (provider name from the model configuration)."
			    },
			    "model": {
			      "type": "string",
			      "description": "Exact model id; requires provider."
			    }
			  }
			}
			""",
	};

	[Doc("執行一次查詢。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
