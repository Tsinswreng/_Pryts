namespace Pryts.Ui.Views.Chat;

using Pryts.Client.Infra.Workspace;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc("""
斜線命令的執行器：一條已解析的命令 → 對會話／配置的實際動作。

*爲何從 VmChat 抽出*: 命令的執行只依賴引擎接口與配置／工作區契約，
不含 UI 線程與顯示集合；抽成獨立類後：
一、VmChat 只剩編排（解析→派發→顯示結果）；
二、命令效果（開新會話、寫中繼資料、寫配置、切工作目錄）可以脫離 Vm 單獨斷言；
三、日後加命令只動本類與 `SlashCmd` 的解析。

*結果的表達*: 執行器不直接碰顯示集合，結果以 `Rtn` 回給呼叫方（VmChat）
決定怎麼顯示——「命令做了甚麼」與「畫面怎麼呈現」分開。

*依賴*: 會話服務、存儲、壓縮器、配置與工作區服務都可經建構子或公開屬性注入；
不依賴具體配置實現（審查架-1／擴-2），只認 `ICfgReader`／`ICfgAccessor`／`IWorkspaceSvc`。
""")]
public partial class SlashRunner {
	[Doc("會話服務；`/clear` 建新會話、`/cwd` 切目錄用。未就緒時命令回「未就緒」。")]
	public IAgentSvc? Agent {
		get;
	}

	[Doc("會話存儲；`/model` 與 `/cwd` 讀寫中繼資料用。")]
	public ISessionStore? Store {
		get;
	}

	[Doc("壓縮器；`/compact` 用。")]
	public ICompactor? Compactor {
		get;
	}

	[Doc("配置讀者（全局兩層）；`/perm` 查詢與預設寫入用。null 時回退已知默認。")]
	public ICfgReader? CfgReader {
		get;
	}

	[Doc("配置訪問器；`/perm` 寫入並保存用。null 表示沒有可寫配置源。")]
	public ICfgAccessor? CfgAccessor {
		get;
	}

	[Doc("工作區服務；`/cwd` 成功後把新目錄登記為工作區（照 dsh 語義，只註冊不搬檔）。")]
	public IWorkspaceSvc? Ws {
		get;
	}

	[Doc("當前會話 id；空表示尚未選擇會話。")]
	public str SessId {
		get;
		set;
	} = "";

	[Doc("權限寫入的可替換入口；null 表示寫配置訪問器並保存。測試用它不碰真實配置。")]
	public Action<str>? WritePermCfg {
		get;
		set;
	}

	[Doc("權限讀取的可替換入口；null 表示讀配置讀者。")]
	public Func<str>? ReadPermCfg {
		get;
		set;
	}

	[Doc("無依賴的建構子；由 VmChat 或測試逐一注入公開屬性。")]
	public partial SlashRunner();

	[Doc($$"""
	以建構子注入全部協作者的建立方式（審查設-1）：欄位一次就位，
	不必在每次呼叫前靠外部逐個賦值；測試與其他宿主可直接使用。
	#Prm[{{nameof(Agent)}}][會話服務。]
	#Prm[{{nameof(Store)}}][會話存儲。]
	#Prm[{{nameof(Compactor)}}][壓縮器。]
	#Prm[{{nameof(CfgReader)}}][配置讀者。]
	#Prm[{{nameof(CfgAccessor)}}][配置訪問器。]
	#Prm[{{nameof(Ws)}}][工作區服務。]
	""")]
	public partial SlashRunner(
		IAgentSvc? Agent,
		ISessionStore? Store,
		ICompactor? Compactor,
		ICfgReader? CfgReader,
		ICfgAccessor? CfgAccessor,
		IWorkspaceSvc? Ws
	);

	[Doc("執行一條已解析的命令。")]
	public partial Task<SlashRtn> Run(SlashCmd Cmd, CT Ct);

	[Doc("`/clear` 的實現。")]
	public partial Task<SlashRtn> RunClear(CT Ct);

	[Doc("`/compact` 的實現。")]
	public partial Task<SlashRtn> RunCompact(CT Ct);

	[Doc("`/model` 的實現。")]
	public partial Task<SlashRtn> RunModel(str Arg, CT Ct);

	[Doc("`/perm` 的實現。")]
	public partial Task<SlashRtn> RunPerm(str Arg, CT Ct);

	[Doc("`/cwd` 的實現。")]
	public partial Task<SlashRtn> RunCwd(str Arg, CT Ct);

	[Doc("權限值的顯示文字。")]
	private static partial str PermText(str Value);

	[Doc("按共用路徑規則（優先走工作區服務）驗證目錄並正規化；相對路徑以會話當前目錄為基準。")]
	private partial bool TryValidateCwd(str Raw, str BaseDir, out str Full, out str? Err);
}

[Doc("一條斜線命令的執行結果；由 VmChat 轉成氣泡或狀態列文字。")]
public class SlashRtn {
	[Doc("結果文字；給使用者看的，已本地化。")]
	public str Text {
		get;
		set;
	} = "";

	[Doc("是否爲錯誤（顯示成錯誤氣泡而非提示）。")]
	public bool IsError {
		get;
		set;
	}

	[Doc("`/clear` 成功後的新會話 id；其他命令爲空。VmChat 據此切換會話。")]
	public str NewSessId {
		get;
		set;
	} = "";

	[Doc($$"""
	成功命令是否改寫了當前會話的中繼資料（`/cwd`、`/model`）。
	VmChat 據此觸發 {{nameof(VmChat.SessionMetaChanged)}}，讓主窗體刷新側欄分組與
	選中會話的 Cwd／模型（審查功-5 的通知介面）。
	""")]
	public bool MetaChanged {
		get;
		set;
	}

	[Doc("成功結果。")]
	public static SlashRtn Ok(str Text, str NewSessId = "", bool MetaChanged = false) {
		return new SlashRtn { Text = Text, NewSessId = NewSessId, MetaChanged = MetaChanged };
	}

	[Doc("失敗結果。")]
	public static SlashRtn Err(str Text) {
		return new SlashRtn { Text = Text, IsError = true };
	}
}
