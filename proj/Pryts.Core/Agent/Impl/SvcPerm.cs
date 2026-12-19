namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
{nameof(ISvcPerm)} 的默認實現：把 {{nameof(IAgentCfgSrc)}} 的當前值原樣轉出來。

*不在這裡做緩存*: 權限模式可以在會話進行中被切換，緩存一份就必須有人負責失效；
配置對象本身已經是內存裡的一個欄位，每次讀它比維護失效邏輯便宜。
""")]
public class SvcPerm : ISvcPerm {
	[Doc("配置來源；由宿主裝配，引擎不認識 KeysAppCfg。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc("建構子；配置來源不可為 null，否則權限判斷會靜默變成默認值。")]
	public SvcPerm(IAgentCfgSrc Cfg) {
		this.Cfg = Cfg;
	}

	public EPermMode Cur {
		get {
			return Cfg.Cur.PermMode;
		}
	}

	public bool IsFull {
		get {
			return Cfg.Cur.PermMode == EPermMode.Full;
		}
	}

	public EPermMode CurFor(str? Cwd) {
		// 逐次按會話目錄解析：工作目錄層的白名單不含 PermMode，故安全鍵永遠來自全局；
		// 但接口保留按會話解析的形狀，日後若要做「會話級權限」只改這一處。
		return str.IsNullOrWhiteSpace(Cwd) ? Cur : Cfg.CurFor(null, Cwd).PermMode;
	}
}
