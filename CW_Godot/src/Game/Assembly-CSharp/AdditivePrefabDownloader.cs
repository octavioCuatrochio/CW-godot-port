using System.Collections.Generic;
using PrefabDownloadNamespace;
using CW.Port;
using CW.UI;

internal class AdditivePrefabDownloader : MonoBehaviour
{
	private static AdditivePrefabDownloader I;

	private static bool UseCache;

	private Dictionary<string, Prefab> data = new Dictionary<string, Prefab>();

	private void Awake()
	{
		if (I == null)
		{
			I = this;
		}
	}

	public static void Download(string name, OnPrefabDownloaded done)
	{
		if ((bool)I)
		{
			I.DownloadPrefab(name, done);
		}
	}

	private void DownloadPrefab(string name, OnPrefabDownloaded done)
	{
		if (data.TryGetValue(name, out var value))
		{
			done(value);
			return;
		}
		string text = WWWUtil.AdditiveAsset(name);
		if (Main.ExternalContent)
		{
			if (CVars.IsStandaloneRealm)
			{
				AssetBundleCreateRequest createRequest = StandaloneCacher.GetCreateRequest(text, Globals.I.content_version);
				if (createRequest != null)
				{
					value = new Prefab();
					data.Add(name, value);
					CW.Port.Routine.Start(this, value.StandaloneDownloadFromCache(done, createRequest, text));
					return;
				}
			}
			CW.Port.WebRequest www = ((UseCache && !CVars.IsStandaloneRealm) ? CW.Port.WebRequest.LoadFromCacheOrDownload(text, Globals.I.content_version) : new CW.Port.WebRequest(text));
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info(text);
			}
			value = new Prefab(www);
			data.Add(name, value);
			CW.Port.Routine.Start(this, value.Download(done));
		}
		else
		{
			value = new Prefab();
			value.obj = (GameObject)Resources.LoadAssetAtPath("Assets" + text.Replace(CW.Port.App.dataPath, string.Empty).Replace("file://", string.Empty), typeof(GameObject));
			data.Add(name, value);
			done(value);
		}
	}
}
