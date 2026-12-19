namespace Pryts.Client.Infra.Tools;

using System.Text.Json;
using Pryts.Core;
using Tsinswreng.CsCore;

// 實現文件：只放 ToolDisplay 的函數實現，聲明見 ToolDisplay.cs。

public static partial class ToolDisplay {

	[Doc("未知工具名的通用摘要取值順序。")]
	static readonly str[] FallbackSummaryKeys = [
		"description", "path", "file_path", "command", "pattern",
		"query", "url", "name", "prompt", "question",
	];

	static IList<ToolDisplaySpec>? _Specs;

	public static partial IList<ToolDisplaySpec> Specs {
		get {
			return _Specs ??= BuildSpecs();
		}
	}

	static IList<ToolDisplaySpec> BuildSpecs() {
		// 1: 標題文案在建立時經 Todo.I18n 取得；新增工具只在這裡加一列。
		return [
			Mk(Bash, Todo.I18n("運行命令"), ["description", "command"]),
			Mk(Read, Todo.I18n("讀取檔案"), ["path", "file_path", "description"]),
			Mk(Write, Todo.I18n("寫入檔案"), ["path", "file_path", "description"]),
			Mk(Edit, Todo.I18n("編輯檔案"), ["path", "file_path", "description"]),
			Mk(Glob, Todo.I18n("尋找檔案"), ["pattern", "path"]),
			Mk(Grep, Todo.I18n("搜尋內容"), ["pattern", "query"]),
			Mk(Skill, Todo.I18n("載入技能"), ["name"], EmptySummaryText: Todo.I18n("列出可用技能")),
			Mk(JobList, Todo.I18n("列出背景任務"), []),
			Mk(JobOutput, Todo.I18n("讀取任務輸出"), ["job_id"]),
			Mk(JobKill, Todo.I18n("終止背景任務"), ["job_id"]),
			Mk(TodoWrite, Todo.I18n("更新待辦"), [], SummaryIsTodoCount: true),
			Mk(AskUser, Todo.I18n("向使用者提問"), ["question"]),
			Mk(Subagent, Todo.I18n("派生子智能體"), ["prompt", "description"]),
			Mk(ListSubagentModels, Todo.I18n("列出可用子智能體模型"), ["provider", "model"]),
			Mk(ListAgents, Todo.I18n("列出子智能體"), []),
			Mk(InterruptAgent, Todo.I18n("中斷子智能體"), ["agent_id"]),
			Mk(WebSearch, Todo.I18n("網頁搜尋"), ["query"]),
			Mk(WebFetch, Todo.I18n("網頁擷取"), ["url"]),
		];
	}

	static ToolDisplaySpec Mk(
		str Name,
		str Title,
		IList<str> Keys,
		str? EmptySummaryText = null,
		bool SummaryIsTodoCount = false
	) {
		return new ToolDisplaySpec {
			Name = Name,
			Title = Title,
			SummaryArgKeys = Keys,
			EmptySummaryText = EmptySummaryText,
			SummaryIsTodoCount = SummaryIsTodoCount,
		};
	}

	public static partial ToolDisplaySpec? Find(str? Name) {
		if (str.IsNullOrWhiteSpace(Name)) {
			return null;
		}
		var Lower = Name!.Trim().ToLowerInvariant();
		// 規格表很小（十幾筆），線性掃描即可；避免每次查詢建字典。
		foreach (var One in Specs) {
			if (str.Equals(One.Name, Lower, StringComparison.Ordinal)) {
				return One;
			}
		}
		return null;
	}

	public static partial str TitleOf(str? Name) {
		var Spec = Find(Name);
		if (Spec is not null) {
			return Spec.Title;
		}
		return Name ?? "";
	}

	public static partial str SummaryOf(str? Name, str? ArgsJson) {
		// 1: 空參數沒有摘要可算。
		if (str.IsNullOrWhiteSpace(ArgsJson)) {
			return "";
		}
		var Spec = Find(Name);
		var Keys = Spec is not null && Spec.SummaryArgKeys.Count > 0
			? Spec.SummaryArgKeys
			: FallbackSummaryKeys;

		try {
			// 2: 只解析參數物件；非物件不猜內容。
			using var Doc = JsonDocument.Parse(ArgsJson!);
			var Root = Doc.RootElement;
			if (Root.ValueKind != JsonValueKind.Object) {
				return "";
			}

			// 3: 待辦工具以清單項目數為摘要。
			if (Spec is { SummaryIsTodoCount: true }) {
				if (Root.TryGetProperty("todos", out var Todos) && Todos.ValueKind == JsonValueKind.Array) {
					return Todo.I18n($"待辦清單 · {Todos.GetArrayLength()} 項");
				}
				return Spec.EmptySummaryText ?? "";
			}

			// 4: 依序取第一個非空白字串參數，只留第一行。
			foreach (var Key in Keys) {
				if (Root.TryGetProperty(Key, out var Val) && Val.ValueKind == JsonValueKind.String) {
					var Text = Val.GetString();
					if (!str.IsNullOrWhiteSpace(Text)) {
						return FirstLine(Text!);
					}
				}
			}
			return Spec?.EmptySummaryText ?? "";
		}
		catch (JsonException) {
			// 5: 串流中的 args 可能還不是完整 JSON；顯示原文第一行，不讓整行空白。
			var Raw = ArgsJson!.Trim();
			return Raw == "{}" ? "" : FirstLine(Raw);
		}
	}

	[Doc("摘要只取第一行，避免多行命令或說明把一行撐爆。")]
	static str FirstLine(str Text) {
		var Nl = Text.IndexOfAny(['\r', '\n']);
		return (Nl < 0 ? Text : Text[..Nl]).Trim();
	}
}
