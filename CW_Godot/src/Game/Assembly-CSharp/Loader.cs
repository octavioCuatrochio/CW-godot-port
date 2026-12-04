using System;
using System.Collections;
using System.Collections.Generic;
using PrefabDownloadNamespace;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Loader")]
internal class Loader : SingletoneForm<Loader>
{
	public bool IsGameLoadedAndClicked;

	public bool IsGameLoaded;

	public bool CanBeCanceled;

	public List<Downloader> DownloadersForLoadingGui = new List<Downloader>();

	private List<Downloader> _downloaders = new List<Downloader>();

	private List<StateDownloader> _states = new List<StateDownloader>();

	private int _uniqueId = IDUtil.FirstID;

	private List<GameObject> destroyObj = new List<GameObject>(10);

	public List<Downloader> WeaponsLoaders
	{
		get
		{
			try
			{
				return GetStateDownloaders("DownLoadAllWeaponsState");
			}
			catch (Exception)
			{
				return new List<Downloader>();
			}
		}
	}

	public List<Downloader> MapsLoaders
	{
		get
		{
			try
			{
				return GetStateDownloaders("DownLoadAllMapsState");
			}
			catch (Exception)
			{
				return new List<Downloader>();
			}
		}
	}

	private Downloader FindDownloader(string url)
	{
		for (int i = 0; i < _downloaders.Count; i++)
		{
			if (_downloaders[i].Url == url)
			{
				return _downloaders[i];
			}
		}
		return null;
	}

	private StateDownloader Find(string stateName)
	{
		for (int i = 0; i < _states.Count; i++)
		{
			if (_states[i].Name == stateName)
			{
				return _states[i];
			}
		}
		return null;
	}

	private void Init(string stateName, StateDownloaderFinishedCallback finish, StateDownloaderFinishedCallback callback = null)
	{
		StateDownloader stateDownloader = Find(stateName);
		if (stateDownloader == null)
		{
			StateDownloader stateDownloader2 = new StateDownloader();
			stateDownloader2.Name = stateName;
			stateDownloader2.Init(finish, callback);
			SingletoneForm<Loader>.Instance._states.Add(stateDownloader2);
		}
	}

	private void Download(string stateName, string Url, bool repeatAtFail = true, int maxTryCount = 100)
	{
		Find(stateName).Download(Url);
		for (int i = 0; i < SingletoneForm<Loader>.Instance._downloaders.Count; i++)
		{
			if (SingletoneForm<Loader>.Instance._downloaders[i].Url == Url)
			{
				return;
			}
		}
		Downloader downloader = SingletoneForm<Loader>.Instance.gameObject.AddComponent<Downloader>();
		downloader.Download(Url, OnLoadingFinished, repeatAtFail, maxTryCount);
		_downloaders.Add(downloader);
	}

	private void OnLoadingFinished(object downloader)
	{
		PrefabFactory.AddHolder((Downloader)downloader);
		CheckIfAllLoaded();
	}

	private void CheckIfAllLoaded()
	{
		for (int i = 0; i < _states.Count; i++)
		{
			if (_states[i].IsFinished(_downloaders))
			{
				_states[i].Finish(_downloaders);
				_states.RemoveAt(i);
				break;
			}
		}
	}

	public static List<Downloader> GetStateDownloaders(string stateName)
	{
		return SingletoneForm<Loader>.instance.Find(stateName).GetDownloaders(SingletoneForm<Loader>.instance._downloaders);
	}

	public static float Progress(string stateName)
	{
		return SingletoneForm<Loader>.Instance.Find(stateName)?.Progress(SingletoneForm<Loader>.Instance._downloaders) ?? 1f;
	}

	public static void Cancel(string stateName)
	{
		StateDownloader stateDownloader = SingletoneForm<Loader>.Instance.Find(stateName);
		if (stateDownloader != null)
		{
			CW.Port.Log.Info("Cancel " + stateName);
			SingletoneForm<Loader>.Instance._states.Remove(stateDownloader);
		}
	}

	public static void Unload(bool unload = true)
	{
		for (int i = 0; i < SingletoneForm<Loader>.Instance._downloaders.Count; i++)
		{
			if (unload)
			{
				SingletoneForm<Loader>.Instance._downloaders[i].Unload();
			}
			CW.Port.Object.DestroyObject(SingletoneForm<Loader>.Instance._downloaders[i]);
		}
		SingletoneForm<Loader>.Instance._downloaders.Clear();
		SingletoneForm<Loader>.Instance._states.Clear();
	}

