using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CWMaster;

/// one request as the handlers see it
sealed record Request(string Method, string Path, IReadOnlyDictionary<string, string> Query, string? Bearer, string? ServerKey, string RemoteIp, JsonObject? Body);

sealed record Response(int Status, JsonNode? Body)
{
	public static Response Ok(JsonNode? body = null) => new(200, body ?? new JsonObject { ["ok"] = true });
	public static Response Error(int status, string message) => new(status, new JsonObject { ["error"] = message });
}

static class Http
{
	const int MaxBody = 1 << 20;   // profiles included

	public static async Task Serve(string prefix, Func<Request, Response> handle, CancellationToken ct)
	{
		using var listener = new HttpListener();
		listener.Prefixes.Add(prefix);
		listener.Start();
		Console.WriteLine($"[master] listening on {prefix}");
		using var reg = ct.Register(listener.Stop);
		while (!ct.IsCancellationRequested)
		{
			HttpListenerContext ctx;
			try { ctx = await listener.GetContextAsync(); }
			catch (Exception) when (ct.IsCancellationRequested) { break; }
			_ = Task.Run(() => Process(ctx, handle));
		}
	}

	static async Task Process(HttpListenerContext ctx, Func<Request, Response> handle)
	{
		Response res;
		try
		{
			var r = ctx.Request;
			JsonObject? body = null;
			if (r.HasEntityBody)
			{
				if (r.ContentLength64 > MaxBody) { await Write(ctx, Response.Error(413, "body too large")); return; }
				using var ms = new MemoryStream();
				await r.InputStream.CopyToAsync(ms);
				if (ms.Length > MaxBody) { await Write(ctx, Response.Error(413, "body too large")); return; }
				try { body = JsonNode.Parse(ms.ToArray()) as JsonObject; }
				catch (JsonException) { await Write(ctx, Response.Error(400, "body is not JSON")); return; }
			}
			var query = new Dictionary<string, string>();
			foreach (string? k in r.QueryString.AllKeys) if (k != null) query[k] = r.QueryString[k] ?? "";
			string? auth = r.Headers["Authorization"];
			string? bearer = auth != null && auth.StartsWith("Bearer ", StringComparison.Ordinal) ? auth[7..].Trim() : null;
			var req = new Request(r.HttpMethod, r.Url!.AbsolutePath.TrimEnd('/'), query, bearer, r.Headers["X-Server-Key"], RemoteIp(r), body);
			res = handle(req);
			Console.WriteLine($"[master] {req.Method} {req.Path} {res.Status} ({req.RemoteIp})");
		}
		catch (Exception e)
		{
			Console.WriteLine($"[master] error: {e}");
			res = Response.Error(500, "internal error");
		}
		await Write(ctx, res);
	}

	/// HttpListener can throw here when the connection is already gone
	static string RemoteIp(HttpListenerRequest r) { try { return r.RemoteEndPoint?.Address.MapToIPv4().ToString() ?? "?"; } catch (Exception) { return "?"; } }

	static async Task Write(HttpListenerContext ctx, Response res)
	{
		try
		{
			ctx.Response.StatusCode = res.Status;
			ctx.Response.ContentType = "application/json";
			var bytes = Encoding.UTF8.GetBytes(res.Body?.ToJsonString() ?? "{}");
			ctx.Response.ContentLength64 = bytes.Length;
			await ctx.Response.OutputStream.WriteAsync(bytes);
			ctx.Response.Close();
		}
		catch (Exception) { }   // client went away
	}
}
