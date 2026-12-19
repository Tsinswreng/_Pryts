namespace Pryts.Test.Client;

using Tsinswreng.CsTreeTest;

[Doc("""
模型清單(`KeysAppCfg.Models`)的解析用例。

*容錯是重點*: 清單是使用者手寫的 JSON; 壞掉時只該「列不出模型」, 不該讓應用起不來。
""")]
public partial class TestModelsCfg : Tester{
	public override void Init(){
		// 設定頁測試會改全域 AppCfg.Inst；整個測試類不可並行，免得互相污染。
		TestNode.NonParallelizable = true;
		this.AddTestCase(nameof(Models_Empty_NoEntries), Models_Empty_NoEntries!);
		this.AddTestCase(nameof(Models_ParsesEntries), Models_ParsesEntries!);
		this.AddTestCase(nameof(Models_BrokenJson_Empty), Models_BrokenJson_Empty!);
		this.AddTestCase(nameof(Models_MissingId_Skipped), Models_MissingId_Skipped!);
		this.AddTestCase(nameof(Models_NotArray_Empty), Models_NotArray_Empty!);
		RegisterSettings();
	}

	[Doc("空字串與 `[]` 都表示未配置。")]
	public partial Task<nil> Models_Empty_NoEntries(obj? O);

	[Doc("正常清單要解析出 id 與顯示名稱。")]
	public partial Task<nil> Models_ParsesEntries(obj? O);

	[Doc("壞 JSON 回空清單, 不拋例外。")]
	public partial Task<nil> Models_BrokenJson_Empty(obj? O);

	[Doc("缺 id 的項目要跳過; 非物件項目也要跳過。")]
	public partial Task<nil> Models_MissingId_Skipped(obj? O);

	[Doc("根不是陣列時回空清單。")]
	public partial Task<nil> Models_NotArray_Empty(obj? O);
}
