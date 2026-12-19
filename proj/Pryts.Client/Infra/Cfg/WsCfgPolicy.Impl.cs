namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;

// 實現文件：只放 WsCfgPolicy 的實現，聲明見 WsCfgPolicy.cs。
public static partial class WsCfgPolicy {
	static readonly HashSet<str> _Allowed = new(StringComparer.Ordinal) {
		nameof(KeysAppCfg.Model),
		nameof(KeysAppCfg.Models),
		nameof(KeysAppCfg.ContextWindow),
		nameof(KeysAppCfg.CompactThreshold),
		nameof(KeysAppCfg.MaxSteps),
		nameof(KeysAppCfg.MaxToolParallel),
		nameof(KeysAppCfg.CompactPrompt),
	};

	public static partial IReadOnlySet<str> AllowedKeyNames {
		get {
			return _Allowed;
		}
	}

	public static partial bool IsAllowed(IReadOnlyList<str> Path) {
		// 只認單段頂層鍵：嵌套路徑（例如把 Providers 拆成物件）不允許由工作目錄提供。
		if (Path is null || Path.Count != 1) {
			return false;
		}
		return _Allowed.Contains(Path[0]);
	}
}
