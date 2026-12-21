//Impl: 聲明見 AppCfg.cs。
namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Core.Infra;
using Pryts.Client.Infra;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;

using System.Text.Json;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCfg.Jsonr;
using Tsinswreng.CsJsonr;

public partial class AppCfg{

	public partial void Setup(IAppPaths AppPaths, str? RoCfgPath = null){
		// 門面的名字: 事件負載與日誌裡用它標識「這一層」
		Name = "app";
		// 配置是用戶資料，放資料目錄；目錄不存在時先建好，免得第一次存檔失敗。
		var Dir = AppPaths.GetDataDir();
		Directory.CreateDirectory(Dir);

		// 1: 出廠那份。路徑由 --cfg 指定；沒指定就用資料目錄下的默認檔名。
		//    顯式指定的檔案不存在視為部署錯誤：路徑打錯不該靜默變成空配置。
		var Explicit = !str.IsNullOrWhiteSpace(RoCfgPath);
		var RoPath = Explicit
			? Path.GetFullPath(RoCfgPath!)
			: Path.Combine(Dir, RoCfgFileName);
		if(Explicit && !File.Exists(RoPath)){
			throw new FileNotFoundException($"找不到只讀配置檔：{RoPath}", RoPath);
		}
		var Ro = OpenReader(RoPath);
		RoCfg = Ro;
		RoCfgPath = Ro.Path;

		// 2: 日常那份。位置由出廠配置的引導鍵決定, 所以必須先讀過出廠那份。
		//    相對路徑以用戶資料目錄為基準；絕對路徑照用。
		var RwRaw = Ro.Get(KeysAppCfg.RwCfgPath);
		if(str.IsNullOrWhiteSpace(RwRaw)){
			throw new InvalidOperationException(
				$"只讀配置 '{RoCfgPath}' 把 {nameof(KeysAppCfg.RwCfgPath)} 解析成空路徑。");
		}
		var RwPath = Path.IsPathRooted(RwRaw) ? Path.GetFullPath(RwRaw) : Path.Combine(Dir, RwRaw);
		var Rw = OpenAccessor(RwPath);
		RwCfg = Rw;
		RwCfgPath = Rw.Path;

		// 3: 疊起來: 只讀在前、日常在後, 寫入只落日常那份。
		//    同一個鍵兩邊都有時只讀那份贏。
		this.SetRoRw([Ro], Rw);
	}

	public static partial str? ParseRoCfgPath(IList<str> Args){
		for(var I = 0; I < Args.Count; I++){
			var Arg = Args[I];
			if(Arg == "--cfg"){
				if(I + 1 >= Args.Count){
					throw new ArgumentException("--cfg 後面需要一個配置檔路徑。");
				}
				return Args[I + 1];
			}
			if(Arg.StartsWith("--cfg=", StringComparison.Ordinal)){
				var Value = Arg["--cfg=".Length..];
				if(str.IsNullOrWhiteSpace(Value)){
					throw new ArgumentException("--cfg 後面需要一個配置檔路徑。");
				}
				return Value;
			}
		}
		return null;
	}

	private static partial JsonrFileCfgReader OpenReader(str Path){
		try{
			return new JsonrFileCfgReader(Path, RoSrcName);
		}
		catch(JsonrException Ex){
			// jsonr 的語法錯誤帶行列號; 包上檔名讓手寫配置的人找得到出錯處。
			throw new InvalidOperationException($"{Path} 第 {Ex.Line} 行第 {Ex.Col} 列：{Ex.Message}", Ex);
		}
		catch(JsonException Ex){
			throw new InvalidOperationException($"{Path}：{Ex.Message}", Ex);
		}
	}

	[Doc("工作目錄層在源列表裡的技術標識; 設定頁據此顯示「這一項由工作目錄提供」。")]
	const str WsSrcName = "workspace";

	public partial void SetWorkspaceDir(str WsDir){
		// 1: 先摘舊層。不論新路徑成敗, 舊會話的覆蓋都不能帶進新會話。
		DetachWorkspace();

		// 2: 空路徑=明確只要全局兩層; 檔案不存在=這個工作目錄沒有覆蓋, 都不算錯。
		if(str.IsNullOrWhiteSpace(WsDir)){
			return;
		}
		var Path = System.IO.Path.Combine(WsDir, WsCfgFileName);
		if(!File.Exists(Path)){
			return;
		}

		// 3: 壞 jsonr 按「沒有這一層」處理並記警告: 打不開會話比少幾個覆蓋嚴重。
		JsonrFileCfgReader Ws;
		try{
			Ws = new JsonrFileCfgReader(Path, WsSrcName);
		}
		catch(JsonrException Ex){
			AppLog.Warn($"工作目錄配置 '{Path}' 第 {Ex.Line} 行第 {Ex.Col} 列不是合法 jsonr, 忽略這一層：{Ex.Message}");
			return;
		}
		catch(JsonException Ex){
			AppLog.Warn($"工作目錄配置 '{Path}' 不是合法 JSON, 忽略這一層：{Ex.Message}");
			return;
		}

		// 4: 掛到最前(優先級最高)。事件轉發由 AddSrc 自己接, 這裡不用管。
		//    經 WsCfgPolicy 白名單過濾：安全鍵（權限模式／命令閘門／供應商金鑰等）
		//    不可由工作目錄檔案覆蓋（審查安-1）。此舊入口已無正式呼叫者,
		//    正式路徑走 SessCfgResolver（按會話解析, 不污染全局）。
		ICfgReader Filtered = new FilteredCfgReader(Ws, WsCfgPolicy.IsAllowed);
		AddSrc(Filtered);
		WsCfg = Filtered;
		WsCfgPath = Ws.Path;
	}

	[Doc("摘掉當前工作目錄層; 沒掛過就是空操作。")]
	void DetachWorkspace(){
		if(WsCfg is null){
			return;
		}
		RemoveSrc(WsCfg);
		WsCfg = null;
		WsCfgPath = "";
	}

	private static partial JsonrFileCfgAccessor OpenAccessor(str Path){
		try{
			return new JsonrFileCfgAccessor(Path, RwSrcName);
		}
		catch(JsonrException Ex){
			throw new InvalidOperationException($"{Path} 第 {Ex.Line} 行第 {Ex.Col} 列：{Ex.Message}", Ex);
		}
		catch(JsonException Ex){
			throw new InvalidOperationException($"{Path}：{Ex.Message}", Ex);
		}
	}
}
