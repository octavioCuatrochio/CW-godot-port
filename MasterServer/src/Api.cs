using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace CWMaster;

/// HTTP routes (all JSON). Player calls carry `Authorization: Bearer <token>` from /v1/auth/login; match servers carry
/// `X-Server-Key: <key>` when they are official (config.json officialServerKeys).
sealed class Api(Config config, Accounts accounts, Profiles profiles, ServerList servers)
{
	// join tickets: a player asks for one for a server, gives it to that server, the server redeems it here once and so
	// learns who joined, without ever seeing the player's session token
	readonly Dictionary<string, (long id, string server, DateTime expires)> _tickets = new();
	readonly object _ticketLock = new();
	static readonly TimeSpan TicketLife = TimeSpan.FromSeconds(60);

	public Response Handle(Request r)
	{
		string[] seg = r.Path.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (seg.Length < 2 || seg[0] != "v1") return Response.Error(404, "not found");
		return (r.Method, seg[1], seg.Length) switch
		{
			("GET", "health", 2) => Response.Ok(new JsonObject { ["ok"] = true, ["protocols"] = new JsonArray(config.Protocols.Select(p => (JsonNode)p).ToArray()) }),
			("POST", "auth", 3) when seg[2] == "register" => Register(r),
			("POST", "auth", 3) when seg[2] == "login" => Login(r),
			("POST", "auth", 3) when seg[2] == "logout" => Logout(r),
			("GET", "profile", 2) => OwnProfile(r),
			("GET", "profiles", 3) => ReadProfile(r, seg[2]),
			("PATCH", "profiles", 3) => WriteProfile(r, seg[2]),
			("GET", "servers", 2) => Response.Ok(new JsonObject { ["servers"] = servers.List(r.Query.TryGetValue("proto", out var p) && p != "" ? p : null) }),
			("POST", "servers", 2) => RegisterServer(r),
			("DELETE", "servers", 3) => int.TryParse(seg[2], out int port) && servers.Unregister(r.RemoteIp, port) ? Response.Ok() : Response.Error(404, "not listed"),
			("POST", "tickets", 2) => IssueTicket(r),
			("POST", "tickets", 3) when seg[2] == "redeem" => RedeemTicket(r),
			_ => Response.Error(404, "not found"),
		};
	}

	static string Str(Request r, string key) => r.Body?[key]?.ToString() ?? "";

	Response Register(Request r)
	{
		var (a, err) = accounts.Register(Str(r, "email"), Str(r, "password"), Str(r, "nick"));
		return a == null ? Response.Error(400, err!) : Response.Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick });
	}

	Response Login(Request r)
	{
		var res = accounts.Login(Str(r, "email"), Str(r, "password"));
		if (res is not { } ok) return Response.Error(401, "wrong email or password");
		return Response.Ok(new JsonObject { ["token"] = ok.token, ["id"] = ok.account.Id, ["nick"] = ok.account.Nick });
	}

	Response Logout(Request r)
	{
		if (r.Bearer == null) return Response.Error(401, "not logged in");
		accounts.Logout(r.Bearer);
		return Response.Ok();
	}

	Response OwnProfile(Request r)
	{
		var a = accounts.BySession(r.Bearer);
		return a == null ? Response.Error(401, "not logged in") : Response.Ok(profiles.Get(a.Id, a.Nick));
	}

	/// anyone: the public part (nick, level, stats); an official match server: everything
	Response ReadProfile(Request r, string idText)
	{
		if (!long.TryParse(idText, out long id) || accounts.ById(id) is not { } a) return Response.Error(404, "no such player");
		var p = profiles.Get(a.Id, a.Nick);
		if (config.IsOfficialKey(r.ServerKey)) return Response.Ok(p);
		return Response.Ok(new JsonObject { ["id"] = p["id"]?.DeepClone(), ["nick"] = p["nick"]?.DeepClone(), ["level"] = p["level"]?.DeepClone(), ["stats"] = p["stats"]?.DeepClone() });
	}

	/// official match servers only: merge match results into a profile
	Response WriteProfile(Request r, string idText)
	{
		if (!config.IsOfficialKey(r.ServerKey)) return Response.Error(403, "only official match servers write profiles");
		if (!long.TryParse(idText, out long id) || accounts.ById(id) is not { } a) return Response.Error(404, "no such player");
		if (r.Body == null) return Response.Error(400, "body missing");
		return Response.Ok(profiles.Update(a.Id, a.Nick, r.Body));
	}

	Response RegisterServer(Request r)
	{
		if (r.Body == null) return Response.Error(400, "body missing");
		bool official = config.IsOfficialKey(r.ServerKey);
		if (r.ServerKey != null && !official) return Response.Error(403, "unknown server key");
		var (entry, err) = servers.Register(r.RemoteIp, r.Body, official);
		return entry == null ? Response.Error(400, err!) : Response.Ok(new JsonObject { ["server"] = entry, ["ttl"] = config.ServerTtlSeconds });
	}

	Response IssueTicket(Request r)
	{
		var a = accounts.BySession(r.Bearer);
		if (a == null) return Response.Error(401, "not logged in");
		string server = Str(r, "server");   // "ip:port" the player is joining
		if (server == "") return Response.Error(400, "server missing");
		string ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
		lock (_ticketLock)
		{
			foreach (var k in _tickets.Where(t => t.Value.expires < DateTime.UtcNow).Select(t => t.Key).ToList()) _tickets.Remove(k);
			_tickets[ticket] = (a.Id, server, DateTime.UtcNow + TicketLife);
		}
		return Response.Ok(new JsonObject { ["ticket"] = ticket, ["expiresIn"] = (int)TicketLife.TotalSeconds });
	}

	/// the match server: who is this ticket for? Single use, and only for the server it was issued for (by port; the ip
	/// is the server's as the master sees it)
	Response RedeemTicket(Request r)
	{
		string ticket = Str(r, "ticket");
		if (r.Body?["port"] is not JsonValue pv || !pv.TryGetValue(out int port)) return Response.Error(400, "port missing");
		(long id, string server, DateTime expires) t;
		lock (_ticketLock)
		{
			if (!_tickets.Remove(ticket, out t) || t.expires < DateTime.UtcNow) return Response.Error(404, "unknown or expired ticket");
		}
		if (t.server != r.RemoteIp + ":" + port) return Response.Error(403, "ticket was issued for another server");
		var a = accounts.ById(t.id)!;
		return Response.Ok(new JsonObject { ["id"] = a.Id, ["nick"] = a.Nick });
	}
}
