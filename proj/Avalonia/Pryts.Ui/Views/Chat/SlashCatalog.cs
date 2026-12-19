namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

[Doc("一條斜線命令的完整描述：名稱、種類、用法說明與處理器。")]
public partial class SlashCmdDef {
	[Doc("命令名（不含斜線，小寫）。")]
	public str Name {get;set;} = "";

	[Doc("命令種類。")]
	public ESlashCmdKind Kind {get;set;}

	[Doc("回傳一行給使用者看的用法說明；延遲求值以配合 i18n。")]
	public Func<str> UsageLine {get;set;} = () => "";

	[Doc("執行程式碼：由 SlashRunner 依此處理器派發，不再另開 switch。")]
	public Func<SlashRunner, SlashCmd, CT, Task<SlashRtn>> Handler {get;set;} = default!;
}

[Doc("""
斜線命令的唯一目錄：名稱、Kind、用法與處理器都在這裡。

*為何集中*: 新增一個命令時不再需要同時修改 Parse 的 switch、Usage 的字串與
SlashRunner 的分派 switch；三處都改由本目錄驅動，避免漏改造成「說明列出但執行不了」
或「能執行但說明沒有」的漂移。
""")]
public static partial class SlashCatalog {
	[Doc("全部命令；順序就是 Usage 的顯示順序。")]
	public static IList<SlashCmdDef> Defs {get;} = MkDefs();

	[Doc("按名稱查命令；找不到回 null。")]
	public static partial SlashCmdDef? FindByName(str Name);

	[Doc("按種類查命令；找不到回 null。")]
	public static partial SlashCmdDef? FindByKind(ESlashCmdKind Kind);

	private static partial IList<SlashCmdDef> MkDefs();
}
