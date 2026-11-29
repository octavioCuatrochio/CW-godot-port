using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public sealed class AudioClip : Object
	{
		internal Godot.AudioStream m_Stream;
		// Unity 4 lets scripts read and rewrite a clip's PCM (WinterScript builds the snow footstep variants from the normal
		// ones). Godot exposes no decode call, so the samples are mixed out of an AudioStreamPlayback once and kept; SetData
		// rebuilds the clip as an AudioStreamWav so the next Play() uses the edited samples.
		internal float[] m_Pcm;          // interleaved, m_Channels per frame
		internal int m_Channels = 2, m_Rate = 44100;
		internal Godot.AudioStreamWav m_Wav;
		internal AudioClip(Godot.AudioStream s, string name) { m_Stream = s; this.name = name; }
		public float length => m_Stream != null ? (float)m_Stream.GetLength() : 0f;
		public int samples => m_Pcm != null ? m_Pcm.Length / Math.Max(1, m_Channels) : (int)(length * frequency);
		public int channels => m_Pcm != null ? m_Channels : 2;
		public int frequency => m_Pcm != null ? m_Rate : 44100;
		public bool isReadyToPlay => true;
		public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool _3D, bool stream)
			=> new AudioClip(null, name) { m_Pcm = new float[Math.Max(0, lengthSamples) * Math.Max(1, channels)], m_Channels = Math.Max(1, channels), m_Rate = frequency > 0 ? frequency : 44100 };
		bool Decode()
		{
			if (m_Pcm != null) return true;
			try
			{
				var floats = new List<float>();
				if (m_Stream is Godot.AudioStreamWav wav && wav.Data is { Length: > 0 } bytes)
				{
					m_Rate = wav.MixRate > 0 ? wav.MixRate : 44100; m_Channels = wav.Stereo ? 2 : 1;
					if (wav.Format == Godot.AudioStreamWav.FormatEnum.Format8Bits)
						for (int i = 0; i < bytes.Length; i++) floats.Add((bytes[i] - 128) / 128f);
					else if (wav.Format == Godot.AudioStreamWav.FormatEnum.Format16Bits)
						for (int i = 0; i + 1 < bytes.Length; i += 2) floats.Add(BitConverter.ToInt16(bytes, i) / 32768f);
					else return false;   // IMA-ADPCM/QOA: not needed by the game's clips
				}
				else if (m_Stream != null)
				{
					m_Rate = 44100; m_Channels = 2;   // Godot mixes AudioStreamPlayback as stereo at the stream's rate (44.1k for the game's Ogg files)
					var pb = m_Stream.InstantiatePlayback();
					pb.Start(0);
					int guard = (int)Math.Max(1, m_Stream.GetLength() * m_Rate) + 4096;
					for (int got = 0; got < guard; )
					{
						var chunk = pb.MixAudio(1f, 4096);
						if (chunk == null || chunk.Length == 0) break;
						foreach (var v in chunk) { floats.Add(v.X); floats.Add(v.Y); }
						got += chunk.Length;
					}
					pb.Stop();
				}
				if (floats.Count == 0) return false;
				m_Pcm = floats.ToArray();
				return true;
			}
			catch (Exception ex) { Log.Warning($"[audio] GetData failed for '{name}': {ex.Message}"); return false; }
		}
		/// Unity: data gets samples*channels interleaved floats starting at offsetSamples frames. Returns false when the clip
		/// has no samples (Unity's GetData returns false on failure).
		public bool GetData(float[] data, int offsetSamples)
		{
			if (data == null) return false;
			if (!Decode()) return false;
			int ch = Math.Max(1, m_Channels), start = Math.Max(0, offsetSamples) * ch;
			int n = 0;
			for (; n < data.Length && start + n < m_Pcm.Length; n++) data[n] = m_Pcm[start + n];
			for (; n < data.Length; n++) data[n] = 0f;
			return true;
		}
		/// Unity: replaces the samples at offsetSamples. Only clips whose PCM we have (GetData succeeded / AudioClip.Create) can
		/// be edited; the clip then plays the edited data on its next Play().
		public void SetData(float[] data, int offsetSamples)
		{
			if (data == null || m_Pcm == null) return;
			int ch = Math.Max(1, m_Channels), start = Math.Max(0, offsetSamples) * ch;
			for (int i = 0; i < data.Length && start + i < m_Pcm.Length; i++) m_Pcm[start + i] = data[i];
			int frames = m_Pcm.Length / ch;
			var bytes = new byte[frames * ch * 2];
			for (int i = 0; i < m_Pcm.Length; i++) { short s = (short)Math.Max(-32768f, Math.Min(32767f, m_Pcm[i] * 32767f)); bytes[i * 2] = (byte)(s & 0xff); bytes[i * 2 + 1] = (byte)((s >> 8) & 0xff); }
			m_Wav = new Godot.AudioStreamWav { Data = bytes, MixRate = m_Rate, Stereo = ch == 2, Format = Godot.AudioStreamWav.FormatEnum.Format16Bits };
			m_Stream = m_Wav;   // the next Play() uses the edited samples (Unity: sources already playing keep their buffer)
		}
	}

	public sealed class Font : Object
	{
		internal Godot.Font m_Godot;
		internal int m_NativeSize;   // Unity Font asset m_FontSize (used when a style's fontSize is 0)
		public Material material { get; set; }
		public bool HasCharacter(char c) => m_Godot?.HasChar(c) ?? true;
		public void RequestCharactersInTexture(string characters, int size = 0, FontStyle style = FontStyle.Normal) { }
	}
	public enum FontStyle { Normal = 0, Bold = 1, Italic = 2, BoldAndItalic = 3 }

	public sealed class TextAsset : Object
	{
		internal string m_Text = ""; internal byte[] m_Bytes = Array.Empty<byte>();
		public string text => m_Text;
		public byte[] bytes => m_Bytes;
	}

}
