namespace Pryts.Core.Agent;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IAgentSvc)}} 的默認實現：一輪多步的循環。
一步＝一次模型請求＋它要求的工具。一輪由 {{nameof(SvcAgent.Prompt)}} 開，做完所有欠下的工作才關。
流程照 dsh 的輪次流程：

```
TurnStart
  （開步前）MaybeCompact → 必要時追加 Compact，歷史由摘要重建
  UserMsg（含附件引用）
  每一步：
    BuildSystem + BuildHistory → ILLM.Stream（可重試失敗整步重試）
    邊收邊把正文／思考增量送到 sink（不進日誌）
    追加 AssistantMsg（完整正文）→ 追加 Usage
    對每個 ToolCall：追加 ToolCall → 執行 → 追加 ToolResult
    （本步工具之後）消費 NextStep 排隊訊息，作爲 UserMsg 插入當前輪
    有工具調用就進下一步；沒有就結束
TurnEnd（停止原因）
```

*為何先壓縮再寫用戶訊息*: 壓縮的語義是「摘要取代它之前的全部歷史」。若先把本輪用戶訊息
寫進日誌再壓，那條訊息會被算進被取代的範圍，模型下一步就看不到用戶剛說的話。

*為何工具結果必須全部回填*: 供應商要求每個 tool_call 都有對應的 tool 結果，缺一條就讓
下一輪請求直接失敗。故取消或出錯時，未完成的調用會補一條失敗結果，而不是留著空洞。

*重入*: 同一會話同時只跑一輪；第二次 {{nameof(SvcAgent.Prompt)}} 直接拒絕（拋）。
要排隊的場景走 {{nameof(SvcAgent.Send)}}（審查需-2）。

*取捨（審查 2-18）: 引擎實現留在 Core*: 引擎直接消費 Core 的全部契約（事件、工具、模型、存儲接口）,
又沒有任何檔案系統或網路依賴; 放 Biz 不會減少依賴、只會讓契約層自引用。
代價是 Core 帶着一段有狀態的編排邏輯——以契約窄接口（{{nameof(IAgentSvc)}}）對外, 可接受。

