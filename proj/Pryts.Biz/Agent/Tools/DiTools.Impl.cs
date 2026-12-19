namespace Pryts.Biz.Agent.Tools;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Biz.Agent;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 DiTools 的函數實現，聲明見 DiTools.cs。
public static partial class DiTools {
	public static partial IServiceCollection SetupTools(this IServiceCollection z) {
		// 1: 背景任務管理器是單例；bash 與三個 job 工具共用。
		z.AddSingleton<SvcJobs>();

		// 1.5: 輸出溢出落檔服務；四個會截斷輸出的工具共用。
		z.AddSingleton<SvcSpill>(Sp => new SvcSpill(Sp.GetService<Pryts.Core.Infra.I_GetBaseDir>()));

		// 2: 工具本身無狀態（除了注入的管理器），全部單例。
		z.AddSingleton<ITool>(Sp => new ReadFileTool { Spill = Sp.GetService<SvcSpill>() });
		z.AddSingleton<ITool, WriteFileTool>();
		z.AddSingleton<ITool, EditFileTool>();
		z.AddSingleton<ITool>(Sp => new GlobTool { Spill = Sp.GetService<SvcSpill>() });
		z.AddSingleton<ITool>(Sp => new GrepTool { Spill = Sp.GetService<SvcSpill>() });
		z.AddSingleton<ITool>(Sp => new BashTool(Sp.GetRequiredService<SvcJobs>()) {
			Spill = Sp.GetService<SvcSpill>(),
			Cfg = Sp.GetService<IAgentCfgSrc>(),
		});
		z.AddSingleton<ITool, JobListTool>();
		z.AddSingleton<ITool, JobOutputTool>();
		z.AddSingleton<ITool, JobKillTool>();

		// 2.5: 需要會話／提問接縫的工具。用工廠解析並容許 null：
		//      宿主沒註冊對應服務時，工具收到 null 後回「未就緒」的錯誤，而不是讓整個容器建不起來。
		z.AddSingleton<ITool>(_ => new SkillTool());
		z.AddSingleton<ITool>(Sp => new TodoWriteTool(Sp.GetService<ISessionStore>()));
		z.AddSingleton<ITool>(Sp => new AskUserTool(Sp.GetService<IUserAsk>()));
		z.AddSingleton<ITool>(Sp => new SubagentTool(
			Sp.GetService<ISessionStore>()
			// 用延遲代理: IAgentSvc 的建構子要工具註冊表, 直接解析會成循環依賴。
			,new LazyAgentSvc(Sp)
		) {
			Cfg = Sp.GetService<IAgentCfgSrc>(),
		});
		z.AddSingleton<ITool>(Sp => new ListSubagentModelsTool(
			Sp.GetService<ISessionStore>()
		) {
			// Cfg 同時是 IAgentCfgSrc 與（在本地客戶端實現裡）ISubagentModelPolicySrc；
			// 工具自行以 `Policy ?? Cfg as ISubagentModelPolicySrc` 取得策略來源。
			Cfg = Sp.GetService<IAgentCfgSrc>(),
		});
		z.AddSingleton<ITool>(Sp => new ListAgentsTool(Sp.GetService<ISessionStore>()));
		z.AddSingleton<ITool>(Sp => new InterruptAgentTool(
			new LazyAgentSvc(Sp)
			,Sp.GetService<ISessionStore>()
		));

		// 3: 註冊表也註冊成單例，並讓 IToolRegistry 指向同一個實例，
		//    避免解析兩次拿到兩份清單。
		z.AddSingleton<SvcToolRegistry>();
		z.AddSingleton<IToolRegistry>(Sp => Sp.GetRequiredService<SvcToolRegistry>());

		return z;
	}
}
