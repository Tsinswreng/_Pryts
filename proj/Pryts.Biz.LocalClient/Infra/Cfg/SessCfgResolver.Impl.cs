namespace Pryts.Biz.LocalClient.Infra.Cfg;

using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCfg.Json;

// 實現文件：只放 SessCfgResolver 的函數實現，聲明見 SessCfgResolver.cs。
public partial class SessCfgResolver {
	public partial SessCfgResolver(ICfgReader Global) {
		this.Global = Global;
	}

	public partial ICfgReader ForSess(str SessId, str? Cwd) {
		// 1: 沒有工作目錄（或無法正規化）就是全局兩層。
		if (str.IsNullOrWhiteSpace(Cwd)) {
			return Global;
		}
		if (!CwdPath.TryNormalize(Cwd, null, out var Full, out _)) {
			return Global;
		}

		// 2: 檢查工作目錄下的 `.pryts.jsonc` 是否存在與何時改過。
		var FilePath = Path.Combine(Full, AppCfg.WsCfgFileName);
		bool Exists;
		long Ticks;
		try {
			Exists = File.Exists(FilePath);
			Ticks = Exists ? File.GetLastWriteTimeUtc(FilePath).Ticks : 0;
		}
		catch (Exception Ex) when (Ex is not OperationCanceledException) {
			AppLog.Warn($"工作目錄配置 '{FilePath}' 無法讀取，忽略這一層：{Ex.Message}");
			return Global;
		}

		lock (Gate) {
			// 3: 快取命中（存在性與修改時間都沒變）直接回上次的結果。
			if (_Cache.TryGetValue(Full, out var Entry)
				&& Entry.Exists == Exists
				&& Entry.WriteTicks == Ticks) {
				return Entry.Reader ?? Global;
			}

			// 4: 重讀該目錄的覆蓋層；壞 JSON 只警告並按「沒有這一層」處理。
			ICfgReader? Layer = null;
			if (Exists) {
				try {
					var Raw = new JsonFileCfgReader(FilePath, "workspace");
					Layer = new FilteredCfgReader(Raw, WsCfgPolicy.IsAllowed);
				}
				catch (JsonException Ex) {
					AppLog.Warn($"工作目錄配置 '{FilePath}' 不是合法 JSON，忽略這一層：{Ex.Message}");
				}
				catch (Exception Ex) when (Ex is not OperationCanceledException) {
					AppLog.Warn($"工作目錄配置 '{FilePath}' 讀取失敗，忽略這一層：{Ex.Message}");
				}
			}

			// 5: 有覆蓋層就疊在全局兩層之前；沒有就只用全局。
			ICfgReader Result = Layer is null ? Global : new OverlayCfgReader(Layer, Global);
			_Cache[Full] = new CacheEntry {
				Exists = Exists,
				WriteTicks = Ticks,
				Reader = Layer is null ? null : Result,
			};
			return Result;
		}
	}
}
