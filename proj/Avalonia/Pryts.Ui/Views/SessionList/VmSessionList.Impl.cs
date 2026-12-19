namespace Pryts.Ui.Views.SessionList;

using Pryts.Core.Session;

// 實現文件：只放 VmSessionList 的函數實現，聲明見 VmSessionList.cs。
public partial class VmSessionList {
	protected partial VmSessionList() {
		// 集合增刪時通知空狀態；否則 IsEmpty 只會在初次綁定時算一次。
		Sessions.CollectionChanged += (_, _) => {
			OnPropertyChanged(nameof(HasSessions));
			OnPropertyChanged(nameof(IsEmpty));
		};
	}

	public static partial VmSessionList Mk() {
		var Vm = new VmSessionList();
		Vm.Init();
		return Vm;
	}

	public partial void SelectSilently(str SessId) {
		var Meta = Sessions.FirstOrDefault(One => One.Id == SessId);
		if (Meta is null) {
			return;
		}

		_SuppressOpen = true;
		try {
			Selected = Meta;
		} finally {
			_SuppressOpen = false;
		}
	}

	public partial void SelectById(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}
		if (Sessions.Any(One => One.Id == SessId)) {
			SelectSilently(SessId);
			return;
		}

		// 新會話還沒進清單（fork／重新生成剛建立）：請主窗體重讀一次。
		ReloadRequested?.Invoke();
	}

	public partial void RequestDelete(SessMeta Meta) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return;
		}
		PendingDelete = Meta;
	}

	public partial void CancelDelete() {
		PendingDelete = null;
	}

	public partial void ConfirmDelete() {
		Fire(ConfirmDeleteAsync(default));
	}

	public partial async Task<nil> ConfirmDeleteAsync(CT Ct) {
		var Meta = PendingDelete;
		if (Meta is null) {
			return NIL;
		}
		if (Store is null) {
			StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
			PendingDelete = null;
			return NIL;
		}

		// 1: 先收起面板，避免重複點擊；失敗時再把原因寫到狀態列。
		PendingDelete = null;
		try {
			await Store.Delete(Meta.Id, Ct);
			StatusText = Todo.I18n($"已刪除會話：{TitleOf(Meta)}");

			// 2: 刪的是當前會話就通知主窗體換下一個；否則只要重讀清單。
			if (Selected?.Id == Meta.Id) {
				SessionDeleted?.Invoke(Meta.Id);
			} else {
				ReloadRequested?.Invoke();
			}
		} catch (Exception ex) {
			StatusText = Todo.I18n($"刪除失敗：{ex.Message}");
		}
		return NIL;
	}

	private static partial str TitleOf(SessMeta Meta) {
		return str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
	}
}


