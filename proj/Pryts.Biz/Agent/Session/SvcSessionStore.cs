namespace Pryts.Biz.Agent.Session;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Pryts.Core;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Json;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;
using Tsinswreng.CsTempus;

[Doc($$"""
{{nameof(ISessionStore)}} 的檔案實現：一個會話一個目錄，事件一行一條。

目錄形狀:
```
{dataDir}/sessions/{id}/
	session.jsonl        只追加的事件日誌, 一行一條 SessEv 的 JSON
	meta.json            中繼資料, 列表與恢復只讀它
	attachments/         圖片等附件, 事件只記相對路徑
```

*為何事件與中繼資料分開*: 列表頁要顯示幾十個會話, 若每個都讀整份日誌, 打開列表就變成了 O(全部歷史)。
meta.json 讓 {{nameof(SvcSessionStore.List)}} 只讀幾百字節。

*為何用 JSONL 而不是一個 JSON 陣列*: 追加要能只寫尾巴而不重寫整檔;
一行一條破了也只壞一行, 前面的歷史照樣讀得回來。

*為何附件的內容不進事件*: Base64 進 JSONL 會讓日誌膨脹數十倍, 界面也沒法直接用;
事件只記 {{nameof(AttachmentRef)}}, 投影時再按相對路徑讀回。

*AOT*: 序列化一律走 {nameof(AppJsonCtx)} 的源生成型別資訊, 不經過反射。

*關於檔案 IO 不走 IFileSystem 的決策*: 規範一般要求核心程序集用
`System.IO.Abstractions` 套件的 IFileSystem 抽象檔案系統,
本存儲刻意不引入, 理由:
1. 產品形態是純桌面客戶端(本地檔案系統永遠在), 不存在「換掉檔案系統」的部署形態;
2. 存儲的抽象邊界已經是 {{nameof(ISessionStore)}}——呼叫方(引擎、界面、ACP)
   全部只認這個接口, 換實現(例如日後做服務端版)時改的是這一層的後面, 而不是再墊一層;
3. 測試以臨時目錄覆蓋真實檔案語義(獨佔寫、原子換名、共享讀), 比 mock 檔案系統
   更貼近生產行為。此決策已登記於 `_Doc/DEBT.typ`, 多用戶化或非桌面形態出現時翻案。
""")]
public class SvcSessionStore : ISessionStore {
	[Doc("會話根目錄由宿主提供；Browser 這類沒有檔案系統的宿主會在取用時明確拋。")]
	public IAppPaths BaseDir { get; set; }

	[Doc("""
	寫入互斥鎖的登記簿; 按「寫入目標」分鎖, 不再是一把全局鎖。

	*為何分鎖*: 事件日誌與 meta 的互斥只需要「同一個會話內」成立——
	會話 A 追加事件與會話 B 寫 meta 互不相干。全局單鎖把所有會話的寫入
	串行化, 多會話並行時(壓縮、標題、界面各寫各的)無謂地互相等待。

	*鍵的粒度*: 日誌與 meta 是兩個檔案, 但一次追加是「寫日誌+讀 meta+寫 meta」
	的組合動作, 故同一會話的兩種寫入共用一把鎖(鍵為 `{會話id}`),
	meta 單獨寫入({{nameof(UpdateMeta)}})亦然; 細分到檔案級反而留出交錯窗口。

	*回收*: 會話刪除時把對應的信號量移出登記簿; 正在等鎖的人手上的引用
	仍有效(信號量不等登記簿), 之後的新寫入會拿到新的鎖——舊鎖隨最後一個
	使用者釋放而被 GC, 不會泄漏。
	""")]
	public ConcurrentDictionary<str, SemaphoreSlim> WriteLocks { get; set; } = new(StringComparer.Ordinal);

	[Doc("構造子；根目錄不可為 null。")]
	public SvcSessionStore(IAppPaths BaseDir) {
		this.BaseDir = BaseDir;
	}

