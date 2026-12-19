namespace Pryts.Core.Agent;

// 實現文件：只放 CwdPath 的函數實現，聲明見 CwdPath.cs。

public static partial class CwdPath {
	public static partial bool TryNormalize(str? Raw, str? BaseDir, out str Full, out str? Err) {
		Full = "";
		Err = null;

		// 1: 空路徑直接拒絕；不要去猜「空字串代表當前目錄」。
		if (str.IsNullOrWhiteSpace(Raw)) {
			Err = Todo.I18n("路徑不能為空。");
			return false;
		}
		var Text = Raw!.Trim();

		// 2: 展開 `~`／`~/...`／`~\...` 為使用者主目錄。`~other` 不做展開。
		if (Text == "~" || Text.StartsWith("~/", StringComparison.Ordinal) || Text.StartsWith("~\\", StringComparison.Ordinal)) {
			var Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			if (str.IsNullOrWhiteSpace(Home)) {
				Err = Todo.I18n("無法取得使用者主目錄。");
				return false;
			}
			Text = Text.Length == 1 ? Home : Path.Combine(Home, Text[2..]);
		}

		// 3: 相對路徑以呼叫方給的會話目錄為基準；沒有基準才退到進程當前目錄。
		try {
			var Base = str.IsNullOrWhiteSpace(BaseDir) ? Environment.CurrentDirectory : BaseDir!;
			var Absolute = Path.IsPathRooted(Text)
				? Path.GetFullPath(Text)
				: Path.GetFullPath(Text, Base);
			Full = Path.TrimEndingDirectorySeparator(Absolute);
			if (Full.Length == 0) {
				Full = Path.GetPathRoot(Absolute) ?? Absolute;
			}
			return true;
		}
		catch (Exception Ex) when (
			Ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		) {
			Full = "";
			Err = Todo.I18n("路徑無效：") + Raw!;
			return false;
		}
	}

	public static partial bool TryResolveDir(str? Raw, str? BaseDir, out str Full, out str? Err) {
		// 1: 先正規化語法。
		if (!TryNormalize(Raw, BaseDir, out Full, out Err)) {
			return false;
		}
		// 2: 再驗證目錄真的存在；檔案路徑同樣不通過。
		if (!Directory.Exists(Full)) {
			Err = Todo.I18n("目錄不存在：") + Full;
			Full = "";
			return false;
		}
		return true;
	}

	public static partial bool SameDir(str? A, str? B) {
		if (str.IsNullOrWhiteSpace(A) || str.IsNullOrWhiteSpace(B)) {
			return false;
		}
		var Left = Path.TrimEndingDirectorySeparator(A!.Trim());
		var Right = Path.TrimEndingDirectorySeparator(B!.Trim());
		var Comparison = OperatingSystem.IsWindows()
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;
		return string.Equals(Left, Right, Comparison);
	}
}
