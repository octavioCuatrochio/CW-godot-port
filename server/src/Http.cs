using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CWServer;

/// One HTTP/1.1 request as the clients send it (Unity WWW / the port's HtmlLayer: Content-Length bodies, no chunked uploads).
sealed class HttpRequest
{
	public string Method, Target, Host, RemoteIp = "127.0.0.1";
	public Dictionary<string, string> Headers = new(StringComparer.OrdinalIgnoreCase);
	public byte[] Body = Array.Empty<byte>();
	public string Path => Target.Split('?', 2)[0];
	public string QueryString => Target.Contains('?') ? Target.Split('?', 2)[1] : "";
}

sealed class HttpResponse
{
	public int Status = 200;
	public string Message = "OK";
	public List<string[]> Headers = new();
	public byte[] Body = Array.Empty<byte>();

	public static HttpResponse Text(string s, string type = "text/html") =>
		new() { Headers = { new[] { "content-type", type } }, Body = Encoding.UTF8.GetBytes(s) };
	public static HttpResponse Bytes(byte[] b, string type = "application/octet-stream") =>
		new() { Headers = { new[] { "content-type", type } }, Body = b };
	public static HttpResponse NotFound() => new() { Status = 404, Message = "Not Found" };
}

/// Minimal keep-alive HTTP/1.1 server on a TcpListener, bound to loopback only (HttpListener would match the Host
/// header against its prefix, and the clients send Host: gw-01/cdn-01.contractwarsgame.com).
sealed class HttpServer(IPAddress bind, int port, Func<HttpRequest, HttpResponse> handler)
{
	static readonly HashSet<string> s_Hop = new(StringComparer.OrdinalIgnoreCase) { "transfer-encoding", "content-length", "connection", "content-encoding" };

	public async Task RunAsync()
	{
		var l = new TcpListener(bind, port);
		l.Start();
		while (true)
		{
			var c = await l.AcceptTcpClientAsync();
			_ = Task.Run(() => Serve(c));
		}
	}

	static int s_ConnId;
	static readonly bool s_ConnLog = Environment.GetEnvironmentVariable("CW_HTTPLOG") == "1";
	void Serve(TcpClient c)
	{
		int id = Interlocked.Increment(ref s_ConnId), served = 0; string why = "client closed";
		if (s_ConnLog) Log.Line($"conn {id} open {c.Client.RemoteEndPoint}");
		using (c)
		using (var s = c.GetStream())
		{
			try
			{
				while (true)
				{
					var req = Read(s);
					if (req == null) return;
					req.RemoteIp = (c.Client.RemoteEndPoint as IPEndPoint)?.Address.MapToIPv4().ToString() ?? "127.0.0.1";
					HttpResponse res;
					try { res = handler(req); }
					catch (Exception e) { Log.Line($"ERROR {req.Method} {req.Target}: {e}"); res = new HttpResponse { Status = 500, Message = "Internal Server Error" }; }
					Write(s, res);
					if (req.Headers.TryGetValue("Connection", out var conn) && conn.Equals("close", StringComparison.OrdinalIgnoreCase)) return;
				}
			}
			catch (IOException) { }
		}
	}

	static string ReadLine(Stream s)
	{
		var sb = new StringBuilder();
		int b;
		while ((b = s.ReadByte()) >= 0)
		{
			if (b == '\n') return sb.ToString().TrimEnd('\r');
			sb.Append((char)b);
		}
		return sb.Length > 0 ? sb.ToString() : null;
	}

	static HttpRequest Read(Stream s)
	{
		string line = ReadLine(s);
		if (string.IsNullOrEmpty(line)) return null;
		var parts = line.Split(' ');
		if (parts.Length < 2) return null;
		var r = new HttpRequest { Method = parts[0], Target = parts[1] };
		// absolute-form target (proxy style): keep only path + query, take the host from it
		if (r.Target.StartsWith("http://") || r.Target.StartsWith("https://"))
		{
			var u = new Uri(r.Target);
			r.Host = u.Host; r.Target = u.PathAndQuery;
		}
		while (!string.IsNullOrEmpty(line = ReadLine(s)))
		{
			int i = line.IndexOf(':');
			if (i > 0) r.Headers[line[..i].Trim()] = line[(i + 1)..].Trim();
		}
		r.Host ??= r.Headers.TryGetValue("Host", out var h) ? h.Split(':')[0] : "";
		if (r.Headers.TryGetValue("Content-Length", out var cl) && int.TryParse(cl, out int n) && n > 0)
		{
			r.Body = new byte[n];
			int got = 0;
			while (got < n) { int k = s.Read(r.Body, got, n - got); if (k <= 0) throw new IOException("short body"); got += k; }
		}
		return r;
	}

	static void Write(Stream s, HttpResponse r)
	{
		var sb = new StringBuilder();
		sb.Append("HTTP/1.1 ").Append(r.Status).Append(' ').Append(r.Message).Append("\r\n");
		foreach (var h in r.Headers)
			if (!s_Hop.Contains(h[0])) sb.Append(h[0]).Append(": ").Append(h[1]).Append("\r\n");
		sb.Append("Content-Length: ").Append(r.Body.Length).Append("\r\n\r\n");
		var head = Encoding.ASCII.GetBytes(sb.ToString());
		s.Write(head);
		s.Write(r.Body);
		s.Flush();
	}
}

static class Log
{
	static readonly object s_Lock = new();
	public static void Line(string s) { lock (s_Lock) Console.Error.WriteLine($"[cwserver {DateTime.Now:HH:mm:ss.fff}] " + s); }
}
