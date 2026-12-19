namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("一次提示請求。")]
public class PromptReq{
	[Doc("目標會話 id。")]
	public str SessId {get;set;} = "";
	[Doc("用戶文字。可為空, 但與 Images 至少要有一個。")]
	public str? Text {get;set;}
	[Doc("隨文字一起送的圖片。")]
	public IList<ImgIn>? Images {get;set;}
	[Doc("本輪覆蓋的模型; null 表示用會話或全域設定。")]
	public str? Model {get;set;}
}


[Doc("瞬時增量的種類。增量不進日誌, 只走接收端。")]
public enum EAgentDeltaKind{
	[Doc("一次助手回覆開始。")]
	AssistantStart,
	[Doc("正文增量。")]
	Text,
	[Doc("思考增量。")]
	Thinking,
	[Doc("一次助手回覆結束; 之後會有一條完整的 AssistantMsg 持久事件。")]
	AssistantEnd,
}

[Doc("""
一次瞬時增量。

*與 SessEv 分開的理由*: 日誌只放已提交的事實, 增量每秒幾十次, 落盤既無用又傷性能。
最終內容由 AssistantMsg 完整提交, 故事件日誌仍是狀態的唯一來源。
""")]
public class AgentDelta{
	[Doc("所屬會話 id。")]
	public str SessId {get;set;} = "";
	[Doc("增量種類。")]
	public EAgentDeltaKind Kind {get;set;}
	[Doc("增量文字。Text／Thinking 用。")]
	public str? Text {get;set;}
	[Doc("相關的工具調用標識, 有則帶。")]
	public str? ToolCallId {get;set;}
	[Doc("相關的工具名, 有則帶。")]
	public str? ToolName {get;set;}
}

[Doc("""
運行過程中事件的接收端。

*為何用回調而不是 IAsyncEnumerable*: 一輪之內既有持久事件也有瞬時增量,
接收端(界面／ACP)需要按發生順序即時收到, 回調最直接。
回調必須盡快返回, 不得在裡面阻塞等模型。
""")]
public interface IAgentEvSink{
	[Doc("收到一條持久事件。")]
	Task OnEv(SessEv Ev, CT Ct);

	[Doc("""
	收到一條瞬時增量。
	*默認空實現*: 只關心已提交事件的接收端(例如測試與記錄器)不必實現它;
	界面與 ACP 這類要串流顯示的接收端才覆寫。
	""")]
	Task OnDelta(AgentDelta Delta, CT Ct) {
		return Task.CompletedTask;
	}
}

[Doc($$"""
排隊訊息的插入時機（審查需-2, 語義照 dsh 的 inbox 兩條隊列）。

*為何是兩種時機而不是一種*: 「本步工具後」讓用戶能在模型工作中途補充指示
（下一步請求立刻看到, 不必打斷）, 「整輪結束後」保持當前輪的完整語義。
""")]
public enum EMsgSlot{
	[Doc("當前步的工具結果寫完之後、下一步模型請求之前, 作為用戶訊息插入當前輪。會話空閒時等同立即開跑。")]
	NextStep,
	[Doc("當前整輪結束之後, 作為新的一輪開跑。會話空閒時等同立即開跑。")]
	NextTurn,
}

[Doc($$"""
「最後一條用戶訊息」在日誌裡的定位（審查耦-3）。

*用途*: 重新生成分叉。界面過去靠自己的顯示下標反推分叉點（顯示層承擔數據層職責）,
改由引擎從日誌（唯一真相）給出分叉點, 顯示層只消費。
""")]
public class LastUserMsgLoc{
	[Doc("最後一條用戶訊息事件本身; 它的文字即「重發」要用的正文。")]
	public SessEv UserEv {get;set;} = null!;

	[Doc($$"""
	緊接在它之前的事件 id; 供 {{nameof(IAgentSvc.Fork)}} 作為截止點。
	用戶訊息就是日誌首條（前面只有 SessMeta）時為 null——那種情況沒有「之前」可截,
	呼叫方應改開空會話重發。
	""")]
	public str? PrevEvId {get;set;}
}

