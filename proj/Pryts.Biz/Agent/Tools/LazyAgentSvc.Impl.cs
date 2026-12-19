namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

// 實現文件：只放 LazyAgentSvc 的函數實現，聲明見 LazyAgentSvc.cs。
// 全量轉發——見聲明檔「同步紀律」: 接口長新成員, 這裏同步補轉發。
public partial class LazyAgentSvc{

	public partial LazyAgentSvc(IServiceProvider Sp){
		this.Sp = Sp;
	}

	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct){
		return Real.CreateSess(Cwd, Model, Ct);
	}

	public partial Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct){
		return Real.CreateSessV2(Seed, Ct);
	}

	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct){
		return Real.Prompt(Req, Sink, Ct);
	}

	public partial Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct){
		return Real.Send(Req, Slot, Sink, Ct);
	}

	public partial Task SetCwd(str SessId, str NewCwd, CT Ct){
		return Real.SetCwd(SessId, NewCwd, Ct);
	}

	public partial Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct){
		return Real.FindLastUserMsg(SessId, Ct);
	}

	public partial bool IsTurnRunning(str SessId){
		return Real.IsTurnRunning(SessId);
	}

	public partial void Cancel(str SessId){
		Real.Cancel(SessId);
	}

	public partial IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd){
		return Real.Follow(SessId, Ct, OnReplayEnd);
	}

	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct){
		return Real.Fork(SessId, FromEvId, Ct);
	}

	public partial Task Rewind(str SessId, str BeforeEvId, CT Ct){
		return Real.Rewind(SessId, BeforeEvId, Ct);
	}

	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct){
		return Real.RewindTurn(SessId, TurnStartId, Ct);
	}

	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct){
		return Real.DeleteTurn(SessId, TurnStartEvId, Ct);
	}
}
