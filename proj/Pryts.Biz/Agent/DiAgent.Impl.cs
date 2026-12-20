namespace Pryts.Biz.Agent;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Biz.Agent.Compact;
using Pryts.Biz.Agent.Prompt;
using Pryts.Biz.Agent.Session;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Session;

public static partial class DiAgent{

	public static partial IServiceCollection SetupAgent(this IServiceCollection z, IAgentCfgSrc Cfg){
		// 1: 工具集與背景任務管理器; 引擎要與 job_* 工具共用同一批單例。
		z.SetupTools();

		// 2: 會話存儲。檔案落在用戶資料目錄（Data）之下, 由 IAppPaths 決定根目錄。
		z.AddSingleton<ISessionStore, SvcSessionStore>();

		// 3: 提示詞與壓縮。
		z.AddSingleton<IPromptBuilder, SvcPromptBuilder>();
		z.AddSingleton<ICompactor, SvcCompactor>();

		// 4: 權限門面與配置來源。
		z.AddSingleton(Cfg);
		z.AddSingleton<ISvcPerm, SvcPerm>();

		// 5: 循環本體。模型能力來源是可選依賴（審查需-1）:
		//    宿主（如 DiLocalClient）註冊了 IModelCapSrc 就注入——引擎按它過濾工具、拒圖片;
		//    沒註冊（精簡裝配／測試）時拿到 null, 行爲與舊版一致（不過濾）。
		//    為何在工廠裏 TryGet 而不是構造注入: SvcAgent 的參數是可選的,
		//    直接注冊型別會讓「沒註冊來源」的裝配在解析時拋錯。
		z.AddSingleton<IAgentSvc>(Sp => new SvcAgent(
			Sp.GetRequiredService<ISessionStore>(),
			Sp.GetRequiredService<IPromptBuilder>(),
			Sp.GetRequiredService<ICompactor>(),
			Sp.GetRequiredService<Pryts.Core.Llm.ILLM>(),
			Sp.GetRequiredService<Pryts.Core.Tools.IToolRegistry>(),
			Sp.GetRequiredService<ISvcPerm>(),
			Sp.GetRequiredService<IAgentCfgSrc>(),
			Sp.GetService<IModelCapSrc>()
		));
		return z;
	}
}
