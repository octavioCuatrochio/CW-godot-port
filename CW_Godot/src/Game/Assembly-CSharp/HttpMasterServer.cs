using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class HttpMasterServer
{
	public string masterserverIP = string.Empty;

	public string masterserverURI = string.Empty;

	public static HttpMasterServer instance;

	public static HostInfo[] collectedHosts;

	public static bool queued;

	public static HttpMasterServer I
	{
		get
		{
			if (instance == null)
			{
				instance = new HttpMasterServer();
			}
			return instance;
		}
	}

	public static HostInfo[] PollHostList()
	{
		return collectedHosts;
	}

	public static void ClearHostList()
	{
		collectedHosts = null;
	}

	public static void RequestHostList(string realm)
	{
		if (!queued)
		{
			queued = true;
			if (CVars.realm == "local")
			{
				HtmlLayer.RequestCompressed("ms/?action=list&realm=" + CVars.realm, RequestHostListFinished, RequestHostListFailed, string.Empty, string.Empty);
			}
			else
			{
				HtmlLayer.RequestCompressed("?action=gethosts&type=with_friends&version=" + CVars.Version, RequestHostListFinished, RequestHostListFailed, string.Empty, string.Empty);
			}
		}
	}

	private static void RequestHostListFinished(string text, string url)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		queued = false;
		try
		{
			Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
			Main.CheckVersion(dictionary);
			if (dictionary["hosts"] is Dictionary<string, object>[] array)
			{
				collectedHosts = new HostInfo[array.Length];
				for (int i = 0; i < array.Length; i++)
				{
					collectedHosts[i] = new HostInfo();
					collectedHosts[i].Read(array[i]);
				}
			}
			Peer.GamesListLoaded = true;
		}
		catch (Exception innerException)
		{
			CW.Port.Log.Info(new Exception("URL:" + url, innerException));
			throw;
		}
	}

	private static void RequestHostListFailed(Exception e, string url)
	{
		queued = false;
		CW.Port.Log.Info(e);
	}

	public static void RegisterHost(string realm, string ip, string port, string data)
	{
		HtmlLayer.SendCompressed("ms/?action=register", data, RegisterFinished, RegisterFailed);
	}

	private static void RegisterFinished(string text, string url)
	{
	}

	private static void RegisterFailed(Exception e, string url)
	{
	}

	public static void UnregisterHost(string realm, string ip, string port)
	{
	}

	public static void UnregisterHost()
	{
	}
}
