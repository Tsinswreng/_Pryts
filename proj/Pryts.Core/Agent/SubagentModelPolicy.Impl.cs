//Impl: 聲明見 SubagentModelPolicy.cs。
namespace Pryts.Core.Agent;

using Pryts.Core.Session;

public partial class SubagentModelRoute{
	public partial bool SameAs(SubagentModelRoute Other){
		return str.Equals(Provider, Other.Provider, StringComparison.Ordinal)
			&& str.Equals(Model, Other.Model, StringComparison.Ordinal);
	}

	public partial SubagentModelRoute Clone(){
		return new SubagentModelRoute{
			Provider = Provider,
			Model = Model,
		};
	}
}

public partial class SubagentModelSelectionCfg{
	public partial SubagentModelSelectionCfg Clone(){
		var R = new SubagentModelSelectionCfg{Enabled = Enabled};
		foreach(var One in AllowedModels){
			R.AllowedModels.Add(One.Clone());
		}
		return R;
	}
}

public partial class SubagentModelSessionPolicy{
	public partial SubagentModelSessionPolicy Clone(){
		var R = new SubagentModelSessionPolicy{Enabled = Enabled};
		foreach(var One in AllowedRoutes){
			R.AllowedRoutes.Add(One.Clone());
		}
		return R;
	}

	public partial bool Allows(SubagentModelRoute Route){
		// 精確比對供應商與模型 id；不做前綴或大小寫寬容，否則授權會被模糊匹配放寬。
		foreach(var One in AllowedRoutes){
			if(One.SameAs(Route)){
				return true;
			}
		}
		return false;
	}
}
