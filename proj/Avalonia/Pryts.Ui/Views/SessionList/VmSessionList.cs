namespace Pryts.Ui.Views.SessionList;

using System.Collections.ObjectModel;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("""
左側會話清單的 ViewModel。

*職責*：只持有「要顯示的清單」與「選中項」，並在選中項變動時回呼外部。
它不知道點擊後要開哪個視圖，也不知道會話從哪裡來；資料由 `VmMain` 推進來。

*為何不用 `ISessionStore`*：清單是純展示；若它自己去讀存儲，
重新整理與「新建後選中」的時機會與主窗體不同步。共用一份由主窗體維護的集合最省事。
""")]
public partial class VmSessionList : AppVmBase, IMk<VmSessionList> {
	[Doc("供 `Mk()` 使用的無參構造器；`Mk()` 會呼叫 `Init()`。")]
	protected partial VmSessionList();

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmSessionList Mk();

	[Doc("要顯示的會話；由主窗體推入，與主窗體共用同一個集合實例。")]
	public ObservableCollection<SessMeta> Sessions {
		get;
		set { SetProperty(ref field, value); }
	} = [];

	[Doc("選中的會話；變動時回呼 `OnOpen`。")]
	public SessMeta? Selected {
		get;
		set {
			if (SetProperty(ref field, value) && value is not null && !_SuppressOpen) {
				OnOpen?.Invoke(value);
			}
		}
	}

	[Doc("選中會話時的回呼；由主窗體設定，參數是選中的會話。")]
	public Action<SessMeta>? OnOpen {get;set;}

	[Doc("清單需要重新載入時的回呼；由主窗體接到 `VmMain.Reload`。")]
	public Action? ReloadRequested {get;set;}

	[Doc("在某個工作區新建會話；參數是該組的 Cwd，不是全局 Cwd。")]
	public Action<str>? NewSessionRequested {get;set;}

	[Doc($$"""
	新建工作區的回呼；由主窗體接到 `VmMain.NewWorkspace`。
	工作區沒有實體——「新建工作區」就是選一個目錄並把第一個會話建進去，
	之後側欄就會按這個 Cwd 分出新的組。
	""")]
	public Action? NewWorkspaceRequested {get;set;}

	[Doc("在檔案總管顯示工作區目錄。")]
	public Action<str>? RevealRequested {get;set;}

	[Doc("分叉會話；由主窗體接到 `VmMain.ForkSession`。")]
	public Action<SessMeta>? ForkRequested {get;set;}

	[Doc("目前是否可用的分叉能力；主窗體用它判斷會話服務是否就緒。")]
	public Func<bool>? CanFork {get;set;}

