namespace Pryts.Ui.Views.Settings;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
設定視圖：供應商列（收起）＋一次一張編輯卡、默認引用下拉、全域模型欄位與子智能體模型選擇。

*版面*：標題列（Auto）、可滾動表單（*）、確認提示列（Auto）、底部按鈕列（Auto）。
表單外再包 ScrollViewer；供應商欄位與模型列用 WrapPanel／標籤化欄位，窄視窗換行而不截斷模型 id。
*編輯語義*：供應商列只顯示摘要與「編輯」，一次只開一張草稿；每張編輯卡有取消／套用。
未套用草稿不寫入已套用 Providers；關閉頁與取消 dirty 草稿都要確認。
*金鑰*：只寫不讀；只顯示已設定／未設定狀態與清除選項，不把秘密綁進任何 TextBox。
""")]
public partial class ViewSettings : AppViewBase<VmSettings> {
	[Doc("唯一的無參構造器。")]
	public partial ViewSettings();

	[Doc("根容器：標題／表單／確認／底部。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("供應商顯示清單（收起列與至多一張編輯草稿）。")]
	public ItemsControl? _ListProviders;

	[Doc("新增供應商按鈕。")]
	public Button? _BtnAddProvider;

	[Doc("默認供應商下拉；只列實際已套用的供應商名。")]
	public ComboBox? _CmbDefaultProvider;

	[Doc("默認模型下拉；只列實際已套用的 `供應商/模型id`。")]
	public ComboBox? _CmbModel;

	[Doc("允許為子智能體顯式選擇模型的勾選框。")]
	public CheckBox? _ChkSubagentModelSelection;

	[Doc("子智能體可選模型候選清單（含已保存但目前不可用者）。")]
	public ItemsControl? _ListSubagentModels;

	[Doc("模型目錄載入中提示。")]
	public TextBlock? _TxtSubagentCatalogLoading;

	[Doc("模型目錄狀態提示（部分供應商不可用／目前沒有可用模型）。")]
	public TextBlock? _TxtSubagentCatalogNotice;

	[Doc("模型目錄載入失敗的錯誤文字。")]
	public TextBlock? _TxtSubagentCatalogError;

	[Doc("重試載入模型目錄的按鈕。")]
	public Button? _BtnSubagentRetry;

	[Doc("開啟模型選擇卻沒有勾選任何模型時的驗證提示。")]
	public TextBlock? _TxtSubagentSelectionError;

	[Doc("工作目錄輸入框。")]
	public TextBox? _TxtCwd;

	[Doc("全局上下文窗口輸入框。")]
	public TextBox? _TxtContextWindow;

	[Doc("工具並行上限輸入框。")]
	public TextBox? _TxtMaxToolParallel;

	[Doc("只讀權限模式勾選框。")]
	public CheckBox? _ChkReadOnly;

	[Doc("MCP 伺服器名稱清單（只讀）。")]
	public TextBlock? _TxtMcpServers;

	[Doc("底部保存按鈕。")]
	public Button? _BtnSave;

	[Doc("底部關閉按鈕。")]
	public Button? _BtnClose;

	[Doc("底部狀態文字。")]
	public TextBlock? _TxtStatus;

	[Doc("待確認動作提示面板。")]
	public Border? _ConfirmPanel;

	[Doc("待確認訊息。")]
	public TextBlock? _TxtConfirmMessage;

	[Doc("確認執行動作按鈕。")]
	public Button? _BtnConfirmYes;

	[Doc("取消待確認按鈕。")]
	public Button? _BtnConfirmNo;

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmSettings Vm);

	[Doc("生命週期回調：掛上視窗關閉保護，未保存時要求確認。")]
	protected override partial void OnAfterInitialized();

	[Doc("建立一列「標籤 ＋ 輸入控件」。")]
	private static partial Control Field(str Label, Control Input);

	[Doc("建立一個標籤化欄位（標籤＋控件＋可選錯誤列），供 WrapPanel 自適應排版。")]
	private static partial StackPanel MkLabeledField(str Label, Control Input, Control? Error);

	[Doc("建立共用的欄位錯誤文字控件（由呼叫方再綁文字與可見性）。")]
	private static partial TextBlock MkErrorTextBlock();

	[Doc("建立供應商區塊：清單、新增按鈕、默認供應商／模型下拉。")]
	private partial Control MkModelSection(VmSettings Vm);

	[Doc("建立供應商收起列：摘要＋金鑰狀態＋唯一「編輯」按鈕。")]
	private partial Control MkProviderRow(VmSettings Vm, VmProviderEdit Provider);

	[Doc("建立供應商編輯卡：欄位區＋模型清單＋取消／套用／刪除。")]
	private partial Control MkProviderEditor(VmSettings Vm, VmProviderEdit Draft);

	[Doc("建立供應商欄位區（識別名／顯示名／BaseUrl／窗口／只寫金鑰）。")]
	private partial Control MkProviderFields(VmSettings Vm, VmProviderEdit Draft);

	[Doc("建立模型列：每個欄位都有標籤，WrapPanel 窄時換行，模型 id 不截斷。")]
	private partial Control MkModelEditorRow(VmSettings Vm, VmProviderEdit Draft, VmModelEdit Model);

	[Doc("建立全域模型與工作區設定區塊。")]
	private partial Control MkGlobalSection(VmSettings Vm);

	[Doc("建立子智能體模型選擇區塊（獨立分組，不吞入全域欄位）。")]
	private partial Control MkSubagentModelSection(VmSettings Vm);

	[Doc("建立一個子智能體模型候選列（勾選框＋模型名＋路由＋不可用提示）。")]
	private static partial Control MkSubagentCandidateRow(VmSubagentModelCandidate Candidate);

	[Doc("要求關閉視窗；有未保存變更時先確認。")]
	public partial void CloseWindow();

	[Doc("確認後真正關閉視窗（略過未保存檢查）。")]
	public partial void CloseWindowForced();
}
