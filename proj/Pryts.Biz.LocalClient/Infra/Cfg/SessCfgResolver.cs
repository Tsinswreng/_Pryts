namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;

[Doc($$"""
{{nameof(ISessCfgResolver)}} 的本地客戶端實現：全局兩層 ＋ 依會話工作目錄的 `.pryts.jsonc` 白名單層。

*為何不再把工作目錄層掛到全局門面（審查架-3／功-6）*: 舊做法由 UI 在切換會話時呼叫
`AppCfg.SetWorkspaceDir`，把進程唯一的一份配置門面切到某個目錄；快速切換或並行會話
會讓引擎讀到別的目錄的配置。現在依工作目錄即時解析，並把結果疊在全局兩層之前。

*安全鍵白名單*: 工作目錄層經 {{nameof(FilteredCfgReader)}} 與 {{nameof(WsCfgPolicy)}} 過濾，
只允許非安全的運行調項目覆蓋；權限模式、命令閘門、供應商端點／金鑰、MCP 等一律由全局提供（審查安-1）。

*快取*: 以正規化工作目錄為鍵快取；檔案修改時間變化時重讀。壞 JSON 只警告並按「沒有這一層」處理。
""")]
public partial class SessCfgResolver : ISessCfgResolver {
	[Doc("全局兩層的配置讀者（通常是 `AppCfg.Inst` 的非工作目錄視圖）。")]
	public ICfgReader Global { get; set; }

	[Doc("保護快取的鎖。")]
	readonly obj Gate = new();

	[Doc("正規化工作目錄 → 已解析的層；Reader 為 null 表示該目錄沒有有效的覆蓋層。")]
	readonly Dictionary<str, CacheEntry> _Cache = new(StringComparer.Ordinal);

	[Doc("一個目錄的解析快取：檔案是否存在、最後修改時間與組合後的讀者。")]
	class CacheEntry {
		[Doc("檔案是否存在。")]
		public bool Exists;
		[Doc("檔案最後修改時刻的 ticks；不存在時為 0。")]
		public long WriteTicks;
		[Doc("組合後的有效讀者；null 表示直接用 Global。")]
		public ICfgReader? Reader;
	}

	[Doc($$"""
	建構子。
	#Prm[{{nameof(Global)}}][全局配置讀者，不可為 null。]
	""")]
	public partial SessCfgResolver(ICfgReader Global);

	public partial ICfgReader ForSess(str SessId, str? Cwd);
}
