using System.Net;
using CWMaster;
using CWServer;

// CW master server (the remaster's backend): accounts and login, player profiles, the match-server list.
//   dotnet bin/Debug/net10.0/CWMasterServer.dll [--port 8080] [--data ./data] [--root ~/Desktop/CW] [--lan]
// One port, two APIs: /v1/... (this server's own JSON API) and everything else = the game's web API in its original
// format (LegacyBackend's code), which is what the game client speaks. Game files come from the original CDN.
string Arg(string name, string def) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : def; }
int port = int.Parse(Arg("--port", "8080"));
string root = Arg("--root", Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Desktop/CW"));
string dataDir = Path.GetFullPath(Arg("--data", Path.Combine(AppContext.BaseDirectory, "data")));
if (args.Contains("--selftest")) return SelfTest.Run(root);   // dotnet bin/Debug/net10.0/CWMasterServer.dll --selftest
System.Threading.ThreadPool.SetMinThreads(64, 64);

Directory.CreateDirectory(dataDir);
var config = Config.Load(dataDir);
var archive = new Archive(Path.Combine(root, "CW_Godot/data/server/archive.jsonl"));
var gameData = new GameData(archive);
var accounts = new CWMaster.Accounts(dataDir);
var store = new MasterAccounts(config, accounts, dataDir, Path.Combine(root, "CW_Godot/data/server/profile_local.json"), archive) { ContractsHours = gameData.G("contractsTimer", 24) };
var legacyList = new CWServer.MasterServer();
var gameApi = new CWServer.Api(archive, store, gameData, new Clans(store, gameData, archive, Path.Combine(dataDir, "world.json")), legacyList, false, Path.Combine(dataDir, "misses.jsonl"));
var servers = new ServerList(config);
legacyList.Extra = servers.HostInfos;   // /v1-registered servers appear in the game's host list
var v1 = new V1Api(config, accounts, store, servers, new OriginalServers(config.OriginalApi, config.OriginalVersion), archive);

Log.Line($"[master] {archive.Entries.Count} recorded responses, data {dataDir}, port {port}{(args.Contains("--lan") ? " (all interfaces)" : " (loopback)")}");
await new HttpServer(args.Contains("--lan") ? IPAddress.Any : IPAddress.Loopback, port,
	r => r.Path.StartsWith("/v1/") || r.Path == "/v1" ? v1.Handle(r) : gameApi.Handle(r)).RunAsync();
return 0;
