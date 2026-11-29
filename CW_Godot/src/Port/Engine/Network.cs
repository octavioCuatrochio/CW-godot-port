using CW.Port;
using CW.UI;
namespace CW.Port
{
	/// CW.Port.Ping: an ICMP echo, asynchronous (REWRITE 3.8). Godot has no ICMP, so this is .NET's
	/// System.Net.NetworkInformation.Ping. Unity 4 semantics: isDone turns true when the reply arrives and time is the round
	/// trip in ms; an unreachable host never completes (isDone stays false, time -1). Offline rule (AGENTS.md 4): only
	/// loopback/private addresses are pinged, or any address in record mode; others behave as unreachable.
	/// Networking itself is native: CW.Net.GameNet (src/Port/Net).
	public sealed class Ping
	{
		volatile bool m_Done; volatile int m_Time = -1;
		public Ping(string address)
		{
			ip = address;
			if (!System.Net.IPAddress.TryParse(address ?? "", out var a) || !Allowed(a)) return;
			var p = new System.Net.NetworkInformation.Ping();
			p.SendPingAsync(a, 4000).ContinueWith(t =>
			{
				if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result.Status == System.Net.NetworkInformation.IPStatus.Success)
				{ m_Time = (int)t.Result.RoundtripTime; m_Done = true; }
				p.Dispose();
			});
		}
		static bool Allowed(System.Net.IPAddress a)
		{
			if (CW.Port.WebArchive.Current == CW.Port.WebArchive.Mode.Record) return true;
			if (System.Net.IPAddress.IsLoopback(a)) return true;
			var b = a.GetAddressBytes();
			return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168));
		}
		public bool isDone => m_Done;
		public int time => m_Time;
		public string ip { get; }
		public void DestroyPing() { }
	}
}
