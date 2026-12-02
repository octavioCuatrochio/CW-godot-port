using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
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
		// REWRITE 2.2: every 3D player (source players and one-shots) gets Unity 4's rolloff as its volume; Godot's own
		// attenuation is off (its inverse model caps at +3 dB inside unit_size, cuts to silence past max_distance and adds
		// a distance low-pass, none of which Unity 4 does)
		sealed class Player3D { public G.AudioStreamPlayer3D p; public AudioSource s; public float scale; public float db = float.NaN; }
		static readonly List<Player3D> s_3D = new();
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
		static readonly Dictionary<AudioSource, float> s_PerSource = new();
		static readonly List<KeyValuePair<AudioSource, (string bus, G.AudioEffectLowPassFilter fx)>> s_LPSnap = new();
		internal static void SyncFilters()
		{
			float cutoff = 0f; bool any = false;
			var perSource = s_PerSource; perSource.Clear();   // HOTSPOTS H24: reused (same insertion order after Clear)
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
			var lp = s_LPSnap; lp.Clear(); lp.AddRange(s_SourceLP);   // HOTSPOTS H24: snapshot in a reused list
			foreach (var kv in lp)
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
		/// Unity 4 distance rolloff of a 3D source, at the AudioListener (1 when there is none):
		///   Logarithmic: minDistance / distance inside minDistance..maxDistance (1 closer; held at its maxDistance value beyond)
		///   Linear: 1 at minDistance falling to 0 at maxDistance; Custom: the source's rolloff curve over distance / maxDistance
		internal static float Gain(AudioSource s)
		{
			var listener = AudioListener.s_Current;
			if (listener == null) return 1f;
			float d = Vector3.Distance(listener.transform.position, s.transform.position);
			switch (s.rolloffMode)
			{
				case AudioRolloffMode.Logarithmic: { float dd = Mathf.Min(d, s.maxDistance); return dd <= s.minDistance ? 1f : s.minDistance / dd; }
				case AudioRolloffMode.Linear:
					return s.maxDistance > s.minDistance ? Mathf.Clamp01(1f - (d - s.minDistance) / (s.maxDistance - s.minDistance)) : (d <= s.minDistance ? 1f : 0f);
				default:
					return s.m_RolloffCurve != null ? Mathf.Clamp01(s.m_RolloffCurve.Evaluate(Mathf.Clamp01(d / Mathf.Max(s.maxDistance, 1e-4f)))) : 1f;
			}
		}
		static float Db3D(AudioSource s, float scale) => s.mute || s.volume * scale <= 0f ? -80f : G.Mathf.LinearToDb(Math.Max(1e-4f, s.volume * scale * Gain(s)));
		static void Add3D(G.AudioStreamPlayer3D p, AudioSource s, float scale) { var e = new Player3D { p = p, s = s, scale = scale }; e.db = Db3D(s, scale); p.VolumeDb = e.db; s_3D.Add(e); }
		/// the 3D players' Unity rolloff, written when it changes (listener or source moved, volume changed)
		internal static void SyncRolloff()
		{
			for (int i = s_3D.Count - 1; i >= 0; i--)
			{
				var e = s_3D[i];
				if (e.s == null || e.s.m_Destroyed || !G.GodotObject.IsInstanceValid(e.p) || (e.s.m_Player != e.p && !e.p.Playing)) { s_3D.RemoveAt(i); continue; }
				float db = Db3D(e.s, e.scale);
				if (db != e.db) { e.db = db; e.p.VolumeDb = db; }
			}
		}
		/// Godot hears 3D players through an audio-listener viewport: the camera stack's viewport (ImageEffects.Screen) gets
		/// an AudioListener3D posed like the Unity AudioListener component (Unity faces +Z, Godot nodes -Z)
		static G.AudioListener3D s_Listener;
		static readonly G.Basis s_FlipY = CW.Port.UnitySpace.LookFlip;
		internal static void SyncListener()
		{
			var screen = ImageEffects.Screen;
			if (screen == null || !G.GodotObject.IsInstanceValid(screen)) return;
			if (s_Listener == null || !G.GodotObject.IsInstanceValid(s_Listener))
			{
				s_Listener = new G.AudioListener3D { Name = "UnityAudioListener" };
				screen.AddChild(s_Listener);
				screen.AudioListenerEnable3D = true;
				s_Listener.MakeCurrent();
			}
			var l = AudioListener.s_Current;
			if (l == null) return;   // Unity without an AudioListener: the last pose stays
			var t = l.transform;
			var xf = new G.Transform3D(new G.Basis(t.GodotRotation.Normalized()) * s_FlipY, t.GodotPosition);
			if (CW.Port.RenderCache.Changed(s_Listener, "xf", xf)) s_Listener.GlobalTransform = xf;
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
			if (best == null) { SetReverb(0f, s_Reverb.PredelayMsec, s_Reverb.RoomSize, s_Reverb.Damping); return; }
			// Mapping (Godot's reverb is a different engine, so this is an approximation, not Unity's numbers):
			//   wet        <- Unity "reverb" level (dB, -10000..2000) as a linear gain, scaled by the zone mix
			//   dry        <- 1 (Unity's reverb is added to the dry signal)
			//   predelay   <- reverbDelay (the late-reverb delay, in seconds)
			//   room_size  <- decayTime over 4 s (Godot has no decay-time control; it sets the tail length)
			//   damping    <- 1 - decayHFRatio (higher ratio = less high-frequency absorption)
			//   room/roomHF/reflections/diffusion/density/hf/lfReference have no Godot equivalent.
			SetReverb(Mathf.Clamp01(Mathf.Pow(10f, best.reverb / 20f)) * mix, Mathf.Max(0f, best.reverbDelay * 1000f), Mathf.Clamp01(best.decayTime / 4f), Mathf.Clamp01(1f - best.decayHFRatio));
		}
		/// reverb parameters written on change (REWRITE 2.2)
		static void SetReverb(float wet, float predelay, float room, float damping)
		{
			if (s_Reverb.Wet != wet) s_Reverb.Wet = wet;
			if (s_Reverb.Dry != 1f) s_Reverb.Dry = 1f;
			if (s_Reverb.PredelayMsec != predelay) s_Reverb.PredelayMsec = predelay;
			if (s_Reverb.RoomSize != room) s_Reverb.RoomSize = room;
			if (s_Reverb.Damping != damping) s_Reverb.Damping = damping;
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
				var p3 = new G.AudioStreamPlayer3D { AttenuationModel = G.AudioStreamPlayer3D.AttenuationModelEnum.Disabled, DopplerTracking = s.dopplerLevel > 0f ? G.AudioStreamPlayer3D.DopplerTrackingEnum.IdleStep : G.AudioStreamPlayer3D.DopplerTrackingEnum.Disabled };
				p = p3;
				Add3D(p3, s, 1f);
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
			if (s.m_Player is G.AudioStreamPlayer3D p3) { var e = s_3D.Find(x => x.p == p3); db = Db3D(s, 1f); if (e != null) e.db = db; p3.VolumeDb = db; p3.PitchScale = Math.Max(0.01f, s.pitch); p3.Bus = bus; }
			else if (s.m_Player is G.AudioStreamPlayer p2) { p2.VolumeDb = db; p2.PitchScale = Math.Max(0.01f, s.pitch); p2.Bus = bus; }
		}
		internal static int Plays, NullClips; internal static readonly HashSet<string> NullNames = new();
		internal static void Play(AudioSource s, AudioClip clip, float delay)
		{
			Plays++;
			if (CW.CWBoot.Dedicated) return;   // HOTSPOTS S07: a dedicated server plays nothing (a node and a stream copy per sound)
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
			if (CW.CWBoot.Dedicated) return;   // HOTSPOTS S07
			if (clip?.m_Stream == null) { NullClips++; NullNames.Add(clip == null ? "<no clip> on " + s.gameObject.name : clip.name); return; }
			var host = SceneBridge.EnsureNode(s.transform);
			G.Node p;
			float db = s.mute ? -80f : G.Mathf.LinearToDb(Math.Max(1e-4f, s.volume * scale));
			string bus = BusFor(s);
			if (s.panLevel > 0f) { var p3 = new G.AudioStreamPlayer3D { Stream = clip.m_Stream, AttenuationModel = G.AudioStreamPlayer3D.AttenuationModelEnum.Disabled, PitchScale = Math.Max(0.01f, s.pitch), Bus = bus, DopplerTracking = s.dopplerLevel > 0f ? G.AudioStreamPlayer3D.DopplerTrackingEnum.IdleStep : G.AudioStreamPlayer3D.DopplerTrackingEnum.Disabled }; p = p3; host.AddChild(p3); Add3D(p3, s, scale); p3.Finished += p3.QueueFree; p3.Play(); }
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
