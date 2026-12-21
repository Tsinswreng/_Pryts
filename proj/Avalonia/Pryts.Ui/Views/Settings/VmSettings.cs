namespace Pryts.Ui.Views.Settings;

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Ui.Infra;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc("""
設定面板的 ViewModel：多供應商模型配置、工作目錄、權限模式。

*讀寫邊界*：只在 `LoadFromCfg`／`Save` 兩個方法裡碰配置門面；
屬性本身是純狀態，讓輸入過程中的每一次按鍵都不會寫檔。按「保存」才落盤。

*多供應商*：供應商與模型都是可增刪改的清單（`Providers`）；
`LoadFromCfg` 把 `KeysAppCfg.Providers` 的 JSON 解析成編輯模型，
未配置時合成一個 default 供應商（讀舊全局三鍵），舊配置零改動可編輯。
`Save` 把編輯模型序列化回同一個鍵。

*保存後的影響*：寫回注入的配置門面後呼叫 `OnSaved`，由主窗體重讀配置並更新權限顯示；
本類不引用主窗體，職責單一。
""")]
public partial class VmSettings : AppVmBase, IMk<VmSettings> {
	[Doc("供 `Mk()` 使用的無參構造器；`Mk()` 會呼叫 `Init()`。")]
	protected partial VmSettings();

	[Doc("依賴注入構造器：配置門面由宿主容器提供，UI 不依賴具體配置實現。")]
	public partial VmSettings(ILayeredCfgAccessor Cfg);

	[Doc("帶憑證儲存的構造器；秘密只寫不讀回配置，儲存由宿主容器注入。")]
	public partial VmSettings(ILayeredCfgAccessor Cfg, ICredentialStore? Credentials);

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它（空的配置門面）。")]
	public static partial VmSettings Mk();

	[Doc("測試／嵌入用的建立方式：直接傳入配置門面。")]
	public static partial VmSettings Mk(ILayeredCfgAccessor Cfg);

	[Doc("測試／嵌入用的建立方式：直接傳入配置門面與憑證儲存。")]
	public static partial VmSettings Mk(ILayeredCfgAccessor Cfg, ICredentialStore? Credentials);

	[Doc("配置門面；由宿主注入。")]
	public ILayeredCfgAccessor Cfg {
		get;
		set;
	} = new LayeredCfgAccessor();

	[Doc("憑證儲存；null 時只支援無金鑰的供應商（舊測試相容）。")]
	public ICredentialStore? Credentials {
		get;
		set;
	}

	[Doc("供應商清單；至少一個（兼容層合成的 default 也算）。")]
	public ObservableCollection<VmProviderEdit> Providers {
		get;
		set { SetProperty(ref field, value); }
	} = [];

	[Doc("頁面顯示用供應商列：未編輯者為已套用條目，至多一個編輯草稿（新供應商也在此）。")]
	public ObservableCollection<VmProviderEdit> DisplayProviders { get; } = [];