	[Doc("""
	取得某一寫入目標的鎖; 沒有就建。GetOrAdd 的工廠可能被並行呼叫多次,
	多餘的信號量會被丟棄(沒人等過它), 這是 ConcurrentDictionary 的慣用代價。
	""")]
	SemaphoreSlim LockFor(str SessId) {
		return WriteLocks.GetOrAdd(SessId, _ => new SemaphoreSlim(1, 1));
	}

	[Doc("會話根目錄：`{dataDir}/sessions`。")]
	public str SessionsRoot {
		get {
			return BaseDir.CombineData("sessions");
		}
	}

	[Doc("單個會話的目錄：`{dataDir}/sessions/{id}`。")]
	public str SessDir(str SessId) {
		// 會話 id 由 ULID 產生，但仍當成不可信輸入：拼路徑前擋掉分隔符，
		// 否則一個帶 `../` 的 id 就能讓寫入跑到會話根目錄之外。
		if (str.IsNullOrWhiteSpace(SessId) || SessId.IndexOfAny(['/', '\\', ':']) >= 0) {
			throw KeysErr.Agent.EmptySessId__.ToErr(SessId);
		}
		return Path.Combine(SessionsRoot, SessId);
	}

	[Doc("事件日誌檔的路徑。")]
	public str EvPath(str SessId) {
		return Path.Combine(SessDir(SessId), "session.jsonl");
	}

	[Doc("中繼資料檔的路徑。")]
	public str MetaPath(str SessId) {
		return Path.Combine(SessDir(SessId), "meta.json");
	}

	[Doc("附件目錄的路徑。")]
	public str AttachmentDir(str SessId) {
		return Path.Combine(SessDir(SessId), "attachments");
	}

	public async Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		// 1: 補齊由存儲層負責的欄位。呼叫方可以只給 Cwd／Model，id 與時間戳由這裡定。
		//    id 用 ULID 而不是自增：多個會話可並行建立，不需要中央計數器。
		if (str.IsNullOrWhiteSpace(Meta.Id)) {
			Meta.Id = SessEvMk.NewId();
		}
		var Now = (i64)UnixMs.Now();
		if (Meta.CreatedAt == 0) {
			Meta.CreatedAt = Now;
		}
		Meta.UpdatedAt = Now;

