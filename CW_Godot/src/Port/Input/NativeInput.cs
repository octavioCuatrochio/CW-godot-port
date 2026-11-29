using System.Collections.Generic;
using G = Godot;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// CW.Port.Input on Godot's input system (REWRITE 3.3).
	///  - Every Unity KeyCode the game asks about becomes a Godot InputMap action (`unity_key_<KeyCode>`) holding its
	///    key (physical keycode; right-hand Shift/Ctrl/Alt by key location) or mouse button. Held state is
	///    `Godot.Input.IsActionPressed`; the frame edges are `IsActionJustPressed`/`IsActionJustReleased`, plus a press
	///    and release inside one frame (a tap), which Godot's just-pressed misses and Unity reports as GetKeyDown.
	///  - The InputManager's key axes (ProjectSettings/InputManager.asset, data/project_settings.json "input") become
	///    `unity_axis_<name>+` / `-` actions; GetAxisRaw = `Godot.Input.GetAxis(-, +)`; GetAxis adds Unity's
	///    digital smoothing (sensitivity, gravity, snap, per frame) with the axis' own values.
	internal static class NativeInput
	{
		static readonly Dictionary<KeyCode, string> s_Actions = new();
		static readonly HashSet<KeyCode> s_TapDown = new(), s_TapUp = new(), s_PressedThisFrame = new();
		static readonly Dictionary<string, float> s_Smoothed = new();

		internal static string ActionFor(KeyCode kc)
		{
			if (s_Actions.TryGetValue(kc, out var name)) return name;
			name = "unity_key_" + kc;
			if (!G.InputMap.HasAction(name))
			{
				G.InputMap.AddAction(name, 0f);
				foreach (var ev in Events(kc)) G.InputMap.ActionAddEvent(name, ev);
			}
			return s_Actions[kc] = name;
		}

		static IEnumerable<G.InputEvent> Events(KeyCode kc)
		{
			if (kc >= KeyCode.Mouse0 && kc <= KeyCode.Mouse6)
			{
				var mb = (kc - KeyCode.Mouse0) switch { 0 => G.MouseButton.Left, 1 => G.MouseButton.Right, 2 => G.MouseButton.Middle, 3 => G.MouseButton.Xbutton1, 4 => G.MouseButton.Xbutton2, _ => G.MouseButton.None };
				if (mb != G.MouseButton.None) yield return new G.InputEventMouseButton { ButtonIndex = mb };
				yield break;
			}
			var loc = kc is KeyCode.RightShift or KeyCode.RightControl or KeyCode.RightAlt ? G.KeyLocation.Right
				: kc is KeyCode.LeftShift or KeyCode.LeftControl or KeyCode.LeftAlt ? G.KeyLocation.Left : G.KeyLocation.Unspecified;
			var baseKc = kc switch { KeyCode.RightShift => KeyCode.LeftShift, KeyCode.RightControl => KeyCode.LeftControl, KeyCode.RightAlt => KeyCode.LeftAlt, _ => kc };
			foreach (var gk in GodotKeys(baseKc)) yield return new G.InputEventKey { PhysicalKeycode = gk, Location = loc };
		}

		static Dictionary<KeyCode, List<G.Key>> s_Reverse;
		/// Godot keys whose Unity KeyCode (CW.Port.GameInput.FromGodot, the event mapping) is kc
		static List<G.Key> GodotKeys(KeyCode kc)
		{
			if (s_Reverse == null)
			{
				s_Reverse = new();
				foreach (G.Key gk in System.Enum.GetValues(typeof(G.Key)))
				{
					var u = CW.Port.GameInput.FromGodot(gk);
					if (u == KeyCode.None) continue;
					if (!s_Reverse.TryGetValue(u, out var l)) s_Reverse[u] = l = new();
					if (!l.Contains(gk)) l.Add(gk);
				}
			}
			return s_Reverse.TryGetValue(kc, out var r) ? r : new List<G.Key>();
		}

		internal static bool Held(KeyCode kc) => kc != KeyCode.None && G.Input.IsActionPressed(ActionFor(kc));
		internal static bool Down(KeyCode kc) => kc != KeyCode.None && (G.Input.IsActionJustPressed(ActionFor(kc)) || s_TapDown.Contains(kc));
		internal static bool Up(KeyCode kc) => kc != KeyCode.None && (G.Input.IsActionJustReleased(ActionFor(kc)) || s_TapUp.Contains(kc));
		internal static bool AnyHeld()
		{
			foreach (var a in s_Actions.Values) if (G.Input.IsActionPressed(a)) return true;
			return false;
		}

		/// a press and release inside one frame (Godot's just-pressed then reports neither): Unity still reports both edges
		internal static void OnEvent(KeyCode kc, bool pressed)
		{
			if (kc == KeyCode.None) return;
			ActionFor(kc);
			if (pressed) s_PressedThisFrame.Add(kc);
			else if (s_PressedThisFrame.Remove(kc)) { s_TapDown.Add(kc); s_TapUp.Add(kc); }
		}
		internal static void EndFrame() { s_TapDown.Clear(); s_TapUp.Clear(); s_PressedThisFrame.Clear(); }

		// ------------------------------------------------------------ InputManager key axes
		static string AxisAction(Dictionary<string, string> axis, bool positive)
		{
			string name = "unity_axis_" + axis["m_Name"] + (positive ? "+" : "-");
			if (!G.InputMap.HasAction(name))
			{
				G.InputMap.AddAction(name, 0f);
				foreach (var btn in positive ? new[] { "positiveButton", "altPositiveButton" } : new[] { "negativeButton", "altNegativeButton" })
				{
					var kc = CW.Port.GameInput.KeyFromName(axis.GetValueOrDefault(btn));
					if (kc != KeyCode.None) foreach (var ev in Events(kc)) G.InputMap.ActionAddEvent(name, ev);
				}
			}
			return name;
		}

		/// key axis, raw: -1, 0 or 1 (Godot.Input.GetAxis of the axis' negative and positive actions)
		internal static float KeyAxisRaw(Dictionary<string, string> axis) => G.Input.GetAxis(AxisAction(axis, false), AxisAction(axis, true));

		/// Unity's digital axis smoothing, once per frame: toward the pressed direction at `sensitivity` units/s (with
		/// `snap`, a reversal jumps through 0 first), back to 0 at `gravity` units/s when nothing is pressed
		internal static float KeyAxis(Dictionary<string, string> axis)
		{
			string n = axis["m_Name"];
			return s_Smoothed.TryGetValue(n, out var v) ? v : 0f;
		}

		internal static void UpdateAxes(IEnumerable<Dictionary<string, string>> axes, float dt)
		{
			var inv = System.Globalization.CultureInfo.InvariantCulture;
			foreach (var a in axes)
			{
				if (a.GetValueOrDefault("type", "0") != "0" || !a.TryGetValue("m_Name", out var n)) continue;
				float target = KeyAxisRaw(a);
				float sens = float.Parse(a.GetValueOrDefault("sensitivity", "1"), inv), grav = float.Parse(a.GetValueOrDefault("gravity", "0"), inv);
				bool snap = a.GetValueOrDefault("snap", "0") == "1";
				float v = s_Smoothed.TryGetValue(n, out var cur) ? cur : 0f;
				if (target != 0f)
				{
					if (snap && v != 0f && System.Math.Sign(v) != System.Math.Sign(target)) v = 0f;
					v = G.Mathf.MoveToward(v, target, sens * dt);
				}
				else v = G.Mathf.MoveToward(v, 0f, grav * dt);
				s_Smoothed[n] = v;
			}
		}
	}
}
