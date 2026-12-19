using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測工具卡片相關行為；聲明在本檔，實現在 TestChatTool.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatTool();

	[Doc("工具調用先以「執行中」出現，結果回來後轉成「失敗」並帶上錯誤正文。")]
	public partial Task<nil> Chat_ToolCard_TransitionsToFailed(obj? O);

	[Doc("工具卡片可折疊：參數預設收起，切換後展開；結果預設展開。")]
	public partial Task<nil> Chat_ToolCard_TogglesArgsAndResult(obj? O);

	[Doc("工具行標題與摘要：skill 顯示技能名，bash 顯示 description，舊事件沒有 description 就退回 command。")]
	public partial Task<nil> Chat_ToolRow_TitleAndSummary(obj? O);

	[Doc("思考列預覽不被手動截短；純思考不顯示底部操作列，展開箭頭由獨立控件顯示。")]
	public partial Task<nil> Chat_Assistant_ThinkingPreviewAndActions(obj? O);

	[Doc("助手動作明細與複製來源隨串流後到達的思考／正文／用量更新；不是建樹時快照。")]
	public partial Task<nil> Chat_Assistant_ActionsTrackStreaming(obj? O);

	[Doc("IsStreaming 變更要通知 WrappedText／HasBody／ShowActions 等衍生屬性。")]
	public partial Task<nil> Chat_Assistant_StreamingChangeNotifiesDerived(obj? O);

	[Doc("思考首行預覽快取：追加增量只攤銷新增片段，粗體記號移除且閉合後不再重算。")]
	public partial Task<nil> Chat_Assistant_ThinkingPreviewIncremental(obj? O);

	[Doc("串流中折疊的思考標頭顯示最後非空行的尾端；完成後回首行，展開與正文不受影響。")]
	public partial Task<nil> Chat_Assistant_ThinkingStreamingPreview(obj? O);

	[Doc("思考尾部快取處理跨 chunk 粗體記號；最後一行超寬時保留最新尾端並加省略號前綴。")]
	public partial Task<nil> Chat_Assistant_ThinkingTailChunkAndWidth(obj? O);

	[Doc("助手正文的 MarkdownBuilder 與 Text 同步：串流追加走增量 Append，歷史／覆寫重填。")]
	public partial Task<nil> Chat_Assistant_MarkdownBuilderSync(obj? O);

	[Doc("消息流內層 ScrollViewer 的焦點變更自動 BringIntoView 必須關閉，避免點切換控件後被捲走。")]
	public partial Task<nil> Chat_TranscriptScrollPolicy_DisablesFocusBringIntoView(obj? O);

	[Doc("圖片型別由檔頭魔數判定，不看副檔名；未知格式回 null。")]
	public partial Task<nil> Chat_ImageSniff_RecognizesMagicBytes(obj? O);
}
