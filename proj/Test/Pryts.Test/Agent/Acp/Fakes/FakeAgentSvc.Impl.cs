namespace Pryts.Test.Agent.Acp.Fakes;

using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(FakeAgentSvc)}} 的實現。")]
public partial class FakeAgentSvc {
	public partial async Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		// 1: 每次給一個新的 id; 真實引擎產生 ULID, 測試不需要那個強度。
		_Seq++;
		var Meta = new SessMeta {
			Id = $"sess-{_Seq}",
			Cwd = string.IsNullOrEmpty(Cwd) ? DefaultCwd : Cwd,
			Title = "",
			Model = DefaultModel ?? Model,
		};
		// 2: 有持久化層就寫進去——真實引擎也是這樣, 否則 session/list 看不到新會話。
		if (Store is not null) {
			Meta = await Store.Create(Meta, Ct).ConfigureAwait(false);
		}
		return Meta;
	}

	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		// 1: 記下請求, 測試才能斷言 ACP 層有沒有把文字、圖片、模型帶對。
		Prompts.Add(Req);
		// 2: 通知測試「已經進到引擎裡」; 取消測試要確定時序。
		PromptStarted.TrySetResult();
		// 3: 有腳本就照腳本跑, 沒有就當場正常結束。
		return OnPrompt is null ? Task.FromResult(EndTurn) : OnPrompt(Req, Sink, Ct);
	}

	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		// 1: 造一個有父會話的新會話; ACP 端目前不暴露 fork, 但介面必須成立。
		_Seq++;
		var Meta = new SessMeta {
			Id = $"sess-{_Seq}",
			Cwd = DefaultCwd,
			ParentId = SessId,
			Model = DefaultModel,
		};
		return Task.FromResult(Meta);
	}

	public partial void Cancel(str SessId) {
		// 1: 只記錄; 真正的取消是測試腳本自己看令牌。
		CancelledSessIds.Add(SessId);
	}

	public partial async IAsyncEnumerable<SessEv> Follow(str SessId, [System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct, Action? OnReplayEnd) {
		// 1: 測試不跟隨會話; 給一個空流讓介面成立。
		OnReplayEnd?.Invoke();
		await Task.CompletedTask;
		yield break;
	}

	public partial async Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct) {
		// 種子版：保留呼叫方給的 Id/ParentId；有 Store 就落地。
		if (str.IsNullOrWhiteSpace(Seed.Id)) {
			_Seq++;
			Seed.Id = $"sess-{_Seq}";
		}
		if (Store is not null) {
			Seed = await Store.Create(Seed, Ct).ConfigureAwait(false);
		}
		return Seed;
	}

	public partial Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援排隊投遞。");
	}

	public partial async Task SetCwd(str SessId, str NewCwd, CT Ct) {
		SetCwds.Add((SessId, NewCwd));
		if (Store is not null) {
			var Meta = await Store.Get(SessId, Ct).ConfigureAwait(false);
			if (Meta is not null) {
				Meta.Cwd = NewCwd;
				await Store.UpdateMeta(Meta, Ct).ConfigureAwait(false);
			}
		}
	}

	public partial Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct) {
		return Task.FromResult<LastUserMsgLoc?>(null);
	}

	public partial bool IsTurnRunning(str SessId) {
		return false;
	}

	public partial Task? LastTitleWork {
		get {
			return null;
		}
	}

	public partial Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 Rewind。");
	}

	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 RewindTurn。");
	}

	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 DeleteTurn。");
	}
}
