namespace Pryts.Test.Ui;

using Tsinswreng.CsTreeTest;

[Doc("""
`SessionGroupProjector` 的分組投影測試；與主窗體測試同屬 `TestUi`，
設計成純資料輸入輸出，不需要 Avalonia 控件樹。
""")]
public partial class TestUi {
	[Doc("已註冊工作區分組、空工作區保留、未分組固定最後。")]
	public partial Task<nil> Projector_RegisteredWorkspaces_AndUngrouped(obj? O);

	[Doc("搜尋要同時比對標題與 Cwd；有查詢時空分組省略，無結果回空清單。")]
	public partial Task<nil> Projector_Search_FiltersTitleAndCwd(obj? O);

	[Doc("組內與組間排序：釘選優先，名稱與最近更新兩種模式。")]
	public partial Task<nil> Projector_SortByNameAndRecent_PinsFirst(obj? O);

	[Doc("歸檔會話一律排除；空工作區在無查詢時仍保留，有查詢時省略。")]
	public partial Task<nil> Projector_ArchivedExcluded(obj? O);

	[Doc("沒有工作區服務時退回以 Cwd 為鍵的舊分組。")]
	public partial Task<nil> Projector_NoService_FallsBackToCwd(obj? O);
}
