namespace Pryts.Client.Infra.Cfg;

using Pryts.Core;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc("""
一個可選的模型。

*能力三項的默認值*: Tools=true、Images=false、Thinking=false。
工具幾乎是 OpenAI 兼容端的基本盤故預設開; 圖片與思考欠聲明按「不支援」處理——
欠聲明的代價不對稱: 低報只是提前拒絕並指名模型, 高報則等訊息已持久化才被供應商拒。
""")]
public class ModelEntry{
	[Doc("模型 id; 送給供應商的 `model` 欄位。")]
	public str Id {get;set;} = "";

	[Doc("顯示名稱; 界面下拉用。空串表示直接顯示 id。")]
	public str Name {get;set;} = "";

	[Doc("歸屬供應商名。配置裏不寫(條目住在供應商的 models 下), 由解析回填; 兼容層填 default。")]
	public str Provider {get;set;} = "";

	[Doc("上下文窗口 token 數; 0 表示未聲明, 解析時走三級回退(條目→供應商→全局鍵)。")]
	public i64 ContextWindow {get;set;}

	[Doc("是否支援工具調用。")]
	public bool SupportsTools {get;set;} = true;

	[Doc("是否支援圖片輸入。")]
	public bool SupportsImages {get;set;}

	[Doc("是否支援思考內容(reasoning)。接入層據此決定歷史回放帶不帶 reasoning 欄位。")]
	public bool SupportsThinking {get;set;}
}

[Doc("""
一個供應商的配置(`KeysAppCfg.Providers` JSON 的一項)。

*與 dsh 的對照*: dsh 的 provider profile 還含傳輸、重試、圖片預算等十餘欄位;
Pryts 首期只接 OpenAI 兼容協議, 這裏只留送請求真正要用的少數幾個,
其餘等第二家協議出現再按需加, 不預做抽象。
""")]
public class ProviderProfile{
	[Doc("供應商名; 即 JSON 的鍵, 解析時回填。也是模型引用 `供應商/模型id` 的前綴。")]
	public str Name {get;set;} = "";

	[Doc("接口基地址; OpenAI 兼容協議, 建議結尾不含斜線(解析會順手去掉)。")]
	public str BaseUrl {get;set;} = "";

	[Doc("API 金鑰（舊版明文字段；只讀兼容，設定頁不再寫回）。空串表示本供應商不設鑰(本地網關常見); 兼容層合成時回退舊全局 ApiKey。")]
	public str ApiKey {get;set;} = "";

	[Doc("API 金鑰的引用名（例如 `DEEPSEEK_API_KEY`）；秘密存於本地憑證儲存或環境變數，不寫入配置檔。")]
	public str ApiKeyEnv {get;set;} = "";

	[Doc("顯示名; 空串表示用供應商名。")]
	public str DisplayName {get;set;} = "";

	[Doc("本供應商模型的上下文窗口回退值; 0 表示直接用全局鍵。")]
	public i64 DefaultContextWindow {get;set;}

	[Doc("本供應商的模型清單。")]
	public IList<ModelEntry> Models {get;set;} = [];
}

[Doc("""
一次模型引用的解析結果: 送一次請求所需的三件事(id、基地址、金鑰)湊齊了。

*ContextWindow 已是終值*: 解析時已走完三級回退, 消費端不必再補。
""")]
public class ResolvedModel{
	[Doc("模型 id; 原樣送給供應商(透傳時就是引用原文)。")]
	public str Id {get;set;} = "";

	[Doc("歸屬供應商名。")]
	public str Provider {get;set;} = "";

	[Doc("接口基地址(已去結尾斜線)。")]
	public str BaseUrl {get;set;} = "";

	[Doc("API 金鑰; 可爲空串(供應商未設鑰)。")]
	public str ApiKey {get;set;} = "";

	[Doc("上下文窗口(三級回退後的終值)。")]
	public i64 ContextWindow {get;set;}

	[Doc("能力聲明; 即歸屬條目的聲明(兼容層合成者爲默認值)。")]
	public ModelEntry Entry {get;set;} = new();
}

