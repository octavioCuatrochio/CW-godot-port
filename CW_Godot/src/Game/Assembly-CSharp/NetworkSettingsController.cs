using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using JsonFx.Json;
using CW.Port;
using CW.UI;

internal class NetworkSettingsController
{
	private static NetworkSettingsController instance;

	private List<string> WWWStrings;

	private List<CW.Port.WebRequest> WWWs;

	private int totalWeaponsSize;

	private int totalMapsSize;

	private int weaponsSizeDownloaded;

	private int mapsSizeDownloaded;

	private bool prepared;

	public bool receivingCanceled;

	public int TotalWeaponsSize => totalWeaponsSize;

	public int TotalMapsSize => totalMapsSize;

	public string TotalWeaponsSizeStr => divideIntoOrders(totalWeaponsSize);

	public string TotalMapsSizeStr => divideIntoOrders(totalMapsSize);

	public bool Prepared => prepared;

	public bool ReceivingCanceled
	{
		get
		{
			return receivingCanceled;
		}
		set
		{
			receivingCanceled = value;
		}
	}

	public static NetworkSettingsController Instance
	{
		get
		{
			if (instance == null)
			{
				instance = new NetworkSettingsController();
			}
			return instance;
		}
	}

	public int WeaponsSizeDownloaded
	{
		get
		{
			if (weaponsSizeDownloaded == totalWeaponsSize)
			{
				return weaponsSizeDownloaded;
			}
			List<Downloader> weaponsLoaders = SingletoneForm<Loader>.Instance.WeaponsLoaders;
			int num = 0;
			for (int i = 0; i < weaponsLoaders.Count; i++)
			{
				num += (int)(weaponsLoaders[i].DownloadedSize / 1024f);
			}
			weaponsSizeDownloaded = Math.Max(weaponsSizeDownloaded, num);
			if (weaponsSizeDownloaded != 0 && weaponsSizeDownloaded >= totalWeaponsSize)
			{
				weaponsSizeDownloaded = totalWeaponsSize;
				Loader.Unload(unload: false);
				EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadWeapons, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
			}
			return weaponsSizeDownloaded;
		}
	}

	public string WeaponsSizeDownloadedStr => divideIntoOrders(weaponsSizeDownloaded);

	public int MapsSizeDownloaded
	{
		get
		{
			if (mapsSizeDownloaded == totalMapsSize)
			{
				return mapsSizeDownloaded;
			}
			List<Downloader> mapsLoaders = SingletoneForm<Loader>.Instance.MapsLoaders;
			int num = 0;
			for (int i = 0; i < mapsLoaders.Count; i++)
			{
				num += (int)(mapsLoaders[i].DownloadedSize / 1024f);
			}
			mapsSizeDownloaded = Math.Max(mapsSizeDownloaded, num);
			if (mapsSizeDownloaded != 0 && mapsSizeDownloaded >= totalMapsSize)
			{
				mapsSizeDownloaded = totalMapsSize;
				Loader.Unload(unload: false);
				EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadMaps, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
			}
			return mapsSizeDownloaded;
		}
	}

	public string MapsSizeDownloadedStr => divideIntoOrders(mapsSizeDownloaded);

	private NetworkSettingsController()
	{
	}

	public void cancelReceive()
	{
		receivingCanceled = true;
		prepared = false;
	}

	private void initWWWStrings()
	{
		WWWStrings = new List<string>();
		for (int i = 0; i < 101; i++)
		{
			WWWStrings.Add(WWWUtil.lodsWWW(EnumNames.Weapons(i)).Replace(".unity3d", ".meta"));
			WWWStrings.Add(WWWUtil.weaponsWWW(EnumNames.Weapons(i)).Replace(".unity3d", ".meta"));
			WWWStrings.Add(WWWUtil.handsWWW(EnumNames.Weapons(i)).Replace(".unity3d", ".meta"));
		}
		for (int j = 0; j < Globals.I.maps.Length; j++)
		{
			WWWStrings.Add(WWWUtil.levelsWWW(Globals.I.maps[j].Name).Replace(".unity3d", ".meta"));
		}
	}

	private void countTotalAndDownloadedSize()
	{
		int obj = 0;
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < Enumerable.Count(WWWs); i++)
		{
			if (WWWs[i].error != null)
			{
				continue;
			}
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			try
			{
				dictionary = ArrayUtility.FromJSON(WWWs[i].text, string.Empty);
				JSON.ReadWrite(dictionary, "size", ref obj, isWrite: false);
			}
			catch (JsonDeserializationException ex)
			{
				CW.Port.Log.Info("JsonDeserializationException " + ex);
			}
			if (WWWs[i].url.Contains("weapons"))
			{
				totalWeaponsSize += obj / 1024;
				if (Caching.IsVersionCached(WWWs[i].url.Replace(".meta", ".unity3d"), checkVersion(WWWs[i])))
				{
					num += obj / 1024;
				}
			}
			else if (WWWs[i].url.Contains("Levels"))
			{
				totalMapsSize += obj / 1024;
				if (Caching.IsVersionCached(WWWs[i].url.Replace(".meta", ".unity3d"), checkVersion(WWWs[i])))
				{
					num2 += obj / 1024;
				}
			}
		}
		weaponsSizeDownloaded = Math.Max(weaponsSizeDownloaded, num);
		mapsSizeDownloaded = Math.Max(mapsSizeDownloaded, num2);
	}

	public async CW.Port.Routine Prepare()
	{
		if (!prepared)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Load, string.Empty, Language.ReceivingInformation, PopupState.progress, isError: false, Closable: true, "cancelReceive", string.Empty));
			initWWWStrings();
			WWWs = new List<CW.Port.WebRequest>();
			foreach (string wwwStr in WWWStrings)
			{
				CW.Port.WebRequest www = new CW.Port.WebRequest(wwwStr);
				while (!www.isDone)
				{
					await CW.Port.Wait.EndOfFrame;
				}
				if (www.error == null)
				{
					WWWs.Add(www);
				}
			}
			prepared = true;
		}
		if (!receivingCanceled && prepared)
		{
			countTotalAndDownloadedSize();
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.ReceivingInformation, PopupState.progress, isError: false, Closable: true, string.Empty, string.Empty));
		}
	}

	private int checkVersion(CW.Port.WebRequest www)
	{
		string value = string.Empty;
		int result = 0;
		if (www.responseHeaders.TryGetValue("LAST-MODIFIED", out value))
		{
			DateTime result2 = default;
			if (DateTime.TryParse(value, out result2))
			{
				result = Godot.Mathf.Abs((int)result2.TimeOfDay.TotalSeconds);
			}
		}
		return result;
	}

	public void reset()
	{
		totalWeaponsSize = 0;
		totalMapsSize = 0;
	}

	private string divideIntoOrders(int number)
	{
		int num = number;
		List<int> list = new List<int>();
		while (num > 0)
		{
			list.Add(num % 1000);
			num /= 1000;
		}
		list.Reverse();
		StringBuilder stringBuilder = new StringBuilder();
		if (list.Count > 0)
		{
			stringBuilder.Append(list[0] + " ");
			for (int i = 1; i < list.Count; i++)
			{
				stringBuilder.Append(list[i].ToString("D3") + " ");
			}
		}
		else
		{
			stringBuilder.Append("0 ");
		}
		return stringBuilder.ToString();
	}
}
