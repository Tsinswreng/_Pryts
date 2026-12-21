namespace Pryts.Biz.LocalClient.Infra.Cfg;

using System.Text.Json;
using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
MCP 伺服器清單的來源: 每次取值都從配置門面讀 `KeysAppCfg.McpServers` 並解析。

*為何在 LocalClient*: 配置鍵族屬於客戶端(`Pryts.Client`), 而 MCP 客戶端在
`Pryts.Biz`; 由本地客戶端這個裝配層做映射, 兩邊都不必反向依賴。

*容錯*: 清單壞掉時回空清單並記警告——MCP 掛不上不該讓整個應用起不來。
缺欄位、型別不對的項目一律當「沒給」, 由 {{nameof(SvcMcpHost)}} 在載入時跳過並警告。

*為何每次重讀*: 設定頁改完清單後重建宿主就能生效; 快取只會讓「改了沒生效」更難查。
""")]
public partial class SvcMcpCfgSrc : IMcpCfgSrc{
	[Doc("配置讀者; 通常是 `AppCfg.Inst`。")]
	public ICfgReader Cfg {get;set;}

	[Doc("最近一次解析留下的警告; 供設定頁與測試觀察, 同時已寫進日誌。")]
	public IList<str> Warnings {get;} = [];

	[Doc($$"""
	建立清單來源。
	#Prm[{{nameof(Cfg)}}][配置讀者。]
	""")]
	public partial SvcMcpCfgSrc(ICfgReader Cfg);

	[Doc("當前的伺服器清單; 內容不合法時為空列表。")]
	public partial IList<McpServerCfg> Servers{get;}

	[Doc("記一條警告: 存進 Warnings 並寫進日誌。")]
	private partial void Warn(str Message);
}