[Doc($$"""
柔性的能力接口：會話核心（建會話、發提示、取消、跟隨）。

*為何拆成小接口（審查擴-1）*: 過去新增能力以「接口默認體拋 NotSupportedException」
加進 {{nameof(IAgentSvc)}}, 轉發代理與測試替身漏改時只在執行期才炸。
現在能力按職責拆成小接口、且全部是**必需成員**——任何實現（引擎、
`LazyAgentSvc` 代理、測試假件）漏實作都在編譯期報錯；需要哪組能力的呼叫方
也可以只依賴對應的小接口。
""")]
public interface IAgentCoreSvc{
	[Doc("建立會話。Cwd 給 null 時用實現的預設工作目錄。")]
	Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc($$"""
	以完整的種子中繼資料建立會話（審查擴-3）。
	*與 {{nameof(CreateSess)}} 的差別*: 種子可以帶 {{nameof(SessMeta.ParentId)}}
	（子智能體、分叉）與預生成的 {{nameof(SessMeta.Id)}}（配額預留要先佔 id 再建會話）,
	引擎建立流程裡的任何登記也因此對子會話生效, 呼叫端不必再直連存儲層。
	#Prm[{{nameof(Seed)}}][種子; Id 可空（由存儲層補）, Cwd 為空時用進程當前目錄。]
	""")]
	Task<SessMeta> CreateSessV2(SessMeta Seed, CT Ct);

	[Doc($$"""
	發一輪提示並在輪結束後返回。
	#Prm[{{nameof(Req)}}][提示內容。]
	#Prm[{{nameof(Sink)}}][事件接收端, 可為 null。]
	#Rtn[本輪的停止原因, 例如 end_turn、cancelled、max_steps、error。]
	#Throw[AgentStateErr][同一會話已有在跑的一輪時; 鍵 Agent/TurnBusy。想排隊改用 {{nameof(ISessQueueSvc.Send)}}。]
	""")]
	Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	從既有會話的某個事件點複製出新會話。
	*用途*: 重新生成、分支嘗試、子智能體帶上下文。
	#Prm[{{nameof(SessId)}}][來源會話。]
	#Prm[{{nameof(FromEvId)}}][截止事件 id(含); 給 null 表示複製全部。]
	#Rtn[新會話的中繼資料; 其 {{nameof(SessMeta.ParentId)}} 指向來源會話。]
	""")]
	Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);

	[Doc("中止該會話正在進行的一輪。沒有進行中的輪時為空操作。")]
	void Cancel(str SessId);

	[Doc($$"""
	跟隨會話事件; 用於界面訂閱已有會話。

	*回放不會自己結束*: 回放完既有事件後，流會繼續等實時事件，故呼叫方不能靠「流結束」判斷歷史已套完。
	#Prm[{{nameof(OnReplayEnd)}}][歷史事件全部回放完、開始接實時事件前呼叫一次；沒有回放時也會呼叫。]
	""")]
	IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct, Action? OnReplayEnd = null);
}

[Doc("排隊訊息投遞能力。")]
public interface ISessQueueSvc{
	[Doc($$"""
	投遞一輪提示; 會話忙時按指定時機排隊, 空閒時立即開跑（審查需-2）。

	*語義*: 佇列在引擎記憶體裡, 不落日誌; 被消費的那一刻才寫 UserMsg 事件（照常廣播）。
	NextStep 項在「當前步工具結果寫完後」寫入, 下一步模型請求即可看到;
	NextTurn 項在當前輪自然結束（end_turn／max_steps）後作為新輪開跑,
	取消或出錯的輪不會自動續跑佇列（照 dsh: 待投遞內容留給下一次投遞認領）。
	*Rtn*: 消費該訊息的那一輪的停止原因。
	#Throw[AgentArgErr][參數不合法時; 鍵同 {{nameof(IAgentCoreSvc.Prompt)}}。]
	""")]
	Task<str> Send(PromptReq Req, EMsgSlot Slot, IAgentEvSink? Sink, CT Ct);
}

[Doc("切換會話工作目錄的能力。")]
public interface ISessCwdSvc{
	[Doc($$"""
	切換會話的工作目錄並寫入 CfgChange 事件（審查需-2）。

	*語義*: 中繼資料的 Cwd 立即更新; 日誌追加一條
	{{nameof(Pryts.Core.Session.ESessEvType.CfgChange)}}（攜帶新 Cwd）並照常廣播。
	正在跑的輪不受阻——提示每步重組, 之後的步驟自然看到新目錄。
	新舊 Cwd 相同時不追加事件。
	*驗證*: 目錄不存在時拋 {{nameof(AgentArgErr)}}（鍵 `Error/Common/ArgErr[NewCwd]`）;
	相對路徑以會話當前 Cwd 為基準解析。
	""")]
	Task SetCwd(str SessId, str NewCwd, CT Ct);
}

[Doc("會話日誌改寫能力（重新生成分叉、編輯重發、刪除輪次）。")]
public interface ISessRewriteSvc{
	[Doc($$"""
	定位最後一條用戶訊息及其前一條事件（審查耦-3）, 供「重新生成」分叉用。

	#Rtn[定位結果; 會話沒有任何用戶訊息時回 null。]
	#Throw[AgentArgErr][會話不存在時; 鍵 Agent/SessNotFound。]
	""")]
	Task<LastUserMsgLoc?> FindLastUserMsg(str SessId, CT Ct);

	[Doc($$"""
	把會話截斷到指定事件之前(該事件與之後全部移除), 用於「編輯重發」。

	*語義*: 截斷後再讀, 只剩分界事件之前的內容; 分界事件本身也會消失。
	*正在跑時*: 先取消並等這一輪真正收尾, 再改寫日誌; 否則收尾補寫的 TurnEnd 會落在截斷之後。
	*原子性*: 由存儲層在同一個寫鎖內完成(暫存檔加換名), 不會出現半份日誌。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(BeforeEvId)}}][分界事件 id。]
	#Throw[AgentArgErr][會話不存在, 或分界事件不屬於本會話時; 鍵 Agent/SessNotFound／Agent/EvNotFound。]
	""")]
	Task Rewind(str SessId, str BeforeEvId, CT Ct);

	[Doc($$"""
	刪掉指定的一整輪, 供「編輯後重送」使用。

	*與 {{nameof(ISessRewriteSvc.Rewind)}} 的差別*: `Rewind` 以任意事件為分界(截到它之前);
	本方法以「輪」為單位, 會把該輪的
	{{nameof(Pryts.Core.Session.ESessEvType.TurnStart)}}、其中的
	{{nameof(Pryts.Core.Session.ESessEvType.SystemPrompt)}}、用戶訊息、助手回覆、
	工具事件與 {{nameof(Pryts.Core.Session.ESessEvType.TurnEnd)}} 一次移除,
	不會留下孤兒 `TurnStart`。

	*邊界*: 與 {{nameof(ISessRewriteSvc.DeleteTurn)}} 相同——第一個 `TurnEnd` 或下一個 `TurnStart`(先到者);
	兩者都沒有時刪到日誌結尾。
	*正在跑時*: 先取消並等它收尾; 等不到則回明確錯誤。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(TurnStartId)}}][該輪 TurnStart 的 id。]
	#Throw[AgentArgErr][會話不存在、事件找不到, 或不是 TurnStart 時。]
	#Throw[AgentStateErr][這一輪在時限內沒有收尾時; 鍵 Agent/TurnStillRunning。]
	""")]
	Task RewindTurn(str SessId, str TurnStartId, CT Ct);

	[Doc($$"""
	刪掉一整輪: 從指定的 {{nameof(Pryts.Core.Session.ESessEvType.TurnStart)}} 到對應的
	{{nameof(Pryts.Core.Session.ESessEvType.TurnEnd)}}, 含其中的工具事件。

	*沒有 TurnEnd 時*: 刪到下一個 `TurnStart` 之前(先到者為準), 而不是刪到日誌結尾,
	故不會把後面那一輪一起吃掉。
	*正在跑時*: 先取消並等它收尾, 再改寫。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(TurnStartEvId)}}][該輪 TurnStart 事件的 id。]
	#Throw[AgentArgErr][會話不存在、事件不存在, 或給的不是 TurnStart 時。]
	""")]
	Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct);
}

[Doc("會話運行態查詢能力。")]
public interface ISessQuerySvc{
	[Doc($$"""
	該會話此刻是否有一輪正在跑（審查效-5）。

	*為何經接口暴露*: 子智能體的配額檢查過去靠「列出全部會話再逐個全量讀日誌反推狀態」,
	改問引擎的記憶體登記後掃描成本歸零。
	""")]
	bool IsTurnRunning(str SessId);

	[Doc($$"""
	最近一次背景標題生成工作（審查三性-3）。

	*用途*: 一次性宿主（無界面 `--run`）要在標題落盤之後才退出, 過去只能把引擎轉型成
	具體型別窺探內部把手; 提升到契約層後換實現不再使等待靜默失效。
	*沒有背景工作*（或實現不生成標題）時為 null; 呼叫方對 null 直接跳過等待即可。
	""")]
	Task? LastTitleWork { get; }
}

[Doc($$"""
轡對外的會話服務：核心 ＋ 排隊投遞 ＋ 工作目錄切換 ＋ 日誌改寫 ＋ 運行態查詢。

