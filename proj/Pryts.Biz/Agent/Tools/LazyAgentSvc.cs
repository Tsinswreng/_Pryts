namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
延遲解析的 {{nameof(IAgentSvc)}} 代理。

*為何需要它*: 工具註冊表在建構時會把每個工具都建起來, 而 `subagent`／`interrupt_agent`
需要 {{nameof(IAgentSvc)}}; 但 {{nameof(IAgentSvc)}} 自己的建構子又需要工具註冊表,
直接注入就成了循環依賴。用代理把「解析引擎」延到工具真正執行的那一刻,
那時容器早已建好, 不會再撞循環。

*為何不是 `Func<IAgentSvc?>`*: 代理不改工具的建構子簽名, 既有的工具與測試都不必動。

*同步紀律（審查擴-2）*: 本代理**全量轉發**接口的每一個成員——接口每長一個成員,
這裏必須同步補一條轉發, 不許依賴接口的默認實現（默認拋會讓經代理的呼叫
得到「不支援」的假訊息, 而真引擎明明支援）。
新增成員後若忘記補轉發, 請把它當缺陷修。
""")]
public partial class LazyAgentSvc : IAgentSvc{
	[Doc("容器; 只在真正呼叫時才被解析。")]
	public IServiceProvider Sp {get;set;}

	[Doc("真正的引擎; 每次取用都向容器要, 保證拿到的是同一個單例。")]
	IAgentSvc Real{
		get{
			return (IAgentSvc)Sp.GetService(typeof(IAgentSvc))!;
		}
	}

	[Doc("容器裡可能沒有引擎(測試或精簡裝配), 故對外提供可空判斷。")]
	public IAgentSvc? TryReal{
		get{
			return Sp.GetService(typeof(IAgentSvc)) as IAgentSvc;
		}
	}

	[Doc($$"""
	建立代理。
	#Prm[{{nameof(Sp)}}][裝配容器。]
	""")]
	public partial LazyAgentSvc(IServiceProvider Sp);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc("轉呼叫真正的引擎（種子版建立入口, 審查擴-3）。")]
	public partial Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc("轉呼叫真正的引擎（排隊投遞, 審查需-2）。")]
	public partial Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct);

	[Doc("轉呼叫真正的引擎（工作目錄切換, 審查需-2）。")]
	public partial Task SetCwd(str SessId, str NewCwd, CT Ct);

	[Doc("轉呼叫真正的引擎（定位最後一條用戶訊息, 審查耦-3）。")]
	public partial Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct);

	[Doc("轉呼叫真正的引擎（標題把手, 審查三性-3）。")]
	// 標題把手是屬性；實現見下面的 LastTitleWork 屬性（接口形狀不可寫成方法）。

	[Doc("轉呼叫真正的引擎（在跑輪查詢, 審查效-5）。")]
	public partial bool IsTurnRunning(str SessId);

	[Doc("轉呼叫真正的引擎（標題把手, 審查三性-3）。屬性形狀與接口一致, 不可寫成同名方法。")]
	public Task? LastTitleWork {
		get {
			return Real.LastTitleWork;
		}
	}

	[Doc("轉呼叫真正的引擎。")]
	public partial void Cancel(str SessId);

	[Doc("轉呼叫真正的引擎。")]
	public partial IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd = null);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task Rewind(str SessId, str BeforeEvId, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct);
}
