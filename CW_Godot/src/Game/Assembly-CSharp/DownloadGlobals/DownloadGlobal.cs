using System;
using CW.Port;
using CW.UI;

namespace DownloadGlobals;

internal class DownloadGlobal
{
	public static bool debug;

	public bool success;

	public bool IsDone;

	public string URL = string.Empty;

	protected string responce = string.Empty;

	private RequestFinished finished = (string text, string url) =>
	{
	};

	private RequestFailed failed = (Exception e, string url) =>
	{
	};

	public DownloadGlobal()
	{
	}

	public DownloadGlobal(string URL)
	{
		this.URL = URL;
		GetResponce();
	}

	public void GetResponce(RequestFinished finished, RequestFailed failed)
	{
		this.finished = finished;
		this.failed = failed;
		success = false;
		if (!string.IsNullOrEmpty(URL))
		{
			HtmlLayer.DirectRequest(URL, Success, Failed);
		}
	}

	public void GetResponce()
	{
		success = false;
		HtmlLayer.DirectRequest(URL, Success, Failed);
	}

	public void GetJSon(out string json)
	{
		json = responce;
	}

	protected void Failed(Exception e, string url = "")
	{
		success = false;
		if (debug)
		{
			CW.Port.Log.Info("ConnectError to: \n" + url);
			CW.Port.Log.Error(e);
		}
		IsDone = true;
		failed(e, url);
	}

	protected void Success(string text, string url)
	{
		success = true;
		if (debug)
		{
			CW.Port.Log.Info("ConnectSuccess to: " + url);
			CW.Port.Log.Info("JSON: \n" + text);
		}
		responce = text;
		IsDone = true;
		finished(text, url);
	}
}
