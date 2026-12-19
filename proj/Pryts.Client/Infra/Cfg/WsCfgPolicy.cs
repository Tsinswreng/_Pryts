namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;

[Doc($$"""
工作目錄配置層（`.pryts.jsonc`）的鍵白名單政策。

*為何要有白名單（審查安-1）*: 需求允許「全局一份、工作目錄一份，後者覆蓋前者」,
但工作目錄可能是從外部克隆來的、或只是被選為會話目錄；若允許它覆蓋安全相關鍵,
一個帶 `.pryts.jsonc` 的目錄就能把權限模式改成完全、關掉命令閘門、或改寫模型供應商的
端點／金鑰，甚至讓 MCP 啟動任意命令。故工作目錄層只允許覆蓋非安全的運行調項目,
其餘鍵一律忽略（讀取仍落在全局兩層）。

*允許覆蓋*: {{nameof(KeysAppCfg.Model)}}、{{nameof(KeysAppCfg.Models)}}、
{{nameof(KeysAppCfg.ContextWindow)}}、{{nameof(KeysAppCfg.CompactThreshold)}}、
{{nameof(KeysAppCfg.MaxSteps)}}、{{nameof(KeysAppCfg.MaxToolParallel)}}、
{{nameof(KeysAppCfg.CompactPrompt)}}。
*一律禁止工作目錄層覆蓋*（即使檔案裡有也只有全局值生效）:
{{nameof(KeysAppCfg.PermMode)}}、{{nameof(KeysAppCfg.CmdGateEnabled)}}、
{{nameof(KeysAppCfg.CmdGateRules)}}、{{nameof(KeysAppCfg.Providers)}}、
{{nameof(KeysAppCfg.DefaultProvider)}}、{{nameof(KeysAppCfg.ApiBaseUrl)}}、
{{nameof(KeysAppCfg.ApiKey)}}、{{nameof(KeysAppCfg.WebAllowPrivate)}}、
{{nameof(KeysAppCfg.McpServers)}}、{{nameof(KeysAppCfg.SubagentMaxPerSess)}}、
{{nameof(KeysAppCfg.ServerBaseUrl)}}、{{nameof(KeysAppCfg.RwCfgPath)}}、
{{nameof(KeysAppCfg.Cwd)}}、{{nameof(KeysAppCfg.Lang)}}。
""")]
public static partial class WsCfgPolicy {
	[Doc("工作目錄層允許覆蓋的鍵名集合（配置路徑單段鍵名）。")]
	public static partial IReadOnlySet<str> AllowedKeyNames { get; }

	[Doc($$"""
	判斷一條配置路徑是否允許由工作目錄層提供。
	#Prm[{{nameof(Path)}}][配置路徑分段；只有單段且命中白名單才允許。]
	#Rtn[允許時 true。]
	""")]
	public static partial bool IsAllowed(IReadOnlyList<str> Path);
}
