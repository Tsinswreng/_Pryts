namespace Pryts.Ui.Views.SessionList;

using Pryts.Client.Infra.Workspace;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
一個側欄工作區分組的投影資料（純資料，不含控件）。

由 `SessionGroupProjector` 產生，視圖只負責把它變成控件列；因此分組規則可單獨測試。
""")]
public sealed class SessionGroupView {
	[Doc("工作區的正規化絕對路徑；未分組時為空串。")]
	public str Cwd {get;set;} = "";

	[Doc("是否為未分組（沒有對應已註冊工作區的會話）。")]
	public bool IsUngrouped {get;set;}

	[Doc("是否對應已註冊工作區；只有為真時允許刪除工作區與在資料夾顯示。")]
	public bool IsRegistered {get;set;}

	[Doc("此組內符合搜尋條件的會話，已按釘選與排序規則排好。")]
	public List<SessMeta> All {get;set;} = [];
}

[Doc("""
會話清單的分組投影：把會話、工作區註冊表、搜尋字串、排序模式與過濾謂詞
算成不含任何控件的分組資料。

*為何抽成純函式*: 分組、搜尋、排序與未分組規則是側欄最容易回歸的行為，
不該被 Avalonia 控件樹綁住；視圖只消費結果、不決定規則（審查設-3）。
""")]
public static partial class SessionGroupProjector {
	[Doc($$"""
	計算側欄分組投影。

	*規則*: 先以 {{nameof(IsArchived)}} 過濾並套搜尋（標題或 Cwd，不分大小寫）；
	有 {{nameof(IWorkspaceSvc)}} 時已註冊工作區各成組，找不到註冊者歸「未分組」，
	未設定查詢時空工作區仍保留、有查詢時空組略過；無服務時退回以 Cwd 為鍵的舊分組。
	組內先釘選再依排序模式；組間依排序模式，未分組固定最後。
	#Prm[{{nameof(Sessions)}}][來源會話清單。]
	#Prm[{{nameof(Workspaces)}}][工作區服務；可為 null。]
	#Prm[{{nameof(Query)}}][搜尋字串；前後空白會去掉。]
	#Prm[{{nameof(SortMode)}}][分組與組內排序模式。]
	#Prm[{{nameof(IsArchived)}}][是否歸檔的謂詞。]
	#Prm[{{nameof(IsPinned)}}][是否置頂的謂詞。]
	#Rtn[分組投影資料；呼叫方可直接消費。]
	""")]
	public static partial IList<SessionGroupView> Project(
		IReadOnlyList<SessMeta> Sessions,
		IWorkspaceSvc? Workspaces,
		str Query,
		ESessionSort SortMode,
		Func<SessMeta, bool> IsArchived,
		Func<SessMeta, bool> IsPinned
	);

	[Doc("取一條會話在目前分組規則下的分組鍵；未分組為「—」，無選中為空串。")]
	public static partial str GroupKeyOf(SessMeta? Meta, IWorkspaceSvc? Workspaces);

	[Doc("取分組投影資料在展開狀態集合中的鍵。")]
	public static partial str GroupKeyOfGroup(SessionGroupView Group);

	[Doc("取路徑最後一段作為工作區顯示名。")]
	public static partial str DirName(str Cwd);

	[Doc("按釘選、名稱或更新時間排序一組會話。")]
	private static partial void SortSessions(List<SessMeta> Items, ESessionSort SortMode, Func<SessMeta, bool> IsPinned);

	[Doc("排序工作區分組：依排序模式，未分組固定在最後。")]
	private static partial void SortGroups(List<SessionGroupView> Groups, ESessionSort SortMode);
}