*取消*: {{nameof(SvcAgent.Cancel)}} 觸發本輪的 CTS；串流與工具的令牌同時失效。
已生成的正文留在 Err 事件裡，但不進模型歷史（投影略過 Err）。
""")]
public partial class SvcAgent : IAgentSvc, IDisposable {
	[Doc("會話事件來源；所有狀態都由它讀出與追加。")]
	public ISessionStore Store { get; set; }

	[Doc("系統提示與歷史的組裝者。")]
	public IPromptBuilder PromptBuilder { get; set; }

	[Doc("上下文壓縮器；每輪開步前問一次要不要壓。")]
	public ICompactor Compactor { get; set; }

	[Doc("模型接入。")]
	public ILLM Llm { get; set; }

	[Doc("工具註冊表；按名查找並提供給模型的工具聲明。")]
	public IToolRegistry Tools { get; set; }

	[Doc("權限門面；工具執行時看到的是當下的模式。")]
	public ISvcPerm Perm { get; set; }

	[Doc("引擎配置來源；步數上限、並行上限與默認模型從這裡取。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc($$"""
	模型能力來源（審查需-1）; 可爲 null。

	*null＝能力未知*: 引擎不過濾工具、不拒圖片, 行爲與舊版一致。
	宿主接上模型目錄（經裝配映射）後行爲自動收緊, 引擎代碼不動。
	""")]
	public IModelCapSrc? ModelCaps { get; set; }

	[Doc($$"""
	會話標題生成器；首輪正常結束後補一次標題。
	*可為 null*: 測試或無界面嵌入時不需要標題生成，關掉它才不會讓假模型的腳本被額外請求吃掉。
	""")]
	public ISvcTitleGen? TitleGen { get; set; }

	[Doc($$"""
	最近一次標題生成工作（引擎把手; 接口層另有隻讀的 {{nameof(IAgentSvc.LastTitleWork)}}）。

	*為何不對外等待*: 標題是收尾之後的錦上添花，不該讓 `Prompt` 多等一次模型請求；
	但測試與診斷需要一個把手確認它真的跑完，故留這個屬性。
	*何時清掉*: 下一次啟動標題生成時覆蓋、{{nameof(Dispose)}} 時置空。
	刻意不在任務完成時清：呼叫方可能在完成之後才來讀這個把手，
	那時回 null 會讓「確認它跑完」這件事變得靠運氣；留一個已完成任務的引用成本可忽略。
	""")]
	public Task? LastTitleTask {
		get => _LastTitleTask;
		set => _LastTitleTask = value;
	}

	[Doc($$"""
	會話建立後的安全 hook（會話建立完成、中繼資料已落地後呼叫）。
	*用途*: 讓會話級策略（例如子智能體模型選擇策略）在建立當刻快照進日誌，
	符合 dsh「設定只在會話建立時生效」的語義；hook 失敗只警告，不讓建立會話失敗。
	*默認*: 構造子裡若 `Cfg` 同時實作 `ISubagentModelPolicySrc`，就裝上記錄策略的 hook；
	其他宿主可覆寫或設 null 關掉。
	""")]
	public Func<SessMeta, CT, Task>? SessCreatedHook { get; set; }

	[Doc("調用會話建立 hook（若有）；由 CreateSess／CreateSessV2 成功建立後呼叫。")]
	private partial Task RunSessCreatedHook(SessMeta Meta, CT Ct);

	[Doc("""
	會話事件的進程內廣播；Follow 用它接上「訂閱之後」發生的事件。
	默認自建一個，宿主想跨服務共用時可以換掉。
	""")]
	public SessEvFollowHub Hub { get; set; } = new();

	[Doc($$"""
	取消後等這一輪收尾的上限。

	*為何要有上限*: 取消只是請求; 工具不理會取消時, 等待者不能無限等下去。
	默認 30 秒足夠讓正常的一輪收尾, 又不會讓界面永遠停在「停止中」。
	測試或嵌入端可調小。
	""")]
	public TimeSpan TurnWaitTimeout { get; set; } = TimeSpan.FromSeconds(30);

	[Doc($$"""
	「追加即廣播」的三步門面（審查三性-1）。
	引擎常規路徑、工具事件門面與旁路事件通知都經它, 廣播語義只此一份。
	""")]
	public SessEvBroadcaster Broadcaster { get; set; } = null!;

	[Doc($$"""
	日誌改寫器（審查三性-1）。邊界掃描與截斷／刪除的細節在它那裏;
	引擎只保留重入控制（先等在跑的輪收尾）。
	""")]
	public SessRewriter Rewriter { get; set; } = null!;

	[Doc($$"""
	工具聲明快取（審查效-12）。按註冊表版本＋能力過濾鍵取用, 工具集不變時零重建。
	""")]
	public ToolDeclCache DeclCache { get; set; } = null!;

	[Doc("正在跑的輪次：會話 id → 該輪的取消源。用併發字典是為了讓重入判斷是原子的。")]
	readonly ConcurrentDictionary<str, CancellationTokenSource> _Running = new();

	[Doc($$"""
	每個會話「當前這一輪已完成收尾」的信號; 沒有在跑的輪時沒有條目。

	*為何需要它*: {{nameof(Rewind)}}／{{nameof(DeleteTurn)}} 必須先確認引擎真的收完尾
	(補寫完 TurnEnd), 否則改寫日誌之後收尾還會寫進來。取消只是請求, 完成信號才是「已停止」。
	""")]
	readonly ConcurrentDictionary<str, TaskCompletionSource> _TurnDone = new();

	[Doc($$"""
	服務生命週期的取消源：{{nameof(Dispose)}} 時觸發。

	*為何需要*: 背景的標題生成是 detached 任務，若只綁呼叫方的一次性令牌，
	應用退出或宿主換服務時它會一直跑到供應商那邊超時；綁在這裡才能隨服務一起收掉。
	*不與每輪的令牌混用*: 一輪結束不該取消其他會話的收尾工作。
	""")]
	readonly CancellationTokenSource _LifetimeCts = new();

	[Doc("最近一次標題生成工作的欄位；對外只透過 LastTitleTask 讀取。")]
	Task? _LastTitleTask;

	[Doc($$"""
	每個會話上一次寫進日誌的系統提示「穩定鍵」(見 {{nameof(MkSysPromptKey)}})。

	*用途*: 系統提示每步都會重組，但內容多半不變; 每步都寫一條會讓日誌暴增，
	故只在穩定鍵改變時追加一條 SystemPrompt 事件。
	*為何不做清理*: 會話刪除或 fork 後留著舊字串只是幾 KB 記憶體;
	清理需要掛到刪除／fork 路徑上，換來的收益不值得。
	""")]
	readonly ConcurrentDictionary<str, str> _LastSysPromptKey = new();

	[Doc($$"""
	每個會話的待投遞訊息佇列（審查需-2）。
	只在有人 {{nameof(Send)}} 時才建條目; 佇列本身的語義見 {{nameof(AgentMsgQueue)}}。
	""")]
	readonly ConcurrentDictionary<str, AgentMsgQueue> _Queues = new();

	[Doc($$"""
	建構子；七個必備依賴缺一個都會讓某一類事件無處落地。
	#Prm[{{nameof(ModelCaps)}}][模型能力來源; 可空, 未接時引擎不做能力過濾（審查需-1）。]
	""")]
	public partial SvcAgent(
		ISessionStore Store,
		IPromptBuilder PromptBuilder,
		ICompactor Compactor,
		ILLM Llm,
		IToolRegistry Tools,
		ISvcPerm Perm,
		IAgentCfgSrc Cfg,
		IModelCapSrc? ModelCaps = null
	);

	[Doc("建會話；Cwd 給 null 時用進程當前目錄。")]
	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc($$"""
	以種子中繼資料建會話（審查擴-3）。子智能體由此回歸引擎入口:
	{{nameof(SessMeta.ParentId)}}、預生成 id 都進得來, 引擎的登記對子會話同樣生效。
	""")]
	public partial Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct);

	[Doc($$"""
	跑一輪提示，直到本輪結束才返回。

	*錯誤型別*: 入口參數不對（空會話 id、空提示、會話不存在）拋 {{nameof(AgentArgErr)}},
	鍵見 {{nameof(KeysErr)}}.Agent; 呼叫方按鍵分類, 不必再解析訊息文字。
	*重入*: 同一會話已有在跑的一輪時拋 {{nameof(AgentStateErr)}}（鍵 Agent/TurnBusy）,
	由呼叫方先取消或等它結束; 要排隊改用 {{nameof(Send)}}。
	*單輪語義*: 本入口不消費 NextTurn 佇列——排隊投遞的認領者是 {{nameof(Send)}} 的驅動循環。
	""")]
	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	投遞一輪提示; 會話忙時按指定時機排隊, 空閒時立即開跑並成爲佇列的驅動者（審查需-2）。
	語義細節見 {{nameof(IAgentSvc.Send)}}; 取消或出錯的輪不續跑, 停止時未消費的排隊項
	以該輪停止原因完成（訊息未投遞, 呼叫端據停止原因可知）。
	""")]
	public partial Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct);

	[Doc("切換會話工作目錄（審查需-2／功-4）; 語義見 {{nameof(IAgentSvc.SetCwd)}}。目錄不存在時拒絕並記日誌。")]
	public partial Task SetCwd(str SessId, str NewCwd, CT Ct);

	[Doc("定位最後一條用戶訊息（審查耦-3）; 語義見 {{nameof(IAgentSvc.FindLastUserMsg)}}。")]
	public partial Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct);

	[Doc("該會話是否有一輪正在跑（審查效-5）; 記憶體登記直答, 不掃日誌。")]
	public partial bool IsTurnRunning(str SessId);

	[Doc("接口層的標題把手; 直通引擎內部字段（審查三性-3）。")]
	public Task? LastTitleWork {
		get {
			return _LastTitleTask;
		}
	}

	[Doc($$"""
	從既有會話的某個事件點複製出新會話。

	*錯誤型別*: 來源不存在、截止事件找不到都是呼叫方用錯, 拋 {{nameof(AgentArgErr)}}
	（鍵 Agent/SessNotFound／Agent/EvNotFound）。
	*批量複製（審查效-4）*: 事件經 {{nameof(ISessionStore.AppendBatch)}} 一次落盤,
	長會話分叉不再逐條開銷; 附件複製仍逐張（要讀源寫目標, 無法批量）。
	""")]
	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);

	[Doc("中止該會話正在進行的一輪。沒有進行中的輪時為空操作。")]
	public partial void Cancel(str SessId);

	[Doc("把會話截斷到指定事件之前; 錯誤鍵見 {{nameof(KeysErr)}}.Agent。")]
	public partial Task Rewind(str SessId, str BeforeEvId, CT Ct);

	[Doc("刪掉指定的一整輪（編輯後重送）; 語義同 {{nameof(DeleteTurn)}}。")]
	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct);

	[Doc("刪掉一整輪: 從指定 TurnStart 到第一個 TurnEnd 或下一個 TurnStart（先到者）。")]
	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct);

	[Doc($$"""
	跟隨一個會話：先回放既有事件，再接上實時事件。

	*為何先用 Seen 再清空*: 訂閱必須早於回放，否則「回放與訂閱之間」追加的事件會漏掉；
	但這樣回放期間收到的事件可能已經在日誌裡，故回放期用一份 id 集合去重。
	那集合的大小等於會話歷史長度，不能長留，故回放結束、把已排隊的重複事件清掉之後就整份丟棄。
	*殘留窗口*: 一條事件若在「回放讀完」與「清空集合」之間才被廣播，仍可能重複送一次；
	重複項的 id 相同，消費端按 id 去重即可，且窗口只有一條事件，故不為它引入額外的序號契約。
	*回放界線*: 流在回放後會繼續等實時事件，永遠不會因回放完成而結束；需要知道界線的消費端
	（例如 UI 要在界線把不足一批的尾段套完）必須用 {{nameof(OnReplayEnd)}}。
	""")]
	public partial IAsyncEnumerable<SessEv> Follow(
		str SessId,
		[EnumeratorCancellation] CT Ct,
		Action? OnReplayEnd = null
	);

	[Doc("收掉本服務擁有的背景工作與在跑的輪次。")]
	public partial void Dispose();

	[Doc($$"""
	跑一輪的核心（已佔位）。
	*職責*: TurnStart → 壓縮 → 用戶訊息（含 NextStep 排隊訊息） → 步驟循環 → 收尾。
	收尾（補齊工具結果、TurnEnd、完成信號）在 finally, 由 {{nameof(FinalizeTurn)}} 做。
	#Rtn[本輪的停止原因。]
	""")]
	private partial Task<str> RunTurn(str SessId, SessMeta Meta, PromptReq Req, IAgentEvSink? Sink, IList<MsgQueueItem> Consumed, CT Ct);

	[Doc($$"""
	輪結束後的驅動循環（{{nameof(Send)}} 空閒路徑）: 自然結束的輪之後認領 NextTurn 項開新輪。
	非自然結束（取消／錯誤）時停止, 並把剩餘排隊項以停止原因完成（審查需-2 的「不續跑」）。
	""")]
	private partial Task<str> DriveQueue(str SessId, SessMeta Meta, str StopReason, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	一步的模型串流, 帶可重試失敗的整步重試（審查功-1）。
	*重試條件*: Error 片段且 {{nameof(LlmChunk.Retryable)}} 爲真、且本步的 AssistantMsg 尚未提交
	——已提交的內容屬於既成事實, 不能帶着半截歷史重來。
	*每次嘗試*都以 AssistantStart／AssistantEnd 包住, 接收端按「一次回覆」顯示, 重試後重新開始。
	#Rtn[成功嘗試的累積器。]
	""")]
	private partial Task<AssistantAcc> StreamStep(str SessId, LlmReq ReqLlm, TurnStepState Step, IAgentEvSink? Sink, AgentCfg CfgNow, CT Ct);

	[Doc("把本步累積的助手回覆與用量寫進日誌; 完全空白的回覆不提交。")]
	private partial Task CommitAssistant(str SessId, AssistantAcc Acc, str Model, IAgentEvSink? Sink, CT Ct);

	[Doc("公告一批工具調用（先全部寫進日誌再執行, 取消時看得出哪些已開始）; 逐條順序寫, 已落盤計數進 Step.Announced。")]
	private partial Task AnnounceToolCalls(str SessId, IList<ToolCall> Calls, TurnStepState Step, IAgentEvSink? Sink, CT Ct);

	[Doc("並行執行一批工具調用並按調用順序回填結果事件。")]
	private partial Task RunToolStep(str SessId, str Cwd, IList<ToolCall> Calls, ToolOut?[] Outs, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	消費 NextStep 排隊訊息: 在當前步的工具結果之後, 把它們作爲用戶訊息寫進當前輪。
	附件先落盤（與 {{nameof(Prompt)}} 的主訊息同一規則）; 被消費項登記進 {{nameof(RunTurn)}} 的
	消費清單, 輪結束時統一完成。
	""")]
	private partial Task FlushNextStepMsgs(str SessId, SessMeta Meta, IAgentEvSink? Sink, IList<MsgQueueItem> Consumed, CT Ct);

	[Doc($$"""
	輪的收尾（在 finally 裡呼叫）: 補齊缺失的工具結果、寫 TurnEnd、完成本輪消費的排隊項、
	發完成信號、清理佔位。之後把控制權交回呼叫方（Prompt 或驅動循環）。
	""")]
	private partial Task FinalizeTurn(
		str SessId, IAgentEvSink? Sink, TurnStepState Step, str StopReason, IList<MsgQueueItem> Consumed
	);

	[Doc("取消該會話在跑的輪, 並等它真正收完尾; 等不到時拋（鍵 Agent/TurnStillRunning）。")]
	private partial Task CancelAndWaitIdle(str SessId, CT Ct);

	[Doc("本會話的佇列; 沒有就建。")]
	AgentMsgQueue QueueOf(str SessId) {
		return _Queues.GetOrAdd(SessId, _ => new AgentMsgQueue());
	}

	[Doc("啟動一次背景標題生成，並把把手留給呼叫方。")]
	private partial void LaunchTitleGen(str SessId);

	[Doc("在背景生成標題；任何例外都只記警告。")]
	private partial Task GenTitleSafe(str SessId);

	[Doc("組裝送給模型的一次請求：系統提示在最前，歷史在後，工具聲明按能力過濾後在頂層。")]
	private partial Task<LlmReq> MkLlmReq(str SessId, SessMeta Meta, str Model, CT Ct);

	[Doc("必要時把本步的系統提示寫進日誌（內容沒變就不重寫）。")]
	private partial Task TryRecordSystemPrompt(str SessId, str Sys);

	[Doc($$"""
	把系統提示化成「穩定鍵」：去掉每步都會變的時鐘行。
	易變行的前綴取自 {{nameof(SysPromptVolatileLines)}}（審查工-2）——前綴與組裝端共用一份常量,
	改措辭不會再讓去重靜默失效。
	""")]
	private static partial str MkSysPromptKey(str Sys);

	[Doc("追加事件（經三步門面）; 嚴格版, 追加失敗會拋。")]
	private partial Task EmitEv(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct);

	[Doc("通知接收端一條瞬時增量；接收端出錯只記日誌，不影響模型串流。")]
	private static partial Task EmitDelta(IAgentEvSink? Sink, AgentDelta Delta, CT Ct);

	[Doc($$"""
	複製一條事件。
	*為何用一次序列化而不是逐欄位賦值*: SessEv 的欄位還會跟著協議長（例如 TodoJson 就是後加的）；
	逐一抄欄位遲早漏掉新欄位，而漏掉的欄位在分叉後會靜默消失。走源生成的 JSON 上下文
	既不會漏，也仍是 AOT 安全的路徑。
	""")]
	private static partial SessEv CloneEv(SessEv Ev);
}
