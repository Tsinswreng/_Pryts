namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using System.Text;
using System.Text.RegularExpressions;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
執行 bash 命令（{{nameof(ToolNames.Bash)}}）。

*一次呼叫一個進程*：用 `bash -c <command>` 執行，工作目錄是會話工作目錄。
每條命令都在新的 shell 裡跑，不保留環境變數與當前目錄——
需要 `cd` 就在命令裡寫，與 dsh 的行為一致。

*輸出*：stdout 與 stderr 合併成一路（模型關心的是「發生了甚麼」，
不關心它從哪個文件描述符來），末尾附退出碼。給模型的輸出超過 1,000,000 字符會截斷。

*記憶體邊界*：完整輸出在記憶體裏最多留 {{nameof(MaxFullChars)}} 字符（與背景任務一致），
超過即不再保留；完整內容經串流寫進 spill 檔——每一行在到達時就落盤，
不在記憶體裏積整份輸出。

*超時*：`timeout_ms` 預設 120000、上限 600000；`0` 表示不設超時。
超時會殺掉整個進程樹，不只殺 bash 本身，否則孫進程會殘留。

*背景*：`run_in_background=true` 立刻回任務 id，之後用 `job_output` 讀輸出、
`job_kill` 終止。背景任務沒有預設超時。

*Windows 的 bash*：必須在 PATH 上找得到 `bash.exe`（Git for Windows 自帶）。
找不到時回明確錯誤並說明怎麼裝；不會退回 cmd 或 PowerShell。

*命令閘門是疊加語義*：內建攔截（詞法判斷的 git 寫入／rm 遞歸強制／del 遞歸，
加上 6 條預設正則）**永遠生效**；配置自訂規則是在其上**追加**，
不是替換。配置了一條也罷、配了幾十條也罷，`git push` 依舊被攔。
理由：把「配了自訂規則」解讀成「放棄內建保護」沒有任何合理的使用者意圖支撐，
靜默撤掉底線是安全豁口。

*權限*：只讀模式下一律拒絕。

