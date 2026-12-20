namespace Pryts.Biz.Agent;

using Pryts.Core.Infra;
using Tsinswreng.CsCore;

[Doc("""
工具輸出溢出的落檔服務。

*為何需要*：工具回給模型的正文有上限，超過就截斷；若沒有把完整內容留在磁碟上，
那份輸出等於永久丟失。本服務把全文寫進會話目錄的 `spill/` 下，模型再用 `read` 讀回。

*路徑*：`{Data}/sessions/{會話 id}/spill/{ULID}.txt`。
只允許 `sessions` 之下，不把整個用戶資料目錄放行。

*失敗不拋*：磁碟滿、權限不足等情況回一個帶可讀原因的結果，由工具層決定怎麼回填。
""")]
public partial class SvcSpill {
	[Doc("應用路徑門面；由容器注入，宿主未註冊時為 null。")]
	public IAppPaths? BaseDir {get;set;}

	[Doc("所有會話的根目錄：`{Data}/sessions`；沒有根目錄時為空串。")]
	public str SessionsRoot {
		get {
			try {
				var Root = BaseDir?.CombineData("sessions");
				return str.IsNullOrWhiteSpace(Root)
					? ""
					: Root;
			} catch (Exception) {
				return "";
			}
		}
	}

	[Doc("落檔結果。")]
	public class SpillResult {
		[Doc("是否成功。")]
		public bool Ok {get;set;}

		[Doc("落檔後的絕對路徑；失敗時為空串。")]
		public str Path {get;set;} = "";

		[Doc("內容的 UTF-8 位元組數。")]
		public i64 SizeBytes {get;set;}

		[Doc("內容的字符數；回給模型的提示用它。")]
		public i64 CharCount {get;set;}

		[Doc("失敗原因；成功時為空串。")]
		public str Error {get;set;} = "";
	}

	[Doc("構造子；根目錄可為 null，實際落檔時會回可讀錯誤。")]
	public partial SvcSpill(IAppPaths? BaseDir);

	[Doc($$"""
	把整份內容寫進指定會話的 spill 目錄。
	#Prm[{{nameof(SessId)}}][會話 id；不可含路徑分隔符。]
	#Prm[{{nameof(Content)}}][完整內容；UTF-8 寫入，不加 BOM。]
	#Prm[{{nameof(Ct)}}][取消令牌。]
	#Rtn[落檔結果；失敗時 `Ok=false` 且 `Error` 是可讀原因。]
	""")]
	public partial Task<SpillResult> SpillAsync(str SessId, str Content, CT Ct);

	[Doc($$"""
	組回給模型的固定提示行。
	#Prm[{{nameof(R)}}][落檔結果。]
	#Rtn[例如：`[已截斷] 全文共 123456 字元，完整內容見 E:\...\spill\01J....txt（可用 read 工具讀取）`]
	""")]
	public static partial str MkNotice(SpillResult R);
}