[Doc($$"""
模型解析的輸入快照: 全局配置裏與模型解析相關的鍵各取一份。

*爲何是快照而不是每次讀鍵*: 一次解析要讀七個鍵, 供應商 JSON 又要整體解析一次;
湊成一份不可變輸入, 解析本身變成純函數, 測試與緩存(日後要做的話)都有抓手。
""")]
public class ModelCatalogCtx{
	[Doc("`KeysAppCfg.Providers` 的原值（讀者回的 `IDictionary<str, obj?>`）; null/空表示走兼容層。")]
	public IDictionary<str, obj?>? ProvidersObj {get;set;}

	[Doc("`KeysAppCfg.DefaultProvider` 的原值。")]
	public str DefaultProvider {get;set;} = "";

	[Doc("兼容層用的舊全局 `ApiBaseUrl`。")]
	public str FallbackBaseUrl {get;set;} = "";

	[Doc("兼容層用的舊全局 `ApiKey`。")]
	public str FallbackApiKey {get;set;} = "";

	[Doc("兼容層用的舊全局 `Models` 清單（讀者回的 `IList<obj?>`）。")]
	public IList<obj?>? FallbackModelsList {get;set;}

	[Doc("全局 `ContextWindow` 鍵; 回退鏈的最後一級。")]
	public i64 GlobalContextWindow {get;set;} = 200_000;

	[Doc("執行期解析 `apiKeyEnv` 引用的回呼（環境變數／憑證儲存）；null 時該引用解析為空。")]
	public Func<str, str?>? CredentialResolver {get;set;}
}

[Doc("""
`Providers` JSON 的探測結果分類（設定頁顯示目錄狀態用）。

*與 {{nameof(ModelCatalog.ParseProviders)}} 的差別*: 那個只管解析出可用供應商；
設定頁要分辨「未配置」「全部可用」與「部分供應商被跳過（例如缺 baseUrl）」，
失敗時還要有明確錯誤可顯示，故另外給一個不記警告的探測入口。
""")]
public enum EProvidersProbeStatus{
	[Doc("空串或空物件：尚未配置任何供應商（會走兼容層）。")]
	Empty,
	[Doc("JSON 物件：至少宣告了一個供應商（可能部分被跳過，見 Loaded < Declared）。")]
	Ok,
	[Doc("壞 JSON 或根不是物件：模型配置無法解析。")]
	Invalid,
}

[Doc("""
{{nameof(KeysAppCfg.Providers)}} 原值的探測結果。
""")]
public class ProvidersProbeResult{
	[Doc("分類。")]
	public EProvidersProbeStatus Status {get;set;}

	[Doc("JSON 物件裡宣告的供應商鍵數（只計非空白鍵）。")]
	public i32 Declared {get;set;}

	[Doc("其中能解析成可用供應商（有非空 baseUrl）的數量。")]
	public i32 Loaded {get;set;}
}

[Doc($$"""
模型清單與多供應商配置的解析。

*爲何放在 Client/Infra/Cfg*: 鍵族屬於客戶端契約; 解析放在它旁邊,
界面、接入層與無界面入口都能共用同一份規則, 不必各自再寫一次 `JsonDocument`。

*容錯*: 壞 JSON、根形狀不對、非物件項目都只記警告並跳過——模型配置壞掉時,
應用應該提示使用者重新設定, 而不是起不來。

*兼容層*: {{nameof(KeysAppCfg.Providers)}} 未配置時, 自動合成名爲 `default` 的
舊式供應商(舊全局三鍵), 舊配置零改動照常工作。
""")]
public static partial class ModelCatalog{
	[Doc($$"""
	解析舊式模型清單(`KeysAppCfg.Models` 的形狀, 但補讀能力欄位)。
	*保留它的理由*: 界面下拉與兼容層都用這個形狀; 新代碼應優先走
	{{nameof(ParseProvidersObj)}}＋{{nameof(Flatten)}}。
	#Prm[Json][模型清單 JSON 字符串（舊配置/測試用）; 空串或 `[]` 表示未配置。]
	#Rtn[模型清單; 內容不合法時爲空清單(已記警告)。條目的 Provider 恆爲空, 由上層補。]
	""")]
	public static partial IList<ModelEntry> Parse(str Json);

