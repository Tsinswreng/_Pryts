namespace Pryts.Ui.Views.Settings;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
設定視圖：多供應商模型配置、默認模型引用、工作目錄、權限模式、上下文窗口。

*版面*：標題列（Auto）、可滾動的表單（*）、底部按鈕列（Auto）。
表單外再包一層 `ScrollViewer`：視窗變矮時內容仍可捲動，不會被截掉（ui-design：父項目多套滾動）。

*供應商區*：每個供應商一張卡（名稱／基地址／金鑰／顯示名／窗口回退＋模型清單），
卡內模型每項一列（id／名稱／窗口／三個能力開關）。
增刪按鈕與臨近控件無縫相接；樣式值全部走 `AppTheme`。
""")]
public partial class ViewSettings : AppViewBase<VmSettings> {
	[Doc("唯一的無參構造器。")]
	public partial ViewSettings();

	[Doc("根容器：標題／表單／按鈕列。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("默認模型引用輸入框。")]
	public TextBox? _TxtModel;

	[Doc("默認供應商輸入框；空＝清單第一個。")]
	public TextBox? _TxtDefaultProvider;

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

	[Doc("供應商卡清單宿主。")]
	public ItemsControl? _ListProviders;

	[Doc("底部狀態文字。")]
	public TextBlock? _TxtStatus;

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmSettings Vm);

	[Doc("生命週期回調：控件樹建好後從配置載入當前值。")]
	protected override partial void OnAfterInitialized();

	[Doc("建立一列「標籤 ＋ 輸入控件」。")]
	private static partial Control Field(str Label, Control Input);

	[Doc("建立供應商卡：頭列（名字＋刪除）＋欄位＋模型清單＋添加模型。")]
	private partial Control MkProviderCard(VmProviderEdit Provider);

	[Doc("建立子智能體模型選擇區塊：開關、說明、目錄狀態與可勾選的模型清單。")]
	private partial Control MkSubagentModelSection(VmSettings Vm);

	[Doc("建立一個子智能體模型候選列（勾選框＋模型名＋路由＋不可用提示）。")]
	private static partial Control MkSubagentCandidateRow(VmSubagentModelCandidate Candidate);

	[Doc("建立供應商卡頭列：名字輸入框＋刪除鈕，無縫相接。")]
	private partial Control MkProviderHead(VmSettings Vm, VmProviderEdit Provider);

	[Doc("建立供應商欄位區（基地址／金鑰／顯示名／窗口回退）。")]
	private static partial Control MkProviderFields(VmProviderEdit Provider);

	[Doc("建立一個模型條目編輯列。")]
	private partial Control MkModelRow(VmProviderEdit Provider, VmModelEdit Model);

	[Doc("建立「添加模型」按鈕列。")]
	private partial Control MkAddModelRow(VmSettings Vm, VmProviderEdit Provider);

	[Doc("關閉本設定視窗。")]
	public partial void CloseWindow();
}
