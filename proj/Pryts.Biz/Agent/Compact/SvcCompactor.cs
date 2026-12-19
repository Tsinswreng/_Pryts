namespace Pryts.Biz.Agent.Compact;

using System.Text;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Biz.Agent.Prompt;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(ICompactor)}} 的默認實現：按「字元數 ÷ 4」估算 token，超過閾值就讓模型把歷史壓成摘要。

*何時壓*: 每次 {{nameof(SvcCompactor.MaybeCompact)}} 都重新估算一次，不緩存估算結果。
估算只需掃一遍訊息，代價遠小於一次模型請求；緩存反而會在每次追加事件後失效。

*壓縮的語義*（照 dsh 的規則）:
1. 追加一條 {{nameof(ESessEvType.Compact)}} 事件，正文是摘要。
2. 投影歷史時，最後一條 Compact 之前的訊息全部由摘要取代（見 SessEvProjector）。
3. 事件不刪不改，故壓縮前後都能從日誌重建；「模型仍知道被壓縮過」由摘要訊息的前綴保證。

*為何估算不含系統提示*: 歷史是唯一會無界增長的東西；系統提示每一步都重建，
且說明檔本身有 32KB 硬上限，佔用有界且可預見。把它算進閾值只會讓觸發點隨配置漂移。