		var Dir = SessDir(Meta.Id);
		var Lock = LockFor(Meta.Id);
		await Lock.WaitAsync(Ct);
		try {
			// 2: 存在性檢查在鎖內。鎖外先查再進鎖留有 TOCTOU 窗口:
			//    兩個並發的 Create 同時通過檢查, 後寫的把先寫的歷史清掉。
			//    「已存在且已有日誌」是呼叫方拿舊 id 又建了一次, 拒絕而非靜默覆蓋。
			if (File.Exists(EvPath(Meta.Id))) {
				throw KeysErr.Session.SessExists__.ToErr(Meta.Id);
			}
			Directory.CreateDirectory(Dir);

			// 3: 首條事件就是 SessMeta 本身，故事件日誌從第一行起就能自解釋。
			await AppendLineUnlocked(Meta.Id, SessEvMk.SessMetaEv(Meta), Ct);
			await WriteMetaUnlocked(Meta, Ct);
		}
		finally {
			Lock.Release();
		}
		return Meta;
	}

	public async Task<IList<SessMeta>> List(CT Ct) {
		var R = new List<SessMeta>();
		if (!Directory.Exists(SessionsRoot)) {
			// 還沒有任何會話不是錯誤：首次啟動就是這個狀態。
			return R;
		}
		foreach (var Dir in Directory.EnumerateDirectories(SessionsRoot)) {
			Ct.ThrowIfCancellationRequested();
			// 目錄名就是 id；讀不到 meta 的目錄(例如建立到一半就崩了)跳過並留痕，
			// 不能讓一個壞目錄把整個會話列表變成打不開。
			var Id = Path.GetFileName(Dir);
			try {
				var Meta = await ReadMeta(Id, Ct);
				if (Meta is not null) {
					R.Add(Meta);
				}
			}
			catch (Exception Ex) {
				AppLog.Warn($"跳過無法讀取的會話目錄 '{Dir}'：{Ex.Message}");
			}
		}
		// 4: 最近活動在前；UpdatedAt 相同時用 id 倒序，保證列表順序穩定。
		return R
			.OrderByDescending(x => x.UpdatedAt)
			.ThenByDescending(x => x.Id, StringComparer.Ordinal)
			.ToList();
	}

	public async Task<SessMeta?> Get(str SessId, CT Ct) {
		return await ReadMeta(SessId, Ct);
	}

	public async Task UpdateMeta(SessMeta Meta, CT Ct) {
		// 1: 前置校驗。沒有 id 就無從定位，這是呼叫方的錯，直接拋。
		if (str.IsNullOrWhiteSpace(Meta.Id)) {
			throw KeysErr.Agent.EmptySessId__.ToErr(nameof(Meta.Id));
		}

		var Lock = LockFor(Meta.Id);
		await Lock.WaitAsync(Ct);
		try {
			// 2: 讀舊值。會話不存在時明確失敗：默默建一份 meta 會讓列表出現沒有日誌的幽靈會話。
			var Existing = await ReadMeta(Meta.Id, Ct)
				?? throw KeysErr.Agent.SessNotFound__.ToErr(Meta.Id);

			// 3: 只覆蓋有語義的欄位。id 與建立時間屬於存儲層，呼叫方改不動。
			Existing.Cwd = Meta.Cwd;
			Existing.Title = Meta.Title;
			Existing.Model = Meta.Model;
			Existing.ParentId = Meta.ParentId;
			Existing.SystemPrompt = Meta.SystemPrompt;
			// UpdatedAt 刻意不動：改標題不是「會話有活動」，
			// 否則只是自動取了個標題就會把會話跳到列表最前面。

			// 4: 原子換名寫回。
			await WriteMetaUnlocked(Existing, Ct);
		}
		finally {
			Lock.Release();
		}
	}

	[Doc("""
	追加一條事件，並按活動語義刷新會話的活動時刻。

	*為何不是每條事件都重寫 meta*: 一次追加本來就是「寫日誌 + 讀 meta + 寫 meta」三次 IO;
	串流期的事件(每個助手訊息、每次用量、每個工具調用與結果)都重寫一次,
	等於把「寫日誌」的成本放大三倍, 而列表排序完全看不出差別。

	*更新策略*:
	1. 生命週期事件(TurnStart／UserMsg／TurnEnd)立即刷新: 一輪的開始、用戶開口、
	   一輪結束都是使用者能感知的「活動」。
	2. 其餘事件最多每 MinUpdatedAtIntervalMs 毫秒刷新一次:
	   同一輪內的批量事件不再逐條寫 meta, 但長會話仍會週期性反映活動。
	""")]
	public async Task Append(str SessId, SessEv Ev, CT Ct) {
		var Lock = LockFor(SessId);
		await Lock.WaitAsync(Ct);
		try {
			await AppendUnlocked(SessId, [Ev], Ct);
		}
		finally {
			Lock.Release();
		}
	}

	[Doc("""
	批量追加事件；一次開檔把整批逐行寫完、flush 一次，最後按活動語義刷新 meta 一次。

	*為何要批量入口*: Fork 這類「複製 N 條歷史」的呼叫方原先逐條 Append,
	每條都要「開檔+寫+flush+讀 meta+寫 meta」——N 條事件的成本是 O(N×每事件開銷)。
	批量一次開檔後, 成本攤薄為 O(N×序列化) + O(1) 檔案開關。

	*原子性與 Append 一致*: 整批仍在同一把會話鎖內寫入;
	寫入途中進程崩潰時, 落盤的行數可能少於整批(逐條 Append 也一樣),
	日誌仍是一行一條的合法 JSONL, 不會出現半行。
	""")]
	public async Task AppendBatch(str SessId, IList<SessEv> Evs, CT Ct) {
		var Lock = LockFor(SessId);
		await Lock.WaitAsync(Ct);
		try {
			await AppendUnlocked(SessId, Evs, Ct);
		}
		finally {
			Lock.Release();
		}
	}

	[Doc("鎖內的追加實現；Append 與 AppendBatch 共用, 只開一次檔、只做一次 meta 判定。")]
	async Task AppendUnlocked(str SessId, IList<SessEv> Evs, CT Ct) {
		// 1: 先落地事件; 日誌是唯一真相, 即使後面的 meta 更新失敗也不能丟事件。
		//    整批逐行寫進同一個開着的檔案, flush 一次。
		Directory.CreateDirectory(SessDir(SessId));
		await using (var Fs = new FileStream(
			EvPath(SessId), FileMode.Append, FileAccess.Write, FileShare.Read,
			bufferSize: 4096, useAsync: true
		)) {
			foreach (var Ev in Evs) {
				var Json = AppJson.Inst.Serialize(Ev, AppJsonCtx.Default.SessEv);
				var Bytes = Encoding.UTF8.GetBytes(Json + "\n");
				await Fs.WriteAsync(Bytes, Ct);
			}
			await Fs.FlushAsync(Ct);
		}

		// 2: 只有該刷新時才做「讀 meta → 改時間 → 原子換名」這一組寫入。
		//    批量時以整批的語義判定: 生命週期事件在批內或間隔已到, 都刷新一次。
		var Meta = await ReadMeta(SessId, Ct);
		if (Meta is null) {
			return;
		}
		var Now = (i64)UnixMs.Now();
		var ShouldRefresh = false;
		foreach (var Ev in Evs) {
			if (ShouldRefreshUpdatedAt(Ev, Meta.UpdatedAt, Now)) {
				ShouldRefresh = true;
				break;
			}
		}
		if (!ShouldRefresh) {
			return;
		}
		Meta.UpdatedAt = Now;
		await WriteMetaUnlocked(Meta, Ct);
	}

	public async Task Delete(str SessId, CT Ct) {
		// 1: id 必須是合法 ULID。目錄名是拼接出來的，不先驗證就等於開放任意路徑刪除；
		//    分隔符與 `..` 一律在這裡擋掉（合法的 ULID 字元集本來就不含它們）。
		if (!IsUlid(SessId)) {
			throw KeysErr.Agent.EmptySessId__.ToErr(SessId);
		}

		// 2: 與追加互斥，避免刪到一半還有事件寫入。
		var Lock = LockFor(SessId);
		await Lock.WaitAsync(Ct);
		try {
			var Dir = SessDir(SessId);
			// 3: 不存在視為「已經刪掉」：重複刪除不該讓呼叫方失敗（冪等）。
			//    要區分「存在與否」請先用 Get；CLI 就是這樣回退出碼 2 的。
			if (!Directory.Exists(Dir)) {
				return;
			}
			// 4: 整棵目錄一起刪：session.jsonl、meta.json、attachments/、spill/ 都只在這裡面。
			Directory.Delete(Dir, recursive: true);
			// 5: 回收這個會話的鎖。等在它上的呼叫者不受影響(手上的信號量仍有效),
			//    之後同 id 的新寫入會拿到新的鎖——通常意味着同一 id 被重建, 語義正確。
			WriteLocks.TryRemove(SessId, out _);
		}
		finally {
			Lock.Release();
		}
	}

	[Doc("""
	會話 id 是否為合法 ULID。
	*為何要自己驗*: 存儲用 id 拼目錄路徑；只要不是 ULID 就沒有合法的路徑語義，
	與其逐字元黑名單，不如直接要求它落在 ULID 的字母表裡（26 位 Crockford base32，不含 I／L／O／U）。
	""")]
	static bool IsUlid(str Id) {
		if (Id.Length != 26) {
			return false;
		}
		foreach (var C in Id) {
			var U = char.ToUpperInvariant(C);
			var IsDigit = U >= '0' && U <= '9';
			var IsLetter = U >= 'A' && U <= 'Z' && U is not ('I' or 'L' or 'O' or 'U');
			if (!IsDigit && !IsLetter) {
				return false;
			}
		}
		return true;
	}

	public async Task<bool> TruncateBefore(str SessId, str EvId, CT Ct) {
		// 1: id 是路徑片段, 先擋掉非法值(與 Append 共用同一套 ULID 檢查)。
		if (!IsUlid(SessId)) {
			throw KeysErr.Agent.EmptySessId__.ToErr(SessId);
		}
		var Found = false;
		// 2: 保留分界事件之前的每一行; 看到分界事件之後全部丟棄。
		return await RewriteJournal(SessId, LineId => {
			if (!Found) {
				if (LineId == EvId) {
					Found = true;
					return true;
				}
				return false;
			}
			return true;
		}, () => Found, Ct);
	}

	public async Task<bool> DeleteRange(str SessId, str FromEvId, str? ToEvId, CT Ct) {
		if (!IsUlid(SessId)) {
			throw KeysErr.Agent.EmptySessId__.ToErr(SessId);
		}
		var FoundFrom = false;
		var Done = ToEvId is null;
		// 1: 未到頭事件前全部保留; 到了就開始丟, 丟到尾事件(含)為止。
		//    尾事件為 null 表示刪到結尾, 故 Done 一開始就是真。
		return await RewriteJournal(SessId, LineId => {
			if (!FoundFrom) {
				if (LineId != FromEvId) {
					return false;
				}
				FoundFrom = true;
				// 頭尾是同一個事件時, 這一行既是頭也是尾。
				if (ToEvId is not null && LineId == ToEvId) {
					Done = true;
				}
				return true;
			}
			if (Done) {
				return false;
			}
			if (ToEvId is not null && LineId == ToEvId) {
				Done = true;
			}
			return true;
		}, () => FoundFrom && Done, Ct);
	}

	[Doc($$"""
	原子地重寫事件日誌: 逐行讀出、按丟棄規則寫進暫存檔, 再整檔替換。

	*為何不把事件全讀進記憶體*: 長會話的日誌可能有數萬行; 逐行流式處理
	讓記憶體用量與會話長度無關, 也保留了「事件 JSON 原樣不改寫」這一點。

	*殘行策略與 Read 一致*: 最後一行可能是崩潰時寫到一半的殘行——
	Read 路徑遇殘行時記警告並截斷, 改寫路徑若對壞行拋例外,
	就會出現「能回放、不能改寫」的死鎖: 崩潰恢復後的編輯重發全部失效。
	故這裡對壞行同樣截斷(記警告、停止複製, 其後的行不進新日誌),
	改寫結果與 Read 讀到的內容嚴格一致。

	#Prm[SessId][會話 id]
	#Prm[Drop][回傳真表示丟棄這一行]
	#Prm[Commit][串流結束後、替換前呼叫; 回傳假表示不提交(找不到目標事件)]
	#Rtn[確實替換了為真]
	""")]
	async Task<bool> RewriteJournal(str SessId, Func<str, bool> Drop, Func<bool> Commit, CT Ct) {
		var Lock = LockFor(SessId);
		await Lock.WaitAsync(Ct);
		try {
			var PathJournal = EvPath(SessId);
			if (!File.Exists(PathJournal)) {
				return false;
			}
			var PathTmp = PathJournal + ".tmp-" + SessEvMk.NewId();
			try {
				await using (var In = new FileStream(
					PathJournal, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true
				))
				using (var Reader = new StreamReader(In, Encoding.UTF8))
				await using (var OutFs = new FileStream(
					PathTmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true
				))
				using (var Writer = new StreamWriter(OutFs, new UTF8Encoding(false))) {
					while (true) {
						var Line = await Reader.ReadLineAsync(Ct);
						if (Line is null) {
							break;
						}
						if (Line.Length == 0) {
							continue;
						}
						// 殘行: 拿不到 id 就與 Read 一致地截斷, 不讓單行壞數據鎖死改寫。
						if (!TryReadEvId(Line, out var LineId)) {
							AppLog.Warn($"會話 '{SessId}' 的日誌在改寫時遇殘行，於此截斷。");
							break;
						}
						if (Drop(LineId)) {
							continue;
						}
						await Writer.WriteLineAsync(Line.AsMemory(), Ct);
					}
					await Writer.FlushAsync(Ct);
				}

				// 1: 沒有命中目標事件就不提交: 刪除/截斷是空操作, 日誌保持原樣。
				if (!Commit()) {
					File.Delete(PathTmp);
					return false;
				}
				// 2: 同目錄內換名是原子操作; 讀者要嘛看到舊檔, 要嘛看到新檔。
				//    殘行截斷也走這裡: Commit 由各自的閉包判定, 殘行不影響「找到目標事件與否」
				//    (殘行在目標事件之後才可能出現——它是最後一行)。
				File.Move(PathTmp, PathJournal, overwrite: true);
			}
			catch {
				// 3: 任何失敗都清掉暫存檔, 不把半份日誌留在會話目錄裡。
				try {
					if (File.Exists(PathTmp)) {
						File.Delete(PathTmp);
					}
				}
				catch (IOException) {
					// 清理失敗不掩蓋原本的錯誤。
				}
				throw;
			}

			// 4: 日誌變短了, 這確實是「會話有活動」, 列表應把它排到最近。
			var Meta = await ReadMeta(SessId, Ct);
			if (Meta is not null) {
				Meta.UpdatedAt = (i64)UnixMs.Now();
				await WriteMetaUnlocked(Meta, Ct);
			}
			return true;
		}
		finally {
			Lock.Release();
		}
	}

	[Doc($$"""
	讀出一行事件 JSON 的 id; 行壞掉時回 false(與 Read 路徑的截斷策略共用)。
	殘行的定義: 不是合法 JSON、不是物件、或沒有字串型別的 `Id` 成員。
	""")]
	static bool TryReadEvId(str Line, out str EvId) {
		EvId = "";
		try {
			using var Doc = JsonDocument.Parse(Line);
			if (Doc.RootElement.ValueKind == JsonValueKind.Object
				&& Doc.RootElement.TryGetProperty("Id", out var IdEl)
				&& IdEl.ValueKind == JsonValueKind.String) {
				EvId = IdEl.GetString() ?? "";
				return true;
			}
			return false;
		}
		catch (JsonException) {
			return false;
		}
	}

	[Doc("活動時刻的刷新間隔下限(毫秒); 列表精確到秒已足夠, 再小就等於每條事件都重寫。")]
	public const i64 MinUpdatedAtIntervalMs = 1_000;

	[Doc($$"""
	判斷這次追加要不要刷新 {{nameof(SessMeta.UpdatedAt)}}。

	#Prm[Ev][剛追加的事件]
	#Prm[PrevUpdatedAt][目前的活動時刻, Unix 毫秒]
	#Prm[Now][現在, Unix 毫秒]
	#Rtn[要刷新為真]
	""")]
	static bool ShouldRefreshUpdatedAt(SessEv Ev, i64 PrevUpdatedAt, i64 Now) {
		// 1: 生命週期事件一定刷新, 列表的「最近活動」因此不會落後一次真實的開輪／收輪。
		if (Ev.Type is ESessEvType.TurnStart or ESessEvType.UserMsg or ESessEvType.TurnEnd) {
			return true;
		}
		// 2: 其餘事件按間隔節流; 時鐘回撥時差距會是負數, 也視為「可以刷新」。
		return Now - PrevUpdatedAt >= MinUpdatedAtIntervalMs;
	}

	public async IAsyncEnumerable<SessEv> Read(
		str SessId
		, [EnumeratorCancellation] CT Ct
	) {
		var PathEv = EvPath(SessId);
		if (!File.Exists(PathEv)) {
			// 不存在的會話讀出空序列：呼叫方據此得到空歷史，而不是一個無從處理的例外。
			yield break;
		}

		// 1: 讀取要與追加並存，故共享讀；開檔模式走共用入口(TextFileOpen)——
		//    與 ReadFileTool、GrepTool 同一個出處, 緩衝與編碼策略不會漂移。
		await using var Fs = TextFileOpen.OpenSharedRead(PathEv);
		using var Reader = TextFileOpen.MkReader(Fs);

		while (true) {
			Ct.ThrowIfCancellationRequested();
			var Line = await Reader.ReadLineAsync(Ct);
			if (Line is null) {
				break;
			}
			if (str.IsNullOrWhiteSpace(Line)) {
				continue;
			}

			// 2: 最後一行可能是崩潰時寫到一半的殘行。序列化失敗就停在這裡：
			//    吞掉它會讓後面的投影少一條卻毫無痕跡，拋出去則整個會話都打不開。
			SessEv? Ev;
			try {
				Ev = AppJson.Inst.Deserialize(Line, AppJsonCtx.Default.SessEv);
			}
			catch (Exception Ex) {
				AppLog.Warn($"會話 '{SessId}' 的事件日誌在殘行處截斷：{Ex.Message}");
				break;
			}
			if (Ev is null) {
				AppLog.Warn($"會話 '{SessId}' 的事件日誌在空行處截斷。");
				break;
			}
			yield return Ev;
		}
	}

	public async Task<IList<AttachmentRef>> AppendAttachments(
		str SessId, IList<ImgIn> Images, CT Ct
	) {
		var R = new List<AttachmentRef>(Images.Count);
		if (Images.Count == 0) {
			return R;
		}
		var Dir = AttachmentDir(SessId);
		Directory.CreateDirectory(Dir);

		foreach (var Img in Images) {
			Ct.ThrowIfCancellationRequested();

			// 1: 檔案名用附件 id＋由 MediaType 推的副檔名；id 是 ULID，
			//    故同一會話內不會撞名，也不需要先查目錄。
			var Id = SessEvMk.NewId();
			var Ext = ExtOfMediaType(Img.MediaType);
			var FileName = Id + Ext;
			var Full = Path.Combine(Dir, FileName);

			// 2: Base64 不合法時明確失敗。這種錯來自呼叫方，不是存儲層能修復的。
			byte[] Bytes;
			try {
				Bytes = Convert.FromBase64String(Img.Base64);
			}
			catch (FormatException Ex) {
				// 鍵化異常; 原始訊息放進 DebugInfo(供日誌排查), 不丟失線索。
				var Err = KeysErr.Session.BadBase64__.ToErr(Img.MediaType);
				Err.DebugInfo!.Add(Ex.Message);
				throw Err;
			}

			await using (var Fs = new FileStream(
				Full, FileMode.CreateNew, FileAccess.Write, FileShare.None,
				bufferSize: 4096, useAsync: true
			)) {
				await Fs.WriteAsync(Bytes, Ct);
				await Fs.FlushAsync(Ct);
			}

			// 3: 事件裡記的是相對會話目錄的路徑，換機器、換絕對路徑都還原得出來。
			R.Add(new AttachmentRef {
				Id = Id,
				MediaType = Img.MediaType,
				RelPath = "attachments/" + FileName,
				SizeBytes = Bytes.LongLength,
			});
		}
		return R;
	}

	public async Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		var Full = ResolveRelPath(SessId, Ref.RelPath);
		if (!File.Exists(Full)) {
			// 檔案缺失屬於系統層錯誤(附件被外部刪除), 保持 BCL 例外型別——
			// 契約(ReadAttachment 的 Doc)已明文 FileNotFoundException, 消費端按型別 catch。
			throw new FileNotFoundException(
				Todo.I18n("會話附件不存在，無法重建圖片歷史。"), Full
			);
		}
		var Bytes = await File.ReadAllBytesAsync(Full, Ct);
		return new ImgIn {
			MediaType = Ref.MediaType,
			Base64 = Convert.ToBase64String(Bytes),
		};
	}

	[Doc($$"""
	把事件附加到日誌尾巴。

	*為何要獨立成不帶鎖的私有方法*: {{nameof(Create)}} 已經持有寫鎖，
	若它再呼叫帶鎖的 {{nameof(Append)}} 就會自鎖死。
	*已被 {{nameof(AppendUnlocked)}} 吸收*: 批量入口需要「一次開檔寫多行」,
	單行版只是批量版的一元素特例, 保留兩份會漂移; 本方法留給 {{nameof(Create)}}
	是因為它只寫首條事件、不觸發 meta 判定, 語義與批量路徑不同。
	""")]
	async Task AppendLineUnlocked(str SessId, SessEv Ev, CT Ct) {
		Directory.CreateDirectory(SessDir(SessId));
		var Json = AppJson.Inst.Serialize(Ev, AppJsonCtx.Default.SessEv);
		var Bytes = Encoding.UTF8.GetBytes(Json + "\n");

		// 一次 append 只寫一行；開關檔案的代價換來「進程崩潰時最多壞最後一行」。
		await using var Fs = new FileStream(
			EvPath(SessId), FileMode.Append, FileAccess.Write, FileShare.Read,
			bufferSize: 4096, useAsync: true
		);
		await Fs.WriteAsync(Bytes, Ct);
		await Fs.FlushAsync(Ct);
	}

	[Doc("讀中繼資料；檔案不存在回 null（會話不存在是正常狀態，不是錯誤）。")]
	async Task<SessMeta?> ReadMeta(str SessId, CT Ct) {
		var PathMeta = MetaPath(SessId);
		if (!File.Exists(PathMeta)) {
			return null;
		}
		// IJsonSerializer 沒有「串流＋源生成型別資訊」的異步反序列化，
		// 故先整檔讀成字節再走 AOT 安全的 Deserialize(ReadOnlySpan<byte>, JsonTypeInfo)。
		// meta.json 只有幾百字節，整檔讀不構成問題。
		var Bytes = await File.ReadAllBytesAsync(PathMeta, Ct);
		return AppJson.Inst.Deserialize(Bytes, AppJsonCtx.Default.SessMeta);
	}

	[Doc("寫中繼資料；先寫暫存檔再換名，避免半份 JSON 被列表讀到。")]
	async Task WriteMetaUnlocked(SessMeta Meta, CT Ct) {
		Directory.CreateDirectory(SessDir(Meta.Id));
		var PathMeta = MetaPath(Meta.Id);
		var PathTmp = PathMeta + ".tmp";
		var Json = AppJson.Inst.Serialize(Meta, AppJsonCtx.Default.SessMeta);
		var Bytes = Encoding.UTF8.GetBytes(Json);

		await using (var Fs = new FileStream(
			PathTmp, FileMode.Create, FileAccess.Write, FileShare.None,
			bufferSize: 4096, useAsync: true
		)) {
			await Fs.WriteAsync(Bytes, Ct);
			await Fs.FlushAsync(Ct);
		}
		// File.Move(overwrite) 在同一卷上是原子換名，讀者不會看到中間狀態。
		File.Move(PathTmp, PathMeta, overwrite: true);
	}

	[Doc("把事件裡的相對路徑解析成絕對路徑，並確保沒有跑出會話目錄。")]
	str ResolveRelPath(str SessId, str RelPath) {
		var Dir = SessDir(SessId);
		var Full = Path.GetFullPath(Path.Combine(Dir, RelPath));
		// 事件是從磁碟讀回來的，其中的路徑不可信：擋掉 `..` 造成的越界讀取。
		var Prefix = Path.GetFullPath(Dir) + Path.DirectorySeparatorChar;
		if (!Full.StartsWith(Prefix, StringComparison.Ordinal)) {
			throw KeysErr.Session.AttachPathEscape__.ToErr(RelPath);
		}
		return Full;
	}

	[Doc("由 MIME 型別推副檔名；未知型別用 .bin，寧可留下檔案也不要因為型別不認識就拒絕存。")]
	static str ExtOfMediaType(str MediaType) {
		return MediaType switch {
			"image/png" => ".png",
			"image/jpeg" => ".jpg",
			"image/webp" => ".webp",
			"image/gif" => ".gif",
			_ => ".bin",
		};
	}
}
