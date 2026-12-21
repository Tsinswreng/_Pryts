namespace Pryts.Test.Client;

using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Agent.Tools;
using Pryts.Ui.Views.Settings;
using Tsinswreng.CsCfg;
using Tsinswreng.CsTreeTest;

// 實現文件：設定頁（VmSettings）與子智能體模型選擇配置的用例。
public partial class TestModelsCfg {
	const str TwoProviders = """
		{
		  "deepseek": {
		    "baseUrl": "https://api.deepseek.com",
		    "models": [ { "id": "chat", "name": "Chat" } ]
		  },
		  "local": {
		    "baseUrl": "http://127.0.0.1:8000",
		    "models": [ { "id": "qwen" } ]
		  }
		}
		""";

	public partial void RegisterSettings() {
		this.AddTestCase(nameof(Settings_Load_SubagentModels_IncludesUnavailable), Settings_Load_SubagentModels_IncludesUnavailable!);
		this.AddTestCase(nameof(Settings_Save_SubagentModels_RoundTrip), Settings_Save_SubagentModels_RoundTrip!);
		this.AddTestCase(nameof(Settings_Save_ToggleOff_KeepsAllowedList), Settings_Save_ToggleOff_KeepsAllowedList!);
		this.AddTestCase(nameof(Settings_Save_EnabledWithoutSelection_Rejected), Settings_Save_EnabledWithoutSelection_Rejected!);
		this.AddTestCase(nameof(Settings_Save_MultipleErrors_Accumulated), Settings_Save_MultipleErrors_Accumulated!);
		this.AddTestCase(nameof(Settings_Save_NumericWarnings_Accumulated), Settings_Save_NumericWarnings_Accumulated!);
		this.AddTestCase(nameof(Settings_Save_DuplicateProvider_Rejected), Settings_Save_DuplicateProvider_Rejected!);
		this.AddTestCase(nameof(Settings_Load_PartialProviders_ShowsPartial), Settings_Load_PartialProviders_ShowsPartial!);
		this.AddTestCase(nameof(Settings_Load_InvalidProviders_ShowsError), Settings_Load_InvalidProviders_ShowsError!);
		this.AddTestCase(nameof(Settings_Refresh_LoadingState_PreservesDraft), Settings_Refresh_LoadingState_PreservesDraft!);
		this.AddTestCase(nameof(ProbeProviders_ClassifiesShapes), ProbeProviders_ClassifiesShapes!);
		this.AddTestCase(nameof(Settings_ProviderDraft_IsolatedValidatedApplied), Settings_ProviderDraft_IsolatedValidatedApplied!);
		this.AddTestCase(nameof(Settings_ApiKey_WriteOnly_NoPlaintextInConfig), Settings_ApiKey_WriteOnly_NoPlaintextInConfig!);
		this.AddTestCase(nameof(Settings_DefaultRefs_PickerValidation), Settings_DefaultRefs_PickerValidation!);
		this.AddTestCase(nameof(Settings_ModelEdit_RenameDeleteAndConfirm), Settings_ModelEdit_RenameDeleteAndConfirm!);
		this.AddTestCase(nameof(Settings_LegacyApiKey_MigratesAndRemovesPlaintext), Settings_LegacyApiKey_MigratesAndRemovesPlaintext!);
		this.AddTestCase(nameof(Settings_KeyWithoutStore_DegradesWithFieldError), Settings_KeyWithoutStore_DegradesWithFieldError!);
		this.AddTestCase(nameof(ModelCatalog_ApiKeyEnv_ResolvesThroughResolver), ModelCatalog_ApiKeyEnv_ResolvesThroughResolver!);
	}

