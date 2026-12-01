using System;
using System.Collections.Generic;

[Serializable]
internal class StateDownloader
{
	public string Name = string.Empty;

	private List<string> _urls = new List<string>();

	private StateDownloaderFinishedCallback _finish;

	private StateDownloaderFinishedCallback _finishCallback;

	public void Init(StateDownloaderFinishedCallback finish, StateDownloaderFinishedCallback finishCallback = null)
	{
		_finish = finish;
		_finishCallback = finishCallback;
	}

	public void Download(string url)
	{
		_urls.Add(url);
	}

	public void Finish(List<Downloader> downloaders)
	{
		if (_finish != null)
		{
			_finish();
		}
		if (_finishCallback != null)
		{
			_finishCallback();
		}
	}

	public bool IsFinished(List<Downloader> downloaders)
	{
		foreach (string url in _urls)
		{
			bool flag = false;
			foreach (Downloader downloader in downloaders)
			{
				if (downloader.Url == url && downloader.Finished)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return false;
			}
		}
		return true;
	}

	public float Progress(List<Downloader> downloaders)
	{
		float num = 0f;
		float num2 = 0f;
		for (int i = 0; i < _urls.Count; i++)
		{
			for (int j = 0; j < downloaders.Count; j++)
			{
				if (downloaders[j].Url == _urls[i])
				{
					if (downloaders[j].FileSize == 0f)
					{
						return 1f;
					}
					num += downloaders[j].DownloadedSize;
					num2 += downloaders[j].FileSize;
				}
			}
		}
		return num / num2;
	}

	public List<Downloader> GetDownloaders(List<Downloader> downloaders)
	{
		List<Downloader> list = new List<Downloader>();
		foreach (string url in _urls)
		{
			foreach (Downloader downloader in downloaders)
			{
				if (downloader.Url == url)
				{
					list.Add(downloader);
				}
			}
		}
		return list;
	}
}
