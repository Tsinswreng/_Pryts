namespace Pryts.Client.Infra;

using Pryts.Core;

using Pryts.Core.Infra;

[Doc($$"""
沒有檔案系統的宿主（Browser／WASM）用的 {nameof(I_GetBaseDir)} 實現。

*為何放在 Client 而不是 LocalClient*: 這是純粹的宿主能力替身，不涉及本地檔案實作；
Browser 只引用 Core／Client，不能為了這個 stub 拖入整個 LocalClient（審查架-1）。

*為何不直接給一個路徑*：WASM 下的「當前目錄」是虛擬的，任何寫入都必定失敗且沒有提示，
於是一個看起來成功的日誌檔實際上一行也沒寫。在這裡明確拋出，
讓「把檔案 API 用在不該用的宿主」當場暴露。

#Throw[{{nameof(NotSupportedException)}}][呼叫 {nameof(GetBaseDir)} 時必定拋出。]
""")]
public class NoBaseDirMgr : I_GetBaseDir {
	[Doc("全局單例；Browser 入口註冊進容器時用的就是它。")]
	public static NoBaseDirMgr Inst => field ??= new NoBaseDirMgr();

	[Doc("本宿主沒有應用儲存區目錄，故一律拒絕，不做任何降級。")]
	public str GetBaseDir() {
		throw new NotSupportedException(Todo.I18n("此宿主沒有應用儲存區目錄（例如 Browser）。"));
	}
}
