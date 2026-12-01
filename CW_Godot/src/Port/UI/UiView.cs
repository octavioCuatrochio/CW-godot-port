using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.UI
{
	/// A native form view. GuiFrame runs where Unity ran OnGUI: inside the game frame after LateUpdate
	/// (UnityRuntime.AfterLateUpdate), so CW.Port.GameInput.GetKeyDown/GetMouseButtonDown and game state read as the form saw them.
	public abstract partial class UiView : G.Control
	{
		public override void _Notification(int what) { }   // perf: see BehaviourNode._Notification
		public override void _EnterTree() => UiRoot.GuiFrame += Frame;
		public override void _ExitTree() => UiRoot.GuiFrame -= Frame;
		void Frame() { if (IsInsideTree()) GuiFrame(); }
		protected abstract void GuiFrame();

		/// draw order among the native views: the game's pass (0 PreGUI, 1 Interface/Game, 2 LateGUI, 3 OnGUI
		/// behaviours) then the form's index in Forms.forms
		public int OrderKey = 1 << 20;
		public static int Key(int passRank, MonoEvented form)
		{
			var forms = SingletoneComponent<Forms>.InstanceOrNull?.forms;
			int i = forms == null || form == null ? 999 : System.Array.IndexOf(forms, form);
			return passRank * 10000 + (i < 0 ? 999 : i);
		}
	}
}
