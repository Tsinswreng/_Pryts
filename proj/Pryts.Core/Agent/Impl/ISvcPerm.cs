namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
權限門面：引擎與工具只問它「當前是哪一檔」，不各自去讀配置。

*為何要這一層*: 權限模式是整個會話共用的運行期狀態，會被界面切換、
也會寫進 {{nameof(Pryts.Core.Session.SessEv)}} 的 CfgChange 事件。
把它收在一個門面後面，將來要加第三檔或逐工具白名單時，呼叫方不必改。
""")]
public interface ISvcPerm {
	[Doc("當前的權限模式；每次取用時才讀配置，故界面切換後下一步即生效。")]
	EPermMode Cur {get;}

	[Doc("是否為完全權限；工具作者用它做最常見的一次判斷。")]
	bool IsFull {get;}

	[Doc($$"""
	按工作目錄解析權限模式（審查架-3）。
	*為何需要*: 權限判斷以會話自己的工作目錄語義為入口；測試樁與不支援解析的實現默認回 {{nameof(Cur)}}。
	#Prm[{{nameof(Cwd)}}][會話工作目錄；空時回 {{nameof(Cur)}}。]
	""")]
	EPermMode CurFor(str? Cwd) {
		return Cur;
	}
}
