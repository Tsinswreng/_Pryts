namespace Pryts.Client.Infra.Workspace;

using Tsinswreng.CsCore;

[Doc($$"""
工作區註冊表的持久化介面（由有檔案系統的宿主實現）。

*為何與 {{nameof(IWorkspaceSvc)}} 分開*: 服務本身的註冊／查詢／變更通知規則與儲存介質無關;
沒有檔案系統的宿主（Browser）不注入儲存實現，服務自然退化為行程內註冊表。
""")]
public interface IWorkspaceStore {
	[Doc("讀取已保存的工作區；檔案不存在或沒有內容時回空清單。")]
	IList<Workspace> Load();

	[Doc("整份寫回註冊表（覆蓋）。")]
	void Save(IList<Workspace> Items);

	[Doc($$"""
	持久化註冊表是否已存在（即使內容是空表也算存在——那代表已初始化過，
	或使用者已明確把工作區刪空，不得再自動遷移註冊）。
	""")]
	bool Exists();
}
