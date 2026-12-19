namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

// 子智能體模型選擇（dsh 語義）的用例聲明；實作見同名 .Impl.cs。
public partial class TestTools {
	[Doc("掛上子智能體模型選擇與發現工具的用例。")]
	public partial void RegisterSubagentModelSelection();

	[Doc("關閉開關時顯式 model 被拒絕，且不會建立子會話。")]
	public partial Task<nil> Subagent_ModelSelectionDisabled_ExplicitRejected(obj? O);

	[Doc("關閉開關時不帶 model 仍照舊繼承父模型。")]
	public partial Task<nil> Subagent_ModelSelectionDisabled_DefaultInheritsParent(obj? O);

	[Doc("開啟且路由在允許清單內時，子會話用解析後的精確供應商/模型id。")]
	public partial Task<nil> Subagent_ModelSelectionEnabled_AllowsListedModel(obj? O);

	[Doc("開啟時路由不在允許清單內要被拒絕。")]
	public partial Task<nil> Subagent_ModelSelectionEnabled_NotListedRejected(obj? O);

	[Doc("開啟但允許清單為空時顯式選擇要被拒絕。")]
	public partial Task<nil> Subagent_ModelSelectionEnabled_EmptyListRejected(obj? O);

	[Doc("目錄解析不到模型引用時要被拒絕。")]
	public partial Task<nil> Subagent_ModelSelectionEnabled_UnresolvedRejected(obj? O);

	[Doc("設定只影響新會話；子會話繼承父會話已記錄的授權。")]
	public partial Task<nil> Subagent_ModelSelection_NewSessionOnlyAndChildInherits(obj? O);

	[Doc("策略 JSON 與事件負載的序列化／解析往返及容錯。")]
	public partial Task<nil> SubagentModelPolicy_Codec_RoundTrip(obj? O);

	[Doc("解析器對已有策略（如建立 hook 記過）不重複寫事件，且沿用既有快照。")]
	public partial Task<nil> SubagentModelPolicyResolver_ExistingPolicy_NotDuplicated(obj? O);

	[Doc("list_subagent_models 無參數列出允許的供應商。")]
	public partial Task<nil> ListSubagentModels_ListsAllowedProviders(obj? O);

	[Doc("list_subagent_models 給 provider 列該供應商允許且目錄有的模型。")]
	public partial Task<nil> ListSubagentModels_ListsProviderModels(obj? O);

	[Doc("list_subagent_models 給 provider+model 回模型資訊且不虛構 reasoning effort。")]
	public partial Task<nil> ListSubagentModels_ModelInfo_NoFakeEffort(obj? O);

	[Doc("list_subagent_models 拒絕 model 無 provider、未允許供應商與空字串。")]
	public partial Task<nil> ListSubagentModels_RejectsBadRequests(obj? O);

	[Doc("list_subagent_models 在開關關閉時如實回關閉提示。")]
	public partial Task<nil> ListSubagentModels_Disabled_ReportsOff(obj? O);
}
