namespace Pryts.Ui.Views.Main;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Session;
using Tsinswreng.CsCfg;

// 統計與配額（第三實現塊）：增量累計（效-7），顯示刷新與數據累加分離。
public partial class VmMain {
	str TurnStepsField = Todo.I18n("0 輪 0 步 · 0 tok/s");
	public partial str TurnStepsText => TurnStepsField;

	str UsageField = Todo.I18n("0 tok · 緩存命中 0%");
	public partial str UsageText => UsageField;

	str ContextField = "0%";
	public partial str ContextText => ContextField;

	f64 ContextPercentField;
	public partial f64 ContextPercent => ContextPercentField;

	i32 QuotaUsedField;
	public partial i32 QuotaUsed => QuotaUsedField;

	i32 QuotaLimitField;
	public partial i32 QuotaLimit => QuotaLimitField;

	i32 SubagentCountField;
	public i32 SubagentCount {
		get {
			return SubagentCountField;
		}
		set {
			if (SetProperty(ref SubagentCountField, value)) {
				OnPropertyChanged(nameof(SubagentText));
			}
		}
	}

	public partial void ToggleMore() {
		IsMoreOpen = !IsMoreOpen;
	}

	public partial void BeginQuotaEdit() {
		QuotaLimitDraft = QuotaLimit;
	}

	public partial void IncreaseQuotaDraft() {
		QuotaLimitDraft = Math.Min(999, QuotaLimitDraft + 1);
	}

	public partial void DecreaseQuotaDraft() {
		QuotaLimitDraft = Math.Max(0, QuotaLimitDraft - 1);
	}

	public partial void ConfirmQuota() {
		var value = Math.Clamp(QuotaLimitDraft, 0, 999);
		try {
			if (CfgAccessor is null || CfgAccessor.Writable is null) {
				StatusText = Todo.I18n("未就緒：配置沒有可寫源，配額未保存");
				return;
			}
			CfgAccessor.SetNoSave(KeysAppCfg.SubagentMaxPerSess, value);
			// 異步保存：UI 線程上不做同步檔案 IO。
			Fire(CfgAccessor.Save(default));
			QuotaLimitField = value;
			QuotaLimitDraft = value;
			OnPropertyChanged(nameof(QuotaText));
			StatusText = Todo.I18n($"配額已更新：{value}");
		} catch (Exception ex) {
			StatusText = Todo.I18n($"配額保存失敗：{ex.Message}");
		}
	}

	public partial void FeedStat(SessEv Ev) {
		// 效-7: 事件到達時順手累加，定時器只刷顯示。
		// 顯示集合之外的純計數，故不需要回 UI 線程也能安全累加（都是 i64 加法）。
		if (!StatStarted) {
			StatStarted = true;
			StatFirstTs = Ev.Ts;
		}
		StatLastTs = Ev.Ts;
		switch (Ev.Type) {
			case ESessEvType.TurnStart:
				StatTurns++;
				break;
			case ESessEvType.AssistantMsg:
				StatSteps++;
				break;
			case ESessEvType.Usage:
				StatInTokens += Ev.InTokens ?? 0;
				StatOutTokens += Ev.OutTokens ?? 0;
				StatCacheTokens += Ev.CacheHitTokens ?? 0;
				StatLastIn = Ev.InTokens ?? StatLastIn;
				break;
			default:
				break;
		}
	}

	public partial void ResetStats() {
		StatTurns = 0;
		StatSteps = 0;
		StatInTokens = 0;
		StatOutTokens = 0;
		StatCacheTokens = 0;
		StatLastIn = 0;
		StatFirstTs = 0;
		StatLastTs = 0;
		StatStarted = false;
	}

	public partial void RefreshStats() {
		// 只刷顯示：數據已由 FeedStat 增量維護，這裏不再讀日誌。
		// 子智能體計數走清單（List 之後 Sessions 是現成數據），配額走配置。
		var sess = SelectedSession;
		var seconds = Math.Max(1.0, (StatLastTs - StatFirstTs) / 1000.0);
		var tps = StatOutTokens / seconds;
		TurnStepsField = Todo.I18n($"{StatTurns} 輪 {StatSteps} 步 · {tps:0} tok/s");
		var cacheRate = StatInTokens > 0 ? StatCacheTokens * 100.0 / StatInTokens : 0;
		UsageField = Todo.I18n($"{FmtTokens(StatInTokens + StatOutTokens)} tok · 緩存命中 {cacheRate:0}%");
		// 2-15: 上下文窗口改從配置鍵取（與 ACP 同源），不再用 AppTheme 的硬編碼常量。
		var cfgReader = Cfg ?? (ICfgReader?)CfgAccessor ?? new LayeredCfgAccessor();
		var window = Math.Max(1L, cfgReader.Get(KeysAppCfg.ContextWindow));
		var pct = Math.Clamp(StatLastIn * 100.0 / window, 0, 100);
		ContextPercentField = pct;
		ContextField = $"{pct:0}%";
		NotifyMetrics();

		QuotaLimitField = Math.Max(0, cfgReader.Get(KeysAppCfg.SubagentMaxPerSess));
		if (sess is not null) {
			// 測-4: 子智能體計數接真實數據（ParentId 指向當前會話的清單項總數），
			// 與配額口徑一致；膠囊不再是恆 0 的佔位。
			SubagentCount = Sessions.Count(m => string.Equals(m.ParentId, sess.Id, StringComparison.Ordinal));
			QuotaUsedField = SubagentCount;
		} else {
			SubagentCount = 0;
			QuotaUsedField = 0;
		}
		OnPropertyChanged(nameof(QuotaText));
	}

	void NotifyMetrics() {
		OnPropertyChanged(nameof(TurnStepsText));
		OnPropertyChanged(nameof(UsageText));
		OnPropertyChanged(nameof(ContextText));
		OnPropertyChanged(nameof(ContextPercent));
	}

	private static partial str FmtTokens(i64 N) {
		if (N >= 1_000_000_000) {
			return $"{N / 1_000_000_000.0:0.#}B";
		}
		if (N >= 1_000_000) {
			return $"{N / 1_000_000.0:0.#}M";
		}
		if (N >= 1_000) {
			return $"{N / 1_000.0:0.#}K";
		}
		return N.ToString();
	}
}
