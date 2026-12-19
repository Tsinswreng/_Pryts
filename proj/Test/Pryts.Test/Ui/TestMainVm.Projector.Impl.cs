namespace Pryts.Test.Ui;

using Pryts.Core.Session;
using Pryts.Ui.Views.SessionList;
using Tsinswreng.CsTreeTest;

// 實現文件：只放分組投影用例的實現，聲明見 TestMainVm.Projector.cs。
public partial class TestUi {
	static str AbsTempDir(str Name) {
		return System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Name));
	}

	public partial async Task<nil> Projector_RegisteredWorkspaces_AndUngrouped(obj? O) {
		var T = Assert.IsTrue;
		var svc = new FakeWorkspaceSvc();
		var wsA = AbsTempDir("pryts-proj-ws-a");
		var wsB = AbsTempDir("pryts-proj-ws-b");
		await svc.RegisterAsync(wsA, null, CancellationToken.None);
		await svc.RegisterAsync(wsB, null, CancellationToken.None);
		var orphan = AbsTempDir("pryts-proj-orphan");
		var sessions = new List<SessMeta> {
			new() { Id = "s1", Cwd = wsA, Title = "A1", UpdatedAt = 100 },
			new() { Id = "s2", Cwd = wsA, Title = "A2", UpdatedAt = 300 },
			new() { Id = "s3", Cwd = orphan, Title = "Orphan", UpdatedAt = 400 },
			new() { Id = "s4", Cwd = "", Title = "NoCwd", UpdatedAt = 200 },
		};

		var groups = SessionGroupProjector.Project(
			sessions, svc, "", ESessionSort.Recent, _ => false, _ => false
		);

		T(groups.Count == 3, $"應有 2 個工作區組＋1 個未分組，實際 {groups.Count}");
		T(groups[0].Cwd == wsA && groups[0].IsRegistered && !groups[0].IsUngrouped, "第一組應是已註冊的 wsA");
		T(groups[0].All.Select(x => x.Id).SequenceEqual(["s2", "s1"]), $"wsA 組內應按更新時間遞減，實際 {string.Join(",", groups[0].All.Select(x => x.Id))}");
		T(groups[1].Cwd == wsB && groups[1].IsRegistered && groups[1].All.Count == 0, "無查詢時空工作區 wsB 應保留");
		T(groups[2].IsUngrouped && groups[2].Cwd == "", "最後一組應是未分組");
		T(groups[2].All.Select(x => x.Id).SequenceEqual(["s3", "s4"]), "未分組內應按更新時間遞減");
		T(SessionGroupProjector.GroupKeyOf(sessions[0], svc) == wsA, "GroupKeyOf 應回已註冊正規化路徑");
		T(SessionGroupProjector.GroupKeyOf(sessions[2], svc) == "—", "未註冊會話的 GroupKeyOf 應是「—」");
		return NIL;
	}

	public partial async Task<nil> Projector_Search_FiltersTitleAndCwd(obj? O) {
		var T = Assert.IsTrue;
		var svc = new FakeWorkspaceSvc();
		var wsA = AbsTempDir("pryts-search-a");
		var wsB = AbsTempDir("pryts-search-b");
		await svc.RegisterAsync(wsA, null, CancellationToken.None);
		await svc.RegisterAsync(wsB, null, CancellationToken.None);
		var orphan = AbsTempDir("pryts-search-orphan-dir");
		var sessions = new List<SessMeta> {
			new() { Id = "sA", Cwd = wsA, Title = "Alpha", UpdatedAt = 10 },
			new() { Id = "sB", Cwd = wsB, Title = "Beta", UpdatedAt = 20 },
			new() { Id = "sO", Cwd = orphan, Title = "Gamma", UpdatedAt = 30 },
		};

		var byTitle = SessionGroupProjector.Project(
			sessions, svc, "  alpha  ", ESessionSort.Recent, _ => false, _ => false
		);
		T(byTitle.Count == 1 && byTitle[0].Cwd == wsA, "標題搜尋應只留 wsA 組");
		T(byTitle[0].All.Count == 1 && byTitle[0].All[0].Id == "sA", "wsA 組應只剩 Alpha");
		T(byTitle.All(g => g.Cwd != wsB), "有查詢時空工作區 wsB 應被省略");

		var byCwd = SessionGroupProjector.Project(
			sessions, svc, "orphan-dir", ESessionSort.Recent, _ => false, _ => false
		);
		T(byCwd.Count == 1 && byCwd[0].IsUngrouped, "Cwd 搜尋應只留未分組");
		T(byCwd[0].All.Count == 1 && byCwd[0].All[0].Id == "sO", "未分組應只剩 sO");

		var none = SessionGroupProjector.Project(
			sessions, svc, "zzz-no-hit", ESessionSort.Recent, _ => false, _ => false
		);
		T(none.Count == 0, $"無命中應回空清單，實際 {none.Count}");
		return NIL;
	}

	public partial async Task<nil> Projector_SortByNameAndRecent_PinsFirst(obj? O) {
		var T = Assert.IsTrue;
		var svc = new FakeWorkspaceSvc();
		var wsA = AbsTempDir("pryts-sort-a");
		var wsB = AbsTempDir("pryts-sort-b");
		await svc.RegisterAsync(wsA, null, CancellationToken.None);
		await svc.RegisterAsync(wsB, null, CancellationToken.None);
		var sessions = new List<SessMeta> {
			new() { Id = "a1", Cwd = wsA, Title = "Beta", UpdatedAt = 200 },
			new() { Id = "a2", Cwd = wsA, Title = "Alpha", UpdatedAt = 100 },
			new() { Id = "a3", Cwd = wsA, Title = "Gamma", UpdatedAt = 50 },
			new() { Id = "a4", Cwd = wsA, Title = "Pinned", UpdatedAt = 10 },
			new() { Id = "b1", Cwd = wsB, Title = "Mid", UpdatedAt = 300 },
		};
		HashSet<str> pinned = ["a4"];
		var isPinned = (SessMeta m) => pinned.Contains(m.Id);

		var byName = SessionGroupProjector.Project(
			sessions, svc, "", ESessionSort.Name, _ => false, isPinned
		);
		T(byName.Select(g => g.Cwd).SequenceEqual([wsA, wsB]), "名稱排序應按目錄名 a→b");
		T(byName[0].All.Select(x => x.Id).SequenceEqual(["a4", "a2", "a1", "a3"]), "名稱排序應釘選在前，再按標題 A→B→G");

		var byRecent = SessionGroupProjector.Project(
			sessions, svc, "", ESessionSort.Recent, _ => false, isPinned
		);
		T(byRecent.Select(g => g.Cwd).SequenceEqual([wsB, wsA]), "最近排序應按組內最大更新時間 b→a");
		T(byRecent[1].All.Select(x => x.Id).SequenceEqual(["a4", "a1", "a2", "a3"]), "最近排序應釘選在前，再按更新時間遞減");
		return NIL;
	}

	public partial async Task<nil> Projector_ArchivedExcluded(obj? O) {
		var T = Assert.IsTrue;
		var svc = new FakeWorkspaceSvc();
		var wsA = AbsTempDir("pryts-archive-a");
		var wsB = AbsTempDir("pryts-archive-b");
		await svc.RegisterAsync(wsA, null, CancellationToken.None);
		await svc.RegisterAsync(wsB, null, CancellationToken.None);
		var orphan = AbsTempDir("pryts-archive-orphan");
		var sessions = new List<SessMeta> {
			new() { Id = "s1", Cwd = wsA, Title = "Active", UpdatedAt = 10 },
			new() { Id = "s2", Cwd = wsA, Title = "GoneA", UpdatedAt = 20 },
			new() { Id = "s3", Cwd = wsB, Title = "GoneB", UpdatedAt = 30 },
			new() { Id = "s4", Cwd = orphan, Title = "GoneOrphan", UpdatedAt = 40 },
			new() { Id = "s5", Cwd = orphan, Title = "ActiveOrphan", UpdatedAt = 50 },
		};
		HashSet<str> archived = ["s2", "s3", "s4"];
		var isArchived = (SessMeta m) => archived.Contains(m.Id);

		var all = SessionGroupProjector.Project(
			sessions, svc, "", ESessionSort.Recent, isArchived, _ => false
		);
		T(all.Count == 3, $"應有 wsA、wsB、未分組三組（wsB 空但無查詢保留），實際 {all.Count}");
		T(all[0].Cwd == wsA && all[0].All.Select(x => x.Id).SequenceEqual(["s1"]), "wsA 應只剩未歸檔 s1");
		T(all[1].Cwd == wsB && all[1].All.Count == 0, "wsB 只有歸檔會話，應成空組");
		T(all[2].IsUngrouped && all[2].All.Select(x => x.Id).SequenceEqual(["s5"]), "未分組應只剩未歸檔 s5");

		var filtered = SessionGroupProjector.Project(
			sessions, svc, "Gone", ESessionSort.Recent, isArchived, _ => false
		);
		T(filtered.Count == 0, $"歸檔會話不應被搜尋命中，實際 {filtered.Count} 組");
		return NIL;
	}

	public partial Task<nil> Projector_NoService_FallsBackToCwd(obj? O) {
		var T = Assert.IsTrue;
		var cwdA = AbsTempDir("pryts-nosvc-a");
		var cwdB = AbsTempDir("pryts-nosvc-b");
		var sessions = new List<SessMeta> {
			new() { Id = "s1", Cwd = cwdA, Title = "A1", UpdatedAt = 10 },
			new() { Id = "s2", Cwd = cwdA, Title = "A2", UpdatedAt = 30 },
			new() { Id = "s3", Cwd = cwdB, Title = "B1", UpdatedAt = 20 },
		};

		var groups = SessionGroupProjector.Project(
			sessions, null, "", ESessionSort.Recent, _ => false, _ => false
		);

		T(groups.Count == 2, $"無服務時應按 Cwd 分成 2 組，實際 {groups.Count}");
		T(groups.All(g => !g.IsRegistered && !g.IsUngrouped), "退回分組不應標成已註冊或未分組");
		T(groups[0].Cwd == cwdA && groups[0].All.Count == 2, "CwdA 應為第一組（最近更新較新）");
		T(groups[1].Cwd == cwdB && groups[1].All.Count == 1, "CwdB 應為第二組");
		return Task.FromResult<nil>(NIL);
	}
}
