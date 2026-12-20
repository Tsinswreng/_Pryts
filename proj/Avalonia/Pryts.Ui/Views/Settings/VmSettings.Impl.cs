namespace Pryts.Ui.Views.Settings;

using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Pryts.Ui.Views.Main;

// 實現文件：只放 VmSettings 的函數實現，聲明見 VmSettings.cs。
public partial class VmSettings {
	protected partial VmSettings() {
	}

	public partial VmSettings(ILayeredCfgAccessor Cfg) : this(Cfg, null) {
	}

	public partial VmSettings(ILayeredCfgAccessor Cfg, ICredentialStore? Credentials) {
		this.Cfg = Cfg;
		this.Credentials = Credentials;
		LoadFromCfg();
		Init();
	}

	public static partial VmSettings Mk() {
		var Vm = new VmSettings();
		Vm.LoadFromCfg();
		Vm.Init();
		return Vm;
	}

	public static partial VmSettings Mk(ILayeredCfgAccessor Cfg) {
		return new VmSettings(Cfg, null);
	}

	public static partial VmSettings Mk(ILayeredCfgAccessor Cfg, ICredentialStore? Credentials) {
		return new VmSettings(Cfg, Credentials);
	}

	public partial void LoadFromCfg() {
		// 1: 供應商。優先讀新鍵；空時走兼容層（舊全局三鍵合成 default），舊配置照常可編輯。
		var RawProviders = Cfg.Get(KeysAppCfg.Providers);
		var Probe = ModelCatalog.ProbeProviders(RawProviders);
		var Profiles = ModelCatalog.ParseProviders(RawProviders);
		if (Profiles.Count == 0) {
			Profiles = MkCompatProfile();
		}
		Providers.Clear();
		EditingProvider = null;
		foreach (var P in Profiles) {
			Providers.Add(MkProviderEdit(P));
		}
		DefaultProvider = Cfg.Get(KeysAppCfg.DefaultProvider);
		Model = Cfg.Get(KeysAppCfg.Model);

		// 2: 其餘鍵照舊。
		Cwd = Cfg.Get(KeysAppCfg.Cwd);
		var Mode = Cfg.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(Mode, VmMain.PermReadOnly, StringComparison.OrdinalIgnoreCase);
		ContextWindowText = Cfg.Get(KeysAppCfg.ContextWindow).ToString();
		MaxToolParallelText = Cfg.Get(KeysAppCfg.MaxToolParallel).ToString();
		McpServersText = ParseMcpServers(Cfg.Get(KeysAppCfg.McpServers));

		// 3: 子智能體模型選擇。已保存的允許清單即使開關關閉也讀回（保留草稿與勾選）。
		SubagentModelSelectionEnabled = Cfg.Get(KeysAppCfg.SubagentModelSelectionEnabled);
		var SavedRoutes = SubagentModelPolicyJson.ParseRoutes(
			Cfg.Get(KeysAppCfg.SubagentAllowedModels)
		);
		IsSubagentCatalogLoading = false;
		RefreshProviderCollections(true);
		RebuildSubagentCandidates(SavedRoutes, Probe);
		_SavedSnapshot = CurrentSnapshot();
	}

	public partial void RetrySubagentModelCatalog() {
		Fire(RefreshSubagentModelCatalogAsync(default));
	}

	public partial async Task<nil> RefreshSubagentModelCatalogAsync(CT Ct) {
		// 0: 已在載入中就不重入（照 dsh 的 loadCatalog 守衛）。
		if (IsSubagentCatalogLoading) {
			return NIL;
		}
		// 1: 載入中狀態；本地配置目錄雖然同步解析，仍維持這個狀態機以便未來接異步目錄。
		IsSubagentCatalogLoading = true;
		SubagentCatalogError = "";
		SubagentCatalogNotice = "";
		try {
			await Task.Yield();
			Ct.ThrowIfCancellationRequested();
			// 2: 重試以當前供應商編輯狀態為準；保留使用者已勾選的路由（含不可用項）。
			var Keep = SubagentModelCandidates.Count > 0
				? SelectedSubagentRoutes()
				: SubagentModelPolicyJson.ParseRoutes(
					Cfg.Get(KeysAppCfg.SubagentAllowedModels)
				);
			RebuildSubagentCandidates(Keep, null);
		} finally {
			IsSubagentCatalogLoading = false;
		}
		return NIL;
	}

