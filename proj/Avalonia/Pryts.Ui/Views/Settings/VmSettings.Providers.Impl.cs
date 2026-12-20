namespace Pryts.Ui.Views.Settings;

using System.Text;
using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;

// 實現文件：模型供應商列的編輯草稿、確認、驗證與相依引用修正。
public partial class VmSettings {

	private partial str CurrentSnapshot() {
		var Sb = new StringBuilder();
		Sb.Append(SerializeProviders(Providers));
		Sb.Append('\u001e').Append(DefaultProvider.Trim());
		Sb.Append('\u001e').Append(Model.Trim());
		Sb.Append('\u001e').Append(Cwd.Trim());
		Sb.Append('\u001e').Append(ContextWindowText.Trim());
		Sb.Append('\u001e').Append(MaxToolParallelText.Trim());
		Sb.Append('\u001e').Append(IsReadOnly ? "readonly" : "full");
		Sb.Append('\u001e').Append(SubagentModelSelectionEnabled ? "1" : "0");
		foreach (var Route in SelectedSubagentRoutes()) {
			Sb.Append('\u001f').Append(Route.Provider).Append('\0').Append(Route.Model);
		}
		return Sb.ToString();
	}

	private static partial str ProviderSnapshot(VmProviderEdit P) {
		var Sb = new StringBuilder();
		Sb.Append(P.Name.Trim()).Append('\u001e')
			.Append(P.BaseUrl.Trim()).Append('\u001e')
			.Append(P.DisplayName.Trim()).Append('\u001e')
			.Append(P.DefaultContextWindowText.Trim()).Append('\u001e')
			.Append(P.CredentialRef.Trim()).Append('\u001e')
			.Append(P.HasStoredKey ? "1" : "0").Append('\u001e')
			.Append(P.ApiKey.Trim()).Append('\u001e')
			.Append(P.NewApiKey).Append('\u001e')
			.Append(P.ClearCredential ? "1" : "0");
		foreach (var M in P.Models) {
			Sb.Append('\u001f').Append(M.Id.Trim()).Append('\u001e')
				.Append(M.Name.Trim()).Append('\u001e')
				.Append(M.ContextWindowText.Trim()).Append('\u001e')
				.Append(M.SupportsTools ? "1" : "0")
				.Append(M.SupportsImages ? "1" : "0")
				.Append(M.SupportsThinking ? "1" : "0");
		}
		return Sb.ToString();
	}

	private partial VmProviderEdit MkProviderEdit(ProviderProfile P) {
		var RefName = (P.ApiKeyEnv ?? "").Trim();
		var Legacy = (P.ApiKey ?? "").Trim();
		if (RefName.Length == 0 && Legacy.Length > 0) {
			RefName = DeriveKeyRef(P.Name.Trim());
		}
		var HasKey = false;
		if (Credentials is not null) {
			if (RefName.Length > 0) {
				// 舊配置的明文 apiKey 只在這裡遷移到 Data/credentials.json，配置檔案要等 Save 才清掉。
				if (!Credentials.Has(RefName) && Legacy.Length > 0) {
					Credentials.Set(RefName, Legacy);
				}
				HasKey = Credentials.Has(RefName);
			}
			Legacy = "";
		} else {
			HasKey = Legacy.Length > 0;
		}
		var Edit = new VmProviderEdit {
			Name = P.Name,
			BaseUrl = P.BaseUrl,
			DisplayName = P.DisplayName,
			DefaultContextWindowText = P.DefaultContextWindow > 0 ? P.DefaultContextWindow.ToString() : "",
			CredentialRef = RefName,
			HasStoredKey = HasKey,
			ApiKey = Legacy,
		};
		foreach (var M in P.Models) {
			Edit.Models.Add(new VmModelEdit {
				Id = M.Id,
				Name = M.Name,
				ContextWindowText = M.ContextWindow > 0 ? M.ContextWindow.ToString() : "",
				SupportsTools = M.SupportsTools,
				SupportsImages = M.SupportsImages,
				SupportsThinking = M.SupportsThinking,
			});
		}
		return Edit;
	}

