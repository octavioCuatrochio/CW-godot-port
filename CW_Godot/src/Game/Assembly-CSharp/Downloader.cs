using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/Downloader")]
internal class Downloader : MonoBehaviour
{
	private bool _repeatAtFail = true;

	private int _maxTryCount = 100;

	public string FileNameWithoutExtension = string.Empty;

	public string Url = string.Empty;

	private CW.Port.WebRequest www;

	private AssetBundle assetBundle;

	private AssetBundle parentAssetBundle;

	private DownloaderFinishedDownload finish;

	private bool finished;

	private string errorString = string.Empty;

	private string contentHost = string.Empty;

	private long _fileSize;

	private int _version;

	private eTimer timer = new eTimer();

	private float tempRate;

	private float prevSize;

	public AssetBundle Asset => assetBundle;

	public bool Finished => finished;

	public float DownloadedSize
	{
		get
		{
			if (assetBundle != null)
			{
				return _fileSize;
			}
			if (www == null || www.error != null)
			{
				return 0f;
			}
			if (www.isDone)
			{
				return _fileSize;
			}
			return www.progress * (float)_fileSize;
		}
	}

	public float FileSize => _fileSize;

	public AssetBundle AssetBundle
	{
		get
		{
			return assetBundle;
		}
		set
		{
			assetBundle = value;
		}
	}

	public float RatePerSecond
	{
		get
		{
			if (!timer.Enabled || timer.Elapsed >= 1f)
			{
				tempRate = DownloadedSize - prevSize;
				prevSize = DownloadedSize;
				timer.Start();
			}
			return tempRate;
		}
	}

	private static byte[] DecryptionMethod(byte[] bytes)
	{
		for (int i = 0; i < bytes.Length; i++)
		{
			bytes[i] ^= 71;
		}
		return bytes;
	}