*一個會話同時只跑一輪*: 重入由實現拒絕（排隊投遞走 {{nameof(ISessQueueSvc.Send)}}）, 呼叫方不必自己加鎖。
*接口演化策略*: 能力按職責拆成小接口並全部是必需成員——不再以「默認拋」演進,
避免代理與測試替身漏改只在執行期暴露。呼叫方只需要某一組能力時可直接依賴該小接口。
""")]
public interface IAgentSvc : IAgentCoreSvc, ISessQueueSvc, ISessCwdSvc, ISessRewriteSvc, ISessQuerySvc{
}

[Doc($$"""
引擎域給人讀的錯誤文案（契約層）。

*與錯誤鍵的分工*（審查需-4）: {{nameof(KeysErr)}}.Agent 是跨端的機器契約,
本類只是文案來源——拋錯時兩者由 {{nameof(AgentErr)}} 組裝到同一條例外,
界面與日誌顯示文字、機器按鍵分類, 互不依賴。
放在契約層是為了讓 ACP／界面等呼叫端也能引用同一份文字（三性-1 的 Msg* 上移）。
""")]
public static class AgentMsgs{
	[Doc("會話不存在。")]
	public static str SessNotFound => Todo.I18n("會話不存在。");

	[Doc("會話 id 不能為空。")]
	public static str EmptySessId => Todo.I18n("會話 id 不能為空。");

	[Doc("提示至少要有一個文字或一張圖片。")]
	public static str EmptyPrompt => Todo.I18n("提示至少要有一個文字或一張圖片。");

	[Doc("找不到指定的事件。")]
	public static str EvNotFound => Todo.I18n("找不到指定的事件。");

	[Doc("事件 id 不能為空。")]
	public static str EmptyEvId => Todo.I18n("事件 id 不能為空。");

	[Doc("指定的事件不是一輪的開始。")]
	public static str NotTurnStart => Todo.I18n("指定的事件不是一輪的開始。");

	[Doc("同一會話已有一輪正在進行。")]
	public static str TurnBusy => Todo.I18n("此會話已有一輪正在進行，請先取消或等它結束。");

	[Doc("會話仍在執行，請稍後再試。")]
	public static str TurnStillRunning => Todo.I18n("會話仍在執行，請稍後再試。");

	[Doc("複製會話事件失敗。")]
	public static str CopyEvFail => Todo.I18n("複製會話事件失敗。");

	[Doc("沒有可用的模型：請在會話或配置裡指定。")]
	public static str NoModel => Todo.I18n("沒有可用的模型：請在會話或配置裡指定。");

	[Doc("選定的模型不支援圖片輸入。")]
	public static str ModelNoImages => Todo.I18n("選定的模型不支援圖片輸入。");
}
