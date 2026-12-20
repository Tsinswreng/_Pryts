namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc("測試用的應用儲存區：指向每個用例自己的臨時目錄，避免碰真實使用者資料。")]
public class TmpBaseDir : IAppPaths {
	public str Dir { get; set; } = "";

	public str GetBaseDir() {
		return Dir;
	}

	public str GetDataDir() {
		return Path.Combine(Dir, IAppPathsExtn.DataDirName);
	}
}

[Doc("可改的引擎配置來源；用例用它調步數上限、壓縮閾值與權限模式。")]
public class FakeCfgSrc : IAgentCfgSrc {
	[Doc("當前配置；用例直接改它。")]
	public AgentCfg _Cur { get; set; } = new();

	public AgentCfg Cur {
		get {
			return _Cur;
		}
	}
}

[Doc("腳本化的假模型：每次 Stream 依序取一份腳本，用完後重複最後一份。")]
public class FakeLlm : ILLM {
	[Doc("收到的請求；用例用來斷言歷史投影與工具聲明。")]
	public List<LlmReq> Reqs { get; } = [];

	[Doc("剩餘的腳本；每份對應一次 Stream 呼叫。")]
	public Queue<IList<LlmChunk>> Scripts { get; } = new();

	[Doc("""
	腳本吐完之後是否一直掛著直到被取消。
	*為何需要*: 取消用例要驗證「串流中途被打斷」，不能讓腳本自然結束。
	""")]
	public bool HoldAfterChunks { get; set; }

	[Doc("最後一份腳本；腳本用完時重複使用，故「一直要求工具」這類用例只需給一份。")]
	public IList<LlmChunk> LastScript { get; set; } = [new LlmChunk { Kind = ELlmChunk.Done, StopReason = "stop" }];

	[Doc("串流被取消的次數；取消用例據此確認確實打斷了模型。")]
	public i32 CancelledCount { get; set; }

	public async IAsyncEnumerable<LlmChunk> Stream(
		LlmReq Req,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct
	) {
		// 1: 取出本次要吐的腳本。這一步在第一次 MoveNext 時才執行，但對斷言而言時機不重要。
		IList<LlmChunk> Script;
		lock (Scripts) {
			Reqs.Add(Req);
			Script = Scripts.Count > 0 ? Scripts.Dequeue() : LastScript;
		}

		// 2: 依序吐片段；每個片段前檢查取消，模擬供應商串流的即時中止。
		foreach (var Chunk in Script) {
			try {
				Ct.ThrowIfCancellationRequested();
			}
			catch (OperationCanceledException) {
				CancelledCount++;
				throw;
			}
			yield return Chunk;
		}

		// 3: 需要「卡住等取消」的用例：腳本之後掛在無限延遲上，取消時拋 OCE。
		if (HoldAfterChunks) {
			try {
				await Task.Delay(Timeout.Infinite, Ct);
			}
			catch (OperationCanceledException) {
				CancelledCount++;
				throw;
			}
		}
	}
}

[Doc("假工具：行為由用例給的委託決定，其餘（聲明、名稱）照正常工具填。")]
public class FakeTool : ITool {
	public ToolDef Def { get; set; } = new() {
		Name = "fake",
		Description = "測試用工具",
	};

	[Doc("工具本體；用例在其中回傳成功或失敗的 ToolOut。")]
	public Func<ToolCall, IToolCtx, CT, Task<ToolOut>> Fn { get; set; } =
		(_, _, _) => Task.FromResult(new ToolOut { Content = "ok" });

	public Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		return Fn(Call, Ctx, Ct);
	}
}

[Doc("假工具註冊表：就是一張清單，按名查找。")]
public class FakeTools : IToolRegistry {
	public IList<ITool> All { get; set; } = [];

	public ITool? Find(str Name) {
		return All.FirstOrDefault(x => x.Def.Name == Name);
	}
}

[Doc("""
記錄型事件接收端：把收到的事件與增量都存起來，供用例斷言順序與內容。

*為何不寫成一個大字串*: 斷言要看事件種類與欄位，保留結構比保留文字有用。
""")]
public class RecordingSink : IAgentEvSink {
	[Doc("收到的持久事件，按到達順序。")]
	public List<SessEv> Evs { get; } = [];

	[Doc("收到的瞬時增量，按到達順序。")]
	public List<AgentDelta> Deltas { get; } = [];

	[Doc("第一條正文增量到達時完成；取消用例用它等到「已經開始生成」。")]
	public TaskCompletionSource<bool> FirstText { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	public Task OnEv(SessEv Ev, CT Ct) {
		lock (Evs) {
			Evs.Add(Ev);
		}
		return Task.CompletedTask;
	}

	public Task OnDelta(AgentDelta Delta, CT Ct) {
		lock (Deltas) {
			Deltas.Add(Delta);
		}
		if (Delta.Kind == EAgentDeltaKind.Text) {
			FirstText.TrySetResult(true);
		}
		return Task.CompletedTask;
	}
}
