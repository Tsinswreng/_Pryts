namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

// 實現文件：只放 SlashCmd 的實現，聲明見 SlashCmd.cs。

public partial class SlashCmd {

	public static partial SlashCmd Parse(str? Text) {
		var r = new SlashCmd { Raw = Text ?? "" };
		var body = r.Raw.Trim();

		// 1: 不是以斜線開頭就不是命令；前後空白不算命令的一部分。
		if (!body.StartsWith('/')) {
			r.Kind = ESlashCmdKind.None;
			return r;
		}

		// 2: 只有一個斜線也當成「未知命令」，讓使用者看到可用清單。
		var tail = body[1..].Trim();
		if (tail.Length == 0) {
			r.Kind = ESlashCmdKind.Unknown;
			return r;
		}

		// 3: 命令名到第一個空白為止；其餘整段是參數（參數裡可以有空白，例如模型名不會有，但保留彈性）。
		var space = tail.IndexOfAny([' ', '\t']);
		var name = space < 0 ? tail : tail[..space];
		r.Name = name.ToLowerInvariant();
		r.Arg = space < 0 ? "" : tail[(space + 1)..].Trim();

		r.Kind = SlashCatalog.FindByName(r.Name)?.Kind ?? ESlashCmdKind.Unknown;
		return r;
	}

	public static partial str Usage() {
		// 整段是給使用者看的 UI 文本，經統一 i18n 門面組裝（審查範-6），禁止裸字串直出；
		// 逐行由 SlashCatalog.Defs 產生，新增命令時不必再手動維護一段平行字串。
		var lines = new List<str> { Todo.I18n("可用命令：") };
		foreach (var def in SlashCatalog.Defs) {
			lines.Add(def.UsageLine());
		}
		return string.Join("\n", lines);
	}
}
