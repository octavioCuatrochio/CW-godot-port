using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// REWRITE 3.2: HTTP over Godot's HTTPClient (replaces System.Net.Http.HttpClient). Blocking, for worker threads: one
	/// client per request, polled until the response is read. Throws IOException when the connection fails (callers retry
	/// once like before). Godot does not expose the status line's reason phrase: the standard one for the code is used.
	internal static class GodotHttp
	{
		internal sealed class Result { public int Status; public string Reason; public List<string[]> Headers; public byte[] Body; }

		internal static Result Send(string method, string url, IEnumerable<string> headers, byte[] body, double timeoutSec = 30)
		{
			var u = new Uri(url);
			bool tls = u.Scheme == "https";
			var c = new G.HttpClient();
			var deadline = DateTime.UtcNow.AddSeconds(timeoutSec);
			void Wait(params G.HttpClient.Status[] busy)
			{
				while (busy.Contains(c.GetStatus()))
				{
					if (DateTime.UtcNow > deadline) throw new IOException("timeout: " + url);
					c.Poll(); System.Threading.Thread.Sleep(1);
				}
			}
			var err = c.ConnectToHost(u.Host, u.Port, tls ? G.TlsOptions.Client() : null);
			if (err != G.Error.Ok) throw new IOException($"connect {u.Host}:{u.Port}: {err}");
			Wait(G.HttpClient.Status.Resolving, G.HttpClient.Status.Connecting);
			if (c.GetStatus() != G.HttpClient.Status.Connected) throw new IOException($"connect {u.Host}:{u.Port}: {c.GetStatus()}");
			var m = method.ToUpperInvariant() switch
			{
				"POST" => G.HttpClient.Method.Post, "PUT" => G.HttpClient.Method.Put, "DELETE" => G.HttpClient.Method.Delete,
				"HEAD" => G.HttpClient.Method.Head, _ => G.HttpClient.Method.Get,
			};
			err = c.RequestRaw(m, u.PathAndQuery, (headers ?? Array.Empty<string>()).ToArray(), body ?? Array.Empty<byte>());
			if (err != G.Error.Ok) throw new IOException($"request {url}: {err}");
			Wait(G.HttpClient.Status.Requesting);
			if (!c.HasResponse()) throw new IOException($"no response: {url} ({c.GetStatus()})");
			var hs = c.GetResponseHeaders().Select(h => { int i = h.IndexOf(':'); return i < 0 ? new[] { h.Trim(), "" } : new[] { h[..i].Trim(), h[(i + 1)..].Trim() }; }).ToList();
			var ms = new MemoryStream();
			while (c.GetStatus() == G.HttpClient.Status.Body)
			{
				if (DateTime.UtcNow > deadline) throw new IOException("timeout reading " + url);
				c.Poll();
				var chunk = c.ReadResponseBodyChunk();
				if (chunk.Length == 0) System.Threading.Thread.Sleep(1); else ms.Write(chunk, 0, chunk.Length);
			}
			int code = c.GetResponseCode();
			c.Close();
			return new Result { Status = code, Reason = Reason(code), Headers = hs, Body = ms.ToArray() };
		}

		/// RFC 9110 reason phrases
		internal static string Reason(int code) => code switch
		{
			100 => "Continue", 101 => "Switching Protocols", 200 => "OK", 201 => "Created", 202 => "Accepted", 204 => "No Content",
			206 => "Partial Content", 301 => "Moved Permanently", 302 => "Found", 303 => "See Other", 304 => "Not Modified",
			307 => "Temporary Redirect", 308 => "Permanent Redirect", 400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden",
			404 => "Not Found", 405 => "Method Not Allowed", 408 => "Request Timeout", 409 => "Conflict", 410 => "Gone",
			413 => "Content Too Large", 429 => "Too Many Requests", 500 => "Internal Server Error", 501 => "Not Implemented",
			502 => "Bad Gateway", 503 => "Service Unavailable", 504 => "Gateway Timeout", _ => "",
		};
	}
}
