using System;

namespace CW.Port.Bundles
{
	/// AudioClip (class 83): Unity 3.5/4 keep the encoded file itself in m_AudioData (m_Type = FMOD sound type: 14 Ogg
	/// Vorbis, 20 WAV, 13 MPEG); the converter only extracts it.
	internal sealed class AudioData { public string Name, Extension; public int Type; public bool Is3D; public byte[] Bytes; }

	internal static class AudioReader
	{
		public static AudioData Read(Node a)
		{
			var d = new AudioData { Name = a.S("m_Name"), Type = (int)a.L("m_Type"), Is3D = a.L("m_3D") != 0, Bytes = a["m_AudioData"] as byte[] ?? Array.Empty<byte>() };
			var b = d.Bytes;
			d.Extension = b.Length >= 4 && b[0] == 'O' && b[1] == 'g' && b[2] == 'g' && b[3] == 'S' ? "ogg"
				: b.Length >= 4 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' ? "wav"
				: d.Type == 13 ? "mp3" : d.Type == 14 ? "ogg" : d.Type == 20 ? "wav" : "bin";
			return d;
		}
	}
}
