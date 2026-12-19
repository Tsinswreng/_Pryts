namespace Pryts.Core.Agent;

using Pryts.Core.Session;

using Tsinswreng.CsCore;

[Doc($$"""
模型名的三層回退解析（審查需-7, 從 {{nameof(SvcAgent)}} 抽出共用）。

*爲何抽共用*: 壓縮與標題生成的旁路請求過去只取全域模型, 會話級選了模型它們也不認,
界面上換模型後壓縮仍打到舊模型。三層回退（單輪覆蓋 → 會話 → 全域）是同一條規則,
主循環與旁路共用一份才科學。
""")]
public static partial class ModelResolve {
	[Doc($$"""
	按三層回退解析模型名。
	#Prm[{{nameof(Override)}}][本輪覆蓋; null／空白表示不覆蓋。]
	#Prm[{{nameof(Meta)}}][會話中繼資料; 會話級設定從這裏取。]
	#Prm[{{nameof(Cfg)}}][引擎配置; 全域默認模型從這裏取（按會話目錄解析）。]
	#Rtn[要用的模型名。]
	#Throw[AgentStateErr][三層都沒有時; 鍵 Agent/NoModel。]
	""")]
	public static partial str Resolve(str? Override, SessMeta Meta, IAgentCfgSrc Cfg);

	[Doc($$"""
	寬容版: 三層都沒有時回 null 而不拋。
	旁路（標題、壓縮）用——它們的失敗策略是「放棄這次生成」而不是讓整輪陪葬。
	""")]
	public static partial str? TryResolve(str? Override, SessMeta Meta, IAgentCfgSrc Cfg);
}
