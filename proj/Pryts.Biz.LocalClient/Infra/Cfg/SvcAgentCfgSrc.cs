namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
引擎配置的來源: 每次取值都依 {{nameof(ISessCfgResolver)}} 解析該會話工作目錄的有效配置
（全局兩層＋工作目錄白名單覆蓋, 審查架-3／功-6／安-1）。

*為何在 LocalClient 而不在 Biz*: 配置鍵族屬於客戶端(`Pryts.Client`),
而引擎所在的 `Pryts.Biz` 不該依賴它; 這層映射由本地客戶端這個裝配層負責。

*為何不再直接讀 `AppCfg.Inst`*: 工作目錄層不該是進程唯一游標; 並行會話、
快速切換與無界面宿主都要按自己的 Cwd 解析到正確的那一份。
""")]
public partial class SvcAgentCfgSrc : IAgentCfgSrc{
	[Doc("會話範圍配置解析器；按會話／工作目錄提供有效讀者。")]
	public ISessCfgResolver Resolver { get; set; }

	[Doc($$"""
	建構子。
	#Prm[{{nameof(Resolver)}}][會話範圍配置解析器。]
	""")]
	public SvcAgentCfgSrc(ISessCfgResolver Resolver) {
		this.Resolver = Resolver;
	}

	[Doc("無會話上下文時取全局配置（解析器對空 Cwd 回全局兩層）。")]
	public AgentCfg Cur {
		get {
			return Build(Resolver.ForSess("", null));
		}
	}

	[Doc("按會話與工作目錄解析有效配置；每次取用都重讀，故配置改了下一步即生效。")]
	public AgentCfg CurFor(str? SessId, str? Cwd) {
		return Build(Resolver.ForSess(SessId ?? "", Cwd));
	}

	[Doc("把有效配置讀者映射成引擎中立的 AgentCfg。")]
	private static AgentCfg Build(ICfgReader Cfg){
		return new AgentCfg{
			MaxSteps = Cfg.Get(KeysAppCfg.MaxSteps),
			// 並行上限照鍵值透傳; 引擎側對小於 1 的值按 1 收斂, 配置層不重複夾。
			MaxToolParallel = Cfg.Get(KeysAppCfg.MaxToolParallel),
			CompactThreshold = Cfg.Get(KeysAppCfg.CompactThreshold),
			// 安全鍵不允許工作目錄層覆蓋（WsCfgPolicy），仍從有效讀者讀以保留單一來源。
			PermMode = Cfg.Get(KeysAppCfg.PermMode) == "readonly"
				? EPermMode.ReadOnly : EPermMode.Full,
			Model = Cfg.Get(KeysAppCfg.Model),
			SubagentMaxPerSess = Cfg.Get(KeysAppCfg.SubagentMaxPerSess),
			CompactPrompt = Cfg.Get(KeysAppCfg.CompactPrompt),
			CmdGateEnabled = Cfg.Get(KeysAppCfg.CmdGateEnabled) != 0,
			CmdGateRulesJson = Cfg.Get(KeysAppCfg.CmdGateRules),
		};
	}
}