	[Doc("目前開啟的供應商編輯草稿；null 表示全部收起。")]
	public VmProviderEdit? EditingProvider {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasEditingProvider));
				OnPropertyChanged(nameof(EditingProviderDirty));
			}
		}
	}

	[Doc("是否有一張供應商編輯卡開啟。")]
	public bool HasEditingProvider => EditingProvider is not null;

	[Doc("目前草稿是否相對來源有未套用的變更。")]
	public bool EditingProviderDirty => EditingProvider is not null && IsProviderDirty(EditingProvider);

	[Doc("默認供應商下拉選項；由已套用的 Provider 名清單產生。")]
	public ObservableCollection<str> DefaultProviderOptions { get; } = [];

	[Doc("默認模型下拉選項；格式 `供應商/模型id`，由已套用的模型清單產生。")]
	public ObservableCollection<str> ModelOptions { get; } = [];

	[Doc("默認供應商欄位的驗證錯誤。")]
	public str DefaultProviderError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasDefaultProviderError));
			}
		}
	} = "";

	[Doc("是否有默認供應商錯誤。")]
	public bool HasDefaultProviderError => !str.IsNullOrEmpty(DefaultProviderError);

	[Doc("默認模型欄位的驗證錯誤。")]
	public str ModelError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasModelError));
			}
		}
	} = "";

	[Doc("是否有默認模型錯誤。")]
	public bool HasModelError => !str.IsNullOrEmpty(ModelError);

	[Doc("全局上下文窗口欄位的驗證錯誤。")]
	public str ContextWindowError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasContextWindowError));
			}
		}
	} = "";

	[Doc("是否有全局上下文窗口錯誤。")]
	public bool HasContextWindowError => !str.IsNullOrEmpty(ContextWindowError);

	[Doc("工具並行上限欄位的驗證錯誤。")]
	public str MaxToolParallelError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasMaxToolParallelError));
			}
		}
	} = "";

	[Doc("是否有工具並行上限錯誤。")]
	public bool HasMaxToolParallelError => !str.IsNullOrEmpty(MaxToolParallelError);

	[Doc("確認提示文字；空串表示沒有待確認動作。")]
	public str ConfirmMessage {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(IsConfirmVisible));
			}
		}
	} = "";

	[Doc("確認按鈕文字。")]
	public str ConfirmAcceptLabel {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("是否顯示確認提示。")]
	public bool IsConfirmVisible => !str.IsNullOrEmpty(ConfirmMessage);

	[Doc("頁面是否有未保存的變更（含開啟中的草稿）。")]
	public bool HasUnsavedChanges =>
		(EditingProvider is not null && IsProviderDirty(EditingProvider))
		|| _SavedSnapshot != CurrentSnapshot();

	[Doc("已保存快照；載入／保存後更新，供 dirty 與關閉提示比較。")]
	private str _SavedSnapshot = "";

	[Doc("確認動作；由 ConfirmYes 執行。")]
	private Action? _ConfirmAction;

	[Doc($$"""
	默認模型引用。格式 `供應商名/模型id` 或純 `模型id`（解析語義見 `KeysAppCfg.Providers` 的鍵文檔）。
	*爲何仍是單值*: 引擎與會話的中繼資料都以單一模型引用運作；
	多供應商只是讓這個引用有了多個可指向的宿主。
	""")]
	public str Model {
		get;
		set { SetProperty(ref field, value ?? ""); }
	} = "";

	[Doc("默認供應商名；空串表示用清單第一個。")]
	public str DefaultProvider {
		get;
		set { SetProperty(ref field, value ?? ""); }
	} = "";

	[Doc("會話工作目錄；空串表示新建會話時由使用者用資料夾選擇器挑選（不再回退應用儲存區／進程目錄）。")]
	public str Cwd {
		get;
		set { SetProperty(ref field, value ?? ""); }
	} = "";

	[Doc("是否為只讀權限模式。")]
	public bool IsReadOnly {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("全局上下文窗口（token）；回退鏈最後一級。")]
	public str ContextWindowText {
		get;
		set { SetProperty(ref field, value ?? ""); }
	} = "200000";

	[Doc("同一回覆內多個工具的並行上限；引擎側小於 1 按 1 處理。")]
	public str MaxToolParallelText {
		get;
		set { SetProperty(ref field, value ?? ""); }
	} = "4";

	[Doc("MCP 伺服器名稱清單（只讀）；每行一個，沒有時顯示「（無）」，JSON 壞掉時顯示「配置無法解析」。")]
	public str McpServersText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("（無）");

	[Doc("""
	是否允許為子智能體顯式選擇模型（照 dsh 的子智能體模型選擇開關）。
	關閉時子智能體用配置默認或繼承父模型；已勾選的允許清單保留在草稿與配置裡。
	""")]
	public bool SubagentModelSelectionEnabled {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(SubagentSelectionHint));
				OnPropertyChanged(nameof(HasSubagentSelectionError));
			}
		}
	}

	[Doc("開關下方的說明文字；隨開啟／關閉切換，語義照 dsh。")]
	public str SubagentSelectionHint =>
		SubagentModelSelectionEnabled
			? Todo.I18n("開啟後，Agent 可從下方允許的模型中為子智能體選擇提供方與模型；僅影響新會話，子會話繼承授權。")
			: Todo.I18n("關閉後，子智能體使用配置的默認模型或繼承父模型；已保存的允許清單會保留。");

	[Doc("子智能體可選模型的候選清單（當前可用＋已保存但目前不可用）。")]
	public ObservableCollection<VmSubagentModelCandidate> SubagentModelCandidates {
		get;
		set { SetProperty(ref field, value); }
	} = [];

	[Doc("模型目錄是否正在載入（重試時為真；本地配置目錄同步解析，通常只是一瞬）。")]
	public bool IsSubagentCatalogLoading {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("模型目錄狀態提示（載入中／部分供應商不可用／目前沒有可用模型）。")]
	public str SubagentCatalogNotice {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasSubagentCatalogNotice));
			}
		}
	} = "";

	[Doc("模型目錄載入失敗的錯誤文字；空串表示沒有錯誤。")]
	public str SubagentCatalogError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasSubagentCatalogError));
			}
		}
	} = "";

	[Doc("是否有模型目錄狀態提示。")]
	public bool HasSubagentCatalogNotice => !str.IsNullOrEmpty(SubagentCatalogNotice);

	[Doc("是否有模型目錄錯誤。")]
	public bool HasSubagentCatalogError => !str.IsNullOrEmpty(SubagentCatalogError);

	[Doc("開啟模型選擇但一個允許模型都沒勾選時的驗證提示。")]
	public bool HasSubagentSelectionError =>
		SubagentModelSelectionEnabled && !SubagentModelCandidates.Any(One => One.Selected);

	[Doc("設定面板底部的狀態文字。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("就緒");

	[Doc("保存成功後的回呼；由主窗體設定，用來同步權限與模型顯示。")]
	public Action? OnSaved {get;set;}

	[Doc("從配置載入當前值；供應商未配置時合成 default（舊全局三鍵），舊配置零改動可編輯。")]
	public partial void LoadFromCfg();

	[Doc("把當前值寫回配置並保存；供應商清單序列化回 `KeysAppCfg.Providers`。異步保存由 `Fire` 啟動，不阻塞 UI 執行緒。")]
	public partial void Save();

	[Doc("異步保存；結束前更新狀態文字並呼叫 `OnSaved`。")]
	public partial Task<nil> SaveAsync(CT Ct);

	[Doc("新增一個空白供應商，名字自動取「provider2」「provider3」…避開現名。")]
	public partial void AddProvider();

	[Doc("移除一個供應商；最後一個不許刪——模型配置至少要有一個宿主。")]
	public partial void RemoveProvider(VmProviderEdit Provider);

	[Doc("給指定供應商新增一個空白模型條目。")]
	public partial void AddModel(VmProviderEdit Provider);

	[Doc("移除一個模型條目。")]
	public partial void RemoveModel(VmModelEdit Model);

	[Doc("開啟既有供應商的編輯草稿；一次只允許一張編輯卡，草稿未套用不影響其他 provider。")]
	public partial void BeginEditProvider(VmProviderEdit Provider);

	[Doc("開啟新增供應商的編輯草稿（帶一個空模型列）。")]
	public partial void BeginAddProvider();

	[Doc("要求取消目前供應商編輯；有 dirty 草稿時先確認。")]
	public partial void RequestCancelProviderEdit();

	[Doc("直接丟棄目前供應商編輯草稿並收起編輯卡。")]
	public partial void CancelProviderEdit();

	[Doc("驗證並套用目前供應商編輯草稿（含寫入／清除憑證）；非法值逐欄標示且不提交。")]
	public partial bool ApplyProviderEdit();

	[Doc("要求刪除供應商；先確認，最後一個供應商不許刪。")]
	public partial void RequestDeleteProvider(VmProviderEdit Provider);

	[Doc("確認後刪除供應商並修正斷掉的預設引用。")]
	public partial void DeleteProviderConfirmed(VmProviderEdit Provider);

	[Doc("給編輯草稿新增一個空模型列。")]
	public partial void AddDraftModel(VmProviderEdit Draft);

	[Doc("要求刪除草稿中的模型列；先確認。")]
	public partial void RequestRemoveDraftModel(VmProviderEdit Draft, VmModelEdit Model);

	[Doc("確認後從編輯草稿移除模型列。")]
	public partial void RemoveDraftModelConfirmed(VmProviderEdit Draft, VmModelEdit Model);

	[Doc("設定待確認動作；View 的確認列按 Accept／Decline 呼叫 ConfirmYes／ConfirmNo。")]
	public partial void RequestConfirm(str Message, str AcceptLabel, Action Action);

	[Doc("執行待確認動作。")]
	public partial void ConfirmYes();

	[Doc("取消待確認動作。")]
	public partial void ConfirmNo();

	[Doc("重算預設供應商／模型選項與清單顯示；改名／刪除後修正引用。")]
	private partial void RefreshProviderCollections(bool NormalizeRefs);

	[Doc("重建頁面顯示用供應商列（已套用＋目前草稿）。")]
	private partial void RebuildDisplayProviders();

	[Doc("比較草稿與來源是否 dirty。")]
	private partial bool IsProviderDirty(VmProviderEdit Draft);

	[Doc("建立供應商編輯草稿；Existing 為 null 表示新增。")]
	private static partial VmProviderEdit CloneProviderDraft(VmProviderEdit? Existing, bool IsNew);

	[Doc("把草稿值套回已套用供應商。")]
	private static partial void CopyProviderValues(VmProviderEdit From, VmProviderEdit To);

	[Doc("檢查單一供應商（供 Apply 與 Save 共用）；把錯誤標在對應欄位。")]
	private partial bool ValidateProvider(VmProviderEdit Provider, IList<str> Errors);

	[Doc("檢查草稿金鑰輸入狀態（不能同時清除又輸入新金鑰）。")]
	private partial bool ValidateKeyInput(VmProviderEdit Provider, IList<str> Errors);

	[Doc("把編輯草稿的欄位錯誤清空。")]
	private static partial void ClearProviderErrors(VmProviderEdit Provider);

	[Doc("依供應商名產生預設金鑰引用名（DEEPSEEK_API_KEY 這種形式）。")]
	public static partial str DeriveKeyRef(str ProviderName);

	[Doc("重試載入模型目錄（重新由當前供應商編輯狀態建候選；保留已勾選的路由）。")]
	public partial void RetrySubagentModelCatalog();

	[Doc("異步重試／重載子智能體模型目錄；載入期間設 IsSubagentCatalogLoading。")]
	public partial Task<nil> RefreshSubagentModelCatalogAsync(CT Ct);

	[Doc("收集目前勾選的路由（含已保存但目前不可用的條目）。")]
	private partial IList<SubagentModelRoute> SelectedSubagentRoutes();

	[Doc("由當前 Providers 與保留路由重建候選清單，並更新目錄狀態提示。")]
	private partial void RebuildSubagentCandidates(IList<SubagentModelRoute> KeepRoutes, ProvidersProbeResult? Probe);

	[Doc("勾選變化時通知驗證提示重新計算。")]
	private partial void NotifySubagentSelectionChanged();

	[Doc("檢查供應商名稱：空白或重複都算阻斷保存的錯誤（重複鍵會讓 JSON 出現同鍵物件）。")]
	private partial void ValidateProvidersForSave(IList<str> Errors);

	[Doc("檢查數值欄位；不合法時回警告清單並把對應輸出設為 null（不寫該鍵、保留舊值）。")]
	private partial IList<str> ValidateNumericForSave(out i64? Cw, out i32? Mtp);

	[Doc("把表單值寫入配置並保存；供 `SaveAsync` 與測試共用。")]
	private partial Task<nil> WriteSaveValues(IList<SubagentModelRoute> SelectedRoutes, i64? Cw, i32? Mtp, CT Ct);

	[Doc("解析 `KeysAppCfg.McpServers` 的 JSON；只取名稱，不顯示其餘欄位。")]
	private static partial str ParseMcpServers(obj? Raw);

	[Doc("把編輯模型序列化成 `KeysAppCfg.Providers` 的 JSON（camelCase 鍵，AOT 安全的手寫 writer）。")]
	private static partial IDictionary<str, obj?> SerializeProviders(ObservableCollection<VmProviderEdit> Providers);

	[Doc("目前持久化狀態的快照（供應商、預設引用、其餘欄位與子智能體允許清單）；供 dirty 比較。")]
	private partial str CurrentSnapshot();

	[Doc("由解析出的供應商 profile 建立編輯模型，並把舊明文金鑰遷移到憑證儲存（只遷移不改寫配置）。")]
	private partial VmProviderEdit MkProviderEdit(ProviderProfile P);

	[Doc("一個供應商編輯值的快照；用於比較草稿是否 dirty。")]
	private static partial str ProviderSnapshot(VmProviderEdit P);
}

[Doc("設定頁裡一個供應商的編輯模型；草稿以 SourceProvider 指回已套用條目。")]
public partial class VmProviderEdit : ObservableObject {
	[Doc("供應商名；也是模型引用 `供應商/模型id` 的前綴。")]
	public str Name {
		get;
		set {
			if (SetProperty(ref field, value)) {
				NameError = "";
			}
		}
	} = "";

	[Doc("接口基地址；OpenAI 兼容協議。")]
	public str BaseUrl {
		get;
		set {
			if (SetProperty(ref field, value)) {
				BaseUrlError = "";
			}
		}
	} = "";

	[Doc("舊版明文字段；只在載入舊配置時暫存以遷移到憑證儲存，UI 不顯示也不寫回。")]
	public str ApiKey {
		get;
		set;
	} = "";

	[Doc("金鑰引用名（配置只寫這個，不寫秘密）。")]
	public str CredentialRef {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("該供應商目前是否有已儲存的金鑰（只顯示狀態，不讀秘密值）。")]
	public bool HasStoredKey {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(KeyStatusText));
			}
		}
	}

	[Doc("金鑰狀態文字；只顯示是否已設定，不回顯任何字元。")]
	public str KeyStatusText => HasStoredKey ? Todo.I18n("已設定") : Todo.I18n("未設定");

	[Doc("此次編輯新輸入的金鑰（只寫；留空表示不改）。")]
	public str NewApiKey {
		get;
		set {
			if (SetProperty(ref field, value)) {
				KeyError = "";
			}
		}
	} = "";

	[Doc("是否要求清除已儲存的金鑰。")]
	public bool ClearCredential {
		get;
		set {
			if (SetProperty(ref field, value)) {
				KeyError = "";
			}
		}
	}

	[Doc("顯示名；空串表示用供應商名。")]
	public str DisplayName {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("本供應商的上下文窗口回退值；空串／0 表示用全局鍵。以字串編輯，保存時解析。")]
	public str DefaultContextWindowText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				DefaultContextWindowError = "";
			}
		}
	} = "";

	[Doc("本供應商的模型清單。")]
	public ObservableCollection<VmModelEdit> Models {
		get;
		set;
	} = [];

	[Doc("是否正在以編輯卡顯示；顯示清單中的草稿為 true。")]
	public bool IsEditing { get; set; }

	[Doc("是否為新增中的供應商草稿。")]
	public bool IsNew { get; set; }

	[Doc("草稿對應的已套用供應商；新增草稿為 null。")]
	public VmProviderEdit? SourceProvider { get; set; }

	[Doc("名稱欄位錯誤（空白／重複）。")]
	public str NameError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasNameError));
			}
		}
	} = "";

	[Doc("是否有名稱錯誤。")]
	public bool HasNameError => !str.IsNullOrEmpty(NameError);

	[Doc("基地址欄位錯誤。")]
	public str BaseUrlError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasBaseUrlError));
			}
		}
	} = "";

	[Doc("是否有基地址錯誤。")]
	public bool HasBaseUrlError => !str.IsNullOrEmpty(BaseUrlError);

	[Doc("供應商上下文窗口欄位錯誤。")]
	public str DefaultContextWindowError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasDefaultContextWindowError));
			}
		}
	} = "";

	[Doc("是否有供應商窗口錯誤。")]
	public bool HasDefaultContextWindowError => !str.IsNullOrEmpty(DefaultContextWindowError);

	[Doc("模型清單整體錯誤（例如沒有任何模型／重複 id）。")]
	public str ModelsError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasModelsError));
			}
		}
	} = "";

	[Doc("是否有模型清單錯誤。")]
	public bool HasModelsError => !str.IsNullOrEmpty(ModelsError);

	[Doc("金鑰欄位錯誤。")]
	public str KeyError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasKeyError));
			}
		}
	} = "";

	[Doc("是否有金鑰欄位錯誤。")]
	public bool HasKeyError => !str.IsNullOrEmpty(KeyError);
}

