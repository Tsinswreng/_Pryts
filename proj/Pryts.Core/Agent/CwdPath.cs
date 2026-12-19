namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
共用的工作目錄路徑規則：展開 `~`、相對路徑以給定基準目錄解析、去尾分隔符、驗證目錄存在。

*為何集中在 Core*：引擎 {{nameof(SvcAgent.SetCwd)}}、無界面入口、工作區服務與 UI 的 `/cwd`
原本各寫一份 `Path.GetFullPath`，語義（尤其相對路徑基準）互相漂移；
收斂到這裡之後所有入口只傳原文與基準目錄，由同一個地方決定期望。

*相對基準*：呼叫方傳「會話當前工作目錄」。傳 null／空串時退回進程當前目錄，
僅供沒有會話上下文（例如啟動期解析配置目錄）的場景。
""")]
public static partial class CwdPath {
	[Doc($$"""
	把使用者或配置給的路徑正規化成絕對目錄路徑（不檢查存在）。
	#Prm[{{nameof(Raw)}}][原始路徑；可含 `~` 開頭、可為相對或絕對。]
	#Prm[{{nameof(BaseDir)}}][相對路徑的基準目錄；null／空串時以進程當前目錄為準。]
	#Prm[{{nameof(Full)}}][正規化後的絕對路徑；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[是否正規化成功。]
	""")]
	public static partial bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err);

	[Doc($$"""
	正規化並要求目錄存在。
	#Prm[{{nameof(Raw)}}][原始路徑。]
	#Prm[{{nameof(BaseDir)}}][相對路徑的基準目錄。]
	#Prm[{{nameof(Full)}}][正規化後的絕對路徑；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[目錄存在且可正規化時為 true。]
	""")]
	public static partial bool TryResolveDir(str? Raw, str? BaseDir, out str Full, out str? Err);

	[Doc($$"""
	兩個目錄路徑是否指同一個目錄（Windows 不分大小寫，Unix 區分；忽略結尾分隔符）。
	#Prm[{{nameof(A)}}][路徑 A。]
	#Prm[{{nameof(B)}}][路徑 B。]
	#Rtn[兩者皆非空且指向同一目錄。]
	""")]
	public static partial bool SameDir(str? A, str? B);
}