	[Doc("在臨時儲存區上 Setup 配置門面並預置鍵值。")]
	static void SetupCfg(TempDir Tmp, IList<(str Key, str Value)> Seed) {
		var Base = new TmpBaseDir { Dir = Tmp.Path };
		AppCfg.Inst.Setup(Base, null);
		foreach (var (Key, Value) in Seed) {
			switch (Key) {
				case nameof(KeysAppCfg.Providers):
					// Providers 是 KeyNode<obj?>: 種子字符串(JSON)先轉值模型。
					// 轉不出字典但本身是合法 JSON 標量(如 "\"x\"") → 保留原值,
					// 落鍵後形狀不是物件字典, 對象版探測會報 Invalid(壞配置的等價形態)。
					AppCfg.Inst.SetNoSave(
						KeysAppCfg.Providers
						,SettingsTestKit.JsonToDict(Value) ?? SettingsTestKit.JsonToScalar(Value) ?? (obj?)Value
					);
					break;
				case nameof(KeysAppCfg.SubagentModelSelectionEnabled):
					AppCfg.Inst.SetNoSave(KeysAppCfg.SubagentModelSelectionEnabled, Value == "true");
					break;
				case nameof(KeysAppCfg.SubagentAllowedModels):
					AppCfg.Inst.SetNoSave(KeysAppCfg.SubagentAllowedModels, Value);
					break;
				case nameof(KeysAppCfg.ApiBaseUrl):
					AppCfg.Inst.SetNoSave(KeysAppCfg.ApiBaseUrl, Value);
					break;
				default:
					throw new ArgumentException($"不支援的種子鍵：{Key}");
			}
		}
	}

	static VmSettings MkSettings(TempDir Tmp, params (str Key, str Value)[] Seed) {
		SetupCfg(Tmp, Seed);
		return VmSettings.Mk(AppCfg.Inst);
	}

	static bool HasRoute(IEnumerable<SubagentModelRoute> Routes, str Provider, str Model) {
		return Routes.Any(One => One.Provider == Provider && One.Model == Model);
	}

