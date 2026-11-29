using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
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
			Object.Destroy(go, clip != null ? clip.length * Math.Max(CW.Port.GameTime.timeScale, 0.01f) : 0f);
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
}
