//Impl: 聲明見 TestMcpCfgSrc.cs。
namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsCfg;
using Tsinswreng.CsTreeTest;

public partial class TestMcpTools{
	public partial void RegisterMcpCfgSrc(){
		this.AddTestCase(nameof(CfgSrc_EmptyArray_NoServers), CfgSrc_EmptyArray_NoServers!);
		this.AddTestCase(nameof(CfgSrc_ParsesServers), CfgSrc_ParsesServers!);
		this.AddTestCase(nameof(CfgSrc_BrokenJson_EmptyWithWarning), CfgSrc_BrokenJson_EmptyWithWarning!);
		this.AddTestCase(nameof(CfgSrc_MissingFields_Tolerated), CfgSrc_MissingFields_Tolerated!);
		this.AddTestCase(nameof(CfgSrc_NotArray_EmptyWithWarning), CfgSrc_NotArray_EmptyWithWarning!);
		this.AddTestCase(nameof(CfgSrc_ReReadsAndClearsWarnings), CfgSrc_ReReadsAndClearsWarnings!);
	}

	public partial async Task<nil> CfgSrc_EmptyArray_NoServers(obj? O){
		var T = Assert.IsTrue;
		var Src = MkSrc("[]");

		var Servers = Src.Servers;

		T(Servers.Count == 0, $"空陣列應回空清單，實際 {Servers.Count} 項");
		T(Src.Warnings.Count == 0, $"空陣列不該有警告，實際 {Src.Warnings.Count} 條");
		return NIL;
	}

	public partial async Task<nil> CfgSrc_ParsesServers(obj? O){
		var T = Assert.IsTrue;
		var Src = MkSrc("""
			[{
			  "name": "fs",
			  "command": "npx",
			  "args": ["-y", "@mcp/fs", "."],
			  "cwd": "/tmp",
			  "env": {"K": "V", "N": "1"}
			}]
			""");

		var Servers = Src.Servers;

		T(Servers.Count == 1, $"應解析出一台伺服器，實際 {Servers.Count}");
		T(Servers[0].Name == "fs", $"name 錯：{Servers[0].Name}");
		T(Servers[0].Command == "npx", $"command 錯：{Servers[0].Command}");
		T(Servers[0].Args.Count == 3, $"args 應有三項，實際 {Servers[0].Args.Count}");
		T(Servers[0].Args[1] == "@mcp/fs", $"args 內容錯：{Servers[0].Args[1]}");
		T(Servers[0].Cwd == "/tmp", $"cwd 錯：{Servers[0].Cwd}");
		T(Servers[0].Env["K"] == "V", "env 錯");
		return NIL;
	}

	public partial async Task<nil> CfgSrc_BrokenJson_EmptyWithWarning(obj? O){
		var T = Assert.IsTrue;
		var Src = MkSrcScalar("[{");

		var Servers = Src.Servers;

		T(Servers.Count == 0, "壞 JSON 應回空清單");
		T(Src.Warnings.Count == 1, $"壞 JSON 應記一條警告，實際 {Src.Warnings.Count} 條");
		return NIL;
	}

	public partial async Task<nil> CfgSrc_MissingFields_Tolerated(obj? O){
		var T = Assert.IsTrue;
		var Src = MkSrc("""[{"name":"only-name"},{"command":"only-command"},42]""");

		var Servers = Src.Servers;

		T(Servers.Count == 2, $"非物件項目應被跳過，實際 {Servers.Count} 項");
		T(Servers[0].Name == "only-name" && Servers[0].Command == "", "缺 command 時應為空串");
		T(Servers[1].Name == "" && Servers[1].Command == "only-command", "缺 name 時應為空串");
		T(Servers[0].Args.Count == 0 && Servers[0].Env.Count == 0, "缺 args／env 時應為空");
		T(Servers[0].Cwd is null, "缺 cwd 時應為 null");
		T(Src.Warnings.Count == 1, $"跳過非物件項目應記警告，實際 {Src.Warnings.Count} 條");
		return NIL;
	}

	public partial async Task<nil> CfgSrc_NotArray_EmptyWithWarning(obj? O){
		var T = Assert.IsTrue;
		var Src = MkSrc("""{"name":"x"}""");

		var Servers = Src.Servers;

		T(Servers.Count == 0, "根不是陣列時應回空清單");
		T(Src.Warnings.Count == 1, $"根不是陣列應記警告，實際 {Src.Warnings.Count} 條");
		return NIL;
	}

	public partial async Task<nil> CfgSrc_ReReadsAndClearsWarnings(obj? O){
		var T = Assert.IsTrue;
		var Reader = new DictCfgReader();
		// 壞 JSON: 字符串種子(值模型裏不是清單)→ 配置源記警告後回空。
		Reader.Dict[nameof(KeysAppCfg.McpServers)] = "[{";
		var Src = new SvcMcpCfgSrc(Reader);

		_ = Src.Servers;
		T(Src.Warnings.Count == 1, "第一次應有警告");

		Reader.Dict[nameof(KeysAppCfg.McpServers)] = Client.SettingsTestKit.JsonToList("""[{"name":"a","command":"b"}]""");
		var Servers = Src.Servers;

		T(Servers.Count == 1, "改配置後應重讀出新清單");
		T(Src.Warnings.Count == 0, $"重讀成功後不該殘留舊警告，實際 {Src.Warnings.Count} 條");
		return NIL;
	}

	private static SvcMcpCfgSrc MkSrcScalar(str Raw){
		var Reader = new DictCfgReader();
		Reader.Dict[nameof(KeysAppCfg.McpServers)] = Raw;
		return new SvcMcpCfgSrc(Reader);
	}

	private static partial SvcMcpCfgSrc MkSrc(str Json){
		var Reader = new DictCfgReader();
		// McpServers 是 KeyNode<obj?>: 種子 JSON 先轉值模型清單再落鍵(壞 JSON 保留字符串觸發警告路徑)。
		try{
			Reader.Dict[nameof(KeysAppCfg.McpServers)] = Client.SettingsTestKit.JsonToList(Json) ?? (obj?)Json;
		}catch(System.Text.Json.JsonException){
			Reader.Dict[nameof(KeysAppCfg.McpServers)] = Json;
		}
		return new SvcMcpCfgSrc(Reader);
	}
}
