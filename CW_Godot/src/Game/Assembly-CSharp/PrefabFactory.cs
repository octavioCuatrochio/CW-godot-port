using System;
using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/PrefabFactory")]
internal class PrefabFactory : SingletoneForm<PrefabFactory>
{
	private List<PrefabHolder> prefabs = new List<PrefabHolder>();

	private Light sun;

	private GameObject currentLevel;

	private Renderer[] renderers;

	private int[] renderersIndex;

	private Terrain terrain;

	private int terrainLightmapIndex = -1;

	private AsyncOperation clientAdd;

	private AsyncOperation serverAdd;

	public static Light Sun
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.sun;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.sun = value;
		}
	}

	private static bool ClientAddLoaded
	{
		get
		{
			if (SingletoneForm<PrefabFactory>.Instance.clientAdd != null && SingletoneForm<PrefabFactory>.instance.clientAdd.isDone)
			{
				return true;
			}
			return false;
		}
	}

	private static bool ServerAddLoaded
	{
		get
		{
			if (SingletoneForm<PrefabFactory>.Instance.serverAdd != null && SingletoneForm<PrefabFactory>.instance.serverAdd.isDone)
			{
				return true;
			}
			return false;
		}
	}

	public static bool AddLoaded => ServerAddLoaded || ClientAddLoaded;

	public static GameObject CurrentLevel
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.currentLevel;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.currentLevel = value;
		}
	}

	public static Renderer[] Renderers
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.renderers;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.renderers = value;
		}
	}

	public static int[] RenderersIndex
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.renderersIndex;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.renderersIndex = value;
		}
	}

	public static Terrain Terrain
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.terrain;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.terrain = value;
		}
	}

	public static int TerrainLightmapIndex
	{
		get
		{
			return SingletoneForm<PrefabFactory>.Instance.terrainLightmapIndex;
		}
		set
		{
			SingletoneForm<PrefabFactory>.Instance.terrainLightmapIndex = value;
		}
	}

	public static GameObject GenerateWeaponWithoutCreating(int weapon)
	{
		return GetHolderByName(Utility.GetWeaponPrefabName(weapon)).Generate();
	}

	public static GameObject GenerateModWithoutCreating(MasteringMod mod)
	{
		GameObject result = null;
		PrefabHolder holderByName = GetHolderByName(Utility.GetModPrefabName(mod));
		if (holderByName != null)
		{
			result = holderByName.Generate();
		}
		return result;
	}

	public static GameObject GenerateLodModWithoutCreating(MasteringMod mod)
	{
		return GetHolderByName(Utility.GetModPrefabName(mod, WeaponPrefabType.Lod)).Generate();
	}

	public static GameObject GenerateLodWeaponWithoutCreating(int weapon)
	{
		return GetHolderByName(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Lod)).Generate();
	}

	public static GameObject GenerateLodSecondaryWeaponWithoutCreating(int weapon)
	{
		if (IsHolderExist(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Lod)))
		{
			return GetHolderByName(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Lod)).Generate();
		}
		return GetHolderByName(Utility.GetWeaponPrefabName(0, WeaponPrefabType.Lod)).Generate();
	}

	public static GameObject GenerateLodPrimaryWeaponWithoutCreating(int weapon)
	{
		if (IsHolderExist(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Lod)))
		{
			return GetHolderByName(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Lod)).Generate();
		}
		return GetHolderByName(Utility.GetWeaponPrefabName(5, WeaponPrefabType.Lod)).Generate();
	}

	public static void GenerateHandsAnimationWithoutCreating(int weapon, Animation a)
	{
		GameObject gameObject = GetHolderByName(Utility.GetWeaponPrefabName(weapon, WeaponPrefabType.Hands)).Generate();
		foreach (AnimationState item in gameObject.animation)
		{
			if (a.GetClip(item.name) == null)
			{
				a.AddClip(item.clip, item.clip.name);
			}
		}
	}

	public async CW.Port.Routine LoadScene(string sceneName)
	{
		if (!Peer.Dedicated)
		{
			await CW.Port.Routine.Start(this, GetHolderByName(sceneName).LoadAllAsync());
			AsyncOperation op = CW.Port.App.LoadLevelAdditiveAsync("add");
			op.priority = 0;
			clientAdd = op;
			await op;
			CamouflageGUI.AddDownloaded = true;
		}
	}

	public async CW.Port.Routine LoadLevel(string mapName)
	{
		await CW.Port.Routine.Start(this, GetHolderByName(mapName).LoadAllAsync());
		if (!Peer.Dedicated)
		{
			await CW.Port.Routine.Start(this, GetHolderByName("preweapon").LoadAllAsync());
			if (CVars.EncryptContent)
			{
				if (CVars.UseUnityCache)
				{
					await CW.Port.Routine.Start(this, GetHolderByName("_cache_add").LoadAllAsync());
				}
				else
				{
					await CW.Port.Routine.Start(this, GetHolderByName("_newWWW_add").LoadAllAsync());
				}
			}
			else
			{
				await CW.Port.Routine.Start(this, GetHolderByName("add").LoadAllAsync());
			}
		}
		if (Peer.IsHost)
		{
			await CW.Port.Routine.Start(this, GetHolderByName("server_add").LoadAllAsync());
		}
		await CW.Port.Routine.Start(this, GetHolderByName(Main.HostInfo.MapName + "_add").LoadAllAsync());
		AsyncOperation op = CW.Port.App.LoadLevelAdditiveAsync(Main.HostInfo.MapName);
		op.priority = 0;
		await op;
		Sun = GameObject.Find("sun").light;
		CurrentLevel = GameObject.Find(Main.HostInfo.MapName);
		Renderers = CurrentLevel.GetComponentsInChildren<Renderer>();
		RenderersIndex = new int[Renderers.Length];
		for (int i = 0; i < RenderersIndex.Length; i++)
		{
			RenderersIndex[i] = Renderers[i].lightmapIndex;
		}
		Terrain = (Terrain)CW.Port.Object.FindObjectOfType(typeof(Terrain));
		if ((bool)Terrain)
		{
			TerrainLightmapIndex = Terrain.lightmapIndex;
		}
		if (!Peer.Dedicated)
		{
			op = CW.Port.App.LoadLevelAdditiveAsync("add");
			op.priority = 0;
			clientAdd = op;
			await op;
			Main.UserInfo.settings.graphics.OnLevelLoaded();
		}
		if (Peer.IsHost)
		{
			op = CW.Port.App.LoadLevelAdditiveAsync("server_add");
			op.priority = 0;
			serverAdd = op;
			await op;
			if (op != null)
			{
				await op;
			}
		}
		op = GetAsyncOperationLoadLevel(Main.HostInfo.MapName + "_add");
		Forms.OnLevelLoaded();
	}

	private AsyncOperation GetAsyncOperationLoadLevel(string level)
	{
		AsyncOperation asyncOperation = null;
		try
		{
			asyncOperation = CW.Port.App.LoadLevelAdditiveAsync(level);
			asyncOperation.priority = 0;
		}
		catch (Exception)
		{
		}
		return asyncOperation;
	}

	public static void DestroyLevel(bool unloadAll = false)
	{
		List<PoolItem> list = new List<PoolItem>();
		for (int i = 0; i < Main.Trash.GetChildCount(); i++)
		{
			PoolItem component = Main.Trash.GetChild(i).GetComponent<PoolItem>();
			if ((bool)component)
			{
				list.Add(component);
			}
		}
		for (int j = 0; j < list.Count; j++)
		{
			SingletoneForm<PoolManager>.Instance[list[j].name].Despawn(list[j]);
		}
		list.Clear();
		List<Pool> list2 = new List<Pool>();
		for (int k = 0; k < Main.Trash.GetChildCount(); k++)
		{
			Pool component2 = Main.Trash.GetChild(k).GetComponent<Pool>();
			if ((bool)component2)
			{
				list2.Add(component2);
			}
		}
		for (int l = 0; l < list2.Count; l++)
		{
			CW.Port.Object.Destroy(list2[l].gameObject);
		}
		list2.Clear();
		GameObject objectName = GameObject.Find("add");
		DestroyLevelItem(objectName);
		GameObject objectName2 = GameObject.Find("server_add");
		DestroyLevelItem(objectName2);
		if ((bool)SingletoneForm<PrefabFactory>.Instance.currentLevel)
		{
			GameObject objectName3 = GameObject.Find(SingletoneForm<PrefabFactory>.Instance.currentLevel.name + "_add");
			DestroyLevelItem(objectName3);
		}
		DestroyLevelItem(SingletoneForm<PrefabFactory>.Instance.currentLevel);
		SingletoneForm<PrefabFactory>.Instance.sun = null;
		SingletoneForm<PrefabFactory>.Instance.serverAdd = null;
		SingletoneForm<PrefabFactory>.Instance.clientAdd = null;
		SingletoneForm<PrefabFactory>.Instance.renderers = null;
		SingletoneForm<PrefabFactory>.Instance.terrain = null;
		SingletoneForm<PrefabFactory>.Instance.terrainLightmapIndex = -1;
		Forms.UpdateForms();
		Audio.EnableMusic();
		if (unloadAll)
		{
			CW.Port.Routine.Start(SingletoneForm<PrefabFactory>.Instance, SingletoneForm<PrefabFactory>.Instance.UnloadAll());
		}
		Forms.OnLevelUnloaded();
	}

	private static void DestroyLevelItem(GameObject objectName)
	{
		if ((bool)objectName)
		{
			CW.Port.Object.Destroy(objectName);
			objectName = null;
		}
	}

	private async CW.Port.Routine UnloadAll()
	{
		await CW.Port.Wait.EndOfFrame;
		await CW.Port.Wait.Seconds(0.1f);
		PoolManager.Refresh();
		ForcedUnload();
		await CW.Port.Wait.EndOfFrame;
		await CW.Port.Wait.Seconds(0.1f);
		AsyncOperation op = Resources.UnloadUnusedAssets();
		op.priority = 0;
		await op;
		Console.print("Resources unloaded");
	}

	public static void ForcedUnload()
	{
		for (int i = 0; i < SingletoneForm<PrefabFactory>.Instance.prefabs.Count; i++)
		{
			SingletoneForm<PrefabFactory>.Instance.prefabs[i].Unload();
		}
		if (CVars.n_unloadAssetBundle)
		{
			SingletoneForm<PrefabFactory>.Instance.prefabs.Clear();
			Loader.Unload();
		}
	}

	public static void AddHolder(Downloader downloader)
	{
		for (int i = 0; i < SingletoneForm<PrefabFactory>.Instance.prefabs.Count; i++)
		{
			if (SingletoneForm<PrefabFactory>.Instance.prefabs[i].FileNameWithoutExtension == downloader.FileNameWithoutExtension)
			{
				return;
			}
		}
		PrefabHolder prefabHolder = new PrefabHolder();
		prefabHolder.Init(downloader);
		SingletoneForm<PrefabFactory>.Instance.prefabs.Add(prefabHolder);
	}

	public static PrefabHolder GetHolderByName(string Name)
	{
		for (int i = 0; i < SingletoneForm<PrefabFactory>.Instance.prefabs.Count; i++)
		{
			if (SingletoneForm<PrefabFactory>.Instance.prefabs[i].FileNameWithoutExtension == Name)
			{
				return SingletoneForm<PrefabFactory>.Instance.prefabs[i];
			}
		}
		CW.Port.Log.Warning("Object not found " + Name);
		return null;
	}

	public static bool IsHolderExist(string Name)
	{
		for (int i = 0; i < SingletoneForm<PrefabFactory>.Instance.prefabs.Count; i++)
		{
			if (SingletoneForm<PrefabFactory>.Instance.prefabs[i].FileNameWithoutExtension == Name)
			{
				return true;
			}
		}
		return false;
	}

	public override void OnDisconnect()
	{
		LightmapSettings.lightmaps = new LightmapData[0];
		CW.Port.Routine.StopAll(this);
		base.OnDisconnect();
	}
}
