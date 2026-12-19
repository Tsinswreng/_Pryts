namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Pryts.Core.Llm;
using Tsinswreng.Avln.Grid;

using Vm = VmChat;

// 實現文件（輸入區）：輸入卡片、底部工具列、鍵盤處理與圖片附加／貼上。
public partial class ViewChat {

	public partial Control MkInputArea(Vm Vm) {
		// 一張撐滿寬的輸入卡片：上面是多行輸入，下面左「+」與權限、右用量與發送。
		var card = new Grid {
			Background = AppTheme.CardBg,
			Margin = new Thickness(16, 6, 16, 12),
			MaxWidth = ChatStyles.ContentMaxWidth,
			HorizontalAlignment = HAlign.Stretch,
		};
		var cont = new StackGrid(IsRow: true).Rows("Auto,Auto,Auto");
		cont.Children(MkInputHint(Vm), MkInputBox(Vm), MkInputBottomBar(Vm));
		card.Children(cont);
		return new Border {
			Background = Brushes.Transparent,
			Child = card,
		};
	}

	private partial Control MkInputHint(Vm Vm) {
		var hint = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(4, 2, 4, 0),
		};
		hint.Text(Vm, x => x.InputHint);
		hint.IsVisible(Vm, x => x.HasInputHint);
		return hint;
	}

	private partial TextBox MkInputBox(Vm Vm) {
		var box = new TextBox {
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			MinHeight = 36,
			MaxHeight = 140,
			Padding = new Thickness(4, 6, 4, 6),
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Foreground = AppTheme.TextPrimary,
			VerticalContentAlignment = VAlign.Top,
			PlaceholderText = Todo.I18n("發送訊息或建立任務，/ 呼叫指令，@ 檔案"),
		};
		_InputBox = box;
		box.Text(Vm, x => x.InputText, BindingMode.TwoWay);
		box.OnKeyDown(OnInputKeyDown);
		return box;
	}

	private partial Control MkInputBottomBar(Vm Vm) {
		// 六欄: ＋ ｜ 權限 ｜ *（用量靠右, 可壓縮）｜ 模型 ｜ 送出 ｜ 停止。
		// 用量放 Star 欄並允許省略, 視窗變窄時先讓它縮, 而不是把後面的模型與送出擠出畫面。
		// 模型下拉與「未配置模型」提示互斥, 包在同一個格子裡 (StackGrid 自動落號一格一控件)。
		var bottom = new StackGrid(IsRow: false) {
			// 依 ui-design 不再留中間空白：按鈕列直接貼住輸入框下緣，點擊判定也無縫。
			Margin = new Thickness(0),
			ColumnSpacing = 0,
		}.Cols("Auto,Auto,*,Auto,Auto,Auto");
		bottom.Children(
			MkAttachButton(Vm),
			MkPermButton(Vm),
			MkMetricsText(Vm),
			MkModelSlot(Vm),
			MkSendButton(Vm),
			MkStopButton(Vm)
		);
		return bottom;
	}

	private partial Button MkAttachButton(Vm Vm) {
		var attach = new Button {
			Content = Todo.I18n("＋"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Width = 32,
			Height = 28,
			Padding = new Thickness(0),
			HorizontalContentAlignment = HAlign.Center,
		};
		_BtnAttach = attach;
		attach.OnClick(_ => PickImages());
		ToolTip.SetTip(attach, Todo.I18n("附加圖片"));
		return attach;
	}

	private partial Button MkPermButton(Vm Vm) {
		var perm = new Button {
			Background = Brushes.Transparent,
			Foreground = AppTheme.TextMuted,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(10, 0),
		};
		perm.Content(new TextBlock().Text(Vm, x => x.PermDisplay));
		var permMenu = new MenuFlyout();
		// MenuFlyout 不是 Panel，其 Items 是附加集合；Avalonia 的鏈式 Items() 只支援 ItemsControl，
		// 故此處用集合 API（不在「禁止 Children.Add」的範圍——那條針對佈局容器的子項挂載）。
		var fullItem = new MenuItem { Header = Todo.I18n("完全權限") };
		fullItem.OnClick(_ => Vm.RunPerm("full"));
		var roItem = new MenuItem { Header = Todo.I18n("只讀模式") };
		roItem.OnClick(_ => Vm.RunPerm("readonly"));
		permMenu.Items.Add(fullItem);
		permMenu.Items.Add(roItem);
		perm.Flyout = permMenu;
		return perm;
	}

	private partial TextBlock MkMetricsText(Vm Vm) {
		var metrics = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Right,
			Margin = new Thickness(8, 0),
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxWidth = 320,
		};
		metrics.Text(Vm, x => x.UsageText);
		return metrics;
	}

	private partial Control MkModelSlot(Vm Vm) {
		// 模型槽: 下拉與「未配置」提示互斥。臨近控件之間不留點擊判定上的縫隙
		// (ui-design: 視覺間隔用控件自身 Padding 表達, 不用外距撐開)。
		var modelSlot = new Panel();
		var modelCombo = new ComboBox {
			MinWidth = 170,
			MaxWidth = 260,
			Height = 28,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(8, 0),
			PlaceholderText = Todo.I18n("未配置模型"),
		};
		modelCombo.ItemsSource(Vm, x => x.Models);
		modelCombo.SelectedItem(Vm, x => x.SelectedModel, BindingMode.TwoWay);
		modelCombo.ItemTemplate(new Avalonia.Controls.Templates.FuncDataTemplate<ModelEntry>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return new TextBlock {
				Text = str.IsNullOrWhiteSpace(Item.Name) ? Item.Id : Item.Name,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
			};
		}));
		ToolTip.SetTip(modelCombo, Todo.I18n("在設定頁配置供應商與模型清單"));
		modelCombo.IsVisible(Vm, x => x.HasModels);

		var noModel = new TextBlock {
			Text = Todo.I18n("未配置模型"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		noModel.IsVisible(Vm, x => !x.HasModels);
		ToolTip.SetTip(noModel, Todo.I18n("在設定頁配置供應商與模型清單"));
		modelSlot.Children(modelCombo, noModel);
		return modelSlot;
	}

	private partial Button MkSendButton(Vm Vm) {
		// 送出是主動作: 主色按鈕由全域 Primary 樣式上色, hover/pressed 也由樣式統一。
		var send = new Button {
			Content = "↑",
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Width = 32,
			Height = 28,
			Padding = new Thickness(0),
			HorizontalContentAlignment = HAlign.Center,
		};
		send.Classes.Add(AppTheme.Cls.Primary);
		_BtnSend = send;
		send.OnClick(_ => Vm.Send());
		send.IsEnabled(Vm, x => x.CanSend);
		ToolTip.SetTip(send, Todo.I18n("發送訊息"));
		return send;
	}

	private partial Button MkStopButton(Vm Vm) {
		var stop = new Button {
			Content = Todo.I18n("停止"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(10, 0),
		};
		_BtnStop = stop;
		stop.OnClick(_ => Vm.Stop());
		stop.IsVisible(Vm, x => x.CanStop);
		return stop;
	}

	public partial void PickImages() {
		// 事件處理器不能 await；例外在異步本體裡已轉成畫面提示。
		_ = PickImagesAsync(default);
	}

	public partial async Task<nil> PickImagesAsync(CT Ct) {
		try {
			var top = TopLevel.GetTopLevel(this);
			if (top is null) {
				Vm.ReportErr(Todo.I18n("目前環境不支援選檔"));
				return NIL;
			}

			// 1: 開系統選檔。型別過濾只影響挑選體驗，真正的型別判斷由讀取端以檔頭魔數做。
			var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
				Title = Todo.I18n("選擇圖片"),
				AllowMultiple = true,
				FileTypeFilter = [
					new FilePickerFileType(Todo.I18n("圖片")) {
						Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif"],
						MimeTypes = ["image/*"],
					},
				],
			});

			// 2: 逐張讀成 Base64。讀不到就跳過該張，不讓一張失敗毀掉整次選取。
			foreach (var file in files) {
				Ct.ThrowIfCancellationRequested();
				await TryAddStorageImageAsync(file, Ct);
			}
		}
		catch (OperationCanceledException) {
			// 使用者取消選檔：不是錯誤。
		}
		catch (Exception ex) {
			Vm.ReportErr(ex.Message);
		}
		return NIL;
	}

	public partial async Task<nil> TryPasteImageAsync(CT Ct) {
		try {
			var top = TopLevel.GetTopLevel(this);
			if (top is null) {
				return NIL;
			}
			var clip = top.Clipboard;
			if (clip is null) {
				return NIL;
			}

			// 1: 先看剪貼板是不是檔案（檔案管理器複製圖片最常見）。
			var files = await clip.TryGetFilesAsync();
			if (files is { Length: > 0 }) {
				foreach (var file in files) {
					Ct.ThrowIfCancellationRequested();
					// TryGetFilesAsync 的項目是 IStorageItem；只有檔案（IStorageFile）能開流讀圖片。
					if (file is not IStorageFile imageFile) {
						continue;
					}
					await TryAddStorageImageAsync(imageFile, Ct);
				}
				return NIL;
			}

			// 2: 再看有沒有位圖（截圖工具複製的通常是位圖）。轉成 PNG 再送。
			await AddClipboardBitmapAsync(Ct);
		}
		catch (OperationCanceledException) {
			// 取消不是錯誤。
		}
		catch (Exception ex) {
			Vm.ReportErr(ex.Message);
		}
		return NIL;
	}

	private partial async Task<nil> AddClipboardBitmapAsync(CT Ct) {
		var top = TopLevel.GetTopLevel(this);
		var clip = top?.Clipboard;
		if (clip is null) {
			return NIL;
		}
		var data = await clip.TryGetDataAsync();
		if (data is null) {
			return NIL;
		}
		using (data as IDisposable) {
			var bitmap = await data.TryGetValueAsync(DataFormat.Bitmap);
			if (bitmap is null) {
				return NIL;
			}
			using var ms = new MemoryStream();
			// 明確指定 PNG：串流沒有副檔名可推格式，交給編碼器選項才不會依環境改變。
			bitmap.Save(ms, new PngBitmapEncoderOptions());
			bitmap.Dispose();
			if (ms.Length > MaxImageBytes) {
				Vm.ReportErr(Todo.I18n($"剪貼簿圖片過大（單檔上限 {MaxImageBytes / (1024 * 1024)} MB）"));
				return NIL;
			}
			if (PendingImageBytes() + ms.Length > MaxTotalImageBytes) {
				Vm.ReportErr(Todo.I18n($"待送圖片總量超限（上限 {MaxTotalImageBytes / (1024 * 1024)} MB），已略過"));
				return NIL;
			}
			Ct.ThrowIfCancellationRequested();
			Vm.AddImage(new ImgIn {
				MediaType = "image/png",
				Base64 = Convert.ToBase64String(ms.ToArray()),
			});
		}
		return NIL;
	}

	private partial async Task<nil> TryAddStorageImageAsync(IStorageFile File, CT Ct) {
		try {
			// 已有待送圖片佔滿總量時不必再開流。
			if (PendingImageBytes() >= MaxTotalImageBytes) {
				Vm.ReportErr(Todo.I18n($"待送圖片總量超限（上限 {MaxTotalImageBytes / (1024 * 1024)} MB），已略過：{File.Name}"));
				return NIL;
			}
			var image = await ReadStorageImageAsync(File, Ct);
			if (image is null) {
				return NIL;
			}
			// 讀回後再以實際位元組數檢查總量；單檔上限已在讀流時擋掉。
			if (PendingImageBytes() + EstimateDecodedImageBytes(image.Base64) > MaxTotalImageBytes) {
				Vm.ReportErr(Todo.I18n($"待送圖片總量超限（上限 {MaxTotalImageBytes / (1024 * 1024)} MB），已略過：{File.Name}"));
				return NIL;
			}
			Vm.AddImage(image);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception ex) {
			Vm.ReportErr(Todo.I18n("讀取圖片失敗：") + ex.Message);
		}
		return NIL;
	}

	private partial async Task<ImgIn?> ReadStorageImageAsync(IStorageFile File, CT Ct) {
		// 1: 以 Storage 串流讀入；邊讀邊檢查單檔上限，不把超限檔案整份吞進記憶體。
		using var stream = await File.OpenReadAsync();
		using var ms = new MemoryStream();
		var buffer = new byte[81920];
		while (true) {
			Ct.ThrowIfCancellationRequested();
			var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), Ct);
			if (read == 0) {
				break;
			}
			if (ms.Length + read > MaxImageBytes) {
				Vm.ReportErr(Todo.I18n($"圖片檔過大（單檔上限 {MaxImageBytes / (1024 * 1024)} MB）：{File.Name}"));
				return null;
			}
			ms.Write(buffer, 0, read);
		}
		if (ms.Length == 0) {
			Vm.ReportErr(Todo.I18n($"找不到或無法讀取圖片檔：{File.Name}"));
			return null;
		}
		// 2: 魔數判斷實際 MIME；不看副檔名，避免偽造副檔名繞過。
		var bytes = ms.ToArray();
		var mediaType = SniffImageMediaType(bytes);
		if (mediaType is null) {
			Vm.ReportErr(Todo.I18n($"不支援的圖片格式：{File.Name}"));
			return null;
		}
		return new ImgIn {
			MediaType = mediaType,
			Base64 = Convert.ToBase64String(bytes),
		};
	}

	private partial i64 PendingImageBytes() {
		i64 total = 0;
		foreach (var image in Vm.PendingImages) {
			total += EstimateDecodedImageBytes(image.Base64);
		}
		return total;
	}

	private static partial i64 EstimateDecodedImageBytes(str Base64) {
		if (str.IsNullOrEmpty(Base64)) {
			return 0;
		}
		var padding = Base64.EndsWith("==", StringComparison.Ordinal)
			? 2
			: Base64.EndsWith("=", StringComparison.Ordinal) ? 1 : 0;
		return (i64)Base64.Length * 3 / 4 - padding;
	}

	public static partial str? SniffImageMediaType(byte[] Bytes) {
		if (Bytes is null || Bytes.Length < 4) {
			return null;
		}
		if (Bytes.Length >= 8
			&& Bytes[0] == 0x89 && Bytes[1] == 0x50 && Bytes[2] == 0x4E && Bytes[3] == 0x47
			&& Bytes[4] == 0x0D && Bytes[5] == 0x0A && Bytes[6] == 0x1A && Bytes[7] == 0x0A) {
			return "image/png";
		}
		if (Bytes.Length >= 3 && Bytes[0] == 0xFF && Bytes[1] == 0xD8 && Bytes[2] == 0xFF) {
			return "image/jpeg";
		}
		if (Bytes.Length >= 6
			&& Bytes[0] == (byte)'G' && Bytes[1] == (byte)'I' && Bytes[2] == (byte)'F'
			&& Bytes[3] == (byte)'8' && (Bytes[4] == (byte)'7' || Bytes[4] == (byte)'9')
			&& Bytes[5] == (byte)'a') {
			return "image/gif";
		}
		if (Bytes.Length >= 12
			&& Bytes[0] == (byte)'R' && Bytes[1] == (byte)'I' && Bytes[2] == (byte)'F' && Bytes[3] == (byte)'F'
			&& Bytes[8] == (byte)'W' && Bytes[9] == (byte)'E' && Bytes[10] == (byte)'B' && Bytes[11] == (byte)'P') {
			return "image/webp";
		}
		return null;
	}

	public partial void OnInputKeyDown(KeyEventArgs E) {
		// 1: Enter 發送、Shift+Enter 換行。吃掉按鍵，免得輸入框自己又插入一個換行。
		if (E.Key == Key.Enter && !E.KeyModifiers.HasFlag(KeyModifiers.Shift)) {
			E.Handled = true;
			Vm.Send();
			return;
		}

		// 2: Ctrl+V：不一開始就攔截（文字貼上照常走），只在剪貼板有圖片時額外附加。
		if (E.Key == Key.V && E.KeyModifiers.HasFlag(KeyModifiers.Control)) {
			_ = TryPasteImageAsync(default);
		}
	}
}
