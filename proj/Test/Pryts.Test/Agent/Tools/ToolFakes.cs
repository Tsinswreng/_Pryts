namespace Pryts.Test.Agent.Tools;

using System.Runtime.CompilerServices;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
工具測試用的假會話存儲：只在內存裡保存中繼資料與事件。

*只實作工具會用到的部分*：`Create`／`List`／`Get`／`Append`／`Read`；
附件兩個方法給最小實現（本組工具不碰圖片）。
""")]
public sealed class FakeSessionStore : ISessionStore {
	[Doc("全部會話；順序即 List 的順序。")]
	public List<SessMeta> Metas {get;} = [];

	[Doc("按會話 id 的事件日誌。")]
	public Dictionary<str, List<SessEv>> Evs {get;} = new(StringComparer.Ordinal);

	public Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		if (str.IsNullOrWhiteSpace(Meta.Id)) {
			Meta.Id = Guid.NewGuid().ToString("N");
		}
		if (Meta.CreatedAt == 0) {
			Meta.CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		}
		Meta.UpdatedAt = Meta.CreatedAt;
		Metas.Add(Meta);
		Evs[Meta.Id] = [];
		return Task.FromResult(Meta);
	}

	public Task<IList<SessMeta>> List(CT Ct) {
		return Task.FromResult<IList<SessMeta>>(Metas.ToList());
	}

	public Task<SessMeta?> Get(str SessId, CT Ct) {
		return Task.FromResult(Metas.FirstOrDefault(One => One.Id == SessId));
	}

	public Task Delete(str SessId, CT Ct) {
		Metas.RemoveAll(One => One.Id == SessId);
		Evs.Remove(SessId);
		return Task.CompletedTask;
	}

	public Task UpdateMeta(SessMeta Meta, CT Ct) {
		var Index = Metas.FindIndex(One => One.Id == Meta.Id);
		if (Index >= 0) {
			Metas[Index] = Meta;
		}
		return Task.CompletedTask;
	}

	public Task Append(str SessId, SessEv Ev, CT Ct) {
		lock (Evs) {
			if (!Evs.TryGetValue(SessId, out var List)) {
				List = [];
				Evs[SessId] = List;
			}
			List.Add(Ev);
			var Meta = Metas.FirstOrDefault(One => One.Id == SessId);
			if (Meta is not null) {
				Meta.UpdatedAt = Ev.Ts;
			}
		}
		return Task.CompletedTask;
	}

	public async IAsyncEnumerable<SessEv> Read(
		str SessId
		,[EnumeratorCancellation] CT Ct
	) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			yield break;
		}
		foreach (var Ev in List) {
			await Task.Yield();
			yield return Ev;
		}
	}

	public Task<IList<AttachmentRef>> AppendAttachments(
		str SessId
		,IList<ImgIn> Images
		,CT Ct
	) {
		return Task.FromResult<IList<AttachmentRef>>([]);
	}

	public Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		throw new FileNotFoundException(Ref.RelPath);
	}
}

[Doc("""
假會話服務：`Prompt` 會往子會話日誌寫一輪最小事件，並回可設定的最終回覆。

