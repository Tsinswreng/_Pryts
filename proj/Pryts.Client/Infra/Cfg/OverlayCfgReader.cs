namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;

[Doc($$"""
兩層疊加的配置讀者：先問 {{nameof(Primary)}}（工作目錄層），未命中再問 {{nameof(Fallback)}}（全局兩層）。

*與 {{nameof(ILayeredCfgAccessor)}} 的差別*: 這是只讀、無事件訂閱的輕量視圖，
用來把「某會話的有效配置」即時組合出來；寫入仍只走全局可寫源，
不把任何 per-session 狀態寫回全局門面。
""")]
public partial class OverlayCfgReader : ICfgReader {
	[Doc("高優先級讀者（工作目錄白名單層）。")]
	public ICfgReader Primary { get; set; }

	[Doc("低優先級讀者（全局兩層）。")]
	public ICfgReader Fallback { get; set; }

	[Doc($$"""
	建構子。
	#Prm[{{nameof(Primary)}}][高優先級讀者。]
	#Prm[{{nameof(Fallback)}}][低優先級讀者。]
	""")]
	public partial OverlayCfgReader(ICfgReader Primary, ICfgReader Fallback);

	public str Name {
		get {
			return Fallback.Name;
		}
		set {
			Fallback.Name = value;
		}
	}

	public partial bool TryGet(IReadOnlyList<str> Path, out obj? Got, out ICfgReader? Src);
	public partial void Reload();
	public partial Task<nil> Reload(CT Ct);
}