	private partial IList<SubagentModelRoute> SelectedSubagentRoutes() {
		var R = new List<SubagentModelRoute>();
		foreach (var One in SubagentModelCandidates) {
			if (One.Selected) {
				R.Add(new SubagentModelRoute {
					Provider = One.Provider,
					Model = One.Model,
				});
			}
		}
		return R;
	}

	private partial void NotifySubagentSelectionChanged() {
		OnPropertyChanged(nameof(HasSubagentSelectionError));
	}

	private partial void RebuildSubagentCandidates(
		IList<SubagentModelRoute> KeepRoutes
		,ProvidersProbeResult? Probe
	) {
		// 1: 先收斂要保留的勾選路由（精確去重）。
		var Desired = new Dictionary<str, SubagentModelRoute>(StringComparer.Ordinal);
		foreach (var One in KeepRoutes) {
			if (One is null || str.IsNullOrWhiteSpace(One.Provider) || str.IsNullOrWhiteSpace(One.Model)) {
				continue;
			}
			Desired[One.Provider + "\0" + One.Model] = One;
		}

		// 2: 由供應商編輯清單產生可用候選（與保存時 trim 過的名稱一致）。
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		var Next = new List<VmSubagentModelCandidate>();
		var AnyPartialProvider = false;
		foreach (var P in Providers) {
			var PName = P.Name.Trim();
			if (PName.Length == 0) {
				continue;
			}
			if (str.IsNullOrWhiteSpace(P.BaseUrl)) {
				// 有名字但沒有基地址：這個供應商目前不可用，算部分不可用（沒有模型時不算）。
				AnyPartialProvider |= P.Models.Any(M => !str.IsNullOrWhiteSpace(M.Id));
				continue;
			}
			var PDisplay = str.IsNullOrWhiteSpace(P.DisplayName) ? PName : P.DisplayName.Trim();
			foreach (var M in P.Models) {
				var Mid = M.Id.Trim();
				if (Mid.Length == 0) {
					continue;
				}
				var Key = PName + "\0" + Mid;
				if (!Seen.Add(Key)) {
					continue;
				}
				var MName = str.IsNullOrWhiteSpace(M.Name) ? Mid : M.Name.Trim();
				Next.Add(new VmSubagentModelCandidate {
					Provider = PName,
					ProviderName = PDisplay,
					Model = Mid,
					ModelName = MName,
					IsAvailable = true,
					RouteText = $"{PDisplay} · {PName}/{Mid}",
					AvailabilityText = "",
					Selected = Desired.ContainsKey(Key),
					SelectionChanged = NotifySubagentSelectionChanged,
				});
			}
		}

		// 3: 保存了但目前不在目錄裡的路由仍列出（已保存但當前不可用），可取消勾選移除。
		foreach (var Pair in Desired) {
			if (!Seen.Add(Pair.Key)) {
				continue;
			}
			var Route = Pair.Value;
			Next.Add(new VmSubagentModelCandidate {
				Provider = Route.Provider,
				ProviderName = Route.Provider,
				Model = Route.Model,
				ModelName = Route.Model,
				IsAvailable = false,
				RouteText = $"{Route.Provider} · {Route.Provider}/{Route.Model}",
				AvailabilityText = Todo.I18n("已保存但目前不可用"),
				Selected = true,
				SelectionChanged = NotifySubagentSelectionChanged,
			});
		}

		// 4: 換進集合。集合在候選建好前不讓 UI 看到半成品。
		SubagentModelCandidates.Clear();
		foreach (var One in Next) {
			SubagentModelCandidates.Add(One);
		}

		// 5: 目錄狀態：解析失敗優先；部分供應商被跳過次之；完全沒有可用模型再次之。
		SubagentCatalogError = Probe is not null && Probe.Status == EProvidersProbeStatus.Invalid
			? Todo.I18n("模型配置無法解析；請修正後重試。")
			: "";
		var IsPartial = AnyPartialProvider
			|| (Probe is not null
				&& Probe.Status == EProvidersProbeStatus.Ok
				&& Probe.Loaded < Probe.Declared);
		if (!str.IsNullOrEmpty(SubagentCatalogError)) {
			SubagentCatalogNotice = "";
		} else if (IsPartial) {
			SubagentCatalogNotice = Todo.I18n("部分供應商暫時不可用；已保存的選擇仍可移除。");
		} else if (Next.Count == 0) {
			SubagentCatalogNotice = Todo.I18n("當前沒有可用的模型。");
		} else {
			SubagentCatalogNotice = "";
		}
		OnPropertyChanged(nameof(HasSubagentSelectionError));
	}