	public partial async Task<nil> Settings_Load_SubagentModels_IncludesUnavailable(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "true")
			,(nameof(KeysAppCfg.SubagentAllowedModels), """[{"provider":"deepseek","model":"chat"},{"provider":"ghost","model":"old"}]""")
		);

		T(Vm.SubagentModelSelectionEnabled, "開關應載入為 true");
		T(Vm.SubagentModelCandidates.Count == 3, $"應有 2 個可用＋1 個不可用候選，實際 {Vm.SubagentModelCandidates.Count}");
		var Chat = Vm.SubagentModelCandidates.First(One => One.Provider == "deepseek" && One.Model == "chat");
		T(Chat.IsAvailable && Chat.Selected, "已保存且可用的路由應勾選");
		var Qwen = Vm.SubagentModelCandidates.First(One => One.Provider == "local" && One.Model == "qwen");
		T(Qwen.IsAvailable && !Qwen.Selected, "可用但未保存的路由應未勾選");
		var Ghost = Vm.SubagentModelCandidates.First(One => One.Provider == "ghost" && One.Model == "old");
		T(!Ghost.IsAvailable, "已保存但目錄找不到的路由應標為不可用");
		T(Ghost.Selected && Ghost.AvailabilityText.Contains("不可用"), "不可用路由仍勾選並帶提示");
		T(!Vm.HasSubagentCatalogError && !Vm.HasSubagentCatalogNotice, $"正常目錄不該有錯誤或提示：{Vm.SubagentCatalogError}／{Vm.SubagentCatalogNotice}");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_SubagentModels_RoundTrip(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "true")
			,(nameof(KeysAppCfg.SubagentAllowedModels), """[{"provider":"deepseek","model":"chat"},{"provider":"ghost","model":"old"}]""")
		);

		// 取消勾選不可用路由後保存：配置只剩可用路由，開關保持開啟。
		var Ghost = Vm.SubagentModelCandidates.First(One => One.Provider == "ghost" && One.Model == "old");
		Ghost.Selected = false;
		await Vm.SaveAsync(CancellationToken.None);

		T(Vm.StatusText == "已保存", $"保存應成功，實際：{Vm.StatusText}");
		T(AppCfg.Inst.Get(KeysAppCfg.SubagentModelSelectionEnabled), "開關應保存為 true");
		var Saved = SubagentModelPolicyJson.ParseRoutes(AppCfg.Inst.Get(KeysAppCfg.SubagentAllowedModels));
		T(Saved.Count == 1 && HasRoute(Saved, "deepseek", "chat"), $"應只保存勾選的可用路由，實際 {Saved.Count} 條");
		T(!HasRoute(Saved, "ghost", "old"), "取消勾選的不可用路由不該保存");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_ToggleOff_KeepsAllowedList(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "true")
			,(nameof(KeysAppCfg.SubagentAllowedModels), """[{"provider":"deepseek","model":"chat"}]""")
		);

		Vm.SubagentModelSelectionEnabled = false;
		await Vm.SaveAsync(CancellationToken.None);

		T(Vm.StatusText == "已保存", $"關閉開關保存應成功，實際：{Vm.StatusText}");
		T(!AppCfg.Inst.Get(KeysAppCfg.SubagentModelSelectionEnabled), "開關應保存為 false");
		var Saved = SubagentModelPolicyJson.ParseRoutes(AppCfg.Inst.Get(KeysAppCfg.SubagentAllowedModels));
		T(Saved.Count == 1 && HasRoute(Saved, "deepseek", "chat"), "關閉開關不該清空已保存的允許清單");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_EnabledWithoutSelection_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "false")
			,(nameof(KeysAppCfg.SubagentAllowedModels), "[]")
		);

		Vm.SubagentModelSelectionEnabled = true;
		await Vm.SaveAsync(CancellationToken.None);

		T(Vm.StatusText.Contains("未保存"), $"應為未保存，實際：{Vm.StatusText}");
		T(Vm.StatusText.Contains("至少選擇"), $"應提示至少選一個模型，實際：{Vm.StatusText}");
		T(!AppCfg.Inst.Get(KeysAppCfg.SubagentModelSelectionEnabled), "被拒絕時開關不該寫入 true");
		T(AppCfg.Inst.Get(KeysAppCfg.SubagentAllowedModels) == "[]", "被拒絕時允許清單不該被改寫");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_MultipleErrors_Accumulated(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "false")
			,(nameof(KeysAppCfg.SubagentAllowedModels), "[]")
		);

		// 同時製造：重複供應商名、開啟開關但未選任何模型。
		var OriginalName = Vm.Providers[0].Name;
		Vm.Providers.Add(new VmProviderEdit { Name = OriginalName, BaseUrl = "https://x" });
		Vm.SubagentModelSelectionEnabled = true;
		await Vm.SaveAsync(CancellationToken.None);

		T(!Vm.StatusText.Contains("已保存"), $"有錯誤時不得出現已保存，實際：{Vm.StatusText}");
		T(Vm.StatusText.Contains("供應商名稱重複"), $"應指出重複名，實際：{Vm.StatusText}");
		T(Vm.StatusText.Contains("至少選擇"), $"應同時保留模型選擇錯誤，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_NumericWarnings_Accumulated(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
		);

		var OldWindow = AppCfg.Inst.Get(KeysAppCfg.ContextWindow);
		var OldParallel = AppCfg.Inst.Get(KeysAppCfg.MaxToolParallel);
		Vm.ContextWindowText = "abc";
		Vm.MaxToolParallelText = "xyz";
		Vm.Model = "deepseek/chat";
		await Vm.SaveAsync(CancellationToken.None);

		T(Vm.StatusText.Contains("已保存，但："), $"應進部分保存摘要，實際：{Vm.StatusText}");
		T(Vm.StatusText.Contains("上下文窗口不是正整數"), $"應保留上下文窗口警告，實際：{Vm.StatusText}");
		T(Vm.StatusText.Contains("工具並行上限不是整數"), $"應保留工具並行警告，實際：{Vm.StatusText}");
		T(AppCfg.Inst.Get(KeysAppCfg.ContextWindow) == OldWindow, "不合法的窗口不該寫入");
		T(AppCfg.Inst.Get(KeysAppCfg.MaxToolParallel) == OldParallel, "不合法的並行上限不該寫入");
		T(AppCfg.Inst.Get(KeysAppCfg.Model) == "deepseek/chat", "其他合法欄位仍應保存");
		return NIL;
	}

	public partial async Task<nil> Settings_Save_DuplicateProvider_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), """{"deepseek":{"baseUrl":"https://api.deepseek.com","models":[{"id":"chat"}]}}""")
		);

		var Before = AppCfg.Inst.Get(KeysAppCfg.Providers);
		var Dup = new VmProviderEdit {
			Name = " deepseek ",
			BaseUrl = "https://other",
		};
		Dup.Models.Add(new VmModelEdit { Id = "m2" });
		Vm.Providers.Add(Dup);
		await Vm.SaveAsync(CancellationToken.None);

		T(Vm.StatusText.Contains("未保存") && Vm.StatusText.Contains("deepseek"), $"應拒絕並指出衝突名，實際：{Vm.StatusText}");
		T(AppCfg.Inst.Get(KeysAppCfg.Providers) == Before, "重複名被拒時不該改寫 Providers");
		return NIL;
	}

	public partial async Task<nil> Settings_Load_PartialProviders_ShowsPartial(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), """
				{
				  "good": { "baseUrl": "https://x", "models": [ { "id": "m" } ] },
				  "bad": { "models": [ { "id": "n" } ] }
				}
				""")
		);

		T(Vm.HasSubagentCatalogNotice, "部分供應商被跳過時應有提示");
		T(Vm.SubagentCatalogNotice.Contains("部分供應商"), $"應說明部分不可用，實際：{Vm.SubagentCatalogNotice}");
		T(Vm.SubagentModelCandidates.Count == 1 && Vm.SubagentModelCandidates[0].Provider == "good", "只該列出可用供應商的模型");
		return NIL;
	}

	public partial async Task<nil> Settings_Load_InvalidProviders_ShowsError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		// 值模型下「壞 JSON」在讀者層已不可能; 「配了值但形狀不是物件」是它的等價壞配置。
		// 種子 "not-an-object" 經 SetupCfg 落成字符串標量 → 對象版探測應報 Invalid。
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), "\"not-an-object\"")
		);

		T(Vm.HasSubagentCatalogError, "壞掉的 Providers 應顯示載入失敗");
		T(Vm.SubagentCatalogError.Contains("無法解析"), $"錯誤文字應說明無法解析，實際：{Vm.SubagentCatalogError}");
		T(!Vm.HasSubagentCatalogNotice, "錯誤時不該再顯示一般提示");
		return NIL;
	}

	public partial async Task<nil> Settings_Refresh_LoadingState_PreservesDraft(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Vm = MkSettings(
			Tmp
			,(nameof(KeysAppCfg.Providers), TwoProviders)
			,(nameof(KeysAppCfg.SubagentModelSelectionEnabled), "true")
			,(nameof(KeysAppCfg.SubagentAllowedModels), """[{"provider":"deepseek","model":"chat"}]""")
		);

		var Refresh = Vm.RefreshSubagentModelCatalogAsync(default);
		T(Vm.IsSubagentCatalogLoading, "重試一開始應進入載入中狀態");
		await Refresh;
		T(!Vm.IsSubagentCatalogLoading, "完成後應離開載入中狀態");
		var Chat = Vm.SubagentModelCandidates.First(One => One.Provider == "deepseek" && One.Model == "chat");
		T(Chat.Selected, "重試應保留草稿勾選");
		return NIL;
	}

	public partial async Task<nil> ProbeProviders_ClassifiesShapes(obj? O) {
		var T = Assert.IsTrue;
		T(ModelCatalog.ProbeProviders("").Status == EProvidersProbeStatus.Empty, "空串應為 Empty");
		T(ModelCatalog.ProbeProviders("{}").Status == EProvidersProbeStatus.Empty, "空物件應為 Empty");
		T(ModelCatalog.ProbeProviders("[{").Status == EProvidersProbeStatus.Invalid, "壞 JSON 應為 Invalid");
		var Partial = ModelCatalog.ProbeProviders("""{"a":{"baseUrl":"https://x"},"b":{"models":[]}}""");
		T(Partial.Status == EProvidersProbeStatus.Ok, "物件應為 Ok");
		T(Partial.Declared == 2 && Partial.Loaded == 1, $"應回報 2 宣告／1 可用，實際 {Partial.Declared}/{Partial.Loaded}");
		return NIL;
	}
}
