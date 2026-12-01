using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using CW.Port;
using CW.UI;

public class ServerManagerCommunicator : SingletoneForm<ServerManagerCommunicator>
{
	private const int ServerManagerPort = 13000;

	private const float KeepAliveSendInterval = 30f;

	private int _lastPlayersCount;

	private int _lastMatchesCount;

	private async CW.Port.Routine Start()
	{
		while (true)
		{
			await CW.Port.Wait.Seconds(30f);
			Dictionary<string, object> param = new Dictionary<string, object> { { "command", "room_keepalive" } };
			Dictionary<string, object> args = new Dictionary<string, object>
			{
				{
					"process_id",
					Process.GetCurrentProcess().Id
				},
				{ "players_count", _lastPlayersCount },
				{ "matches_count", _lastMatchesCount },
				{
					"match_state",
					Peer.ServerGame.MatchState
				},
				{
					"next_event_time",
					Peer.ServerGame.ElapsedNextEventTime
				}
			};
			param.Add("params", args);
			Post(param);
		}
	}

	public void SendCurrentPlayersCount(int playersCount)
	{
		_lastPlayersCount = playersCount;
	}

	public void SendMatchesLeftCount(int matchesCount)
	{
		_lastMatchesCount = matchesCount;
	}

	private void Post(Dictionary<string, object> postData)
	{
		try
		{
			string requestUriString = "http://" + Peer.Info.Ip + ":" + 13000;
			HttpWebRequest httpWebRequest = (HttpWebRequest)System.Net.WebRequest.Create(requestUriString);
			httpWebRequest.ContentType = "application/json";
			httpWebRequest.Method = "POST";
			httpWebRequest.BeginGetRequestStream((IAsyncResult result) =>
			{
				GetRequestStreamCallback(result, postData);
			}, httpWebRequest);
		}
		catch (Exception ex)
		{
			CW.Port.Log.Error("Can't send data to server manager: " + ex.Message);
		}
	}

	private void GetRequestStreamCallback(IAsyncResult result, Dictionary<string, object> postData)
	{
		try
		{
			HttpWebRequest httpWebRequest = (HttpWebRequest)result.AsyncState;
			Stream stream = httpWebRequest.EndGetRequestStream(result);
			using StreamWriter streamWriter = new StreamWriter(stream);
			string value = ArrayUtility.ToJSON(postData);
			streamWriter.Write(value);
			streamWriter.Flush();
			streamWriter.Close();
		}
		catch (Exception ex)
		{
			CW.Port.Log.Error("Can't send data to server manager on get request stream callback: " + ex.Message);
		}
	}
}
