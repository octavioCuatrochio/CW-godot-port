using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class ModIconsDownloader : MonoBehaviour
{
	public static ModIconsDownloader Instance;

	private bool _smallIconsLoaded;

	private bool _bigIconsLoaded;

	private bool _camouflagesLoaded;

	public bool DataLoadingCompleted => _smallIconsLoaded && _bigIconsLoaded && _camouflagesLoaded;

	private async CW.Port.Routine DownloadInstalledModsIcons()
	{
		foreach (KeyValuePair<int, Suit> suit2 in MasteringSuitsInfo.Instance.Suits)
		{
			foreach (KeyValuePair<int, WeaponMods> currentWeaponsMod in suit2.Value.CurrentWeaponsMods)
			{
				foreach (KeyValuePair<ModType, int> mod in currentWeaponsMod.Value.Mods)
				{
					MasteringMod currentMod = ModsStorage.Instance().GetModById(mod.Value);
					if (!(currentMod.SmallIcon != null) && (currentMod.Type != ModType.camo || !currentMod.IsBasic))
					{
						string url = WWWUtil.modIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
						if (currentMod.Type == ModType.camo)
						{
							url = WWWUtil.camoIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
						}
						CW.Port.WebRequest www = new CW.Port.WebRequest(url);
						await www;
						currentMod.SmallIcon = www.texture;
					}
				}
			}
		}
	}

	private async CW.Port.Routine DownloadSmallIcon()
	{
		foreach (KeyValuePair<int, MasteringMod> mod in ModsStorage.Instance().Mods)
		{
			MasteringMod currentMod = mod.Value;
			if (!(currentMod.SmallIcon != null) && (currentMod.Type != ModType.camo || !currentMod.IsBasic))
			{
				string url = WWWUtil.modIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
				if (currentMod.Type == ModType.camo)
				{
					url = WWWUtil.camoIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
				}
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				currentMod.SmallIcon = www.texture;
			}
		}
		_smallIconsLoaded = true;
	}

	private async CW.Port.Routine DownloadBigIcon()
	{
		foreach (KeyValuePair<int, MasteringMod> mod in ModsStorage.Instance().Mods)
		{
			MasteringMod currentMod = mod.Value;
			if (!(currentMod.BigIcon != null) && (currentMod.Type != ModType.camo || !currentMod.IsBasic))
			{
				string url = WWWUtil.modIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_big"));
				if (currentMod.Type == ModType.camo)
				{
					url = WWWUtil.camoIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_big"));
				}
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				currentMod.BigIcon = www.texture;
			}
		}
		_bigIconsLoaded = true;
	}

	private async CW.Port.Routine DownloadCamouflageTexture()
	{
		foreach (KeyValuePair<int, MasteringMod> mod in ModsStorage.Instance().Mods)
		{
			MasteringMod currentMod = mod.Value;
			if (currentMod.Type == ModType.camo && !(currentMod.Texture != null) && (currentMod.Type != ModType.camo || !currentMod.IsBasic))
			{
				string url = WWWUtil.camoTextureWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_texture"));
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				if (!string.IsNullOrEmpty(www.error))
				{
					CW.Port.Log.Error(www.url + "\n" + www.error);
					continue;
				}
				Texture2D texture = Object.Instantiate(www.assetBundle.mainAsset) as Texture2D;
				currentMod.Texture = texture;
			}
		}
		_camouflagesLoaded = true;
	}

	private async CW.Port.Routine DownloadSelected(List<MasteringMod> mods)
	{
		foreach (MasteringMod currentMod in mods)
		{
			if (currentMod.Type == ModType.camo && currentMod.IsBasic)
			{
				continue;
			}
			if (currentMod.BigIcon == null)
			{
				string url = WWWUtil.modIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_big"));
				if (currentMod.Type == ModType.camo)
				{
					url = WWWUtil.camoIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_big"));
				}
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				currentMod.BigIcon = www.texture;
			}
			if (currentMod.SmallIcon == null)
			{
				string url = WWWUtil.modIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
				if (currentMod.Type == ModType.camo)
				{
					url = WWWUtil.camoIconWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_small"));
				}
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				currentMod.SmallIcon = www.texture;
			}
			if (currentMod.Type == ModType.camo || currentMod.Texture == null)
			{
				string url = WWWUtil.camoTextureWWW(string.Concat(currentMod.Type, "_", currentMod.EngShortName, "_texture"));
				CW.Port.WebRequest www = new CW.Port.WebRequest(url);
				await www;
				Texture2D texture = Object.Instantiate(www.assetBundle.mainAsset) as Texture2D;
				currentMod.Texture = texture;
			}
		}
	}

	public void LoadModIcons()
	{
		CW.Port.Routine.Start(this, DownloadSmallIcon());
		CW.Port.Routine.Start(this, DownloadBigIcon());
		CW.Port.Routine.Start(this, DownloadCamouflageTexture());
	}

	public void LoadInstalledModsIcons()
	{
		CW.Port.Routine.Start(this, DownloadInstalledModsIcons());
	}

	private void Start()
	{
		Instance = this;
	}
}