	private static void Create(ref CW.Port.WebRequest www, string url, int version = 0)
	{
		if (url.Contains("unity3d") && CVars.UseUnityCache && !Peer.Dedicated && !CVars.IsStandaloneRealm)
		{
			bool flag = Caching.IsVersionCached(url, version);
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info("LoadFromCacheOrDownload " + version + " cached = " + flag + "\n" + url);
			}
			www = CW.Port.WebRequest.LoadFromCacheOrDownload(url, version);
		}
		else
		{
			if (CVars.n_httpDebug)
			{
				CW.Port.Log.Info("new WWW\n" + url);
			}
			www = new CW.Port.WebRequest(url);
		}
		if (www != null)
		{
			www.threadPriority = ThreadPriority.Low;
		}
		if (CVars.n_httpAssetsDebug)
		{
			Console.print("Downloading: " + url, Color.yellow);
		}
	}

	public static void Delete(ref CW.Port.WebRequest www)
	{
		if (www != null && www.error == null && www.isDone)
		{
			www.Dispose();
		}
		www = null;
	}

	public void Download(string url, DownloaderFinishedDownload finish, bool repeatAtFail, int maxTryCount)
	{
		_repeatAtFail = repeatAtFail;
		_maxTryCount = maxTryCount;
		finished = false;
		Url = url;
		FileNameWithoutExtension = Path.GetFileNameWithoutExtension(Url);
		this.finish = finish;
		CW.Port.Routine.Start(this, DownloadEnumerator(url));
	}

	private async CW.Port.Routine DownloadEnumerator(string contenturl)
	{
		if ((bool)assetBundle)
		{
			await CW.Port.Wait.EndOfFrame;
			finished = true;
			finish(this);
			return;
		}
		int maxCount = _maxTryCount;
		int tryCount = 0;
		while (www == null || !www.isDone || www.error != null)
		{
			contentHost = WWWUtil.ContentHost;
			string url = contentHost + contenturl;
			await CW.Port.Wait.EndOfFrame;
			tryCount++;
			if (tryCount > maxCount || (!_repeatAtFail && tryCount > 1))
			{
				break;
			}
			if (url.Contains(".unity3d"))
			{
				await CW.Port.Routine.Start(this, DownloadMeta(url));
			}
			Delete(ref www);
			if (CVars.IsStandaloneRealm)
			{
				AssetBundleCreateRequest assetCreateRequest = StandaloneCacher.GetCreateRequest(url, _version);
				if (assetCreateRequest != null)
				{
					await assetCreateRequest;
					if (assetCreateRequest.assetBundle != null)
					{
						assetBundle = assetCreateRequest.assetBundle;
						await CW.Port.Wait.EndOfFrame;
						finished = true;
						finish(this);
						return;
					}
					CW.Port.Log.Warning("Can't load asset from cache");
				}
			}
			Create(ref www, url, _version);
			await CW.Port.Routine.Start(this, ReloadByTimeout(url));
			if (www == null)
			{
				continue;
			}
			if (OnError(www))
			{
				await CW.Port.Wait.Seconds(5f);
			}
			else if (Main.ExternalContent && (url.Contains(".unity3d") || url.Contains(".prefab")))
			{
				if (CVars.n_httpAssetsDebug)
				{
					Console.print(url + " Downloaded");
				}
				if (url.Contains("_cache_") || url.Contains("_newWWW_"))
				{
					await CW.Port.Routine.Start(this, InitEncryptedBundle(url, tryCount));
				}
				else
				{
					InitBundle(tryCount, url);
				}
			}
		}
		Delete(ref www);
		await CW.Port.Wait.EndOfFrame;
		finished = true;
		finish(this);
	}

	private void InitBundle(int tryCount, string url)
	{
		try
		{
			if (www.error == null)
			{
				if (CVars.IsStandaloneRealm)
				{
					StandaloneCacher.Cache(www.bytes, url, _version);
				}
				assetBundle = www.assetBundle;
			}
			else
			{
				CW.Port.Log.Info("www.error " + www.error);
			}
		}
		catch (Exception innerException)
		{
			CW.Port.Log.Warning(new Exception("[" + tryCount + "]" + url, innerException));
			Delete(ref www);
			contentHost = WWWUtil.GetRandomContentServer();
			assetBundle = null;
		}
	}

	private async CW.Port.Routine DownloadMeta(string url)
	{
		Delete(ref www);
		string metaUrl = url.Replace(".unity3d", ".meta");
		metaUrl = metaUrl + "?v=" + (int)DateTime.Now.TimeOfDay.TotalSeconds;
		Create(ref www, metaUrl);
		await www;
		if (OnError(www))
		{
			await CW.Port.Wait.Seconds(5f);
			return;
		}
		string stringTime = string.Empty;
		if (www.responseHeaders.TryGetValue("LAST-MODIFIED", out stringTime))
		{
			DateTime datetime = default;
			if (DateTime.TryParse(stringTime, out datetime))
			{
				_version = Godot.Mathf.Abs((int)datetime.TimeOfDay.TotalSeconds);
			}
		}
		if (CVars.n_httpDebug)
		{
			Console.print("stringTime " + stringTime + "\nurl = " + metaUrl, Color.yellow);
		}
		if (www.error == null)
		{
			Dictionary<string, object> dict = ArrayUtility.FromJSON(www.text, string.Empty);
			if (dict != null)   // the CDN serves the <map>_add metas empty (200, 0 bytes): no size to read
			{
				JSON.ReadWrite(dict, "size", ref _fileSize, isWrite: false);
			}
		}
		else
		{
			CW.Port.Log.Info("www.error " + www.error + " " + url);
		}
	}

	private async CW.Port.Routine ReloadByTimeout(string url)
	{
		float progress = 0f;
		float time = 0f;
		while (www != null && !www.isDone)
		{
			if (progress < www.progress)
			{
				progress = www.progress;
				time = 0f;
			}
			else
			{
				time += 0.2f;
				if (time > 8f)
				{
					CW.Port.Log.Warning(url + " TimeoutDrop");
					Delete(ref www);
					contentHost = WWWUtil.GetRandomContentServer();
					break;
				}
			}
			await CW.Port.Wait.Seconds(0.2f);
		}
	}

	private async CW.Port.Routine InitEncryptedBundle(string url, int tryCount)
	{
		byte[] encryptedData;
		if (CVars.UseUnityCache)
		{
			TextAsset textAsset = (TextAsset)www.assetBundle.Load(Path.GetFileNameWithoutExtension(url), typeof(TextAsset));
			encryptedData = textAsset.bytes;
			parentAssetBundle = www.assetBundle;
		}
		else
		{
			encryptedData = www.bytes;
		}
		byte[] decryptedData = DecryptionMethod(encryptedData);
		AssetBundleCreateRequest acr = AssetBundle.CreateFromMemory(decryptedData);
		await acr;
		try
		{
			if (www.error == null)
			{
				assetBundle = acr.assetBundle;
			}
			else
			{
				CW.Port.Log.Info("www.error " + www.error);
			}
		}
		catch (Exception ex)
		{
			CW.Port.Log.Warning(new Exception(innerException: ex, message: "[" + tryCount + "]" + url));
			Delete(ref www);
			contentHost = WWWUtil.GetRandomContentServer();
			assetBundle = null;
		}
	}

	private bool OnError(CW.Port.WebRequest www)
	{
		if (www.error != null && _repeatAtFail)
		{
			if (www.error != errorString)
			{
				CW.Port.Log.Warning(new Exception("Downloader exception at " + www.url + ": " + www.error));
				errorString = www.error;
			}
			contentHost = WWWUtil.GetRandomContentServer();
			return true;
		}
		return false;
	}

	public void Unload()
	{
		CW.Port.Invokes.CancelInvoke(this);
		CW.Port.Routine.StopAll(this);
		if ((bool)assetBundle)
		{
			assetBundle.Unload(unloadAllLoadedObjects: true);
			CW.Port.Object.DestroyImmediate(assetBundle, allowDestroyingAssets: true);
			assetBundle = null;
		}
		if ((bool)parentAssetBundle)
		{
			parentAssetBundle.Unload(unloadAllLoadedObjects: true);
			CW.Port.Object.DestroyImmediate(parentAssetBundle, allowDestroyingAssets: true);
			parentAssetBundle = null;
		}
	}
}
