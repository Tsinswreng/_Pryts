namespace Pryts.Core.Agent;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
子智能體模型策略的 JSON 編解碼與會話事件包裝。

*形狀照 dsh*: 設定鍵與策略事件都用 `allowedModels: [{ provider, model }]`；
Pryts 沒有 reasoning effort，故不寫該欄位也不接受它冒充授權。
*AOT 安全*: 全部用手寫 Utf8JsonWriter／JsonDocument，不用反射序列化。
""")]
public static partial class SubagentModelPolicyJson{
	[Doc($$"""
	解析允許路由清單的 JSON 陣列。
	Pryts 形狀：`[{"provider":"...","model":"..."}]`。
	容錯：壞 JSON、根不是陣列、非物件項、空白或重複項都跳過（壞 JSON 記警告）。
	#Prm[{{nameof(Json)}}][設定鍵的原值；空串或空白視為空清單。]
	#Rtn[有效路由清單；順序保持，重複（供應商＋模型精確相同）只留第一條。]
	""")]
	public static partial IList<SubagentModelRoute> ParseRoutes(str? Json);

	[Doc($$"""
	把路由清單序列化成配置鍵的 JSON 陣列。
	#Prm[{{nameof(Routes)}}][路由清單；空白或重複項跳過。]
	#Rtn[JSON 字串；空清單為 `[]`。]
	""")]
	public static partial str SerializeRoutes(IList<SubagentModelRoute> Routes);

	[Doc($$"""
	序列化寫進 `CfgChange.ArgsJson` 的會話策略負載（含 kind 標記）。
	#Prm[{{nameof(Policy)}}][要記下的策略快照。]
	#Rtn[JSON 字串；鍵名固定為 kind／enabled／allowedModels。]
	""")]
	public static partial str SerializePolicyPayload(SubagentModelSessionPolicy Policy);

	[Doc($$"""
	解析會話策略負載；不是本功能寫的負載或形狀不對時回 null。
	#Prm[{{nameof(Json)}}][事件 ArgsJson；可為 null。]
	#Rtn[策略快照；kind 不符或解析失敗回 null。]
	""")]
	public static partial SubagentModelSessionPolicy? ParsePolicyPayload(str? Json);
}

[Doc("""
把會話策略快照包成 `CfgChange` 事件（只寫日誌、不進模型歷史）。

*為何借用 CfgChange*: Core 的事件枚舉不可在本輪改；`CfgChange` 在提示詞投影、
ACP 投影、界面對話投影與 headless 輸出裡都已被明確忽略，且語義上是
「權限模式或模型選擇變更」。負載放在 `ArgsJson`，不會影響既有
`Text`/`Model`/`Cwd` 欄位的讀者。
""")]
public static partial class SubagentModelPolicyEv{
	[Doc("負載 kind 標記；與其他 CfgChange 負載區分。")]
	public const str PayloadKind = "subagent-model-selection-policy";

	[Doc($$"""
	由策略快照建立一條事件。
	#Prm[{{nameof(Policy)}}][要寫入日誌的策略。]
	#Rtn[新事件；Type 為 {{nameof(ESessEvType.CfgChange)}}，ArgsJson 為帶標記的負載。]
	""")]
	public static partial SessEv MkEv(SubagentModelSessionPolicy Policy);

	[Doc($$"""
	若事件是策略記錄，還原成快照。
	#Prm[{{nameof(Ev)}}][日誌事件。]
	#Rtn[策略快照；不是策略事件或負載不合法時回 null。]
	""")]
	public static partial SubagentModelSessionPolicy? TryRead(SessEv Ev);
}

[Doc("""
會話策略解析器：讀取既有記錄，沒有就為會話快照當前設定並記進日誌。

*繼承規則*: 沿目前會話的 `ParentId` 鏈往上找第一條已記錄策略（子會話因此繼承父／根
會話的授權）；整條鏈都沒有時，以宿主當前偏好為這個會話（根）記一份。
*設定只影響新會話*: 已有記錄的會話永遠用它自己的快照，之後改設定只會進新會話的記錄。
*與 dsh 一致*: 引擎在會話建立成功後若配置來源同時實作 {{nameof(ISubagentModelPolicySrc)}}
（`SvcAgent` 的建立 hook），就呼叫本解析器為新會話記快照；子會話沿 `ParentId`
找到父策略，不重複記。
*兼容舊會話／無 hook 宿主*: 若日誌裡還沒有策略記錄（舊會話或精簡裝配），
解析器仍在首次派子／發現工具首次查詢時補記一份當前設定快照。
""")]
public static partial class SubagentModelPolicyResolver{
	[Doc($$"""
	取得（必要時建立並記錄）會話的子智能體模型策略。
	#Prm[{{nameof(Store)}}][會話存儲。]
	#Prm[{{nameof(SessId)}}][目前會話 id。]
	#Prm[{{nameof(Src)}}][宿主策略來源。]
	#Rtn[本會話有效的策略快照。]
	#Throw[與 {{nameof(ISessionStore.Get)}}／{{nameof(ISessionStore.Append)}} 相同。]
	""")]
	public static partial Task<SubagentModelSessionPolicy> ResolveAsync(
		ISessionStore Store
		,str SessId
		,ISubagentModelPolicySrc Src
		,CT Ct
	);
}