	private static void ClearModelErrors(VmModelEdit M) {
		M.IdError = "";
		M.ContextWindowError = "";
	}

	private static partial void ClearProviderErrors(VmProviderEdit Provider) {
		Provider.NameError = "";
		Provider.BaseUrlError = "";
		Provider.DefaultContextWindowError = "";
		Provider.ModelsError = "";
		Provider.KeyError = "";
		foreach (var M in Provider.Models) {
			ClearModelErrors(M);
		}
	}

	private static partial VmProviderEdit CloneProviderDraft(VmProviderEdit? Existing, bool IsNew) {
		if (IsNew || Existing is null) {
			var NewDraft = new VmProviderEdit {
				IsEditing = true,
				IsNew = true,
				SourceProvider = null,
			};
			NewDraft.Models.Add(new VmModelEdit());
			return NewDraft;
		}
		var Draft = new VmProviderEdit {
			IsEditing = true,
			IsNew = false,
			SourceProvider = Existing,
			Name = Existing.Name,
			BaseUrl = Existing.BaseUrl,
			DisplayName = Existing.DisplayName,
			DefaultContextWindowText = Existing.DefaultContextWindowText,
			CredentialRef = Existing.CredentialRef,
			HasStoredKey = Existing.HasStoredKey,
			// 不把已存秘密帶進編輯草稿；NewApiKey 初始必為空（留空＝不改）。
			ApiKey = Existing.ApiKey,
			NewApiKey = "",
			ClearCredential = false,
		};
		foreach (var M in Existing.Models) {
			Draft.Models.Add(new VmModelEdit {
				Id = M.Id,
				Name = M.Name,
				ContextWindowText = M.ContextWindowText,
				SupportsTools = M.SupportsTools,
				SupportsImages = M.SupportsImages,
				SupportsThinking = M.SupportsThinking,
			});
		}
		return Draft;
	}

	private static partial void CopyProviderValues(VmProviderEdit From, VmProviderEdit To) {
		To.Name = From.Name.Trim();
		To.BaseUrl = From.BaseUrl.Trim();
		To.DisplayName = From.DisplayName.Trim();
		To.DefaultContextWindowText = From.DefaultContextWindowText.Trim();
		To.CredentialRef = From.CredentialRef.Trim();
		To.HasStoredKey = From.HasStoredKey;
		To.ApiKey = From.ApiKey;
		To.NewApiKey = "";
		To.ClearCredential = false;
		To.IsEditing = false;
		To.IsNew = false;
		To.SourceProvider = null;
		To.Models.Clear();
		foreach (var M in From.Models) {
			To.Models.Add(new VmModelEdit {
				Id = M.Id.Trim(),
				Name = M.Name.Trim(),
				ContextWindowText = M.ContextWindowText.Trim(),
				SupportsTools = M.SupportsTools,
				SupportsImages = M.SupportsImages,
				SupportsThinking = M.SupportsThinking,
			});
		}
		ClearProviderErrors(To);
	}

	private partial bool IsProviderDirty(VmProviderEdit Draft) {
		if (Draft.IsNew || Draft.SourceProvider is null) {
			var Blank = new VmProviderEdit();
			Blank.Models.Add(new VmModelEdit());
			return ProviderSnapshot(Draft) != ProviderSnapshot(Blank);
		}
		return ProviderSnapshot(Draft) != ProviderSnapshot(Draft.SourceProvider);
	}

	private partial void RebuildDisplayProviders() {
		DisplayProviders.Clear();
		var HasDraft = EditingProvider is not null;
		var AddedDraft = false;
		foreach (var P in Providers) {
			if (HasDraft && ReferenceEquals(EditingProvider!.SourceProvider, P)) {
				DisplayProviders.Add(EditingProvider!);
				AddedDraft = true;
			} else {
				DisplayProviders.Add(P);
			}
		}
		if (HasDraft && !AddedDraft) {
			DisplayProviders.Add(EditingProvider!);
		}
		OnPropertyChanged(nameof(HasEditingProvider));
		OnPropertyChanged(nameof(HasUnsavedChanges));
	}

