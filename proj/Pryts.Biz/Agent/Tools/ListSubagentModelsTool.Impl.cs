namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 ListSubagentModelsTool 的函數實現，聲明見 ListSubagentModelsTool.cs。
public partial class ListSubagentModelsTool {
	const str DisabledMessage =
		"Subagent model selection is disabled for this session; "
		+ "Subagents use configured defaults or inherit the parent model.";

	public partial ListSubagentModelsTool(ISessionStore? Store) {
		this.Store = Store;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 參數：兩個都可省；model 必須搭配 provider，空串明確拒絕（dsh 語義）。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetOptStr("provider", out var Provider, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetOptStr("model", out var Model, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (Model is not null && Provider is null) {
			return ToolOuts.Err("`model` requires `provider`.");
		}
		if (Provider is not null && Provider.Length == 0) {
			return ToolOuts.Err("`provider` must be non-empty.");
		}
		if (Model is not null && Model.Length == 0) {
			return ToolOuts.Err("`model` must be non-empty.");
		}
		if (Store is null) {
			return ToolOuts.Err("Session store is not available; cannot inspect subagent models.");
		}

		// 2: 策略來源與本會話策略。開關關閉時直接告知；不列任何模型。
		var PolicySrc = Policy ?? Cfg as ISubagentModelPolicySrc;
		if (PolicySrc is null) {
			return ToolOuts.Ok(DisabledMessage);
		}
		SubagentModelSessionPolicy SessionPolicy;
		try {
			SessionPolicy = await SubagentModelPolicyResolver.ResolveAsync(
				Store, Ctx.SessId, PolicySrc, Ct
			);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to resolve the subagent model-selection policy: {ex.Message}");
		}
		if (!SessionPolicy.Enabled) {
			return ToolOuts.Ok(DisabledMessage);
		}
		var Routes = SessionPolicy.AllowedRoutes;
		if (Routes.Count == 0) {
			return ToolOuts.Err(
				"Subagent model selection is enabled but no models are allowed for this session."
			);
		}

		// 3: 取得模型目錄；呼叫失敗照常回工具錯誤，不假裝沒有模型。
		IList<SubagentModelCatalogEntry> Catalog;
		try {
			Catalog = PolicySrc.CatalogModels();
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to read the model catalog: {ex.Message}");
		}

		// 4: 無 provider：列允許路由涉及的供應商（顯示名可由目錄取，缺省用供應商名）。
		if (Provider is null) {
			var Sb = new StringBuilder();
			var Seen = new HashSet<str>(StringComparer.Ordinal);
			var Count = 0;
			foreach (var Route in Routes) {
				if (!Seen.Add(Route.Provider)) {
					continue;
				}
				var Display = Catalog
					.FirstOrDefault(One => str.Equals(One.Provider, Route.Provider, StringComparison.Ordinal));
				var Name = Display is null || str.IsNullOrWhiteSpace(Display.ProviderName)
					? Route.Provider
					: Display.ProviderName;
				if (Count > 0) {
					Sb.Append('\n');
				}
				Sb.Append(Route.Provider).Append(" — ").Append(Name);
				Count++;
			}
			return ToolOuts.Ok(Count == 0 ? "(no LLM providers)" : Sb.ToString());
		}

		// 5: 有 provider：先確認它至少有一條被允許的路由。
		var AllowedForProvider = Routes
			.Where(One => str.Equals(One.Provider, Provider, StringComparison.Ordinal))
			.ToList();
		if (AllowedForProvider.Count == 0) {
			return ToolOuts.Err($"LLM provider \"{Provider}\" is not allowed for this Session.");
		}

		if (Model is null) {
			// 5.1: 只給 provider：目錄與允許路由的交集；沒有任何公布模型時照 dsh 回固定提示。
			var Lines = new List<str>();
			foreach (var Entry in Catalog) {
				if (!str.Equals(Entry.Provider, Provider, StringComparison.Ordinal)) {
					continue;
				}
				if (!AllowedForProvider.Any(One => str.Equals(One.Model, Entry.Model, StringComparison.Ordinal))) {
					continue;
				}
				var ModelName = str.IsNullOrWhiteSpace(Entry.ModelName) ? Entry.Model : Entry.ModelName;
				Lines.Add($"{Provider}/{Entry.Model} — {ModelName}");
			}
			return ToolOuts.Ok(
				Lines.Count == 0
					? $"(no advertised models for {Provider})"
					: string.Join("\n", Lines)
			);
		}

		// 6: provider + model：先確認路由被允許，再在目錄查模型資訊。
		if (!AllowedForProvider.Any(One => str.Equals(One.Model, Model, StringComparison.Ordinal))) {
			return ToolOuts.Err(
				$"child LLM route \"{Provider}/{Model}\" is not allowed for this Session."
			);
		}
		var Hit = Catalog.FirstOrDefault(
			One => str.Equals(One.Provider, Provider, StringComparison.Ordinal)
				&& str.Equals(One.Model, Model, StringComparison.Ordinal)
		);
		if (Hit is null) {
			return ToolOuts.Err($"Model `{Provider}/{Model}` was not found in the current model catalog.");
		}
		var NameText = str.IsNullOrWhiteSpace(Hit.ModelName) ? Hit.Model : Hit.ModelName;
		// Pryts 目錄沒有 reasoning effort：如實說沒有，不造一個預設強度清單。
		return ToolOuts.Ok(
			$"{Provider}/{Model} — {NameText}\n"
			+ "Reasoning efforts: (not available in the Pryts model catalog.)"
		);
	}
}
