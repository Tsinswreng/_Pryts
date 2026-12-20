namespace Pryts.Biz.LocalClient.Infra.Workspace;

using Pryts.Client.Infra.Workspace;
using Pryts.Core;
using Pryts.Core.Infra;
using Tsinswreng.CsCore;

[Doc($$"""
工作區註冊表的檔案持久化：存到用戶資料目錄（`Data/`）下的 `workspaces.json`。

*格式*: JSON 陣列, 每項 `{ "path": "...", "registeredAt": 1234567890 }`（Unix 毫秒）。
*容錯*: 檔案不存在或內容壞掉時記警告並按空表處理，不讓應用起不來。
*寫入*: 先寫 `.tmp` 再換名，避免半份檔案覆蓋掉舊註冊表。
""")]
public partial class JsonWorkspaceStore : IWorkspaceStore {
	[Doc("檔名：用戶資料目錄（`Data/`）下。")]
	public const str FileName = "workspaces.json";

	[Doc("用戶資料目錄（`Data/`）提供者。")]
	public IAppPaths BaseDir { get; set; }

	[Doc($$"""
	建構子。
	#Prm[{{nameof(BaseDir)}}][用戶資料目錄（`Data/`）。]
	""")]
	public partial JsonWorkspaceStore(IAppPaths BaseDir);

	public partial IList<Workspace> Load();
	public partial void Save(IList<Workspace> Items);

	[Doc("註冊表檔案是否已存在；只看檔案存在性，不解析內容（空檔也算已初始化）。")]
	public partial bool Exists();

	[Doc("註冊表檔案的完整路徑。")]
	private partial str FilePath();
}
