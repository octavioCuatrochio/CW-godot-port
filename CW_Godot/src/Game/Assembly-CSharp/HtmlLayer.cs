using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ComponentAce.Compression.Libs.zlib;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/HtmlLayer")]
internal class HtmlLayer : SingletoneComponent<HtmlLayer>
{
	public static Hashtable headers = new Hashtable();

	public static float failDelay = 5f;

	private static DateTime? utcStart;

	private static DateTime? utcNow;

	private static float lastUpdateTime = -1f;

	private int utcServerTime;

	private int utcLocalTime;

	private List<string> cookies = new List<string>();

	private static DateTime UtcStart
	{
		get
		{
			DateTime? dateTime = utcStart;
			if (!dateTime.HasValue)
			{
				utcStart = new DateTime(1970, 1, 1);
			}
			return utcStart.Value;
		}
	}

	private static DateTime UtcNow
	{
		get
		{
			if (!((CW.Port.GameTime.realtimeSinceStartup) - lastUpdateTime > 0.1f))
			{
				DateTime? dateTime = utcNow;
				if (dateTime.HasValue)
				{
					goto IL_0043;
				}
			}
			utcNow = DateTime.UtcNow;
			lastUpdateTime = (CW.Port.GameTime.realtimeSinceStartup);
			goto IL_0043;
			IL_0043:
			return utcNow.Value;
		}
	}

	private int deltaUtc => (int)(UtcNow - UtcStart).TotalSeconds - utcLocalTime;

	public static int serverUtc => CW.Dev.Oracle.Clock ? CW.Dev.Oracle.VirtualUtc : SingletoneComponent<HtmlLayer>.Instance.utcServerTime + SingletoneComponent<HtmlLayer>.Instance.deltaUtc;   // oracle: frames, not the wall clock

	public static List<string> Cookies
	{
		get
		{
			return SingletoneComponent<HtmlLayer>.instance.cookies;
		}
		set
		{
			SingletoneComponent<HtmlLayer>.instance.cookies = value;
		}
	}

