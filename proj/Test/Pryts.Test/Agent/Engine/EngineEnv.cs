namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Biz.Agent.Session;
using Pryts.Biz.Agent.Prompt;
using Pryts.Biz.Agent.Compact;
using Tsinswreng.CsCore;

[Doc($$"""
一個引擎用例的全部裝配：臨時目錄、存儲、提示組裝、壓縮器、循環與假模型。

*為何整個裝起來而不是逐個 new*: 這些服務的契約互相咬合（循環依賴 {{nameof(IPromptBuilder)}}、
存儲依賴 {{nameof(Pryts.Core.Infra.IAppPaths)}}），用例只該描述行為，不該重複裝配知識。
""")]
public class EngineEnv : IDisposable {
	[Doc("本次用例的臨時根目錄；會話目錄在它下面。")]
	public str BaseDir { get; set; } = "";

	[Doc("本次用例的工作目錄；說明檔與技能掃描以它為基準。")]
	public str Cwd { get; set; } = "";

	[Doc("指向臨時根目錄的儲存區實現。")]
	public TmpBaseDir BaseDirMgr { get; set; } = new();

	[Doc("可改的引擎配置。")]
	public FakeCfgSrc Cfg { get; set; } = new();

	[Doc("腳本化的模型。")]
	public FakeLlm Llm { get; set; } = new();

	[Doc("假工具註冊表；用例往裡放自己需要的工具。")]
	public FakeTools Tools { get; set; } = new();

	[Doc("會話存儲（真的寫檔案，測的就是它）。")]
	public SvcSessionStore Store { get; set; } = null!;

	[Doc("提示組裝器。")]
	public SvcPromptBuilder PromptBuilder { get; set; } = null!;

	[Doc("壓縮器。")]
	public SvcCompactor Compactor { get; set; } = null!;

	[Doc("被測的循環。")]
	public SvcAgent Agent { get; set; } = null!;

	[Doc("記錄型接收端；用例可另建一個，這裡的供一般斷言用。")]
	public RecordingSink Sink { get; set; } = new();

	public void Dispose() {
		EngineTestKit.TryDelete(BaseDir);
	}
}