*呼叫時機*: 由循環在「開新一輪之前」呼叫，不要在步驟中間壓——那會把本輪剛產生的
工具交換壓掉，模型下一步就看不到自己剛剛做了什麼。
""")]
public class SvcCompactor : ICompactor {
	[Doc("""
	估算 token 時，每張圖片折算的字元數。

	*為何要固定值*: 圖片不經過文字，沒有可數的字元；但完全不計的話，
	貼幾張圖就能讓估算永遠不觸發壓縮。取 4000 字元(約 1000 token)是一個保守的固定成本——
	各供應商對圖片的計價差異很大，這裡只需要「有圖就會往閾值靠」的單調性，不需要精確。
	""")]
	public const i32 ImageCharsCost = 4000;

	[Doc("會話事件來源；壓縮要讀全量歷史，並追加 Compact 事件。")]
	public ISessionStore Store { get; set; }

	[Doc("模型接入；摘要由它生成，不另接一條不走串流的旁路。")]
	public ILLM Llm { get; set; }

	[Doc("引擎配置；閾值與模型名都從這裡取，故界面改配置後下一次判斷即生效。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc("建構子；三個依賴都不可為 null。")]
	public SvcCompactor(ISessionStore Store, ILLM Llm, IAgentCfgSrc Cfg) {
		this.Store = Store;
		this.Llm = Llm;
		this.Cfg = Cfg;
	}

	public async Task<bool> MaybeCompact(str SessId, CT Ct) {
		// 1: 讀全量事件並投影成訊息，估一次 token。
		//    投影與提示詞組裝共用同一份規則，故「估算的歷史」與「送給模型的歷史」是同一份東西。
		var Msgs = await LoadMsgsAsync(SessId, Ct);
		// 2: 未超過閾值就什麼都不做。空歷史沒什麼可壓，也走這條。
		//    閾值按本會話的工作目錄解析（工作目錄白名單層）；不讀全局游標。
		var Meta = await Store.Get(SessId, Ct);
		var Threshold = Cfg.CurFor(SessId, Meta?.Cwd).CompactThreshold;
		if (EstimateTokens(Msgs) <= Threshold) {
			return false;
		}

		// 3: 已經判定要壓，就直接走「無視閾值」那條入口：
		//    摘要生成、空摘要處理、追加事件都只有一份，不在這裡再抄一遍。
		return await ForceCompact(SessId, Ct);
	}

	[Doc($$"""
	{{nameof(MaybeCompact)}} 的事件版（審查擴-1／效-6）。
	壓了回剛追加的 {{nameof(ESessEvType.Compact)}} 事件; 沒壓回 null。
	引擎拿著返回的事件直接廣播, 免去「回讀全量日誌找最後一條」的補償。
	""")]
	public async Task<SessEv?> MaybeCompactEv(str SessId, CT Ct) {
		var Msgs = await LoadMsgsAsync(SessId, Ct);
		var Meta = await Store.Get(SessId, Ct);
		var Threshold = Cfg.CurFor(SessId, Meta?.Cwd).CompactThreshold;
		if (EstimateTokens(Msgs) <= Threshold) {
			return null;
		}
		// 摘要生成與事件追加只有一份（ForceCompact）, 這裡只是把它的 bool 結果換成事件實體。
		return await CompactEvOrNull(SessId, Msgs, Ct);
	}

	public async Task<bool> ForceCompact(str SessId, CT Ct) {
		// 1: 重新讀歷史。呼叫方（例如 `/compact`）可能剛追加了事件，故不共用 MaybeCompact 的結果。
		var Msgs = await LoadMsgsAsync(SessId, Ct);
		return await CompactEvOrNull(SessId, Msgs, Ct) is not null;
	}

	[Doc($$"""
	壓縮的共用主體: 給定已投影的歷史, 生成摘要並追加事件。
	#Rtn[追加了的 {{nameof(ESessEvType)}}.Compact 事件; 沒壓（歷史太短／摘要爲空）回 null。]
	""")]
	async Task<SessEv?> CompactEvOrNull(str SessId, IList<LlmMsg> Msgs, CT Ct) {
		// 2: 歷史太短就沒有可壓的東西：只有一條訊息時，摘要只是把原文換成更短的轉述。
		if (Msgs.Count < 2) {
			return null;
		}

		// 3: 生成摘要。摘要請求本身也要有上限，否則歷史越長、摘要請求越容易先撐爆上下文。
		var Summary = await Summarize(SessId, Msgs, Ct);
		if (str.IsNullOrWhiteSpace(Summary)) {
			// 模型沒吐出任何摘要時不追加事件：追加一條空摘要等於把整段歷史刪掉。
			AppLog.Warn($"會話 '{SessId}' 的壓縮摘要為空，本次不追加 Compact 事件。");
			return null;
		}

		// 4: 追加事件即完成壓縮；不需要改寫既有事件。事件實體隨返回值交給引擎廣播（審查效-6）。
		var Ev = SessEvMk.CompactEv(Summary);
		await Store.Append(SessId, Ev, Ct);
		return Ev;
	}

	[Doc("""
	讀全量事件並投影成模型訊息。
	*為何要抽出來*: 兩個入口都要同一份「估算／加壓」的輸入，各自重讀一次比共用一份過期資料安全。
	""")]
	async Task<IList<LlmMsg>> LoadMsgsAsync(str SessId, CT Ct) {
		var Evs = new List<SessEv>();
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Evs.Add(Ev);
		}
		return await SessEvProjector.Project(Evs, Store, SessId, Ct);
	}

	[Doc($$"""
	按「字元數 ÷ 4」估算訊息清單的 token 數。

	#Prm[{{nameof(Msgs)}}][要估算的訊息。]
	#Rtn[估算值；向上取整，故再短的歷史也不會被估成 0 而永遠不觸發。]
	""")]
	public static i64 EstimateTokens(IList<LlmMsg> Msgs) {
		var Chars = 0L;
		foreach (var M in Msgs) {
			// 只算真正送給供應商的內容：思考內容一般不回放，故不計入。
			Chars += (M.Text ?? "").Length;
			Chars += (M.ToolContent ?? "").Length;
			if (M.ToolCalls is { Count: > 0 }) {
				foreach (var C in M.ToolCalls) {
					Chars += C.Name.Length + (C.ArgsJson ?? "").Length;
				}
			}
			// 圖片以附件形式存在，估算時按固定成本計，避免幾張圖讓判斷完全不觸發。
			if (M.Images is { Count: > 0 }) {
				Chars += M.Images.Count * ImageCharsCost;
			}
		}
		return (Chars + 3) / 4;
	}

	[Doc("呼叫模型生成摘要；串流只取正文，Error 片段轉成例外。")]
	async Task<str> Summarize(str SessId, IList<LlmMsg> Msgs, CT Ct) {
		// 1: 把訊息渲染成文字。摘要只需要內容，不需要工具調用的結構。
		//    上限取閾值的字元等價值：寧可摘要只看最近的部分，也不要摘要請求先超長。
		//    本會話的有效配置按工作目錄解析（審查架-3）。
		var Meta = await Store.Get(SessId, Ct) ?? new SessMeta();
		var CfgNow = Cfg.CurFor(SessId, Meta.Cwd);
		var MaxChars = Math.Max(16000, CfgNow.CompactThreshold * 8);
		// 1.1: 先把每條工具結果壓成短版。讀檔的工具結果動輒數 KB，是預算的主要消耗者；
		//      不壓的話整體截斷會把中段（也就是較早的輪次）整段砍掉。
		//      這裡回新清單，不改呼叫方給的訊息（它可能同時是日誌投影的結果）。
		var Slim = SlimForSummary(Msgs);
		// 1.2: 渲染並截斷。截斷規則收在投影端（頭尾保留、砍中段），
		//      這裡只決定預算，避免兩處各寫一套而漂移。
		var Transcript = SessEvProjector.RenderForSummary(Slim, MaxChars);

		// 摘要提示詞可由配置覆寫；空串表示用引擎內建的那一份。
		// 這是「換摘要風格／語言」的入口，不動摘要的輸入與追加事件的流程。
		var SysPrompt = str.IsNullOrWhiteSpace(CfgNow.CompactPrompt)
			? SummarySystemPrompt
			: CfgNow.CompactPrompt;
		// 模型走三層回退（審查需-7）: 壓縮跟主循環看的是「同一個會話」,
		// 會話選了模型摘要也該用它——否則界面上換模型後壓縮仍打到舊模型。
		// 取不到模型屬於配置缺失: 走摘要失敗路徑（空摘要不追加事件）, 不讓壓縮拖垮整輪。
		var Model = ModelResolve.TryResolve(null, Meta, Cfg);
		var Req = new LlmReq {
			Model = Model ?? "",
			Msgs = [
				new LlmMsg { Role = EMsgRole.System, Text = SysPrompt },
				new LlmMsg { Role = EMsgRole.User, Text = Transcript },
			],
			// 摘要不調工具：它只是把已有內容重寫成更短的文字。
			Tools = [],
		};

		// 2: 串流收集正文。取消照樣往外拋，由上層把本輪記成 cancelled。
		var Sb = new StringBuilder();
		await foreach (var Chunk in Llm.Stream(Req, Ct)) {
			switch (Chunk.Kind) {
				case ELlmChunk.Text:
					Sb.Append(Chunk.Text);
					break;
				case ELlmChunk.Error:
					throw new InvalidOperationException(
						Todo.I18n("生成壓縮摘要失敗：") + (Chunk.ErrMsg ?? "")
					);
				case ELlmChunk.Done:
					return Sb.ToString().Trim();
				default:
					// Thinking／ToolCallDelta／Usage 對摘要沒有用。
					break;
			}
		}
		// 串流沒給 Done 就結束：供應商實現不完整，但已收到的正文仍可用。
		return Sb.ToString().Trim();
	}

	[Doc("摘要輸入裡每條工具結果的最大字元數；超過時留頭尾、砍中段。")]
	const i32 ToolContentChars = 1200;

	[Doc("""
	把每條工具結果壓成「頭＋尾」的短版，回一份新清單。

	*為何要壓*: 讀檔的工具結果動輒數 KB，佔滿摘要輸入的預算；整體截斷會把中段
	（也就是較早的輪次）整段砍掉。實測八輪讀檔時，中間那一輪的檔案事實就是這樣丟的。
	*為何要複製*: 傳入的清單是呼叫方投影出來的結果，就地改它等於偷改別人的資料;
	摘要只是其中一個消費者，難保哪天有第二個。
	*代理對*: 切點用 {{nameof(SessEvProjector.SafeHead)}}／{{nameof(SessEvProjector.SafeTail)}}，
	不會把 emoji 切成半個字元。
	""")]
	public static IList<LlmMsg> SlimForSummary(IList<LlmMsg> Msgs) {
		var R = new List<LlmMsg>(Msgs.Count);
		foreach (var M in Msgs) {
			var Copy = new LlmMsg {
				Role = M.Role,
				Text = M.Text,
				Thinking = M.Thinking,
				Images = M.Images,
				ToolCalls = M.ToolCalls,
				ToolCallId = M.ToolCallId,
				ToolName = M.ToolName,
				ToolContent = M.ToolContent,
				IsToolError = M.IsToolError,
			};
			var S = Copy.ToolContent;
			if (S is not null && S.Length > ToolContentChars) {
				var Head = ToolContentChars / 2;
				var Tail = ToolContentChars - Head;
				Copy.ToolContent = string.Concat(
					SessEvProjector.SafeHead(S, Head)
					,"\n…（工具輸出中段省略）…\n"
					,SessEvProjector.SafeTail(S, Tail)
				);
			}
			R.Add(Copy);
		}
		return R;
	}

	[Doc("""
	摘要器的系統提示。要求保留可執行的事實，而不是寫成一篇泛泛的概述。

	*為何要強調「承接先前摘要」*: 輸入的開頭常常就是上一次的摘要;
	若模型把它當成「舊內容」重寫一次，每次壓縮都會丟掉更早的事實。
	""")]
	public static str SummarySystemPrompt => """
你是對話摘要器。把提供的對話歷史壓縮成一份可供後續工作直接使用的摘要。

輸入的開頭可能已經是一份「先前摘要」；那是更早歷史的唯一記錄，必須完整承接、不得省略。

必須保留（逐條列出，不要合併成概述）：
- 先前摘要裡已有的每一條檔案事實：檔案路徑、用途、關鍵數字，一項都不能少。
- 本段新增的檔案：建立／修改／刪除的路徑。
- 用戶的目標、約束與偏好。
- 已經做出的決定，以及被否決的方案與原因。
- 已執行過的關鍵命令與結果（成功與失敗都要）。
- 尚未完成的待辦、已知的風險與未解的問題。
- 影響後續判斷的事實、數字、名稱。

寫法：
- 檔案事實用清單逐檔列出：`路徑` — 用途；關鍵數字（有就寫）。
- 寧可精簡措辭，不可刪條目；較早的檔案與較近的同樣重要。
- 不要編造歷史中沒有出現的內容；不要寫客套的概述或評論。
- 不要保留逐步的思考過程與寒暄。

直接輸出摘要正文，不要前言、不要標題以外的裝飾。
""";
}