	private async CW.Port.Routine DirectRequestCorotine(string url, RequestFinished finished = null, RequestFailed failed = null)
	{
		string responce = string.Empty;
		Request request = new Request("GET", url, useCache: true);
		byte[] bytes = new byte[0];
		request.bytes = bytes;
		request.Send();
		while (!request.isDone)
		{
			await CW.Port.Wait.Seconds(0.5f);
		}
		if (request.exception != null && failed != null)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info(url);
			}
			failed(request.exception, url);
			return;
		}
		await CW.Port.Wait.Seconds(0.5f);
		responce = SimpleZlib.Decompress(request.response.bytes);
		if (string.IsNullOrEmpty(responce))
		{
			responce = Encoding.UTF8.GetString(request.response.bytes);
		}
		if (string.IsNullOrEmpty(responce))
		{
			responce = "NULL";
		}
		if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info("RESPONCE: " + responce);
		}
		finished?.Invoke(responce, url);
	}

	public static void DirectRequest(string url, RequestFinished finished = null, RequestFailed failed = null)
	{
		CW.Port.Routine.Start(SingletoneComponent<HtmlLayer>.instance, SingletoneComponent<HtmlLayer>.instance.DirectRequestCorotine(url, finished, failed));
	}

	public async CW.Port.Routine AsyncRequest(string actions, RequestFinished finished = null, RequestFailed failed = null, string postUnencoded = "", string postEncoded = "", bool decompress = false)
	{
		string request_uri = actions + "&expire=" + (double)(serverUtc + 3600);
		string url = CVars.n_protocol + WWWUtil.databaseWWW + request_uri + "&sig=" + Crypt.getMD5Hash(Main.AuthData.sharedSecret + request_uri + postUnencoded);
		if (CVars.n_httpDebug)
		{
			Console.print(url, Color.yellow);
		}
		string responce = string.Empty;
		Request request = new Request("POST", url, useCache: true);
		byte[] bytes = new byte[1];
		request.bytes = bytes;
		request.Send();
		while (!request.isDone)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		if (request.exception != null && failed != null)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info(url);
			}
			failed(request.exception, url);
			return;
		}
		await CW.Port.Wait.EndOfFrame;
		responce = SimpleZlib.Decompress(request.response.bytes);
		if (string.IsNullOrEmpty(responce))
		{
			responce = Encoding.UTF8.GetString(request.response.bytes);
		}
		if (string.IsNullOrEmpty(responce))
		{
			responce = "NULL";
		}
		if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info("url: " + url + " \nRESPONSE: " + responce);
		}
		finished?.Invoke(responce, url);
	}

	public static void Request(string actions, RequestFinished finished = null, RequestFailed failed = null, string postUnencoded = "", string postEncoded = "")
	{
		CW.Port.Routine.Start(SingletoneComponent<HtmlLayer>.instance, SingletoneComponent<HtmlLayer>.instance.AsyncRequest(actions, finished, failed, postUnencoded, postEncoded));
	}

	public static void RequestCompressed(string actions, RequestFinished finished = null, RequestFailed failed = null, string postUnencoded = "", string postEncoded = "")
	{
		CW.Port.Routine.Start(SingletoneComponent<HtmlLayer>.instance, SingletoneComponent<HtmlLayer>.instance.AsyncRequest(actions, finished, failed, postUnencoded, postEncoded, decompress: true));
	}

	public async CW.Port.Routine AsyncSendCompressed(string actions, string data, RequestFinished finished = null, RequestFailed failed = null)
	{
		string request_uri = actions + "&expire=" + (double)(serverUtc + 3600);
		string url = CVars.n_protocol + WWWUtil.databaseWWW + request_uri + "&sig=" + Crypt.getMD5Hash(Main.AuthData.sharedSecret + request_uri + "json=" + data);
		string responce = string.Empty;
		Request request = new Request("POST", url, useCache: true);
		byte[] bytes = new byte[0];
		bytes = SimpleZlib.CompressToBytes(data, 9);
		request.bytes = bytes;
		request.Send();
		while (!request.isDone)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		if (request.exception != null && failed != null)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info(url);
			}
			failed(request.exception, url);
			return;
		}
		await CW.Port.Wait.EndOfFrame;
		responce = SimpleZlib.Decompress(request.response.bytes);
		if (string.IsNullOrEmpty(responce))
		{
			responce = Encoding.UTF8.GetString(request.response.bytes);
		}
		if (string.IsNullOrEmpty(responce))
		{
			responce = "NULL";
		}
		if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info("url : " + url + " \nRESPONCE: " + responce);
		}
		finished?.Invoke(responce, url);
	}

	public async CW.Port.Routine AsyncSendFile(string actions, byte[] data, RequestFinished finished = null, RequestFailed failed = null)
	{
		double expire_time = serverUtc + 3600;
		string url = CVars.n_protocol + WWWUtil.databaseWWW + actions;
		string responce = string.Empty;
		Request request = new Request("POST", url, useCache: false, isFile: true);
		byte[] bytes = new byte[0];
		bytes = data;
		request.bytes = bytes;
		request.Send();
		while (!request.isDone)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		if (request.exception != null && failed != null)
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info(url);
			}
			failed(request.exception, url);
			return;
		}
		await CW.Port.Wait.EndOfFrame;
		responce = SimpleZlib.Decompress(request.response.bytes);
		if (string.IsNullOrEmpty(responce))
		{
			responce = Encoding.UTF8.GetString(request.response.bytes);
		}
		if (string.IsNullOrEmpty(responce))
		{
			responce = "NULL";
		}
		if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info("url : " + url + " \nRESPONCE: " + responce);
		}
		finished?.Invoke(responce, url);
	}

	private void CheckCookie(CW.Port.WebRequest client)
	{
		if (headers.Count < 1 && client.responseHeaders.ContainsKey("SET-COOKIE"))
		{
			headers.Clear();
			headers.Add("COOKIE", client.responseHeaders["SET-COOKIE"]);
		}
	}

	public static void SendCompressed(string actions, string data, RequestFinished finished = null, RequestFailed failed = null)
	{
		CW.Port.Routine.Start(SingletoneComponent<HtmlLayer>.instance, SingletoneComponent<HtmlLayer>.instance.AsyncSendCompressed(actions, data, finished, failed));
	}

	public static void SendFile(string actions, byte[] data, RequestFinished finished = null, RequestFailed failed = null)
	{
		CW.Port.Routine.Start(SingletoneComponent<HtmlLayer>.instance, SingletoneComponent<HtmlLayer>.instance.AsyncSendFile(actions, data, finished, failed));
	}

	public static void ExceptionRequest(string actions, RequestFinished finished = null, RequestFailed failed = null, string postUnencoded = "", string postEncoded = "")
	{
		string text = actions + "&expire=" + (double)(serverUtc + 3600);
		string url = CVars.n_protocol + Globals.I.exceptionWWW + text + "&sig=";
		BaseHttpRequest baseHttpRequest = ((CVars.n_unityhttp || Peer.Dedicated) ? GameObject.Find("net").AddComponent<UnityHttpRequest>() : GameObject.Find("net").AddComponent<BaseHttpRequest>());
		baseHttpRequest.Init(finished, failed, string.Empty);
		baseHttpRequest.Download(url, postEncoded);
	}

	public static void InitServerTime(Dictionary<string, object> dict)
	{
		SingletoneComponent<HtmlLayer>.Instance.utcLocalTime = (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
		JSON.ReadWrite(dict, "time", ref SingletoneComponent<HtmlLayer>.Instance.utcServerTime, isWrite: false);
		if (CVars.n_httpDebug)
		{
			Console.print("Local time is " + SingletoneComponent<HtmlLayer>.Instance.utcLocalTime, Color.yellow);
			Console.print("Server time is " + SingletoneComponent<HtmlLayer>.Instance.utcServerTime, Color.yellow);
		}
	}
}
