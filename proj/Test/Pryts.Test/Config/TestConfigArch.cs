namespace Pryts.Test.Config;

using Tsinswreng.CsTreeTest;

[Doc("""
配置架構域的測試類（config-arch）：工作區服務、工作目錄配置白名單、路徑正規化與 /cwd 通知。

*不碰真實全局配置*: 全部用臨時目錄與假配置讀者；工作區服務用內存或臨時目錄持久化。
*類別名*: TestConfigArch（需在 PrytsTest.cs 註冊）。
""")]
public partial class TestConfigArch : Tester {
	public override void Init() {
		RegisterWorkspace();
		RegisterCfg();
		RegisterCwd();
	}

	[Doc("掛上工作區服務的用例。")]
	public partial void RegisterWorkspace();

	[Doc("掛上工作目錄配置解析與白名單的用例。")]
	public partial void RegisterCfg();

	[Doc("掛上 /cwd、路徑規則與引擎 SetCwd 的用例。")]
	public partial void RegisterCwd();

	[Doc("註冊、查詢、移除工作區並跨實例持久化；移除不刪目錄。")]
	public partial Task<nil> Workspace_RegisterUnregister_Persists(obj? O);

	[Doc("一次性遷移：全新註冊表會 seed 既有且存在的會話 cwd，跳過不存在目錄並落盤。")]
	public partial Task<nil> Workspace_SeedIfFresh_FreshSeedsExisting(obj? O);

	[Doc("一次性遷移：註冊表已存在（即使空檔）不 reseed；空 Cwd 也寫初始化標記。")]
	public partial Task<nil> Workspace_SeedIfFresh_ExistingNoReseed(obj? O);

	[Doc("一次性遷移：刪空後重啟不復活既有 cwd。")]
	public partial Task<nil> Workspace_SeedIfFresh_DeletedNotRevived(obj? O);

	[Doc("一次性遷移：無持久化介質（Browser）用行程內一次性旗標，第二次不再 seed。")]
	public partial Task<nil> Workspace_SeedIfFresh_MemoryOneShot(obj? O);

	[Doc("VmMain 載入會話清單後呼叫一次性遷移：既有會話 cwd 自動成為工作區。")]
	public partial Task<nil> MainVm_Load_SeedsWorkspaceRegistry(obj? O);

	[Doc("工作區路徑正規化與存在驗證；不存在拒絕註冊並拋 ArgumentException。")]
	public partial Task<nil> Workspace_NormalizeAndValidate(obj? O);

	[Doc("工作目錄層白名單：安全鍵禁止覆蓋，允許的運行調鍵可覆蓋。")]
	public partial Task<nil> WsCfgPolicy_Allowlist(obj? O);

	[Doc("解析器把工作目錄層疊在全局之前，安全鍵仍由全局提供；壞 JSON 忽略該層。")]
	public partial Task<nil> SessCfgResolver_FiltersSecurityKeys(obj? O);

	[Doc("兩個不同工作目錄各自解析到自己的覆蓋（並行會話不互相污染，無全局游標）。")]
	public partial Task<nil> SessCfgResolver_IndependentCwds(obj? O);

	[Doc("引擎配置來源按會話 Cwd 解析；無 Cwd 時回全局。")]
	public partial Task<nil> AgentCfgSrc_CurFor_UsesCwd(obj? O);

	[Doc("CwdPath：相對路徑以基準目錄解析、展開 ~、忽略尾分隔符、拒絕不存在目錄。")]
	public partial Task<nil> CwdPath_Normalize_BaseAndTilde(obj? O);

	[Doc("引擎 SetCwd 拒絕不存在目錄、相對路徑以會話 Cwd 為基準並更新 meta。")]
	public partial Task<nil> Agent_SetCwd_ValidatesAndResolves(obj? O);

	[Doc("/cwd 成功：相對路徑切換、登記工作區、觸發 SessionMetaChanged、寫中繼資料。")]
	public partial Task<nil> Slash_Cwd_SwitchesRegistersAndNotifies(obj? O);

	[Doc("/cwd 失敗：不存在目錄報錯、不切換、不登記、不通知。")]
	public partial Task<nil> Slash_Cwd_Missing_DirRejected(obj? O);

	[Doc("所有可寫用戶資料（config/log/session/workspace/spill/attachments）都落在 Data；語言包仍在 GetBaseDir。")]
	public partial Task<nil> DataPaths_UserDataUnderData(obj? O);

	[Doc("VmChat 選模型：寫會話 meta 的完整模型引用（供應商/模型id），不寫全域 Model 鍵；載入清單不寫回 meta。")]
	public partial Task<nil> VmChat_SelectModel_FullRef_NoGlobalWrite(obj? O);

	[Doc("測-2：OpenSessionAsync 等模型清單載入完成才返回，且狀態已切到目標會話；同步 OpenSession 仍立即切成。")]
	public partial Task<nil> VmChat_OpenSessionAsync_AwaitsModels(obj? O);

	[Doc("ChatEvProjector：ToolCall 後收到 ToolResult 應轉 Ok／Failed，不能停 Running。")]
	public partial Task<nil> ChatProjector_ToolResultsResolveStates(obj? O);

	[Doc("ChatEvProjector：只有 ToolCall、無結果且會話非執行中時，對賬後不得停在 Running。")]
	public partial Task<nil> ChatProjector_StaleRunningReconciled(obj? O);

	[Doc("回歸：Follow 回放超過 64 條且 ToolResult 落在尾批時，尾批必須在回放界線套用（不能永遠停在 128 條）。")]
	public partial Task<nil> VmChat_Follow_FlushesReplayTail(obj? O);

	[Doc("回歸：只有 ToolCall、沒有 ToolResult 且會話非執行中，Follow 回放後必須對賬成失敗，不得停在 Running。")]
	public partial Task<nil> VmChat_Follow_ReconcilesStaleRunning(obj? O);
}
