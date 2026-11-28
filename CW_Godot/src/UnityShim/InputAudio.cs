using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace UnityEngine
{
	public static class Input
	{
		static readonly HashSet<KeyCode> s_Held = new(), s_Down = new(), s_Up = new();
		static Vector2 s_MouseDelta, s_MouseDeltaFrame, s_Scroll, s_ScrollFrame;
		static Vector3 s_MousePos;
		static string s_InputString = "", s_InputStringFrame = "";
		internal static readonly Queue<Event> s_GuiEvents = new();
		public static bool imeIsSelected => false;
		public static string compositionString => "";
		public static IMECompositionMode imeCompositionMode { get; set; }
		public static Vector2 compositionCursorPos { get; set; }
		public static bool multiTouchEnabled { get; set; }
		public static Vector3 acceleration => Vector3.zero;
		public static int touchCount => 0;
		public static bool eatKeyPressOnTextFieldFocus { get; set; } = true;

		public static bool GetKey(KeyCode key) => s_Held.Contains(key);
		public static bool GetKeyDown(KeyCode key) => s_Down.Contains(key);
		public static bool GetKeyUp(KeyCode key) => s_Up.Contains(key);
		public static bool GetKey(string name) => GetKey(KeyFromName(name));
		public static bool GetKeyDown(string name) => GetKeyDown(KeyFromName(name));
		public static bool GetKeyUp(string name) => GetKeyUp(KeyFromName(name));
		public static bool GetMouseButton(int button) => GetKey(KeyCode.Mouse0 + button);
		public static bool GetMouseButtonDown(int button) => GetKeyDown(KeyCode.Mouse0 + button);
		public static bool GetMouseButtonUp(int button) => GetKeyUp(KeyCode.Mouse0 + button);
		public static bool anyKey => s_Held.Count > 0;
		public static bool anyKeyDown => s_Down.Count > 0;
		public static string inputString => s_InputStringFrame;
		/// Unity: screen pixels, origin bottom-left
		public static Vector3 mousePosition => s_MousePos;
		public static Vector2 mouseScrollDelta => s_ScrollFrame;
		public static void ResetInputAxes() { s_Held.Clear(); s_MouseDeltaFrame = Vector2.zero; }

		// InputManager axes (ProjectSettings/InputManager.asset)
		static Dictionary<string, string> Axis(string name) => ProjectSettingsData.InputAxes.FirstOrDefault(a => a.TryGetValue("m_Name", out var n) && n == name);
		public static float GetAxis(string axisName) => GetAxisRaw(axisName);
		public static float GetAxisRaw(string axisName)
		{
			var a = Axis(axisName); if (a == null) throw new ArgumentException($"Input Axis {axisName} is not setup.");
			float sens = float.Parse(a.GetValueOrDefault("sensitivity", "1"), System.Globalization.CultureInfo.InvariantCulture);
			bool inv = a.GetValueOrDefault("invert", "0") == "1";
			int type = int.Parse(a.GetValueOrDefault("type", "0")); int axis = int.Parse(a.GetValueOrDefault("axis", "0"));
			float v = 0f;
			if (type == 1) v = axis == 0 ? s_MouseDeltaFrame.x : axis == 1 ? s_MouseDeltaFrame.y : s_ScrollFrame.y; // mouse movement: pixels * sensitivity
			else if (type == 0)
			{
				if (IsHeld(a.GetValueOrDefault("positiveButton")) || IsHeld(a.GetValueOrDefault("altPositiveButton"))) v += 1f;
				if (IsHeld(a.GetValueOrDefault("negativeButton")) || IsHeld(a.GetValueOrDefault("altNegativeButton"))) v -= 1f;
				return inv ? -v : v;
			}
			v *= sens;
			return inv ? -v : v;
		}
		static bool IsHeld(string btn) => !string.IsNullOrEmpty(btn) && GetKey(KeyFromName(btn));
		public static bool GetButton(string buttonName) { var a = Axis(buttonName); return a != null && (IsHeld(a.GetValueOrDefault("positiveButton")) || IsHeld(a.GetValueOrDefault("altPositiveButton"))); }
		public static bool GetButtonDown(string buttonName) { var a = Axis(buttonName); return a != null && (GetKeyDown(KeyFromName(a.GetValueOrDefault("positiveButton", ""))) || GetKeyDown(KeyFromName(a.GetValueOrDefault("altPositiveButton", "")))); }
		public static bool GetButtonUp(string buttonName) { var a = Axis(buttonName); return a != null && (GetKeyUp(KeyFromName(a.GetValueOrDefault("positiveButton", ""))) || GetKeyUp(KeyFromName(a.GetValueOrDefault("altPositiveButton", "")))); }
		public static string[] GetJoystickNames() => Array.Empty<string>();

		/// Unity key names ("a", "left shift", "mouse 0", "space", "[1]" ...)
		internal static KeyCode KeyFromName(string n)
		{
			if (string.IsNullOrEmpty(n)) return KeyCode.None;
			n = n.Trim().ToLowerInvariant();
			if (n.Length == 1) { char ch = n[0]; if (ch >= 'a' && ch <= 'z') return (KeyCode)ch; if (ch >= '0' && ch <= '9') return KeyCode.Alpha0 + (ch - '0'); return (KeyCode)ch; }
			if (n.StartsWith("mouse ")) return KeyCode.Mouse0 + int.Parse(n.Substring(6));
			if (n.StartsWith("[") && n.EndsWith("]")) { var k = n.Substring(1, n.Length - 2); if (k.Length == 1 && char.IsDigit(k[0])) return KeyCode.Keypad0 + (k[0] - '0'); return k switch { "." => KeyCode.KeypadPeriod, "/" => KeyCode.KeypadDivide, "*" => KeyCode.KeypadMultiply, "-" => KeyCode.KeypadMinus, "+" => KeyCode.KeypadPlus, "enter" => KeyCode.KeypadEnter, "equals" => KeyCode.KeypadEquals, _ => KeyCode.None }; }
			if (n.Length >= 2 && n[0] == 'f' && int.TryParse(n.Substring(1), out int f)) return KeyCode.F1 + (f - 1);
			return n switch
			{
				"space" => KeyCode.Space, "backspace" => KeyCode.Backspace, "tab" => KeyCode.Tab, "return" or "enter" => KeyCode.Return, "escape" => KeyCode.Escape, "delete" => KeyCode.Delete,
				"up" => KeyCode.UpArrow, "down" => KeyCode.DownArrow, "left" => KeyCode.LeftArrow, "right" => KeyCode.RightArrow, "insert" => KeyCode.Insert, "home" => KeyCode.Home, "end" => KeyCode.End,
				"page up" => KeyCode.PageUp, "page down" => KeyCode.PageDown, "left shift" => KeyCode.LeftShift, "right shift" => KeyCode.RightShift, "left ctrl" => KeyCode.LeftControl, "right ctrl" => KeyCode.RightControl,
				"left alt" => KeyCode.LeftAlt, "right alt" => KeyCode.RightAlt, "left cmd" => KeyCode.LeftCommand, "right cmd" => KeyCode.RightCommand, "caps lock" => KeyCode.CapsLock, "numlock" => KeyCode.Numlock, "pause" => KeyCode.Pause,
				_ => KeyCode.None
			};
		}

		// ------------------------------------------------------------ fed by the Godot bridge
		internal static KeyCode FromGodot(G.Key k)
		{
			if (k >= G.Key.A && k <= G.Key.Z) return (KeyCode)((int)KeyCode.A + (k - G.Key.A));
			if (k >= G.Key.Key0 && k <= G.Key.Key9) return (KeyCode)((int)KeyCode.Alpha0 + (k - G.Key.Key0));
			if (k >= G.Key.Kp0 && k <= G.Key.Kp9) return (KeyCode)((int)KeyCode.Keypad0 + (k - G.Key.Kp0));
			if (k >= G.Key.F1 && k <= G.Key.F15) return (KeyCode)((int)KeyCode.F1 + (k - G.Key.F1));
			return k switch
			{
				G.Key.Space => KeyCode.Space, G.Key.Escape => KeyCode.Escape, G.Key.Enter => KeyCode.Return, G.Key.KpEnter => KeyCode.KeypadEnter, G.Key.Tab => KeyCode.Tab, G.Key.Backspace => KeyCode.Backspace,
				G.Key.Delete => KeyCode.Delete, G.Key.Insert => KeyCode.Insert, G.Key.Home => KeyCode.Home, G.Key.End => KeyCode.End, G.Key.Pageup => KeyCode.PageUp, G.Key.Pagedown => KeyCode.PageDown,
				G.Key.Up => KeyCode.UpArrow, G.Key.Down => KeyCode.DownArrow, G.Key.Left => KeyCode.LeftArrow, G.Key.Right => KeyCode.RightArrow,
				G.Key.Shift => KeyCode.LeftShift, G.Key.Ctrl => KeyCode.LeftControl, G.Key.Alt => KeyCode.LeftAlt, G.Key.Capslock => KeyCode.CapsLock, G.Key.Numlock => KeyCode.Numlock, G.Key.Pause => KeyCode.Pause,
				G.Key.Minus => KeyCode.Minus, G.Key.Equal => KeyCode.Equals, G.Key.Bracketleft => KeyCode.LeftBracket, G.Key.Bracketright => KeyCode.RightBracket, G.Key.Backslash => KeyCode.Backslash,
				G.Key.Semicolon => KeyCode.Semicolon, G.Key.Apostrophe => KeyCode.Quote, G.Key.Comma => KeyCode.Comma, G.Key.Period => KeyCode.Period, G.Key.Slash => KeyCode.Slash, G.Key.Quoteleft => KeyCode.BackQuote,
				G.Key.KpPeriod => KeyCode.KeypadPeriod, G.Key.KpDivide => KeyCode.KeypadDivide, G.Key.KpMultiply => KeyCode.KeypadMultiply, G.Key.KpSubtract => KeyCode.KeypadMinus, G.Key.KpAdd => KeyCode.KeypadPlus,
				_ => KeyCode.None
			};
		}
		internal static void HandleGodotEvent(G.InputEvent e)
		{
			switch (e)
			{
				case G.InputEventKey k when !k.Echo || k.Pressed:
				{
					var kc = FromGodot(k.PhysicalKeycode != G.Key.None ? k.PhysicalKeycode : k.Keycode);
					if (k.Location == G.KeyLocation.Right) kc = kc switch { KeyCode.LeftShift => KeyCode.RightShift, KeyCode.LeftControl => KeyCode.RightControl, KeyCode.LeftAlt => KeyCode.RightAlt, _ => kc };
					if (kc != KeyCode.None && !k.Echo) SetKey(kc, k.Pressed);
					if (k.Pressed && k.Unicode >= 32 && k.Unicode != 127) s_InputString += char.ConvertFromUtf32((int)k.Unicode);
					else if (k.Pressed && kc == KeyCode.Backspace) s_InputString += "\b";
					else if (k.Pressed && (kc == KeyCode.Return || kc == KeyCode.KeypadEnter)) s_InputString += "\n";
					s_GuiEvents.Enqueue(Event.FromKey(k, kc));
					break;
				}
				case G.InputEventMouseButton mb:
				{
					if (mb.ButtonIndex == G.MouseButton.WheelUp && mb.Pressed) { s_Scroll.y += 1f; s_GuiEvents.Enqueue(Event.Scroll(-3f)); break; }
					if (mb.ButtonIndex == G.MouseButton.WheelDown && mb.Pressed) { s_Scroll.y -= 1f; s_GuiEvents.Enqueue(Event.Scroll(3f)); break; }
					int idx = mb.ButtonIndex switch { G.MouseButton.Left => 0, G.MouseButton.Right => 1, G.MouseButton.Middle => 2, G.MouseButton.Xbutton1 => 3, G.MouseButton.Xbutton2 => 4, _ => -1 };
					if (idx >= 0) { SetKey(KeyCode.Mouse0 + idx, mb.Pressed); s_GuiEvents.Enqueue(Event.FromMouse(mb.Pressed ? EventType.MouseDown : EventType.MouseUp, idx, mb.Position, mb.DoubleClick ? 2 : 1)); }
					SetMouse(mb.Position);
					break;
				}
				case G.InputEventMouseMotion mm:
				{
					// Unity mouse axis delta: pixels, +y up
					s_MouseDelta += new Vector2(mm.ScreenRelative.X, -mm.ScreenRelative.Y);
					SetMouse(mm.Position);
					if (s_Held.Contains(KeyCode.Mouse0) || s_Held.Contains(KeyCode.Mouse1) || s_Held.Contains(KeyCode.Mouse2)) s_GuiEvents.Enqueue(Event.FromMouse(EventType.MouseDrag, s_Held.Contains(KeyCode.Mouse0) ? 0 : s_Held.Contains(KeyCode.Mouse1) ? 1 : 2, mm.Position, 0, mm.Relative));
					else s_GuiEvents.Enqueue(Event.FromMouse(EventType.MouseMove, 0, mm.Position, 0, mm.Relative));
					break;
				}
			}
		}
		static void SetMouse(G.Vector2 p) => s_MousePos = new Vector3(p.X, Screen.height - p.Y, 0f);
		static void SetKey(KeyCode k, bool down) { if (down) { if (s_Held.Add(k)) s_Down.Add(k); } else if (s_Held.Remove(k)) s_Up.Add(k); }
		/// called at the start of a frame (before Update): publish accumulated input
		internal static void BeginFrame() { s_MouseDeltaFrame = s_MouseDelta; s_MouseDelta = Vector2.zero; s_ScrollFrame = s_Scroll; s_Scroll = Vector2.zero; s_InputStringFrame = s_InputString; s_InputString = ""; }
		internal static void EndFrame() { s_Down.Clear(); s_Up.Clear(); }
	}
	public enum IMECompositionMode { Auto = 0, On = 1, Off = 2 }

	// ---------------------------------------------------------------- audio
	public enum AudioRolloffMode { Logarithmic = 0, Linear = 1, Custom = 2 }
	public enum AudioVelocityUpdateMode { Auto = 0, Fixed = 1, Dynamic = 2 }
	public class AudioSource : Behaviour
	{
		internal G.Node m_Player; // AudioStreamPlayer3D or AudioStreamPlayer
		AudioClip m_Clip;
		float m_Volume = 1f, m_Pitch = 1f;
		public AudioClip clip { get => m_Clip; set { m_Clip = value; } }
		public float volume { get => m_Volume; set { m_Volume = Mathf.Clamp01(value); AudioBridge.Apply(this); } }
		public float pitch { get => m_Pitch; set { m_Pitch = value; AudioBridge.Apply(this); } }
		public bool loop { get; set; }
		public bool mute { get => m_Mute; set { m_Mute = value; AudioBridge.Apply(this); } }
		bool m_Mute;
		public bool playOnAwake { get; set; } = true;
		public float minDistance { get; set; } = 1f;
		public float maxDistance { get; set; } = 500f;
		public AudioRolloffMode rolloffMode { get; set; }
		public float panLevel { get; set; } = 1f;  // 0 = 2D, 1 = 3D (Unity 3.x/4.x)
		internal AnimationCurve m_RolloffCurve;   // serialized rolloffCustomCurve (used when rolloffMode == Custom)
		public float spatialBlend { get => panLevel; set => panLevel = value; }
		public float pan { get; set; }
		public float spread { get; set; }
		public float dopplerLevel { get; set; } = 1f;
		public int priority { get; set; } = 128;
		public bool bypassEffects { get; set; }
		public bool ignoreListenerVolume { get; set; }
		public bool ignoreListenerPause { get; set; }
		public AudioVelocityUpdateMode velocityUpdateMode { get; set; }
		public float time { get => AudioBridge.GetTime(this); set => AudioBridge.Seek(this, value); }
		public int timeSamples { get => (int)(time * 44100); set => time = value / 44100f; }
		public bool isPlaying => AudioBridge.IsPlaying(this);
		public void Play() => AudioBridge.Play(this, m_Clip, 0f);
		public void Play(ulong delay) => AudioBridge.Play(this, m_Clip, delay / 44100f);
		public void PlayDelayed(float delay) => AudioBridge.Play(this, m_Clip, delay);
		public void PlayScheduled(double time) => Play();
		public void Stop() => AudioBridge.Stop(this);
		public void Pause() => AudioBridge.Pause(this, true);
		public void UnPause() => AudioBridge.Pause(this, false);
		public void PlayOneShot(AudioClip clip) => PlayOneShot(clip, 1f);
		public void PlayOneShot(AudioClip clip, float volumeScale) => AudioBridge.OneShot(this, clip, volumeScale);
		public static void PlayClipAtPoint(AudioClip clip, Vector3 position) => PlayClipAtPoint(clip, position, 1f);
		public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume)
		{
			var go = new GameObject("One shot audio"); go.transform.position = position;
			var s = go.AddComponent<AudioSource>(); s.clip = clip; s.volume = volume; s.Play();
			Object.Destroy(go, clip != null ? clip.length * Math.Max(Time.timeScale, 0.01f) : 0f);
		}
		public void GetOutputData(float[] samples, int channel) { }
		public void GetSpectrumData(float[] samples, int channel, FFTWindow window) { }
		internal override void OnActiveChanged(bool active) { if (!active) Stop(); }
	}
	public enum FFTWindow { Rectangular, Triangle, Hamming, Hanning, Blackman, BlackmanHarris }
	/// Unity 4 AudioLowPassFilter. On an AudioSource's object it filters that source; `ClientNetPlayer` adds it to the
	/// camera that carries the AudioListener (flashbang/contusion muffle), which filters the whole mix: one low-pass on the
	/// Master bus. `lowpassResonaceQ` has no Godot counterpart (Godot's filter exposes 0..1 resonance) and is not mapped.
	public class AudioLowPassFilter : Behaviour
	{
		public float cutoffFrequency { get; set; } = 5000f;
		public float lowpassResonaceQ { get; set; } = 1f;
	}
	public class AudioHighPassFilter : Behaviour { public float cutoffFrequency { get; set; } = 5000f; }
	/// Unity 4 reverb presets: the serialized m_Room/m_DecayTime/... already hold the preset's values, so the fields are what
	/// the zone drives (preset 27 = User).
	public enum AudioReverbPreset { Off = 0, Generic = 1, PaddedCell = 2, Room = 3, Bathroom = 4, Livingroom = 5, Stoneroom = 6, Auditorium = 7, Concerthall = 8, Cave = 9, Arena = 10, Hangar = 11, CarpetedHallway = 12, Hallway = 13, StoneCorridor = 14, Alley = 15, Forest = 16, City = 17, Mountains = 18, Quarry = 19, Plain = 20, ParkingLot = 21, SewerPipe = 22, Underwater = 23, Drugged = 24, Dizzy = 25, Psychotic = 26, User = 27 }
	public class AudioReverbZone : Behaviour
	{
		public AudioReverbPreset reverbPreset { get; set; } = AudioReverbPreset.User;
		public float minDistance { get; set; } = 10f;
		public float maxDistance { get; set; } = 15f;
		public float room { get; set; } = -1000f;
		public float roomHF { get; set; } = -100f;
		public float roomLF { get; set; }
		public float decayTime { get; set; } = 1.49f;
		public float decayHFRatio { get; set; } = 0.83f;
		public float reflections { get; set; } = -2602f;
		public float reflectionsDelay { get; set; }
		public float reverb { get; set; } = 200f;
		public float reverbDelay { get; set; } = 0.011f;
		public float hfReference { get; set; } = 5000f;
		public float lfReference { get; set; } = 250f;
		public float diffusion { get; set; } = 100f;
		public float density { get; set; } = 100f;
		public float roomRolloffFactor { get; set; }
	}
	public class AudioReverbFilter : Behaviour { public AudioReverbPreset reverbPreset { get; set; } = AudioReverbPreset.User; }
	public class AudioEchoFilter : Behaviour { }

	internal static class AudioBridge
	{
		// ------------------------------------------------------------ reverb zones
		// Unity's AudioReverbZone is evaluated around the AudioListener: full strength inside minDistance, faded out at
		// maxDistance (linear in between), blended over the default (dry) reverb. Godot has no per-source reverb, so all
		// players are routed through one bus carrying an AudioEffectReverb whose parameters follow the strongest zone.
		internal const string ReverbBus = "Reverb";
		static G.AudioEffectReverb s_Reverb;
		static bool s_BusTried;
		static readonly List<AudioReverbZone> s_Zones = new();
		static readonly List<AudioSource> s_Attenuated = new();   // 3D players the engine does not attenuate (Linear/Custom rolloff)
		// ------------------------------------------------------------ listener low-pass (AudioLowPassFilter on the listener)
		static readonly List<AudioLowPassFilter> s_Filters = new();
		static G.AudioEffectLowPassFilter s_LowPass;
		static int s_LowPassIdx = -1; static bool s_LowPassOn;
		// ------------------------------------------------------------ AudioListener.pause
		static readonly HashSet<G.Node> s_Players = new(), s_UserPaused = new();
		internal static void Track(G.Node p) { if (p != null) s_Players.Add(p); }
		internal static void SetGlobalPause(bool paused)
		{
			foreach (var p in s_Players.ToArray())
			{
				if (p == null || !G.GodotObject.IsInstanceValid(p)) { s_Players.Remove(p); continue; }
				bool user = s_UserPaused.Contains(p);
				if (p is G.AudioStreamPlayer3D a3) a3.StreamPaused = paused || user;
				else if (p is G.AudioStreamPlayer a2) a2.StreamPaused = paused || user;
			}
		}
		internal static void NoteFilter(AudioLowPassFilter f) { if (!s_Filters.Contains(f)) s_Filters.Add(f); }
		internal static void ForgetFilter(AudioLowPassFilter f) => s_Filters.Remove(f);
		/// Unity's AudioLowPassFilter on a GameObject that also has an AudioSource filters only that source; on any other
		/// object (the camera with the AudioListener, as ClientNetPlayer.Contusion does) it filters the whole mix. A
		/// per-source filter gets its own bus with one low-pass; the listener case stays on the Master bus.
		static readonly Dictionary<AudioSource, (string bus, G.AudioEffectLowPassFilter fx)> s_SourceLP = new();
		static int s_SourceBusCount;
		static (string bus, G.AudioEffectLowPassFilter fx) EnsureSourceBus(AudioSource src)
		{
			if (s_SourceLP.TryGetValue(src, out var b)) return b;
			string name = "cw_lp" + (++s_SourceBusCount);
			int idx = G.AudioServer.BusCount;
			G.AudioServer.AddBus(idx);
			G.AudioServer.SetBusName(idx, name);
			G.AudioServer.SetBusSend(idx, ReverbBusOrMaster(src));
			var fx = new G.AudioEffectLowPassFilter { CutoffHz = 22000f };
			G.AudioServer.AddBusEffect(idx, fx, 0);
			s_SourceLP[src] = b = (name, fx);
			return b;
		}
		static string ReverbBusOrMaster(AudioSource s) => !s.bypassEffects && s_Zones.Count > 0 && EnsureBus() ? ReverbBus : "Master";
		internal static void SyncFilters()
		{
			float cutoff = 0f; bool any = false;
			var perSource = new Dictionary<AudioSource, float>();
			for (int i = s_Filters.Count - 1; i >= 0; i--)
			{
				var f = s_Filters[i];
				if (f == null || f.m_Destroyed) { s_Filters.RemoveAt(i); continue; }
				if (!f.enabled || !f.gameObject.activeInHierarchy) continue;
				var src = f.gameObject.GetComponent<AudioSource>();
				if (src != null)
				{
					perSource[src] = perSource.TryGetValue(src, out var c) ? Mathf.Min(c, f.cutoffFrequency) : f.cutoffFrequency;
					continue;
				}
				cutoff = any ? Mathf.Min(cutoff, f.cutoffFrequency) : f.cutoffFrequency; any = true;   // in series
			}
			// per-source buses: cutoff follows the filter; the source's player is moved onto it (also after a late add)
			foreach (var kv in s_SourceLP.ToArray())
			{
				var src = kv.Key;
				if (src == null || src.m_Destroyed) { s_SourceLP.Remove(src); continue; }
				bool on = perSource.TryGetValue(src, out var c);
				if (kv.Value.fx.CutoffHz != (on ? Mathf.Clamp(c, 20f, 22000f) : 22000f)) kv.Value.fx.CutoffHz = on ? Mathf.Clamp(c, 20f, 22000f) : 22000f;
				if (on && src.m_Player != null && G.GodotObject.IsInstanceValid(src.m_Player))
				{
					if (src.m_Player is G.AudioStreamPlayer3D p3 && p3.Bus != kv.Value.bus) p3.Bus = kv.Value.bus;
					else if (src.m_Player is G.AudioStreamPlayer p2 && p2.Bus != kv.Value.bus) p2.Bus = kv.Value.bus;
				}
			}
			foreach (var src in perSource.Keys) if (!s_SourceLP.ContainsKey(src)) EnsureSourceBus(src);
			if (!any && s_LowPass == null) return;
			if (s_LowPass == null)
			{
				s_LowPass = new G.AudioEffectLowPassFilter(); s_LowPassIdx = G.AudioServer.GetBusEffectCount(0);
				G.AudioServer.AddBusEffect(0, s_LowPass, s_LowPassIdx);
			}
			if (any && s_LowPass.CutoffHz != cutoff) s_LowPass.CutoffHz = Mathf.Clamp(cutoff, 20f, 22000f);
			if (any != s_LowPassOn) { s_LowPassOn = any; G.AudioServer.SetBusEffectEnabled(0, s_LowPassIdx, any); }
		}
		/// Unity Linear/Custom rolloff: no Godot attenuation model covers them, so the volume is computed here each frame.
		internal static void SyncRolloff()
		{
			var listener = AudioListener.s_Current;
			if (s_Attenuated.Count == 0 || listener == null) return;
			var lp = listener.transform.position;
			for (int i = s_Attenuated.Count - 1; i >= 0; i--)
			{
				var s = s_Attenuated[i];
				if (s == null || s.m_Destroyed) { s_Attenuated.RemoveAt(i); continue; }
				if (s.panLevel <= 0f || s.rolloffMode == AudioRolloffMode.Logarithmic) continue;
				if (s.m_Player is not G.AudioStreamPlayer3D p3 || !G.GodotObject.IsInstanceValid(p3)) continue;
				float d = Vector3.Distance(lp, s.transform.position);
				float gain;
				if (s.rolloffMode == AudioRolloffMode.Linear)
					gain = s.maxDistance > s.minDistance ? Mathf.Clamp01(1f - (d - s.minDistance) / (s.maxDistance - s.minDistance)) : (d <= s.minDistance ? 1f : 0f);
				else
					gain = s.m_RolloffCurve != null ? Mathf.Clamp01(s.m_RolloffCurve.Evaluate(Mathf.Clamp01(d / Mathf.Max(s.maxDistance, 1e-4f)))) : 1f;
				p3.VolumeDb = s.mute || s.volume <= 0f ? -80f : G.Mathf.LinearToDb(Math.Max(1e-4f, s.volume * gain));
			}
		}
		internal static void AddZone(AudioReverbZone z) { if (!s_Zones.Contains(z)) s_Zones.Add(z); }
		internal static void RemoveZone(AudioReverbZone z) => s_Zones.Remove(z);
		static bool EnsureBus()
		{
			if (s_Reverb != null && G.GodotObject.IsInstanceValid(s_Reverb)) return true;
			if (s_BusTried) return s_Reverb != null;
			s_BusTried = true;
			var bus = G.AudioServer.BusCount;
			G.AudioServer.AddBus(bus);
			G.AudioServer.SetBusName(bus, ReverbBus);
			G.AudioServer.SetBusSend(bus, "Master");
			s_Reverb = new G.AudioEffectReverb { Wet = 0f, Dry = 1f };
			G.AudioServer.AddBusEffect(bus, s_Reverb, 0);
			return true;
		}
		internal static string BusFor(AudioSource s)
		{
			if (s.bypassEffects) return "Master";
			var lp = s.gameObject.GetComponent<AudioLowPassFilter>();
			if (lp != null && lp.enabled && lp.gameObject.activeInHierarchy) return EnsureSourceBus(s).bus;
			if (s_Zones.Count == 0) return "Master";
			EnsureBus();   // the bus must exist before a player names it
			return ReverbBus;
		}
		internal static void SyncZones()
		{
			if (s_Zones.Count == 0) return;
			if (!EnsureBus()) return;
			var listener = AudioListener.s_Current;
			var p = listener != null ? listener.transform.position : Vector3.zero;
			float mix = 0f; AudioReverbZone best = null;
			foreach (var z in s_Zones)
			{
				if (z == null || z.m_Destroyed || !z.m_Enabled || !z.gameObject.activeInHierarchy) continue;
				float d = Vector3.Distance(p, z.transform.position);
				float m = z.maxDistance > z.minDistance ? Mathf.Clamp01((z.maxDistance - d) / (z.maxDistance - z.minDistance)) : (d <= z.minDistance ? 1f : 0f);
				if (m > mix) { mix = m; best = z; }
			}
			if (best == null) { s_Reverb.Wet = 0f; s_Reverb.Dry = 1f; return; }
			// Mapping (Godot's reverb is a different engine, so this is an approximation, not Unity's numbers):
			//   wet        <- Unity "reverb" level (dB, -10000..2000) as a linear gain, scaled by the zone mix
			//   dry        <- 1 (Unity's reverb is added to the dry signal)
			//   predelay   <- reverbDelay (the late-reverb delay, in seconds)
			//   room_size  <- decayTime over 4 s (Godot has no decay-time control; it sets the tail length)
			//   damping    <- 1 - decayHFRatio (higher ratio = less high-frequency absorption)
			//   room/roomHF/reflections/diffusion/density/hf/lfReference have no Godot equivalent.
			s_Reverb.Wet = Mathf.Clamp01(Mathf.Pow(10f, best.reverb / 20f)) * mix;
			s_Reverb.Dry = 1f;
			s_Reverb.PredelayMsec = Mathf.Max(0f, best.reverbDelay * 1000f);
			s_Reverb.RoomSize = Mathf.Clamp01(best.decayTime / 4f);
			s_Reverb.Damping = Mathf.Clamp01(1f - best.decayHFRatio);
		}

		static G.Node Ensure(AudioSource s)
		{
			bool want3d = s.panLevel > 0f;
			if (s.m_Player != null && G.GodotObject.IsInstanceValid(s.m_Player) && (s.m_Player is G.AudioStreamPlayer3D) == want3d) return s.m_Player;
			if (s.m_Player != null && G.GodotObject.IsInstanceValid(s.m_Player)) s.m_Player.QueueFree();
			G.Node p;
			if (want3d)
			{
				// Unity logarithmic rolloff: gain = minDistance / distance (clamped to 1) -> Godot inverse-distance with unit_size = minDistance.
				// Linear and Custom rolloff have no Godot attenuation model: the engine attenuation is off and SyncRolloff applies
				// the Unity curve every frame.
				var p3 = new G.AudioStreamPlayer3D { UnitSize = Math.Max(0.01f, s.minDistance), MaxDistance = s.maxDistance, AttenuationModel = s.rolloffMode == AudioRolloffMode.Logarithmic ? G.AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance : G.AudioStreamPlayer3D.AttenuationModelEnum.Disabled, DopplerTracking = s.dopplerLevel > 0f ? G.AudioStreamPlayer3D.DopplerTrackingEnum.IdleStep : G.AudioStreamPlayer3D.DopplerTrackingEnum.Disabled };
				p = p3;
				if (!s_Attenuated.Contains(s)) s_Attenuated.Add(s);
			}
			else p = new G.AudioStreamPlayer();
			s.m_Player = p;
			SceneBridge.EnsureNode(s.transform).AddChild(p);
			Track(p);
			if (AudioListener.pause) { if (p is G.AudioStreamPlayer3D q3) q3.StreamPaused = true; else if (p is G.AudioStreamPlayer q2) q2.StreamPaused = true; }
			return p;
		}
		internal static void Apply(AudioSource s)
		{
			if (s.m_Player == null || !G.GodotObject.IsInstanceValid(s.m_Player)) return;
			float db = s.mute || s.volume <= 0f ? -80f : G.Mathf.LinearToDb(s.volume);
			string bus = BusFor(s);
			if (s.m_Player is G.AudioStreamPlayer3D p3) { p3.VolumeDb = db; p3.PitchScale = Math.Max(0.01f, s.pitch); p3.Bus = bus; }
			else if (s.m_Player is G.AudioStreamPlayer p2) { p2.VolumeDb = db; p2.PitchScale = Math.Max(0.01f, s.pitch); p2.Bus = bus; }
		}
		internal static int Plays, NullClips; internal static readonly HashSet<string> NullNames = new();
		internal static void Play(AudioSource s, AudioClip clip, float delay)
		{
			Plays++;
			if (clip?.m_Stream == null) { NullClips++; NullNames.Add(clip == null ? "<no clip> on " + s.gameObject.name : clip.name); return; }
			var p = Ensure(s);
			var stream = clip.m_Stream;
			if (stream is G.AudioStreamOggVorbis ogg) { ogg = (G.AudioStreamOggVorbis)ogg.Duplicate(); ogg.Loop = s.loop; stream = ogg; }
			else if (stream is G.AudioStreamWav wav) { wav = (G.AudioStreamWav)wav.Duplicate(); wav.LoopMode = s.loop ? G.AudioStreamWav.LoopModeEnum.Forward : G.AudioStreamWav.LoopModeEnum.Disabled; stream = wav; }
			if (p is G.AudioStreamPlayer3D p3) { p3.Stream = stream; Apply(s); p3.Play(); }
			else if (p is G.AudioStreamPlayer p2) { p2.Stream = stream; Apply(s); p2.Play(); }
		}
		internal static void OneShot(AudioSource s, AudioClip clip, float scale)
		{
			Plays++;
			if (clip?.m_Stream == null) { NullClips++; NullNames.Add(clip == null ? "<no clip> on " + s.gameObject.name : clip.name); return; }
			var host = SceneBridge.EnsureNode(s.transform);
			G.Node p;
			float db = s.mute ? -80f : G.Mathf.LinearToDb(Math.Max(1e-4f, s.volume * scale));
			string bus = BusFor(s);
			if (s.panLevel > 0f) { var p3 = new G.AudioStreamPlayer3D { Stream = clip.m_Stream, UnitSize = Math.Max(0.01f, s.minDistance), MaxDistance = s.maxDistance, VolumeDb = db, PitchScale = Math.Max(0.01f, s.pitch), Bus = bus, DopplerTracking = s.dopplerLevel > 0f ? G.AudioStreamPlayer3D.DopplerTrackingEnum.IdleStep : G.AudioStreamPlayer3D.DopplerTrackingEnum.Disabled }; p = p3; host.AddChild(p3); p3.Finished += p3.QueueFree; p3.Play(); }
			else { var p2 = new G.AudioStreamPlayer { Stream = clip.m_Stream, VolumeDb = db, PitchScale = Math.Max(0.01f, s.pitch), Bus = bus }; p = p2; host.AddChild(p2); p2.Finished += p2.QueueFree; p2.Play(); }
		}
		internal static void Stop(AudioSource s) { if (s.m_Player is G.AudioStreamPlayer3D p3 && G.GodotObject.IsInstanceValid(p3)) p3.Stop(); else if (s.m_Player is G.AudioStreamPlayer p2 && G.GodotObject.IsInstanceValid(p2)) p2.Stop(); }
		internal static void Pause(AudioSource s, bool pause)
		{
			var p = s.m_Player;
			if (p == null || !G.GodotObject.IsInstanceValid(p)) return;
			if (pause) s_UserPaused.Add(p); else s_UserPaused.Remove(p);
			bool paused = pause || AudioListener.pause;
			if (p is G.AudioStreamPlayer3D p3) p3.StreamPaused = paused; else if (p is G.AudioStreamPlayer p2) p2.StreamPaused = paused;
		}
		internal static bool IsPlaying(AudioSource s) => s.m_Player is G.AudioStreamPlayer3D p3 && G.GodotObject.IsInstanceValid(p3) ? p3.Playing : s.m_Player is G.AudioStreamPlayer p2 && G.GodotObject.IsInstanceValid(p2) && p2.Playing;
		internal static float GetTime(AudioSource s) => s.m_Player is G.AudioStreamPlayer3D p3 && G.GodotObject.IsInstanceValid(p3) ? p3.GetPlaybackPosition() : s.m_Player is G.AudioStreamPlayer p2 && G.GodotObject.IsInstanceValid(p2) ? p2.GetPlaybackPosition() : 0f;
		internal static void Seek(AudioSource s, float t) { if (s.m_Player is G.AudioStreamPlayer3D p3 && G.GodotObject.IsInstanceValid(p3)) p3.Seek(t); else if (s.m_Player is G.AudioStreamPlayer p2 && G.GodotObject.IsInstanceValid(p2)) p2.Seek(t); }
	}
}
