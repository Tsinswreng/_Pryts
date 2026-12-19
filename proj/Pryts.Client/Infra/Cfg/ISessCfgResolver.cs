namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;

[Doc($$"""
會話範圍的配置解析器：以會話／工作目錄算出「全局兩層 ＋ 工作目錄白名單覆蓋」的有效讀者。

*為何取代全域可變工作目錄層（審查架-3／功-6）*: 過去 UI 在切會話時把整個進程唯一的
配置門面切到某個目錄的 `.pryts.jsonc`，並行會話、快速切換與無界面宿主都會讀錯層。
本解析器按「這次查詢屬於哪個會話／目錄」即時解析, 不持有可變的全局「當前工作目錄」;
GUI、Headless、ACP 與子智能體共用同一條路徑。

*回傳值*: 可立即用於取值的 {{nameof(Tsinswreng.CsCfg.ICfgReader)}}（有效配置視圖）。
實現可依工作目錄快取，但語義上每次請求都代表該會話自己的配置。
""")]
public interface ISessCfgResolver {
	[Doc($$"""
	解析指定會話的有效配置讀者。
	#Prm[{{nameof(SessId)}}][會話 id；僅供日誌與日後按會話覆蓋；可為空串。]
	#Prm[{{nameof(Cwd)}}][會話工作目錄；空時回全局兩層。]
	#Rtn[有效的配置讀者；永不為 null。]
	""")]
	ICfgReader ForSess(str SessId, str? Cwd);

	[Doc($$"""
	解析指定工作目錄的有效配置讀者（沒有會話上下文時用，例如依 Cwd 查引擎配置）。
	#Prm[{{nameof(Cwd)}}][工作目錄；空時回全局兩層。]
	#Rtn[有效的配置讀者；永不為 null。]
	""")]
	ICfgReader ForCwd(str? Cwd) {
		return ForSess("", Cwd);
	}
}
