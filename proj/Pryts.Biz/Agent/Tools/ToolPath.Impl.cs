namespace Pryts.Biz.Agent.Tools;

// 實現文件：只放 ToolPath 的函數實現，聲明見 ToolPath.cs。
public static partial class ToolPath {
	public static partial bool TryResolve(str Path, str Cwd, out str Full, out str? Err) {
		Full = "";
		Err = null;

		if (string.IsNullOrWhiteSpace(Path)) {
			Err = "Argument `path` must not be empty.";
			return false;
		}

		try {
			// 相對路徑以會話工作目錄為基準；絕對路徑則原樣正規化（去掉 .. 與重複分隔符）。
			Full = System.IO.Path.GetFullPath(Path, Cwd);
			return true;
		} catch (Exception ex) when (
			ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		) {
			Err = $"Invalid path `{Path}`: {ex.Message}";
			return false;
		}
	}

	public static partial bool TryResolveInCwd(str Path, str Cwd, out str Full, out str? Err) {
		return TryResolveInCwd(Path, Cwd, null, out Full, out Err);
	}

	public static partial bool TryResolveInCwd(
		str Path
		,str Cwd
		,str? ExtraRoot
		,out str Full
		,out str? Err
	) {
		Full = "";
		if (!TryResolve(Path, Cwd, out Full, out Err)) {
			return false;
		}

		if (string.IsNullOrWhiteSpace(Cwd)) {
			Full = "";
			Err = "Session working directory is empty; refusing a file operation without a working directory.";
			return false;
		}

		var Comparison = OperatingSystem.IsWindows()
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;
		var FullNorm = System.IO.Path.TrimEndingDirectorySeparator(Full);

		// 1: 會話工作目錄。
		if (!TryNormalizeRoot(Cwd, out var Root, out Err)) {
			Full = "";
			return false;
		}
		if (IsUnder(FullNorm, Root, Comparison)) {
			return true;
		}

		// 2: 會話 spill 目錄（`{Data}/sessions` 之下）。
		if (!string.IsNullOrWhiteSpace(ExtraRoot)) {
			if (!TryNormalizeRoot(ExtraRoot!, out var Extra, out Err)) {
				Full = "";
				return false;
			}
			if (IsUnder(FullNorm, Extra, Comparison)) {
				return true;
			}
		}

		Full = "";
		Err = string.IsNullOrWhiteSpace(ExtraRoot)
			? $"Path `{Path}` is outside the session working directory ({Root}). "
				+ "File operations are restricted to the working directory."
			: $"Path `{Path}` is outside the session working directory ({Root}) "
				+ "and the session spill directory. File operations are restricted to those two roots.";
		return false;
	}

	[Doc("把根目錄正規化成不含結尾分隔符的絕對路徑。")]
	static bool TryNormalizeRoot(str Root, out str Norm, out str? Err) {
		Norm = "";
		Err = null;
		try {
			Norm = System.IO.Path.TrimEndingDirectorySeparator(
				System.IO.Path.GetFullPath(Root)
			);
			return true;
		} catch (Exception ex) when (
			ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		) {
			Err = $"Invalid root `{Root}`: {ex.Message}";
			return false;
		}
	}

	[Doc("判斷正規化後的路徑是否在根之下；根本身也算在內。")]
	static bool IsUnder(str FullNorm, str Root, StringComparison Comparison) {
		if (string.Equals(FullNorm, Root, Comparison)) {
			return true;
		}

		// 只比前綴字串會讓 `repo2` 被 `repo` 誤放行，故必須帶分隔符。
		var Sep = System.IO.Path.DirectorySeparatorChar;
		var Prefix = Root.EndsWith(Sep) ? Root : Root + Sep;
		return FullNorm.StartsWith(Prefix, Comparison);
	}
}
