namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Pryts.Core.Llm;
using Tsinswreng.Avln.Grid;

using Vm = VmChat;

// 實現文件（核心）：只放 ViewChat 的建樹入口；輸入區／消息與工具分別見 ViewChat.Input／Messages／Tools.Impl.cs。
public partial class ViewChat {

	public partial ViewChat() {
		// 1: Vm 由容器的門面解析；容器未註冊 VmChat 時退回 Mk()，它自己會再試著取 IAgentSvc。
		vm = Di.DiOrMk<Vm>();

		// 2: 把 UI 線程調度器交給 Vm。Vm 本身不引用 Dispatcher，測試與無界面預覽就不必啟動 Avalonia。
		vm.PostToUi = Act => Avalonia.Threading.Dispatcher.UIThread.Post(Act);
		vm.IsOnUi = () => Avalonia.Threading.Dispatcher.UIThread.CheckAccess();

		// 3: 新增消息時把清單滾到最新一項。
		vm.ItemsChanged = ScrollToEnd;

		// 4: 主題只在第一個視圖建立時套用一次；獨立預覽本視圖時也保證有深色底與無圓角。
		AppTheme.EnsureApplied();
	}

	[Doc("本視圖的 ViewModel；操作列要呼叫它的命令。由 Build 賦值。")]
	VmChat? _Vm;

	protected override partial obj Build(Vm Vm) {
		_Vm = Vm;
		Root.RowDefinitions = new RowDefinitions("Auto,*,Auto");
		Root.Background = AppTheme.WindowBg;
		Root.Children(
			MkTodoPanel(Vm),
			MkTranscript(Vm),
			MkInputArea(Vm)
		);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		// 開場把焦點放在輸入框：進到對話區就能直接打字。
		_InputBox?.Focus();
		// 無會話時也要有模型清單：模型下拉的數據只在開會話時載入(LoadModelsAsync 唯一正式
		// 呼叫點在 BeginOpenSession), 從沒開過會話的視窗右下角會一直顯示「未配置模型」——
		// 即便設定頁明明配好了供應商。這裡在界面初始化後先按全局配置載入一次;
		// 之後真的開了會話, BeginOpenSession 會按會話工作目錄再刷新一遍(覆蓋本次結果)。
		// LoadModelsAsync 會動 ObservableCollection, 必須回 UI 線程跑(Vm.RunOnUi 內部調度)。
		if (_Vm is { } V) {
			V.RunOnUi(() => {
				_ = V.LoadModelsAsync(default);
			});
		}
	}
}
