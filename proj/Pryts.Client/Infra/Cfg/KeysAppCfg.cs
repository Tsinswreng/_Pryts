namespace Pryts.Client.Infra.Cfg;

using Pryts.Core.Infra;
using Tsinswreng.CsCore;
using Tsinswreng.CsKeyNode;

[Doc($$"""
客戶端配置鍵族（CsKeyNode）。

*鍵與值分離*：鍵在這裡聲明（有靜態型別、有默認值、可跳轉），值從
AppCfg 的兩個源裡按路徑取。業務側一律用 `AppCfg.Inst.Get(KeysAppCfg.Xxx)`，
不得出現字符串鍵名。

*路徑是分段而非字符串*：`TryGet` 收的是 `IReadOnlyList<str>`，所以鍵裡的
{{nameof(MkrKeyNode)}} 分隔符只用於顯示與日誌，不參與取值。

*默認值的去處*：靜態型別鍵上的第三個參數就是默認值。配置裡沒有這個鍵時，
`ICfgReaderExtn.Get<T>` 直接回它——業務側不必再寫一次 `?? 16.0` 這種重複。
""")]
public class KeysAppCfg : KeysDeclBase<KeysAppCfg>, IStaticKeysDecl {

	[Doc("本族共用的節點製造器；分隔符只影響顯示，不參與取值。")]
	public static MkrKeyNode _MkrKeyNode { get; } = new() { PathSep = "/" };

	[Doc("服務端基地址，例如 `http://192.168.1.10:5080`。空串表示用內建的默認值。")]
	public static KeyNode<str> ServerBaseUrl = Mk(null, [nameof(ServerBaseUrl)], "");

	[Doc("界面語言代碼，例如 `zh-Hant`、`en`。空串等於沒設，會退回鍵上的默認值。")]
	public static KeyNode<str> Lang = Mk(null, [nameof(Lang)], "zh-Hant");

	[Doc("""
	引導鍵：GUI 保存的那份配置檔的路徑。相對路徑以用戶資料目錄（Data）為基準，絕對路徑照用。
	檔案內容是 jsonr（`//` 註釋＋R"詞(…)詞" 原生字串）。
	它可以被開發者那份出廠配置改寫，所以實際位置要在讀過出廠配置之後才決定。

	這裡的默認值是默認檔名的*唯一*出處：不再另設一個同名常量，
	否則出廠檔把這個鍵設成空串時，就會有兩處都想決定「改用什麼檔名」。
	""")]
	public static KeyNode<str> RwCfgPath = Mk(null, [nameof(RwCfgPath)], "App.Rw.json");

	[Doc("模型供應商的接口基地址。OpenAI 兼容協議, 結尾不含斜線。")]
	public static KeyNode<str> ApiBaseUrl = Mk(null, [nameof(ApiBaseUrl)], "https://api.deepseek.com");

	[Doc("模型供應商的 API 金鑰。不得寫進版本控制; 出廠配置只留空串。")]
	public static KeyNode<str> ApiKey = Mk(null, [nameof(ApiKey)], "");

	[Doc("""
	預設模型名。

	空串表示「未配置」——呼叫方應提示使用者去設定，而不是假裝有一個可用的默認模型;
	模型清單見 {{nameof(Models)}}。
	""")]
	public static KeyNode<str> Model = Mk(null, [nameof(Model)], "");

	[Doc("""
	可選模型清單, 配置裏直接寫 JSON 陣列（原生對象, 不再是裝 JSON 的字符串）。

	每項 `{ "id": "deepseek-v4.1-flash-1017", "name": "顯示名稱" }`;
	空或 `[]` 表示未配置。解析不合法時只記警告, 由界面提示使用者重新設定。

	*與 {{nameof(Providers)}} 的關係*: 這是舊的單供應商鍵; {{nameof(Providers)}} 配置了任何
	供應商時以 {{nameof(Providers)}} 爲準, 本鍵只在兼容層(Providers 爲空)合成默認供應商時
	提供模型清單。新配置建議直接寫 {{nameof(Providers)}}。

	*取值*: 讀者回 `IList<obj?>`（每項是 `IDictionary<str, obj?>`）;
	業務側用無泛型 `TryGet` 拿對象交 {{nameof(ModelCatalog)}} 解析。
	""")]
	public static KeyNode<obj?> Models = Mk(null, [nameof(Models)]);

