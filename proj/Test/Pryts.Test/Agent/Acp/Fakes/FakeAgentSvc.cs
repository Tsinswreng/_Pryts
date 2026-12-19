namespace Pryts.Test.Agent.Acp.Fakes;

using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
假的引擎門面: 讓 ACP 層可以在不碰真實模型的情況下被端到端測。

*為何是假而不是 mock 框架*: 這個專案沒有 mock 套件, 而需要的行為很具體——
「照腳本發事件」「被取消時拋 OCE」「記下呼叫過誰」。手寫一個假貨比拉一個框架進來清楚。
*腳本*: {{nameof(OnPrompt)}} 由測試設定; 沒設定時就回 {{nameof(EndTurn)}}。
""")]
public partial class FakeAgentSvc : IAgentSvc {
	[Doc("收到過的提示請求; 測試用來斷言文字、圖片、模型是否正確帶到引擎。")]
	public IList<PromptReq> Prompts { get; } = [];

	[Doc("被要求取消的會話 id; 測試用來斷言 `session/cancel` 與 `session/close` 有通知引擎。")]
	public IList<str> CancelledSessIds { get; } = [];

	[Doc("""
	提示的腳本; 測試設定它來決定這一輪要發哪些增量與事件、回哪個停止原因。

	*參數*: 提示請求、事件接收端、取消令牌。
	""")]
	public Func<PromptReq, IAgentEvSink?, CT, Task<str>>? OnPrompt { get; set; }

	[Doc("""
	本輪已開始的信號; 取消測試用它確保「已經進到引擎裡」才發 cancel。

	*為何需要*: 取消發生在 prompt 真正開始之前與之後, 語義完全不同;
	測試要能確定時序。
	""")]
	public TaskCompletionSource PromptStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

	[Doc("建會話時用的工作目錄; 空字串表示用傳進來的 cwd。")]
	public str DefaultCwd { get; set; } = "";

	[Doc("建會話時回傳的模型; null 表示沒有會話級模型。")]
	public str? DefaultModel { get; set; }

	[Doc("下一個會話 id 的序號; 每次 CreateSess 加一, 讓 id 不重複。")]
	i64 _Seq;

	[Doc("""
	可選的持久化層; 有值時建會話會順手寫進去。

	*為何要有*: 真實引擎在 CreateSess 裡就會持久化中繼資料, `session/list` 才看得到;
	假引擎若不做這件事, ACP 的 list／resume 就永遠測不到真實路徑。
	""")]
	public ISessionStore? Store { get; set; }

	[Doc("本次回傳的預設停止原因。")]
	public str EndTurn { get; set; } = AcpStopReason.EngineEndTurn;

	[Doc("""
	#See[{{nameof(IAgentSvc.CreateSess)}}]
	""")]
	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc("""
	#See[{{nameof(IAgentSvc.Prompt)}}]
	""")]
	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc("""
	#See[{{nameof(IAgentSvc.Fork)}}]
	""")]
	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);

	[Doc("""
	#See[{{nameof(IAgentSvc.Cancel)}}]
	""")]
	public partial void Cancel(str SessId);

	[Doc("""
	#See[{{nameof(IAgentSvc.Follow)}}]
	""")]
	public partial IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd = null);

	[Doc("種子版建立會話；寫進 Store（若有）。")]
	public partial Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct);

	[Doc("排隊投遞；本假件不支援。")]
	public partial Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct);

	[Doc("切換工作目錄；記錄呼叫並更新 Store（若有）。")]
	public partial Task SetCwd(str SessId, str NewCwd, CT Ct);

	[Doc("定位最後一條用戶訊息；本假件回 null。")]
	public partial Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct);

	[Doc("是否有一輪在跑；本假件恆 false。")]
	public partial bool IsTurnRunning(str SessId);

	[Doc("標題生成把手；本假件恆 null。")]
	public partial Task? LastTitleWork { get; }

	[Doc("日誌改寫；本假件不支援。")]
	public partial Task Rewind(str SessId, str BeforeEvId, CT Ct);

	[Doc("刪輪改寫；本假件不支援。")]
	public partial Task RewindTurn(str SessId, str TurnStartId, CT Ct);

	[Doc("刪輪改寫；本假件不支援。")]
	public partial Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct);

	[Doc("收到的 SetCwd 呼叫記錄：(會話 id, 新目錄)。")]
	public List<(str SessId, str Cwd)> SetCwds { get; } = [];
}
