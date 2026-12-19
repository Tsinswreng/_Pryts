namespace Pryts.Client.Infra.Cfg;

// 實現文件：只放 ModelEntryRef 的實現，聲明見 ModelEntryRef.cs。
public static partial class ModelEntryRef {
	public static partial str Of(ModelEntry Entry) {
		// 兼容層合成的 default 條目 Provider 為空 → 裸 id，才能被同樣語義解析回來。
		return str.IsNullOrWhiteSpace(Entry.Provider)
			? Entry.Id
			: $"{Entry.Provider}/{Entry.Id}";
	}
}