	[Doc($$"""
	解析舊式模型清單——對象版(`KeysAppCfg.Models` 是 `KeyNode<obj?`,
	讀者回 `IList<obj?>`, 每項是 `IDictionary<str, obj?>`)。
	#Prm[List][讀者回的清單; null 當未配置。]
	#Rtn[同 {{nameof(Parse)}}。]
	""")]
	public static partial IList<ModelEntry> ParseList(IList<obj?>? List);

	[Doc($$"""
	解析多供應商配置——對象版(`KeysAppCfg.Providers` 是 `KeyNode<obj?>`,
	讀者回 `IDictionary<str, obj?>`: 供應商名 → 配置對象)。
	#Prm[Obj][讀者回的對象; null 或空字典回空清單(兼容層由此觸發)。]
	#Rtn[供應商清單(保持聲明順序), Name 已回填; 形狀不對的項跳過(已記警告)。]
	""")]
	public static partial IList<ProviderProfile> ParseProvidersObj(IDictionary<str, obj?>? Obj);

	[Doc($$"""
	解析多供應商配置——JSON 字符串版（舊配置/測試用）。
	#Prm[Json][`KeysAppCfg.Providers` 的值; 空串或 `{}` 回空清單(兼容層由此觸發)。]
	#Rtn[供應商清單(保持 JSON 順序), Name 已回填; 內容不合法時爲空清單(已記警告)。]
	""")]
	public static partial IList<ProviderProfile> ParseProviders(str Json);

	[Doc($$"""
	探測 `KeysAppCfg.Providers` 原值（不寫日誌，供設定頁狀態顯示）——對象版。
	#Prm[Obj][讀者回的對象; null 視爲 Empty。]
	#Rtn[探測結果；形狀不對為 Invalid，空物件為 Empty。]
	""")]
	public static partial ProvidersProbeResult ProbeProvidersObj(IDictionary<str, obj?>? Obj);

	[Doc($$"""
	探測 `KeysAppCfg.Providers` 原值（不寫日誌，供設定頁狀態顯示）——字符串版（舊配置/測試用）。
	#Prm[Json][Providers 鍵的原值。]
	#Rtn[探測結果；壞 JSON／根不對為 Invalid，空串或 `{}` 為 Empty。]
	""")]
	public static partial ProvidersProbeResult ProbeProviders(str? Json);

	[Doc($$"""
	從配置讀一份解析輸入快照。
	#Prm[Cfg][任一配置讀者; 傳 AppCfg.Inst 即全局配置。]
	#Rtn[快照; 讀者缺鍵時各欄位走聲明默認。]
	""")]
	public static partial ModelCatalogCtx Load(ICfgReader Cfg);

	[Doc($$"""
	攤平所有供應商的模型, 供界面下拉與清單顯示。
	*兼容層在此生效*: Providers 未配置時攤的是合成 default 供應商的舊清單。
	條目的 Provider 欄位已回填, 顯示層可用 `供應商/名稱` 分組或標註。
	#Prm[Ctx][解析輸入快照。]
	#Rtn[所有(或兼容的)模型, 按供應商順序、供應商內按聲明順序。]
	""")]
	public static partial IList<ModelEntry> Flatten(ModelCatalogCtx Ctx);

	[Doc($$"""
	把一次模型引用解析成送請求所需的三件事。

	引用語義(見 {{nameof(KeysAppCfg.Providers)}} 的鍵文檔):
	`供應商名/模型id` 顯式指定, 找不到該供應商或該模型時回 null(明確失敗,
	不猜); 純 `模型id` 跨供應商查找, 唯一命中即用、多命中歸 DefaultProvider
	(沒有 DefaultProvider 或它沒有該模型則用第一個命中的)、零命中掛默認供應商
	原樣透傳(兼容直填供應商模型名)。
	#Prm[Ctx][解析輸入快照。]
	#Prm[ModelRef][模型引用; 空串視爲未配置。]
	#Rtn[解析結果; 清單空(含兼容層也沒有基地址)或顯式引用落空時爲 null。]
	""")]
	public static partial ResolvedModel? Resolve(ModelCatalogCtx Ctx, str ModelRef);
}
