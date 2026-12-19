namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;

// 實現文件：只放 OverlayCfgReader 的實現，聲明見 OverlayCfgReader.cs。
public partial class OverlayCfgReader {
	public partial OverlayCfgReader(ICfgReader Primary, ICfgReader Fallback) {
		this.Primary = Primary;
		this.Fallback = Fallback;
	}

	public partial bool TryGet(IReadOnlyList<str> Path, out obj? Got, out ICfgReader? Src) {
		// 1: 高優先級（工作目錄層）命中即停；null 也是值，會明確遮蔽下層。
		if (Primary.TryGet(Path, out Got, out Src)) {
			return true;
		}
		// 2: 未命中才落到全局兩層。
		return Fallback.TryGet(Path, out Got, out Src);
	}

	public partial void Reload() {
		Primary.Reload();
		Fallback.Reload();
	}

	public partial async Task<nil> Reload(CT Ct) {
		await Primary.Reload(Ct).ConfigureAwait(false);
		await Fallback.Reload(Ct).ConfigureAwait(false);
		return NIL;
	}
}