*為何要寫事件*：子智能體工具靠「讀子的日誌取最後一條 AssistantMsg」回填，
只回傳字串而不落事件會讓那條路徑測不到。
""")]
public sealed class FakeAgentSvc : IAgentSvc {
	[Doc("建立子會話時用的存儲。")]
	public FakeSessionStore Store {get;set;}

	[Doc("子的最終回覆文字。")]
	public str Reply {get;set;} = "child reply";

	[Doc("為真時 `Prompt` 直接拋，用於測失敗路徑。")]
	public bool ThrowOnPrompt {get;set;}

	[Doc("非 null 時 `Prompt` 會先等這個閘門；用於製造並行派工。")]
	public TaskCompletionSource<bool>? PromptGate {get;set;}

	[Doc("收到過的提示請求。")]
	public List<PromptReq> Prompts {get;} = [];

	[Doc("被要求中斷的會話 id。")]
	public List<str> Cancelled {get;} = [];

	public FakeAgentSvc(FakeSessionStore Store) {
		this.Store = Store;
	}

	public Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		return Store.Create(new SessMeta {
			Cwd = Cwd ?? "",
			Model = Model,
			Title = "",
		}, Ct);
	}

	public Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct) {
		// 種子版直通存儲: SubagentTool 走引擎入口建子會話（審查工-6）, 樁要跟著提供。
		return Store.Create(Seed, Ct);
	}

	public bool IsTurnRunning(str SessId) {
		// 顯式登記表: 用例要模擬「在跑的輪」時把會話 id 放進來
		//（審查效-5 後 running 以記憶體登記爲準, 不再從日誌反推）。
		return RunningSessions.Contains(SessId);
	}

	[Doc("被登記爲「有一輪在跑」的會話 id 集合。")]
	public HashSet<str> RunningSessions {get;} = new(StringComparer.Ordinal);

	public async Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		Prompts.Add(Req);
		if (ThrowOnPrompt) {
			throw new InvalidOperationException("fake prompt failure");
		}
		if (PromptGate is not null) {
			await PromptGate.Task.WaitAsync(Ct);
		}

		var Start = SessEvMk.TurnStart();
		await Store.Append(Req.SessId, Start, Ct);
		var Msg = SessEvMk.AssistantMsg(Reply, null, Req.Model);
		await Store.Append(Req.SessId, Msg, Ct);
		var End = SessEvMk.TurnEnd("end_turn");
		await Store.Append(Req.SessId, End, Ct);
		return "end_turn";
	}

	public void Cancel(str SessId) {
		Cancelled.Add(SessId);
	}

	public Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		var Parent = Store.Metas.FirstOrDefault(One => One.Id == SessId)
			?? throw new InvalidOperationException($"Session `{SessId}` was not found.");
		return Store.Create(new SessMeta {
			Cwd = Parent.Cwd,
			Model = Parent.Model,
			Title = Parent.Title,
			ParentId = Parent.Id,
		}, Ct);
	}

	public IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd = null) {
		return Store.Read(SessId, Ct);
	}

	public Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援排隊投遞。");
	}

	public async Task SetCwd(str SessId, str NewCwd, CT Ct) {
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is not null) {
			Meta.Cwd = NewCwd;
			await Store.UpdateMeta(Meta, Ct);
		}
	}

	public Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct) {
		return Task.FromResult<LastUserMsgLoc?>(null);
	}

	public Task? LastTitleWork => null;

	public Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 Rewind。");
	}

	public Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 RewindTurn。");
	}

	public Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援 DeleteTurn。");
	}
}

[Doc("假提問接縫：回可設定的答案，並記下最後一次請求。")]
public sealed class FakeUserAsk : IUserAsk {
	[Doc("要回傳的答案。")]
	public AskAns Answer {get;set;} = new() { Selected = "A" };

	[Doc("最後一次提問請求。")]
	public AskReq? Last {get;set;}

	public Task<AskAns> Ask(AskReq Req, CT Ct) {
		Last = Req;
		return Task.FromResult(Answer);
	}
}


[Doc("測試用的應用儲存區根目錄；直接回傳指定路徑。")]
public sealed class FakeBaseDir : IAppPaths {
	[Doc("要回傳的根目錄。")]
	public str Path {get;set;} = "";

	public str GetBaseDir() {
		return Path;
	}

	public str GetDataDir() {
		return System.IO.Path.Combine(Path, IAppPathsExtn.DataDirName);
	}
}


[Doc("測試用的引擎配置來源；直接回傳可設定的 `AgentCfg`。")]
public sealed class FakeAgentCfgSrc : IAgentCfgSrc {
	[Doc("當前的引擎配置。")]
	public AgentCfg Cur {get;set;} = new();
}