*allow_dangerous 的定位*：這個參數是「給人授權的提示」，不是安全邊界。
模型可以自己填 true，因此它不能替代真正的權限控制；它的用途是讓人看見
「模型知道這條規則、仍選擇硬闖」，並在日誌留下警告。真正的隔離要靠權限模式、
工作目錄圍籬與使用者審批。
""")]
public partial class BashTool : ITool {
	[Doc("預設超時毫秒數。")]
	public const i64 DefaultTimeoutMs = 120_000;

	[Doc("超時毫秒數的硬上限。")]
	public const i64 MaxTimeoutMs = 600_000;

	[Doc("前台給模型的輸出字符上限。")]
	public const i32 MaxOutputChars = 1_000_000;

	[Doc("""
	前台完整輸出在記憶體中的字符上限; 與背景 SvcJobs.MaxFullChars 一致(前後臺同一條邊界)。
	超過後不再保留記憶體份; 完整內容由串流 spill 邊收邊寫進檔案。
	""")]
	public const i32 MaxFullChars = 8 * 1024 * 1024;

	[Doc("合併輸出的緩衝；stdout／stderr 的讀取執行緒共用同一份。")]
	public class OutputBuf {
		[Doc("保護下列欄位；兩個輸出泵會在執行緒池上並行進來。")]
		public readonly obj Gate = new();

		[Doc("累積的給模型輸出（受上限保護）。")]
		public readonly StringBuilder Sb = new();

		[Doc("""
		完整輸出的記憶體份；超過 {{nameof(MaxFullChars)}} 後停止累積。
		截斷時的全文以串流 spill 檔為準, 這份只是未來得及開 spill 前的暫存。
		""")]
		public readonly StringBuilder Full = new();

		[Doc("是否已因給模型上限被截斷。")]
		public bool Truncated;

		[Doc("記憶體完整份是否已超過 {{nameof(MaxFullChars)}}。")]
		public bool FullCapped;
	}

	[Doc("背景任務管理器；由容器注入單例，前台執行不使用。")]
	public SvcJobs Jobs {get;set;}

	[Doc("引擎配置；命令閘門的開關與規則從這裡取。容器未註冊時為 null，視為不啟用閘門。")]
	public IAgentCfgSrc? Cfg {get;set;}

	[Doc("命令閘門的一條規則。")]
	public class CmdGateRule {
		[Doc("正則表達式；對整條命令做不區分大小寫的匹配。")]
		public str Pattern {get;set;} = "";

		[Doc("命中時給模型看的危險原因。")]
		public str Note {get;set;} = "";

		[Doc("預編譯的正則；解析規則時建立一次，之後只做匹配。")]
		public Regex? Rx {get;set;}
	}

	[Doc("規則快取的鎖；只在配置字串改變時重建。")]
	readonly obj RuleGate = new();

	[Doc("上一次編譯的自訂規則與來源字串；避免每次呼叫都重編。")]
	IList<CmdGateRule>? CachedRules;
	str CachedRuleRaw = "";

	[Doc("構造子；背景任務要交給共享的管理器。")]
	public partial BashTool(SvcJobs Jobs);

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Bash,
		Description = """
			Execute a command with `bash -c` and return merged stdout/stderr followed by the exit code. Provide `description` before `command`; it is a short active-voice summary (5–10 words) shown in the UI. Working directory is the session working directory; use `cd` inside the command to change it. Each call is a fresh shell, so environment variables and the current directory do not persist between calls. `timeout_ms` defaults to 120000 and is capped at 600000; `0` disables the timeout. On timeout (or cancellation) the whole process tree is killed, not just bash. With `run_in_background=true` the call returns a job id immediately; background jobs have no default timeout, and you read/kill them with `job_output`/`job_kill`. Output is merged; at most 1,000,000 characters are returned, and when that cap is hit a trailing `[output truncated: ...]` line reports it while the full output is streamed (as it arrives) under the session spill directory with its path appended. On Windows, `bash.exe` must be on PATH (Git for Windows provides it); otherwise the call returns an explicit error explaining how to fix it. Rejected with IsError in read-only permission mode. Before execution a command gate blocks dangerous commands: built-in interception (git write operations, recursive forced `rm`, recursive `del`) plus built-in regex rules (`format`, `shutdown`, `chmod 777`, `curl | sh`, raw disk writes) are ALWAYS active, and any custom rules from configuration are applied ON TOP of them — configuring custom rules never disables the built-in ones. The `allow_dangerous` flag is a human-authorization hint, not a security boundary: the model can set it itself, so the result is marked `[已繞過閘門]` and a warning is logged, but real isolation still depends on the permission mode and sandbox. Set it only when you are certain.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "description": {
			      "type": "string",
			      "description": "Clear, concise description of what this command does in active voice, 5-10 words (shown in the UI). Examples: \"ls\" → \"List files in current directory\"; \"git status\" → \"Show working tree status\"; \"npm install\" → \"Install package dependencies\"."
			    },
			    "command": {
			      "type": "string",
			      "description": "Bash command to execute. Runs as `bash -c <command>` in the session working directory."
			    },
			    "timeout_ms": {
			      "type": "integer",
			      "description": "Timeout in milliseconds. Defaults to 120000; values above 600000 are clamped; 0 disables the timeout."
			    },
			    "run_in_background": {
			      "type": "boolean",
			      "description": "Return a job id immediately instead of waiting. Defaults to false."
			    },
			    "allow_dangerous": {
			      "type": "boolean",
			      "description": "Run even if the command matches a dangerous command-gate rule. Use only when you are certain; the result is marked as bypassed. Defaults to false."
			    }
			  },
			  "required": ["description", "command"]
			}
			""",
	};

	[Doc("執行一次命令。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);

	[Doc("檢查命令是否命中危險規則；回傳 false 表示必須拒絕。配置按本會話目錄解析。")]
	private partial bool TryCmdGate(
		str Command
		,AgentCfg? CfgCur
		,bool AllowDangerous
		,out str? BlockError
		,out str? BypassNotice
	);

	[Doc("""
	取得「內建預設＋自訂」的合併規則清單; 以配置字串為鍵快取, 字串沒變就不重建。
	疊加語義: 預設 6 條恆在, 自訂規則疊加其後, 配置永不替換內建。
	""")]
	private partial IList<CmdGateRule> GetMergedGateRules(str Raw);

	[Doc("內建預設正則規則；配置了自訂規則時它們仍疊加生效。")]
	private static partial IList<CmdGateRule> DefaultCmdGateRules();

	[Doc("解析配置裡的規則 JSON；壞掉時記警告並退回預設。")]
	private static partial IList<CmdGateRule> ParseCmdGateRules(str Raw);

	[Doc("用規則清單比對命令；命中時回傳該規則。")]
	private static partial bool TryMatchCmdGate(
		IList<CmdGateRule> Rules
		,str Command
		,out CmdGateRule? Hit
	);
}