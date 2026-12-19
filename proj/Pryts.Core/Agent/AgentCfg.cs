namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc("""
引擎運行時需要的配置。

*為何不直接讀 KeysAppCfg*: 配置鍵族在客戶端程序集, 而引擎在 Biz 與 Core;
讓 Biz 反向依賴客戶端會毀掉分層。故由宿主把配置映射成這個中立型別。
""")]
public class AgentCfg{
	[Doc("一輪之內最多走幾步。")]
	public i32 MaxSteps {get;set;} = 100;
	[Doc("上下文壓縮的觸發閾值, 以估算 token 計。")]
	public i32 CompactThreshold {get;set;} = 60000;
	[Doc("權限模式。")]
	public EPermMode PermMode {get;set;} = EPermMode.Full;
	[Doc("壓縮摘要的提示詞; 空串表示用引擎內建的。")]
	public str CompactPrompt {get;set;} = "";

	[Doc("同一會話最多同時存在幾個子智能體; 0 表示不限。")]
	public i32 SubagentMaxPerSess {get;set;} = 4;

	[Doc("命令閘門是否啟用; 關掉之後 bash 不再攔危險命令。")]
	public bool CmdGateEnabled {get;set;} = true;

	[Doc("命令閘門規則的 JSON 陣列; 空串表示用工具內建的一組預設規則。")]
	public str CmdGateRulesJson {get;set;} = "";

	[Doc("預設模型名。")]
	public str Model {get;set;} = "";

	[Doc($$"""
	同一回覆內多個工具的並行上限（審查需-5）。

	*默認 4*: 與舊版的硬編碼值一致, 宿主不配置時行爲不變。
	*取值紀律*: 引擎對小於 1 的值按 1 對待——上限是保護, 不該變成「完全不能並行」的開關。
	宿主把它接到自己的配置鍵上（客戶端配置域負責映射）, 界面改配置後下一批工具即生效。
	""")]
	public i32 MaxToolParallel {get;set;} = 4;

	[Doc($$"""
	一步模型串流失敗的可重試上限（審查功-1）。

	*語義*: 串流以 Error 片段結束且 {{nameof(Pryts.Core.Llm.LlmChunk.Retryable)}} 爲真、
	且本步的助手訊息尚未提交時, 引擎整步重試; 超過此數或錯誤不可重試時照常走錯誤路徑。
	*默認 2*: 接入層內部已有一輪重試, 引擎層的這層是對「串流中途斷線」的補救, 不宜疊太多。
	""")]
	public i32 MaxStreamRetries {get;set;} = 2;
}

[Doc("引擎配置的來源。宿主在裝配時提供; 引擎每次取當前值, 以便界面改配置後即時生效。")]
public interface IAgentCfgSrc{
	[Doc("當前的引擎配置（無會話上下文時；通常是全局兩層）。")]
	AgentCfg Cur {get;}

	[Doc($$"""
	按會話與工作目錄解析配置（審查架-3／功-6）。
	*為何需要*: 工作目錄層 `.pryts.jsonc` 的覆蓋是相對於某個會話的工作目錄而成立的；
	全域門面只能表示「最後一次切到哪」，並行會話或快速切換會讀錯層。
	引擎、工具與旁路生成（標題、壓縮）都經本方法取當前會話的有效配置。
	默認回 {{nameof(Cur)}}: 不支援工作目錄解析的實現（測試樁）維持全局行為。
	#Prm[{{nameof(SessId)}}][會話 id；可為空串。]
	#Prm[{{nameof(Cwd)}}][會話工作目錄；空時回全局配置。]
	""")]
	AgentCfg CurFor(str? SessId, str? Cwd) {
		return Cur;
	}
}