	[Doc("搜尋字串；對標題與 Cwd 做即時、不區分大小寫的過濾。")]
	public str SearchText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				FilterChanged?.Invoke();
			}
		}
	} = "";

	[Doc("排序方式；預設最近更新。")]
	public ESessionSort SortMode {
		get;
		set {
			if (SetProperty(ref field, value)) {
				FilterChanged?.Invoke();
			}
		}
	} = ESessionSort.Recent;

	[Doc("過濾或排序變動時的通知；由視圖重畫清單。")]
	public Action? FilterChanged {get;set;}

	[Doc("正在就地重命名的會話；null 表示沒有重命名面板。")]
	public SessMeta? Renaming {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(IsRenaming));
			}
		}
	}

	[Doc("是否顯示重命名面板。")]
	public bool IsRenaming => Renaming is not null;

	[Doc("重命名輸入框的值。")]
	public str RenameText {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("刪除當前會話後的通知；主窗體用它切到下一個會話。")]
	public Action<str>? SessionDeleted {get;set;}

	[Doc("會話存儲；刪除時使用。由主窗體注入，單獨預覽時為 null。")]
	public ISessionStore? Store {get;set;}

	[Doc("工作區服務；主窗體注入。為 null 時工作區分組退回以 Cwd 為鍵，且不能刪除工作區。")]
	public IWorkspaceSvc? Workspaces {
		get;
		set {
			if (ReferenceEquals(field, value)) {
				return;
			}
			if (field is not null) {
				field.Changed -= OnWorkspacesChanged;
			}
			if (SetProperty(ref field, value)) {
				if (value is not null) {
					value.Changed += OnWorkspacesChanged;
				}
				WorkspacesChanged?.Invoke();
			}
		}
	}

	[Doc("工作區註冊表變更時的通知；View 用它排重建，避免直接耦合控件。")]
	public Action? WorkspacesChanged {get;set;}

	[Doc("工作區服務 Changed 事件的轉發；服務可能在非 UI 執行緒觸發，View 自行切回 UI 執行緒。")]
	private partial void OnWorkspacesChanged();

	[Doc("等待確認刪除註冊的工作區路徑；空串表示沒有確認面板。")]
	public str PendingDeleteWorkspaceCwd {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(IsConfirmingDeleteWorkspace));
				OnPropertyChanged(nameof(DeleteWorkspaceConfirmText));
			}
		}
	} = "";

	[Doc("是否正在顯示刪除工作區確認面板。")]
	public bool IsConfirmingDeleteWorkspace => !str.IsNullOrWhiteSpace(PendingDeleteWorkspaceCwd);

	[Doc("刪除工作區確認文字；明確說明只移除註冊、不刪目錄／會話／日誌，會話移到未分組。")]
	public str DeleteWorkspaceConfirmText {
		get {
			var cwd = PendingDeleteWorkspaceCwd;
			return str.IsNullOrWhiteSpace(cwd)
				? ""
				: Todo.I18n($"刪除工作區「{cwd}」的註冊？只移除工作區註冊，不刪目錄、會話與日誌；該工作區的會話會移到「未分組」。");
		}
	}

	[Doc("請求刪除一個工作區註冊；只打開二次確認，真正移除要再確認。")]
	public partial void RequestDeleteWorkspace(str Cwd);

	[Doc("取消刪除工作區；收起確認面板。")]
	public partial void CancelDeleteWorkspace();

	[Doc("確認刪除工作區的同步入口；供按鈕綁定。")]
	public partial void ConfirmDeleteWorkspace();

	[Doc("確認刪除工作區的異步實現；成功後由工作區服務 Changed 通知側欄重生。")]
	public partial Task<nil> ConfirmDeleteWorkspaceAsync(CT Ct);

	[Doc("等待二次確認的會話；null 表示沒有確認面板。")]
	public SessMeta? PendingDelete {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(IsConfirmingDelete));
				OnPropertyChanged(nameof(DeleteConfirmText));
			}
		}
	}

	[Doc("是否正在顯示二次確認面板。")]
	public bool IsConfirmingDelete => PendingDelete is not null;

	[Doc("是否有會話可顯示；空清單時顯示空狀態。")]
	public bool HasSessions => Sessions.Count > 0;

	[Doc("清單是否為空；供空狀態綁定。")]
	public bool IsEmpty => !HasSessions;

	[Doc("二次確認的說明文字。")]
	public str DeleteConfirmText => PendingDelete is null
		? ""
		: Todo.I18n($"刪除會話「{TitleOf(PendingDelete)}」？此操作無法復原。");

	[Doc("請求刪除一個會話；只打開確認面板，真正刪除要再確認。")]
	public partial void RequestDelete(SessMeta Meta);

	[Doc("取消刪除；收起確認面板。")]
	public partial void CancelDelete();

	[Doc("確認刪除的同步入口；供按鈕綁定。")]
	public partial void ConfirmDelete();

	[Doc("確認刪除的異步實現；成功後刷新清單或在刪除當前會話時通知主窗體。")]
	public partial Task<nil> ConfirmDeleteAsync(CT Ct);

	[Doc("清單上方的說明文字，例如「共 N 個會話」。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("尚無會話");

	[Doc("為真時 `Selected` 的 setter 不回呼 `OnOpen`；供程式化選中用，避免重入。")]
	bool _SuppressOpen;

	[Doc("置頂會話 id；只存活在這次行程，重開失效。")]
	readonly HashSet<str> _PinnedIds = new(StringComparer.Ordinal);

	[Doc("本地歸檔會話 id；只從清單隱藏，不刪除存儲。")]
	readonly HashSet<str> _ArchivedIds = new(StringComparer.Ordinal);

	[Doc($$"""
	程式化選中指定會話，不觸發 `{{nameof(OnOpen)}}`。
	#Prm[{{nameof(SessId)}}][會話 id；不在清單裡時不動。]
	""")]
	public partial void SelectSilently(str SessId);

	[Doc($$"""
	按 id 選中會話；找不到時要求主窗體重新載入清單。
	*為何要重新載入*: 重新生成／fork 可能切到一個尚未出現在清單裡的新會話，
	只改選中項會落空。
	#Prm[{{nameof(SessId)}}][會話 id。]
	""")]
	public partial void SelectById(str SessId);

	[Doc("會話的顯示名；沒有標題時用 id。")]
	private static partial str TitleOf(SessMeta Meta);

	[Doc("開始重命名；把目前標題放進輸入框。")]
	public partial void BeginRename(SessMeta Meta);

	[Doc("取消重命名。")]
	public partial void CancelRename();

	[Doc("確認重命名並寫回 SessMeta.Title。")]
	public partial void ConfirmRename();

	[Doc("重命名的異步本體；成功後要求主窗體重讀清單。")]
	public partial Task<nil> ConfirmRenameAsync(CT Ct);

	[Doc("是否已置頂；置頂狀態只存活在這次行程，重開失效。")]
	public partial bool IsPinned(SessMeta Meta);

	[Doc("切換置頂；置頂後排到組內最前。")]
	public partial void TogglePin(SessMeta Meta);

	[Doc("是否已歸檔；歸檔只是從本清單隱藏，不是刪除。")]
	public partial bool IsArchived(SessMeta Meta);

	[Doc("歸檔；本地隱藏，不刪除會話。")]
	public partial void Archive(SessMeta Meta);

	[Doc($$"""
	複製會話 id 到剪貼簿（範-11：異步工作由 Vm 的 Fire 啟動，View 只調同步入口）。
	狀態列回報結果；剪貼簿由視圖層注入的可替換委託取得（測試不碰系統剪貼簿）。
	#Prm[{{nameof(Meta)}}][要複製 id 的會話。]
	""")]
	public partial void CopyId(SessMeta Meta);

	[Doc("剪貼簿文字寫入的可替換入口；null 時視為「剪貼簿不可用」。由視圖接線。")]
	public Func<str, Task>? ClipboardSetText {
		get;
		set;
	}

	[Doc("CopyId 的異步本體。")]
	private partial Task<nil> CopyIdAsync(SessMeta Meta, CT Ct);
}

[Doc("會話排序方式。")]
public enum ESessionSort {
	[Doc("最近更新優先。")]
	Recent,
	[Doc("名稱優先。")]
	Name,
}