	private partial void RefreshProviderCollections(bool NormalizeRefs) {
		DefaultProviderOptions.Clear();
		ModelOptions.Clear();
		foreach (var P in Providers) {
			if (P.IsEditing || P.IsNew) {
				continue;
			}
			var Name = P.Name.Trim();
			if (Name.Length == 0) {
				continue;
			}
			DefaultProviderOptions.Add(Name);
			foreach (var M in P.Models) {
				var Id = M.Id.Trim();
				if (Id.Length > 0) {
					ModelOptions.Add($"{Name}/{Id}");
				}
			}
		}
		if (NormalizeRefs) {
			// 舊配置的純模型 id 先按供應商清單解析成 `供應商/模型id`，只在唯一／默認供應商命中時正規化。
			var CurrentModel = (Model ?? "").Trim();
			if (CurrentModel.Length > 0 && !CurrentModel.Contains('/') && !ModelOptions.Contains(CurrentModel)) {
				var Hits = new List<str>();
				foreach (var P in Providers) {
					if (P.IsEditing || P.IsNew) {
						continue;
					}
					var PName = P.Name.Trim();
					if (PName.Length == 0) {
						continue;
					}
					foreach (var M in P.Models) {
						if (M.Id.Trim() == CurrentModel) {
							Hits.Add($"{PName}/{CurrentModel}");
						}
					}
				}
				if (Hits.Count > 0) {
					var Def = (DefaultProvider ?? "").Trim();
					Model = Hits.FirstOrDefault(H => H.StartsWith(Def + "/", StringComparison.Ordinal)) ?? Hits[0];
				}
			}
			if (DefaultProviderOptions.Count == 0) {
				DefaultProvider = "";
			} else if (str.IsNullOrWhiteSpace(DefaultProvider) || !DefaultProviderOptions.Contains(DefaultProvider.Trim())) {
				DefaultProvider = DefaultProviderOptions[0];
			}
			if (ModelOptions.Count == 0) {
				Model = "";
			} else if (str.IsNullOrWhiteSpace(Model) || !ModelOptions.Contains(Model.Trim())) {
				Model = ModelOptions[0];
			}
		}
		RebuildDisplayProviders();
	}

	public partial void BeginEditProvider(VmProviderEdit Provider) {
		if (EditingProvider is not null) {
			StatusText = Todo.I18n("已有一張供應商編輯卡開啟，請先套用或取消");
			return;
		}
		if (!Providers.Contains(Provider)) {
			return;
		}
		EditingProvider = CloneProviderDraft(Provider, false);
		RebuildDisplayProviders();
		StatusText = Todo.I18n("編輯供應商；未套用的草稿不會改動其他供應商");
	}

	public partial void BeginAddProvider() {
		if (EditingProvider is not null) {
			StatusText = Todo.I18n("已有一張供應商編輯卡開啟，請先套用或取消");
			return;
		}
		EditingProvider = CloneProviderDraft(null, true);
		RebuildDisplayProviders();
		StatusText = Todo.I18n("新增供應商；套用前不會寫入配置");
	}

	public partial void RequestCancelProviderEdit() {
		if (EditingProvider is null) {
			return;
		}
		if (EditingProviderDirty) {
			RequestConfirm(
				Todo.I18n("供應商編輯尚未套用，確定放棄這些變更？")
				,Todo.I18n("放棄變更")
				,CancelProviderEdit
			);
			return;
		}
		CancelProviderEdit();
	}

	public partial void CancelProviderEdit() {
		if (EditingProvider is null) {
			return;
		}
		EditingProvider = null;
		RebuildDisplayProviders();
		StatusText = Todo.I18n("已取消供應商編輯");
	}

