//Impl: 聲明見 SvcLlmOpenAi.cs。
namespace Pryts.Client.Net.Agent;

using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;

public partial class SvcLlmOpenAi{
	public partial SvcLlmOpenAi(ICfgReader Cfg){
		this.Cfg = Cfg;
		// 逾時只由 Stream 的空閒超時(OptLlmOpenAi.IdleTimeout)管。
		// HttpClient 的預設 100 秒在串流下只約束「響應頭」, 留著會讓
		// 「長回覆」與「真的卡住」兩種情形混在一起; 故明確關掉, 讓逾時只有一個出處。
		Http = new HttpClient{ Timeout = Timeout.InfiniteTimeSpan };
	}

	public partial SvcLlmOpenAi(ICfgReader Cfg, HttpMessageHandler Handler){
		this.Cfg = Cfg;
		Http = new HttpClient(Handler){ Timeout = Timeout.InfiniteTimeSpan };
	}

	public partial async IAsyncEnumerable<LlmChunk> Stream(LlmReq Req, [EnumeratorCancellation] CT Ct){
		// 1: 先校驗配置。缺金鑰是部署錯誤, 立刻以不可重試的 Error 結束, 不必打一次注定 401 的請求。
		var Cfg = ResolveCfg(Req);
		if(str.IsNullOrWhiteSpace(Cfg.ApiBaseUrl)){
			yield return MkCfgErrChunk(nameof(KeysAppCfg.ApiBaseUrl));
			yield break;
		}
		if(str.IsNullOrWhiteSpace(Cfg.ApiKey)){
			yield return MkCfgErrChunk(nameof(KeysAppCfg.ApiKey));
			yield break;
		}
		if(str.IsNullOrWhiteSpace(Cfg.Model)){
			yield return MkCfgErrChunk(nameof(KeysAppCfg.Model));
			yield break;
		}

		// 2: 嘗試循環。每輪拿到 Done(成功)或 Error(失敗);
		//    只有「這一輪還沒吐過任何片段」時失敗才值得重試。
		var Attempt = 0;
		while(true){
			var Emitted = false;
			LlmChunk? Err = null;
			LlmChunk? Done = null;

			var En = StreamOnce(Req, Cfg, Ct).GetAsyncEnumerator(Ct);
			try{
				while(true){
					bool Moved;
					try{
						Moved = await En.MoveNextAsync().ConfigureAwait(false);
					}
					// 呼叫方取消: 原樣往上拋, 與退避等待的取消同一語義。
					catch(OperationCanceledException) when(Ct.IsCancellationRequested){
						throw;
					}
					// 空閒超時同樣表現為 OperationCanceledException, 但外層 CT 沒取消, 故落在這裡。
					catch(OperationCanceledException Ex){
						// 逾時留痕: 使用者看到的「卡了一分鐘後報錯」就是它; Info 級(可重試, 非故障)。
						AppLog.Info(
							$"LLM stream idle-timeout after {Opt.IdleTimeout}. Model: {Cfg.Model}."
						);
						Err = new LlmCallErr(
							ELlmErrKind.Timeout, true
							, $"no stream event within {Opt.IdleTimeout}", null, Ex
						).ToChunk();
						break;
					}
					// 本層已分類過的失敗(HTTP 狀態、內容拒絕、協議、工具聲明)。
					catch(LlmCallErr Ex){
						// 協議類失敗 Warn: 供應商改了串流形狀或網關行爲異常, 需要人看;
						// 其餘(HTTP/內容拒絕)屬正常業務失敗, 走最終一條 Info 即可, 這裡不重複記。
						if(Ex.Kind is ELlmErrKind.Protocol or ELlmErrKind.Config){
							AppLog.Warn(
								$"LLM protocol/config error. Model: {Cfg.Model}. "
								+ $"Kind: {Ex.Kind}. Reason: {Ex.Message}"
							);
						}
						Err = Ex.ToChunk();
						break;
					}
					// 底層網路: 連線失敗、DNS、TLS、串流中途讀不到。
					catch(Exception Ex) when(Ex is HttpRequestException or IOException){
						Err = new LlmCallErr(ELlmErrKind.Network, true, Ex.Message, null, Ex).ToChunk();
						break;
					}

					if(!Moved){
						break;
					}
					var Chunk = En.Current;
					if(Chunk.Kind == ELlmChunk.Error){
						Err = Chunk;
						break;
					}
					if(Chunk.Kind == ELlmChunk.Done){
						Done = Chunk;
						break;
					}
					Emitted = true;
					yield return Chunk;
				}
			}
			finally{
				await En.DisposeAsync().ConfigureAwait(false);
			}

			// 3: 正常結束。
			if(Done is not null){
				yield return Done;
				yield break;
			}

			// 4: 既沒有 Done 也沒有 Error 就斷了: 這是協議失敗, 不可重試(重試只為網路類故障)。
			Err ??= new LlmCallErr(
				ELlmErrKind.Protocol, false, "stream ended without a terminal chunk"
			).ToChunk();

			// 5: 重試前的可見性: 「回覆慢了兩拍」多半是這裡退避了幾次,
			//    不留痕就只剩玄學排查。Warn 一條帶嘗試序號、上限與失敗原因。
			if(Err.Retryable == true && !Emitted && Attempt < Opt.MaxRetries){
				Attempt++;
				AppLog.Warn(
					$"LLM stream failed (attempt {Attempt}/{Opt.MaxRetries} will follow). "
					+ $"Model: {Cfg.Model}. Reason: {Err.ErrMsg}"
				);
				await DelayBackoff(Attempt, Opt, Ct).ConfigureAwait(false);
				continue;
			}
			// 6: 不再重試的失敗是最後一次——同樣留痕, 但級別取 Info:
			//    這是「供應商說不」而不是「接入層在掙扎」, 排查時兩類要能分開。
			AppLog.Info(
				$"LLM stream ended with error. Model: {Cfg.Model}. "
				+ $"Retryable: {Err.Retryable}. Reason: {Err.ErrMsg}"
			);
			yield return Err;
			yield break;
		}
	}

