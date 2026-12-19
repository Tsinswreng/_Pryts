namespace Pryts.Ui.Views.Main;

using System.Collections.ObjectModel;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc("""
主窗體的 ViewModel。

*職責*：持有會話清單、當前會話、模型與權限模式，並提供「重新載入」「新建會話」
「切換權限」這些命令。視圖只負責顯示與把事件轉成命令。

*服務拿不到時不崩潰*：容器可能還沒註冊 `ISessionStore`／`IAgentSvc`（例如單獨預覽某個視圖）。
故解析失敗一律記成 `null`，狀態列顯示「未就緒」，命令變成空操作；等宿主補上註冊即恢復。

*與對話區的接縫*：本類不引用任何視圖型別。選中會話時只丟出 `SessionActivated` 事件，
由 `ViewMain` 決定要交給哪個子視圖（目前是 `ViewChat.OpenSession`）。
""")]
public partial class VmMain : AppVmBase, IMk<VmMain> {
	[Doc("權限模式「完全」在配置裡的字面值；與 `KeysAppCfg.PermMode` 的約定一致。")]
	public const str PermFull = "full";

	[Doc("權限模式「只讀」在配置裡的字面值。")]
	public const str PermReadOnly = "readonly";

	[Doc("供 `Mk()` 與依賴注入使用的無參構造器；解析不到服務時留 null。")]
	protected partial VmMain();

	[Doc("依賴注入用的構造器；服務由容器提供，缺項時由容器傳 null。")]
	public partial VmMain(
		ISessionStore Store
		,IAgentSvc Agent
		,ICfgReader? Cfg = null
		,ILayeredCfgAccessor? CfgAccessor = null
		,ISessCfgResolver? CfgResolver = null
		,IWorkspaceSvc? Workspaces = null
	);

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmMain Mk();

	[Doc("測試用的建立方式：直接給假服務，不碰全域容器。")]
	public static partial VmMain Mk(ISessionStore? Store, IAgentSvc? Agent);

	[Doc("會話存儲；容器未註冊時為 null。")]
	public ISessionStore? Store {get;set;}

	[Doc("會話服務；容器未註冊時為 null。")]
	public IAgentSvc? Agent {get;set;}

	[Doc("工作區服務；容器未註冊時為 null（分組退回以 Cwd 為鍵，且不可刪除工作區）。")]
	public IWorkspaceSvc? Workspaces {get;set;}

	[Doc("按工作目錄解析有效配置；容器未註冊時為 null（退回 Cfg／AppCfg）。")]
	public ISessCfgResolver? CfgResolver {get;set;}

	[Doc("全局配置讀者；容器未註冊時退回空的配置門面（只用鍵默認值）。")]
	public ICfgReader? Cfg {get;set;}

	[Doc("全局配置訪問器；容器未註冊時為 null（寫入為空操作）。")]
	public ILayeredCfgAccessor? CfgAccessor {get;set;}

	[Doc("兩個服務是否都已就緒。")]
	public bool IsReady => Store is not null && Agent is not null;

	[Doc("會話清單；由 `Load` 從存儲載入。")]
	public ObservableCollection<SessMeta> Sessions {get;} = [];

	[Doc("新建會話可選的模型候選；來自有效配置目錄（供應商攤平後）。")]
	public ObservableCollection<ModelEntry> Models {get;} = [];