	private partial bool ValidateKeyInput(VmProviderEdit Provider, IList<str> Errors) {
		Provider.KeyError = "";
		if (Provider.ClearCredential && !str.IsNullOrWhiteSpace(Provider.NewApiKey)) {
			Provider.KeyError = Todo.I18n("不可同時清除與輸入新金鑰");
		} else if (!str.IsNullOrWhiteSpace(Provider.NewApiKey)
			&& (Provider.NewApiKey.Contains('\n') || Provider.NewApiKey.Contains('\r') || Provider.NewApiKey.Contains('\0'))) {
			Provider.KeyError = Todo.I18n("金鑰不可包含換行或控制字元");
		} else if (!str.IsNullOrEmpty(Provider.NewApiKey) && str.IsNullOrWhiteSpace(Provider.NewApiKey)) {
			Provider.KeyError = Todo.I18n("金鑰不可只有空白");
		} else if (Credentials is null
			&& (!str.IsNullOrWhiteSpace(Provider.NewApiKey)
				|| Provider.ClearCredential
				|| !str.IsNullOrWhiteSpace(Provider.ApiKey))) {
			Provider.KeyError = Todo.I18n("憑證儲存尚未接上，無法保存金鑰");
		}
		if (str.IsNullOrEmpty(Provider.KeyError)) {
			return true;
		}
		Errors.Add(Provider.KeyError);
		return false;
	}

	private partial bool ValidateProvider(VmProviderEdit Provider, IList<str> Errors) {
		ClearProviderErrors(Provider);
		var Before = Errors.Count;

		var Name = Provider.Name.Trim();
		if (Name.Length == 0) {
			Provider.NameError = Todo.I18n("請填供應商名");
		} else {
			var Dup = Providers.Any(Other =>
				!ReferenceEquals(Other, Provider)
				&& !ReferenceEquals(Other, Provider.SourceProvider)
				&& string.Equals(Other.Name.Trim(), Name, StringComparison.OrdinalIgnoreCase));
			if (Dup) {
				Provider.NameError = Todo.I18n($"供應商名稱重複：{Name}");
			}
		}
		if (!str.IsNullOrEmpty(Provider.NameError)) {
			Errors.Add(Provider.NameError);
		}

		var Url = Provider.BaseUrl.Trim();
		if (Url.Length == 0) {
			Provider.BaseUrlError = Todo.I18n("請填接口基地址");
		} else if (!Uri.TryCreate(Url, UriKind.Absolute, out var Parsed)
			|| (Parsed.Scheme != Uri.UriSchemeHttp && Parsed.Scheme != Uri.UriSchemeHttps)
			|| str.IsNullOrWhiteSpace(Parsed.Host)) {
			Provider.BaseUrlError = Todo.I18n("基地址必須是有效的 http／https URL");
		}
		if (!str.IsNullOrEmpty(Provider.BaseUrlError)) {
			Errors.Add(Provider.BaseUrlError);
		}

		var DcwText = Provider.DefaultContextWindowText.Trim();
		if (DcwText.Length > 0 && (!i64.TryParse(DcwText, out var Dcw) || Dcw <= 0)) {
			Provider.DefaultContextWindowError = Todo.I18n("供應商上下文窗口必須是正整數或留空");
			Errors.Add(Provider.DefaultContextWindowError);
		}

		if (Provider.Models.Count == 0) {
			Provider.ModelsError = Todo.I18n("至少需要一個模型");
			Errors.Add(Provider.ModelsError);
		}
		var SeenIds = new HashSet<str>(StringComparer.OrdinalIgnoreCase);
		var RowErrors = 0;
		foreach (var M in Provider.Models) {
			ClearModelErrors(M);
			var Id = M.Id.Trim();
			if (Id.Length == 0) {
				M.IdError = Todo.I18n("請填模型 id");
			} else if (!SeenIds.Add(Id)) {
				M.IdError = Todo.I18n($"模型 id 重複：{Id}");
			}
			if (!str.IsNullOrEmpty(M.IdError)) {
				Errors.Add(M.IdError);
				RowErrors++;
			}
			var CwText = M.ContextWindowText.Trim();
			if (CwText.Length > 0 && (!i64.TryParse(CwText, out var Mcw) || Mcw <= 0)) {
				M.ContextWindowError = Todo.I18n("模型上下文窗口必須是正整數或留空");
				Errors.Add(M.ContextWindowError);
				RowErrors++;
			}
		}
		if (RowErrors > 0 && str.IsNullOrEmpty(Provider.ModelsError)) {
			Provider.ModelsError = Todo.I18n("請修正模型清單中標示的欄位");
		}
		ValidateKeyInput(Provider, Errors);
		return Errors.Count == Before;
	}

