namespace Pryts.Ui.Views.Chat;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;

// 實現文件：只放 VmChat 的函數實現，聲明見 VmChat.cs。

public partial class VmChat {

	protected partial VmChat() {
		// 1: 容器可能還沒註冊 IAgentSvc（單獨預覽、單元測試），取不到就留 null；
		//    狀態列會說明未就緒，按鈕仍是安全的空操作，不可讓構造器拋。
		Agent = TryGetSvc<IAgentSvc>();
		// 斜線命令要用到存儲與壓縮器；取不到時各自回「未就緒」，不影響一般發送。
		Store = TryGetSvc<ISessionStore>();
		Compactor = TryGetSvc<ICompactor>();
		// 配置與工作區都經契約注入（審查架-1／擴-2）；容器沒有註冊時留 null，不碰具體單例。
		Cfg = TryGetSvc<ICfgReader>();
		CfgAccessor = TryGetSvc<ICfgAccessor>();
		CfgResolver = TryGetSvc<ISessCfgResolver>();
		Ws = TryGetSvc<IWorkspaceSvc>();
		WireProjector();
		WireSlash();
		StatusText = Agent is null
			? Todo.I18n("未就緒：會話服務尚未註冊")
			: Todo.I18n("尚未選擇會話");
	}

	public partial VmChat(IAgentSvc Agent) : this() {
		this.Agent = Agent;
		WireSlash();
		StatusText = Todo.I18n("尚未選擇會話");
		Init();
	}

	public partial VmChat(
		IAgentSvc Agent,
		ISessCfgResolver CfgResolver,
		ICfgReader Cfg,
		ICfgAccessor CfgAccessor,
		IWorkspaceSvc Ws
	) : this() {
		this.Agent = Agent;
		this.CfgResolver = CfgResolver;
		this.Cfg = Cfg;
		this.CfgAccessor = CfgAccessor;
		this.Ws = Ws;
		WireSlash();
		StatusText = Todo.I18n("尚未選擇會話");
		Init();
	}

	public static partial VmChat Mk() {
		var Vm = new VmChat();
		Vm.Init();
		return Vm;
	}

	public static partial VmChat Mk(
		IAgentSvc? Agent,
		ISessionStore? Store,
		ICompactor? Compactor,
		ISessCfgResolver? CfgResolver,
		ICfgReader? Cfg,
		ICfgAccessor? CfgAccessor,
		IWorkspaceSvc? Ws
	) {
		var Vm = new VmChat();
		Vm.Agent = Agent;
		Vm.Store = Store;
		Vm.Compactor = Compactor;
		Vm.CfgResolver = CfgResolver;
		Vm.Cfg = Cfg;
		Vm.CfgAccessor = CfgAccessor;
		Vm.Ws = Ws;
		Vm.WireSlash();
		Vm.StatusText = Agent is null
			? Todo.I18n("未就緒：會話服務尚未註冊")
			: Todo.I18n("尚未選擇會話");
		Vm.Init();
		return Vm;
	}

	[Doc("把投影器的兩個顯示集合與回呼接到本 Vm（兩者共用同一實例）。")]
	void WireProjector() {
		Projector.Items = Items;
		Projector.Trail = Trail;
		Projector.TodoArrived = ApplyTodos;
		Projector.UsageArrived = Ev => {
			UsageText = Todo.I18n(
				$"用量：輸入 {Ev.InTokens?.ToString() ?? "?"}／輸出 {Ev.OutTokens?.ToString() ?? "?"}"
				+ (Ev.CacheHitTokens is null ? "" : $"／快取 {Ev.CacheHitTokens}")
			);
		};
	}

	[Doc("用當前依賴建立斜線執行器（服務依賴只走建構式注入）；保留會話 id 與測試替換入口。")]
	void WireSlash() {
		var sessId = Slash.SessId;
		var readPermCfg = Slash.ReadPermCfg;
		var writePermCfg = Slash.WritePermCfg;
		Slash = new SlashRunner(Agent, Store, Compactor, Cfg, CfgAccessor, Ws) {
			SessId = sessId,
			ReadPermCfg = readPermCfg,
			WritePermCfg = writePermCfg,
		};
	}

	public partial bool IsReady {
		get {
			return Agent is not null;
		}
	}

	public partial str InputHint {
		get {
			var T = InputText.TrimStart();
			if (T.StartsWith('/')) {
				return SlashCmd.Usage();
			}
			if (T.StartsWith('@')) {
				return Todo.I18n("@ 檔案：路徑以本會話工作目錄為準（檔案補全尚未實作）。");
			}
			return "";
		}
	}

	public partial bool HasInputHint => !str.IsNullOrWhiteSpace(InputHint);

	public partial bool HasUsage {
		get {
			return !str.IsNullOrWhiteSpace(UsageText);
		}
	}

	public partial str PermDisplay {
		get {
			return CfgPermRead() == "readonly"
				? Todo.I18n("只讀模式")
				: Todo.I18n("完全權限");
		}
	}

	public partial bool CanSend {
		get {
			return !IsRunning
				&& (!str.IsNullOrWhiteSpace(InputText) || PendingImages.Count > 0);
		}
	}

	public partial bool CanStop {
		get {
			return IsRunning;
		}
	}

	public partial bool CanRegenerate {
		get {
			return !IsRunning && !str.IsNullOrWhiteSpace(LastUserText);
		}
	}

	public partial bool HasTodos {
		get {
			return Todos.Count > 0;
		}
	}

	public partial str TodoTitle {
		get {
			var DoneCount = Todos.Count(x => x.Done);
			return Todo.I18n($"待辦 {DoneCount}/{Todos.Count}");
		}
	}

	public partial bool HasImages {
		get {
			return PendingImages.Count > 0;
		}
	}

	public partial str ImageSummary {
		get {
			return PendingImages.Count == 0
				? ""
				: Todo.I18n($"已附加 {PendingImages.Count} 張圖片");
		}
	}

	[Doc("新增一項並通知視圖滾動。")]
	void AddItem(VmChatItem Item) {
		Items.Add(Item);
		ItemsChanged?.Invoke();
	}

	[Doc("待辦清單變動後，把相關的計算屬性通知一次。")]
	void NotifyTodo() {
		OnPropertyChanged(nameof(HasTodos));
		OnPropertyChanged(nameof(TodoTitle));
	}

	[Doc("待送圖片變動後，把相關的計算屬性通知一次。")]
	void NotifyImages() {
		OnPropertyChanged(nameof(HasImages));
		OnPropertyChanged(nameof(ImageSummary));
		OnPropertyChanged(nameof(CanSend));
	}

	[Doc("取消並釋放當前跟隨串流。")]
	void StopFollow() {
		try {
			FollowCts?.Cancel();
		}
		catch (ObjectDisposedException) {
			// 已經收尾：沒有可取消的跟隨。
		}
		FollowCts?.Dispose();
		FollowCts = null;
	}

	[Doc("從容器解析服務；容器未建立或未註冊時回 null。取捨見類文檔（耦-2）。")]
	private static partial T? TryGetSvc<T>() where T : class {
		try {
			return Di.SvcProvider.GetService<T>();
		}
		catch (Exception) {
			return null;
		}
	}

	private static partial str MkTime(i64 UnixMs) {
		try {
			return DateTimeOffset.FromUnixTimeMilliseconds(UnixMs).ToLocalTime().ToString("HH:mm");
		} catch (ArgumentOutOfRangeException) {
			return "";
		}
	}
}
