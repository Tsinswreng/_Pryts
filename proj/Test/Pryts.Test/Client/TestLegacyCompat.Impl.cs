using System.Linq;
using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 實現文件: 舊鍵兼容層。
public partial class TestModelProviders{
	public partial void RegisterLegacyCompat(){
		this.AddTestCase(nameof(Compat_EmptyProviders_SynthesizesDefault), Compat_EmptyProviders_SynthesizesDefault!);
		this.AddTestCase(nameof(Compat_NoBaseUrlAtAll_ReturnsNothing), Compat_NoBaseUrlAtAll_ReturnsNothing!);
		this.AddTestCase(nameof(Compat_OldModelsKey_StillParses), Compat_OldModelsKey_StillParses!);
	}

	// 舊配置(全局三鍵)零改動照常工作: 合成 default 供應商, 模型可用、引用可解析。
	public partial async Task<nil> Compat_EmptyProviders_SynthesizesDefault(obj? O){
		var T = Assert.IsTrue;
		var Ctx = new ModelCatalogCtx{
			ProvidersObj = null,
			FallbackBaseUrl = "https://api.deepseek.com",
			FallbackApiKey = "sk-old",
			FallbackModelsList = Client.SettingsTestKit.JsonToList("""[{"id":"deepseek-chat","name":"對話"}]"""),
			GlobalContextWindow = 200_000,
		};
		var All = ModelCatalog.Flatten(Ctx);
		T(All.Count == 1 && All[0].Id == "deepseek-chat", $"兼容層應攤出舊清單，實際 {All.Count} 項");
		T(All[0].Provider == "default", "兼容條目的供應商應是 default");
		var Hit = ModelCatalog.Resolve(Ctx, "deepseek-chat");
		T(Hit is not null && Hit.BaseUrl == "https://api.deepseek.com" && Hit.ApiKey == "sk-old", "兼容解析應用舊全局鍵");
		T(Hit!.ContextWindow == 200_000, "兼容條目無窗口聲明時用全局鍵");
		return NIL;
	}

	// 甚麼都沒配: 攤平與解析都落空(不拋), 應用照常起。
	public partial async Task<nil> Compat_NoBaseUrlAtAll_ReturnsNothing(obj? O){
		var T = Assert.IsTrue;
		var Ctx = new ModelCatalogCtx{ ProvidersObj = null, FallbackBaseUrl = "" };
		T(ModelCatalog.Flatten(Ctx).Count == 0, "無任何供應商時攤平應爲空");
		T(ModelCatalog.Resolve(Ctx, "any") is null, "無任何供應商時解析應回 null");
		return NIL;
	}

	// 舊 Models 鍵的容錯行爲保持: 壞項跳過、好項照收(與 TestModelsCfg 既有用例互補)。
	// 字符串版 Parse 保留給舊配置/測試; 對象版的壞項跳過由 ParseList 覆蓋同一語義。
	public partial async Task<nil> Compat_OldModelsKey_StillParses(obj? O){
		var T = Assert.IsTrue;
		var Ctx = new ModelCatalogCtx{
			ProvidersObj = null,
			FallbackBaseUrl = "https://x",
			FallbackModelsList = Client.SettingsTestKit.JsonToList("""[{"id":"ok"},{"name":"無id"}]"""),
		};
		var All = ModelCatalog.Flatten(Ctx);
		T(All.Count == 1 && All[0].Id == "ok", "壞模型項應被跳過、好項照收");
		return NIL;
	}

	// 兼容層的思考默認是 true(lead 仲裁): 舊配置一直有思考回放, 兼容層不得砍既有功能。
	// 對照: 新供應商新條目的欠聲明默認仍是 false(見 Providers_Capability_Defaults)。
	public partial async Task<nil> Compat_ThinkingDefaultsTrue_LegacyBehaviorKept(obj? O){
		var T = Assert.IsTrue;
		var Ctx = new ModelCatalogCtx{
			ProvidersObj = null,
			FallbackBaseUrl = "https://api.deepseek.com",
			FallbackModelsList = Client.SettingsTestKit.JsonToList("""[{"id":"deepseek-chat"}]"""),
		};
		var All = ModelCatalog.Flatten(Ctx);
		T(All.Count == 1 && All[0].SupportsThinking, "兼容層條目的思考能力應默認 true");
		T(All[0].SupportsTools && !All[0].SupportsImages, "工具/圖片維持全局默認(真/假)");
		return NIL;
	}
}