	public partial void Dispose(){
		Http.Dispose();
	}

	private partial LlmOpenAiCfg ResolveCfg(LlmReq Req){
		// 1: 解析輸入快照: 供應商配置、默認供應商與兼容層的舊全局鍵一次讀齊。
		var Ctx = ModelCatalog.Load(Cfg);
		// 1.5: apiKeyEnv 引用解析：環境變數優先，其次本地憑證儲存（Data/credentials.json）。
		//      設定頁從不明文讀回秘密；執行期只在這裡按引用取用，舊 apiKey 兼容不變。
		Ctx.CredentialResolver = Ref => {
			var Env = Environment.GetEnvironmentVariable(Ref);
			if (!str.IsNullOrWhiteSpace(Env)) {
				return Env;
			}
			try {
				return Di.SvcProvider.GetService<ICredentialStore>()?.Get(Ref);
			} catch (Exception) {
				return null;
			}
		};
		// 2: 模型引用。請求自己指定了就用請求的(會話級切換),
		//    否則回全局 Model 鍵的預設模型; 兩者皆空時引用爲空, 走兼容層透傳不了,
		//    後面的配置校驗會把它擋下來。
		var ModelRef = str.IsNullOrWhiteSpace(Req.Model)
			? Cfg.Get(KeysAppCfg.Model)
			: Req.Model;

		// 3: 三級解析: 顯式「供應商/模型id」→跨供應商查找→默認供應商透傳。
		//    落空(整個應用沒配任何供應商)回 null, 交給舊全局鍵兜底——
		//    這相容「只有 ApiBaseUrl/ApiKey 沒有 Providers」的最小配置。
		var Resolved = ModelCatalog.Resolve(Ctx, ModelRef);
		if(Resolved is not null){
			return new LlmOpenAiCfg{
				ApiBaseUrl = Resolved.BaseUrl,
				ApiKey = Resolved.ApiKey,
				Model = Resolved.Id,
				// 思考欄位回寫按條目能力; 透傳合成的條目未聲明時爲 false——
				// 欠聲明按「不支援」處理(低報的代價不對稱, 見 ModelEntry 的說明)。
				SupportsThinking = Resolved.Entry.SupportsThinking,
			};
		}

		// 4: 兼容兜底: 解析落空時退回舊全局三鍵(單供應商時代的路徑)。
		//    基地址結尾的斜線去掉, 否則拼出來會是 `//chat/completions`。
		return new LlmOpenAiCfg{
			ApiBaseUrl = Ctx.FallbackBaseUrl.TrimEnd('/'),
			ApiKey = Ctx.FallbackApiKey,
			Model = ModelRef,
			// 舊三鍵沒有能力聲明; 模型名命中不了清單, 保守關閉思考回寫,
			// 避免對嚴格端發送私有欄位。
			SupportsThinking = false,
		};
	}