[Doc("設定頁裡一個模型條目的編輯模型。")]
public partial class VmModelEdit : ObservableObject {
	[Doc("模型 id；送給供應商的 `model` 欄位。")]
	public str Id {
		get;
		set {
			if (SetProperty(ref field, value)) {
				IdError = "";
			}
		}
	} = "";

	[Doc("顯示名；空串表示直接顯示 id。")]
	public str Name {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("上下文窗口；空串／0 表示三級回退。以字串編輯，保存時解析。")]
	public str ContextWindowText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				ContextWindowError = "";
			}
		}
	} = "";

	[Doc("是否支援工具調用。")]
	public bool SupportsTools {
		get;
		set;
	} = true;

	[Doc("是否支援圖片輸入。")]
	public bool SupportsImages {
		get;
		set;
	}

	[Doc("是否支援思考內容（reasoning）。")]
	public bool SupportsThinking {
		get;
		set;
	}

	[Doc("模型 id 欄位錯誤（空白／重複）。")]
	public str IdError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasIdError));
			}
		}
	} = "";

	[Doc("是否有模型 id 錯誤。")]
	public bool HasIdError => !str.IsNullOrEmpty(IdError);

	[Doc("模型窗口欄位錯誤。")]
	public str ContextWindowError {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasContextWindowError));
			}
		}
	} = "";

	[Doc("是否有模型窗口錯誤。")]
	public bool HasContextWindowError => !str.IsNullOrEmpty(ContextWindowError);
}

