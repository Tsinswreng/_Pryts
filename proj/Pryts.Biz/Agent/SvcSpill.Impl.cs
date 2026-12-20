namespace Pryts.Biz.Agent;

using System.Text;
using Pryts.Core.Infra;

// 實現文件：只放 SvcSpill 的函數實現，聲明見 SvcSpill.cs。
public partial class SvcSpill {
	public partial SvcSpill(IAppPaths? BaseDir) {
		this.BaseDir = BaseDir;
	}

	public partial async Task<SpillResult> SpillAsync(str SessId, str Content, CT Ct) {
		// 1: 路徑拼裝與 SessId 校驗走 SvcSpillExtn——與 ToolSpillStream 同一個出處,
		//    一次寫進去的路徑策略與另一次規劃的永遠一致。
		if(!SvcSpillExtn.TryMkSpillPath(this, SessId, out var FilePath, out var PathErr)) {
			return new SpillResult {
				Ok = false,
				Error = PathErr,
			};
		}

		Content ??= "";
		try {
			await File.WriteAllTextAsync(
				FilePath
				,Content
				,new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
				,Ct
			);

			return new SpillResult {
				Ok = true,
				Path = FilePath,
				SizeBytes = Encoding.UTF8.GetByteCount(Content),
				CharCount = Content.Length,
			};
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
			or ArgumentException
			or NotSupportedException
		) {
			return new SpillResult {
				Ok = false,
				Error = ex.Message,
			};
		}
	}

	public static partial str MkNotice(SpillResult R) {
		return $"[已截斷] 全文共 {R.CharCount} 字元，完整內容見 {R.Path}（可用 read 工具讀取）";
	}
}
