using CW.Port;
using CW.UI;
namespace CW.UI
{
	/// a native button whose clicks UiRoot routes in IMGUI order (UiRoot.RouteClick)
	public interface IImguiClick
	{
		bool CanClick { get; }
		void Press();
		void Release(bool inside);
	}
}
