namespace Pryts.Biz.LocalClient.Infra.Cfg;

using System.Text;
using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Infra;
using Tsinswreng.CsCore;

public partial class FileCredentialStore {
	public partial FileCredentialStore(IAppPaths AppPaths) {
		this.AppPaths = AppPaths;
	}

	public partial str FilePath() {
		return Path.Combine(AppPaths.GetDataDir(), FileName);
	}

	private Dictionary<str, str> Load() {
		var FullPath = FilePath();
		if (!File.Exists(FullPath)) {
			return new Dictionary<str, str>(StringComparer.Ordinal);
		}
		try {
			var Raw = File.ReadAllText(FullPath);
			if (str.IsNullOrWhiteSpace(Raw)) {
				return new Dictionary<str, str>(StringComparer.Ordinal);
			}
			// 手動讀 JSON 物件；避免反射式序列化在 AOT／裁剪應用被停用。
			using var Doc = JsonDocument.Parse(Raw);
			var Map = new Dictionary<str, str>(StringComparer.Ordinal);
			if (Doc.RootElement.ValueKind == JsonValueKind.Object) {
				foreach (var Prop in Doc.RootElement.EnumerateObject()) {
					if (Prop.Value.ValueKind == JsonValueKind.String) {
						var Value = Prop.Value.GetString();
						if (!str.IsNullOrWhiteSpace(Value)) {
							Map[Prop.Name] = Value!;
						}
					}
				}
			}
			return Map;
		} catch (Exception) {
			// 壞檔或讀不到時當作沒有秘密；請求會回報缺少金鑰，不能讓設定頁直接崩。
			return new Dictionary<str, str>(StringComparer.Ordinal);
		}
	}

	private void Save(Dictionary<str, str> Map) {
		var FullPath = FilePath();
		var Dir = Path.GetDirectoryName(FullPath);
		if (!str.IsNullOrEmpty(Dir)) {
			Directory.CreateDirectory(Dir);
		}
		// 手動寫 JSON；引用名是物件鍵，秘密是字串值。檔案位於使用者 Data 目錄，不寫入版本控制。
		using var Ms = new MemoryStream();
		using (var W = new Utf8JsonWriter(Ms, new JsonWriterOptions { Indented = true })) {
			W.WriteStartObject();
			foreach (var Pair in Map) {
				W.WriteString(Pair.Key, Pair.Value);
			}
			W.WriteEndObject();
		}
		File.WriteAllText(FullPath, Encoding.UTF8.GetString(Ms.ToArray()));
	}

	public partial bool Has(str Ref) {
		if (str.IsNullOrWhiteSpace(Ref)) {
			return false;
		}
		var Map = Load();
		return Map.TryGetValue(Ref, out var Value) && !str.IsNullOrWhiteSpace(Value);
	}

	public partial str? Get(str Ref) {
		if (str.IsNullOrWhiteSpace(Ref)) {
			return null;
		}
		var Map = Load();
		return Map.TryGetValue(Ref, out var Value) && !str.IsNullOrWhiteSpace(Value) ? Value : null;
	}

	public partial void Set(str Ref, str Secret) {
		if (str.IsNullOrWhiteSpace(Ref)) {
			throw new ArgumentException("Credential reference must not be empty.", nameof(Ref));
		}
		if (str.IsNullOrEmpty(Secret)) {
			Remove(Ref);
			return;
		}
		var Map = Load();
		Map[Ref] = Secret;
		Save(Map);
	}

	public partial bool Remove(str Ref) {
		if (str.IsNullOrWhiteSpace(Ref)) {
			return false;
		}
		var Map = Load();
		if (!Map.Remove(Ref)) {
			return false;
		}
		Save(Map);
		return true;
	}
}
