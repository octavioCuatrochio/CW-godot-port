using System.Collections.Generic;

namespace Assets.Scripts.Game;

internal class ReportSystem
{
	private class SuspectData : Convertible
	{
		public SuspectStats Stats;

		public readonly List<int> CheatReporters = new List<int>();

		public readonly List<int> AbuseReporters = new List<int>();

		public readonly List<int> BugUsageReporters = new List<int>();

		public void Convert(Dictionary<string, object> dict, bool isWrite)
		{
			dict.Add("cheat", CheatReporters);
			dict.Add("abuse", AbuseReporters);
			dict.Add("bug_usage", BugUsageReporters);
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			Stats.Convert(dictionary, isWrite);
			dict.Add("stats", dictionary);
		}
	}

	private static ReportSystem _instance;

	private readonly Dictionary<int, SuspectData> _clientSuspects = new Dictionary<int, SuspectData>();

	private readonly Dictionary<int, SuspectData> _serverSuspects = new Dictionary<int, SuspectData>();

	public static ReportSystem Instance => _instance ?? (_instance = new ReportSystem());

	private ReportSystem()
	{
	}

	public bool ClientAddSuspect(int suspectUid, int reporterUid, ReportType type)
	{
		if (!_clientSuspects.ContainsKey(suspectUid))
		{
			_clientSuspects.Add(suspectUid, new SuspectData());
		}
		switch (type)
		{
		case ReportType.Abuse:
			if (_clientSuspects[suspectUid].AbuseReporters.Contains(reporterUid))
			{
				return false;
			}
			_clientSuspects[suspectUid].AbuseReporters.Add(reporterUid);
			break;
		case ReportType.BugUsage:
			if (_clientSuspects[suspectUid].BugUsageReporters.Contains(reporterUid))
			{
				return false;
			}
			_clientSuspects[suspectUid].BugUsageReporters.Add(reporterUid);
			break;
		case ReportType.Cheating:
			if (_clientSuspects[suspectUid].CheatReporters.Contains(reporterUid))
			{
				return false;
			}
			_clientSuspects[suspectUid].CheatReporters.Add(reporterUid);
			break;
		}
		foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
		{
			if ((int)allPlayer.UserID == suspectUid)
			{
				EventFactory.Call("ChatMessage", new object[3]
				{
					ChatInfo.gameflow_message,
					string.Empty,
					Language.SuspectedUser + " " + allPlayer.Nick
				});
			}
		}
		return true;
	}

	public bool ServerAddSuspect(int suspectUid, int reporterUid, ReportType type)
	{
		if (!_serverSuspects.ContainsKey(suspectUid))
		{
			_serverSuspects.Add(suspectUid, new SuspectData());
		}
		switch (type)
		{
		case ReportType.Abuse:
			if (_serverSuspects[suspectUid].AbuseReporters.Contains(reporterUid))
			{
				return false;
			}
			_serverSuspects[suspectUid].AbuseReporters.Add(reporterUid);
			break;
		case ReportType.BugUsage:
			if (_serverSuspects[suspectUid].BugUsageReporters.Contains(reporterUid))
			{
				return false;
			}
			_serverSuspects[suspectUid].BugUsageReporters.Add(reporterUid);
			break;
		case ReportType.Cheating:
			if (_serverSuspects[suspectUid].CheatReporters.Contains(reporterUid))
			{
				return false;
			}
			_serverSuspects[suspectUid].CheatReporters.Add(reporterUid);
			break;
		}
		foreach (ServerNetPlayer serverNetPlayer in Peer.ServerGame.ServerNetPlayers)
		{
			if ((int)serverNetPlayer.UserID == suspectUid)
			{
				_serverSuspects[suspectUid].Stats = new SuspectStats(serverNetPlayer.Stats);
			}
		}
		return true;
	}

	public void ClearReportList(int uid)
	{
		foreach (KeyValuePair<int, SuspectData> clientSuspect in _clientSuspects)
		{
			clientSuspect.Value.AbuseReporters.Remove(uid);
			clientSuspect.Value.BugUsageReporters.Remove(uid);
			clientSuspect.Value.CheatReporters.Remove(uid);
		}
		foreach (KeyValuePair<int, SuspectData> serverSuspect in _serverSuspects)
		{
			serverSuspect.Value.AbuseReporters.Remove(uid);
			serverSuspect.Value.BugUsageReporters.Remove(uid);
			serverSuspect.Value.CheatReporters.Remove(uid);
		}
	}

	public void SaveSuspects()
	{
		Dictionary<int, object> dictionary = new Dictionary<int, object>();
		foreach (KeyValuePair<int, SuspectData> serverSuspect in _serverSuspects)
		{
			Dictionary<string, object> dictionary2 = new Dictionary<string, object>();
			serverSuspect.Value.Convert(dictionary2, isWrite: true);
			dictionary.Add(serverSuspect.Key, dictionary2);
		}
		if (dictionary.Count != 0)
		{
			string data = ArrayUtility.ToJSON(dictionary);
			HtmlLayer.SendCompressed("adm.php?q=suspecter/report", data, delegate
			{
			}, delegate
			{
			});
		}
	}
}