[Doc("""
設定頁裡一個子智能體可選模型的候選列。

*可用性*: 從當前 Providers 編輯清單產生的候選 `IsAvailable=true`；
已保存在配置裡但目前目錄找不到的路由仍保留在清單裡（`IsAvailable=false`），
標示「已保存但目前不可用」且可取消勾選移除（照 dsh）。
""")]
public partial class VmSubagentModelCandidate {
	[Doc("供應商名（路由前綴）。")]
	public str Provider {get;set;} = "";

	[Doc("供應商顯示名；顯示行與路由文字用。")]
	public str ProviderName {get;set;} = "";

	[Doc("模型 id。")]
	public str Model {get;set;} = "";

	[Doc("模型顯示名；缺省時等於 id。")]
	public str ModelName {get;set;} = "";

	[Doc("是否在當前模型目錄中可用。")]
	public bool IsAvailable {get;set;} = true;

	[Doc("顯示行文字：`供應商顯示名 · 供應商/模型`。")]
	public str RouteText {get;set;} = "";

	[Doc("不可用時的提示文字；可用時為空串。")]
	public str AvailabilityText {get;set;} = "";

	[Doc("是否被勾選為允許模型。")]
	public bool Selected {
		get;
		set {
			if (field == value) {
				return;
			}
			field = value;
			SelectionChanged?.Invoke();
		}
	}

	[Doc("勾選變化時回呼 Vm 重新計算驗證提示。")]
	public Action? SelectionChanged {get;set;}
}
