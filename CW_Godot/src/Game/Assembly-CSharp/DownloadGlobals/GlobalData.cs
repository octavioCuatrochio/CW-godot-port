using System;
using System.Collections.Generic;
using JsonFx.Json;
using CW.Port;
using CW.UI;

namespace DownloadGlobals;

internal class GlobalData<T> : IDataDownloader
{
	public T Data;

	private bool _isDone;

	private bool _isSuccess;

	private bool _isError;

	private DownloadGlobal download;

	private string Key = string.Empty;

	private string uri = string.Empty;

	public bool IsDone => _isDone;

	public bool IsSuccess => _isSuccess;

	public bool IsError => _isError;

	public GlobalData(string uri, string Key = "")
	{
		this.uri = uri;
		this.Key = Key;
	}

	public void Download()
	{
		_isSuccess = false;
		_isDone = false;
		download = new DownloadGlobal();
		download.URL = uri;
		download.GetResponce(Success, Failed);
	}

	private void Success(string json, string url)
	{
		try
		{
			if (string.IsNullOrEmpty(Key))
			{
				Data = (T)(object)JsonToDict(json);
			}
			else
			{
				Data = (T)JsonToDict(json)[Key];
			}
			_isSuccess = true;
		}
		catch (Exception innerException)
		{
			_isError = true;
			_isSuccess = false;
			CW.Port.Log.Info(new Exception("\n Key: " + Key + " \n URL: " + url + " JSON:\n" + json, innerException));
		}
		_isDone = true;
	}

	/// port: a table bundled with the game (res://data/lang/..), parsed as if downloaded
	public void LoadLocal(string json, string source)
	{
		_isSuccess = false;
		_isDone = false;
		Success(json, source);
	}

	private void Failed(Exception e, string url)
	{
		CW.Port.Log.Info("Download failed " + url + "\n" + e);
		_isError = true;
		_isDone = true;
	}

	protected Dictionary<string, object> JsonToDict(string json)
	{
		return (Dictionary<string, object>)JsonReader.Deserialize(json);
	}
}
