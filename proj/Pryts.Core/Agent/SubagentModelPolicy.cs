namespace Pryts.Core.Agent;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
子智能體模型選擇的一條精確路由（供應商名＋模型 id）。

*為何帶供應商*: 同一個模型 id 可能同時出現在多個供應商下，只寫模型 id 會讓授權、
解析與實際送出的宿主對不上（與 dsh 的 AllowedModelRoute 同一形狀）。
Pryts 的模型目錄目前沒有 reasoning effort 欄位，故這裡也不造一個。
""")]
public partial class SubagentModelRoute{
	[Doc("供應商名；即 Providers 裡的鍵，也是模型引用 `供應商/模型id` 的前綴。")]
	public str Provider {get;set;} = "";

	[Doc("供應商擁有的精確模型 id（送給對方的 `model` 欄位）。")]
	public str Model {get;set;} = "";

	[Doc("是否與另一條路由精確相同（供應商與模型 id 都按 Ordinal 比對，與模型解析一致）。")]
	public partial bool SameAs(SubagentModelRoute Other);

	[Doc("複製一份，避免把配置或日誌讀出的可變物件直接交給呼叫方改寫。")]
	public partial SubagentModelRoute Clone();
}

[Doc("""
宿主當前的子智能體模型選擇偏好（用戶在設定頁改的那份）。

*與會話策略的差別*: 這是「現在怎麼設定」，只在為新會話記錄策略時快照一次；
會話記錄之後的修改只影響新會話（dsh 語義）。
""")]
public partial class SubagentModelSelectionCfg{
	[Doc("是否允許為子智能體顯式選擇模型。關閉時已保存的允許清單仍保留。")]
	public bool Enabled {get;set;}

	[Doc("允許的模型路由清單；開啟時必須非空。")]
	public IList<SubagentModelRoute> AllowedModels {get;set;} = [];

	[Doc("複製一份快照。")]
	public partial SubagentModelSelectionCfg Clone();
}

[Doc("""
記錄在會話日誌裡的一條會話策略快照。

*為何必有一份*: 設定頁改動只影響新會話；每次派子若重讀當前設定，
舊會話會突然被新清單限制或放寬。dsh 在會話建立時把策略寫成事件並由子會話繼承，
Pryts 以本類存進事件負載，由 {{nameof(SubagentModelPolicyResolver)}} 讀取。
""")]
public partial class SubagentModelSessionPolicy{
	[Doc("本會話是否允許顯式選擇子智能體模型。")]
	public bool Enabled {get;set;}

	[Doc("本會話允許的模型路由（開啟時為非空清單；關閉時為空清單）。")]
	public IList<SubagentModelRoute> AllowedRoutes {get;set;} = [];

	[Doc("複製一份，避免呼叫方改到記錄裡的原物件。")]
	public partial SubagentModelSessionPolicy Clone();

	[Doc("指定的精確路由是否在本會話的允許清單內。")]
	public partial bool Allows(SubagentModelRoute Route);
}

[Doc("""
模型目錄裡一個可供展示的模型項目（給發現工具與設定頁候選清單用）。

*為何不含 reasoning effort*: Pryts 的模型目錄沒有強度資料；介面與工具都不得虛構。
""")]
public partial class SubagentModelCatalogEntry{
	[Doc("供應商名（路由前綴）。")]
	public str Provider {get;set;} = "";

	[Doc("供應商顯示名；缺省時等於 {{nameof(Provider)}}。")]
	public str ProviderName {get;set;} = "";

	[Doc("模型 id。")]
	public str Model {get;set;} = "";

	[Doc("模型顯示名；缺省時等於 {{nameof(Model)}}。")]
	public str ModelName {get;set;} = "";
}

[Doc("""
子智能體模型選擇策略的宿主接縫（dsh 的 Host settings 角色）。

*為何在 Core 定義*: 設定鍵與模型目錄在客戶端程序集，派子的工具在 Biz；
兩邊只依賴這個中立介面。宿主提供當前偏好、模型引用解析與可用目錄，
工具與會話策略解析器只消費它們，不知道 KeysAppCfg 或 ModelCatalog 的存在。
""")]
public interface ISubagentModelPolicySrc{
	[Doc("宿主當前的偏好（每次新會話記錄策略時讀一次）。")]
	SubagentModelSelectionCfg Current {get;}

	[Doc($$"""
	把模型引用解析成精確路由（含供應商）。
	#Prm[{{nameof(ModelRef)}}][模型引用；語義同模型解析（ModelCatalog.Resolve）的入參：`供應商/模型id` 或純模型 id。]
	#Rtn[精確路由；目錄裡解析不到時回 null。]
	""")]
	SubagentModelRoute? ResolveRoute(str ModelRef);

	[Doc("當前模型目錄裡可列出的模型（供應商順序、供應商內宣告順序）。")]
	IList<SubagentModelCatalogEntry> CatalogModels();
}
