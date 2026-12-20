namespace Pryts.Test.Agent.Tools;

using Pryts.Biz.Agent;
using Pryts.Biz.Agent.Tools;
using Tsinswreng.CsTreeTest;

// 實現文件：只放輸出溢出落檔用例的實現，聲明見 TestSpill.cs。
public partial class TestTools {
	public partial void RegisterSpill() {
		this.AddTestCase(nameof(Read_Truncated_SpillsFullFile), Read_Truncated_SpillsFullFile!);
		this.AddTestCase(nameof(Read_NotTruncated_NoSpill), Read_NotTruncated_NoSpill!);
		this.AddTestCase(nameof(Glob_Truncated_SpillsFullList), Glob_Truncated_SpillsFullList!);
		this.AddTestCase(nameof(Grep_Truncated_SpillsFullMatches), Grep_Truncated_SpillsFullMatches!);
		this.AddTestCase(nameof(Bash_Truncated_SpillsFullOutput), Bash_Truncated_SpillsFullOutput!);
	}

	public partial async Task<nil> Read_Truncated_SpillsFullFile(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		var File = Tmp.P("big.txt");

		// 2200 行 > 預設 2000 行上限，保證會被截斷。
		var Full = string.Join(
			"\n"
			,Enumerable.Range(1, 2200).Select(Index => $"line{Index}")
		) + "\n";
		await System.IO.File.WriteAllTextAsync(File, Full, CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new ReadFileTool { Spill = Spill }
			,ToolTestKit.J(("path", File))
			,Tmp.Path
		);

		T(!Out.IsError, $"讀檔不該失敗：{Out.Content}");
		T(Out.Content.Contains("[已截斷]"), $"應有截斷提示，實際末尾：{Out.Content[^200..]}");

		var SpillPath = ToolTestKit.ExtractSpillPath(Out.Content);
		T(!str.IsNullOrWhiteSpace(SpillPath), $"訊息應含 spill 路徑，實際：{Out.Content[^200..]}");
		T(System.IO.File.Exists(SpillPath), $"spill 檔應存在：{SpillPath}");
		T(
			await System.IO.File.ReadAllTextAsync(SpillPath, CancellationToken.None) == Full
			,"spill 檔內容應是完整檔案"
		);

		// 讀回的路徑必須能過 ToolPath 圍籬。
		var Back = await ToolTestKit.Run(
			new ReadFileTool { Spill = Spill }
			,ToolTestKit.J(("path", SpillPath))
			,Tmp.Path
		);
		T(!Back.IsError, $"用 read 讀 spilt 檔不該失敗：{Back.Content}");
		T(Back.Content.Contains("line1"), "讀回內容應看得到原本的檔案");
		return NIL;
	}

	public partial async Task<nil> Read_NotTruncated_NoSpill(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		var File = Tmp.P("small.txt");
		await System.IO.File.WriteAllTextAsync(File, "line1\nline2\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new ReadFileTool { Spill = Spill }
			,ToolTestKit.J(("path", File))
			,Tmp.Path
		);

		T(!Out.IsError, $"讀檔不該失敗：{Out.Content}");
		T(!Out.Content.Contains("[已截斷]"), "不該有截斷提示");

		var SpillDir = System.IO.Path.Combine(Tmp.Path, "Data", "sessions", "test-session", "spill");
		T(
			!Directory.Exists(SpillDir) || Directory.GetFiles(SpillDir).Length == 0
			,"未截斷時不該落檔"
		);
		return NIL;
	}

	public partial async Task<nil> Glob_Truncated_SpillsFullList(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		for (var I = 0; I < 201; I++) {
			await System.IO.File.WriteAllTextAsync(
				Tmp.P($"f{I:D3}.txt")
				,"x"
				,CancellationToken.None
			);
		}

		var Out = await ToolTestKit.Run(
			new GlobTool { Spill = Spill }
			,ToolTestKit.J(("pattern", "*.txt"), ("limit", 200))
			,Tmp.Path
		);

		T(!Out.IsError, $"找檔不該失敗：{Out.Content}");
		T(Out.Content.Contains("[已截斷]"), "應有截斷提示");
		var SpillPath = ToolTestKit.ExtractSpillPath(Out.Content);
		T(System.IO.File.Exists(SpillPath), $"spill 檔應存在：{SpillPath}");
		T(
			System.IO.File.ReadAllLines(SpillPath).Length == 201
			,$"spill 應含 201 筆，實際 {System.IO.File.ReadAllLines(SpillPath).Length}"
		);
		return NIL;
	}

	public partial async Task<nil> Grep_Truncated_SpillsFullMatches(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		var File = Tmp.P("hits.txt");
		var Full = string.Join("\n", Enumerable.Repeat("needle", 101)) + "\n";
		await System.IO.File.WriteAllTextAsync(File, Full, CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new GrepTool { Spill = Spill }
			,ToolTestKit.J(("pattern", "needle"), ("maxResults", 100))
			,Tmp.Path
		);

		T(!Out.IsError, $"搜尋不該失敗：{Out.Content}");
		T(Out.Content.Contains("[已截斷]"), "應有截斷提示");
		var SpillPath = ToolTestKit.ExtractSpillPath(Out.Content);
		T(System.IO.File.Exists(SpillPath), $"spill 檔應存在：{SpillPath}");
		T(
			System.IO.File.ReadAllLines(SpillPath).Length == 101
			,$"spill 應含 101 筆，實際 {System.IO.File.ReadAllLines(SpillPath).Length}"
		);
		return NIL;
	}

	public partial async Task<nil> Bash_Truncated_SpillsFullOutput(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		var Jobs = new SvcJobs();
		try {
			var Tool = new BashTool(Jobs) { Spill = Spill };
			var Out = await ToolTestKit.Run(
				Tool
				,ToolTestKit.J(("description", "Run a test command"), ("command", "yes x | head -c 2000200"))
				,Tmp.Path
			);

			T(!Out.IsError, $"命令不該失敗：{Out.Content[..Math.Min(200, Out.Content.Length)]}");
			T(Out.Content.Contains("[已截斷]"), "應有截斷提示");
			var SpillPath = ToolTestKit.ExtractSpillPath(Out.Content);
			T(System.IO.File.Exists(SpillPath), $"spill 檔應存在：{SpillPath}");
			var Info = new System.IO.FileInfo(SpillPath);
			T(Info.Length > 1_000_000, $"spill 應大於 1,000,000 位元組，實際 {Info.Length}");
			T(
				(await System.IO.File.ReadAllTextAsync(SpillPath, CancellationToken.None))
					.All(C => C == 'x' || char.IsWhiteSpace(C))
				,$"spill 內容應是完整的 x；非空白字元 {string.Join(",", System.IO.File.ReadAllText(SpillPath).Where(C => !char.IsWhiteSpace(C)).Distinct())}"
			);
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}
}
