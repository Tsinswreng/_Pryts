namespace Pryts.Biz.Agent.Tools;

using System.Collections.Concurrent;
using System.Threading;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
派子智能體的工具（{{nameof(ToolNames.Subagent)}}）。

*一次呼叫＝一個獨立的子會話*：用會話存儲建立 `ParentId` 指向本會話的子會話，
再用 {{nameof(IAgentSvc.Prompt)}} 等它跑完，最後把子的最後一條助手回覆回填給父。
子有自己完整的上下文，不繼承父的對話歷史。

*為何要有深度上限*：子若也能派子，模型很容易寫出無限遞歸。
深度由會話的 `ParentId` 鏈數出來；本工具只允許到第 3 層。

*失敗*：子會話建立失敗、提示拋錯、取消，都包成 `ToolOut(IsError=true)` 並帶原因；
不讓例外穿出工具邊界。

*權限*：只讀模式拒絕——派子會啟動模型請求與工具。

*配額的邊界（必須知道）*：會話級上限的預留集合是本工具實例的行程內狀態。
單一行程（GUI 或一條 ACP 連線）內它是準的；GUI、ACP、無界面各自起容器時，
三者互不可見，故它不是跨行程的全域保證。要跨行程共享，得把預留記錄提升為
`ISessionStore` 的會話級事實；目前沒做，因為那會改存儲契約與所有入口的建立流程。
錯誤訊息與 README 都按「單行程」語義寫，不要對外宣稱全域。

*配額的運行態檢查（審查效-5）*：running 子不再從磁碟全量反推——
經 {{nameof(IAgentSvc.IsTurnRunning)}} 問引擎的記憶體登記，配額掃描從
「全部會話×各自全量日誌」降為「本會話的直接子各一次 O(1) 查詢」。

*子智能體事件（審查需-2）*：建立時與完成時各寫一條
{{nameof(Pryts.Core.Session.ESessEvType.Subagent)}} 事件到父會話——
經 {{nameof(Pryts.Core.Tools.IToolCtx.EvWriter)}} 門面（追加即廣播），
界面的子智能體顯示分支由此有數據可看。

*建立走引擎入口（審查工-6／擴-3）*：子會話經
{{nameof(IAgentSvc.CreateSessV2)}} 建立帶 {{nameof(Pryts.Core.Session.SessMeta.ParentId)}}
的會話, 不再直連存儲——引擎建立流程裏的任何登記對子會話同樣生效。
""")]
public partial class SubagentTool : ITool {
	[Doc("允許的最大深度；當前會話已有 3 層祖先時不能再派子。")]
	public const i32 MaxDepth = 3;

	[Doc("回填給父的最終回覆字符上限。")]
	public const i32 MaxReplyChars = 64_000;

	[Doc("會話存儲；容器未註冊時為 null。")]
	public ISessionStore? Store {get;set;}

	[Doc("會話服務；容器未註冊時為 null。")]
	public IAgentSvc? Agent {get;set;}

	[Doc("引擎配置；子智能體數量上限從這裡取。容器未註冊時為 null，視為 4。")]
	public IAgentCfgSrc? Cfg {get;set;}

	[Doc($$"""
	子智能體模型選擇策略來源（{{nameof(ISubagentModelPolicySrc)}}）。
	null 時退化為看 {{nameof(Cfg)}} 是否實作該介面（本地客戶端的配置來源實作就是）；
	兩者都沒有時視為開關關閉：拒絕顯式模型選擇，默認派子仍可繼承父模型。
	""")]
	public ISubagentModelPolicySrc? ModelPolicy {get;set;}

	[Doc("""
	本會話已預留但尚未完成的名額（父會話 id → 子會話 id 集合）。

	*為何要預留*：`Run` 在 `await Prompt` 之前就建立子會話；
	若只數 running，五個並行調用會在第一批還沒轉 running 時全部通過。
	故名額在建立前先寫入這裡，`Prompt` 結束後才移除。
	""")]
	readonly ConcurrentDictionary<str, ConcurrentDictionary<str, byte>> _Reserved =
		new(StringComparer.Ordinal);

	[Doc("配額檢查與預留的互斥鎖；保證「數名額＋預留」是一個原子步驟。")]
	readonly SemaphoreSlim _QuotaGate = new(1, 1);

	[Doc("構造子；兩個服務都可為 null。")]
	public partial SubagentTool(ISessionStore? Store, IAgentSvc? Agent);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Subagent,
		Description = """
			Spawn a child agent for an independent task and wait for it to finish. The child gets its own session and context; it does not inherit this conversation's history. `prompt` is the complete task (the child sees only this text). `model` optionally overrides the model as a model reference (`provider/model` or model id); explicit selection is only allowed when subagent model selection is enabled for this session and the resolved provider/model is in the session's allowed list, otherwise the call is rejected; omit it to inherit the parent/default model. `cwd` optionally sets the child's working directory (defaults to this session's cwd). The child is recorded with `ParentId` pointing at this session. Returns the child session id, its stop reason, and its final assistant text (capped at 64000 characters). Nesting is limited to 3 levels; deeper calls return an error. A child failure or cancellation returns IsError with the reason. Rejected with IsError in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "prompt": {
			      "type": "string",
			      "description": "Complete task text for the child; the child does not see this conversation."
			    },
			    "model": {
			      "type": "string",
			      "description": "Optional explicit model override as a model reference (`provider/model` or model id). Requires the session's subagent model-selection setting to be enabled and the resolved provider/model route to be in that session's allowed list; when disabled or not listed the call is rejected. Omit to inherit the parent/default model."
			    },
			    "cwd": {
			      "type": "string",
			      "description": "Optional working directory for the child. Defaults to this session's cwd."
			    }
			  },
			  "required": ["prompt"]
			}
			""",
	};

	[Doc("執行一次派子。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);

	[Doc("在建立子會話前預留名額；成功回 null，失敗回可讀錯誤。")]
	private partial Task<str?> TryReserveSlot(str SessId, str ChildId, i32 Limit, CT Ct);

	[Doc("釋放先前預留的名額。")]
	private partial void ReleaseSlot(str SessId, str ChildId);
}
