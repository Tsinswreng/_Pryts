namespace Pryts.Client.Infra.Workspace;

using Tsinswreng.CsCore;

[Doc($$"""
一個已註冊的工作區。

*身份是正規化目錄路徑*: 側欄分組、`/cwd`、新建工作區與刪除工作區都以
{{nameof(Path)}} 為鍵。註冊表只記「這個目錄是一個工作區」，不擁有目錄本身。
""")]
public class Workspace {
	[Doc($@"正規化後的絕對目錄路徑；無結尾分隔符。")]
	public str Path { get; set; } = "";

	[Doc(@"註冊時刻（Unix 毫秒）。")]
	public i64 RegisteredAt { get; set; }
}