	public void DownloadAllWeapons()
	{
		string stateName = "DownLoadAllWeaponsState";
		SingletoneForm<Loader>.Instance.Init(stateName, () =>
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadWeapons, PopupState.precentageWeaponsProgress, isError: false, Closable: true, string.Empty, string.Empty));
		});
		for (int num = 0; num < 101; num++)
		{
			SingletoneForm<Loader>.Instance.Download(stateName, WWWUtil.lodsUrl(EnumNames.Weapons(num)));
			SingletoneForm<Loader>.Instance.Download(stateName, WWWUtil.weaponsUrl(EnumNames.Weapons(num)));
			SingletoneForm<Loader>.Instance.Download(stateName, WWWUtil.handsUrl(EnumNames.Weapons(num)));
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
	}

	public void DownloadAllMaps()
	{
		string stateName = "DownLoadAllMapsState";
		SingletoneForm<Loader>.Instance.Init(stateName, () =>
		{
			EventFactory.Call("HidePopup", new Popup(WindowsID.Load, string.Empty, Language.DownloadMaps, PopupState.precentageMapsProgress, isError: false, Closable: true, string.Empty, string.Empty));
		});
		for (int num = 0; num < Globals.I.maps.Length; num++)
		{
			SingletoneForm<Loader>.Instance.Download(stateName, WWWUtil.levelsUrl(Globals.I.maps[num].Name));
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
	}

	public static void DownloadGameData(LoaderSettings loaderSettings, string mapName, SuitInfo suit)
	{
		string text = EnumNames.Weapons((Weapons)(suit?.secondaryIndex ?? 127));
		string text2 = EnumNames.Weapons((Weapons)(suit?.primaryIndex ?? 127));
		SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked = false;
		SingletoneForm<Loader>.Instance.IsGameLoaded = false;
		SingletoneForm<Loader>.Instance.CanBeCanceled = true;
		SingletoneForm<Loader>.Instance._states.Clear();
		Console.print("Download GameData", Color.grey);
		SingletoneForm<Loader>.Instance.Init("GameData", SingletoneForm<Loader>.instance.GameDataDownloaded);
		if (!Peer.Dedicated)
		{
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.lodsUrl(Weapons.kac_pdw.ToString()));
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.lodsUrl(Weapons.pm.ToString()));
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.handsUrl(EnumNames.Weapons(Weapons.pm)));
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.weaponsUrl(EnumNames.Weapons(Weapons.pm)));
			Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[MainGUI.Instance.CurrentSuitIndex].CurrentWeaponsMods;
			if (text != EnumNames.Weapons(Weapons.none))
			{
				SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.weaponsUrl(text));
				SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.handsUrl(text));
				if (Utility.IsModableWeapon(suit.secondaryIndex))
				{
					Dictionary<ModType, int> mods = currentWeaponsMods[suit.secondaryIndex].Mods;
					DownloadMods(mods, "GameData");
				}
			}
			if (text2 != EnumNames.Weapons(127))
			{
				SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.weaponsUrl(text2));
				SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.handsUrl(text2));
				if (Utility.IsModableWeapon(suit.primaryIndex))
				{
					Dictionary<ModType, int> mods2 = currentWeaponsMods[suit.primaryIndex].Mods;
					DownloadMods(mods2, "GameData");
				}
			}
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl("preweapon"));
			if (CVars.EncryptContent)
			{
				if (CVars.UseUnityCache)
				{
					SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl("_cache_add"));
				}
				else
				{
					SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl("_newWWW_add"));
				}
			}
			else
			{
				SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl("add"));
			}
		}
		if (Peer.IsHost)
		{
			SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl("server_add"));
		}
		SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl(Main.HostInfo.MapName + "_add"), repeatAtFail: false);
		SingletoneForm<Loader>.Instance.Download("GameData", WWWUtil.levelsUrl(mapName));
		if (!Peer.Dedicated)
		{
			SingletoneForm<Loader>.Instance.DownloadersForLoadingGui = GetStateDownloaders("GameData");
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
	}

	public static void DownloadAdditionalGameData(SuitInfo suit, bool whileGameLoading = false)
	{
		string text = EnumNames.Weapons(suit.secondaryIndex);
		string text2 = EnumNames.Weapons(suit.primaryIndex);
		Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[MainGUI.Instance.CurrentSuitIndex].CurrentWeaponsMods;
		SingletoneForm<Loader>.Instance._states.Clear();
		Console.print("Download AdditionalWeapon", Color.grey);
		if (whileGameLoading)
		{
			SingletoneForm<Loader>.Instance.Init("AdditionalWeapon", SingletoneForm<Loader>.instance.AdditionalWeaponDownloadedWhileGame);
		}
		else
		{
			SingletoneForm<Loader>.Instance.Init("AdditionalWeapon", SingletoneForm<Loader>.instance.AdditionalWeaponDownloaded);
		}
		if (text != EnumNames.Weapons(127))
		{
			SingletoneForm<Loader>.Instance.Download("AdditionalWeapon", WWWUtil.handsUrl(text));
			SingletoneForm<Loader>.Instance.Download("AdditionalWeapon", WWWUtil.weaponsUrl(text));
			if (Utility.IsModableWeapon(suit.secondaryIndex))
			{
				Dictionary<ModType, int> mods = currentWeaponsMods[suit.secondaryIndex].Mods;
				DownloadMods(mods, "AdditionalWeapon");
			}
		}
		if (text2 != EnumNames.Weapons(127))
		{
			SingletoneForm<Loader>.Instance.Download("AdditionalWeapon", WWWUtil.weaponsUrl(text2));
			SingletoneForm<Loader>.Instance.Download("AdditionalWeapon", WWWUtil.handsUrl(text2));
			if (Utility.IsModableWeapon(suit.primaryIndex))
			{
				Dictionary<ModType, int> mods2 = currentWeaponsMods[suit.primaryIndex].Mods;
				DownloadMods(mods2, "AdditionalWeapon");
			}
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
	}

	public static void DownloadMods(Dictionary<ModType, int> mods, string stateName, bool loadLod = false)
	{
		foreach (KeyValuePair<ModType, int> mod in mods)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(mod.Value);
			if (modById != null && !modById.IsBasic && !modById.IsCamo && !modById.IsAmmo)
			{
				SingletoneForm<Loader>.Instance.Download(stateName, (!loadLod) ? WWWUtil.ModsUrl(modById) : WWWUtil.ModsLodUrl(modById));
			}
		}
	}

	public static void DownloadModLod(MasteringMod mod, StateDownloaderFinishedCallback callback = null)
	{
		if (!mod.IsBasic)
		{
			string stateName = "Download Mod for WV" + SingletoneForm<Loader>.Instance._uniqueId;
			SingletoneForm<Loader>.Instance.Init(stateName, callback);
			SingletoneForm<Loader>.Instance.Download(stateName, WWWUtil.ModsLodUrl(mod), repeatAtFail: true, 5);
			SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
		}
	}

	public static string DownloadLodWV(int weaponIndex, StateDownloaderFinishedCallback callback)
	{
		Console.print("Download Prefab", Color.grey);
		string text = ((Weapons)weaponIndex).ToString();
		string url = WWWUtil.lodsUrl(text);
		string text2 = "Download Weapon for WV" + SingletoneForm<Loader>.Instance._uniqueId;
		SingletoneForm<Loader>.Instance.Init(text2, SingletoneForm<Loader>.instance.WeaponDownloaded, callback);
		SingletoneForm<Loader>.Instance.Download(text2, WWWUtil.levelsUrl("preweapon"));
		SingletoneForm<Loader>.Instance.Download(text2, url);
		if (Utility.IsModableWeapon(weaponIndex))
		{
			Dictionary<int, WeaponMods> currentWeaponsMods = MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods;
			Dictionary<ModType, int> mods = currentWeaponsMods[weaponIndex].Mods;
			DownloadMods(mods, text2, loadLod: true);
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
		return text2;
	}

	public static string DownloadLod(BaseWeapon weapon, StateDownloaderFinishedCallback callback)
	{
		Console.print("Download Weapon " + weapon.weaponUseType, Color.grey);
		string text = string.Concat(weapon.weaponUseType, SingletoneForm<Loader>.Instance._uniqueId.ToString());
		SingletoneForm<Loader>.Instance.Init(text, SingletoneForm<Loader>.instance.WeaponDownloaded, callback);
		SingletoneForm<Loader>.Instance.Download(text, WWWUtil.lodsUrl(weapon.type.ToString()));
		if (Utility.IsModableWeapon(weapon.type))
		{
			DownloadMods(Utility.StringToMods(weapon.state.Mods), text, loadLod: true);
		}
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
		return text;
	}

	public static string DownloadCharacterView()
	{
		Console.print("Download characterView", Color.grey);
		SingletoneForm<Loader>.Instance.Init("characterView", SingletoneForm<Loader>.instance.CharacterViewLoaded);
		SingletoneForm<Loader>.Instance.Download("characterView", WWWUtil.levelsUrl("add"));
		SingletoneForm<Loader>.Instance.CheckIfAllLoaded();
		return "characterView";
	}

	private void GameDataDownloaded()
	{
		CanBeCanceled = false;
		Console.print("GameData Downloaded", Color.green);
		CW.Port.Routine.Start(this, InitializeGame());
	}

	private void AdditionalWeaponDownloaded()
	{
		Console.print("AdditionalWeapon Downloaded", Color.green);
		Peer.ClientGame.LocalPlayer.ChooseAmmunition();
		EventFactory.Call("HideInterface");
		EventFactory.Call("HidePopup", new Popup(WindowsID.DownloadAdditionalGameData, Language.CWMainLoading, Language.DownloadAdditionalGameDataDesc, PopupState.progress, isError: false, Closable: false, string.Empty, "AdditionalWeapon"));
	}

	private void AdditionalWeaponDownloadedWhileGame()
	{
		Console.print("AdditionalWeapon Downloaded", Color.green);
		Peer.ClientGame.LocalPlayer.ChooseAmmunition();
		EventFactory.Call("HidePopup", new Popup(WindowsID.DownloadAdditionalGameData, Language.CWMainLoading, Language.DownloadAdditionalGameDataDesc, PopupState.progress, isError: false, Closable: false, string.Empty, "AdditionalWeapon"));
	}

	private void WeaponDownloaded()
	{
		Console.print("Weapon Downloaded", Color.green);
	}

	private void CharacterViewLoaded()
	{
		CW.Port.Routine.Start(this, SingletoneForm<PrefabFactory>.Instance.LoadScene("add"));
	}

	private async CW.Port.Routine InitializeGame()
	{
		await CW.Port.Wait.Seconds(0.5f);
		Audio.DisableMusic();
		Console.print("LoadLevel Finished");
		for (int i = 0; i < Globals.I.mapNames.Length; i++)
		{
			if ((bool)GameObject.Find(Globals.I.mapNames[i]))
			{
				CW.Port.Object.Destroy(GameObject.Find(Globals.I.mapNames[i]).gameObject);
			}
		}
		await CW.Port.Routine.Start(this, SingletoneForm<PrefabFactory>.Instance.LoadLevel(Main.HostInfo.MapName));
		Console.print("LoadLevel loaded all content");
		if (Peer.Dedicated) CW.Dev.Oracle.World(Main.HostInfo.MapName);   // oracle: world.json
		Forms.UpdateForms();
		Audio.RefreshLoudness();
		if (Peer.Dedicated)
		{
			Peer.InitServer();
		}
		else
		{
			if (Peer.IsHost)
			{
				Peer.InitServer();
			}
			while (Main.IsGameLoading || !PrefabFactory.AddLoaded)
			{
				await CW.Port.Wait.Seconds(1f);
			}
			await CW.Port.Wait.Seconds(2f);
			Peer.ClientGame.LocalPlayer.FinishedLoading();
		}
		Forms.UpdateForms();
		Forms.OnConnected();
		IsGameLoaded = true;
		if (!Peer.Dedicated && CVars.Snow)
		{
			SetSnow();
		}
		if (!Peer.Dedicated && ClientLeagueSystem.IsLeagueGame)
		{
			ClientLeagueSystem.WaitPlayers();
			await CW.Port.Wait.Seconds(5f);
			if (Peer.ClientGame.MatchState != MatchState.stoped)
			{
				ClientLeagueSystem.MatchStarting();
			}
		}
	}

	private void SetSnow()
	{
		try
		{
			Shader.SetGlobalFloat("_Snow", 2f);
			Shader.SetGlobalFloat("_SnowFalling", 0f);
		}
		catch (Exception)
		{
		}
		AdditivePrefabDownloader.Download("Snow", (Prefab prefab) =>
		{
			if ((bool)prefab.obj)
			{
				destroyObj.Add((GameObject)CW.Port.Object.Instantiate(prefab.obj));
			}
			else
			{
				GameObject gameObject = (GameObject)prefab.bundle.Load("Snow");
				if ((bool)gameObject)
				{
					destroyObj.Add((GameObject)CW.Port.Object.Instantiate(gameObject));
				}
			}
		});
	}

	public override void MainInitialize()
	{
		isUpdating = true;
		base.MainInitialize();
	}

	public override void OnDisconnect()
	{
		foreach (GameObject item in destroyObj)
		{
			item.SetActive(value: false);
			CW.Port.Object.Destroy(item);
		}
		destroyObj.Clear();
		IsGameLoaded = false;
		IsGameLoadedAndClicked = false;
		DownloadersForLoadingGui.Clear();
		CW.Port.Routine.StopAll(this);
		base.OnDisconnect();
	}
}
