namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;

// 實現文件：只放 FilteredCfgReader 的實現，聲明見 FilteredCfgReader.cs。
public partial class FilteredCfgReader {
	public partial FilteredCfgReader(ICfgReader Inner, Func<IReadOnlyList<str>, bool> IsAllowed) {
		this.Inner = Inner;
		this.IsAllowed = IsAllowed;
	}

	public partial bool TryGet(IReadOnlyList<str> Path, out obj? Got, out ICfgReader? Src) {
		// 1: 不在白名單的路徑一律當「本層沒有這個鍵」，讓下層（全局）繼續提供。
		if (!IsAllowed(Path)) {
			Got = null;
			Src = null;
			return false;
		}
		// 2: 透傳給內層；來源仍回報內層自己（存儲真正的來源）。
		return Inner.TryGet(Path, out Got, out Src);
	}

	public partial void Reload() {
		Inner.Reload();
	}

	public partial Task<nil> Reload(CT Ct) {
		return Inner.Reload(Ct);
	}
}
