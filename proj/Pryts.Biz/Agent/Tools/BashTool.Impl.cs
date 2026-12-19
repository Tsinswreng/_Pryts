namespace Pryts.Biz.Agent.Tools;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 BashTool 的函數實現，聲明見 BashTool.cs。
public partial class BashTool {
	public partial BashTool(SvcJobs Jobs) {
		this.Jobs = Jobs;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限先於一切。只讀模式不執行任何命令。
		if (Ctx.Perm == EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Executing commands requires Full mode."
			);
		}

		// 2: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("command", out var Command, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetStr("description", out var Description, out var EDesc)) {
			return ToolOuts.Err(EDesc!);
		}
		if (str.IsNullOrWhiteSpace(Description)) {
			return ToolOuts.Err("Argument `description` must be a non-empty string.");
		}
		if (!A.TryGetI64("timeout_ms", DefaultTimeoutMs, out var TimeoutMs, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetBool("run_in_background", false, out var RunInBackground, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (!A.TryGetBool("allow_dangerous", false, out var AllowDangerous, out var E4)) {
			return ToolOuts.Err(E4!);
		}
		if (TimeoutMs < 0) {
			return ToolOuts.Err("Argument `timeout_ms` must be >= 0; 0 disables the timeout.");
		}
		TimeoutMs = Math.Min(TimeoutMs, MaxTimeoutMs);

		// 3: 命令閘門。危險命令在找 bash、起進程之前就攔下。
		//    配置按本次調用的會話與工作目錄解析（審查架-3）；不讀全局游標。
		var CfgCur = Cfg?.CurFor(Ctx.SessId, Ctx.Cwd);
		if (!TryCmdGate(Command, CfgCur, AllowDangerous, out var GateError, out var BypassNotice)) {
			return ToolOuts.Err(GateError!);
		}

		// 4: 找 bash。Windows 上找不到就回可操作的說明，不退化成 cmd。
		if (!BashLocator.TryFind(out var BashPath, out var BErr)) {
			return ToolOuts.Err(BErr!);
		}

		// 5: 工作目錄必須存在，否則進程起不來且錯誤訊息會很含糊。
		if (!Directory.Exists(Ctx.Cwd)) {
			return ToolOuts.Err($"Session working directory does not exist: {Ctx.Cwd}");
		}

		// 6: 背景模式只負責起進程，輸出由管理器持續收集。
		if (RunInBackground) {
			try {
				var Id = Jobs.Start(Ctx.SessId, Command, Ctx.Cwd, BashPath, TimeoutMs);
				var Prefix = str.IsNullOrWhiteSpace(BypassNotice) ? "" : BypassNotice + "\n";
				return ToolOuts.Ok(
					Prefix
					+ $"Started background job `{Id}`. "
					+ "Use `job_output` to read its output (with `since` for incremental reads) and `job_kill` to stop it."
				);
			} catch (Exception ex) when (
				ex is Win32Exception
				or InvalidOperationException
				or IOException
			) {
				return ToolOuts.Err($"Failed to start background bash: {ex.Message}");
			}
		}

		// 7: 前台模式：同步收集輸出，等退出或超時。
		return await RunForeground(Command, Ctx.Cwd, BashPath, TimeoutMs, Ctx.SessId, BypassNotice, Ct);
	}

	[Doc("前台執行：合併輸出、串流落檔、等退出、超時殺整棵進程樹。")]
	async Task<ToolOut> RunForeground(
		str Command
		,str Cwd
		,str BashPath
		,i64 TimeoutMs
		,str SessId
		,str? BypassNotice
		,CT Ct
	) {
		// 1: 進程組裝走共用工廠——與背景任務同一份編碼與引號策略。
		var Psi = BashProcessFactory.MkStartInfo(BashPath, Cwd, Command);

		var Buf = new OutputBuf();
		using var Proc = new Process { StartInfo = Psi };

		try {
			Proc.Start();
		} catch (Exception ex) when (
			ex is Win32Exception
			or InvalidOperationException
			or IOException
		) {
			return ToolOuts.Err($"Failed to start bash `{BashPath}`: {ex.Message}");
		}

		// 2: 串流 spill 泵即刻開起。完整輸出邊收邊寫進檔案,
		//    記憶體裏不再積整份輸出(先前 `Full` 無上限的做法在數百 MB 輸出時會吃光記憶體)。
		//    開不起來不致命: 輸出照收, 只是截斷時無檔可指。
		var SpillPump = SpillLinePump.TryOpen(Spill, SessId, "bash(foreground)");

		// 3: 直接讀原始位元組並共用解碼器；不用 OutputDataReceived，
		//    否則拿到的是已解碼字串，無法在非法 UTF-8 時退 GBK。
		void OnLine(str Line) {
			AppendCapped(Buf, Line);
			SpillPump?.Write(Line);
		}
		var OutPump = BashOutput.PumpAsync(
			Proc.StandardOutput.BaseStream
			,OnLine
			,Ct
		);
		var ErrPump = BashOutput.PumpAsync(
			Proc.StandardError.BaseStream
			,OnLine
			,Ct
		);

		// 4: 等退出；有超時就與延時任務賽跑。
		var ExitTask = Proc.WaitForExitAsync(Ct);
		var TimedOut = false;

		try {
			if (TimeoutMs > 0) {
				var DelayTask = Task.Delay(TimeSpan.FromMilliseconds(TimeoutMs), Ct);
				var Done = await Task.WhenAny(ExitTask, DelayTask);
				if (Done != ExitTask) {
					// 延時先到不等於真的超時：進程可能剛好在同一刻結束。
					// 取消不在此處理；讓下面的 await 把 OCE 原樣拋出，引擎才知道是被取消。
					if (!Ct.IsCancellationRequested && !Proc.HasExited) {
						TimedOut = true;
						// 殺整棵進程樹走共用 helper(背景任務同一份)。
						BashProcessFactory.TryKillTree(Proc);
					}
				}
			}

			// 5: 等進程真的結束。用異步等待，不阻塞 UI 執行緒；
			//    孫進程仍持有管道時最多等 5 秒，之後用目前收到的輸出收尾。
			try {
				await ExitTask.WaitAsync(TimeSpan.FromSeconds(5));
			} catch (TimeoutException) {
				// 管道仍被孫進程持有；不要無限等，輸出已足夠回報。
			}
		} catch (OperationCanceledException) {
			// 取消一律殺整棵進程樹，再把取消原樣丟回引擎；
			// 吞成一般 ToolOut 會讓引擎以為工具正常結束而多跑一步。
			BashProcessFactory.TryKillTree(Proc);
			try {
				await ExitTask.WaitAsync(TimeSpan.FromSeconds(5));
			} catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) {
				// 進程已殺；等待只是為了收尾輸出，逾時或再次取消都不影響。
			}
			// 取消路徑也要把 spill 收乾淨: 別留下半份檔案讓模型誤以為是完整輸出。
			if (SpillPump is not null) {
				await SpillPump.FinishAsync(Keep: Buf.Truncated, CancellationToken.None);
			}
			throw;
		}

		// 等輸出讀取器把管道裡剩下的資料解完；孫進程仍持有管道時最多再等 5 秒。
		try {
			await Task.WhenAll(OutPump, ErrPump).WaitAsync(TimeSpan.FromSeconds(5));
		} catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) {
			// 管道仍被孫進程持有；用目前收到的輸出收尾。
		}

		i32? ExitCode = null;
		try {
			ExitCode = Proc.ExitCode;
		} catch (InvalidOperationException) {
			// 進程尚未結束（例如孫進程仍持有管道）；退出碼留空。
		}

		var Content = BuildContent(Buf, ExitCode, TimedOut, TimeoutMs);

		// 6: 截斷時 spill 檔就是完整輸出; 串流寫入早已完成, 這裡只收尾取路徑。
		//    沒截斷就把 spill 檔刪掉——它只是保險, 模型不需要。
		if (SpillPump is not null) {
			var R = await SpillPump.FinishAsync(Buf.Truncated, Ct);
			if (R.Ok) {
				Content += SvcSpill.MkNotice(R) + "\n";
			}
		}

		if (!str.IsNullOrWhiteSpace(BypassNotice)) {
			Content = BypassNotice + "\n" + Content;
		}

		var IsError = TimedOut || (ExitCode is not null && ExitCode != 0);
		return IsError ? ToolOuts.Err(Content) : ToolOuts.Ok(Content);
	}

	[Doc("把一行追加到合併輸出；給模型的份超過上限就截斷並標記，完整份超過上限就停止累積。")]
	static void AppendCapped(OutputBuf Buf, str Line) {
		// 兩個輸出泵在執行緒池上並行進來；StringBuilder 與旗標都必須在同一把鎖內。
		lock (Buf.Gate) {
			// 1: 給模型的份: 超上限就截到剛好並標記, 之後只進完整份。
			if (!Buf.Truncated) {
				var Cost = Line.Length + 1;
				if (Buf.Sb.Length + Cost > MaxOutputChars) {
					var Remain = MaxOutputChars - Buf.Sb.Length;
					if (Remain > 0) {
						Buf.Sb.Append(Line, 0, (i32)Math.Min(Remain, Line.Length));
					}
					Buf.Truncated = true;
				} else {
					Buf.Sb.Append(Line).Append('\n');
				}
			}

			// 2: 完整份(記憶體暫存): 有 {{nameof(MaxFullChars)}} 上限, 與背景任務一致。
			//    超過就不再留——完整內容由串流 spill 邊收邊寫, 這份只是兜底。
			if (Buf.Full.Length < MaxFullChars) {
				var Remain = MaxFullChars - Buf.Full.Length;
				var Take = (i32)Math.Min(Remain, Line.Length);
				if (Take > 0) {
					Buf.Full.Append(Line, 0, Take);
				}
				if (Take < Line.Length) {
					Buf.FullCapped = true;
				}
			} else {
				Buf.FullCapped = true;
			}
		}
	}

	[Doc("組最終正文：輸出、超時說明、截斷說明、退出碼。")]
	static str BuildContent(OutputBuf Buf, i32? ExitCode, bool TimedOut, i64 TimeoutMs) {
		str Text;
		bool Truncated;
		lock (Buf.Gate) {
			Text = Buf.Sb.ToString();
			Truncated = Buf.Truncated;
		}

		var Sb = new StringBuilder(Text);
		if (Sb.Length > 0 && Sb[^1] != '\n') {
			Sb.Append('\n');
		}
		if (TimedOut) {
			Sb.Append($"[timeout: process tree killed after {TimeoutMs} ms]\n");
		}
		if (Truncated) {
			Sb.Append($"[output truncated at {MaxOutputChars} characters]\n");
		}
		Sb.Append($"[exit code: {ExitCode?.ToString() ?? "null"}]\n");
		return Sb.ToString();
	}

	private partial bool TryCmdGate(
		str Command
		,AgentCfg? CfgCur
		,bool AllowDangerous
		,out str? BlockError
		,out str? BypassNotice
	) {
		BlockError = null;
		BypassNotice = null;
		if (CfgCur is null || !CfgCur.CmdGateEnabled) {
			return true;
		}

		// 1: 疊加語義。內建詞法攔截(git 寫入／rm 遞歸強制／del 遞歸)永遠先跑——
		//    它是底線, 配置的存在不該撤掉它。
		CmdGateRule? Hit = null;
		if (TryLexicalDanger(ShellTokens.Split(Command), out var LexNote)) {
			Hit = new CmdGateRule { Pattern = "(lexical)", Note = LexNote };
		}

		// 2: 內建預設正則＋配置自訂規則的合併清單。
		//    GetMergedGateRules 保證預設 6 條恆在, 自訂規則疊加其後——
		//    不再是「配置即替換」。
		if (Hit is null && TryMatchCmdGate(GetMergedGateRules(CfgCur.CmdGateRulesJson), Command, out var RuleHit)) {
			Hit = RuleHit;
		}

		if (Hit is null) {
			return true;
		}

		if (AllowDangerous) {
			BypassNotice = $"[已繞過閘門] 命令命中危險規則：{Hit.Note}（pattern: {Hit.Pattern}）";
			AppLog.Warn(
				$"Command gate bypassed by allow_dangerous=true. Rule: {Hit.Pattern}. "
				+ $"Reason: {Hit.Note}. Command: {Command}"
			);
			return true;
		}

		BlockError =
			$"Command blocked by the command gate. Reason: {Hit.Note}. Rule: {Hit.Pattern}. "
			+ "Read-only commands are allowed. If you are certain this is safe, retry with `allow_dangerous: true`.";
		return false;
	}

	[Doc("詞法判斷：git 全局選項、rm 選項集合、del 遞歸；不靠整串正則。")]
	static bool TryLexicalDanger(IList<str> Tokens, out str Note) {
		Note = "";

		// 1: git。先找 git token，再跳過會帶值的全局選項，最後看子命令。
		var Git = Tokens.IndexOf("git");
		if (Git >= 0) {
			var i = Git + 1;
			while (i < Tokens.Count) {
				var T = Tokens[i];
				if (T is "-C" or "-c" or "--git-dir" or "--work-tree" or "--namespace") {
					i += 2;
					continue;
				}
				if (T.StartsWith("--git-dir=", StringComparison.Ordinal)
					|| T.StartsWith("--work-tree=", StringComparison.Ordinal)
					|| T.StartsWith("--namespace=", StringComparison.Ordinal)
					|| (T.StartsWith("-C", StringComparison.Ordinal) && T.Length > 2)
					|| (T.StartsWith("-c", StringComparison.Ordinal) && T.Length > 2)) {
					i++;
					continue;
				}
				break;
			}
			if (i < Tokens.Count) {
				var Sub = Tokens[i];
				if (Sub is "add" or "commit" or "push" or "reset" or "checkout"
					or "restore" or "clean" or "merge" or "rebase") {
					Note = $"git {Sub}";
					return true;
				}
				if (Sub == "submodule") {
					foreach (var T in Tokens.Skip(i + 1)) {
						if (T is "add" or "update" or "init" or "deinit" or "sync" or "foreach") {
							Note = "git submodule mutation";
							return true;
						}
					}
				}
				if (Sub == "tag") {
					// 只放行純列出/驗證與完全無參數; 其餘(建立、刪除、簽章)都算寫入。
					var Args = Tokens.Skip(i + 1).ToList();
					if (Args.Count == 0) {
						return false;
					}
					if (Args.Any(T => T is "-d" or "-D" or "-a" or "-s" or "-f" or "-m" or "-u" or "-e"
						or "--delete" or "--annotate" or "--sign" or "--force"
						or "--message" or "--local-user")) {
						Note = "git tag write";
						return true;
					}
					var ListOrVerify = Args.Any(T => T is "-l" or "--list" or "-v" or "--verify");
					if (ListOrVerify) {
						return false;
					}
					// 任何非選項參數(標籤名)都是建立。
					if (Args.Any(T => !T.StartsWith("-", StringComparison.Ordinal))) {
						Note = "git tag create";
						return true;
					}
				}
				if (Sub == "branch") {
					var Args = Tokens.Skip(i + 1).ToList();
					if (Args.Count == 0) {
						return false;
					}
					if (Args.Any(T => T is "-d" or "-D" or "-m" or "-M")) {
						Note = "git branch mutation";
						return true;
					}
					var ReadOnly = Args.Any(T => T is "-l" or "--list" or "-a" or "-r" or "--show-current");
					if (ReadOnly && !Args.Any(T => !T.StartsWith("-", StringComparison.Ordinal))) {
						return false;
					}
					if (Args.Any(T => !T.StartsWith("-", StringComparison.Ordinal))) {
						Note = "git branch create";
						return true;
					}
				}
				if (Sub == "config" && Tokens.Skip(i + 1).Any(T => T == "--global")) {
					Note = "git global config change";
					return true;
				}
			}
		}

		// 2: rm。只要選項集合同時有遞歸與強制就算危險，不管是否同一 token。
		var Rm = Tokens.IndexOf("rm");
		if (Rm >= 0) {
			var Rec = false;
			var Force = false;
			foreach (var T in Tokens.Skip(Rm + 1)) {
				if (T is "|" or ";" or ">" or "<") {
					break;
				}
				if (!T.StartsWith("-", StringComparison.Ordinal)) {
					continue;
				}
				if (T.Contains('r', StringComparison.OrdinalIgnoreCase) || T == "--recursive") {
					Rec = true;
				}
				if (T.Contains('f', StringComparison.OrdinalIgnoreCase) || T == "--force") {
					Force = true;
				}
			}
			if (Rec && Force) {
				Note = "recursive forced removal";
				return true;
			}
		}

		// 3: del /s 或 /q 的遞歸刪除。
		var Del = Tokens.IndexOf("del");
		if (Del >= 0 && Tokens.Skip(Del + 1).Any(T => T is "/s" or "/q" or "/S" or "/Q")) {
			Note = "Windows recursive delete";
			return true;
		}

		return false;
	}

	[Doc($$"""
	取得「內建預設＋自訂」的合併規則清單; 以配置字串為鍵快取, 字串沒變就不重建。

	*疊加語義*: 清單恆以 {{nameof(DefaultCmdGateRules)}} 的 6 條開頭;
	配置了自訂規則時接在其後。配置為空或壞掉時, 合併結果就是純內建預設——
	也就是說, 無論配置怎麼寫, 內建攔截都在。
	""")]
	private partial IList<CmdGateRule> GetMergedGateRules(str Raw) {
		lock (RuleGate) {
			if (CachedRules is not null && str.Equals(CachedRuleRaw, Raw, StringComparison.Ordinal)) {
				return CachedRules;
			}
			// 1: 自訂規則。空配置=沒有自訂; 壞 JSON 也只丟棄自訂(內建預設仍在合併結果裏)。
			var Customs = str.IsNullOrWhiteSpace(Raw)
				? []
				: ParseCmdGateRules(Raw);
			// 2: 內建預設在前、自訂在後, 合成一個清單一次匹配。
			var Merged = DefaultCmdGateRules().Concat(Customs).ToList();
			foreach (var Rule in Merged) {
				if (Rule.Rx is not null) {
					continue;
				}
				try {
					Rule.Rx = new Regex(
						Rule.Pattern
						,RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled
						,TimeSpan.FromSeconds(1)
					);
				} catch (ArgumentException ex) {
					AppLog.Warn($"Invalid command gate regex `{Rule.Pattern}`; skipped: {ex.Message}");
				}
			}
			CachedRules = Merged.Where(R => R.Rx is not null).ToList();
			CachedRuleRaw = Raw;
			return CachedRules;
		}
	}

	private static partial IList<CmdGateRule> DefaultCmdGateRules() {
		return [
			new CmdGateRule {
				Pattern = @"\bformat\s+[a-zA-Z]:",
				Note = "format a drive",
			},
			new CmdGateRule {
				Pattern = @"\bshutdown\b",
				Note = "shut down the machine",
			},
			new CmdGateRule {
				Pattern = @"\bchmod\s+777\b",
				Note = "world-writable permissions",
			},
			new CmdGateRule {
				Pattern = @"\b(?:curl|wget)\b[^\n|]*\|\s*(?:sudo\s+)?(?:sh|bash)\b",
				Note = "pipe a download into a shell",
			},
			new CmdGateRule {
				Pattern = @"\bdd\s+[^\n]*of=/dev/sd[a-z]",
				Note = "raw disk write",
			},
			new CmdGateRule {
				Pattern = @">\s*/dev/sd[a-z]",
				Note = "raw disk write",
			},
		];
	}

	private static partial IList<CmdGateRule> ParseCmdGateRules(str Raw) {
		try {
			using var Doc = JsonDocument.Parse(Raw);
			if (Doc.RootElement.ValueKind != JsonValueKind.Array) {
				AppLog.Warn("Command gate rules must be a JSON array; custom rules are ignored.");
				return [];
			}

			var Rules = new List<CmdGateRule>();
			foreach (var Elem in Doc.RootElement.EnumerateArray()) {
				if (Elem.ValueKind != JsonValueKind.Object
					|| !Elem.TryGetProperty("pattern", out var PatternElem)
					|| PatternElem.ValueKind != JsonValueKind.String) {
					continue;
				}
				var Pattern = PatternElem.GetString();
				if (str.IsNullOrWhiteSpace(Pattern)) {
					continue;
				}

				var Level = "block";
				if (Elem.TryGetProperty("level", out var LevelElem)
					&& LevelElem.ValueKind == JsonValueKind.String) {
					Level = LevelElem.GetString() ?? "block";
				}
				if (string.Equals(Level, "allow", StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				if (!string.Equals(Level, "block", StringComparison.OrdinalIgnoreCase)) {
					AppLog.Warn($"Unknown command gate level `{Level}`; treating the rule as block.");
				}

				var Note = "Command matched a dangerous pattern.";
				if (Elem.TryGetProperty("note", out var NoteElem)
					&& NoteElem.ValueKind == JsonValueKind.String) {
					Note = NoteElem.GetString() ?? Note;
				}
				Rules.Add(new CmdGateRule { Pattern = Pattern!.Trim(), Note = Note });
			}
			return Rules;
		} catch (JsonException ex) {
			// 壞 JSON 只丟棄自訂部分; 內建預設恆在合併結果裏, 安全底線不受影響。
			AppLog.Warn($"Invalid command gate rules JSON; custom rules are ignored: {ex.Message}");
			return [];
		}
	}

	private static partial bool TryMatchCmdGate(
		IList<CmdGateRule> Rules
		,str Command
		,out CmdGateRule? Hit
	) {
		Hit = null;
		foreach (var Rule in Rules) {
			try {
				if (Rule.Rx is not null && Rule.Rx.IsMatch(Command)) {
					Hit = Rule;
					return true;
				}
			} catch (RegexMatchTimeoutException) {
				AppLog.Warn($"Command gate regex timed out: `{Rule.Pattern}`; skipped.");
			}
		}
		return false;
	}
}
