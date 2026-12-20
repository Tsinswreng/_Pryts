namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
工具共用的路徑解析。

*基準*：模型給的相對路徑一律相對會話工作目錄（{{nameof(Pryts.Core.Tools.IToolCtx.Cwd)}}），
不是相對進程的當前目錄。進程可能同時服務多個會話，用進程目錄會讓不同會話互相污染。

*絕對路徑原樣保留*：不限制在 Cwd 之下。本產品的權限只有兩檔，
不做路徑沙箱；越權與否由權限模式決定，不由路徑前綴決定。
""")]
public static partial class ToolPath {
	[Doc($$"""
	把模型給的路徑解析成絕對路徑。
	#Prm[{{nameof(Path)}}][原始路徑；可為相對或絕對。]
	#Prm[{{nameof(Cwd)}}][會話工作目錄的絕對路徑。]
	#Prm[{{nameof(Full)}}][解析後的絕對路徑；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[是否解析成功。]
	""")]
	public static partial bool TryResolve(str Path, str Cwd, out str Full, out str? Err);

	[Doc($$"""
	把路徑解析成絕對路徑，並限制在會話工作目錄內。

	*為何要圍籬*：檔案工具是模型能主動要求讀寫的入口；若允許絕對路徑，
	一個被提示詞誤導的模型就能改到工作目錄以外。這裡做的是前綴圍籬，
	不是完整的沙箱（符號連結仍可能指向外面）。

	#Prm[{{nameof(Path)}}][原始路徑；可為相對或絕對。]
	#Prm[{{nameof(Cwd)}}][會話工作目錄的絕對路徑。]
	#Prm[{{nameof(Full)}}][解析後的絕對路徑；越界或失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[是否解析成功且在目錄內。]
	""")]
	public static partial bool TryResolveInCwd(str Path, str Cwd, out str Full, out str? Err);

	[Doc($$"""
	同上，但額外允許「會話 spill 目錄」這個第二根。

	*為何需要第二根*：工具輸出溢出時，全文落在 `{Data}/sessions/{sessId}/spill/`；
	模型要能用 `read` 讀回，就不能被工作目錄圍籬擋住。
	只放行 `sessions`，不是整個用戶資料目錄。

	#Prm[{{nameof(Path)}}][原始路徑。]
	#Prm[{{nameof(Cwd)}}][會話工作目錄。]
	#Prm[{{nameof(ExtraRoot)}}][第二個允許根；null／空串表示沒有。]
	#Prm[{{nameof(Full)}}][解析後的絕對路徑；越界或失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[是否解析成功且在任一允許根內。]
	""")]
	public static partial bool TryResolveInCwd(
		str Path
		,str Cwd
		,str? ExtraRoot
		,out str Full
		,out str? Err
	);
}
