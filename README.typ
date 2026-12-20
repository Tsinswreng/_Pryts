#import "@local/tsinswreng-scriptorium:0.1.0": *
#show: _Show

#title[Pryts 轡]

#H[這是甚麼][
	Pryts 是一個 AI 轡: 讓模型在指定工作目錄裡讀檔、改檔、跑命令、上網、派子智能體的完整架子。
	用 C\# 全棧寫成, 桌面端是 Avalonia 程式, 以 NativeAOT 發佈, 單一可執行檔約 24 MB, 不需預裝 .NET。
	需求見 `_Doc/Reqm.typ`。
]

#H[三種形態][
	同一套引擎, 三條入口:

	#Ul[
		#I[桌面圖形界面] 主窗體加對話區, 會話清單、工具卡片、待辦、斜線命令、附圖。
		#I[命令列] `--run` 跑一輪、`--list` 列會話、`--delete` 刪會話, 適合腳本化與無人值守。
		#I[ACP 協議] stdio 上的 JSON-RPC, 讓 Zed、Neovim 這類 ACP 客戶端直接驅動。
	]
]

#H[快速開始][
	先準備一份配置, 例如 `~/.pryts/cowork.jsonc`:

	```json
	{
	  "ApiBaseUrl": "https://nextco.work/v1",
	  "ApiKey": "sk-...",
	  "Model": "deepseek-v4.1-flash-1017",
	  "PermMode": "full",
	  "MaxSteps": 200
	}
	```

	桌面端:

	```sh
	Pryts.Windows.exe --cfg C:/Users/you/.pryts/cowork.jsonc
	```

	命令列跑一輪:

	```sh
	Pryts.Headless.exe --run "列出 proj 下所有 csproj 的 TargetFramework" --cfg C:/Users/you/.pryts/cowork.jsonc --cwd E:/_code/some-repo
	```

	續用同一個會話:

	```sh
	Pryts.Headless.exe --run "接著剛才的進度" --session 01M9... --cfg ... --cwd ...
	```
]

#H[配置][
	兩份檔案疊起來: `--cfg` 指定的只讀那份在前, 可寫的 `Data/App.Rw.jsonc` 在後, 同名鍵以只讀那份為準。
	沒有 `--cfg` 時, 只讀那份是用戶資料目錄（`Data/`）下的 `App.jsonc`。

	主要鍵:
	#Ul[
		#I[`ApiBaseUrl`] 供應商接口, OpenAI 兼容協議, 結尾不含斜線。
		#I[`ApiKey`] 金鑰; 不要進版本庫。
		#I[`Model`] 預設模型。
		#I[`PermMode`] `full` 或 `readonly`。
		#I[`MaxSteps`] 一輪最多幾步。
		#I[`CompactThreshold`] 上下文壓縮閾值, 以估算 token 計。
		#I[`SubagentMaxPerSess`] 每會話同時最多幾個子智能體, 0 表示不限。
		#I[`CmdGateEnabled`] 是否攔危險命令。
		#I[`CmdGateRulesJson`] 自訂命令閘門規則, 空串用內建。
		#I[`McpServers`] MCP 伺服器清單的 JSON 陣列。
		#I[`Cwd`] 預設工作目錄。
	]
]

#H[工具][
	模型可用的工具:
	#Ul[
		#I[檔案] `read`、`write`、`edit`、`glob`、`grep`。路徑限制在會話工作目錄內。
		#I[命令] `bash`。前台或後台、超時終止整棵進程樹、輸出上限, 被截斷時全文落到會話目錄的 `spill/`。
		#I[任務] `job_list`、`job_output`、`job_kill`。
		#I[知識] `skill` 按需載入技能正文, 由工作目錄逐層向上找 `.agents/skills`。
		#I[協作] `todo_write`、`ask_user`、`subagent`、`list_agents`、`interrupt_agent`。
		#I[網路] `web_fetch`、`web_search`。
		#I[擴展] MCP 伺服器的工具, 名稱前綴 `mcp__`。
	]

	危險命令有閘門: 預設攔 `git` 寫操作、`rm -rf`、`shutdown` 這類;
	模型要硬闖須明示 `allow_dangerous`, 且會留警告日誌。
]

#H[斜線命令][
	在對話輸入框直接打, 不經模型:
	#Ul[
		#I[`/clear`] 開一個同工作目錄的新會話, 舊會話仍保留。
		#I[`/compact`] 立即壓縮上下文。
		#I[`/model <名>`] 查看或切換會話模型。
		#I[`/perm <full|readonly>`] 查看或切換權限模式。
	]
]

#H[程序集][
	照 TswgCsTpl_App 模板劃分:
	#Ul[
		#I[`Pryts.Core`] 契約、事件、循環、提示詞與壓縮的接口。
		#I[`Pryts.Client.Net`] 模型接入(OpenAI 兼容串流)。
		#I[`Pryts.Biz`] 引擎實作、會話存儲、工具集、Web、MCP、ACP。
		#I[`Pryts.Biz.LocalClient`] 本地客戶端裝配(配置、模型、引擎、工具、MCP)。
		#I[`Pryts.Headless`] 無界面入口(`--run`／`--list`／`--delete`／`--acp`), 不攜 Web 棧。
		#I[`Pryts.Server`] 模板服務端入口, 本期留殼。
		#I[`Pryts.Ui`] Avalonia 視圖與視圖模型, 純 C\# 聲明式, 無 XAML。
		#I[`Pryts.Windows`] 桌面入口。Linux 與 Android 頭保留, 尚未驗證。
	]
]

#H[開發][
	建置與測試:

	```sh
	dotnet build proj/Pryts.Headless/Pryts.Headless.csproj
	dotnet run --project proj/Test/Pryts.Test/Pryts.Test.csproj
	```

	發佈桌面原生二進制:

	```sh
	dotnet publish proj/Avalonia/Pryts.Windows/Pryts.Windows.csproj -c Release -r win-x64 -o dist/win
	```

	發佈物會帶上 `Languages/` 語言包; 缺了它程式會在啟動時報「沒有語言可用」。
]

#H[已知限制][
	#Ul[
		#I[只適配 Windows 頭] Linux 與 Android 的入口保留了, 但沒有實機驗證。
		#I[ACP 不接客戶端能力] 客戶端的檔案系統、終端、模式、命令一律明確拒絕。
		#I[模型目錄只有一項] 配置只有單個 `Model` 鍵, 多模型需要另加配置或目錄服務。
		#I[圖片只顯示張數] 氣泡裡不解碼縮圖, 避免虛擬化回收時的 Bitmap 生命週期問題。
	]
]
