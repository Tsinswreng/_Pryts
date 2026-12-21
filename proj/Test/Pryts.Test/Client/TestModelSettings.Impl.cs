namespace Pryts.Test.Client;

using System.Text.Json;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Agent.Tools;
using Pryts.Ui.Views.Settings;
using Tsinswreng.CsCfg;
using Tsinswreng.CsTreeTest;

// 模型設定頁的草稿、默認引用與金鑰只寫不讀用例。
public partial class TestModelsCfg {

	public partial async Task<nil> Settings_ProviderDraft_IsolatedValidatedApplied(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), TwoProviders)]);
		var Store = new FileCredentialStore(new TmpBaseDir { Dir = Tmp.Path });
		var Vm = VmSettings.Mk(AppCfg.Inst, Store);

		var DeepSeek = Vm.Providers.First(P => P.Name == "deepseek");
		var Local = Vm.Providers.First(P => P.Name == "local");
		var LocalBefore = Local.Name;

		Vm.BeginEditProvider(DeepSeek);
		T(Vm.EditingProvider is not null, "應開啟一張編輯草稿");
		T(Vm.DisplayProviders.Count == 2, "清單仍應有兩個供應商列");
		var Draft = Vm.EditingProvider!;

		// 草稿修改不應污染已套用資料與其他 provider。
		Draft.Name = "deepseek-edit";
		Draft.BaseUrl = "not-a-url";
		Draft.Models[0].Id = "chat-edit";
		T(Vm.Providers.Any(P => P.Name == "deepseek"), "未套用草稿不應改名 Providers");
		T(ReferenceEquals(Local, Vm.Providers.First(P => P.Name == "local")) && Local.Name == LocalBefore, "其他 provider 不受影響");
		T(Vm.ApplyProviderEdit() == false, "無效 BaseUrl 的草稿不可套用");
		T(Draft.HasBaseUrlError && !DefaultProviderErrorIsSet(Vm), "錯誤應標在 BaseUrl 欄位");
		T(Vm.Providers.Any(P => P.Name == "deepseek"), "非法草稿不應提交");

		// 一次只開一張卡。
		Vm.BeginEditProvider(Local);
		T(ReferenceEquals(Vm.EditingProvider, Draft), "已有草稿時不得開第二張編輯卡");

		Draft.BaseUrl = "https://api.deepseek.com";
		T(Vm.ApplyProviderEdit(), "修正後應可套用");
		T(Vm.HasEditingProvider == false, "套用後編輯卡收起");
		T(Vm.Providers.Any(P => P.Name == "deepseek-edit"), "改名應寫進已套用清單");
		T(Vm.DefaultProvider == "deepseek-edit", "改名應同步默認供應商");
		T(Vm.Model == "deepseek-edit/chat-edit", "模型改名應同步默認模型引用");

		// 重複名稱不可套用。
		Vm.BeginEditProvider(Vm.Providers.First(P => P.Name == "local"));
		var DupDraft = Vm.EditingProvider!;
		DupDraft.Name = "deepseek-edit";
		T(!Vm.ApplyProviderEdit(), "重複供應商名不可套用");
		T(DupDraft.HasNameError, "重名錯誤應標在名稱欄位");
		Vm.ConfirmNo();
		Vm.RequestCancelProviderEdit();
		if (Vm.IsConfirmVisible) {
			Vm.ConfirmYes();
		}
		return NIL;
	}

	static bool DefaultProviderErrorIsSet(VmSettings Vm) {
		return !str.IsNullOrEmpty(Vm.DefaultProviderError) || !str.IsNullOrEmpty(Vm.ModelError);
	}

	public partial async Task<nil> Settings_ApiKey_WriteOnly_NoPlaintextInConfig(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), TwoProviders)]);
		var Store = new FileCredentialStore(new TmpBaseDir { Dir = Tmp.Path });
		var Vm = VmSettings.Mk(AppCfg.Inst, Store);

		T(!Vm.Providers[0].HasStoredKey, "新載入的無金鑰供應商應為未設定");
		Vm.BeginEditProvider(Vm.Providers[0]);
		var Draft = Vm.EditingProvider!;
		T(Draft.NewApiKey == "", "編輯草稿的金鑰輸入必須為空（不回顯已存秘密）");
		Draft.NewApiKey = "sk-secret-test-123";
		T(Vm.ApplyProviderEdit(), $"有效金鑰草稿應可套用；status={Vm.StatusText} name={Draft.NameError} url={Draft.BaseUrlError} models={Draft.ModelsError} key={Draft.KeyError} dkey={Draft.DefaultContextWindowError}");
		T(Store.Has("DEEPSEEK_API_KEY"), "套用後秘密應存入本地憑證儲存");
		T(Store.Get("DEEPSEEK_API_KEY") == "sk-secret-test-123", "儲存內容應為輸入的秘密");
		T(Vm.Providers[0].HasStoredKey, "套用後狀態應為已設定");

		// 再次編輯：輸入框必須是空的，且不顯示秘密。
		Vm.BeginEditProvider(Vm.Providers[0]);
		var Again = Vm.EditingProvider!;
		T(Again.NewApiKey == "", "重新開啟編輯不可把金鑰讀回輸入框");
		T(Vm.Providers[0].CredentialRef == "DEEPSEEK_API_KEY", "profile 只記引用名");
		T(Again.KeyStatusText.Contains("已設定"), "狀態文字應顯示已設定");
		Vm.CancelProviderEdit();

		await Vm.SaveAsync(CancellationToken.None);
		var ConfigPath = AppCfg.Inst.RwCfgPath;
		T(File.Exists(ConfigPath), $"保存後應有日常配置檔：{ConfigPath}");
		var Raw = File.ReadAllText(ConfigPath);
		T(!Raw.Contains("sk-secret-test-123"), "App.Rw.json 不可出現明文 apiKey");
		T(Raw.Contains("apiKeyEnv") && Raw.Contains("DEEPSEEK_API_KEY"), "配置應只記 apiKeyEnv 引用");
		T(!Raw.Contains("\"apiKey\""), "新寫的配置不再含明文 apiKey 欄位");

		// 清除金鑰：確認狀態回到未設定、引用與秘密都移除。
		Vm.BeginEditProvider(Vm.Providers[0]);
		Vm.EditingProvider!.ClearCredential = true;
		T(Vm.ApplyProviderEdit(), "清除金鑰應可套用");
		T(!Store.Has("DEEPSEEK_API_KEY"), "清除後憑證儲存不應再有秘密");
		T(!Vm.Providers[0].HasStoredKey, "清除後狀態應為未設定");
		await Vm.SaveAsync(CancellationToken.None);
		var Raw2 = File.ReadAllText(ConfigPath);
		T(!Raw2.Contains("DEEPSEEK_API_KEY"), "清除後配置不應再留 apiKeyEnv 引用");
		T(!Raw2.Contains("sk-secret-test-123"), "清除後配置仍不可有明文");
		return NIL;
	}

	public partial async Task<nil> Settings_DefaultRefs_PickerValidation(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), TwoProviders)]);
		var Vm = VmSettings.Mk(AppCfg.Inst, new FileCredentialStore(new TmpBaseDir { Dir = Tmp.Path }));

		T(Vm.DefaultProviderOptions.SequenceEqual(["deepseek", "local"]), "默認供應商選項應來自實際清單");
		T(Vm.ModelOptions.SequenceEqual(["deepseek/chat", "local/qwen"]), "默認模型選項應來自實際模型清單");
		T(Vm.DefaultProvider == "deepseek" && Vm.Model == "deepseek/chat", "未配置時應選清單中的有效預設值");

		AppCfg.Inst.TryGet(KeysAppCfg.Providers, out var Before, out _);
		Vm.DefaultProvider = "not-exist";
		Vm.Model = "deepseek/missing";
		await Vm.SaveAsync(CancellationToken.None);
		T(Vm.HasDefaultProviderError && Vm.DefaultProviderError.Contains("默認供應商"), $"默認供應商錯誤應標在欄位，實際：{Vm.DefaultProviderError}");
		T(Vm.HasModelError && Vm.ModelError.Contains("默認模型"), $"默認模型錯誤應標在欄位，實際：{Vm.ModelError}");
		T(Vm.StatusText.StartsWith("未保存"), $"非法引用不可保存，實際：{Vm.StatusText}");
		T(AppCfg.Inst.TryGet(KeysAppCfg.Providers, out var After, out _) && After == Before, "非法引用不可改寫 Providers");
		return NIL;
	}

	public partial async Task<nil> Settings_ModelEdit_RenameDeleteAndConfirm(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), TwoProviders)]);
		var Vm = VmSettings.Mk(AppCfg.Inst, new FileCredentialStore(new TmpBaseDir { Dir = Tmp.Path }));

		T(Vm.Model == "deepseek/chat", "預設模型應為 deepseek/chat");
		Vm.BeginEditProvider(Vm.Providers[0]);
		var Draft = Vm.EditingProvider!;
		Draft.Models[0].Id = "chat-v2";
		T(Vm.ApplyProviderEdit(), "模型改名應可套用");
		T(Vm.Model == "deepseek/chat-v2", $"模型改名應更新預設模型引用，實際：{Vm.Model}");

		Vm.BeginEditProvider(Vm.Providers[0]);
		var Draft2 = Vm.EditingProvider!;
		var Target = Draft2.Models[0];
		Vm.RequestRemoveDraftModel(Draft2, Target);
		T(Vm.IsConfirmVisible, "刪除模型應先顯示確認");
		Vm.ConfirmNo();
		T(Draft2.Models.Contains(Target), "取消確認後模型仍在草稿");
		Vm.RequestRemoveDraftModel(Draft2, Target);
		Vm.ConfirmYes();
		T(!Draft2.Models.Contains(Target), "確認後模型才從草稿移除");
		T(!Vm.ApplyProviderEdit(), "供應商沒有模型時不可套用");
		T(Draft2.HasModelsError, "模型清單錯誤應標在該區");
		Draft2.Models.Add(new VmModelEdit { Id = "chat-v3" });
		T(Vm.ApplyProviderEdit(), "補回模型後可套用");
		T(Vm.Model == "deepseek/chat-v3", $"引用已刪模型後應回退到現有模型，實際：{Vm.Model}");
		return NIL;
	}

	public partial async Task<nil> Settings_LegacyApiKey_MigratesAndRemovesPlaintext(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), """
			{"legacy":{"baseUrl":"https://legacy.example","apiKey":"sk-old-plain","models":[{"id":"m1"}]}}
			""")]);
		var Store = new FileCredentialStore(new TmpBaseDir { Dir = Tmp.Path });
		var Vm = VmSettings.Mk(AppCfg.Inst, Store);
		T(Vm.Providers.Count == 1 && Vm.Providers[0].Name == "legacy", "舊配置應可載入");
		T(str.IsNullOrEmpty(Vm.Providers[0].ApiKey), "舊明文不應留在 UI 檢視模型");
		T(Vm.Providers[0].HasStoredKey && Vm.Providers[0].CredentialRef == "LEGACY_API_KEY", "舊明文應遷移到引用名稱");
		T(Store.Get("LEGACY_API_KEY") == "sk-old-plain", "秘密應存進 Data 憑證儲存");
		T(Vm.Providers[0].ApiKey == "", "UI 不應持有已遷移的明文");

		// 開啟編輯也不可回顯；不輸入任何東西直接套用，仍保持已設定。
		Vm.BeginEditProvider(Vm.Providers[0]);
		var Draft = Vm.EditingProvider!;
		T(str.IsNullOrEmpty(Draft.NewApiKey), "遷移後編輯輸入框必須為空");
		T(Vm.ApplyProviderEdit(), "未改金鑰的草稿應可套用");
		T(Store.Has("LEGACY_API_KEY") && Vm.Providers[0].HasStoredKey, "留空＝不改，秘密仍在");

		await Vm.SaveAsync(CancellationToken.None);
		var Raw = File.ReadAllText(AppCfg.Inst.RwCfgPath);
		T(!Raw.Contains("sk-old-plain"), "保存後日常配置不得再有明文");
		// 日常配置是 jsonr: 長字串會寫成 R"詞(…)詞" 原生字串, 先轉回 JSON 再用 JsonDocument 讀。
		using var JsonStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(Raw));
		using var OutStream = new MemoryStream();
		Tsinswreng.CsJsonr.Jsonr.Inst.ToJson(JsonStream, OutStream);
		using var Doc = JsonDocument.Parse(OutStream.ToArray());
		var Legacy = Doc.RootElement.GetProperty("Providers").GetProperty("legacy");
		T(!Legacy.TryGetProperty("apiKey", out _), "保存後不再寫明文 apiKey 欄位");
		T(Legacy.GetProperty("apiKeyEnv").GetString() == "LEGACY_API_KEY", "應改寫 apiKeyEnv 引用");
		return NIL;
	}

	public partial async Task<nil> Settings_KeyWithoutStore_DegradesWithFieldError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), TwoProviders)]);
		var Vm = VmSettings.Mk(AppCfg.Inst, null);
		T(Vm.Providers.Count == 2, "無憑證儲存仍可載入供應商清單");
		Vm.BeginEditProvider(Vm.Providers[0]);
		var Draft = Vm.EditingProvider!;
		Draft.NewApiKey = "sk-no-store";
		T(!Vm.ApplyProviderEdit(), "無憑證儲存時不可提交金鑰");
		T(Draft.HasKeyError && Draft.KeyError.Contains("憑證儲存"), $"金鑰欄位應明確標示無儲存，實際：{Draft.KeyError}");
		T(Vm.Providers.Any(P => P.Name == "deepseek"), "非法金鑰草稿不應提交");
		// 有金鑰需求不影響無金鑰的 provider 編輯；取消後清單仍可保存。
		Vm.CancelProviderEdit();
		await Vm.SaveAsync(CancellationToken.None);
		T(!Vm.StatusText.StartsWith("未保存"), $"無金鑰的供應商仍應可保存，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> ModelCatalog_ApiKeyEnv_ResolvesThroughResolver(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		SetupCfg(Tmp, [(nameof(KeysAppCfg.Providers), """
			{"gateway":{"baseUrl":"https://gw.example/","apiKeyEnv":"GATEWAY_API_KEY","models":[{"id":"m1"}]},
			 "legacy":{"baseUrl":"https://legacy.example","apiKey":"sk-legacy","models":[{"id":"m2"}]}}
			""")]);
		var Ctx = ModelCatalog.Load(AppCfg.Inst);
		Ctx.CredentialResolver = Ref => Ref == "GATEWAY_API_KEY" ? "sk-from-store" : null;
		var NewHit = ModelCatalog.Resolve(Ctx, "gateway/m1");
		T(NewHit is not null && NewHit.ApiKey == "sk-from-store", "apiKeyEnv 應由 CredentialResolver 解析");
		T(NewHit!.BaseUrl == "https://gw.example", "BaseUrl 仍應去結尾斜線");
		var LegacyHit = ModelCatalog.Resolve(Ctx, "legacy/m2");
		T(LegacyHit is not null && LegacyHit.ApiKey == "sk-legacy", "舊 apiKey 兼容路徑不應被破壞");
		// 沒有 resolver／秘密不存在時，不應把引用名本身當金鑰。
		Ctx.CredentialResolver = _ => null;
		var Missing = ModelCatalog.Resolve(Ctx, "gateway/m1");
		T(Missing is not null && Missing.ApiKey == "", "解析不到秘密時 ApiKey 應為空而非引用名");
		return NIL;
	}

}
