//Impl: 聲明見 SubagentModelPolicyCodec.cs。
namespace Pryts.Core.Agent;

using System.Text;
using System.Text.Json;
using Pryts.Core.Session;

public static partial class SubagentModelPolicyJson{
	public static partial IList<SubagentModelRoute> ParseRoutes(str? Json){
		var R = new List<SubagentModelRoute>();
		if(str.IsNullOrWhiteSpace(Json)){
			return R;
		}

		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Json!);
		}catch(JsonException Ex){
			AppLog.Warn($"Subagent allowed-model JSON is not valid: {Ex.Message}; treating as empty.");
			return R;
		}

		using(Doc){
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Array){
				AppLog.Warn(
					"The subagent allowed-model setting must be a JSON array of {provider, model}; "
					+ $"got {Root.ValueKind}; treating as empty."
				);
				return R;
			}
			var Seen = new HashSet<str>(StringComparer.Ordinal);
			foreach(var Item in Root.EnumerateArray()){
				var Route = ReadRoute(Item);
				if(Route is null){
					continue;
				}
				if(Seen.Add(MkKey(Route))){
					R.Add(Route);
				}
			}
		}
		return R;
	}

	public static partial str SerializeRoutes(IList<SubagentModelRoute> Routes){
		using var Ms = new MemoryStream();
		using(var W = new Utf8JsonWriter(Ms)){
			W.WriteStartArray();
			var Seen = new HashSet<str>(StringComparer.Ordinal);
			foreach(var One in Routes){
				if(IsBlank(One)){
					continue;
				}
				if(!Seen.Add(MkKey(One))){
					continue;
				}
				W.WriteStartObject();
				W.WriteString("provider", One.Provider);
				W.WriteString("model", One.Model);
				W.WriteEndObject();
			}
			W.WriteEndArray();
		}
		return Encoding.UTF8.GetString(Ms.ToArray());
	}

	public static partial str SerializePolicyPayload(SubagentModelSessionPolicy Policy){
		using var Ms = new MemoryStream();
		using(var W = new Utf8JsonWriter(Ms)){
			W.WriteStartObject();
			W.WriteString("kind", SubagentModelPolicyEv.PayloadKind);
			W.WriteBoolean("enabled", Policy.Enabled);
			W.WriteStartArray("allowedModels");
			var Seen = new HashSet<str>(StringComparer.Ordinal);
			foreach(var One in Policy.AllowedRoutes){
				if(IsBlank(One) || !Seen.Add(MkKey(One))){
					continue;
				}
				W.WriteStartObject();
				W.WriteString("provider", One.Provider);
				W.WriteString("model", One.Model);
				W.WriteEndObject();
			}
			W.WriteEndArray();
			W.WriteEndObject();
		}
		return Encoding.UTF8.GetString(Ms.ToArray());
	}

	public static partial SubagentModelSessionPolicy? ParsePolicyPayload(str? Json){
		if(str.IsNullOrWhiteSpace(Json)){
			return null;
		}
		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Json!);
		}catch(JsonException Ex){
			AppLog.Warn($"Subagent model-selection session policy event is not valid JSON: {Ex.Message}; ignored.");
			return null;
		}
		using(Doc){
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Object){
				return null;
			}
			var Kind = ReadStr(Root, "kind");
			if(!str.Equals(Kind, SubagentModelPolicyEv.PayloadKind, StringComparison.Ordinal)){
				return null;
			}
			var Enabled = ReadBool(Root, "enabled");
			var Policy = new SubagentModelSessionPolicy{Enabled = Enabled ?? false};
			if(Root.TryGetProperty("allowedModels", out var Arr) && Arr.ValueKind == JsonValueKind.Array){
				var Seen = new HashSet<str>(StringComparer.Ordinal);
				foreach(var Item in Arr.EnumerateArray()){
					var Route = ReadRoute(Item);
					if(Route is null){
						continue;
					}
					if(Seen.Add(MkKey(Route))){
						Policy.AllowedRoutes.Add(Route);
					}
				}
			}
			return Policy;
		}
	}

	[Doc("讀一條路由；非物件、缺欄位或空白欄位回 null。鍵名大小寫不敏感。")]
	static SubagentModelRoute? ReadRoute(JsonElement Item){
		if(Item.ValueKind != JsonValueKind.Object){
			AppLog.Warn($"Subagent allowed-model entry is not a JSON object (got {Item.ValueKind}); skipped.");
			return null;
		}
		var Provider = ReadStr(Item, "provider");
		var Model = ReadStr(Item, "model");
		if(str.IsNullOrWhiteSpace(Provider) || str.IsNullOrWhiteSpace(Model)){
			AppLog.Warn("Subagent allowed-model entry requires non-empty `provider` and `model`; skipped.");
			return null;
		}
		return new SubagentModelRoute{Provider = Provider!, Model = Model!};
	}

	[Doc("讀字串成員（鍵名大小寫不敏感）；缺席或型別不符回 null。")]
	static str? ReadStr(JsonElement Obj, str Name){
		foreach(var Prop in Obj.EnumerateObject()){
			if(!str.Equals(Prop.Name, Name, StringComparison.OrdinalIgnoreCase)){
				continue;
			}
			return Prop.Value.ValueKind == JsonValueKind.String ? Prop.Value.GetString() : null;
		}
		return null;
	}

	[Doc("讀布林成員；缺席或型別不符回 null。")]
	static bool? ReadBool(JsonElement Obj, str Name){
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

	[Doc("路由是否缺供應商或模型 id。")]
	static bool IsBlank(SubagentModelRoute? Route){
		return Route is null || str.IsNullOrWhiteSpace(Route.Provider) || str.IsNullOrWhiteSpace(Route.Model);
	}

	[Doc("路由的精確去重鍵。")]
	static str MkKey(SubagentModelRoute Route){
		return Route.Provider + "\0" + Route.Model;
	}
}

