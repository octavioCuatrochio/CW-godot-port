using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using CWServer;

namespace CWMaster;

/// `dotnet bin/Debug/net10.0/CWMasterServer.dll --selftest`: runs the /v1 server routes (README: Match server routes) in
/// process, no sockets, on a throw-away data dir with a tiny test profile and two test "recordings". Exit code = failures.
static class SelfTest
{
	static int s_Fail, s_Pass;
	static void Check(bool ok, string what) { if (ok) s_Pass++; else { s_Fail++; Console.WriteLine("FAIL " + what); } }

	static HttpRequest Req(string method, string target, string ip, string key = null, string body = "", byte[] raw = null)
	{
		var r = new HttpRequest { Method = method, Target = target, RemoteIp = ip, Body = raw ?? Encoding.UTF8.GetBytes(body) };
		if (key != null) r.Headers["X-Server-Key"] = key;
		return r;
	}
	static string Text(HttpResponse r) => Encoding.UTF8.GetString(r.Body);
	static JsonNode J(HttpResponse r) => JsonNode.Parse(Text(r));
	static string Unzlib(byte[] b)
	{
		using var z = new ZLibStream(new MemoryStream(b), CompressionMode.Decompress);
		return new StreamReader(z, Encoding.UTF8).ReadToEnd();
	}

	public static int Run(string root)
	{
		string dir = Path.Combine(Path.GetTempPath(), "cwmaster-selftest-" + Guid.NewGuid().ToString("N")[..8]);
		Directory.CreateDirectory(dir);
		try { Body(dir); } finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
		Console.WriteLine($"selftest: {s_Pass} passed, {s_Fail} failed");
		return s_Fail == 0 ? 0 : 1;
	}

