namespace Pryts.Ui.Views.Main;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Pryts.Ui.Views.Settings;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewMain 的函數實現，聲明見 ViewMain.cs。
public partial class ViewMain {

	public partial ViewMain() {
		// Vm 由業務層的 Di 門面解析；容器尚未建立或未註冊時退回 Mk()。
		// 不能讓「預覽單一視圖」這種場合因為 Di 未初始化就崩掉。
		try {
			vm = Di.DiOrMk<VmMain>();
		} catch (Exception) {
			vm = VmMain.Mk(null, null);
		}

		// 全域主題只在第一個視圖建立時套用一次；沒有 Application（測試）時它是空操作。
		AppTheme.EnsureApplied();
	}

	protected override partial obj Build(VmMain Vm) {
		Vm.SessionsChanged = SyncSessions;
		// 資料夾選擇器由視圖注入：Vm 只認委託，測試給假實現即可。
		Vm.PickFolder = PickFolderWithDialog;
		// 效-7：切會話時統計歸零並立即刷一次（累加器屬於單一會話，殘留會算錯）。
		Vm.SessionActivated = SessId => {
			Vm.ResetStats();
			_ViewChat?.Vm.OpenSession(SessId);
			Vm.RefreshStats();
		};
		AppTheme.EnsureApplied();
		Root.Background = AppTheme.WindowBg;
		Root.ColumnDefinitions.Clear();
		_SidebarCol = new ColumnDefinition(new GridLength(SidebarCollapsed ? 0 : SidebarWidth));
		_SidebarCol.MinWidth = SidebarCollapsed ? 0 : AppTheme.SidebarMinWidth;
		_SidebarCol.MaxWidth = SidebarCollapsed ? 0 : AppTheme.SidebarMaxWidth;
		_SplitterCol = new ColumnDefinition(new GridLength(
			SidebarCollapsed ? 0 : AppTheme.SidebarSplitterWidth
		));
		Root.ColumnDefinitions.Add(_SidebarCol);
		Root.ColumnDefinitions.Add(_SplitterCol);
		Root.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		_SidebarSplitter = new GridSplitter {
			ResizeDirection = GridResizeDirection.Columns,
			ResizeBehavior = GridResizeBehavior.PreviousAndNext,
			Background = AppTheme.BorderColor,
			Width = AppTheme.SidebarSplitterWidth,
			HorizontalAlignment = HAlign.Stretch,
			VerticalAlignment = VAlign.Stretch,
			IsVisible = !SidebarCollapsed,
		};
		// 兩列: 自繪標題欄、內容。標題欄橫跨三欄, 內容才分側欄／分割條／主區。
		Root.RowDefinitions.Clear();
		Root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
		Root.RowDefinitions.Add(new RowDefinition(GridLength.Star));

		Root.Children.Clear();
		var titleBar = MkTitleBar(Vm);
		var sidebar = MkSidebar(Vm);
		var mainColumn = MkMainColumn(Vm);
		Root.Children(titleBar, sidebar, _SidebarSplitter, mainColumn);
		// 標題欄佔第 0 行且橫跨三欄; 其餘三個子項落在第 1 行的三個欄位。
		Grid.SetRow(titleBar, 0);
		Grid.SetColumnSpan(titleBar, 3);
		Grid.SetRow(sidebar, 1);
		Grid.SetRow(_SidebarSplitter, 1);
		Grid.SetRow(mainColumn, 1);
		Grid.SetColumn(sidebar, 0);
		Grid.SetColumn(_SidebarSplitter, 1);
		Grid.SetColumn(mainColumn, 2);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		if (!ShortcutsWired) {
			ShortcutsWired = true;
			if (TopLevel.GetTopLevel(this) is { } top) {
				top.KeyDown += OnGlobalKeyDown;
			} else {
				Root.KeyDown += OnGlobalKeyDown;
			}
		}
		// 耗時初始化不能在建構器或 Build 裡做；由 Vm 的 Fire 啟動。
		Vm.Reload();
		Vm.RefreshStats();

		// 對話區事件到達後 Vm.Metrics 會即時累加；定時器只是保險刷新顯示。
		StatsTimer = new DispatcherTimer(
			TimeSpan.FromSeconds(5)
			,DispatcherPriority.Background
			,(_, _) => Vm.RefreshStats()
		);
		StatsTimer.Start();
	}

