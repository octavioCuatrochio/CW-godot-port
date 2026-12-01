using System.Collections;
using CW.Port;
using CW.UI;

namespace PrefabDownloadNamespace;

internal class Prefab
{
	private CW.Port.WebRequest www;

	public AssetBundle bundle;

	public GameObject obj;

	public Prefab(CW.Port.WebRequest www)
	{
		this.www = www;
	}

	public Prefab()
	{
	}

	public async CW.Port.Routine Download(OnPrefabDownloaded done)
	{
		while (!www.isDone)
		{
			await CW.Port.Wait.Seconds(0.1f);
		}
		if (www.error == null)
		{
			if (CVars.IsStandaloneRealm)
			{
				StandaloneCacher.Cache(www.bytes, www.url, Globals.I.content_version);
			}
			bundle = www.assetBundle;
			done?.Invoke(this);
		}
		else if (CVars.n_httpDebug)
		{
			CW.Port.Log.Info(www.error);
		}
	}

	internal async CW.Port.Routine StandaloneDownloadFromCache(OnPrefabDownloaded done, AssetBundleCreateRequest request, string url)
	{
		await request;
		bundle = request.assetBundle;
		done?.Invoke(this);
	}
}