	public partial bool ApplyProviderEdit() {
		var Draft = EditingProvider;
		if (Draft is null) {
			return false;
		}
		var Errors = new List<str>();
		if (!ValidateProvider(Draft, Errors)) {
			StatusText = Todo.I18n("未套用：") + string.Join(Todo.I18n("；"), Errors.Distinct());
			return false;
		}
		try {
			if (Credentials is not null) {
				if (!str.IsNullOrWhiteSpace(Draft.NewApiKey)) {
					var RefName = str.IsNullOrWhiteSpace(Draft.CredentialRef)
						? DeriveKeyRef(Draft.Name.Trim())
						: Draft.CredentialRef.Trim();
					Credentials.Set(RefName, Draft.NewApiKey.Trim());
					Draft.CredentialRef = RefName;
					Draft.HasStoredKey = true;
				}
				if (Draft.ClearCredential) {
					if (!str.IsNullOrWhiteSpace(Draft.CredentialRef)) {
						Credentials.Remove(Draft.CredentialRef.Trim());
					}
					Draft.CredentialRef = "";
					Draft.HasStoredKey = false;
				}
				Draft.ApiKey = "";
			}
			Draft.NewApiKey = "";
			Draft.ClearCredential = false;
		} catch (Exception Ex) {
			Draft.KeyError = Todo.I18n($"憑證儲存寫入失敗：{Ex.Message}");
			StatusText = Todo.I18n("未套用：") + Draft.KeyError;
			return false;
		}

		var Source = Draft.SourceProvider;
		var OldName = Source?.Name.Trim() ?? "";
		var OldModelIds = Source?.Models.Select(M => M.Id.Trim()).ToList() ?? [];
		if (Draft.IsNew || Source is null) {
			var Saved = new VmProviderEdit();
			CopyProviderValues(Draft, Saved);
			Providers.Add(Saved);
		} else {
			CopyProviderValues(Draft, Source);
			if (OldName.Length > 0 && !string.Equals(OldName, Source.Name, StringComparison.Ordinal)) {
				if (string.Equals(DefaultProvider.Trim(), OldName, StringComparison.Ordinal)) {
					DefaultProvider = Source.Name;
				}
				if (Model.StartsWith(OldName + "/", StringComparison.Ordinal)) {
					Model = Source.Name + Model[OldName.Length..];
				}
			}
			// 模型 id 在同一列改名：更新仍指向舊 id 的默認模型；若該模型被刪掉則交由下面統一回退。
			if (Model.StartsWith(Source.Name + "/", StringComparison.Ordinal)) {
				var OldId = Model[(Source.Name.Length + 1)..];
				if (!Source.Models.Any(M => M.Id.Trim() == OldId)) {
					var Index = OldModelIds.IndexOf(OldId);
					if (Index >= 0 && Index < Source.Models.Count) {
						var NewId = Source.Models[Index].Id.Trim();
						if (NewId.Length > 0) {
							Model = $"{Source.Name}/{NewId}";
						}
					}
				}
			}
		}
		EditingProvider = null;
		RefreshProviderCollections(true);
		var KeepRoutes = SelectedSubagentRoutes();
		RebuildSubagentCandidates(KeepRoutes, null);
		StatusText = Todo.I18n("已套用供應商變更（尚未保存）");
		OnPropertyChanged(nameof(HasUnsavedChanges));
		return true;
	}