	public partial void SyncSessions() {
		if (_ViewSessions is null) {
			return;
		}

		// 1: 只在清單內容真的換了才整批替換；選中變化不該清空再加回，
		//    否則每次切換會話都會觸發整棵側欄樹重建（審查效-2）。
		var list = _ViewSessions.Vm;
		var sameList = list.Sessions.Count == Vm.Sessions.Count;
		if (sameList) {
			for (var i = 0; i < list.Sessions.Count; i++) {
				if (!ReferenceEquals(list.Sessions[i], Vm.Sessions[i])) {
					sameList = false;
					break;
				}
			}
		}
		if (!sameList) {
			list.Sessions.Clear();
			foreach (var meta in Vm.Sessions) {
				list.Sessions.Add(meta);
			}
		}
		list.StatusText = list.Sessions.Count == 0
			? Todo.I18n("尚無會話")
			: Todo.I18n($"共 {list.Sessions.Count} 個會話");

		// 2: 保持選中項。`SelectSilently` 不觸發 `OnOpen`，避免開啟兩次對話區。
		if (Vm.SelectedSession is not null) {
			list.SelectById(Vm.SelectedSession.Id);
		}
	}

	public partial void OpenSettings() {
		// 1: 設定做成獨立對話框，經注入的 WindowFactory 建立；Ui 不自己 new Window。
		var panel = new ViewSettings();
		panel.Vm.OnSaved = () => Vm.RefreshCfg();
		var window = MkOwnedDialog(panel, Todo.I18n("設定"), 560, 640);
		if (window is null) {
			return;
		}
		ShowOwnedDialog(window);
	}

	private partial Window? MkOwnedDialog(Control Panel, str Title, f64 Width, f64 Height) {
		if (App.WindowFactory is null) {
			Vm.StatusText = Todo.I18n("目前環境不支援獨立對話框");
			AppLog.Warn("[ViewMain] WindowFactory 未注入，無法開啟對話框");
			return null;
		}
		var window = App.MkDialogWindow(Panel);
		window.Title = Title;
		window.Width = Width;
		window.Height = Height;
		window.SizeToContent = SizeToContent.Manual;
		window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
		window.Background = AppTheme.WindowBg;
		return window;
	}

	private partial void ShowOwnedDialog(Window Window) {
		var owner = TopLevel.GetTopLevel(this) as Window;
		if (owner is not null) {
			_ = Window.ShowDialog(owner);
		} else {
			Window.Show();
		}
	}

	private partial ViewSessionList MkSessionListView(VmMain Vm) {
		var view = new ViewSessionList();
		_ViewSessions = view;
		view.Vm.OnOpen = Meta => Vm.ActivateSession(Meta);
		view.Vm.ReloadRequested = () => Vm.Reload();
		view.Vm.Store = Vm.Store;
		view.Vm.SessionDeleted = Vm.OnSessionDeleted;
		view.Vm.NewSessionRequested = Cwd => Vm.NewSessionAt(Cwd);
		view.Vm.NewWorkspaceRequested = Vm.NewWorkspace;
		view.Vm.RevealRequested = RevealFolder;
		view.Vm.ForkRequested = Meta => Vm.ForkSession(Meta);
		view.Vm.CanFork = () => Vm.Agent is not null;
		view.Vm.Workspaces = Vm.Workspaces;
		return view;
	}

	public partial Control MkSidebar(VmMain Vm) {
		var side = new Grid { Background = AppTheme.SidebarBg };
		// 沒有任何工作區時，「工作區」標題列自帶「新建工作區」入口兜底。
		side.RowDefinitions = new RowDefinitions("*,Auto");
		var list = MkSessionListView(Vm);
		var more = MkMoreArea(Vm);
		Grid.SetRow(list, 0);
		Grid.SetRow(more, 1);
		side.Children(list, more);
		return side;
	}

