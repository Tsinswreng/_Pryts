using Pryts.Headless;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 實現文件：只放 TestHeadlessArgs 分片的實現，聲明見 TestHeadlessArgs.cs。

public partial class TestHeadless {
	public partial void RegisterHeadlessArgs() {
		this.AddTestCase(nameof(Args_Run_ParsesAllOptions), Args_Run_ParsesAllOptions!);
		this.AddTestCase(nameof(Args_EqualsForm_And_Session), Args_EqualsForm_And_Session!);
		this.AddTestCase(nameof(Args_MissingValue_Error), Args_MissingValue_Error!);
		this.AddTestCase(nameof(Args_UnknownOption_Error), Args_UnknownOption_Error!);
		this.AddTestCase(nameof(Args_NoMode_Error), Args_NoMode_Error!);
		this.AddTestCase(nameof(Args_BothModes_Error), Args_BothModes_Error!);
		this.AddTestCase(nameof(Args_ListWithRunOptions_Error), Args_ListWithRunOptions_Error!);
		this.AddTestCase(nameof(Args_Delete_Parsed), Args_Delete_Parsed!);
		this.AddTestCase(nameof(Args_Delete_WithRun_Error), Args_Delete_WithRun_Error!);
		this.AddTestCase(nameof(Args_SysPrompt_And_Cfg_Parsed), Args_SysPrompt_And_Cfg_Parsed!);
		this.AddTestCase(nameof(Args_SysPrompt_OnlyWithRun), Args_SysPrompt_OnlyWithRun!);
	}

	public partial async Task<nil> Args_Run_ParsesAllOptions(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(
			["--run", "你好", "--cwd", "/tmp/work", "--model", "m1", "--json", "--verbose"],
			out var Parsed,
			out var Error
		);

		T(Ok, $"應解析成功，錯誤：{Error}");
		T(Error is null, "成功時不該有錯誤訊息");
		T(Parsed.Mode == EHeadlessMode.Run, "模式應是 Run");
		T(Parsed.Prompt == "你好", $"提示詞應保留，實際 '{Parsed.Prompt}'");
		T(Parsed.Cwd == "/tmp/work", $"工作目錄應保留，實際 '{Parsed.Cwd}'");
		T(Parsed.Model == "m1", $"模型應保留，實際 '{Parsed.Model}'");
		T(Parsed.Json, "應開啟 JSON 模式");
		T(Parsed.Verbose, "應開啟 verbose 模式");
		T(Parsed.SessionId is null, "沒給 --session 時應為 null");
		return NIL;
	}

	public partial async Task<nil> Args_EqualsForm_And_Session(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(
			["--run=續用", "--session=01ABC", "--json"],
			out var Parsed,
			out var Error
		);

		T(Ok, $"應解析成功，錯誤：{Error}");
		T(Parsed.Prompt == "續用", $"行內值應被取出，實際 '{Parsed.Prompt}'");
		T(Parsed.SessionId == "01ABC", $"會話 id 應保留，實際 '{Parsed.SessionId}'");
		T(Parsed.Json, "應開啟 JSON 模式");
		return NIL;
	}

	public partial async Task<nil> Args_MissingValue_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(["--run"], out _, out var Error);
		T(!Ok, "缺少提示詞時應失敗");
		T(Error is not null && Error.Contains("--run", StringComparison.Ordinal), $"錯誤應指出選項，實際 '{Error}'");