	static void Body(string dir)
	{
		string seed = Path.Combine(dir, "seed.json");
		File.WriteAllText(seed, "{\"result\":0,\"data\":{\"username\":\"Seed\",\"permission\":2,\"currentLevel\":5,\"email\":\"private@example.test\",\"gp\":10},\"stats\":{\"kills\":[1,2]},\"class\":{\"c\":1}}");
		var config = new Config { OfficialServerKeys = new[] { "official-key" }, ServerTtlSeconds = 1 };
		var archive = new Archive(Path.Combine(dir, "none.jsonl"));
		archive.Entries.Add(new Archive.Entry { Method = "POST", Host = "gw", Path = "/adm.php", Query = new() { ["q"] = "setting/getGlobals" }, Status = 200, Message = "OK", Headers = new(), Body = "", Data = Encoding.UTF8.GetBytes("{\"result\":0,\"data\":{\"a\":1}}") });
		archive.Entries.Add(new Archive.Entry { Method = "POST", Host = "gw", Path = "/adm.php", Query = new() { ["q"] = "customization/player/load" }, Status = 200, Message = "OK", Headers = new(), Body = "", Data = Encoding.UTF8.GetBytes("{\"result\":0,\"data\":{\"m\":1}}") });
		var gameData = new GameData(archive);
		var accounts = new Accounts(dir);
		var store = new MasterAccounts(config, accounts, dir, seed, archive);
		var legacyList = new CWServer.MasterServer();
		var gameApi = new CWServer.Api(archive, store, gameData, new Clans(store, gameData, archive, Path.Combine(dir, "world.json")), legacyList, false, Path.Combine(dir, "misses.jsonl"));
		var servers = new ServerList(config);
		legacyList.Extra = servers.HostInfos;
		var v1 = new V1Api(config, accounts, store, servers, new OriginalServers("http://127.0.0.1:1", "0"), archive);

		var (acc, _) = accounts.Register("player@example.test", "password-for-test", "Tester");
		store.CreateProfile(acc, null);
		string id = acc.Id.ToString(), host = "10.0.0.5";
		string hostInfo = "{\"name\":\"RS\",\"proto\":\"cw-enet/1\",\"playerCount\":3}";

		// 1. register with hostInfo; list + gethosts carry it with the master's ip and port
		var reg = v1.Handle(Req("POST", "/v1/servers", host, "official-key", "{\"proto\":\"cw-enet/1\",\"port\":7777,\"name\":\"RS\",\"hostInfo\":" + hostInfo + "}"));
		Check(reg.Status == 200, "register official: " + Text(reg));
		foreach (var path in new[] { "/ms/?action=list", "/?action=gethosts" })
		{
			var l = gameApi.Handle(Req("GET", path, "127.0.0.1"));
			var hosts = JsonNode.Parse(Unzlib(l.Body))?["hosts"]?.AsArray();
			Check(hosts is { Count: 1 } && hosts[0]["name"]?.ToString() == "RS" && hosts[0]["ip"]?.ToString() == host && (int)hosts[0]["port"] == 7777 && (int)hosts[0]["playerCount"] == 3, "game host list " + path);
		}
		var noInfo = v1.Handle(Req("POST", "/v1/servers", host, null, "{\"proto\":\"cw-enet/1\",\"port\":7778}"));
		Check(noInfo.Status == 200 && JsonNode.Parse(Unzlib(gameApi.Handle(Req("GET", "/?action=gethosts", "127.0.0.1")).Body))["hosts"].AsArray().Count == 1, "server without hostInfo is not in the game list");

		// 2. verify: constant-time hash compare, listed callers only
		string hash = accounts.ById(acc.Id).AuthHash;
		string vb(string h, int port) => "{\"id\":" + id + ",\"hash\":\"" + h + "\",\"port\":" + port + "}";
		var ok = v1.Handle(Req("POST", "/v1/players/verify", host, null, vb(hash, 7778)));
		Check(ok.Status == 200 && J(ok)["nick"]?.ToString() == "Tester" && (int)J(ok)["permission"] == 0 && J(ok)["id"]?.ToString() == id, "verify ok (community server): " + Text(ok));
		Check(v1.Handle(Req("POST", "/v1/players/verify", host, "official-key", vb(hash, 7777))).Status == 200, "verify ok (official server)");
		Check(v1.Handle(Req("POST", "/v1/players/verify", host, null, vb("0" + hash[1..], 7778))).Status == 404, "verify wrong hash -> 404");
		Check(v1.Handle(Req("POST", "/v1/players/verify", host, null, vb(hash, 9999))).Status == 403, "verify unlisted port -> 403");
		Check(v1.Handle(Req("POST", "/v1/players/verify", "10.9.9.9", null, vb(hash, 7778))).Status == 403, "verify unlisted ip -> 403");

		// 3. profile and mastering loads
		string expect = store.ProfileOf(id).Load(false);
		var full = v1.Handle(Req("GET", "/v1/profiles/" + id, host, "official-key"));
		Check(Text(full) == expect, "official profile == idload text");
		var comm = v1.Handle(Req("GET", "/v1/profiles/" + id + "?port=7778", host));
		Check(comm.Status == 200 && J(comm)["data"]?["email"] == null && J(comm)["data"]?["currentLevel"] != null && J(comm)["stats"] != null, "community profile: game format minus private fields");
		var pub = v1.Handle(Req("GET", "/v1/profiles/" + id, host));
		Check(J(pub)["nick"]?.ToString() == "Tester" && J(pub)["data"] == null, "anonymous profile: public part only");
		var mast = v1.Handle(Req("GET", "/v1/profiles/" + id + "/mastering", host, "official-key"));
		Check(mast.Status == 200 && Text(mast) == "{\"result\":0,\"data\":{\"m\":1}}", "mastering text: " + Text(mast));
		Check(v1.Handle(Req("GET", "/v1/profiles/" + id + "/mastering", host)).Status == 403, "mastering without key or listing -> 403");
		Check(v1.Handle(Req("GET", "/v1/profiles/" + id + "/mastering?port=7778", host)).Status == 200, "mastering for a listed community server");

		// 4. saves: official only, idsave's body (zlib) merged
		byte[] zl; using (var ms = new MemoryStream()) { using (var z = new ZLibStream(ms, CompressionLevel.Optimal, true)) z.Write(Encoding.UTF8.GetBytes("{\"data\":{\"currentLevel\":9}}")); zl = ms.ToArray(); }
		Check(v1.Handle(Req("POST", "/v1/profiles/" + id + "/save", host, null, raw: zl)).Status == 403, "community save -> 403");
		Check(v1.Handle(Req("POST", "/v1/profiles/" + id + "/mastering", host, null, "{}")).Status == 403, "community mastering save -> 403");
		var sv = v1.Handle(Req("POST", "/v1/profiles/" + id + "/save", host, "official-key", raw: zl));
		Check(sv.Status == 200 && Text(sv) == "{\"result\":0}", "official save answer: " + Text(sv));
		var after = JsonNode.Parse(store.ProfileOf(id).Load(false));
		Check((int)after["data"]["currentLevel"] == 9 && after["stats"] != null && after["class"] != null, "save merged, kept the rest");
		var plain = v1.Handle(Req("POST", "/v1/profiles/" + id + "/save", host, "official-key", "json=" + Uri.EscapeDataString("{\"data\":{\"currentLevel\":10}}")));
		Check(Text(plain) == "{\"result\":0}" && (int)JsonNode.Parse(store.ProfileOf(id).Load(false))["data"]["currentLevel"] == 10, "save with json= body");
		Check(Text(v1.Handle(Req("POST", "/v1/profiles/" + id + "/mastering", host, "official-key", "{\"" + id + "\":{}}"))) == "{\"result\":0}", "official mastering save");
		Check(v1.Handle(Req("POST", "/v1/profiles/424242/save", host, "official-key", "{}")).Status == 404, "save for unknown player -> 404");

		// 5. game data
		var gd = v1.Handle(Req("GET", "/v1/gamedata/setting/getGlobals", host));
		Check(gd.Status == 200 && Text(gd) == "{\"result\":0,\"data\":{\"a\":1}}", "gamedata: " + Text(gd));
		Check(v1.Handle(Req("GET", "/v1/gamedata/setting/none", host)).Status == 404, "gamedata unknown -> 404");

		// 6. unlist and TTL
		Check(v1.Handle(Req("DELETE", "/v1/servers/7778", host)).Status == 200 && v1.Handle(Req("DELETE", "/v1/servers/7778", host)).Status == 404, "DELETE /servers/<port>");
		Check(JsonNode.Parse(Unzlib(gameApi.Handle(Req("GET", "/?action=gethosts", "127.0.0.1")).Body))["hosts"].AsArray().Count == 1, "still listed before TTL");
		Thread.Sleep(2100);   // ttl 1 s, no heartbeat
		Check(JsonNode.Parse(Unzlib(gameApi.Handle(Req("GET", "/?action=gethosts", "127.0.0.1")).Body))["hosts"].AsArray().Count == 0, "heartbeat TTL: expired server leaves the game list");
		Check(JsonNode.Parse(Text(v1.Handle(Req("GET", "/v1/servers", host))))["servers"].AsArray().Count == 0, "heartbeat TTL: expired server leaves /v1/servers");
		reg = v1.Handle(Req("POST", "/v1/servers", host, "official-key", "{\"proto\":\"cw-enet/1\",\"port\":7777,\"hostInfo\":" + hostInfo + "}"));
		Check(JsonNode.Parse(Unzlib(gameApi.Handle(Req("GET", "/?action=gethosts", "127.0.0.1")).Body))["hosts"].AsArray().Count == 1, "re-register (heartbeat) lists it again");
	}
}
