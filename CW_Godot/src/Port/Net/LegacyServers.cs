namespace CW.Port
{
	/// Options > Game > "Legacy servers": show and join the original game's servers (hosts without a "proto", RakNet 3.7 + Unity 4
	/// networking, `--cw-transport raknet`) instead of only this port's own servers (ENet). Stored in the player prefs of this
	/// machine, not in the account's settings, so nothing extra is sent to the web API.
	internal static class LegacyServers
	{
		const string Key = "cw_legacy_servers";
		static int s_On = -1;
		internal static bool Enabled
		{
			get { if (s_On < 0) s_On = Prefs.GetInt(Key, 0) != 0 ? 1 : 0; return s_On == 1; }
			set { if (Enabled == value) return; s_On = value ? 1 : 0; Prefs.SetInt(Key, s_On); Prefs.Save(); }
		}
		/// How a host identifies itself in the master-server data it registers (HostInfo "proto"). This port's own servers
		/// (ENet + Jolt) write it; the original servers never did, so a host without it is legacy (RakNet + PhysX). A port
		/// server hosting the original protocol (--cw-transport raknet) leaves it out too, exactly like an original one.
		/// Bump the number when the new protocol changes incompatibly: clients hide hosts with another one.
		internal const string Protocol = "cw-enet/1";
		internal static bool IsLegacyProto(string proto) => string.IsNullOrEmpty(proto);
		internal static bool IsCompatible(string proto) => IsLegacyProto(proto) || proto == Protocol;

		/// ip:port -> legacy, from the last host list: a join by address (console `connect`, league, invites) still picks the
		/// host's own protocol when the host was listed
		static readonly System.Collections.Generic.Dictionary<string, bool> s_Known = new();
		internal static void Remember(string ip, int port, bool legacy) => s_Known[ip + ":" + port] = legacy;
		internal static bool? KnownLegacy(string ip, int port) => s_Known.TryGetValue(ip + ":" + port, out var l) ? l : null;
	}
}