	[Doc("兼容層：Providers 未配置時，把舊全局三鍵包成一個 default 供應商。")]
	IList<ProviderProfile> MkCompatProfile() {
		var Ctx = ModelCatalog.Load(Cfg);
		// Load 已含兼容合成；攤平前先取供應商清單做不到（Flatten 只給模型），
		// 故這裏自己包：基地址與金鑰讀舊鍵，模型讀舊 Models JSON。
		var Models = ModelCatalog.Parse(Cfg.Get(KeysAppCfg.Models));
		var Profile = new ProviderProfile {
			Name = "default",
			BaseUrl = Cfg.Get(KeysAppCfg.ApiBaseUrl),
			ApiKey = Cfg.Get(KeysAppCfg.ApiKey),
			Models = Models,
		};
		return [Profile];
	}

	private static partial str ParseMcpServers(str Raw) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return Todo.I18n("（無）");
		}

		try {
			using var Doc = JsonDocument.Parse(
				Raw
				,new JsonDocumentOptions {
					AllowTrailingCommas = true,
					CommentHandling = JsonCommentHandling.Skip,
				}
			);

			// 1: 兩種常見形狀都接受：根就是陣列，或 `{ "servers": [...] }`。
			var Root = Doc.RootElement;
			if (Root.ValueKind == JsonValueKind.Object
				&& Root.TryGetProperty("servers", out var Servers)
				&& Servers.ValueKind == JsonValueKind.Array) {
				Root = Servers;
			}
			if (Root.ValueKind != JsonValueKind.Array) {
				return Todo.I18n("配置無法解析");
			}

			// 2: 逐項取名稱；字串項直接當名稱，物件項取 `name`。
			var Names = new List<str>();
			foreach (var Item in Root.EnumerateArray()) {
				str? Name = null;
				if (Item.ValueKind == JsonValueKind.String) {
					Name = Item.GetString();
				} else if (Item.ValueKind == JsonValueKind.Object
					&& Item.TryGetProperty("name", out var NameElem)
					&& NameElem.ValueKind == JsonValueKind.String) {
					Name = NameElem.GetString();
				}
				if (!str.IsNullOrWhiteSpace(Name)) {
					Names.Add(Name!.Trim());
				}
			}
			return Names.Count == 0
				? Todo.I18n("（無）")
				: string.Join("\n", Names);
		} catch (JsonException) {
			return Todo.I18n("配置無法解析");
		}
	}

	public partial void Save() {
		Fire(SaveAsync(default));
	}

	public partial async Task<nil> SaveAsync(CT Ct) {
		try {
			// 1: 沒有可寫源時明確告知；靜默假裝保存成功會讓使用者以為設定生效了。
			if (Cfg.Writable is null) {
				StatusText = Todo.I18n("未就緒：配置沒有可寫源");
				return NIL;
			}

			// 2: 結構性錯誤（名稱空白／重複、開啟模型選擇卻沒有允許模型）整批拒絕保存，
			//    避免寫出重複 JSON 鍵或開關與清單矛盾的配置；錯誤全部列出，不被後續訊息覆蓋。
			var errors = new List<str>();
			if (EditingProvider is not null) {
				errors.Add(Todo.I18n("目前有供應商編輯草稿尚未套用，請先套用或取消"));
			}
			ValidateProvidersForSave(errors);
			// 默認引用必須指向實際存在的供應商／模型（空值表示未指定默認模型，允許）。
			DefaultProviderError = "";
			ModelError = "";
			if (Providers.Count > 0) {
				var Names = Providers.Select(P => P.Name.Trim()).Where(N => N.Length > 0).ToList();
				if (str.IsNullOrWhiteSpace(DefaultProvider) || !Names.Contains(DefaultProvider.Trim(), StringComparer.Ordinal)) {
					DefaultProviderError = Todo.I18n("請選擇清單中存在的默認供應商");
					errors.Add(DefaultProviderError);
				}
			} else if (!str.IsNullOrWhiteSpace(DefaultProvider)) {
				DefaultProviderError = Todo.I18n("目前沒有供應商可作為默認供應商");
				errors.Add(DefaultProviderError);
			}
			if (!str.IsNullOrWhiteSpace(Model) && !ModelOptions.Contains(Model.Trim())) {
				ModelError = Todo.I18n("請選擇清單中存在的默認模型");
				errors.Add(ModelError);
			}
			// 舊明文金鑰沒有憑證儲存可遷移時拒絕存檔，避免默默把明文寫回配置。
			if (Credentials is null && Providers.Any(P => !str.IsNullOrWhiteSpace(P.ApiKey))) {
				errors.Add(Todo.I18n("憑證儲存尚未接上，無法安全保存舊 API 金鑰"));
			}
			var selectedRoutes = SelectedSubagentRoutes();
			if (SubagentModelSelectionEnabled && selectedRoutes.Count == 0) {
				errors.Add(Todo.I18n("已開啟子智能體模型選擇，請至少選擇一個允許的模型"));
			}
			if (errors.Count > 0) {
				StatusText = Todo.I18n("未保存：") + string.Join("；", errors);
				return NIL;
			}

			// 3: 數值欄位不合法只留警告（該鍵不寫、保留舊值），其餘照常保存。
			var warnings = ValidateNumericForSave(out var cw, out var mtp);

			// 4: 寫入並等待保存完成。
			await WriteSaveValues(selectedRoutes, cw, mtp, Ct);

			// 5: 有警告時摘要全部警告；只有完全乾淨才是單純「已保存」。
			StatusText = warnings.Count > 0
				? Todo.I18n("已保存，但：") + string.Join("；", warnings)
				: Todo.I18n("已保存");
			OnSaved?.Invoke();
		} catch (OperationCanceledException) {
			return NIL;
		} catch (Exception Ex) {
			// 存檔失敗（權限、磁碟滿）要在面板上看得見，不可吞掉。
			StatusText = Todo.I18n($"保存失敗：{Ex.Message}");
		}
		return NIL;
	}

	private partial async Task<nil> WriteSaveValues(
		IList<SubagentModelRoute> SelectedRoutes
		,i64? Cw
		,i32? Mtp
		,CT Ct
	) {
		// 1: 供應商清單整體序列化回新鍵；模型選擇開關與允許清單一起寫
		//    （關閉時也寫回勾選清單，實現「已保存的允許清單保留」）。
		Cfg.SetNoSave(KeysAppCfg.Providers, SerializeProviders(Providers));
		Cfg.SetNoSave(KeysAppCfg.DefaultProvider, DefaultProvider.Trim());
		Cfg.SetNoSave(KeysAppCfg.Model, Model.Trim());
		if (Cw is not null) {
			Cfg.SetNoSave(KeysAppCfg.ContextWindow, Cw.Value);
		}
		if (Mtp is not null) {
			// 引擎側小於 1 按 1 處理；配置層原值透傳（鍵 Doc 的行爲語義）。
			Cfg.SetNoSave(KeysAppCfg.MaxToolParallel, Mtp.Value);
		}
		Cfg.SetNoSave(KeysAppCfg.Cwd, Cwd.Trim());
		Cfg.SetNoSave(
			KeysAppCfg.PermMode
			,IsReadOnly ? VmMain.PermReadOnly : VmMain.PermFull
		);
		Cfg.SetNoSave(
			KeysAppCfg.SubagentModelSelectionEnabled
			,SubagentModelSelectionEnabled
		);
		Cfg.SetNoSave(
			KeysAppCfg.SubagentAllowedModels
			,SubagentModelPolicyJson.SerializeRoutes(SelectedRoutes)
		);

		// 2: 等寫盤完成；失敗會拋回 SaveAsync 顯示在面板上。
		await Cfg.Save(Ct);
		_SavedSnapshot = CurrentSnapshot();
		return NIL;
	}

	private partial void ValidateProvidersForSave(IList<str> Errors) {
		foreach (var P in Providers) {
			ValidateProvider(P, Errors);
		}
	}

	private partial IList<str> ValidateNumericForSave(out i64? Cw, out i32? Mtp) {
		var Warnings = new List<str>();
		Cw = null;
		Mtp = null;
		ContextWindowError = "";
		MaxToolParallelError = "";
		if (i64.TryParse(ContextWindowText.Trim(), out var C) && C > 0) {
			Cw = C;
		} else {
			ContextWindowError = Todo.I18n("上下文窗口不是正整數，已保留舊值");
			Warnings.Add(ContextWindowError);
		}
		if (i32.TryParse(MaxToolParallelText.Trim(), out var M)) {
			Mtp = M;
		} else {
			MaxToolParallelError = Todo.I18n("工具並行上限不是整數，已保留舊值");
			Warnings.Add(MaxToolParallelError);
		}
		return Warnings;
	}

	public partial void AddProvider() {
		// 自動取名避開現名；使用者可改。新供應商帶一個空模型，打開就能填。
		var I = Providers.Count + 1;
		while (Providers.Any(P => P.Name == $"provider{I}")) {
			I++;
		}
		Providers.Add(new VmProviderEdit { Name = $"provider{I}" });
	}

	public partial void RemoveProvider(VmProviderEdit Provider) {
		// 最後一個不許刪：模型配置至少要有一個宿主，否則 Save 會寫出空清單。
		if (Providers.Count <= 1) {
			StatusText = Todo.I18n("至少保留一個供應商");
			return;
		}
		Providers.Remove(Provider);
	}

	public partial void AddModel(VmProviderEdit Provider) {
		Provider.Models.Add(new VmModelEdit());
	}

	public partial void RemoveModel(VmModelEdit Model) {
		foreach (var P in Providers) {
			if (P.Models.Remove(Model)) {
				return;
			}
		}
	}

	private static partial str SerializeProviders(System.Collections.ObjectModel.ObservableCollection<VmProviderEdit> Providers) {
		// 手寫 writer 而非反射序列化：AOT 安全、camelCase，且金鑰只寫引用名 apiKeyEnv，永不寫明文 apiKey。
		using var Ms = new MemoryStream();
		using (var W = new Utf8JsonWriter(Ms)) {
			W.WriteStartObject();
			var SeenNames = new HashSet<str>(StringComparer.OrdinalIgnoreCase);
			foreach (var P in Providers) {
				var Name = P.Name.Trim();
				if (Name.Length == 0 || !SeenNames.Add(Name)) {
					continue;
				}
				W.WriteStartObject(Name);
				W.WriteString("baseUrl", P.BaseUrl.Trim());
				if (!str.IsNullOrWhiteSpace(P.CredentialRef)) {
					W.WriteString("apiKeyEnv", P.CredentialRef.Trim());
				}
				if (!str.IsNullOrWhiteSpace(P.DisplayName)) {
					W.WriteString("displayName", P.DisplayName.Trim());
				}
				if (i64.TryParse(P.DefaultContextWindowText.Trim(), out var Dcw) && Dcw > 0) {
					W.WriteNumber("defaultContextWindow", Dcw);
				}
				W.WriteStartArray("models");
				foreach (var M in P.Models) {
					var Id = M.Id.Trim();
					if (Id.Length == 0) {
						continue;
					}
					W.WriteStartObject();
					W.WriteString("id", Id);
					if (!str.IsNullOrWhiteSpace(M.Name)) {
						W.WriteString("name", M.Name.Trim());
					}
					if (i64.TryParse(M.ContextWindowText.Trim(), out var Mcw) && Mcw > 0) {
						W.WriteNumber("contextWindow", Mcw);
					}
					if (!M.SupportsTools) {
						W.WriteBoolean("supportsTools", false);
					}
					if (M.SupportsImages) {
						W.WriteBoolean("supportsImages", true);
					}
					if (M.SupportsThinking) {
						W.WriteBoolean("supportsThinking", true);
					}
					W.WriteEndObject();
				}
				W.WriteEndArray();
				W.WriteEndObject();
			}
			W.WriteEndObject();
		}
		return System.Text.Encoding.UTF8.GetString(Ms.ToArray());
	}
}