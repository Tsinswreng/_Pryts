namespace Pryts.Biz.LocalClient.Infra.Workspace;

using System.Text;
using System.Text.Json;
using Pryts.Client.Infra.Workspace;
using Pryts.Core;
using Pryts.Core.Infra;
using Tsinswreng.CsCore;

// 實現文件：只放 JsonWorkspaceStore 的函數實現，聲明見 JsonWorkspaceStore.cs。
public partial class JsonWorkspaceStore {
	public partial JsonWorkspaceStore(I_GetBaseDir BaseDir) {
		this.BaseDir = BaseDir;
	}

	public partial IList<Workspace> Load() {
		var Result = new List<Workspace>();
		var Path = FilePath();
		try {
			if (!File.Exists(Path)) {
				return Result;
			}
			var Text = File.ReadAllText(Path);
			if (str.IsNullOrWhiteSpace(Text)) {
				return Result;
			}
			using var Doc = JsonDocument.Parse(Text);
			if (Doc.RootElement.ValueKind != JsonValueKind.Array) {
				// 根不是陣列：當作壞檔，記警告後按空表處理。
				AppLog.Warn($"工作區註冊表 '{Path}' 不是 JSON 陣列，按空表處理。");
				return Result;
			}
			foreach (var One in Doc.RootElement.EnumerateArray()) {
				if (One.ValueKind != JsonValueKind.Object) {
					continue;
				}
				if (!One.TryGetProperty("path", out var PathEl) || PathEl.ValueKind != JsonValueKind.String) {
					continue;
				}
				var Raw = PathEl.GetString() ?? "";
				if (str.IsNullOrWhiteSpace(Raw)) {
					continue;
				}
				var At = 0L;
				if (One.TryGetProperty("registeredAt", out var AtEl) && AtEl.ValueKind == JsonValueKind.Number) {
					AtEl.TryGetInt64(out At);
				}
				Result.Add(new Workspace { Path = Raw, RegisteredAt = At });
			}
			return Result;
		}
		catch (Exception Ex) when (Ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException) {
			// 壞檔或無權限：工作區分組失效不該讓應用崩潰。
			AppLog.Warn($"工作區註冊表 '{Path}' 讀取失敗，按空表處理：{Ex.Message}");
			return [];
		}
	}

	public partial void Save(IList<Workspace> Items) {
		var Path = FilePath();
		var Dir = System.IO.Path.GetDirectoryName(Path);
		if (!str.IsNullOrWhiteSpace(Dir)) {
			Directory.CreateDirectory(Dir!);
		}
		var Tmp = Path + ".tmp";
		// 1: 先寫暫存檔；UTF-8 無 BOM。
		using (var Stream = new FileStream(Tmp, FileMode.Create, FileAccess.Write, FileShare.None))
		using (var Writer = new Utf8JsonWriter(Stream, new JsonWriterOptions { Indented = true })) {
			Writer.WriteStartArray();
			foreach (var One in Items) {
				Writer.WriteStartObject();
				Writer.WriteString("path", One.Path);
				Writer.WriteNumber("registeredAt", One.RegisteredAt);
				Writer.WriteEndObject();
			}
			Writer.WriteEndArray();
		}
		// 2: 原子換名；損壞舊檔的可能性降到最低。
		File.Move(Tmp, Path, overwrite: true);
	}

	public partial bool Exists() {
		return File.Exists(FilePath());
	}

	private partial str FilePath() {
		return System.IO.Path.Combine(BaseDir.GetBaseDir(), FileName);
	}
}