public partial class VmSessionList {
	public partial void BeginRename(SessMeta Meta) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return;
		}
		Renaming = Meta;
		RenameText = TitleOf(Meta);
	}

	public partial void CancelRename() {
		Renaming = null;
		RenameText = "";
	}

	public partial void ConfirmRename() {
		Fire(ConfirmRenameAsync(default));
	}

	public partial async Task<nil> ConfirmRenameAsync(CT Ct) {
		var Meta = Renaming;
		if (Meta is null) {
			return NIL;
		}
		if (Store is null) {
			StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
			return NIL;
		}
		var NewTitle = RenameText.Trim();
		if (str.IsNullOrWhiteSpace(NewTitle)) {
			StatusText = Todo.I18n("標題不能為空");
			return NIL;
		}
		try {
			Meta.Title = NewTitle;
			await Store.UpdateMeta(Meta, Ct);
			Renaming = null;
			StatusText = Todo.I18n($"已重命名會話：{NewTitle}");
			ReloadRequested?.Invoke();
		} catch (Exception Ex) {
			StatusText = Todo.I18n($"重命名失敗：{Ex.Message}");
		}
		return NIL;
	}

	public partial bool IsPinned(SessMeta Meta) {
		return Meta is not null && _PinnedIds.Contains(Meta.Id);
	}

	public partial void TogglePin(SessMeta Meta) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return;
		}
		if (!_PinnedIds.Remove(Meta.Id)) {
			_PinnedIds.Add(Meta.Id);
		}
		StatusText = IsPinned(Meta)
			? Todo.I18n($"已置頂會話：{TitleOf(Meta)}")
			: Todo.I18n($"已取消置頂：{TitleOf(Meta)}");
		FilterChanged?.Invoke();
	}

	public partial bool IsArchived(SessMeta Meta) {
		return Meta is not null && _ArchivedIds.Contains(Meta.Id);
	}

	public partial void Archive(SessMeta Meta) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return;
		}
		// 本地隱藏：不呼叫 Store.Delete，重開或重新載入仍會回來。
		_ArchivedIds.Add(Meta.Id);
		if (Selected?.Id == Meta.Id) {
			Selected = null;
		}
		StatusText = Todo.I18n($"已歸檔會話（本地隱藏）：{TitleOf(Meta)}");
		FilterChanged?.Invoke();
	}

	public partial void CopyId(SessMeta Meta) {
		// 範-11: 異步工作由 Vm 的 Fire 啟動，事件處理器（選單項）不再 async void。
		Fire(CopyIdAsync(Meta, default));
	}

	private partial async Task<nil> CopyIdAsync(SessMeta Meta, CT Ct) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return NIL;
		}
		try {
			if (ClipboardSetText is null) {
				StatusText = Todo.I18n("複製失敗：剪貼簿不可用");
				return NIL;
			}
			await ClipboardSetText(Meta.Id);
			StatusText = Todo.I18n($"已複製 Session ID：{Meta.Id}");
		} catch (Exception Ex) {
			StatusText = Todo.I18n($"複製失敗：{Ex.Message}");
		}
		return NIL;
	}

	private partial void OnWorkspacesChanged() {
		// 服務可能在非 UI 執行緒觸發 Changed；這裡只轉發，View 自行切回 UI 執行緒。
		WorkspacesChanged?.Invoke();
	}

	public partial void RequestDeleteWorkspace(str Cwd) {
		if (str.IsNullOrWhiteSpace(Cwd)) {
			return;
		}
		if (Workspaces is null) {
			StatusText = Todo.I18n("未就緒：工作區服務尚未註冊");
			return;
		}
		if (!Workspaces.IsRegistered(Cwd)) {
			StatusText = Todo.I18n($"工作區尚未註冊：{Cwd}");
			return;
		}
		PendingDeleteWorkspaceCwd = Cwd;
	}

	public partial void CancelDeleteWorkspace() {
		PendingDeleteWorkspaceCwd = "";
	}

	public partial void ConfirmDeleteWorkspace() {
		Fire(ConfirmDeleteWorkspaceAsync(default));
	}

	public partial async Task<nil> ConfirmDeleteWorkspaceAsync(CT Ct) {
		var cwd = PendingDeleteWorkspaceCwd;
		if (str.IsNullOrWhiteSpace(cwd)) {
			return NIL;
		}
		if (Workspaces is null) {
			PendingDeleteWorkspaceCwd = "";
			StatusText = Todo.I18n("未就緒：工作區服務尚未註冊");
			return NIL;
		}
		// 先收起面板避免重複點擊；服務成功移除後其 Changed 會通知側欄重建。
		PendingDeleteWorkspaceCwd = "";
		try {
			var removed = await Workspaces.UnregisterAsync(cwd, Ct);
			StatusText = removed
				? Todo.I18n($"已刪除工作區：{cwd}（會話已移至未分組）")
				: Todo.I18n($"工作區未註冊：{cwd}");
		} catch (Exception Ex) {
			StatusText = Todo.I18n($"刪除工作區失敗：{Ex.Message}");
		}
		return NIL;
	}
}