	[Doc("當前選中的會話。")]
	public SessMeta? SelectedSession {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(TitleText));
			}
		}
	}

	[Doc("下拉選中的模型條目；顯示 Name，寫回與比對一律用完整模型引用（供應商/模型id）。")]
	public ModelEntry? SelectedModelEntry {
		get;
		set {
			if (SetProperty(ref field, value)) {
				if (value is not null) {
					var modelRef = ModelEntryRef.Of(value);
					if (!str.Equals(SelectedModel, modelRef, StringComparison.Ordinal)) {
						SelectedModel = modelRef;
					}
				}
			}
		}
	}

	[Doc("""
	新建會話的默認模型引用（供應商/模型id；無供應商時裸 id）。

	*單一真相*：模型選擇分兩層，各有唯一寫入者——
	`KeysAppCfg.Model` 是全域新建會話默認，由設定頁寫入；
	`SessMeta.Model` 是會話級當前模型，由 `VmChat`（含 `/model`）寫入。
	本類的 `SelectedModel` 只是界面狀態：從有效配置載入、建立新會話時當種子，
	不寫回全域配置、也不改當前會話中繼資料，避免與上述兩個寫入者互相覆蓋。
	""")]
	public str? SelectedModel {
		get;
		set {
			if (SetProperty(ref field, value)) {
				var modelRef = value ?? "";
				var entry = Models.FirstOrDefault(x => str.Equals(ModelEntryRef.Of(x), modelRef, StringComparison.Ordinal))
					?? Models.FirstOrDefault(x => str.Equals(x.Id, modelRef, StringComparison.Ordinal))
					?? Models.FirstOrDefault(x => str.Equals(x.Name, modelRef, StringComparison.Ordinal));
				if (entry is not null) {
					var canonical = ModelEntryRef.Of(entry);
					if (!str.Equals(modelRef, canonical, StringComparison.Ordinal)) {
						// 裸 id 或顯示名要收斂成完整引用，讓存進會話中繼資料的值與 VmChat 同形狀。
						SelectedModel = canonical;
						return;
					}
					if (!ReferenceEquals(SelectedModelEntry, entry)) {
						SelectedModelEntry = entry;
					}
				} else if (SelectedModelEntry is not null) {
					SelectedModelEntry = null;
				}
			}
		}
	}

	[Doc("當前是否為只讀模式；變動時寫回配置。")]
	public bool IsReadOnly {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(PermText));
				OnPropertyChanged(nameof(ModeText));
				if (IsInited) {
					WriteCfg(KeysAppCfg.PermMode, value ? PermReadOnly : PermFull);
				}
			}
		}
	}

	[Doc("權限模式的顯示文字；供狀態列與舊頂欄綁定。")]
	public str PermText => IsReadOnly
		? Todo.I18n("權限：只讀")
		: Todo.I18n("權限：完全");

	[Doc("標題列膠囊用的短模式名：標準模式／只讀模式。")]
	public str ModeText => IsReadOnly ? Todo.I18n("只讀模式") : Todo.I18n("標準模式");

	[Doc("側欄「更多」按鈕的展開／收起文字。")]
	public str MoreText => IsMoreOpen ? Todo.I18n("⋯  收起") : Todo.I18n("⋯  更多");

	[Doc("主區標題列文字；沒有選中會話時給新對話。")]
	public partial str TitleText { get; }

	[Doc("子智能體計數膠囊。")]
	public partial str SubagentText { get; }

	[Doc("後台任務計數膠囊。")]
	public partial str JobText { get; }

	[Doc("配額膠囊；顯示本會話已建立的子智能體數與上限。")]
	public partial str QuotaText { get; }

	[Doc("狀態列左段：輪數、步數、輸出速度。")]
	public partial str TurnStepsText { get; }

	[Doc("狀態列中段：累計 token 與快取命中率。")]
	public partial str UsageText { get; }

	[Doc("狀態列右段的上下文佔用百分比文字。")]
	public partial str ContextText { get; }

	[Doc("上下文佔用百分比；供細進度條綁定。")]
	public partial f64 ContextPercent { get; }

	[Doc("本會話已建立的子智能體數（含已結束）。")]
	public partial i32 QuotaUsed { get; }

	[Doc("子智能體上限；0 表示不限。")]
	public partial i32 QuotaLimit { get; }

	[Doc("配額對話框的暫存上限；確定前不寫回配置。")]
	public i32 QuotaLimitDraft {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("側欄「更多」是否展開。")]
	public bool IsMoreOpen {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(MoreText));
			}
		}
	}

	[Doc("切換側欄「更多」的展開狀態。")]
	public partial void ToggleMore();

	[Doc("重新從會話事件計算狀態列；供選中變更與定時刷新調用。")]
	public partial void RefreshStats();

	[Doc("把配額對話框的暫存值複製成當前上限，準備編輯。")]
	public partial void BeginQuotaEdit();

	[Doc("配額對話框的加一。")]
	public partial void IncreaseQuotaDraft();

	[Doc("配額對話框的減一；不會低於 0。")]
	public partial void DecreaseQuotaDraft();

	[Doc("確定配額：寫回 `SubagentMaxPerSess` 並保存。")]
	public partial void ConfirmQuota();

	[Doc($$"""
	當前頁籤。
	*顯示與邏輯分離（範-4）*: 邏輯判斷用 {{nameof(ETab)}} 枚舉，
	顯示文本由 {{nameof(TabText)}} 翻譯；不再拿中文文案當比較值。
	""")]
	public ETab ActiveTab {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(IsChatTab));
				OnPropertyChanged(nameof(IsTrailTab));
			}
		}
	} = ETab.Chat;

	[Doc("頁籤的顯示文本；枚舉 → 本地化文案的唯一出處。")]
	public str TabText(ETab Tab) {
		return Tab switch {
			ETab.Chat => Todo.I18n("對話"),
			ETab.Trail => Todo.I18n("軌跡"),
			_ => "",
		};
	}

	[Doc("是否顯示對話頁。")]
	public partial bool IsChatTab { get; }

	[Doc("是否顯示軌跡頁（尚未實作，先顯示說明）。")]
	public partial bool IsTrailTab { get; }

	[Doc("切換頁籤。")]
	public partial void SelectTab(ETab Tab);

	[Doc("狀態列文字。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("未就緒");

	[Doc("會話工作目錄；新建會話時使用。")]
	public str Cwd {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("會話清單變動後的通知；`ViewMain` 用它把資料同步到左側清單。")]
	public Action? SessionsChanged {get;set;}

	[Doc("選中會話時的通知；參數是會話 id，由 `ViewMain` 接到對話區。")]
	public Action<str>? SessionActivated {get;set;}

	[Doc("等待清單重讀後要選中的會話 id；沒有時為空串。")]
	str PendingSelectId = "";

	[Doc("刪除當前會話後，清單重讀完是否要通知對話區切到下一個。")]
	bool ActivateAfterDelete;

	[Doc("重新載入會話清單（供按鈕事件調用的同步入口）。")]
	public partial void Reload();

	[Doc("新建一個會話並選中它；沒有默認工作目錄時先彈資料夾選擇器。")]
	public partial void NewSession();

	[Doc("在指定工作區新建會話；不改變全局 Cwd。")]
	public partial void NewSessionAt(str Cwd);

	[Doc("""
	新建工作區：彈資料夾選擇器，選定目錄即成為新工作區，
	並把第一個會話建在裡面。這是「工作區」唯一的實體——
	某個目錄下有會話，它就是工作區（側欄按 Cwd 分組）。
	選擇器由視圖注入（PickFolder）；未注入（環境不支援）或使用者取消時，
	在狀態列提示並記日誌，不建會話，也不回退到其他目錄。
	""")]
	public partial void NewWorkspace();

	[Doc("新建工作區的異步本體；選擇器取消或不可用時寫狀態列，不建會話。")]
	public partial Task<nil> NewWorkspaceAsync(CT Ct);

	[Doc($$"""
	資料夾選擇器的可替換入口；由視圖在 Build 時注入系統實現。
	參數是取消權杖，實現應在開啟前後尊重取消。
	回 null 表示使用者取消或環境不支援——兩者都不算錯誤，但呼叫方會寫狀態列與日誌。
	測試注入假實現即可斷言「沒有默認目錄時會先問」。
	""")]
	public Func<CT, Task<str?>>? PickFolder {get;set;}

	[Doc("分叉指定會話並選中新會話。")]
	public partial void ForkSession(SessMeta Meta);

	[Doc("分叉會話的異步本體。")]
	private partial Task<nil> ForkSessionAsync(SessMeta Meta, CT Ct);

	[Doc("新建會話的異步本體；Cwd 為 null 時：有默認工作目錄就用它，沒有就先選資料夾。")]
	private partial Task<nil> NewSessionAtAsync(str? Cwd, CT Ct);

	[Doc("從可替換的 PickFolder 入口取得資料夾；取消或不可用時寫狀態列／日誌並回 null。")]
	private partial Task<str?> PickFolderOrReport(CT Ct);

	[Doc("切換權限模式並寫回配置。")]
	public partial void TogglePerm();

	[Doc("重新讀取配置（設定面板保存後呼叫），同步模型與權限顯示。")]
	public partial void RefreshCfg();

	[Doc("選中指定會話並通知對話區。")]
	public partial void ActivateSession(SessMeta Meta);

	[Doc("從存儲載入會話清單。")]
	public partial Task<nil> Load(CT Ct);

	[Doc("載入會話清單的共用實現；有 PreferredSessId 時優先選中它，ActivatePreferred 為真時通知對話區開啟。")]
	private partial Task<nil> LoadCore(CT Ct, str PreferredSessId, bool ActivatePreferred);

	[Doc("清單重讀後若有指定的會話 id 就選中它；Activate 為真時通知對話區開啟。回傳是否找到並選中。")]
	private partial bool TrySelectPreferred(str PreferredSessId, bool Activate);

	[Doc("對話區切到新會話（重新生成／fork）時同步選中項；不在清單裡就重讀一次。")]
	public partial void OnSessionSwitched(str SessId);

	[Doc("會話中繼資料被外部修改（例如 `/cwd`）時的通知入口；重讀清單並保持選中。")]
	public partial void OnSessionMetaChanged(str SessId);

	[Doc("會話中繼資料變更後的重讀本體；依 id 更新選中項但不重新開啟對話區。")]
	public partial Task<nil> OnSessionMetaChangedAsync(str SessId, CT Ct);

	[Doc("當前會話被刪除時的同步入口；切到下一個會話。")]
	public partial void OnSessionDeleted(str SessId);

	[Doc("當前會話被刪除時的異步實現；先記下下一個會話，重讀清單後再切換。")]
	public partial Task<nil> OnSessionDeletedAsync(str SessId, CT Ct);

	[Doc("新建會話的異步實現。")]
	public partial Task<nil> NewSessionAsync(CT Ct);

	[Doc("從有效配置載入模型、權限與工作目錄；配置未建立時退回默認值。")]
	private partial void LoadCfg();

	[Doc("把一個配置值寫回可寫源；沒有可寫源時靜默略過。")]
	private partial void WriteCfg<T>(Tsinswreng.CsKeyNode.IKeyNode<T> Key, T Value);

	[Doc("解析新建會話用的工作目錄：配置優先；沒有配置時回空串——呼叫方應先彈選擇器，堅決不以 exe 目錄當工作區。")]
	private partial str ResolveCwd();

	[Doc("會話的顯示名；沒有標題時用 id。")]
	private static partial str TitleOf(SessMeta Meta);

	[Doc("清單重讀後，若有等待中的會話 id 就選中它；回傳是否套用了。")]
	private partial bool TryApplyPendingSelection();

	[Doc($$"""
	把一條已提交事件餵給狀態列的增量累加器（效-7）。
	由 ViewMain 在對話區事件到達時轉發；累加後只刷新顯示文字，不再讀日誌。
	#Prm[{{nameof(Ev)}}][對話區剛套用的會話事件。]
	""")]
	public partial void FeedStat(Pryts.Core.Session.SessEv Ev);

	[Doc("把狀態列累加器歸零（切換會話時用）。")]
	public partial void ResetStats();

	[Doc("把 token 數格式化成 K／M／B。")]
	private static partial str FmtTokens(i64 N);

	[Doc("錯誤出口：寫進狀態列與日誌（調-1），不讓例外逃出 UI 回調。")]
	protected override partial void HandleErr(Exception Ex);

	[Doc($$"""
	狀態列統計的增量累加器（效-7）。
	*爲何不放局部變量*: 舊做法每 5 秒全量重讀並反序列化整份日誌；
	改累加後事件到達時順手記數，定時器只刷顯示，長會話不再付全量 IO。
	""")]
	i64 StatTurns;
	[Doc("步數（AssistantMsg 條數）累加器。")]
	i64 StatSteps;
	[Doc("輸入 token 累加器。")]
	i64 StatInTokens;
	[Doc("輸出 token 累加器。")]
	i64 StatOutTokens;
	[Doc("快取命中 token 累加器。")]
	i64 StatCacheTokens;
	[Doc("最近一次請求的輸入 token（上下文佔用的分子）。")]
	i64 StatLastIn;
	[Doc("會話第一個事件的時刻（速度的分母起點）。")]
	i64 StatFirstTs;
	[Doc("會話最後一個事件的時刻。")]
	i64 StatLastTs;
	[Doc("累加器是否已被本會話用過；換會話時歸零的標記。")]
	bool StatStarted;
}

[Doc("""
主區頁籤的種類。顯示文本與邏輯值分離：比較用枚舉，文案由 `VmMain.TabText` 翻譯，
i18n 遷移改文案時不會把頁籤判斷改壞。
""")]
public enum ETab {
	[Doc("對話頁：消息流與輸入區。")]
	Chat,
	[Doc("軌跡頁：事件級的運行軌跡。")]
	Trail,
}
