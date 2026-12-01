namespace CWServer;

/// The account store the game API runs on. LegacyBackend's own (Accounts: offline, an unknown email creates the
/// account, every session is trusted) and MasterServer's (registered accounts only, sessions required, only match-server
/// accounts write other players' profiles) both implement it, so the game API code is shared.
interface IAccounts
{
	/// the seed profile file (developer bots' read-only profile)
	string SeedFile { get; }
	/// the account a request without a session cookie acts as; null = such requests are refused (MasterServer)
	string DefaultUid { get; }
	/// false: init with an email nobody registered answers result 2001 instead of creating the account
	bool IsRegistered(string email);
	/// whether this session's account may write another player's profile (a match server's idsave / wtask unlock)
	bool MayWriteOthers(string uid);
	(string uid, string sessionHash, string cookie)? Login(string email, string password, bool hashed);
	string AuthHash(string uid);
	string UidForCookie(string cookieHeader);
	bool Exists(string uid);
	Profile ProfileOf(string uid);
}
