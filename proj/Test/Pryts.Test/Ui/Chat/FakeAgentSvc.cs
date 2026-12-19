namespace Pryts.Test.Ui.Chat;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
假的會話服務：讓用例自己決定一輪之內吐哪些事件與增量。

*為何自己實現接口而不是用 mock 庫*: 用例要看的是「事件到達順序」與「Prompt 收到什麼」，
    一個十幾行的類別就夠，還能把腳本寫在同一處。
""")]
public class FakeAgentSvc : IAgentSvc {
	[Doc("每次 Prompt 的實作；用例在其中透過 sink 吐事件與增量。")]
	public Func<PromptReq, IAgentEvSink?, CT, Task<str>> PromptImpl { get; set; } =
		(_, _, _) => Task.FromResult(SvcStopReason.EndTurn);

	[Doc("收到的提示請求；用來斷言 SessionId、文字與圖片。")]
	public List<PromptReq> Reqs { get; } = [];

	[Doc("收到的接收端；少數用例要直接操作它。")]
	public List<IAgentEvSink?> Sinks { get; } = [];

	[Doc("被取消過的會話 id；停止用例據此確認真的通知了服務。")]
	public List<str> Cancelled { get; } = [];

	[Doc("Follow 要吐的事件腳本；沒設定時是空串流。")]
	public IList<SessEv> FollowScript { get; set; } = [];

	[Doc("按會話分開的 Follow 腳本；重新生成會切到新會話，故需要分別回放。")]
	public Dictionary<str, IList<SessEv>> FollowBySess { get; } = [];

	[Doc("Fork 的實作；默認造一個 id 為 fork-N、ParentId 指向來源的空會話。")]
	public Func<str, str?, CT, Task<SessMeta>> ForkImpl { get; set; } = (SessId, _, _) =>
		Task.FromResult(new SessMeta { Id = "fork-1", ParentId = SessId, Cwd = "" });

	[Doc("Fork 被呼叫的記錄：(來源會話, 截止事件 id)。")]
	public List<(str SessId, str? FromEvId)> Forks { get; } = [];

	[Doc("CreateSess 被呼叫的記錄：(工作目錄, 模型)；`/clear` 用它確認沿用了原會話的設定。")]
	public List<(str? Cwd, str? Model)> Created { get; } = [];

	public Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		Created.Add((Cwd, Model));
		return Task.FromResult(new SessMeta {
			// 每次給不同 id：清空、重新生成都會用到「新會話」，撞 id 會讓斷言失去意義。
			Id = "new-" + Created.Count,
			Cwd = Cwd ?? "",
			Model = Model,
		});
	}

	public Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		Reqs.Add(Req);
		Sinks.Add(Sink);
		return PromptImpl(Req, Sink, Ct);
	}

	public Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		Forks.Add((SessId, FromEvId));
		return ForkImpl(SessId, FromEvId, Ct);
	}

	public void Cancel(str SessId) {
		Cancelled.Add(SessId);
	}

	public async IAsyncEnumerable<SessEv> Follow(
		str SessId,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct,
		Action? OnReplayEnd = null
	) {
		var Script = FollowBySess.TryGetValue(SessId, out var Scripted) ? Scripted : FollowScript;
		foreach (var Ev in Script) {
			Ct.ThrowIfCancellationRequested();
			yield return Ev;
			await Task.Yield();
		}
		OnReplayEnd?.Invoke();
	}

	[Doc("可選的會話存儲；SetCwd 成功時把新目錄寫回中繼資料，讓測試看得到引擎副作用。")]
	public FakeSessionStore? Store { get; set; }

	[Doc("收到的 SetCwd 呼叫記錄：(會話 id, 正規化後的新目錄)。")]
	public List<(str SessId, str Cwd)> SetCwds { get; } = [];

	public Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct) {
		// 種子版：保留呼叫方給的 Id/ParentId，其餘照 CreateSess 的規則。
		Created.Add((Seed.Cwd, Seed.Model));
		Seed.Cwd ??= "";
		return Task.FromResult(Seed);
	}

	public Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct) {
		throw new NotSupportedException("FakeAgentSvc 不支援排隊投遞。");
	}

	public async Task SetCwd(str SessId, str NewCwd, CT Ct) {
		// 記錄呼叫；有 Store 時同步更新中繼資料（成功後才寫）。
		SetCwds.Add((SessId, NewCwd));
		if (Store is not null) {
			var Meta = await Store.Get(SessId, Ct);
			if (Meta is not null) {
				Meta.Cwd = NewCwd;
				await Store.UpdateMeta(Meta, Ct);
			}
		}
	}

	public Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct) {
		return Task.FromResult<LastUserMsgLoc?>(null);
	}

	public bool IsTurnRunning(str SessId) {
		return false;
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


[Doc("""
記憶體版會話存儲：給只關心「命令有沒有動到中繼資料」的用例用。

