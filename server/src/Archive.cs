using System.Text.Json;

namespace CWServer;

/// The recorded live-server responses (CW_Godot/data/server/archive.jsonl, written by the port's `--cw-net record`, reads only).
/// Matching is the same as the port's WebArchive.Find / replay_server.py: same method, path and parameter names
/// (volatile expire/sig ignored); most equal parameter values, then same body; later recordings win ties.
sealed class Archive
{
	public sealed class Entry
	{
		public string Method, Host, Path, Body, Message;
		public Dictionary<string, string> Query;
		public int Status;
		public List<string[]> Headers;
		public byte[] Data;
	}

	static readonly HashSet<string> s_Volatile = new() { "expire", "sig" };
	public readonly List<Entry> Entries = new();

	public Archive(string file)
	{
		if (!File.Exists(file)) { Log.Line("no archive at " + file); return; }
		foreach (var line in File.ReadLines(file))
		{
			if (string.IsNullOrWhiteSpace(line)) continue;
			JsonElement r;
			try { r = JsonDocument.Parse(line).RootElement; } catch (JsonException) { continue; }
			var u = new Uri(r.GetProperty("url").GetString());
			Entries.Add(new Entry
			{
				Method = r.GetProperty("method").GetString(), Host = u.Host, Path = u.AbsolutePath, Query = Query(u.Query),
				Body = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
				Status = r.GetProperty("status").GetInt32(),
				Message = r.TryGetProperty("message", out var m) ? m.GetString() ?? "OK" : "OK",
				Headers = r.TryGetProperty("headers", out var h) ? h.EnumerateArray().Select(x => x.EnumerateArray().Select(y => y.GetString()).ToArray()).ToList() : new(),
				Data = r.TryGetProperty("data", out var d) ? Convert.FromBase64String(d.GetString() ?? "") : Array.Empty<byte>(),
			});
		}
	}

	public static Dictionary<string, string> Query(string q)
	{
		var d = new Dictionary<string, string>();
		foreach (var p in q.TrimStart('?').Split('&'))
		{
			if (p.Length == 0) continue;
			int i = p.IndexOf('=');
			string k = i < 0 ? p : p[..i], v = i < 0 ? "" : p[(i + 1)..];
			if (!s_Volatile.Contains(k)) d[k] = v;
		}
		return d;
	}

	public Entry Find(string method, string path, Dictionary<string, string> q, ICollection<string> bodies)
	{
		Entry best = null; int bestScore = -1;
		foreach (var e in Entries)
		{
			if (e.Method != method || e.Path != path || e.Query.Count != q.Count || !q.Keys.All(e.Query.ContainsKey)) continue;
			int score = 2 * q.Count(kv => e.Query[kv.Key] == kv.Value) + (bodies.Contains(e.Body) ? 1 : 0);
			if (score >= bestScore) { best = e; bestScore = score; }
		}
		return best;
	}

	public bool Has(string path, Dictionary<string, string> q) =>
		Find("POST", path, q, Array.Empty<string>()) != null || Find("GET", path, q, Array.Empty<string>()) != null;
}
