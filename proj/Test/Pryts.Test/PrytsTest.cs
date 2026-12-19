using Pryts.Test.Agent.Tools;
using Pryts.Test.Domains.Calculator;
using Pryts.Test.Agent.Llm;
using Pryts.Test.Ui;
using Pryts.Test.Ui.Chat;
using Pryts.Test.Agent.Web;
using Pryts.Test.Agent.Mcp;
using Pryts.Test.Agent.Skills;
using Pryts.Test.Client;
using Pryts.Test.Config;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Agent.Session;
using Pryts.Test.Agent.Acp;
using Pryts.Test.Server;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test;

[Doc($$"""
本程序集對外的入口：只產出測試樹，不執行測試。

執行入口在 `{{nameof(Program)}}`。
""")]
public static class PrytsTest{
	[Doc("""
	建出本程序集的整棵測試樹。

	#Rtn[測試樹的根節點；只建樹，不跑用例]
	""")]
	public static ITestNode MkTree(){
		var Tester = new PrytsTester();
		// 根節點名取程序集名，被上層收編時才不會與上層的根重名。
		Tester.TestNode = new TestNode{
			UniqName = "Pryts.Test",
		};
		// 先把各測試類掛完，再標記已初始化。
		Tester.Init();
		// 根節點由本方法手工建立，框架不會代為設置這個旗標。
		Tester.Inited = true;
		return Tester.TestNode;
	}
}

[Doc("""
本程序集的組裝器：只掛測試類，不寫用例。

一個被測類配一個測試類，用例寫在各自的測試類裏。
""")]
public class PrytsTester : Tester{
	[Doc("""
	把本程序集要跑的各測試類掛到根節點下。
	""")]
	public override void Init(){
		// AddTester 是 ITester 的擴展方法，故顯式用 this 作接收者。
		this.AddTester<TestCalculator>();
		this.AddTester<TestTools>();
		// 模型接入層的用例；測試類自己建假的 HTTP 處理器，不碰真網路。
		this.AddTester<TestLlmOpenAi>();
		this.AddTester<TestUi>();
		this.AddTester<TestVmChat>();
		this.AddTester<TestWebTools>();
		this.AddTester<TestMcpTools>();
		// 技能根目錄的向上搜尋與快取；整棵子樹不並行（環境變數是行程層級的）。
		this.AddTester<TestSkillRoots>();
		// 模型清單的解析(容錯為主)。
		this.AddTester<TestModelsCfg>();
		// 配置與架構：工作區註冊/移除、路徑正規化、安全鍵白名單、會話級配置解析、/cwd。
		this.AddTester<TestConfigArch>();
		this.AddTester<TestHeadless>();
		// Headless Runner 三入口(run/list/delete)的端到端用例：真存儲＋假引擎，
		// 覆蓋退出碼語義與等標題把手。
		this.AddTester<TestHeadlessRunner>();
		// 循環與會話引擎的用例；每個用例自建臨時目錄與假模型，不共用狀態。
		this.AddTester<TestAgentEngine>();
		// 串流可重試失敗的整步重試與配置查詢(上限/並行數)。
		this.AddTester<TestEngineRetry>();
		// 事件廣播收斂的端到端用例：工具經門面寫事件，Follow 訂閱端輪內即收到。
		this.AddTester<TestEvBroadcast>();
		// 標題生成的首輪/二輪/空標題/模型報錯/會話級模型。
		this.AddTester<TestTitleGen>();
		// 排隊訊息：本步工具後插入與整輪結束後插入兩種時機。
		this.AddTester<TestMsgQueue>();
		// 多供應商配置：供應商鍵解析、三級引用回退、兼容層護欄。
		this.AddTester<TestModelProviders>();
		// 會話改寫(截斷/刪輪)的存儲層與引擎層用例。
		this.AddTester<TestRewind>();
		// 存儲分鎖/批量追加/殘行改寫/重複建會話的並行與邊界用例。
		this.AddTester<TestSessionStoreParallel>();
		// ACP 協議端：編解碼、行讀取、事件投影與整條連線的端到端用例。
		this.AddTester<TestAcpCodec>();
		this.AddTester<TestAcpLineReader>();
		this.AddTester<TestAcpEvProjector>();
		this.AddTester<TestAcpToolKinds>();
		this.AddTester<TestAcpPermPolicy>();
		this.AddTester<TestAcpStopReason>();
		this.AddTester<TestAcpPromptContent>();
		this.AddTester<TestAcpServer>();
		// 對話事件投影器：去重、滾動窗口、最後用戶訊息定位(供重生成分叉)。
		this.AddTester<TestChatEvProjector>();
	}
}
