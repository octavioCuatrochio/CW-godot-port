using System.Net;
using CWServer;

// Contract Wars backend, offline: gw-01 web API + cdn-01 files on one loopback port, routed by the Host header.
//   dotnet run --project server -- [--port 80] [--moder] [--lan] [--root ~/Desktop/CW]   (--lan: listen on all interfaces)
// Point the clients' hosts at 127.0.0.1 (the capture sandbox does that). Never forwards anything to the live servers.
string Arg(string name, string def) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : def; }

string root = Arg("--root", FindRoot());
int port = int.Parse(Arg("--port", "80"));
bool moder = args.Contains("--moder");
System.Threading.ThreadPool.SetMinThreads(64, 64);   // accept/IO continuations never wait for thread injection
string home = Environment.GetEnvironmentVariable("HOME") ?? "";

var archive = new Archive(Path.Combine(root, "CW_Godot/data/server/archive.jsonl"));
var dataDir = Arg("--data", Path.Combine(root, "LegacyBackend/data"));
var accounts = new Accounts(dataDir, Path.Combine(root, "CW_Godot/data/server/profile_local.json"), archive);
var gameData = new GameData(archive);
accounts.ContractsHours = gameData.G("contractsTimer", 24);
var api = new Api(archive, accounts, gameData, new Clans(accounts, gameData, archive, Path.Combine(dataDir, "world.json")), new MasterServer(), moder, Path.Combine(dataDir, "misses.jsonl"));
var cdn = new Cdn(Path.Combine(root, "Unity/_cdn"), Path.Combine(home, ".wine/drive_c/Games/CWClient/Cache"), archive);

Log.Line($"{archive.Entries.Count} recorded responses, moder={moder}, 127.0.0.1:{port}, root {root}");
await new HttpServer(args.Contains("--lan") ? IPAddress.Any : IPAddress.Loopback, port, r => r.Host.StartsWith("cdn") ? cdn.Handle(r) : api.Handle(r)).RunAsync();

static string FindRoot()
{
	for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null; d = d.Parent)
		if (File.Exists(Path.Combine(d.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(d.FullName, "CW_Godot"))) return d.FullName;
	return Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Desktop/CW");
}
