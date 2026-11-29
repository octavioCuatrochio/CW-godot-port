using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace CW.UI
{
	/// IMGUI key events for the game code that read Event.current (MainGUI.GetKeyDown/GetKey/GetKeyUp, used by the
	/// forms' PreGUI): this frame's Godot key events (UiRoot records them; a held key repeats as KeyDown like Unity), and
	/// the one being dispatched now (UiRoot runs the game's GUI passes once per event, then once for the repaint).
	public static class UiInput
	{
		public struct KeyEvent { public EventType type; public KeyCode key; }
		internal static readonly List<KeyEvent> Frame = new();
		public static KeyEvent? Current { get; internal set; }
		public static bool KeyDown(KeyCode k) => Current is { } e && e.type == EventType.KeyDown && e.key == k;
		public static bool KeyUp(KeyCode k) => Current is { } e && e.type == EventType.KeyUp && e.key == k;
		/// Event.current.isKey && keyCode == k
		public static bool Key(KeyCode k) => Current is { } e && e.key == k;
	}
}
