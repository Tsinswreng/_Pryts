namespace Pryts.Ui.Views.Chat;

// 實現文件：只放 SlashCatalog 的函數實現，聲明見 SlashCatalog.cs。
public static partial class SlashCatalog {
	private static partial IList<SlashCmdDef> MkDefs() {
		return [
			new SlashCmdDef {
				Name = "clear",
				Kind = ESlashCmdKind.Clear,
				UsageLine = () => Todo.I18n("/clear                開一個新會話（同一工作目錄）；舊會話仍保留在清單裡"),
				Handler = (Runner, Cmd, Ct) => Runner.RunClear(Ct),
			},
			new SlashCmdDef {
				Name = "compact",
				Kind = ESlashCmdKind.Compact,
				UsageLine = () => Todo.I18n("/compact              立即壓縮上下文"),
				Handler = (Runner, Cmd, Ct) => Runner.RunCompact(Ct),
			},
			new SlashCmdDef {
				Name = "model",
				Kind = ESlashCmdKind.Model,
				UsageLine = () => Todo.I18n("/model [名稱]         顯示目前模型，或切換本會話的模型"),
				Handler = (Runner, Cmd, Ct) => Runner.RunModel(Cmd.Arg, Ct),
			},
			new SlashCmdDef {
				Name = "perm",
				Kind = ESlashCmdKind.Perm,
				UsageLine = () => Todo.I18n("/perm [full|readonly] 顯示目前權限，或切換權限模式"),
				Handler = (Runner, Cmd, Ct) => Runner.RunPerm(Cmd.Arg, Ct),
			},
			new SlashCmdDef {
				Name = "cwd",
				Kind = ESlashCmdKind.Cwd,
				UsageLine = () => Todo.I18n("/cwd [路徑]           顯示目前工作目錄，或切換本會話的工作目錄"),
				Handler = (Runner, Cmd, Ct) => Runner.RunCwd(Cmd.Arg, Ct),
			},
		];
	}

	public static partial SlashCmdDef? FindByName(str Name) {
		foreach (var def in Defs) {
			if (str.Equals(def.Name, Name, StringComparison.Ordinal)) {
				return def;
			}
		}
		return null;
	}

	public static partial SlashCmdDef? FindByKind(ESlashCmdKind Kind) {
		foreach (var def in Defs) {
			if (def.Kind == Kind) {
				return def;
			}
		}
		return null;
	}
}
