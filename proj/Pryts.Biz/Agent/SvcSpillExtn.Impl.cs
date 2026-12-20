//實現: 聲明見 SvcSpillExtn.cs。
namespace Pryts.Biz.Agent;

using System.IO;

public static partial class SvcSpillExtn{
	public static partial bool IsValidSessId(str SessId){
		// `.` 與 `..` 本身不含分隔符, 但作為路徑段時分別指向當前與上一級目錄, 須一併排除;
		// `:` 在 Windows 上是磁碟代號的分隔, 也排除。
		return !str.IsNullOrWhiteSpace(SessId)
			&& SessId is not "." and not ".."
			&& SessId.IndexOfAny(['/', '\\', ':']) < 0;
	}

	public static partial bool TryMkSpillPath(
		SvcSpill Spill
		,str SessId
		,out str Path
		,out str? Err
	){
		// 1: id 是路徑片段, 先擋掉會越界的值; 錯誤文案給模型看, 用英文。
		if(!IsValidSessId(SessId)){
			Path = "";
			Err = "Session id is not valid for a spill path.";
			return false;
		}

		// 2: 根目錄不可用屬於部署問題(宿主沒註冊基目錄), 同樣以可讀原因擋下。
		var Root = Spill.SessionsRoot;
		if(str.IsNullOrWhiteSpace(Root)){
			Path = "";
			Err = "Application data directory is not available; cannot write the spill file.";
			return false;
		}

		// 3: 建目錄並規劃檔名。ULID 單調可排序故不互撞; 後綴固定 .txt, read 工具能直接讀回。
		var Dir = System.IO.Path.Combine(Root, SessId, "spill");
		Directory.CreateDirectory(Dir);
		Path = System.IO.Path.GetFullPath(
			System.IO.Path.Combine(Dir, $"{Pryts.Core.Session.SessEvMk.NewId()}.txt")
		);
		Err = null;
		return true;
	}
}
