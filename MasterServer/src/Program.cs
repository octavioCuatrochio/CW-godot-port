using CWMaster;

// CW master server (the remaster's own backend): accounts, player profiles, the match-server list.
//   dotnet run -- [--port 8080] [--data ./data] [--lan]
// Plain HTTP + JSON (put TLS in front with a reverse proxy when it faces the internet).
string Arg(string name, string def) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : def; }
int port = int.Parse(Arg("--port", "8080"));
string dataDir = Path.GetFullPath(Arg("--data", Path.Combine(AppContext.BaseDirectory, "data")));
bool lan = args.Contains("--lan");

Directory.CreateDirectory(dataDir);
var config = Config.Load(dataDir);
var accounts = new Accounts(dataDir);
var profiles = new Profiles(dataDir);
var servers = new ServerList(config);
var api = new Api(config, accounts, profiles, servers);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
await Http.Serve(lan ? $"http://*:{port}/" : $"http://127.0.0.1:{port}/", api.Handle, cts.Token);
