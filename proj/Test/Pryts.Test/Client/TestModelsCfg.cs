namespace Pryts.Test.Client;

using Tsinswreng.CsTreeTest;

[Doc("""
模型清單(`KeysAppCfg.Models`)的解析用例。

*容錯是重點*: 清單是使用者手寫的 JSON; 壞掉時只該「列不出模型」, 不該讓應用起不來。
""")]
public partial class TestModelsCfg : Tester{
	public override void Init(){
		// 設定頁測試會改全域 AppCfg.Inst；整個測試類不可並行，免得互相污染。
		TestNode.NonParallelizable = true;
		this.AddTestCase(nameof(Models_Empty_NoEntries), Models_Empty_NoEntries!);
		this.AddTestCase(nameof(Models_ParsesEntries), Models_ParsesEntries!);
		this.AddTestCase(nameof(Models_BrokenJson_Empty), Models_BrokenJson_Empty!);
		this.AddTestCase(nameof(Models_MissingId_Skipped), Models_MissingId_Skipped!);
		this.AddTestCase(nameof(Models_NotArray_Empty), Models_NotArray_Empty!);
		RegisterSettings();
	}

	[Doc("空字串與 `[]` 都表示未配置。")]
	public partial Task<nil> Models_Empty_NoEntries(obj? O);

	[Doc("正常清單要解析出 id 與顯示名稱。")]
	public partial Task<nil> Models_ParsesEntries(obj? O);

	[Doc("壞 JSON 回空清單, 不拋例外。")]
	public partial Task<nil> Models_BrokenJson_Empty(obj? O);

	[Doc("缺 id 的項目要跳過; 非物件項目也要跳過。")]
	public partial Task<nil> Models_MissingId_Skipped(obj? O);

	[Doc("根不是陣列時回空清單。")]
	public partial Task<nil> Models_NotArray_Empty(obj? O);

	[Doc("供應商草稿隔離、逐欄驗證與套用改名同步默認引用。")]
	public partial Task<nil> Settings_ProviderDraft_IsolatedValidatedApplied(obj? O);

	[Doc("API 金鑰只寫不讀：秘密進 Data/credentials.json，App.Rw.jsonc 只寫 apiKeyEnv，不含明文。")]
	public partial Task<nil> Settings_ApiKey_WriteOnly_NoPlaintextInConfig(obj? O);

	[Doc("默認供應商／模型只能指向實際已套用清單；非法引用保存被拒且欄位有錯誤。")]
	public partial Task<nil> Settings_DefaultRefs_PickerValidation(obj? O);

	[Doc("模型改名／刪除同步默認引用，刪除模型需確認。")]
	public partial Task<nil> Settings_ModelEdit_RenameDeleteAndConfirm(obj? O);


	[Doc("舊配置明文 apiKey 遷移到憑證儲存，保存後只寫 apiKeyEnv 且無明文。")]
	public partial Task<nil> Settings_LegacyApiKey_MigratesAndRemovesPlaintext(obj? O);

	[Doc("無憑證儲存（Browser 等入口）時仍可操作供應商，但金鑰欄位明確報無法保存。")]
	public partial Task<nil> Settings_KeyWithoutStore_DegradesWithFieldError(obj? O);

	[Doc("apiKeyEnv 引用經 CredentialResolver 解析；舊明文 apiKey 兼容路徑不受影響。")]
	public partial Task<nil> ModelCatalog_ApiKeyEnv_ResolvesThroughResolver(obj? O);

}
