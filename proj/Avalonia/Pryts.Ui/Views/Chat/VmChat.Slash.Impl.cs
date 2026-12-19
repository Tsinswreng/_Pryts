namespace Pryts.Ui.Views.Chat;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;

// 實現文件（斜線命令）：/cwd 等命令的派發、結果顯示與權限保存；聲明見 VmChat.cs。
public partial class VmChat {

	public partial async Task<nil> RunSlashAsync(SlashCmd Cmd, CT Ct) {
		// 派發前同步會話 id：測試與外部呼叫可能直接改 SessionId 而不經 OpenSession，
		// 執行器讀自己的 SessId，這裡保證兩者一致（單一同步點）。
		Slash.SessId = SessionId;
		// 權限讀寫的可替換入口同樣轉發（測試注入；默認走契約配置讀者）。
		Slash.ReadPermCfg = ReadPermCfg ?? (() => CfgPermRead());
		Slash.WritePermCfg = WritePermCfg;
		// 派發給執行器；結果统一轉成氣泡與狀態列，命令本身不進日誌不送模型。
		var Rtn = await Slash.Run(Cmd, Ct);
		if (Rtn.IsError) {
			ReportErr(Rtn.Text);
			return NIL;
		}
		AddInfo(Rtn.Text);
		StatusText = Rtn.Text;
		// 功-5: /cwd、/model 改寫了會話中繼資料 → 通知主窗體刷新側欄與選中 meta。
		if (Rtn.MetaChanged) {
			SessionMetaChanged?.Invoke(SessionId);
		}
		// /clear 成功後執行器只回新會話 id；切換由這裡（Vm）做，執行器不碰顯示。
		if (!str.IsNullOrWhiteSpace(Rtn.NewSessId)) {
			ClearImages();
			OpenSession(Rtn.NewSessId);
			SessionSwitched?.Invoke(Rtn.NewSessId);
		}
		return NIL;
	}

	public partial str CfgPermRead() {
		try {
			return ReadPermCfg?.Invoke() ?? Cfg?.Get(KeysAppCfg.PermMode) ?? "full";
		}
		catch (Exception) {
			// 配置尚未接好時就當默認值；查詢權限不該讓命令崩掉。
			return "full";
		}
	}

	public partial void RunPerm(str Mode) {
		// 視圖選單的入口：組一條 /perm 命令走執行器，結果照命令的統一顯示路徑。
		Fire(RunSlashAsync(SlashCmd.Parse($"/perm {Mode}"), default));
	}

	public partial async Task<nil> SavePermAsync(CT Ct) {
		if (CfgAccessor is null) {
			return NIL;
		}
		try {
			await CfgAccessor.Save(Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Todo.I18n("保存權限設定失敗：") + Ex.Message));
		}
		return NIL;
	}

	private static partial str PermText(str Value) {
		return Value == "readonly"
			? Todo.I18n("只讀")
			: Todo.I18n("完全");
	}
}
