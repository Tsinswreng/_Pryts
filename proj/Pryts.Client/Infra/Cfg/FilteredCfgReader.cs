namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;

[Doc($$"""
帶鍵過濾的配置讀者：只把通過白名單的鍵轉發給內層源。

*用途*: 工作目錄層 `.pryts.jsonc` 必須經過 {{nameof(WsCfgPolicy)}} 過濾，
禁止覆蓋權限模式、命令閘門、供應商端點／金鑰等安全鍵（審查安-1）。
過濾在讀取邊界做，檔案內容本身不改寫。
""")]
public partial class FilteredCfgReader : ICfgReader {
	[Doc("內層真實讀者。")]
	public ICfgReader Inner { get; set; }

	[Doc("判斷一條配置路徑是否允許透傳的謂詞。")]
	public Func<IReadOnlyList<str>, bool> IsAllowed { get; set; }

	[Doc($$"""
	建構子。
	#Prm[{{nameof(Inner)}}][內層讀者。]
	#Prm[{{nameof(IsAllowed)}}][路徑白名單謂詞。]
	""")]
	public partial FilteredCfgReader(ICfgReader Inner, Func<IReadOnlyList<str>, bool> IsAllowed);

	public str Name {
		get {
			return Inner.Name;
		}
		set {
			Inner.Name = value;
		}
	}

	public partial bool TryGet(IReadOnlyList<str> Path, out obj? Got, out ICfgReader? Src);
	public partial void Reload();
	public partial Task<nil> Reload(CT Ct);
}
