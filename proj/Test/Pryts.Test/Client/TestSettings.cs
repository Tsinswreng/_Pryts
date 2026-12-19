namespace Pryts.Test.Client;

using Tsinswreng.CsTreeTest;

// 設定頁（VmSettings）與子智能體模型選擇配置的用例聲明；實作見 TestSettings.Impl.cs。
public partial class TestModelsCfg {
	[Doc("掛上設定頁相關用例。")]
	public partial void RegisterSettings();

	[Doc("載入子智能體模型選擇與允許清單；已保存但目前不可用的路由仍列出且可移除。")]
	public partial Task<nil> Settings_Load_SubagentModels_IncludesUnavailable(obj? O);

	[Doc("保存後允許清單去掉了不可用路由，開關與清單同時落盤。")]
	public partial Task<nil> Settings_Save_SubagentModels_RoundTrip(obj? O);

	[Doc("關閉開關保存時仍保留已選允許清單。")]
	public partial Task<nil> Settings_Save_ToggleOff_KeepsAllowedList(obj? O);

	[Doc("開啟但沒有勾選任何模型時拒絕保存且不寫配置。")]
	public partial Task<nil> Settings_Save_EnabledWithoutSelection_Rejected(obj? O);

	[Doc("多個結構性錯誤一起列在狀態文字裡，不被「已保存」覆蓋。")]
	public partial Task<nil> Settings_Save_MultipleErrors_Accumulated(obj? O);

	[Doc("數值欄位不合法只留警告，警告摘要不被「已保存」覆蓋。")]
	public partial Task<nil> Settings_Save_NumericWarnings_Accumulated(obj? O);

	[Doc("重複供應商名拒絕保存，不寫出重複 JSON 鍵。")]
	public partial Task<nil> Settings_Save_DuplicateProvider_Rejected(obj? O);

	[Doc("部分供應商缺 baseUrl 時顯示部分不可用提示。")]
	public partial Task<nil> Settings_Load_PartialProviders_ShowsPartial(obj? O);

	[Doc("Providers JSON 壞掉時目錄顯示載入失敗錯誤。")]
	public partial Task<nil> Settings_Load_InvalidProviders_ShowsError(obj? O);

	[Doc("重試載入期間進入載入中狀態，完成後恢復並保留草稿勾選。")]
	public partial Task<nil> Settings_Refresh_LoadingState_PreservesDraft(obj? O);

	[Doc("模型配置探測：空、有效、部分跳過、壞 JSON。")]
	public partial Task<nil> ProbeProviders_ClassifiesShapes(obj? O);
}
