//Impl: 聲明見 SvcMcpCfgSrc.cs。
namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Biz.Agent.Mcp;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Tsinswreng.CsCfg;

public partial class SvcMcpCfgSrc{
	public partial SvcMcpCfgSrc(ICfgReader Cfg){
		this.Cfg = Cfg;
	}

	public partial IList<McpServerCfg> Servers{
		get{
			var Result = new List<McpServerCfg>();
			lock(Warnings){
				Warnings.Clear();
			}

			// 1: 空值等於「不掛任何 MCP 伺服器」, 不是錯誤。
			//    McpServers 是 KeyNode<obj?>: 讀者回 IList<obj?>(每項 IDictionary), 不再經 JSON 字符串。
			//    配了值但形狀不是清單(如手寫成字符串/物件)屬配置錯: 記警告後按空清單繼續, 不讓應用起不來。
			Cfg.TryGet(KeysAppCfg.McpServers, out var Raw, out _);
			if(Raw is null){
				return Result;
			}
			if(Raw is not IList<obj?> List){
				Warn(
					$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.McpServers)}` must be a JSON array in the config file, "
					+ $"but the value is {Raw.GetType().Name}; no MCP servers loaded."
				);
				return Result;
			}

			foreach(var Item in List){
				// 2: 非物件的項目跳過並警告; 不要讓一個手滑的逗號毀掉整份清單。
				if(Item is not IDictionary<str, obj?> Fields){
					Warn($"MCP server entry is not an object (got {Item?.GetType().Name ?? "null"}); skipped.");
					continue;
				}

				var Server = new McpServerCfg{
					Name = FieldStr(Fields, "name") ?? "",
					Command = FieldStr(Fields, "command") ?? "",
					Cwd = FieldStr(Fields, "cwd"),
				};

				// 3: 可選欄位型別不對時當沒給, 由宿主在載入時統一跳過缺 name／command 的項目。
				if(Field(Fields, "args") is IList<obj?> Args){
					foreach(var Arg in Args){
						if(Arg is str S){
							Server.Args.Add(S);
						}
					}
				}
				if(Field(Fields, "env") is IDictionary<str, obj?> Env){
					foreach(var (K, V) in Env){
						if(V is str Vs){
							Server.Env[K] = Vs;
						}
					}
				}

				Result.Add(Server);
			}
			return Result;
		}
	}

	private partial void Warn(str Message){
		lock(Warnings){
			Warnings.Add(Message);
		}
		AppLog.Warn(Message);
	}

	[Doc("對象版取成員: 鍵名大小寫不敏感, 型別不對回 null(呼叫方自行給默認)。")]
	static obj? Field(IDictionary<str, obj?> Fields, str Name){
		foreach(var (K, V) in Fields){
			if(str.Equals(K, Name, StringComparison.OrdinalIgnoreCase)){
				return V;
			}
		}
		return null;
	}

	[Doc("對象版取字串成員; 缺席或不是字串回 null。")]
	static str? FieldStr(IDictionary<str, obj?> Fields, str Name){
		return Field(Fields, Name) as str;
	}
}
