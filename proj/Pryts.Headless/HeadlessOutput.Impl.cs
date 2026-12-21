namespace Pryts.Headless;

using Pryts.Core.Infra.Json;
using Pryts.Core.Session;
using Tsinswreng.CsCore;
using Tsinswreng.CsTempus;

// 實現文件：只放 HeadlessOutput 的實現，聲明見 HeadlessOutput.cs。

public partial class HeadlessOutput {

	public partial void EmitEv(SessEv Ev) {
		// 1: JSON 模式：所有事件一行 JSON，全部走標準輸出（正文就是其中的 AssistantMsg）。
		if (Json) {
			Out.WriteLine(MkJsonLine(Ev));
			Out.Flush();
			return;
		}

		// 2: 人類可讀模式：正文走 stdout，其餘一律 stderr。
		switch (Ev.Type) {
			case ESessEvType.AssistantMsg:
				if (!str.IsNullOrWhiteSpace(Ev.Text)) {
					Out.WriteLine(Ev.Text);
					Out.Flush();
				}
				break;

			case ESessEvType.ToolCall:
				EmitHuman(MkToolCallLine(Ev));
				break;

			case ESessEvType.ToolResult:
				EmitHuman(MkToolResultLine(Ev));
				break;

			case ESessEvType.Usage:
				EmitHuman(MkUsageLine(Ev));
				break;

			case ESessEvType.TurnEnd:
				EmitHuman(MkTurnEndLine(Ev));
				break;

			case ESessEvType.Compact:
				EmitHuman(MkCompactLine(Ev));
				break;

			case ESessEvType.Err:
				EmitErr(Ev.ErrMsg ?? Ev.Text ?? "");
				break;

			default:
				// UserMsg／TurnStart／SessMeta／CfgChange／Todo／Subagent 不是這條命令要顯示的東西。
				break;
		}
	}

	public partial void EmitHuman(str Line) {
		Err.WriteLine(Line);
		Err.Flush();
	}

	public partial void EmitErr(str Message) {
		EmitHuman("[錯誤] " + Message);
		var Hint = MkHint(Message);
		if (Hint is not null) {
			EmitHuman(Hint);
		}
	}

	public static partial str? MkHint(str Message) {
		// 1: 沒有金鑰是最常見的首次失敗；只丟配置鍵名等於叫人自己去翻代碼。
		if (Message.Contains("ApiKey", StringComparison.Ordinal)
			|| Message.Contains("config value is empty", StringComparison.OrdinalIgnoreCase)) {
			return "[提示] 請在設定裏填 API 金鑰（App.Rw.json 的 ApiKey），"
				+ "或用 --cfg 指定含金鑰的配置檔。";
		}

		// 2: 連不上或認證失敗也給方向，而不是只回一句英文。
		if (Message.Contains("401", StringComparison.Ordinal)
			|| Message.Contains("Unauthorized", StringComparison.OrdinalIgnoreCase)) {
			return "[提示] 認證失敗：請確認 API 金鑰是否正確、是否過期。";
		}
		return null;
	}

	public static partial str MkJsonLine(SessEv Ev) {
		// 走源生成的型別資訊：AOT 安全，且與會話日誌用同一套序列化。
		return AppJson.Inst.Serialize(Ev, AppJsonCtx.Default.SessEv);
	}

	public static partial str MkToolCallLine(SessEv Ev) {
		// 參數只給摘要：完整 JSON 可能幾百 KB，命令行不需要。
		return $"[工具] {Ev.ToolName ?? "?"} {Clip(Ev.ArgsJson, 200)}";
	}

	public static partial str MkToolResultLine(SessEv Ev) {
		var Head = Ev.IsError == true
			? $"[工具結果失敗] {Ev.ToolName ?? "?"}"
			: $"[工具結果] {Ev.ToolName ?? "?"}";
		return $"{Head}: {Clip(Ev.Result, 500)}";
	}

	public static partial str MkUsageLine(SessEv Ev) {
		return "[用量] 輸入 " + (Ev.InTokens?.ToString() ?? "?")
			+ "／輸出 " + (Ev.OutTokens?.ToString() ?? "?")
			+ (Ev.CacheHitTokens is null ? "" : "／快取 " + Ev.CacheHitTokens);
	}

	public static partial str MkCompactLine(SessEv Ev) {
		return $"[壓縮] 摘要 {Ev.Text?.Length ?? 0} 字";
	}

	public static partial str MkTurnEndLine(SessEv Ev) {
		return $"[結束] {Ev.StopReason ?? "?"}";
	}

	public static partial str MkListLine(SessMeta Meta) {
		// 1: 沒有標題時給一句佔位，避免輸出像少了一欄。
		var Title = str.IsNullOrWhiteSpace(Meta.Title) ? "(無標題)" : Meta.Title;
		// 2: 更新時間用本地時間；Unix 毫秒對人沒有意義。
		var Time = DateTimeOffset
			.FromUnixTimeMilliseconds(Meta.UpdatedAt)
			.ToLocalTime()
			.ToString("yyyy-MM-dd HH:mm:ss");
		// 3: 用 TAB 分隔：id 是 ULID 不含空白，標題可能含空白，TAB 對 cut/awk 最省事。
		return $"{Meta.Id}\t{Title}\t{Time}";
	}

	public static partial str Clip(str? Text, i32 Max) {
		var OneLine = (Text ?? "")
			.Replace("\r\n", " ")
			.Replace('\n', ' ')
			.Replace('\r', ' ')
			.Replace('\t', ' ')
			.Trim();
		if (Max <= 0) {
			return OneLine.Length == 0 ? "" : "…";
		}
		if (OneLine.Length <= Max) {
			return OneLine;
		}
		return OneLine[..Max] + "…";
	}
}