	[Doc($$"""
	多供應商模型配置; 內容是 JSON 對象: 供應商名 → 該供應商的配置。

	每個供應商的形狀(欄位皆可省, 除 baseUrl 外):
	```
	"deepseek": {
	  "baseUrl": "https://api.deepseek.com",
	  "apiKeyEnv": "DEEPSEEK_API_KEY",
	  "displayName": "DeepSeek",
	  "defaultContextWindow": 128000,
	  "models": [
	    { "id": "deepseek-chat", "name": "對話", "contextWindow": 64000,
	      "supportsTools": true, "supportsImages": false, "supportsThinking": false }
	  ]
	}
	```
	模型條目裏只有 `id` 必填; `name` 省則顯示 id; `contextWindow` 省則三級回退
	(條目 → 供應商的 defaultContextWindow → 全局 {{nameof(ContextWindow)}} 鍵);
	三個能力項默認 true／false／false——能力欠聲明按「不支援」處理,
	免得界面上能附加、送出去才被供應商拒。

	*模型引用語義*(Model 鍵、會話模型、單輪覆蓋通用):
	`"供應商名/模型id"` 顯式指定; 純 `"模型id"` 先跨供應商查找,
	唯一命中即用, 多處命中歸 {{nameof(DefaultProvider)}}, 零命中則掛在默認供應商名下
	原樣透傳(兼容直接填供應商模型名的舊用法)。

	*兼容*: 空或 `{}` 表示未配置, 此時自動合成名爲 `default` 的舊式供應商
	(讀舊全局 {{nameof(ApiBaseUrl)}}／{{nameof(ApiKey)}}／{{nameof(Models)}} 三鍵),
	現有配置零改動照常工作。

	*配置形態*: 原生 JSON 對象（不再套字符串）——jsonr 配置裏可直接換行、加註釋地寫;
	讀者回 `IDictionary<str, obj?>`, 業務側用無泛型 `TryGet` 拿對象交
	{{nameof(ModelCatalog.ParseProvidersObj)}} 解析。

	*金鑰存放*: 每個供應商只記 {{nameof(ProviderProfile.ApiKeyEnv)}} 引用名（例如
	`DEEPSEEK_API_KEY`）；秘密存於本地憑證儲存（{{nameof(IAppPaths.GetDataDir)}} 下的
	`credentials.json`）或同名環境變數，不寫入日常配置檔。舊版明文 `apiKey` 仍可讀取兼容；
	設定頁載入時把它遷移到憑證儲存，保存時改寫為 `apiKeyEnv` 引用並清除明文。
	""")]
	public static KeyNode<obj?> Providers = Mk(null, [nameof(Providers)]);

	[Doc($$"""
	默認供應商名; 空串表示用 {{nameof(Providers)}} 清單中的第一個。

	用於兩處: 模型引用只寫模型 id 且多個供應商都有它時的歸屬,
	以及純模型 id 零命中時的透傳宿主。清單爲空時無語義。
	""")]
	public static KeyNode<str> DefaultProvider = Mk(null, [nameof(DefaultProvider)], "");

	[Doc($$"""
	上下文窗口的全局回退 token 數。

	模型條目沒寫 `contextWindow`、供應商也沒寫 `defaultContextWindow` 時用它。
	它是全應用的唯一出處: 界面的佔用百分比與 ACP 的 usage_update 都從這裏取,
	不要再在任何地方另寫一份 200000。
	""")]
	public static KeyNode<i64> ContextWindow = Mk(null, [nameof(ContextWindow)], 200_000L);

	[Doc("""
	是否允許 `web_fetch` 抓私網、迴環與保留位址; 默認 false(擋)。

	打開等於信任模型與提示詞, 只在完全隔離的內網或本機除錯時使用。
	""")]
	public static KeyNode<bool> WebAllowPrivate = Mk(null, [nameof(WebAllowPrivate)], false);

