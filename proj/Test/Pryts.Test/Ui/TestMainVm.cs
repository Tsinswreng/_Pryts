namespace Pryts.Test.Ui;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測主窗體與會話清單的 ViewModel，且只有聲明；實現見 `TestMainVm.Impl.cs`。
""")]
public partial class TestUi {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterMainVm();

	[Doc("載入會話清單要填入集合、選中第一個，並發出通知。")]
	public partial Task<nil> MainVm_Load_PopulatesAndSelectsFirst(obj? O);

	[Doc("新建會話要建立、重讀清單並選中新建的那一個。")]
	public partial Task<nil> MainVm_NewSession_AddsAndSelects(obj? O);

	[Doc("服務未註冊時要顯示「未就緒」而不是崩潰。")]
	public partial Task<nil> MainVm_NotReady_ShowsNotReady(obj? O);

	[Doc("切換權限要翻轉狀態並更新顯示文字。")]
	public partial Task<nil> MainVm_TogglePerm_UpdatesText(obj? O);

	[Doc("程式化選中會話不該觸發開啟回呼；使用者選中才觸發。")]
	public partial Task<nil> SessionList_SelectSilently_DoesNotOpen(obj? O);

	[Doc("對話區切到新會話時，主窗體要同步選中項且不重複開對話區。")]
	public partial Task<nil> MainVm_OnSessionSwitched_UpdatesSelection(obj? O);

	[Doc("清單按 id 選中；找不到時要要求重新載入。")]
	public partial Task<nil> SessionList_SelectById_ReloadsWhenMissing(obj? O);

	[Doc("刪除當前會話要二次確認、移除並通知主窗體。")]
	public partial Task<nil> SessionList_Delete_CurrentNotifies(obj? O);

	[Doc("刪除非當前會話只要重讀清單。")]
	public partial Task<nil> SessionList_Delete_NonCurrentReloads(obj? O);

	[Doc("刪除當前會話後主窗體要選中下一個並切換對話區。")]
	public partial Task<nil> MainVm_DeleteCurrent_SelectsNext(obj? O);

	[Doc("模型下拉顯示 Name，但選中值與送出的模型 id 必須是 Id。")]
	public partial Task<nil> MainVm_ModelNameAndId_UsesId(obj? O);

	[Doc("新建會話只通知一次 SessionActivated，不能先開第一個再開新建的那個。")]
	public partial Task<nil> MainVm_NewSession_ActivatesOnce(obj? O);

	[Doc("沒有默認工作目錄時先彈 PickFolder，並把選中的目錄作為會話 Cwd。")]
	public partial Task<nil> MainVm_NewSession_PickerUsedWhenNoCwd(obj? O);

	[Doc("資料夾選擇器取消時寫狀態列、不創建會話。")]
	public partial Task<nil> MainVm_NewSession_PickerCancel_ShowsStatus(obj? O);

	[Doc("資料夾選擇器不可用時寫狀態列、不創建會話。")]
	public partial Task<nil> MainVm_NewSession_PickerUnsupported_ShowsStatus(obj? O);

	[Doc("新建工作區要註冊工作區，再把第一個會話建在選中目錄。")]
	public partial Task<nil> MainVm_NewWorkspace_RegistersAndCreates(obj? O);

	[Doc("/cwd 通知後要重讀會話中繼資料並保持選中，不重新開啟對話區。")]
	public partial Task<nil> MainVm_OnSessionMetaChanged_UpdatesMeta(obj? O);

	[Doc("刪除工作區只移除註冊，二次確認後通知變更且不動會話清單。")]
	public partial Task<nil> SessionList_DeleteWorkspace_UnregistersKeepsSessions(obj? O);

	[Doc("FeedStat 要即時累加事件並刷新狀態列文字。")]
	public partial Task<nil> MainVm_FeedStat_AccumulatesAndFormats(obj? O);

	[Doc("模型條目以供應商/模型id 完整引用寫回與比對；裸 id 也能收斂回完整引用。")]
	public partial Task<nil> MainVm_SelectedModel_UsesProviderRef(obj? O);

	[Doc("LoadCfg 要用 Providers 目錄與有效 reader，並按完整引用選中模型。")]
	public partial Task<nil> MainVm_LoadCfg_UsesProviderCatalog(obj? O);

}
