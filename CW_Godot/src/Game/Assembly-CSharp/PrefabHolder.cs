using System;
using System.Collections;
using CW.Port;
using CW.UI;

[Serializable]
internal class PrefabHolder
{
	private Downloader _downloader;

	private CW.Port.Object _mainAsset;

	public string FileNameWithoutExtension => _downloader.FileNameWithoutExtension;

	public bool MainAssetLoaded => _mainAsset != null;

	public void Init(Downloader downloader)
	{
		_downloader = downloader;
	}

	public async CW.Port.Routine LoadAllAsync()
	{
		if (Main.ExternalContent && !MainAssetLoaded)
		{
			AssetBundleRequest op = null;
			if ((bool)_downloader.AssetBundle)
			{
				op = _downloader.AssetBundle.LoadAsync(string.Empty, typeof(CW.Port.Object));
				op.priority = 0;
			}
			else
			{
				_mainAsset = null;
			}
			await op;
		}
	}

	public async CW.Port.Routine LoadAllAsyncNoError()
	{
		if (Main.ExternalContent && !MainAssetLoaded)
		{
			AssetBundleRequest op = _downloader.AssetBundle.LoadAsync(string.Empty, typeof(CW.Port.Object));
			op.priority = 0;
			await op;
		}
	}

	public GameObject Generate()
	{
		if (Main.ExternalContent)
		{
			if (_downloader.AssetBundle == null)
			{
				return null;
			}
			if (!MainAssetLoaded)
			{
				_mainAsset = _downloader.AssetBundle.mainAsset;
			}
		}
		else if (!MainAssetLoaded)
		{
			string assetPath = "Assets/" + _downloader.Url.Replace(CW.Port.App.dataPath, string.Empty).Replace("file://", string.Empty);
			_mainAsset = Resources.LoadAssetAtPath(assetPath, typeof(GameObject));
		}
		return (GameObject)_mainAsset;
	}

	public void Unload()
	{
		if (_mainAsset != null)
		{
			if (Main.ExternalContent && CVars.n_unloadAssetBundle)
			{
				CW.Port.Object.DestroyImmediate(_mainAsset, allowDestroyingAssets: true);
			}
			_mainAsset = null;
		}
		if (Main.ExternalContent && CVars.n_unloadAssetBundle)
		{
			_downloader.Unload();
		}
	}
}
