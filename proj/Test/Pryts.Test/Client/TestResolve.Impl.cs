using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 實現文件: 模型引用的三級解析與窗口回退。
public partial class TestModelProviders{

	// 測試用的兩供應商快照: same 在兩家都有, 只在 local 有。
	// JSON 字符串經 JsonToDict 轉成讀者的值模型形狀(jsonr 解碼後同構)。
	static ModelCatalogCtx MkCtx(str DefaultProvider = ""){
		return new ModelCatalogCtx{
			ProvidersObj = JsonToDict("""
			{
			  "deepseek": {
			    "baseUrl": "https://api.deepseek.com/",
			    "apiKey": "sk-a",
			    "defaultContextWindow": 128000,
			    "models": [ { "id": "chat", "contextWindow": 64000 }, { "id": "same" } ]
			  },
			  "local": {
			    "baseUrl": "http://127.0.0.1:8000",
			    "models": [ { "id": "qwen" }, { "id": "same" } ]
			  }
			}
			"""),
			DefaultProvider = DefaultProvider,
			GlobalContextWindow = 200_000,
		};
	}

	[Doc("測試工具: JSON 字符串 → 讀者的值模型字典(jsonr 解碼後的同構形狀)。")]
	static IDictionary<str, obj?>? JsonToDict(str Json){
		using var Doc = System.Text.Json.JsonDocument.Parse(Json);
		return ToObj(Doc.RootElement) as IDictionary<str, obj?>;
	}

	static obj? ToObj(System.Text.Json.JsonElement El){
		switch(El.ValueKind){
			case System.Text.Json.JsonValueKind.Object:
				var D = new Dictionary<str, obj?>(StringComparer.Ordinal);
				foreach(var P in El.EnumerateObject()){
					D[P.Name] = ToObj(P.Value);
				}
				return D;
			case System.Text.Json.JsonValueKind.Array:
				var L = new List<obj?>();
				foreach(var I in El.EnumerateArray()){
					L.Add(ToObj(I));
				}
				return L;
			case System.Text.Json.JsonValueKind.String:
				return El.GetString();
			case System.Text.Json.JsonValueKind.Number:
				return El.TryGetInt64(out var Lv) ? Lv : El.GetDouble();
			case System.Text.Json.JsonValueKind.True:
				return true;
			case System.Text.Json.JsonValueKind.False:
				return false;
			default:
				return null;
		}
	}

	public partial void RegisterResolve(){
		this.AddTestCase(nameof(Resolve_ExplicitSlash_HitsExactProvider), Resolve_ExplicitSlash_HitsExactProvider!);
		this.AddTestCase(nameof(Resolve_BareId_UniqueHit_Wins), Resolve_BareId_UniqueHit_Wins!);
		this.AddTestCase(nameof(Resolve_BareId_MultiHit_DefaultProviderWins), Resolve_BareId_MultiHit_DefaultProviderWins!);
		this.AddTestCase(nameof(Resolve_ZeroHit_PassthroughOnDefault), Resolve_ZeroHit_PassthroughOnDefault!);
		this.AddTestCase(nameof(Resolve_ContextWindow_ThreeLevelFallback), Resolve_ContextWindow_ThreeLevelFallback!);
	}

	// 顯式「供應商/id」: 精確命中該供應商; 供應商或模型不存在回 null。
	public partial async Task<nil> Resolve_ExplicitSlash_HitsExactProvider(obj? O){
		var T = Assert.IsTrue;
		var Hit = ModelCatalog.Resolve(MkCtx(), "local/qwen");
		T(Hit is not null && Hit.Provider == "local" && Hit.Id == "qwen", "顯式引用應命中指名供應商");
		T(Hit!.BaseUrl == "http://127.0.0.1:8000", "基地址應取自該供應商(且去結尾斜線)");
		T(ModelCatalog.Resolve(MkCtx(), "nope/qwen") is null, "供應商不存在應回 null");
		T(ModelCatalog.Resolve(MkCtx(), "local/ghost") is null, "模型不存在應回 null");
		T(ModelCatalog.Resolve(MkCtx(), "deepseek/same")!.Provider == "deepseek", "同名模型顯式指定應能區分");
		return NIL;
	}

	// 純 id 唯一命中: 直接用那一家。
	public partial async Task<nil> Resolve_BareId_UniqueHit_Wins(obj? O){
		var T = Assert.IsTrue;
		var Hit = ModelCatalog.Resolve(MkCtx(), "chat");
		T(Hit is not null && Hit.Provider == "deepseek", "唯一命中應落在唯一擁有者");
		T(Hit!.ApiKey == "sk-a", "金鑰應取自命中的供應商");
		return NIL;
	}

	// 純 id 多處命中: DefaultProvider 優先; 沒有 DefaultProvider 用第一個命中。
	public partial async Task<nil> Resolve_BareId_MultiHit_DefaultProviderWins(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.Resolve(MkCtx(""), "same")!.Provider == "deepseek", "無默認供應商時應用第一個命中");
		T(ModelCatalog.Resolve(MkCtx("local"), "same")!.Provider == "local", "默認供應商應贏得多命中");
		return NIL;
	}

	// 純 id 零命中: 掛默認供應商原樣透傳(兼容直填供應商模型名)。
	public partial async Task<nil> Resolve_ZeroHit_PassthroughOnDefault(obj? O){
		var T = Assert.IsTrue;
		var Hit = ModelCatalog.Resolve(MkCtx("local"), "brand-new-model");
		T(Hit is not null && Hit.Id == "brand-new-model" && Hit.Provider == "local", "零命中應掛默認供應商透傳");
		T(Hit!.BaseUrl == "http://127.0.0.1:8000", "透傳仍應有基地址可送");
		T(!Hit.Entry.SupportsImages && Hit.Entry.SupportsTools, "透傳條目應是默認能力(工具真、圖片假)");
		return NIL;
	}

	// 窗口三級回退: 條目 → 供應商 defaultContextWindow → 全局鍵。
	public partial async Task<nil> Resolve_ContextWindow_ThreeLevelFallback(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.Resolve(MkCtx(), "chat")!.ContextWindow == 64000, "條目聲明應最優");
		T(ModelCatalog.Resolve(MkCtx(), "deepseek/same")!.ContextWindow == 128000, "無條目時用供應商默認");
		T(ModelCatalog.Resolve(MkCtx(), "local/qwen")!.ContextWindow == 200_000, "兩級皆無時用全局鍵");
		return NIL;
	}
}
