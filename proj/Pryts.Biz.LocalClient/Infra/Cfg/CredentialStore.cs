namespace Pryts.Biz.LocalClient.Infra.Cfg;

using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Infra;
using Tsinswreng.CsCore;

[Doc($$"""
本地端的檔案憑證儲存：放在 {{nameof(IAppPaths.GetDataDir)}} 下的 `credentials.json`。

*為何是 Data*: 用戶資料目錄才是不隨程式安裝位置改變、也不進版控的可寫位置；
秘密不進 `App.Rw.jsonc`，設定頁只保存 `apiKeyEnv` 引用名。
*最小實現*: 只需按引用名查／寫／清；不做列舉與 UI 回顯，介面形狀保持可替換成系統金鑰庫。
""")]
public partial class FileCredentialStore : ICredentialStore {
	[Doc("應用路徑門面；檔案路徑由它的 Data 目錄決定。")]
	public IAppPaths AppPaths { get; set; }

	[Doc("憑證檔名，位於 Data 目錄下。")]
	public const str FileName = "credentials.json";

	[Doc($$"""
	建立檔案憑證儲存。
	#Prm[{{nameof(AppPaths)}}][應用路徑門面。]
	""")]
	public partial FileCredentialStore(IAppPaths AppPaths);

	[Doc("憑證檔絕對路徑。")]
	public partial str FilePath();

	public partial bool Has(str Ref);
	public partial str? Get(str Ref);
	public partial void Set(str Ref, str Secret);
	public partial bool Remove(str Ref);
}
