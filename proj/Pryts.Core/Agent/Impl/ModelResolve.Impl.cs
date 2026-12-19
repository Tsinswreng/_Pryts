namespace Pryts.Core.Agent;

using Pryts.Core.Session;

// 實現文件：只放 ModelResolve 的函數實現，聲明見 ModelResolve.cs。

public static partial class ModelResolve {
	public static partial str Resolve(str? Override, SessMeta Meta, IAgentCfgSrc Cfg) {
		// 爲何不能只用 `??`: 舊會話的 Model 可能是空字串（早期版本沒有寫入）,
		// 空字串不是 null, `??` 不會落到配置默認值。故每一層都先判空白再往下一層。
		var Model = TryResolve(Override, Meta, Cfg);
		if (str.IsNullOrWhiteSpace(Model)) {
			throw AgentErr.State(KeysErr.Agent.NoModel__, AgentMsgs.NoModel);
		}
		return Model!;
	}

	public static partial str? TryResolve(str? Override, SessMeta Meta, IAgentCfgSrc Cfg) {
		if (!str.IsNullOrWhiteSpace(Override)) {
			return Override;
		}
		if (!str.IsNullOrWhiteSpace(Meta.Model)) {
			return Meta.Model;
		}
		var Cur = Cfg.CurFor(Meta.Id, Meta.Cwd).Model;
		return str.IsNullOrWhiteSpace(Cur) ? null : Cur;
	}
}
