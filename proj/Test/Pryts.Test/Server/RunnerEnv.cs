using Pryts.Biz.Agent.Session;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Headless;
using Pryts.Test.Agent.Acp.Fakes;
using Tsinswreng.CsCore;

namespace Pryts.Test.Server;

// 測試環境: 臨時目錄當應用儲存區, 真存儲＋假引擎。
// 假引擎經 OnPrompt 腳本回停止原因(不用繼承覆寫, 那是 FakeAgentSvc 的擴展點);
// 標題把手經 TitleWork 注入, 驗證 Runner「等不等」的行爲。
internal sealed class RunnerEnv : IDisposable{

	public str BaseDir {get;}
	public ISessionStore Store {get;}
	public FakeHeadlessAgent Agent {get;}
	public HeadlessOutput Output {get;}

	RunnerEnv(str BaseDir, ISessionStore Store, FakeHeadlessAgent Agent){
		this.BaseDir = BaseDir;
		this.Store = Store;
		this.Agent = Agent;
		Output = new HeadlessOutput{
			Out = new StringWriter(),
			Err = new StringWriter(),
		};
	}

	// 建臨時環境: 目錄在 Dispose 刪除; 存儲用它當基準目錄。
	// 存儲是真的——run/delete/list 三入口都要動持久層, 假存儲測不到退出碼語義。
	public static RunnerEnv Mk(){
		var Dir = System.IO.Path.Combine(
			System.IO.Path.GetTempPath(), "pryts-test-headless-" + Guid.NewGuid().ToString("N"));
		System.IO.Directory.CreateDirectory(Dir);
		var Store = new SvcSessionStore(new StaticBaseDir(Dir));
		return new RunnerEnv(Dir, Store, new FakeHeadlessAgent());
	}

	public void Dispose(){
		try{
			System.IO.Directory.Delete(BaseDir, recursive: true);
		}
		catch(Exception){
			// 臨時目錄清不掉不影響測試結論。
		}
	}
}

/// 固定基準目錄的 IAppPaths 替身。
internal sealed class StaticBaseDir(str Dir) : Pryts.Core.Infra.IAppPaths{
	public str GetBaseDir(){
		return Dir;
	}
	public str GetDataDir(){
		return Path.Combine(Dir, Pryts.Core.Infra.IAppPathsExtn.DataDirName);
	}
}

/// 引擎假件: 薄封裝 FakeAgentSvc。
/// OnPrompt 按腳本彈停止原因(空了回 end_turn); 標題把手可注入以驗證等待行爲;
/// 建會話走真存儲, list/delete 才有東西可看。
internal sealed class FakeHeadlessAgent : FakeAgentSvc, IAgentSvc, ISessQuerySvc{

	/// 腳本: 每次 Prompt 彈一個停止原因; 空了回 end_turn。
	public Queue<str> StopScript {get;} = [];

	/// 標題工作把手; null 表示本實現不產生標題工作(契約語義: 跳過等待)。
	public Task? TitleWork {get;set;}

	public FakeHeadlessAgent(){
		OnPrompt = (Req, Sink, Ct) => Task.FromResult(
			StopScript.Count > 0 ? StopScript.Dequeue() : "end_turn");
	}

	// 顯式接口實現: 不依賴「派生類 public 成員會否被接口映射採用」的細節規則。
	// `LastTitleWork` 是拆分後的 ISessQuerySvc 成員（IAgentSvc 繼承它），
	// 故顯式實現要寫在宣告該成員的接口上。
	Task? ISessQuerySvc.LastTitleWork => TitleWork;
}