	private partial Control MkMoreArea(VmMain Vm) {
		// 1: 底部「更多」。次要入口不再佔用頂部導航列，展開時向上長。
		var moreMenu = new StackPanel { Spacing = 0, Margin = AppTheme.SidebarNavMargin };
		Control NavRow(str Glyph, str Text, Action Act) {
			var btn = new Button {
				Content = new TextBlock {
					Text = $"{Glyph}  {Text}",
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextSecondary,
					VerticalAlignment = VAlign.Center,
				},
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Height = AppTheme.SidebarNavRowHeight,
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Left,
				Padding = AppTheme.SidebarNavRowPadding,
			};
			btn.OnClick(_ => Act());
			ToolTip.SetTip(btn, Text);
			return btn;
		}
		moreMenu.Children(
			NavRow("⚙", Todo.I18n("設定"), OpenSettings),
			NavRow("ⓘ", Todo.I18n("關於"), () => Vm.StatusText = Todo.I18n("Pryts · 本地 AI 轡"))
		);
		moreMenu.IsVisible(Vm, x => x.IsMoreOpen);

		// 2: 「更多」按鈕。底部要有不透明底色，清單捲到底時最後一行才不會像與它重疊。
		var moreLabel = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
		};
		moreLabel.Text(Vm, x => x.MoreText);
		var moreBtn = new Button {
			Content = moreLabel,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Height = AppTheme.SidebarMoreHeight,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarMorePadding,
		};
		moreBtn.OnClick(_ => Vm.ToggleMore());
		ToolTip.SetTip(moreBtn, Todo.I18n("展開次要入口"));
		var moreArea = new StackPanel {
			VerticalAlignment = VAlign.Bottom,
			Background = AppTheme.SidebarBg,
		};
		moreArea.Children(moreMenu, moreBtn);
		return moreArea;
	}

	private partial void RevealFolder(str Cwd) {
		_ = RevealFolderCore(Cwd, default);
	}

	private partial async Task<nil> RevealFolderCore(str Cwd, CT Ct) {
		if (str.IsNullOrWhiteSpace(Cwd)) {
			Vm.StatusText = Todo.I18n("無法開啟資料夾：路徑為空");
			return NIL;
		}
		try {
			var top = TopLevel.GetTopLevel(this);
			if (top is null) {
				Vm.StatusText = Todo.I18n("目前環境無法開啟資料夾");
				AppLog.Warn("[ViewMain] 無 TopLevel，無法開啟資料夾");
				return NIL;
			}
			await top.Launcher.LaunchDirectoryInfoAsync(new System.IO.DirectoryInfo(Cwd));
		} catch (Exception ex) {
			AppLog.Warn($"[ViewMain] 開啟資料夾失敗（{Cwd}）：{ex}");
			Vm.StatusText = Todo.I18n($"無法開啟資料夾：{ex.Message}");
		}
		return NIL;
	}

	private partial void OnGlobalKeyDown(object? Sender, KeyEventArgs E) {
		var mods = E.KeyModifiers;
		if (E.Key == Key.F
			&& (mods & KeyModifiers.Control) != 0
			&& (mods & KeyModifiers.Shift) != 0) {
			E.Handled = true;
			var sel = Vm.SelectedSession;
			if (sel is null) {
				Vm.StatusText = Todo.I18n("快捷鍵失效：沒有選中會話");
				return;
			}
			if (Vm.Agent is null) {
				Vm.StatusText = Todo.I18n("快捷鍵失效：會話服務尚未註冊");
				return;
			}
			Vm.ForkSession(sel);
		}
	}

	private partial void SetSidebarCollapsed(bool Collapsed) {
		if (Collapsed && _SidebarCol is not null && _SidebarCol.Width.Value > 0) {
			SidebarWidth = Math.Clamp(
				_SidebarCol.Width.Value
				,AppTheme.SidebarMinWidth
				,AppTheme.SidebarMaxWidth
			);
		}
		SidebarCollapsed = Collapsed;
		if (_SidebarCol is not null) {
			_SidebarCol.MinWidth = Collapsed ? 0 : AppTheme.SidebarMinWidth;
			_SidebarCol.MaxWidth = Collapsed ? 0 : AppTheme.SidebarMaxWidth;
			_SidebarCol.Width = new GridLength(Collapsed ? 0 : SidebarWidth);
		}
		if (_SplitterCol is not null) {
			_SplitterCol.Width = new GridLength(
				Collapsed ? 0 : AppTheme.SidebarSplitterWidth
			);
		}
		if (_SidebarSplitter is not null) {
			_SidebarSplitter.IsVisible = !Collapsed;
		}
		if (_BtnExpandSidebar is not null) {
			_BtnExpandSidebar.IsVisible = Collapsed;
		}
	}

	public partial async Task<str?> PickFolderWithDialog(CT Ct) {
		// 與 PickImages 同款模式：TopLevel 取不到（無視圖環境）就回 null 交由 Vm 記日誌與提示。
		Ct.ThrowIfCancellationRequested();
		var top = TopLevel.GetTopLevel(this);
		if (top is null) {
			AppLog.Warn("[ViewMain] 無 TopLevel，資料夾選擇器不可用");
			return null;
		}
		var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
			// 標題講清楚後果：選定的目錄會成為新工作區（會話的 Cwd）。
			Title = Todo.I18n("選擇工作區資料夾（新建會話將在此目錄工作）"),
			AllowMultiple = false,
		});
		Ct.ThrowIfCancellationRequested();
		// 單選；取消時回空清單。
		if (folders.Count == 0) {
			return null;
		}
		// 非本地路徑（如遠端儲存）無法作為工作目錄，當作沒選。
		return folders[0].TryGetLocalPath();
	}

}