	private partial async IAsyncEnumerable<LlmChunk> StreamOnce(
		LlmReq Req
		,LlmOpenAiCfg Cfg
		,[EnumeratorCancellation] CT Ct
	){
		// 1: 組請求體。工具聲明壞掉時會在這裡拋出, 由 Stream 的分類邏輯處理。
		var Body = LlmOpenAiWire.MkReqBody(Req, Cfg.Model, Cfg.SupportsThinking);
		using var HttpReq = MkHttpReq(Body, Cfg);

		// 2: 空閒超時用一個與 CT 連動的源: 每次讀取前重設, 任何一次卡住都會取消。
		using var IdleCts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		IdleCts.CancelAfter(Opt.IdleTimeout);

		// 3: 只要響應頭, 內容邊到邊讀; 整包讀完再解析就失去串流意義。
		using var Resp = await Http
			.SendAsync(HttpReq, HttpCompletionOption.ResponseHeadersRead, IdleCts.Token)
			.ConfigureAwait(false);

		// 4: 非 200 一律讀出響應體再分類; 錯誤訊息多半在體裡。
		if(!Resp.IsSuccessStatusCode){
			var ErrBody = await ReadBodyAsync(Resp.Content, IdleCts.Token).ConfigureAwait(false);
			throw MkHttpErr((i32)Resp.StatusCode, ErrBody);
		}

		// 5: 逐個 SSE 事件解析。UTF-8 是最常見的編碼; 不偵測 BOM, 協議本身不允許開頭的 BOM 干擾事件邊界。
		await using var Stream = await Resp.Content
			.ReadAsStreamAsync(IdleCts.Token)
			.ConfigureAwait(false);
		using var Reader = new StreamReader(Stream, Encoding.UTF8, false, 4096, leaveOpen: false);

		LlmChunk? Done = null;
		while(true){
			IdleCts.CancelAfter(Opt.IdleTimeout);
			var Ev = await LlmSseReader.ReadAsync(Reader, IdleCts.Token).ConfigureAwait(false);
			if(Ev is null){
				break;
			}
			// `[DONE]` 是串流結束標記, 不是 JSON。
			if(Ev.Data == "[DONE]"){
				break;
			}
			// 一個事件可能同時帶增量與結束原因; 結束原因先記下, 等串流真的結束再發。
			foreach(var Chunk in LlmOpenAiWire.ParseSseData(Ev.Data)){
				if(Chunk.Kind == ELlmChunk.Done){
					Done = Chunk;
					continue;
				}
				yield return Chunk;
			}
		}

		// 6: 串流結束。供應商沒給 finish_reason 時 StopReason 為 null, 由引擎決定映射成甚麼。
		yield return Done ?? new LlmChunk{ Kind = ELlmChunk.Done };
	}

	private partial HttpRequestMessage MkHttpReq(str Body, LlmOpenAiCfg Cfg){
		var HttpReq = new HttpRequestMessage(HttpMethod.Post, Cfg.ApiBaseUrl + ChatCompletionsPath);
		HttpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Cfg.ApiKey);
		HttpReq.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
		HttpReq.Content = new StringContent(Body, Encoding.UTF8, "application/json");
		return HttpReq;
	}

	private static partial async Task<str> ReadBodyAsync(HttpContent Content, CT Ct){
		try{
			return await Content.ReadAsStringAsync(Ct).ConfigureAwait(false);
		} catch(Exception Ex) when(Ex is not OperationCanceledException){
			// 讀響應體失敗不該蓋掉原本的 HTTP 錯誤: 回空串, 讓錯誤訊息只剩狀態碼。
			return "";
		}
	}

	private static partial LlmCallErr MkHttpErr(i32 Status, str Body){
		LlmOpenAiWire.ParseErrBody(Body, out var Msg, out var Refused);
		if(Refused){
			return new LlmCallErr(
				ELlmErrKind.ContentRefused, false
				, $"HTTP {Status} (content refused): {Msg}", Status
			);
		}
		// 可重試: 逾時(408)、衝突(409)、限流(429)、服務端故障(5xx)。
		// 其餘 4xx 是請求本身的問題(認證、參數、模型名), 重試只會再失敗一次。
		var Retryable = Status is 408 or 409 or 429 || Status >= 500;
		return new LlmCallErr(ELlmErrKind.Http, Retryable, $"HTTP {Status}: {Msg}", Status);
	}

	private static partial Task DelayBackoff(i32 Attempt, OptLlmOpenAi Opt, CT Ct){
		var Raw = Opt.RetryBaseDelay.TotalMilliseconds * Math.Pow(2, Attempt - 1);
		var Ms = Math.Min(Raw, Opt.RetryMaxDelay.TotalMilliseconds);
		return Task.Delay(TimeSpan.FromMilliseconds(Ms), Ct);
	}

	private static partial LlmChunk MkCfgErrChunk(str KeyName){
		return new LlmCallErr(
			ELlmErrKind.Config, false
			, $"config value is empty: {nameof(KeysAppCfg)}.{KeyName}"
		).ToChunk();
	}
}
