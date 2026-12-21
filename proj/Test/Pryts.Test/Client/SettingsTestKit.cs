namespace Pryts.Test.Client;

using System;

using System.Text.Json;

// 設定頁測試的工具：JSON 字符串 ↔ 配置值模型(dict/list/標量)。
// 種子鍵值以字符串寫進測試代碼最順手, 但 Providers/Models 這些鍵
// 現在收原生對象(KeyNode<obj?>), 故在此做一次轉換——與 jsonr 讀者
// 解碼後的形狀同構。
public static class SettingsTestKit{

	[Doc("JSON 對象字符串 → 值模型字典; 解析失敗回 null(測試自行當未配置斷言)。")]
	public static System.Collections.Generic.IDictionary<str, obj?>? JsonToDict(str Json){
		if(str.IsNullOrWhiteSpace(Json)){
			return null;
		}
		try{
			using var Doc = JsonDocument.Parse(Json);
			return ToObj(Doc.RootElement) as System.Collections.Generic.IDictionary<str, obj?>;
		}catch(JsonException){
			return null;
		}
	}

	[Doc("JSON 陣列字符串 → 值模型清單; 解析失敗回 null。")]
	public static System.Collections.Generic.IList<obj?>? JsonToList(str Json){
		if(str.IsNullOrWhiteSpace(Json)){
			return null;
		}
		try{
			using var Doc = JsonDocument.Parse(Json);
			return ToObj(Doc.RootElement) as System.Collections.Generic.IList<obj?>;
		}catch(JsonException){
			return null;
		}
	}

	[Doc("JSON 標量字符串 → 值模型標量(str/i64/bool); 不是標量或解析失敗回 null。")]
	public static obj? JsonToScalar(str Json){
		if(str.IsNullOrWhiteSpace(Json)){
			return null;
		}
		try{
			using var Doc = JsonDocument.Parse(Json);
			return Doc.RootElement.ValueKind switch{
				JsonValueKind.String => Doc.RootElement.GetString(),
				JsonValueKind.Number => Doc.RootElement.TryGetInt64(out var Lv) ? Lv : Doc.RootElement.GetDouble(),
				JsonValueKind.True => true,
				JsonValueKind.False => false,
				_ => null,
			};
		}catch(JsonException){
			return null;
		}
	}

	static obj? ToObj(JsonElement El){
		switch(El.ValueKind){
			case JsonValueKind.Object:
				var D = new System.Collections.Generic.Dictionary<str, obj?>(System.StringComparer.Ordinal);
				foreach(var P in El.EnumerateObject()){
					D[P.Name] = ToObj(P.Value);
				}
				return D;
			case JsonValueKind.Array:
				var L = new System.Collections.Generic.List<obj?>();
				foreach(var I in El.EnumerateArray()){
					L.Add(ToObj(I));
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
}
