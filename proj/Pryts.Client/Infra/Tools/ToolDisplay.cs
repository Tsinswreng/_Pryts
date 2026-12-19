namespace Pryts.Client.Infra.Tools;

using Tsinswreng.CsCore;

[Doc($$"""
一個工具的顯示 metadata：標題與摘要參數鍵的唯一出處。

*為何放在 Client*: 標題／摘要規則原本在 UI 的 `VmChatToolItem` 裡以工具名字串 switch
重寫了一份，與 `Pryts.Biz` 的 `ToolNames` 漂移後只會靜默顯示原名或空摘要。
把工具名常量與顯示規則集中到這裡，UI（只引用 Core／Client）與 Biz 都可查同一份。
""")]
public class ToolDisplaySpec {
	[Doc(@"工具名；與模型調用裡 ToolCall.Name 相同。")]
	public str Name { get; set; } = "";

	[Doc(@"工具行的顯示標題（已本地化）。")]
	public str Title { get; set; } = "";

	[Doc(@"摘要取值順序：依序取第一個非空白的字串參數，值只取第一行。")]
	public IList<str> SummaryArgKeys { get; set; } = [];

	[Doc(@"所有候選鍵都空時顯示的文字；null 表示顯示空串。")]
	public str? EmptySummaryText { get; set; }

	[Doc(@"true 時摘要為 `todos` 陣列的項目數（「待辦清單 · N 項」），不走 SummaryArgKeys。")]
	public bool SummaryIsTodoCount { get; set; }
}

[Doc($$"""
工具顯示 metadata 的唯一入口（工具名常量＋標題＋摘要規則）。

*用法*: UI 工具卡片用 {{nameof(TitleOf)}} 取標題、{{nameof(SummaryOf)}} 依 `ArgsJson` 算摘要；
新增或改名工具時只改本檔，兩端一起生效。未知工具名時標題退回原名、摘要走通用候選鍵。
""")]
public static partial class ToolDisplay {

	[Doc("執行 bash 命令；可前台或後台。")]
	public const str Bash = "bash";

	[Doc("讀取文字檔，帶行號與範圍。")]
	public const str Read = "read";

	[Doc("整檔寫入，自動建立上層目錄。")]
	public const str Write = "write";

	[Doc("按唯一匹配做局部替換。")]
	public const str Edit = "edit";

	[Doc("按 glob 模式找檔。")]
	public const str Glob = "glob";

	[Doc("按正則搜尋檔案內容。")]
	public const str Grep = "grep";

	[Doc("列出技能，或載入指定技能的正文。")]
	public const str Skill = "skill";

	[Doc("列出本會話的背景任務。")]
	public const str JobList = "job_list";

	[Doc("讀取背景任務的輸出，可增量。")]
	public const str JobOutput = "job_output";

	[Doc("終止背景任務。")]
	public const str JobKill = "job_kill";

	[Doc("覆蓋本會話的待辦清單。")]
	public const str TodoWrite = "todo_write";

	[Doc("向人提問並等待回答。")]
	public const str AskUser = "ask_user";

	[Doc("派一個子智能體做獨立任務。")]
	public const str Subagent = "subagent";

	[Doc("查詢本會話允許為子智能體顯式選擇的模型路由。")]
	public const str ListSubagentModels = "list_subagent_models";

	[Doc("列出本會話的子智能體。")]
	public const str ListAgents = "list_agents";

	[Doc("中斷指定子智能體。")]
	public const str InterruptAgent = "interrupt_agent";

	[Doc("按關鍵詞搜尋網頁。")]
	public const str WebSearch = "web_search";

	[Doc("按網址抓取網頁正文。")]
	public const str WebFetch = "web_fetch";

	[Doc(@"全部工具的顯示規格（按本檔工具名常量順序）。")]
	public static partial IList<ToolDisplaySpec> Specs { get; }

	[Doc($$"""
	按工具名查找規格（不分大小寫）；未知工具回 null。
	#Prm[{{nameof(Name)}}][工具名。]
	""")]
	public static partial ToolDisplaySpec? Find(str? Name);

	[Doc($$"""
	工具行標題；未知工具退回原名。
	#Prm[{{nameof(Name)}}][工具名。]
	""")]
	public static partial str TitleOf(str? Name);

	[Doc($$"""
	依工具名與原始參數 JSON 算一行摘要。
	*容錯*: JSON 未完整或不是物件時退回原文第一行（`{}` 視為空）；
	`skill` 沒有 name 時顯示「列出可用技能」；`todo_write` 顯示項目數。
	#Prm[{{nameof(Name)}}][工具名。]
	#Prm[{{nameof(ArgsJson)}}][模型給的原始參數 JSON。]
	#Rtn[單行摘要；無可顯示時為空串。]
	""")]
	public static partial str SummaryOf(str? Name, str? ArgsJson);
}