*為何不用真的檔案*: 斜線命令測的是 Vm 的行為，不該為了它去建臨時目錄；
需要真檔案行為的用例在引擎那邊已經有了。
""")]
public class FakeSessionStore : ISessionStore {
	[Doc("會話 id → 中繼資料。")]
	public Dictionary<str, SessMeta> Metas { get; } = [];

	[Doc("會話 id → 事件。")]
	public Dictionary<str, List<SessEv>> Evs { get; } = [];

	[Doc("附件相對路徑 → 內容。")]
	public Dictionary<str, ImgIn> Attachments { get; } = [];

	i32 _Seq;
	i32 _AttSeq;

	public Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		var Id = str.IsNullOrWhiteSpace(Meta.Id) ? "s" + (++_Seq) : Meta.Id;
		var Now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		var M = new SessMeta {
			Id = Id,
			Cwd = Meta.Cwd,
			Title = Meta.Title,
			Model = Meta.Model,
			ParentId = Meta.ParentId,
			CreatedAt = Meta.CreatedAt == 0 ? Now : Meta.CreatedAt,
			UpdatedAt = Now,
		};
		Metas[Id] = M;
		Evs[Id] = [];
		return Task.FromResult(M);
	}

	public Task<IList<SessMeta>> List(CT Ct) {
		IList<SessMeta> R = Metas.Values
			.OrderByDescending(x => x.UpdatedAt)
			.ToList();
		return Task.FromResult(R);
	}

	public Task<SessMeta?> Get(str SessId, CT Ct) {
		Metas.TryGetValue(SessId, out var M);
		return Task.FromResult(M);
	}

	public Task Delete(str SessId, CT Ct) {
		Metas.Remove(SessId);
		Evs.Remove(SessId);
		Attachments.Remove(SessId);
		return Task.CompletedTask;
	}

	public Task UpdateMeta(SessMeta Meta, CT Ct) {
		if (!Metas.TryGetValue(Meta.Id, out var M)) {
			throw new InvalidOperationException($"會話不存在：{Meta.Id}");
		}
		M.Cwd = Meta.Cwd;
		M.Title = Meta.Title;
		M.Model = Meta.Model;
		M.ParentId = Meta.ParentId;
		return Task.CompletedTask;
	}

	public Task Append(str SessId, SessEv Ev, CT Ct) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			throw new InvalidOperationException($"會話不存在：{SessId}");
		}
		List.Add(Ev);
		Metas[SessId].UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		return Task.CompletedTask;
	}

	public async IAsyncEnumerable<SessEv> Read(
		str SessId,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct
	) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			yield break;
		}
		// 先快照：用例可能在列舉期間追加事件。
		foreach (var Ev in List.ToArray()) {
			Ct.ThrowIfCancellationRequested();
			yield return Ev;
			await Task.Yield();
		}
	}

	public Task<IList<AttachmentRef>> AppendAttachments(
		str SessId, IList<ImgIn> Images, CT Ct
	) {
		var R = new List<AttachmentRef>();
		foreach (var Img in Images) {
			var Id = "a" + (++_AttSeq);
			var Rel = "attachments/" + Id;
			Attachments[Rel] = Img;
			R.Add(new AttachmentRef {
				Id = Id,
				MediaType = Img.MediaType,
				RelPath = Rel,
				SizeBytes = Img.Base64.Length,
			});
		}
		return Task.FromResult<IList<AttachmentRef>>(R);
	}

	public Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		if (!Attachments.TryGetValue(Ref.RelPath, out var Img)) {
			throw new FileNotFoundException($"附件不存在：{Ref.RelPath}");
		}
		return Task.FromResult(Img);
	}
}

[Doc("假壓縮器：只記錄呼叫與回傳預設結果，不真的生成摘要。")]
public class FakeCompactor : ICompactor {
	[Doc("ForceCompact 的回傳值。")]
	public bool Result { get; set; }

	[Doc("ForceCompact 被呼叫的次數。")]
	public i32 ForceCalls { get; set; }

	[Doc("MaybeCompact 被呼叫的次數。")]
	public i32 MaybeCalls { get; set; }

	public Task<bool> MaybeCompact(str SessId, CT Ct) {
		MaybeCalls++;
		return Task.FromResult(Result);
	}

	public Task<bool> ForceCompact(str SessId, CT Ct) {
		ForceCalls++;
		return Task.FromResult(Result);
	}
}
