//Impl: 聲明見 ModelCatalog.cs。
namespace Pryts.Client.Infra.Cfg;

using System.Text.Json;
using Pryts.Core;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

public static partial class ModelCatalog{

	public static partial IList<ModelEntry> Parse(str Json){
		var R = new List<ModelEntry>();
		if(str.IsNullOrWhiteSpace(Json)){
			return R;
		}

		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Json);
		} catch(JsonException Ex){
			AppLog.Warn(
				$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Models)}` is not valid JSON: {Ex.Message}; "
				+ "the model list is empty."
			);
			return R;
		}

		using(Doc){
			// 1: 根必須是陣列; 其他形狀一律當「未配置」處理, 不讓應用起不來。
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Array){
				AppLog.Warn(
					$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Models)}` must be a JSON array, "
					+ $"but got {Root.ValueKind}; the model list is empty."
				);
				return R;
			}
			// 2: 逐項解析; 壞項跳過, 好項照收——一個壞條目不該拖垮整份清單。
			foreach(var Item in Root.EnumerateArray()){
				if(Item.ValueKind != JsonValueKind.Object){
					AppLog.Warn($"Model list entry is not a JSON object (got {Item.ValueKind}); skipped.");
					continue;
				}
				var Entry = ReadModelEntry(Item);
				if(Entry is not null){
					R.Add(Entry);
				}
			}
		}
		return R;
	}

	public static partial IList<ProviderProfile> ParseProviders(str Json){
		var R = new List<ProviderProfile>();
		if(str.IsNullOrWhiteSpace(Json)){
			return R;
		}

		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Json);
		} catch(JsonException Ex){
			AppLog.Warn(
				$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Providers)}` is not valid JSON: {Ex.Message}; "
				+ "falling back to the legacy single-provider keys."
			);
			return R;
		}

		using(Doc){
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Object){
				AppLog.Warn(
					$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Providers)}` must be a JSON object "
					+ $"(provider name → profile), but got {Root.ValueKind}; falling back to the legacy keys."
				);
				return R;
			}
			foreach(var Prop in Root.EnumerateObject()){
				var Profile = ReadProvider(Prop.Name, Prop.Value);
				if(Profile is not null){
					R.Add(Profile);
				}
			}
		}
		return R;
	}

	public static partial ProvidersProbeResult ProbeProviders(str? Json){
		var R = new ProvidersProbeResult{Status = EProvidersProbeStatus.Empty};
		if(str.IsNullOrWhiteSpace(Json)){
			return R;
		}
		try{
			using var Doc = JsonDocument.Parse(Json!);
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Object){
				R.Status = EProvidersProbeStatus.Invalid;
				return R;
			}
			// 字符串版只做形狀判定: 對象根交對象版統計, 保持兩版計數口徑一致。
			return ProbeProvidersObj(ToValueModel(Root) as IDictionary<str, obj?>);
		}catch(JsonException){
			R.Status = EProvidersProbeStatus.Invalid;
			return R;
		}
	}

	[Doc("JsonElement → 值模型(與 jsonr 讀者解碼後同構); 僅字符串版入口轉接用。")]
	static obj? ToValueModel(JsonElement El){
		switch(El.ValueKind){
			case JsonValueKind.Object:
				var D = new Dictionary<str, obj?>(StringComparer.Ordinal);
				foreach(var P in El.EnumerateObject()){
					D[P.Name] = ToValueModel(P.Value);
				}
				return D;
			case JsonValueKind.Array:
				var L = new List<obj?>();
				foreach(var I in El.EnumerateArray()){
					L.Add(ToValueModel(I));
				}
				return L;
			case JsonValueKind.String:
				return El.GetString();
			case JsonValueKind.Number:
				return El.TryGetInt64(out var Lv) ? Lv : El.GetDouble();
			case JsonValueKind.True:
				return true;
			case JsonValueKind.False:
				return false;
			default:
				return null;
		}
	}

	public static partial ModelCatalogCtx Load(ICfgReader Cfg){
		// Providers/Models 是 KeyNode<obj?>: 用無泛型 TryGet 拿讀者回的原生對象,
		// 不再經字符串與二次解析。
		Cfg.TryGet(KeysAppCfg.Providers, out var ProvidersVal, out _);
		Cfg.TryGet(KeysAppCfg.Models, out var ModelsVal, out _);
		return new ModelCatalogCtx{
			ProvidersObj = ProvidersVal as IDictionary<str, obj?>,
			DefaultProvider = Cfg.Get(KeysAppCfg.DefaultProvider),
			FallbackBaseUrl = Cfg.Get(KeysAppCfg.ApiBaseUrl),
			FallbackApiKey = Cfg.Get(KeysAppCfg.ApiKey),
			FallbackModelsList = ModelsVal as IList<obj?>,
			GlobalContextWindow = Cfg.Get(KeysAppCfg.ContextWindow),
		};
	}

	public static partial IList<ModelEntry> Flatten(ModelCatalogCtx Ctx){
		var R = new List<ModelEntry>();
		foreach(var P in Effective(Ctx)){
			R.AddRange(P.Models);
		}
		return R;
	}

	public static partial ResolvedModel? Resolve(ModelCatalogCtx Ctx, str ModelRef){
		// 0: 空白引用交回調用方(它會先補全局 Model 鍵再來); 這裡只認非空引用。
		if(str.IsNullOrWhiteSpace(ModelRef)){
			return null;
		}
		var Providers = Effective(Ctx);
		if(Providers.Count == 0){
			return null;
		}

		// 1: 「供應商/模型id」是顯式引用: 查不到就明確失敗, 不猜歸屬。
		var Slash = ModelRef.IndexOf('/');
		if(Slash > 0 && Slash < ModelRef.Length - 1){
			var PName = ModelRef[..Slash];
			var Id = ModelRef[(Slash + 1)..];
			var Host = Providers.FirstOrDefault(P => P.Name == PName);
			if(Host is null){
				return null;
			}
			var Hit = Host.Models.FirstOrDefault(M => M.Id == Id);
			return Hit is null ? null : MkResolved(Host, Hit, Ctx.GlobalContextWindow, Ctx.CredentialResolver);
		}

		// 2: 純模型 id: 跨供應商收集命中。
		var Hits = new List<(ProviderProfile P, ModelEntry M)>();
		foreach(var P in Providers){
			foreach(var M in P.Models){
				if(M.Id == ModelRef){
					Hits.Add((P, M));
				}
			}
		}
		if(Hits.Count == 1){
			return MkResolved(Hits[0].P, Hits[0].M, Ctx.GlobalContextWindow, Ctx.CredentialResolver);
		}
		if(Hits.Count > 1){
			// 2.1: 多處命中: 默認供應商優先(它得真的含有該模型), 否則第一個命中。
			var ByDefault = Hits.FirstOrDefault(H => H.P.Name == Ctx.DefaultProvider);
			var Pick = ByDefault.P is null ? Hits[0] : ByDefault;
			return MkResolved(Pick.P, Pick.M, Ctx.GlobalContextWindow, Ctx.CredentialResolver);
		}

		// 3: 零命中: 掛在默認供應商名下原樣透傳——兼容「直接填供應商模型名」的舊用法,
		//    也讓臨時用新模型不需要先改配置。
		var Fallback = FindHost(Providers, Ctx.DefaultProvider)!;
		return MkResolved(Fallback, new ModelEntry{
			Id = ModelRef,
			Provider = Fallback.Name,
		}, Ctx.GlobalContextWindow, Ctx.CredentialResolver);
	}

	[Doc("""
	解析後的供應商清單; Providers 未配置時合成舊式 default 供應商(兼容層)。

	兼容層只在連舊全局基地址都沒有時才落空: 那等於整個應用沒配任何供應商。
	合成清單的條目 Provider 已回填, 與正式清單同一形狀, 消費端不必區分來源。
	""")]
	static IList<ProviderProfile> Effective(ModelCatalogCtx Ctx){
		var Parsed = ParseProvidersObj(Ctx.ProvidersObj);
		if(Parsed.Count > 0){
			return Parsed;
		}
		if(str.IsNullOrWhiteSpace(Ctx.FallbackBaseUrl)){
			return [];
		}
		// 合成 default: 舊三鍵拼一個供應商出來, 舊配置零改動照常工作。
		// *兼容層的思考默認是 true(經 lead 仲裁)*: 舊配置的用戶一直有思考回放
		// (接入層一直回寫 reasoning_content), 「欠聲明不支援」的新條目原則只約束新供應商新條目,
		// 不能反過來砍既有功能——兼容層的目的就是零改動照舊工作。
		// 舊 Models 鍵的條目形狀沒有思考欄位, 這裏統一回填 true; 工具/圖片維持全局默認(真/假)。
		var Models = ParseList(Ctx.FallbackModelsList);
		foreach(var M in Models){
			M.Provider = "default";
			M.SupportsThinking = true;
		}
		return [
			new ProviderProfile{
				Name = "default",
				BaseUrl = Ctx.FallbackBaseUrl,
				ApiKey = Ctx.FallbackApiKey,
				DisplayName = "default",
				Models = Models,
			},
		];
	}

	[Doc("默認供應商: 指名者存在用指名者, 否則清單第一個; 清單空回 null。")]
	static ProviderProfile? FindHost(IList<ProviderProfile> Providers, str DefaultName){
		if(!str.IsNullOrWhiteSpace(DefaultName)){
			var Named = Providers.FirstOrDefault(P => P.Name == DefaultName);
			if(Named is not null){
				return Named;
			}
		}
		return Providers.Count > 0 ? Providers[0] : null;
	}

	[Doc("湊一次解析結果: 窗口走三級回退(條目→供應商→全局鍵), 金鑰允許空(本地網關)。")]
	static ResolvedModel MkResolved(ProviderProfile Host, ModelEntry Entry, i64 GlobalWindow, Func<str, str?>? CredentialResolver){
		var Window = Entry.ContextWindow > 0 ? Entry.ContextWindow
			: Host.DefaultContextWindow > 0 ? Host.DefaultContextWindow
			: GlobalWindow;
		// apiKeyEnv 的引用優先：環境變數或本地憑證儲存由 resolver 決定；
		// 舊明的 apiKey 只作兼容讀取，不會由設定頁再寫出。
		var Key = Host.ApiKey;
		if(!str.IsNullOrWhiteSpace(Host.ApiKeyEnv) && CredentialResolver is not null){
			Key = CredentialResolver(Host.ApiKeyEnv) ?? "";
		}
		return new ResolvedModel{
			Id = Entry.Id,
			Provider = Host.Name,
			BaseUrl = Host.BaseUrl.TrimEnd('/'),
			ApiKey = Key,
			ContextWindow = Window,
			Entry = Entry,
		};
	}

	[Doc("讀一個供應商條目; 名空白或形狀不對回 null(已記警告)。基地址空者跳過——無法服務任何請求。")]
	static ProviderProfile? ReadProvider(str Name, JsonElement Elem){
		if(str.IsNullOrWhiteSpace(Name)){
			AppLog.Warn("Provider entry has an empty name; skipped.");
			return null;
		}
		if(Elem.ValueKind != JsonValueKind.Object){
			AppLog.Warn($"Provider `{Name}` is not a JSON object (got {Elem.ValueKind}); skipped.");
			return null;
		}
		var BaseUrl = ReadStr(Elem, "baseUrl") ?? "";
		if(str.IsNullOrWhiteSpace(BaseUrl)){
			AppLog.Warn($"Provider `{Name}` has no `baseUrl`; skipped. A provider without a base URL cannot serve any request.");
			return null;
		}
		var R = new ProviderProfile{
			Name = Name,
			BaseUrl = BaseUrl,
			ApiKey = ReadStr(Elem, "apiKey") ?? "",
			ApiKeyEnv = ReadStr(Elem, "apiKeyEnv") ?? "",
			DisplayName = ReadStr(Elem, "displayName") ?? "",
			DefaultContextWindow = ReadI64(Elem, "defaultContextWindow") ?? 0,
		};
		// models 可省; 省略或形狀不對當空清單(該供應商只剩透傳語義), 不整個丟棄。
		if(Elem.TryGetProperty("models", out var ModelsEl) && ModelsEl.ValueKind == JsonValueKind.Array){
			foreach(var Item in ModelsEl.EnumerateArray()){
				if(Item.ValueKind != JsonValueKind.Object){
					AppLog.Warn($"Provider `{Name}` has a model entry that is not an object (got {Item.ValueKind}); skipped.");
					continue;
				}
				var Entry = ReadModelEntry(Item);
				if(Entry is not null){
					Entry.Provider = Name;
					R.Models.Add(Entry);
				}
			}
		} else if(Elem.TryGetProperty("models", out var Wrong) && Wrong.ValueKind != JsonValueKind.Null){
			AppLog.Warn($"Provider `{Name}` `models` is not a JSON array (got {Wrong.ValueKind}); treated as empty.");
		}
		return R;
	}

	[Doc("讀一個模型條目; 沒有非空 id 回 null(已記警告)。其餘欄位盡量讀, 讀不到走默認。")]
	static ModelEntry? ReadModelEntry(JsonElement Elem){
		var Id = ReadStr(Elem, "id") ?? "";
		if(Id.Length == 0){
			AppLog.Warn("Model list entry has no `id`; skipped.");
			return null;
		}
		return new ModelEntry{
			Id = Id,
			// 鍵名大小寫不敏感: 配置文件常見 `Id`/`Name`, 程式內部用 `id`/`name`;
			// 大小寫不同就當成沒配置, 使用者只會看到「未配置模型」而查不出原因。
			Name = ReadStr(Elem, "name") ?? "",
			ContextWindow = ReadI64(Elem, "contextWindow") ?? 0,
			SupportsTools = ReadBool(Elem, "supportsTools") ?? true,
			SupportsImages = ReadBool(Elem, "supportsImages") ?? false,
			SupportsThinking = ReadBool(Elem, "supportsThinking") ?? false,
		};
	}

	[Doc("讀字串成員; 不是物件或型別不符時回 null。")]
	static str? ReadStr(JsonElement Obj, str Name){
		if(Obj.ValueKind != JsonValueKind.Object){
			return null;
		}
		// 鍵名大小寫不敏感: 配置文件常見 `Id`/`Name`, 程式內部用 `id`/`name`;
		// 大小寫不同就當成沒配置, 使用者只會看到「未配置模型」而查不出原因。
		foreach(var Prop in Obj.EnumerateObject()){
			if(!str.Equals(Prop.Name, Name, StringComparison.OrdinalIgnoreCase)){
				continue;
			}
			return Prop.Value.ValueKind == JsonValueKind.String ? Prop.Value.GetString() : null;
		}
		return null;
	}

	[Doc("讀整數成員; 缺席或型別不符回 null(呼叫方自行給默認)。")]
	static i64? ReadI64(JsonElement Obj, str Name){
		if(Obj.ValueKind != JsonValueKind.Object){
			return null;
		}
		foreach(var Prop in Obj.EnumerateObject()){
			if(!str.Equals(Prop.Name, Name, StringComparison.OrdinalIgnoreCase)){
				continue;
			}
			return Prop.Value.ValueKind == JsonValueKind.Number && Prop.Value.TryGetInt64(out var V)
				? V : null;
		}
		return null;
	}

	[Doc("讀布林成員; 缺席或型別不符回 null(呼叫方自行給默認)。")]
	static bool? ReadBool(JsonElement Obj, str Name){
		if(Obj.ValueKind != JsonValueKind.Object){
			return null;
		}
		foreach(var Prop in Obj.EnumerateObject()){
			if(!str.Equals(Prop.Name, Name, StringComparison.OrdinalIgnoreCase)){
				continue;
			}
			return Prop.Value.ValueKind switch{
				JsonValueKind.True => true,
				JsonValueKind.False => false,
				_ => null,
			};
		}
		return null;
	}

	// ── 對象版(原生字典/清單)入口與工具 ──
	// 配置鍵改爲 KeyNode<obj?> 後, 讀者直接回 IDictionary/IList(jsonr 解碼的值模型),
	// 不再經字符串與 JsonDocument 二次解析。以下工具與 JsonElement 版語義一一對應:
	// 鍵名大小寫不敏感、壞項跳過記警告、缺席回 null 由呼叫方給默認。

	public static partial IList<ModelEntry> ParseList(IList<obj?>? List){
		var R = new List<ModelEntry>();
		if(List is null){
			return R;
		}
		foreach(var Item in List){
			if(Item is not IDictionary<str, obj?> Obj){
				AppLog.Warn($"Model list entry is not an object (got {Item?.GetType().Name ?? "null"}); skipped.");
				continue;
			}
			var Entry = ReadModelEntryObj(Obj);
			if(Entry is not null){
				R.Add(Entry);
			}
		}
		return R;
	}

	public static partial IList<ProviderProfile> ParseProvidersObj(IDictionary<str, obj?>? Obj){
		var R = new List<ProviderProfile>();
		if(Obj is null || Obj.Count == 0){
			return R;
		}
		foreach(var (Name, Value) in Obj){
			var Profile = ReadProviderObj(Name, Value);
			if(Profile is not null){
				R.Add(Profile);
			}
		}
		return R;
	}

	public static partial ProvidersProbeResult ProbeProvidersObj(IDictionary<str, obj?>? Obj){
		var R = new ProvidersProbeResult{Status = EProvidersProbeStatus.Empty};
		// 配了值但根本不是物件字典(字符串/清單/標量): 壞配置, 報 Invalid——
		// 值模型下「壞 JSON」的等價形態(jsonr 讀者解碼成功但形狀錯)。
		if(Obj is null){
			return R;
		}
		var Declared = 0;
		var Loaded = 0;
		foreach(var (Name, Value) in Obj){
			if(str.IsNullOrWhiteSpace(Name)){
				continue;
			}
			Declared++;
			if(Value is not IDictionary<str, obj?>){
				// 供應商的值不是物件: 這一項壞了, 整體按 Invalid 口徑走(部分壞=不可解析)。
				R.Status = EProvidersProbeStatus.Invalid;
				return R;
			}
			if((Value as IDictionary<str, obj?>)! is { } Fields
				&& DictTryGet(Fields, "baseUrl") is str BaseUrl
				&& !str.IsNullOrWhiteSpace(BaseUrl)){
				Loaded++;
			}
		}
		R.Declared = Declared;
		R.Loaded = Loaded;
		R.Status = Declared == 0 ? EProvidersProbeStatus.Empty : EProvidersProbeStatus.Ok;
		return R;
	}


	[Doc("對象版: 讀一個供應商條目; 語義同 JsonElement 版(名空白/形狀不對/缺 baseUrl 跳過並記警告)。")]
	static ProviderProfile? ReadProviderObj(str Name, obj? Value){
		if(str.IsNullOrWhiteSpace(Name)){
			AppLog.Warn("Provider entry has an empty name; skipped.");
			return null;
		}
		if(Value is not IDictionary<str, obj?> Fields){
			AppLog.Warn($"Provider `{Name}` is not an object (got {Value?.GetType().Name ?? "null"}); skipped.");
			return null;
		}
		if(DictTryGet(Fields, "baseUrl") is not str BaseUrl || str.IsNullOrWhiteSpace(BaseUrl)){
			AppLog.Warn($"Provider `{Name}` has no `baseUrl`; skipped. A provider without a base URL cannot serve any request.");
			return null;
		}
		var R = new ProviderProfile{
			Name = Name,
			BaseUrl = BaseUrl,
			ApiKey = DictTryGet(Fields, "apiKey") as str ?? "",
			ApiKeyEnv = DictTryGet(Fields, "apiKeyEnv") as str ?? "",
			DisplayName = DictTryGet(Fields, "displayName") as str ?? "",
			DefaultContextWindow = DictI64(Fields, "defaultContextWindow"),
		};
		// models 可省; 省略或形狀不對當空清單(該供應商只剩透傳語義), 不整個丟棄。
		if(DictTryGet(Fields, "models") is IList<obj?> ModelsList){
			foreach(var Item in ModelsList){
				if(Item is not IDictionary<str, obj?> Obj){
					AppLog.Warn($"Provider `{Name}` has a model entry that is not an object (got {Item?.GetType().Name ?? "null"}); skipped.");
					continue;
				}
				var Entry = ReadModelEntryObj(Obj);
				if(Entry is not null){
					Entry.Provider = Name;
					R.Models.Add(Entry);
				}
			}
		}
		return R;
	}

	[Doc("對象版: 讀一個模型條目; 沒有非空 id 回 null(已記警告), 其餘欄位盡量讀。")]
	static ModelEntry? ReadModelEntryObj(IDictionary<str, obj?> Obj){
		if(DictTryGet(Obj, "id") is not str Id || Id.Length == 0){
			AppLog.Warn("Model list entry has no `id`; skipped.");
			return null;
		}
		return new ModelEntry{
			Id = Id,
			Name = DictTryGet(Obj, "name") as str ?? "",
			ContextWindow = DictI64(Obj, "contextWindow"),
			SupportsTools = DictTryGet(Obj, "supportsTools") as bool? ?? true,
			SupportsImages = DictTryGet(Obj, "supportsImages") as bool? ?? false,
			SupportsThinking = DictTryGet(Obj, "supportsThinking") as bool? ?? false,
		};
	}

	[Doc("對象版取整數成員: i64 直接用, f64/字符串可解析者也接受; 其餘回 0(由呼叫方給默認)。")]
	static i64 DictI64(IDictionary<str, obj?> Obj, str Name){
		var V = DictTryGet(Obj, Name);
		if(V is i64 L){ return L; }
		if(V is f64 D){ return (i64)D; }
		if(V is str S && i64.TryParse(S, out var P)){ return P; }
		return 0;
	}

	[Doc($"""
	對象版取成員: 鍵名大小寫不敏感(與 JsonElement 版同一理由)。
	jsonr 解碼的值模型: 字串是 str、整數是 i64、布林是 bool;
	型別不對時回 null, 由呼叫方按缺席處理。
	""")]
	static obj? DictTryGet(IDictionary<str, obj?> Obj, str Name){
		foreach(var (K, V) in Obj){
			if(str.Equals(K, Name, StringComparison.OrdinalIgnoreCase)){
				return V;
			}
		}
		return null;
	}
}
