namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;

[Doc("""
憑證儲存的最小契約：只按「金鑰引用名」存取秘密值，不提供列舉或回顯到配置的介面。

*為何不把秘密放配置檔*: 日常配置檔 `App.Rw.jsonc` 是整份重寫且可能被備份／閱讀；
供應商 profile 只記 `apiKeyEnv` 引用名，秘密放本地層的憑證儲存（Data 目錄）。
""")]
public interface ICredentialStore {
	[Doc("指定引用目前是否有非空秘密值。")]
	bool Has(str Ref);

	[Doc("取出秘密值供請求使用；未設定時回 null。")]
	str? Get(str Ref);

	[Doc("寫入或覆蓋指定引用的秘密值。")]
	void Set(str Ref, str Secret);

	[Doc("移除指定引用；回傳原本是否存在。")]
	bool Remove(str Ref);
}