		// 下一個參數是另一個選項時，不能把它當成值吃掉。
		var Ok2 = HeadlessArgs.TryParse(["--cwd", "--json", "--list"], out _, out var Error2);
		T(!Ok2, "值被下一個選項佔用時應失敗");
		T(Error2 is not null && Error2.Contains("--cwd", StringComparison.Ordinal), $"錯誤應指出選項，實際 '{Error2}'");
		return NIL;
	}

	public partial async Task<nil> Args_UnknownOption_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(["--run", "x", "--bogus", "1"], out _, out var Error);
		T(!Ok, "未知選項應失敗");
		T(Error is not null && Error.Contains("未知", StringComparison.Ordinal), $"錯誤應說明未知選項，實際 '{Error}'");
		return NIL;
	}

	public partial async Task<nil> Args_NoMode_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse([], out _, out var Error);
		T(!Ok, "沒有模式時應失敗");
		T(Error is not null && Error.Contains("--run", StringComparison.Ordinal), $"錯誤應提示用法，實際 '{Error}'");
		return NIL;
	}

	public partial async Task<nil> Args_BothModes_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(["--run", "x", "--list"], out _, out var Error);
		T(!Ok, "兩個模式同時給應失敗");
		T(Error is not null, "應有錯誤訊息");
		return NIL;
	}

	public partial async Task<nil> Args_ListWithRunOptions_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(["--list", "--cwd", "/x"], out _, out var Error);
		T(!Ok, "列表模式不該接受 --cwd");
		T(Error is not null && Error.Contains("--list", StringComparison.Ordinal), $"錯誤應說明原因，實際 '{Error}'");

		// 純列表是合法的。
		var Ok2 = HeadlessArgs.TryParse(["--list"], out var Parsed2, out var Error2);
		T(Ok2 && Error2 is null, "單獨 --list 應合法");
		T(Parsed2.Mode == EHeadlessMode.List, "模式應是 List");
		return NIL;
	}
}


public partial class TestHeadless {
	public partial async Task<nil> Args_Delete_Parsed(obj? O) {
		var T = Assert.IsTrue;
		var Id = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
		var Ok = HeadlessArgs.TryParse(["--delete", Id], out var Parsed, out var Error);
		T(Ok, $"應解析成功，錯誤：{Error}");
		T(Parsed.Mode == EHeadlessMode.Delete, "模式應是 Delete");
		T(Parsed.DeleteId == Id, $"應記下要刪的 id，實際 '{Parsed.DeleteId}'");
		return NIL;
	}

	public partial async Task<nil> Args_Delete_WithRun_Error(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(
			["--delete", "01ARZ3NDEKTSV4RRFFQ69G5FAV", "--run", "hi"],
			out _,
			out var Error
		);
		T(!Ok, "兩個模式同時給應失敗");
		T(Error is not null && Error.Contains("只能選一個", StringComparison.Ordinal), $"錯誤應說明衝突，實際 '{Error}'");
		return NIL;
	}

	public partial async Task<nil> Args_SysPrompt_And_Cfg_Parsed(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(
			["--run", "你好", "--sys-prompt", "你是一隻貓", "--cfg", "C:/x.json"],
			out var Parsed,
			out var Error
		);
		T(Ok, $"應解析成功，錯誤：{Error}");
		T(Parsed.SysPrompt == "你是一隻貓", $"系統提示應保留，實際 '{Parsed.SysPrompt}'");
		T(Parsed.CfgPath == "C:/x.json", $"配置路徑應保留，實際 '{Parsed.CfgPath}'");
		return NIL;
	}

	public partial async Task<nil> Args_SysPrompt_OnlyWithRun(obj? O) {
		var T = Assert.IsTrue;
		var Ok = HeadlessArgs.TryParse(
			["--list", "--sys-prompt", "x"], out _, out var Error
		);
		T(!Ok, "--list 配 --sys-prompt 應失敗");
		T(Error is not null && Error.Contains("--sys-prompt", StringComparison.Ordinal), $"錯誤應指出選項，實際 '{Error}'");

		var Ok2 = HeadlessArgs.TryParse(
			["--delete", "01ARZ3NDEKTSV4RRFFQ69G5FAV", "--sys-prompt", "x"], out _, out var Error2
		);
		T(!Ok2, "--delete 配 --sys-prompt 應失敗");
		T(Error2 is not null, "應有錯誤訊息");
		return NIL;
	}
}