	[Doc("一輪之內最多走幾步, 防止無限循環。")]
	public static KeyNode<i32> MaxSteps = Mk(null, [nameof(MaxSteps)], 100);

	[Doc($$"""
	同一回覆內多個工具的並行上限。

	*取值語義*: 引擎側小於 1 按 1 處理(見 {{nameof(Pryts.Core.Agent.AgentCfg)}}),
	配置層不預夾, 原值透傳——「填 0 讓它變 1」與「填 1」對使用者是同一件事,
	夾在中間只會讓配置值與實際行爲對不上。
	""")]
	public static KeyNode<i32> MaxToolParallel = Mk(null, [nameof(MaxToolParallel)], 4);

	[Doc("權限模式: `full` 或 `readonly`。")]
	public static KeyNode<str> PermMode = Mk(null, [nameof(PermMode)], "full");

	[Doc("上下文壓縮的觸發閾值, 以估算 token 計。")]
	public static KeyNode<i32> CompactThreshold = Mk(null, [nameof(CompactThreshold)], 60000);

	[Doc("工作目錄; 空串表示新建會話時由使用者用資料夾選擇器挑選（不再回退用戶資料目錄或進程目錄）。")]
	public static KeyNode<str> Cwd = Mk(null, [nameof(Cwd)], "");

	[Doc("""
	MCP 伺服器清單, 配置裏直接寫 JSON 陣列（原生對象）。

	每項 `{ "name": "...", "command": "...", "args": ["..."], "cwd": "...", "env": {"K":"V"} }`;
	空或 `[]` 表示不掛任何 MCP 伺服器。內容不合法時只記警告, 不讓應用起不來。
	讀者回 `IList<obj?>`（每項是 `IDictionary<str, obj?>`）。
	""")]
	public static KeyNode<obj?> McpServers = Mk(null, [nameof(McpServers)]);

	[Doc("同一會話最多同時存在幾個子智能體; 0 表示不限。")]
	public static KeyNode<i32> SubagentMaxPerSess = Mk(null, [nameof(SubagentMaxPerSess)], 4);

	[Doc($$"""
	是否允許 Agent 為子智能體顯式選擇模型（照 dsh 的子智能體模型選擇開關）。

	*關閉（默認）*: 子智能體用配置默認或繼承父模型；帶 `model` 參數的委派會被拒絕。
	已保存的 {{nameof(SubagentAllowedModels)}} 清單照常保留，重新開啟後不必重選。

	*開啟*: {{nameof(SubagentAllowedModels)}} 必須非空，子智能體只能選清單內的模型。
	設定只在為新會話記錄策略時快照；子會話繼承父會話已記錄的授權（dsh 語義）。
	""")]
	public static KeyNode<bool> SubagentModelSelectionEnabled = Mk(null, [nameof(SubagentModelSelectionEnabled)], false);

	[Doc($$"""
	子智能體可選的模型路由清單，內容是 JSON 陣列。

	每項 `{ "provider": "供應商名", "model": "模型id" }`（與 dsh 的 AllowedModelRoute 同形狀）；
	供應商與模型 id 都精確比對。Pryts 的模型目錄沒有 reasoning effort，故清單不含該欄位。
	空字串或 `[]` 表示沒有可選模型；{{nameof(SubagentModelSelectionEnabled)}} 開啟時必須非空。
	關閉開關時不清空本鍵——已選清單要留到重新開啟。
	""")]
	public static KeyNode<str> SubagentAllowedModels = Mk(null, [nameof(SubagentAllowedModels)], "[]");

	[Doc("壓縮摘要的提示詞; 空串表示用引擎內建的。")]
	public static KeyNode<str> CompactPrompt = Mk(null, [nameof(CompactPrompt)], "");

	[Doc("命令閘門規則的 JSON 陣列; 空陣列表示不攔任何命令。每項 {pattern, level, note}。")]
	public static KeyNode<str> CmdGateRules = Mk(null, [nameof(CmdGateRules)], "");

	[Doc("命令閘門是否啟用; 關掉之後 bash 不再攔危險命令。")]
	public static KeyNode<i32> CmdGateEnabled = Mk(null, [nameof(CmdGateEnabled)], 1);
}