public static partial class SubagentModelPolicyEv{
	public static partial SessEv MkEv(SubagentModelSessionPolicy Policy){
		var Ev = SessEvMk.Mk(ESessEvType.CfgChange);
		// 只放 ArgsJson；Text／Model／Cwd 維持 null，既有 CfgChange 讀者不會被影響。
		Ev.ArgsJson = SubagentModelPolicyJson.SerializePolicyPayload(Policy);
		return Ev;
	}

	public static partial SubagentModelSessionPolicy? TryRead(SessEv Ev){
		if(Ev.Type != ESessEvType.CfgChange || str.IsNullOrWhiteSpace(Ev.ArgsJson)){
			return null;
		}
		return SubagentModelPolicyJson.ParsePolicyPayload(Ev.ArgsJson);
	}
}

public static partial class SubagentModelPolicyResolver{
	public static partial async Task<SubagentModelSessionPolicy> ResolveAsync(
		ISessionStore Store
		,str SessId
		,ISubagentModelPolicySrc Src
		,CT Ct
	){
		// 1: 沿 ParentId 鏈往上找既有策略；子會話因此繼承父／根會話的授權。
		var Chain = new List<SessMeta>();
		var CurId = SessId;
		var Guard = 0;
		while(!str.IsNullOrWhiteSpace(CurId) && Guard++ < 64){
			var Meta = await Store.Get(CurId, Ct);
			if(Meta is null){
				break;
			}
			Chain.Add(Meta);
			var Found = await ReadPolicyAsync(Store, Meta.Id, Ct);
			if(Found is not null){
				return Found;
			}
			CurId = Meta.ParentId ?? "";
		}

		// 2: 整條鏈都沒有記錄（舊會話、精簡裝配，或建立 hook 未接的宿主）：
		//    以宿主當前偏好為這個會話快照一份並記進根會話日誌。正常新會話已由
		//    SvcAgent 的建立 hook 記過，這裡直接命中第 1 步、不會重複追加。
		var Current = Src.Current;
		var Policy = new SubagentModelSessionPolicy{
			Enabled = Current.Enabled,
		};
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		foreach(var One in Current.AllowedModels){
			if(One is null || str.IsNullOrWhiteSpace(One.Provider) || str.IsNullOrWhiteSpace(One.Model)){
				continue;
			}
			var Copy = One.Clone();
			if(Seen.Add(Copy.Provider + "\0" + Copy.Model)){
				Policy.AllowedRoutes.Add(Copy);
			}
		}
		if(Policy.Enabled && Policy.AllowedRoutes.Count == 0){
			AppLog.Warn(
				"Subagent model selection is enabled but the allowed model list is empty; "
				+ "explicit child model selection will be rejected for new sessions."
			);
		}
		var RootId = Chain.Count > 0 ? Chain[^1].Id : SessId;
		await Store.Append(RootId, SubagentModelPolicyEv.MkEv(Policy), Ct);
		return Policy;
	}

	[Doc("讀會話日誌裡第一條策略記錄；沒有或讀不懂回 null。")]
	static async Task<SubagentModelSessionPolicy?> ReadPolicyAsync(ISessionStore Store, str SessId, CT Ct){
		await foreach(var Ev in Store.Read(SessId, Ct)){
			var Found = SubagentModelPolicyEv.TryRead(Ev);
			if(Found is not null){
				return Found;
			}
		}
		return null;
	}
}
