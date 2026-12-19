namespace Pryts.Ui.Views.Chat;

using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

// 實現文件：只放 SlashRunner 的函數實現，聲明見 SlashRunner.cs。
public partial class SlashRunner {
	public partial SlashRunner() {
	}

	public partial SlashRunner(
		IAgentSvc? Agent,
		ISessionStore? Store,
		ICompactor? Compactor,
		ICfgReader? CfgReader,
		ICfgAccessor? CfgAccessor,
		IWorkspaceSvc? Ws
	) {
		this.Agent = Agent;
		this.Store = Store;
		this.Compactor = Compactor;
		this.CfgReader = CfgReader;
		this.CfgAccessor = CfgAccessor;
		this.Ws = Ws;
	}

	public partial async Task<SlashRtn> Run(SlashCmd Cmd, CT Ct) {
		try {
			var def = SlashCatalog.FindByKind(Cmd.Kind);
			if (def is null) {
				// 未知命令不猜、不送模型；把可用命令整段回給使用者。
				return SlashRtn.Ok(Todo.I18n($"未知命令：{Cmd.Raw.Trim()}")
					+ "\n" + SlashCmd.Usage());
			}
			return await def.Handler(this, Cmd, Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			// 調-2: 命令層未預期的例外也留上下文日誌，不只回泡泡。
			AppLog.Warn($"[SlashRunner] 命令 {Cmd.Raw.Trim()} 執行未預期失敗（會話 {SessId}）：{Ex}");
			return SlashRtn.Err(Todo.I18n("命令執行失敗：") + Ex.Message);
		}
	}

	[Doc("`/clear`：開一個同工作目錄、同模型的新會話。清空＝開新會話，不是刪日誌。")]
	public partial async Task<SlashRtn> RunClear(CT Ct) {
		if (Agent is null || Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話服務尚未註冊，無法清空。"));
		}
		var meta = await Store.Get(SessId, Ct);
		if (meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話，無法清空。"));
		}
		var newMeta = await Agent.CreateSess(meta.Cwd, meta.Model, Ct);
		return SlashRtn.Ok(
			Todo.I18n($"已清空：開了一個新會話（{newMeta.Id}），舊會話仍保留在清單裡。")
			,newMeta.Id
		);
	}

	[Doc("`/compact`：無視閾值立即壓縮；歷史太短沒得壓時如實說。")]
	public partial async Task<SlashRtn> RunCompact(CT Ct) {
		if (Compactor is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：壓縮器尚未註冊。"));
		}
		if (str.IsNullOrWhiteSpace(SessId)) {
			return SlashRtn.Err(Todo.I18n("尚未選擇會話。"));
		}
		try {
			var done = await Compactor.ForceCompact(SessId, Ct);
			return done
				? SlashRtn.Ok(Todo.I18n("已壓縮上下文。"))
				: SlashRtn.Ok(Todo.I18n("歷史太短，無需壓縮。"));
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			AppLog.Warn($"[SlashRunner] /compact 失敗（會話 {SessId}）：{Ex.Message}");
			return SlashRtn.Err(Todo.I18n("壓縮失敗：") + Ex.Message);
		}
	}

	[Doc("`/model [名稱]`：沒有參數時顯示當前模型，有參數時寫回會話中繼資料。")]
	public partial async Task<SlashRtn> RunModel(str Arg, CT Ct) {
		if (Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話存儲尚未註冊。"));
		}
		var meta = await Store.Get(SessId, Ct);
		if (meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話。"));
		}
		if (str.IsNullOrWhiteSpace(Arg)) {
			var cur = str.IsNullOrWhiteSpace(meta.Model)
				? Todo.I18n("（用全局預設）")
				: meta.Model;
			return SlashRtn.Ok(Todo.I18n($"目前模型：{cur}"));
		}
		// 寫回會話中繼資料後通知主窗體刷新（側欄／頂欄顯示的模型值會跟著變）。
		meta.Model = Arg.Trim();
		await Store.UpdateMeta(meta, Ct);
		return SlashRtn.Ok(Todo.I18n($"已切換模型：{meta.Model}（下一輪生效）"), MetaChanged: true);
	}

	[Doc("`/perm [full|readonly]`：沒有參數時顯示，有參數時寫入配置並保存。")]
	public partial async Task<SlashRtn> RunPerm(str Arg, CT Ct) {
		// 讀取走可替換委託（測試注入），否則讀注入的配置讀者。
		var curRaw = ReadPermCfg?.Invoke() ?? CfgReader?.Get(KeysAppCfg.PermMode) ?? "full";
		if (str.IsNullOrWhiteSpace(Arg)) {
			var cur = curRaw == "readonly"
				? Todo.I18n("只讀")
				: Todo.I18n("完全");
			return SlashRtn.Ok(Todo.I18n($"目前權限：{cur}"));
		}
		var norm = Arg.Trim().ToLowerInvariant();
		if (norm is not ("full" or "readonly")) {
			// 用法提示是資訊不是錯誤：使用者只是打錯參數，語氣與呈現都該是提示氣泡。
			return SlashRtn.Ok(Todo.I18n("用法：/perm full 或 /perm readonly"));
		}
		if (WritePermCfg is not null) {
			WritePermCfg(norm);
			return SlashRtn.Ok(Todo.I18n($"權限已切換：{PermText(norm)}"));
		}
		// 寫入只經注入的配置訪問器，不碰具體 AppCfg 單例（審查架-1／擴-2）。
		if (CfgAccessor is null
			|| (CfgAccessor is ILayeredCfgAccessor layered && layered.Writable is null)) {
			return SlashRtn.Err(Todo.I18n("配置沒有可寫源：未能切換權限。"));
		}
		CfgAccessor.SetNoSave(KeysAppCfg.PermMode, norm);
		try {
			await CfgAccessor.Save(Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			AppLog.Warn($"[SlashRunner] 保存權限設定失敗：{Ex.Message}");
			return SlashRtn.Err(Todo.I18n("保存權限設定失敗：") + Ex.Message);
		}
		return SlashRtn.Ok(Todo.I18n($"權限已切換：{PermText(norm)}（已保存）"));
	}

	[Doc("權限值的顯示文字。")]
	private static partial str PermText(str Value) {
		return Value == "readonly"
			? Todo.I18n("只讀")
			: Todo.I18n("完全");
	}

	[Doc($$"""
	/cwd 命令：沒有參數時顯示目前工作目錄；
	有參數時驗證目錄存在（相對路徑以會話當前目錄為基準）→ 走引擎 {{nameof(IAgentSvc.SetCwd)}}
	（中繼資料立即更新＋CfgChange 事件入日誌）→ 把新目錄登記為工作區（{{nameof(IWorkspaceSvc)}}）。
	*不再把工作目錄層掛到全局配置門面*: 引擎按會話 Cwd 經 {{nameof(ISessCfgResolver)}} 解析（審查架-3／功-6）。
	*成功時 {{nameof(SlashRtn.MetaChanged)}} 為 true*，VmChat 據此通知主窗體刷新側欄（審查功-5）。
	""")]
	public partial async Task<SlashRtn> RunCwd(str Arg, CT Ct) {
		if (Agent is null || Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話服務尚未註冊。"));
		}
		if (str.IsNullOrWhiteSpace(SessId)) {
			return SlashRtn.Err(Todo.I18n("尚未選擇會話。"));
		}
		var meta = await Store.Get(SessId, Ct);
		if (meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話。"));
		}
		if (str.IsNullOrWhiteSpace(Arg)) {
			return SlashRtn.Ok(Todo.I18n($"目前工作目錄：{meta.Cwd}"));
		}

		// 1: 共用路徑規則：展開 ~、相對路徑以會話當前 Cwd 為基準、驗證目錄存在（審查功-4／工-2）。
		var raw = Arg.Trim();
		if (!TryValidateCwd(raw, meta.Cwd, out var full, out var err)) {
			AppLog.Warn($"[SlashRunner] /cwd 路徑無效（會話 {SessId}，當前 {meta.Cwd}，輸入 {raw}）：{err}");
			return SlashRtn.Err(err ?? Todo.I18n($"路徑無效：{raw}"));
		}

		// 2: 引擎切換（寫 CfgChange 事件並廣播）；失敗記上下文日誌（審查調-2）。
		try {
			await Agent.SetCwd(SessId, full, Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			AppLog.Warn($"[SlashRunner] /cwd 引擎切換失敗（會話 {SessId}，{meta.Cwd} → {full}）：{Ex.Message}");
			return SlashRtn.Err(Todo.I18n("切換工作目錄失敗：") + Ex.Message);
		}

		// 3: 登記工作區（照 dsh 語義，只記錄目錄為工作區；已註冊則冪等）。
		//    登記失敗只警告，不否定已成功的目錄切換（工作區分組是附加上下文）。
		if (Ws is not null) {
			try {
				await Ws.RegisterAsync(full, null, Ct);
			}
			catch (OperationCanceledException) {
				throw;
			}
			catch (Exception Ex) {
				AppLog.Warn($"[SlashRunner] /cwd 登記工作區失敗（會話 {SessId}，{full}）：{Ex.Message}");
			}
		}

		AppLog.Info($"[SlashRunner] /cwd 已切換（會話 {SessId}）：'{meta.Cwd}' → '{full}'");
		return SlashRtn.Ok(Todo.I18n($"已切換工作目錄：{full}"), MetaChanged: true);
	}

	[Doc("按共用路徑規則（優先走工作區服務）驗證目錄並正規化；相對路徑以會話當前目錄為基準。")]
	private partial bool TryValidateCwd(str Raw, str BaseDir, out str Full, out str? Err) {
		if (Ws is not null) {
			return Ws.TryValidateDir(Raw, BaseDir, out Full, out Err);
		}
		return CwdPath.TryResolveDir(Raw, BaseDir, out Full, out Err);
	}
}