	public partial void RequestDeleteProvider(VmProviderEdit Provider) {
		if (Provider.IsNew || Provider.SourceProvider is null) {
			RequestConfirm(
				Todo.I18n("確定放棄這個尚未套用的新供應商？")
				,Todo.I18n("放棄")
				,CancelProviderEdit
			);
			return;
		}
		if (Providers.Count <= 1) {
			StatusText = Todo.I18n("至少保留一個供應商");
			return;
		}
		RequestConfirm(
			Todo.I18n($"確定刪除供應商「{Provider.SourceProvider.Name.Trim()}」？")
			,Todo.I18n("刪除")
			,() => DeleteProviderConfirmed(Provider));
	}

	public partial void DeleteProviderConfirmed(VmProviderEdit Provider) {
		var Target = Provider.SourceProvider ?? Provider;
		if (!Providers.Contains(Target)) {
			if (ReferenceEquals(EditingProvider, Provider)) {
				CancelProviderEdit();
			}
			return;
		}
		if (Providers.Count <= 1) {
			StatusText = Todo.I18n("至少保留一個供應商");
			return;
		}
		var RemovedName = Target.Name.Trim();
		Providers.Remove(Target);
		if (EditingProvider is not null
			&& (ReferenceEquals(EditingProvider, Provider)
				|| ReferenceEquals(EditingProvider.SourceProvider, Target))) {
			EditingProvider = null;
		}
		RefreshProviderCollections(true);
		RebuildSubagentCandidates(
			SelectedSubagentRoutes().Where(R => !string.Equals(R.Provider, RemovedName, StringComparison.Ordinal)).ToList()
			,null
		);
		StatusText = Todo.I18n("已刪除供應商（尚未保存）");
		OnPropertyChanged(nameof(HasUnsavedChanges));
	}

	public partial void AddDraftModel(VmProviderEdit Draft) {
		Draft.Models.Add(new VmModelEdit());
	}

	public partial void RequestRemoveDraftModel(VmProviderEdit Draft, VmModelEdit Model) {
		if (!Draft.Models.Contains(Model)) {
			return;
		}
		RequestConfirm(
			Todo.I18n("確定刪除此模型？")
			,Todo.I18n("刪除")
			,() => RemoveDraftModelConfirmed(Draft, Model));
	}

	public partial void RemoveDraftModelConfirmed(VmProviderEdit Draft, VmModelEdit Model) {
		if (Draft.Models.Remove(Model)) {
			StatusText = Todo.I18n("已從草稿移除模型（尚未套用）");
		}
	}

	public partial void RequestConfirm(str Message, str AcceptLabel, Action Action) {
		ConfirmMessage = Message;
		ConfirmAcceptLabel = AcceptLabel;
		_ConfirmAction = Action;
	}

	public partial void ConfirmYes() {
		var Action = _ConfirmAction;
		_ConfirmAction = null;
		ConfirmMessage = "";
		ConfirmAcceptLabel = "";
		Action?.Invoke();
		OnPropertyChanged(nameof(HasUnsavedChanges));
	}

	public partial void ConfirmNo() {
		_ConfirmAction = null;
		ConfirmMessage = "";
		ConfirmAcceptLabel = "";
	}

	public static partial str DeriveKeyRef(str ProviderName) {
		var Sb = new StringBuilder();
		foreach (var Ch in ProviderName.Trim().ToUpperInvariant()) {
			if ((Ch >= 'A' && Ch <= 'Z') || (Ch >= '0' && Ch <= '9')) {
				Sb.Append(Ch);
			} else if (Sb.Length > 0 && Sb[^1] != '_') {
				Sb.Append('_');
			}
		}
		var Stem = Sb.ToString().Trim('_');
		if (Stem.Length == 0) {
			Stem = "PROVIDER";
		}
		return Stem + "_API_KEY";
	}
}
