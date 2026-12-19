namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;

[Doc($$"""
把 {{nameof(ModelEntry)}} 組成可存進配置／會話中繼資料的模型引用字串。

*為何單獨一個純函式*: 模型引用 `供應商/模型id`（無供應商時裸 id）在 VmChat、VmMain、
設定頁與策略來源多處都要組出同一形狀；各寫一份 `Provider + "/" + Id` 遲早漂移。
與 {{nameof(ModelCatalog.Resolve)}} 的解析語義對稱。
""")]
public static partial class ModelEntryRef {
	[Doc($$"""
	模型條目的完整引用：有 {{nameof(ModelEntry.Provider)}} 時為 `供應商/模型id`，否則裸 id。
	#Prm[{{nameof(Entry)}}][模型條目。]
	#Rtn[模型引用字串。]
	""")]
	public static partial str Of(ModelEntry Entry);
}
