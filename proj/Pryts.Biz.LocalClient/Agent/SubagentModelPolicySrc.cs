namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
把客戶端配置域接成引擎／工具認識的子智能體模型策略來源。

*為何用 partial 擴充 {{nameof(SvcAgentCfgSrc)}}*: 派子工具只拿到宿主注入的
{{nameof(IAgentCfgSrc)}}；本檔讓同一個實例同時實作 {{nameof(ISubagentModelPolicySrc)}}，
不必改工具裝配（{{nameof(Pryts.Biz.Agent.Tools.DiTools)}}）或引擎裝配，
且策略讀的仍是同一份 {{nameof(AppCfg)}}／{{nameof(KeysAppCfg)}} 真相。
""")]
public partial class SvcAgentCfgSrc : ISubagentModelPolicySrc{
	[Doc("每次重讀配置；關閉開關時仍回傳已保存的允許清單（不清空）。")]
	public SubagentModelSelectionCfg Current{
		get{
			return new SubagentModelSelectionCfg{
				Enabled = AppCfg.Inst.Get(KeysAppCfg.SubagentModelSelectionEnabled),
				AllowedModels = SubagentModelPolicyJson.ParseRoutes(
					AppCfg.Inst.Get(KeysAppCfg.SubagentAllowedModels)
				),
			};
		}
	}

	[Doc("用與模型接入層同一套 ModelCatalog 解析（供應商／模型 id→精確路由）；解析不到回 null。")]
	public SubagentModelRoute? ResolveRoute(str ModelRef){
		var Hit = ModelCatalog.Resolve(ModelCatalog.Load(AppCfg.Inst), ModelRef);
		if(Hit is null){
			return null;
		}
		return new SubagentModelRoute{
			Provider = Hit.Provider,
			Model = Hit.Id,
		};
	}

	[Doc("列出當前配置能用的模型（兼容層合成的 default 也包含在內）。")]
	public IList<SubagentModelCatalogEntry> CatalogModels(){
		var R = new List<SubagentModelCatalogEntry>();
		var Ctx = ModelCatalog.Load(AppCfg.Inst);
		foreach(var One in ModelCatalog.Flatten(Ctx)){
			R.Add(new SubagentModelCatalogEntry{
				Provider = One.Provider,
				ProviderName = One.Provider,
				Model = One.Id,
				ModelName = str.IsNullOrWhiteSpace(One.Name) ? One.Id : One.Name,
			});
		}
		return R;
	}
}
