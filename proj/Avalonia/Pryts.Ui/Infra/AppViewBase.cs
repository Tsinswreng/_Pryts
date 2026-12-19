namespace Pryts.Ui.Infra;

using Avalonia.Markup.Declarative;
using Tsinswreng.CsCore;

[Doc(@"所有視圖的基類：在 Declarative 的 `ViewBase<TVm>` 之上提供強型別的 vm 訪問器。
子類的 `Build` 由基類傳入這個強型別的 Vm，因此不必自己宣告屬性，也不必判空。
#TPrm[本視圖使用的 ViewModel 型別]
")]
public abstract partial class AppViewBase<TVm> : ViewBase<TVm> where TVm : class{

	[Doc(@"本視圖的 ViewModel。由子類的建構器設好之後就不再變，故不判空。
不能寫成 public get; set;，否則源生成器生成的代碼會出錯（實測 CS0246）。")]
	protected TVm vm{
		get{
			return ViewModel!;
		}
		set{
			ViewModel = value;
		}
	}

	[Doc(@"本視圖的 ViewModel（對外唯讀）。
開放給父視圖是為了讓它能拿到「子視圖自己解析出的那一份 Vm」。

*一個視圖只配一份 Vm，而且是在視圖建立時就綁定的*：控件樹與各控件的綁定都在
建立的當下寫死，故「先 new 視圖、再換一份 Vm 進去」不會生效。
需要共用同一份 Vm 的多個視圖，一律採「子視圖先造、父層收養它造出來的那一份」。

*組合根限制（審查架-4 的例外說明）*：Avalonia Declarative 的 `ViewBase` 要求每個
View 只能有無參數構造器，且在建構時就綁定 Vm；因此 View 無法用構造子接收
由父層建立的 Vm。本專案以 `DiUi` 作為唯一容器組裝點，所有 Vm 都先向容器解析
（未註冊時才退回 `Mk()`），父視圖再收養子視圖的 Vm。要完全移除靜態 `Di` 的
查詢，必須改動外部 `ViewBase` 的生命週期，與 `tsinswreng-avalonia` 的
「View 只能有無參構造器」規則衝突；故這裡明確保留此已知例外。
")]
	public TVm Vm{
		get{
			return vm;
		}
	}
}
