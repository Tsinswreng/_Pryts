namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
工具名的唯一來源。

*為何集中*：同一個名字要同時出現在 ToolDef.Name、模型回填的 ToolCall.Name 與測試裏；
若各處直接寫字符串字面量，改名時漏一處只會在執行期表現為「找不到工具」。
故用 const 收斂，編譯期就能被引用。

*命名*：與 dsh 的內建工具同名，模型切換過來時不必重新學習。
""")]
public static class ToolNames {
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

	[Doc("執行 bash 命令；可前台或後台。")]
	public const str Bash = "bash";

	[Doc("列出本會話的背景任務。")]
	public const str JobList = "job_list";

	[Doc("讀取背景任務的輸出，可增量。")]
	public const str JobOutput = "job_output";

	[Doc("終止背景任務。")]
	public const str JobKill = "job_kill";

	[Doc("列出技能，或載入指定技能的正文。")]
	public const str Skill = "skill";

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
}
