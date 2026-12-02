using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.Port
{
	/// Unity WWW semantics for the game (phase 5.8): local content only. URLs are mapped by ContentResolver (asset bundles / data shipped with the port);
	/// anything that needed the (defunct) game servers fails like an unreachable host.
	public sealed class WebRequest : IDisposable
	{
		readonly string m_Url; byte[] m_Bytes; string m_Error;
		public WebRequest(string url) { m_Url = url; Resolve(null); }
		public WebRequest(string url, WebForm form) { m_Url = url; Resolve(form?.data); }
		public WebRequest(string url, byte[] postData) { m_Url = url; Resolve(postData); }
		public WebRequest(string url, byte[] postData, Dictionary<string, string> headers) { m_Url = url; Resolve(postData); }
		public WebRequest(string url, byte[] postData, System.Collections.Hashtable headers) { m_Url = url; Resolve(postData); }
		volatile bool m_Done;
		void Resolve(byte[] post)
		{
			// REWRITE 3.2: a request that really goes over the network completes later, like Unity's WWW (coroutines wait on
			// isDone); answers from local content and the replay archive are immediate as before
			if (CW.Port.WebArchive.IsRemote(m_Url)) { System.Threading.ThreadPool.QueueUserWorkItem(_ => { Get(post); m_Done = true; }); return; }
			Get(post); m_Done = true;
		}
		void Get(byte[] post)
		{
			if (post == null && SpanishText.TryAsset(m_Url, out var es)) { m_Bytes = es; return; }   // Spanish pictures (map loading splash)
			if (ContentResolver.TryGet(m_Url, post, out var data, out var err)) { m_Bytes = data; m_Error = err; } else m_Error = err ?? "Couldn't resolve host";
		}
		public string url => m_Url;
		public bool isDone => m_Done;
		public float progress => m_Done ? 1f : 0f;
		public float uploadProgress => m_Done ? 1f : 0f;
		public int bytesDownloaded => m_Bytes?.Length ?? 0;
		public string error => m_Error;
		public byte[] bytes => m_Bytes ?? Array.Empty<byte>();
		public int size => bytes.Length;
		public string text => m_Bytes == null ? "" : Encoding.UTF8.GetString(m_Bytes);
		public Texture2D texture { get { var t = new Texture2D(2, 2); if (m_Bytes != null) t.LoadImage(m_Bytes); return t; } }
		public Texture2D textureNonReadable => texture;
		public AudioClip audioClip => GetAudioClip(true);
		public AudioClip GetAudioClip(bool threeD) => GetAudioClip(threeD, false);
		public AudioClip GetAudioClip(bool threeD, bool stream) => m_Bytes == null ? null : new AudioClip(G.AudioStreamOggVorbis.LoadFromBuffer(m_Bytes), m_Url);
		public AudioClip GetAudioClip(bool threeD, bool stream, AudioType audioType) => GetAudioClip(threeD, stream);
		// downloaded bytes are identified by content (same bytes = same bundle); local installs by name
		public AssetBundle assetBundle => (m_Bytes != null && m_Bytes.Length > 8 ? AssetBundle.MemoryLoader?.Invoke(m_Bytes) : null) ?? AssetBundle.FromUrl(m_Url);
		public Dictionary<string, string> responseHeaders { get; } = new();
		public ThreadPriority threadPriority { get; set; }
		public void LoadImageIntoTexture(Texture2D tex) { if (m_Bytes != null) tex.LoadImage(m_Bytes); }
		public void Dispose() { }
		public static string EscapeURL(string s) => Uri.EscapeDataString(s ?? "");
		public static string EscapeURL(string s, Encoding e) => EscapeURL(s);
		public static string UnEscapeURL(string s) => Uri.UnescapeDataString(s ?? "");
		public static string UnEscapeURL(string s, Encoding e) => UnEscapeURL(s);
		public static WebRequest LoadFromCacheOrDownload(string url, int version) => new WebRequest(url);
		public static WebRequest LoadFromCacheOrDownload(string url, int version, uint crc) => new WebRequest(url);
	}
	public sealed class WebForm
	{
		readonly List<(string k, string v)> m_Fields = new();
		public void AddField(string fieldName, string value) => m_Fields.Add((fieldName, value ?? ""));
		public void AddField(string fieldName, string value, Encoding e) => AddField(fieldName, value);
		public void AddField(string fieldName, int i) => AddField(fieldName, i.ToString());
		public void AddBinaryData(string fieldName, byte[] contents, string fileName = null, string mimeType = null) => m_Fields.Add((fieldName, Convert.ToBase64String(contents ?? Array.Empty<byte>())));
		public Dictionary<string, string> headers => new() { ["Content-Type"] = "application/x-www-form-urlencoded" };
		public byte[] data => Encoding.UTF8.GetBytes(string.Join("&", m_Fields.Select(f => WebRequest.EscapeURL(f.k) + "=" + WebRequest.EscapeURL(f.v))));
	}
	/// Maps content URLs to files shipped with the port. Populated at boot (see CWBoot).
	public static class ContentResolver
	{
		public delegate bool Handler(string url, byte[] post, out byte[] data, out string error);
		public static readonly List<Handler> Handlers = new();
		internal static bool TryGet(string url, byte[] post, out byte[] data, out string error)
		{
			foreach (var h in Handlers) if (h(url, post, out data, out error)) return true;
			data = null; error = "Couldn't resolve host '" + url + "'"; return false;
		}
	}

}
