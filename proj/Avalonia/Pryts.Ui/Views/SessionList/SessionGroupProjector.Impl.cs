namespace Pryts.Ui.Views.SessionList;

using Pryts.Client.Infra.Workspace;
using Pryts.Core.Session;

// 實現文件：只放 SessionGroupProjector 的純投影實現，聲明見 SessionGroupProjector.cs。
public static partial class SessionGroupProjector {
	public static partial IList<SessionGroupView> Project(
		IReadOnlyList<SessMeta> Sessions,
		IWorkspaceSvc? Workspaces,
		str Query,
		ESessionSort SortMode,
		Func<SessMeta, bool> IsArchived,
		Func<SessMeta, bool> IsPinned
	) {
		var query = Query.Trim();
		bool Match(SessMeta meta) {
			if (IsArchived(meta)) {
				return false;
			}
			if (query.Length == 0) {
				return true;
			}
			var titleText = str.IsNullOrWhiteSpace(meta.Title) ? meta.Id : meta.Title;
			return titleText.Contains(query, StringComparison.OrdinalIgnoreCase)
				|| meta.Cwd.Contains(query, StringComparison.OrdinalIgnoreCase);
		}

		var matched = Sessions.Where(Match).ToList();
		var result = new List<SessionGroupView>();
		if (Workspaces is not { } workspaces) {
			// 沒有工作區服務（預覽／舊測試）時退回以 Cwd 為鍵的舊分組；刪除工作區停用。
			foreach (var group in matched.GroupBy(x => str.IsNullOrWhiteSpace(x.Cwd) ? "—" : x.Cwd)) {
				var all = group.ToList();
				SortSessions(all, SortMode, IsPinned);
				result.Add(new SessionGroupView {
					Cwd = group.Key,
					IsRegistered = false,
					All = all,
				});
			}
		} else {
			foreach (var workspace in workspaces.GetAll()) {
				var all = matched
					.Where(x => str.Equals(workspaces.Find(x.Cwd)?.Path, workspace.Path, StringComparison.Ordinal))
					.ToList();
				if (query.Length > 0 && all.Count == 0) {
					continue;
				}
				SortSessions(all, SortMode, IsPinned);
				result.Add(new SessionGroupView {
					Cwd = workspace.Path,
					IsRegistered = true,
					All = all,
				});
			}
			var ungrouped = matched.Where(x => workspaces.Find(x.Cwd) is null).ToList();
			if (ungrouped.Count > 0) {
				SortSessions(ungrouped, SortMode, IsPinned);
				result.Add(new SessionGroupView {
					IsUngrouped = true,
					All = ungrouped,
				});
			}
		}
		SortGroups(result, SortMode);
		return result;
	}

	public static partial str GroupKeyOf(SessMeta? Meta, IWorkspaceSvc? Workspaces) {
		if (Meta is null) {
			return "";
		}
		if (Workspaces is { } workspaces) {
			return workspaces.Find(Meta.Cwd)?.Path ?? "—";
		}
		return str.IsNullOrWhiteSpace(Meta.Cwd) ? "—" : Meta.Cwd;
	}

	public static partial str GroupKeyOfGroup(SessionGroupView Group) {
		return Group.IsUngrouped ? "—" : Group.Cwd;
	}

	public static partial str DirName(str Cwd) {
		return Cwd.TrimEnd('/', '\\').Split('/', '\\').LastOrDefault() ?? Cwd;
	}

	private static partial void SortSessions(List<SessMeta> Items, ESessionSort SortMode, Func<SessMeta, bool> IsPinned) {
		Items.Sort((a, b) => {
			var aPin = IsPinned(a);
			var bPin = IsPinned(b);
			if (aPin != bPin) {
				return bPin.CompareTo(aPin);
			}
			if (SortMode == ESessionSort.Name) {
				var aTitle = str.IsNullOrWhiteSpace(a.Title) ? a.Id : a.Title;
				var bTitle = str.IsNullOrWhiteSpace(b.Title) ? b.Id : b.Title;
				var byName = str.Compare(aTitle, bTitle, StringComparison.OrdinalIgnoreCase);
				if (byName != 0) {
					return byName;
				}
			}
			return b.UpdatedAt.CompareTo(a.UpdatedAt);
		});
	}

	private static partial void SortGroups(List<SessionGroupView> Groups, ESessionSort SortMode) {
		if (SortMode == ESessionSort.Name) {
			Groups.Sort((a, b) => str.Compare(
				DirName(GroupKeyOfGroup(a)), DirName(GroupKeyOfGroup(b)), StringComparison.OrdinalIgnoreCase
			));
		} else {
			Groups.Sort((a, b) => {
				var aMax = a.All.Count == 0 ? 0 : a.All.Max(x => x.UpdatedAt);
				var bMax = b.All.Count == 0 ? 0 : b.All.Max(x => x.UpdatedAt);
				return bMax.CompareTo(aMax);
			});
		}
		// 未分組固定放最後，避免它隨著更新時間在已註冊工作區之間跳動。
		var ungrouped = Groups.Where(g => g.IsUngrouped).ToList();
		if (ungrouped.Count > 0) {
			Groups.RemoveAll(g => g.IsUngrouped);
			Groups.AddRange(ungrouped);
		}
	}
}
