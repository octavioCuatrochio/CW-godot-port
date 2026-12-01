using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ClientWeapon")]
public class ClientWeapon : BaseWeapon
{
	private class GOWithInitialPosition
	{
		public GameObject GO;

		public Vector3 InitialLocalPosition;

		public GOWithInitialPosition(GameObject go, Vector3 initialLocalPosition)
		{
			GO = go;
			InitialLocalPosition = initialLocalPosition;
		}
	}

	private CircleRandom _rand = new CircleRandom();

	private GameObject _root;

	private Material _sniperLens;

	private Weapons _rootType = Weapons.none;

	private string _rootName = string.Empty;

	private bool _shadowsDisabled;

	internal Transform BulletHolder;

	internal Transform ShellHolder;

	internal GameObject TacticalMod;

	internal GameObject OpticMod;

	internal GameObject SilencerMod;

	internal int StartSuitIndex;

	internal bool IsWeaponInited;

	internal List<Renderer> RenderersAll = new List<Renderer>();

	internal List<Renderer> RenderersCurrent = new List<Renderer>();

	[HideInInspector]
	internal bool Visible;

	private List<GOWithInitialPosition> _muzzles = new List<GOWithInitialPosition>();

	private List<GOWithInitialPosition> _toDelete = new List<GOWithInitialPosition>();

	internal Camera OpticCamera { get; private set; }

	internal float AniReloadEndTime => _root.animation["reload_end"].length;

	internal float AniReloadStartTime => _root.animation["reload_start"].length;

	internal float AniReloadLoopTime => _root.animation["reload_loop"].speed;

	internal event Action<BaseWeapon, bool> OnPrefabDownloaded = (BaseWeapon w, bool b) =>
	{
	};

	private void DespawnRoot()
	{
		if (!_root)
		{
			return;
		}
		foreach (Renderer item in RenderersCurrent)
		{
			if ((bool)item)
			{
				item.enabled = false;
			}
		}
		foreach (Renderer item2 in RenderersAll)
		{
			if ((bool)item2)
			{
				item2.enabled = true;
			}
		}
		_root.animation.playAutomatically = false;
		_root.animation.cullingType = AnimationCullingType.BasedOnRenderers;
		_root.animation.Stop();
		_root.animation.clip = null;
		PoolManager.Despawn(string.Concat(_rootType, "_prefab", (!LOD) ? string.Empty : "_lod"), _root.gameObject);
		_root = null;
		BulletHolder = null;
		ShellHolder = null;
		_rootType = Weapons.none;
	}

	public override void OnPoolDespawn()
	{
		IsWeaponInited = false;
		Visible = false;
		audio.Stop();
		audio.clip = null;
		audio.mute = false;
		audio.volume = Audio.soundVolume;
		_rand = new CircleRandom();
		_sniperLens = null;
		if ((bool)OpticCamera)
		{
			OpticCamera.enabled = false;
			OpticCamera = null;
		}
		if (_rootName != string.Empty)
		{
			Loader.Cancel(_rootName);
			_rootName = string.Empty;
		}
		if (Utility.IsModableWeapon((int)type))
		{
			DespawnMods();
		}
		DespawnRoot();
		RenderersAll.Clear();
		RenderersCurrent.Clear();
		_shadowsDisabled = false;
		base.OnPoolDespawn();
	}

	private void DespawnMods()
	{
		int num = (int)type;
		if (Main.IsGameLoaded)
		{
			Dictionary<ModType, int> dictionary = Utility.StringToMods(state.Mods);
			if (dictionary != null)
			{
				foreach (KeyValuePair<ModType, int> item in dictionary)
				{
					MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
					if (modById != null && !modById.IsBasic)
					{
						string text = modById.EngShortName + "_prefab" + ((!LOD) ? string.Empty : "_lod");
						if (OpticMod != null && modById.Type == ModType.optic)
						{
							PoolManager.Despawn(text, OpticMod);
						}
						if (SilencerMod != null && modById.Type == ModType.silencer)
						{
							PoolManager.Despawn(text, SilencerMod);
						}
						if (TacticalMod != null && modById.Type == ModType.tactical)
						{
							PoolManager.Despawn(text, TacticalMod);
						}
					}
				}
			}
		}
		else
		{
			if (OpticMod != null)
			{
				string text2 = OpticMod.name.Replace("optic_", string.Empty).Replace("-lod(Clone)", string.Empty) + "_prefab" + ((!LOD) ? string.Empty : "_lod");
				PoolManager.Despawn(text2, OpticMod);
			}
			if (SilencerMod != null)
			{
				string text3 = SilencerMod.name.Replace("sil_", string.Empty).Replace("-lod(Clone)", string.Empty) + "_prefab" + ((!LOD) ? string.Empty : "_lod");
				PoolManager.Despawn(text3, SilencerMod);
			}
			if (TacticalMod != null)
			{
				string text4 = TacticalMod.name.Replace("tac_", string.Empty).Replace("-lod(Clone)", string.Empty) + "_prefab" + ((!LOD) ? string.Empty : "_lod");
				PoolManager.Despawn(text4, TacticalMod);
			}
		}
		OpticMod = null;
		SilencerMod = null;
		TacticalMod = null;
	}

	internal void Show()
	{
		Visible = true;
		if (!LOD)
		{
		}
		foreach (Renderer item in RenderersCurrent)
		{
			if ((bool)item)
			{
				item.gameObject.layer = ((!LOD) ? LayerMask.NameToLayer("hands_render") : 0);
				item.enabled = true;
				item.castShadows = false;
			}
		}
	}

	internal void Hide()
	{
		Visible = false;
		if ((bool)audio && audio.isPlaying)
		{
			audio.Stop();
		}
		if (!LOD)
		{
		}
		foreach (Renderer item in RenderersCurrent)
		{
			if ((bool)item)
			{
				item.enabled = false;
			}
		}
	}

	private void EnableRenderer(Renderer r)
	{
		r.enabled = true;
		if (!RenderersCurrent.Contains(r))
		{
			RenderersCurrent.Add(r);
		}
	}

	private void DisableRenderer(Renderer r)
	{
		r.enabled = false;
		if (RenderersCurrent.Contains(r))
		{
			RenderersCurrent.Remove(r);
		}
	}

	private void EnableRenderersRecursively(GameObject current, string name)
	{
		if ((name == string.Empty || current.name == name) && (bool)current.renderer)
		{
			EnableRenderer(current.renderer);
		}
		Renderer[] componentsInChildren = current.GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			if (name == string.Empty || current.name == componentsInChildren[i].name)
			{
				EnableRenderer(componentsInChildren[i]);
			}
		}
	}

	private void DisableRenderersRecursively(GameObject current, string name)
	{
		if ((name == string.Empty || current.name.Contains(name)) && (bool)current.renderer)
		{
			DisableRenderer(current.renderer);
		}
		Renderer[] componentsInChildren = current.GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			if (name == string.Empty || componentsInChildren[i].gameObject.name.Contains(name))
			{
				DisableRenderer(componentsInChildren[i]);
			}
		}
	}

	internal void DisableShadows()
	{
		if (!_shadowsDisabled)
		{
			SkinnedMeshRenderer[] componentsInChildren = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>();
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
			{
				skinnedMeshRenderer.castShadows = false;
				skinnedMeshRenderer.receiveShadows = false;
			}
			MeshRenderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<MeshRenderer>();
			foreach (MeshRenderer meshRenderer in componentsInChildren2)
			{
				meshRenderer.castShadows = false;
				meshRenderer.receiveShadows = false;
			}
			_shadowsDisabled = true;
		}
	}

	internal void EnableShadows()
	{
		if (_shadowsDisabled)
		{
			SkinnedMeshRenderer[] componentsInChildren = gameObject.GetComponentsInChildren<SkinnedMeshRenderer>();
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
			{
				skinnedMeshRenderer.castShadows = true;
				skinnedMeshRenderer.receiveShadows = true;
			}
			MeshRenderer[] componentsInChildren2 = gameObject.GetComponentsInChildren<MeshRenderer>();
			foreach (MeshRenderer meshRenderer in componentsInChildren2)
			{
				meshRenderer.castShadows = true;
				meshRenderer.receiveShadows = true;
			}
			_shadowsDisabled = false;
		}
	}

	private bool IsLodLoaded()
	{
		bool result = false;
		string weaponPrefabName = Utility.GetWeaponPrefabName((int)type, WeaponPrefabType.Lod);
		if (PrefabFactory.IsHolderExist(weaponPrefabName) && LOD)
		{
			result = true;
			if (Utility.IsModableWeapon((int)type))
			{
				Dictionary<ModType, int> dictionary = (Main.IsGameLoaded ? Utility.StringToMods(state.Mods) : MasteringSuitsInfo.Instance.Suits[StartSuitIndex].CurrentWeaponsMods[(int)type].Mods);
				foreach (KeyValuePair<ModType, int> item in dictionary)
				{
					MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
					if (!modById.IsBasic && !modById.IsCamo && !modById.IsAmmo)
					{
						string modPrefabName = Utility.GetModPrefabName(modById, WeaponPrefabType.Lod);
						if (!PrefabFactory.IsHolderExist(modPrefabName))
						{
							CW.Port.Log.Info("IsLodLoaded: NOT FOUND " + modPrefabName);
							result = false;
							break;
						}
					}
				}
			}
		}
		return result;
	}

	[Obfuscation(Exclude = true)]
	private void PrefabDownloaded()
	{
		audio.Stop();
		audio.mute = false;
		audio.volume = Audio.soundVolume;
		_rand = new CircleRandom();
		_sniperLens = null;
		if ((bool)OpticCamera)
		{
			OpticCamera.enabled = false;
			OpticCamera = null;
		}
		if (Utility.IsModableWeapon((int)type))
		{
			DespawnMods();
		}
		DespawnRoot();
		RenderersAll.Clear();
		RenderersCurrent.Clear();
		_shadowsDisabled = false;
		_rootType = type;
		Copy(PrefabFactory.GenerateLodWeaponWithoutCreating((int)type).GetComponent<BaseWeapon>());
		Dictionary<ModType, int> dictionary = Utility.StringToMods(state.Mods);
		if (dictionary != null)
		{
			foreach (KeyValuePair<ModType, int> item in dictionary)
			{
				if (item.Value != 0)
				{
					MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
					if (!modById.IsBasic && !modById.IsCamo && !modById.IsAmmo)
					{
						modById.Prefab = PrefabFactory.GenerateLodModWithoutCreating(modById);
					}
				}
			}
		}
		Init(player, (int)type);
		Hide();
	}

	internal override void Init(BaseNetPlayer player, int index)
	{
		base.Init(player, index);
		OpticMod = null;
		SilencerMod = null;
		TacticalMod = null;
		int num = 127;
		string weaponPrefabName = Utility.GetWeaponPrefabName((int)type, WeaponPrefabType.Lod);
		if ((bool)player && LOD && !PrefabFactory.IsHolderExist(weaponPrefabName))
		{
			if (weaponUseType == WeaponUseType.Secondary)
			{
				num = 0;
			}
			if (weaponUseType == WeaponUseType.Primary)
			{
				CW.Port.Log.Info("kac added " + player.UserID);
				num = 5;
			}
		}
		else
		{
			num = index;
		}
		_rootType = (Weapons)num;
		_root = PoolManager.Spawn(string.Concat((Weapons)num, "_prefab", (!LOD) ? string.Empty : "_lod"), weaponPrefab, 4);
		Utility.ChangeParent(_root.transform, base.transform);
		_root.animation.playAutomatically = false;
		_root.animation.cullingType = AnimationCullingType.BasedOnRenderers;
		_root.animation.clip = null;
		_root.animation.Stop();
		base.transform.localPosition = Vector3.zero;
		base.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		if (Utility.IsModableWeapon(num))
		{
			BulletHolder = Utility.FindHierarchy(_root.transform, "muzzleflash") ?? _root.transform;
			if (shellName != string.Empty)
			{
				ShellHolder = Utility.FindHierarchy(_root.transform, "Weapons_shellHolder") ?? _root.transform;
			}
		}
		else
		{
			if (SS)
			{
				BulletHolder = Utility.FindHierarchy(_root.transform, "Weapons_holeHolder_soundSuppressor") ?? _root.transform;
			}
			else
			{
				BulletHolder = Utility.FindHierarchy(_root.transform, "Weapons_holeHolder") ?? _root.transform;
			}
			if (shellName != string.Empty)
			{
				ShellHolder = Utility.FindHierarchy(_root.transform, "Weapons_shellHolder") ?? _root.transform;
			}
		}
		StartSuitIndex = Main.UserInfo.suitNameIndex.Value;
		bool flag = IsLodLoaded();
		InstallMods(num, flag);
		SkinnedMeshRenderer[] componentsInChildren = _root.transform.GetComponentsInChildren<SkinnedMeshRenderer>();
		MeshRenderer[] componentsInChildren2 = _root.transform.GetComponentsInChildren<MeshRenderer>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			for (int j = 0; j < componentsInChildren[i].materials.Length; j++)
			{
				if (componentsInChildren[i].materials[j].shader.name.Contains("p0/Transparent/Reflective/Specular"))
				{
					_sniperLens = componentsInChildren[i].materials[j];
				}
			}
			RenderersAll.Add(componentsInChildren[i]);
		}
		for (int k = 0; k < componentsInChildren2.Length; k++)
		{
			for (int l = 0; l < componentsInChildren2[k].materials.Length; l++)
			{
				if (componentsInChildren2[k].materials[l].shader.name.Contains("p0/Transparent/Reflective/Specular"))
				{
					_sniperLens = componentsInChildren2[k].materials[l];
				}
			}
			RenderersAll.Add(componentsInChildren2[k]);
		}
		if ((bool)_sniperLens)
		{
			OpticCamera = _root.GetComponentInChildren<Camera>();
			if ((bool)OpticCamera)
			{
				CameraListener.Disable(OpticCamera.gameObject);
			}
		}
		RenderersCurrent.AddRange(RenderersAll);
		Transform transform = Utility.FindHierarchy(_root.transform, "ironSight");
		Transform transform2 = Utility.FindHierarchy(_root.transform, "optic_root");
		Transform transform3 = Utility.FindHierarchy(_root.transform, "targetPointer");
		Transform transform4 = Utility.FindHierarchy(_root.transform, "soundSuppressor");
		Transform transform5 = Utility.FindHierarchy(_root.transform, "grip");
		Transform transform6 = Utility.FindHierarchy(_root.transform, "kolimator");
		Transform[] array = null;
		if ((bool)transform6)
		{
			array = transform6.GetComponentsInChildren<Transform>();
		}
		if (Optic || Kolimator)
		{
			if ((bool)transform && (bool)transform.renderer)
			{
				DisableRenderer(transform.renderer);
			}
		}
		else if ((bool)transform && (bool)transform.renderer)
		{
			EnableRenderer(transform.renderer);
		}
		if (Optic)
		{
			if ((bool)transform2)
			{
				if ((bool)transform2.renderer)
				{
					EnableRenderer(transform2.renderer);
				}
				if ((bool)transform2.FindChild("optic_camera"))
				{
					EnableRenderersRecursively(transform2.gameObject, string.Empty);
					transform2.gameObject.SetActiveRecursively(state: true);
				}
			}
		}
		else if ((bool)transform2)
		{
			if ((bool)transform2.renderer)
			{
				DisableRenderer(transform2.renderer);
			}
			if ((bool)transform2.FindChild("optic_camera"))
			{
				DisableRenderersRecursively(transform2.gameObject, string.Empty);
				transform2.gameObject.SetActiveRecursively(state: false);
			}
		}
		if (LTP)
		{
			if ((bool)transform3 && (bool)transform3.renderer)
			{
				EnableRenderer(transform3.renderer);
			}
		}
		else if ((bool)transform3 && (bool)transform3.renderer)
		{
			DisableRenderer(transform3.renderer);
		}
		if (Kolimator)
		{
			if ((bool)transform6)
			{
				if ((bool)transform6.renderer)
				{
					EnableRenderer(transform6.renderer);
				}
				for (int m = 0; m < array.Length; m++)
				{
					if ((bool)array[m].renderer)
					{
						EnableRenderer(array[m].renderer);
					}
				}
			}
		}
		else if ((bool)transform6)
		{
			if ((bool)transform6.renderer)
			{
				DisableRenderer(transform6.renderer);
			}
			for (int n = 0; n < array.Length; n++)
			{
				if ((bool)array[n].renderer)
				{
					DisableRenderer(array[n].renderer);
				}
			}
		}
		if (SS)
		{
			if ((bool)audio)
			{
				audio.volume = Audio.soundVolume * 0.7f;
			}
			if ((bool)transform4 && (bool)transform4.renderer)
			{
				EnableRenderer(transform4.renderer);
			}
		}
		else
		{
			if ((bool)audio)
			{
				audio.volume = Audio.soundVolume;
			}
			if ((bool)transform4 && (bool)transform4.renderer)
			{
				DisableRenderer(transform4.renderer);
			}
		}
		if (Grip)
		{
			if ((bool)transform5 && (bool)transform5.renderer)
			{
				EnableRenderer(transform5.renderer);
			}
		}
		else if ((bool)transform5 && (bool)transform5.renderer)
		{
			DisableRenderer(transform5.renderer);
		}
		if ((bool)player)
		{
		}
		foreach (Renderer item in RenderersAll)
		{
			if ((bool)item)
			{
				item.enabled = false;
			}
		}
		foreach (Renderer item2 in RenderersCurrent)
		{
			if ((bool)item2)
			{
				item2.enabled = true;
			}
		}
		if (state.isMod && !IsAbakan)
		{
			fireSounds = modFireSounds;
			secondSoundScheme = modSecondSoundScheme;
			singleTime = modSingleTime;
			loopFire = modLoopFire;
			tailFire = modTailFire;
		}
		reloadBools = new bool[reloadSounds.Length];
		_rand.InitNew(reloadSounds.Length);
		if ((bool)audio)
		{
			audio.Stop();
			audio.mute = false;
			audio.minDistance = 15f;
			audio.maxDistance = HearRadius;
			if (Main.UserInfo.skillUnlocked(Skills.hear1))
			{
				audio.minDistance *= 1.3f;
				audio.maxDistance *= 1.3f;
			}
		}
		if (!LOD)
		{
			if (DoubleMagazine)
			{
				_root.animation.Play((!FirstReload) ? "fire_start2" : "fire_start");
			}
			else
			{
				_root.animation.Play("fire_start");
			}
		}
		if (secondSoundScheme)
		{
			enabled = true;
		}
		else
		{
			enabled = false;
		}
		if ((bool)player && LOD && !flag)
		{
			_rootName = Loader.DownloadLod(this, () =>
			{
				PrefabDownloaded();
				OnPrefabDownloaded(this, arg2: true);
			});
		}
		if ((bool)player && LOD && flag)
		{
			IsWeaponInited = true;
		}
	}

	private void InstallMods(int prefabIndex, bool isLodLoaded)
	{
		if (!Utility.IsModableWeapon(prefabIndex) || (!isLodLoaded && LOD))
		{
			return;
		}
		Dictionary<ModType, int> dictionary = ((!Main.IsGameLoaded) ? MasteringSuitsInfo.Instance.Suits[StartSuitIndex].CurrentWeaponsMods[prefabIndex].Mods : Utility.StringToMods(state.Mods));
		if (dictionary == null)
		{
			return;
		}
		foreach (Transform item in _root.transform.FindChild("Weapons_Root"))
		{
			if (item.name.Contains("mount"))
			{
				item.gameObject.SetActive(value: false);
			}
		}
		foreach (KeyValuePair<ModType, int> item2 in dictionary)
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(item2.Value);
			if (modById.IsCamo)
			{
				InstallCamo(modById);
				continue;
			}
			Transform transform2;
			if (modById.IsBasic)
			{
				if (!string.IsNullOrEmpty(modById.WeaponSpecificInfo[(int)type].Device))
				{
					transform2 = Utility.FindHierarchy(_root.transform, modById.WeaponSpecificInfo[(int)type].Device);
					transform2.gameObject.SetActive(value: true);
				}
				continue;
			}
			string text = modById.EngShortName + "_prefab" + ((!LOD) ? string.Empty : "_lod");
			if (modById.Prefab == null)
			{
				if (!modById.IsAmmo)
				{
					CW.Port.Log.Error(string.Concat(type, "\t", modById.EngShortName, "\t", item2.Value));
				}
				continue;
			}
			GameObject gameObject = PoolManager.Spawn(text, modById.Prefab, 4);
			if (string.IsNullOrEmpty(modById.WeaponSpecificInfo[(int)type].Device))
			{
				transform2 = _root.transform.FindChild("Weapons_Root").FindChild(item2.Key.ToString());
			}
			else
			{
				transform2 = Utility.FindHierarchy(_root.transform, modById.WeaponSpecificInfo[(int)type].Device);
				transform2.gameObject.SetActive(value: true);
				transform2 = Utility.FindHierarchy(transform2, item2.Key.ToString()).transform;
			}
			if (item2.Key == ModType.optic)
			{
				OpticMod = gameObject;
			}
			else if (item2.Key == ModType.silencer)
			{
				SilencerMod = gameObject;
				ModPrefabConfiguration component = modById.Prefab.GetComponent<ModPrefabConfiguration>();
				muzzleFlashName = component.muzzleFlashName;
				if (modById.IsSilencer)
				{
					silencedMuzzleFlashName = component.muzzleFlashName;
					state.isMod = true;
				}
			}
			else
			{
				TacticalMod = gameObject;
			}
			foreach (Transform item3 in transform2)
			{
				CW.Port.Object.Destroy(item3.gameObject);
			}
			Utility.ChangeParent(gameObject.transform, transform2);
			if (item2.Key == ModType.optic && Main.IsGameLoaded && !LOD && ModsStorage.Instance().GetModById(item2.Value).SightType == SightType.Optic && OpticCamera == null)
			{
				OpticCamera = transform2.GetChild(0).GetChild(0).FindChild("aim_camera")
					.GetChild(0)
					.GetComponent<Camera>();
			}
			if (item2.Key == ModType.silencer)
			{
				BulletHolder = Utility.FindHierarchy(gameObject.transform, "muzzleflash") ?? BulletHolder ?? _root.transform;
			}
			if (modById.WeaponSpecificInfo[(int)type].Scale != Vector3.zero)
			{
				gameObject.transform.localScale = modById.WeaponSpecificInfo[(int)type].Scale;
			}
			if (modById.WeaponSpecificInfo[(int)type].Shift != Vector3.zero)
			{
				gameObject.transform.localPosition = modById.WeaponSpecificInfo[(int)type].Shift;
			}
			gameObject.transform.parent.localScale = new Vector3(1f, 1f, 1.001f);
			string[] disabledGameObjects = modById.WeaponSpecificInfo[(int)type].DisabledGameObjects;
			foreach (string text2 in disabledGameObjects)
			{
				if (text2.Length > 0)
				{
					Transform transform4 = Utility.FindHierarchy(_root.transform, text2);
					transform4.gameObject.SetActive(value: false);
				}
			}
		}
	}

	private void InstallCamo(MasteringMod masteringMod)
	{
		MeshRenderer[] componentsInChildren = _root.GetComponentsInChildren<MeshRenderer>();
		foreach (MeshRenderer meshRenderer in componentsInChildren)
		{
			Material[] materials = meshRenderer.materials;
			foreach (Material material in materials)
			{
				if (material.shader.name.ToLower().Contains("bumped specular mask"))
				{
					material.SetTexture("_DetailTex", masteringMod.Texture);
				}
			}
		}
	}

	internal override void CallLateUpdate()
	{
		if ((bool)_sniperLens)
		{
			_sniperLens.color = Colors.alpha(_sniperLens.color, 1f - player.Ammo.AimPos);
		}
		if (!LOD && G.IsInvoking("PostReload"))
		{
			for (int i = 0; i < reloadSounds.Length; i++)
			{
				if (_root.animation["reload"].time >= reloadTimes[i] && reloadBools[i])
				{
					Audio.Play(GetComponent<PoolItem>(), reloadSounds[i], forcePlay: true, audio.minDistance, audio.maxDistance);
					reloadBools[i] = false;
				}
			}
		}
		UpdateMuzzleFlashesPosition();
	}

	private void UpdateMuzzleFlashesPosition()
	{
		for (int i = 0; i < _muzzles.Count; i++)
		{
			GOWithInitialPosition gOWithInitialPosition = _muzzles[i];
			if (gOWithInitialPosition.GO.GetComponent<PoolItem>().itemActive)
			{
				gOWithInitialPosition.GO.transform.rotation *= BulletHolder.rotation;
				Vector3 vec = BulletHolder.position + gOWithInitialPosition.InitialLocalPosition;
				gOWithInitialPosition.GO.transform.position = StartData.WeaponShaders.Replace.ModifyVec(vec);
			}
			else
			{
				_toDelete.Add(gOWithInitialPosition);
			}
		}
		for (int j = 0; j < _toDelete.Count; j++)
		{
			_muzzles.Remove(_toDelete[j]);
			_toDelete.Remove(_toDelete[j]);
		}
	}

	internal override void Recover()
	{
		base.Recover();
		StopLoopSound();
	}

	internal void StopLoopSound()
	{
		if ((bool)audio.clip && audio.loop)
		{
			audio.Stop();
			audio.clip = null;
			audio.loop = false;
			audio.volume = Audio.soundVolume;
		}
	}

	internal override void AdvanceSound()
	{
		if (secondSoundScheme && G.IsInvoking("StopFireLoopSound") && audio.clip == loopFire && state.clips != 0 && !Damaged)
		{
			G.CancelInvoke("StopFireLoopSound");
			G.Invoke("StopFireLoopSound", singleTime);
		}
	}

	[Obfuscation(Exclude = true)]
	internal override void StopFireLoopSound()
	{
		StopLoopSound();
		Audio.Play(GetComponent<PoolItem>(), tailFire, forcePlay: true, audio.minDistance, audio.maxDistance);
	}

	[Obfuscation(Exclude = true)]
	internal override void ReloadSound()
	{
		Audio.Play(GetComponent<PoolItem>(), boltReloadSounds, forcePlay: true, audio.minDistance, audio.maxDistance);
	}

	internal override void PlayAfterIdleAim()
	{
	}

	internal override void PlayAfterAimIdle()
	{
		if ((bool)OpticCamera)
		{
			CameraListener.Disable(OpticCamera.gameObject);
		}
	}

	internal override void PlayIdleAim()
	{
		if ((Optic || Kolimator) && (bool)OpticCamera)
		{
			CameraListener.Enable(OpticCamera.gameObject);
		}
	}

	internal override void PlayAimIdle()
	{
	}

	internal override void PlayIdleOut()
	{
		audio.mute = true;
	}

	internal override void PlayOutIdle()
	{
		audio.mute = false;
		if (LOD)
		{
			return;
		}
		_root.animation.Stop();
		_root.animation.Rewind();
		if (_root.animation["fire_start"] != null)
		{
			if (DoubleMagazine && _root.animation["fire_start2"] != null)
			{
				_root.animation.Play((!FirstReload) ? "fire_start2" : "fire_start");
			}
			else
			{
				_root.animation.Play("fire_start");
			}
		}
		if (_root.animation["out_to_idle"] != null)
		{
			string text = ((!IsModable || type.ToString().Contains("cs")) ? string.Concat(type, "_out_to_idle") : string.Concat(type, "_cs_out_to_idle"));
			AnimationState animationState = (player as ClientNetPlayer).Animations.handsAnimation[text];
			_root.animation["out_to_idle"].speed = animationState.length / OutIdle;
			_root.animation.Play("out_to_idle");
		}
	}

	internal override void PlayIdle()
	{
		if (!LOD)
		{
			_root.animation.Stop();
			if (DoubleMagazine)
			{
				_root.animation.Play((!FirstReload) ? "fire_start2" : "fire_start");
			}
			else
			{
				_root.animation.Play("fire_start");
			}
		}
	}

	internal override void Cancel()
	{
		if (G.IsInvoking("StopFireLoopSound"))
		{
			StopFireLoopSound();
		}
		base.Cancel();
		if (secondSoundScheme && audio.isPlaying)
		{
			StopLoopSound();
		}
		if (!LOD)
		{
			_root.animation.Stop();
			if (!Damaged)
			{
			}
		}
	}

	public void AnimationPlayBolt(float normalizedTime = 0f)
	{
		_root.animation.Stop();
		_root.animation["bolt"].normalizedTime = normalizedTime;
		_root.animation.Play("bolt");
	}

	protected override void OnFire()
	{
		if (!LOD)
		{
			Main.UserInfo.weaponsStates[(int)type].repair_info = state.repair_info;
		}
		if (isBolt && state.needReload)
		{
			if (!LOD)
			{
				float normalizedTime = ((!player.Ammo.IsAim && !IsModable) ? 0.05f : 0f);
				AnimationPlayBolt(normalizedTime);
				Audio.Play(GetComponent<PoolItem>(), boltReloadSounds, forcePlay: true, audio.minDistance, audio.maxDistance);
			}
			return;
		}
		if ((!isBolt || !player.Ammo.IsAim || state.needReload) && !LOD)
		{
			_root.animation.Stop();
			if (state.clips == 1 && weaponNature == WeaponNature.pistol)
			{
				_root.animation.Play("fire_end");
			}
			else if (DoubleMagazine)
			{
				_root.animation.Play((!FirstReload) ? "fire2" : "fire");
			}
			else if (IsAbakan)
			{
				_root.animation.Play((!state.singleShot && !AbakanFirstShot) ? "fire2" : "fire1");
			}
			else
			{
				_root.animation.Play("fire");
				if (isBolt && IsModable)
				{
					_root.animation.CrossFadeQueued("bolt");
				}
			}
			if (isBolt)
			{
				G.CancelInvoke("ReloadSound");
				G.Invoke("ReloadSound", 0.5f);
			}
		}
		if (secondSoundScheme)
		{
			if (audio.clip != loopFire)
			{
				audio.Stop();
				if (IsAbakan)
				{
					if ((AbakanFirstShot || state.singleShot) && state.clips > 1)
					{
						AudioClip[] array = new AudioClip[2] { modLoopFire, modTailFire };
						audio.loop = false;
						audio.clip = array[CW.Port.Random.Range(0, 2)];
					}
					else
					{
						audio.loop = true;
						audio.clip = loopFire;
					}
				}
				else
				{
					audio.loop = true;
					audio.clip = loopFire;
				}
				audio.volume = Audio.soundVolume;
				audio.priority = 0;
				audio.Play();
			}
			G.CancelInvoke("StopFireLoopSound");
			float num = ((!LOD) ? 0.18f : 0.09f);
			G.Invoke("StopFireLoopSound", (!IsAbakan || (!AbakanFirstShot && (!state.singleShot || state.clips <= 1))) ? singleTime : num);
		}
		else if (fireSounds.Length == 0)
		{
			CW.Port.Log.Info("No fire sounds in " + type);
		}
		else
		{
			Audio.Play(GetComponent<PoolItem>(), fireSounds[(int)(CW.Port.Random.value * (float)fireSounds.Length)], forcePlay: true, audio.minDistance, audio.maxDistance);
		}
		SpawnMuzzleFlash();
	}

	private void SpawnMuzzleFlash()
	{
		GameObject gameObject = null;
		if (!SS && muzzleFlashName != string.Empty)
		{
			gameObject = SingletoneForm<PoolManager>.Instance[muzzleFlashName].Spawn();
		}
		if (SS && silencedMuzzleFlashName != string.Empty)
		{
			gameObject = SingletoneForm<PoolManager>.Instance[silencedMuzzleFlashName].Spawn();
		}
		if (!(gameObject == null))
		{
			if (BulletHolder == null)
			{
				PoolManager.Despawn(gameObject);
				return;
			}
			if (player is ClientNetPlayer)
			{
				gameObject.transform.localScale.Scale(BulletHolder.localScale);
				_muzzles.Add(new GOWithInitialPosition(gameObject, gameObject.transform.localPosition));
				gameObject.transform.rotation *= BulletHolder.rotation;
				Vector3 vec = BulletHolder.position + gameObject.transform.localPosition;
				gameObject.transform.position = StartData.WeaponShaders.Replace.ModifyVec(vec);
			}
			else
			{
				Utility.ChangeParent(gameObject.transform, BulletHolder);
				gameObject.transform.position = BulletHolder.position;
			}
			gameObject.transform.rotation = BulletHolder.rotation * Quaternion.Euler(90f, 0f, 0f);
			if (LOD)
			{
				gameObject.transform.position += gameObject.transform.forward * 0.05f;
				Utility.SetLayerRecursively(gameObject, 0);
			}
		}
	}

	protected override void OnReload()
	{
		BattleScreenGUI.showAmmo = true;
		if (LOD)
		{
			return;
		}
		if (DoubleMagazine)
		{
			string text = ((!FirstReload) ? "reload" : "reload2");
			_root.animation[text].speed = (player as ClientNetPlayer).Animations.ReloadLenght() / ReloadTime;
			_root.animation.Play(text);
			for (int i = 0; i < reloadSounds.Length; i++)
			{
				reloadBools[i] = true;
			}
			if (FirstReload)
			{
				Audio.Play(GetComponent<PoolItem>(), boltReloadSounds, forcePlay: true, audio.minDistance, audio.maxDistance);
			}
		}
		else
		{
			_root.animation["reload"].speed = (player as ClientNetPlayer).Animations.ReloadLenght() / ReloadTime;
			_root.animation.Play("reload");
			for (int j = 0; j < reloadSounds.Length; j++)
			{
				reloadBools[j] = true;
			}
		}
	}

	protected override void OnPompovikReloadStart()
	{
		BattleScreenGUI.showAmmo = true;
		if (!LOD)
		{
			_root.animation.Stop();
			_root.animation["reload_start"].speed = ((!UseShotGunReload) ? player.Animations.ReloadStartLenght() : 1f);
			_root.animation.Play("reload_start");
			Audio.Play(GetComponent<PoolItem>(), reloadSounds[0], forcePlay: true, audio.minDistance, audio.maxDistance);
		}
	}

	protected override void OnReloadStart()
	{
		if (!LOD)
		{
			Audio.Play(GetComponent<PoolItem>(), reloadSounds[1], forcePlay: true, audio.minDistance, audio.maxDistance);
		}
	}

	protected override void OnCanInsertClip(float time)
	{
		if (!LOD)
		{
			_root.animation.Stop();
			_root.animation["reload_loop"].speed = _root.animation["reload_loop"].length / time;
			_root.animation.Play("reload_loop");
		}
	}

	protected override void OnInsertClipSound()
	{
		if (!LOD)
		{
			int num = (int)(CW.Port.Random.value * 3f);
			Audio.Play(GetComponent<PoolItem>(), reloadSounds[1 + num], forcePlay: true, audio.minDistance, audio.maxDistance);
		}
	}

	protected override void OnReloadEnd()
	{
		if (!LOD)
		{
			_root.animation.Stop();
			_root.animation["reload_end"].speed = ((!UseShotGunReload) ? player.Animations.ReloadStartLenght() : 1f);
			float num = _root.animation["reload_end"].length / 2.25f;
			if (weaponNature == WeaponNature.shotgun && pompovik && IsModable)
			{
				num /= 3f;
			}
			_root.animation.Play("reload_end");
			CW.Port.Invokes.Invoke(this, "AudioReloadEnd", num);
		}
	}

	protected override void AdditionalMuzzleFlash()
	{
		if (BulletHolder == null)
		{
			return;
		}
		if (!SS && muzzleFlashName != string.Empty)
		{
			GameObject gameObject = SingletoneForm<PoolManager>.Instance[muzzleFlashName].Spawn();
			Utility.ChangeParent(gameObject.transform, BulletHolder);
			if (player is ClientNetPlayer)
			{
				gameObject.transform.position = StartData.WeaponShaders.Replace.ModifyVec(BulletHolder.position);
			}
			else
			{
				gameObject.transform.position = BulletHolder.position;
			}
			gameObject.transform.rotation = BulletHolder.rotation * Quaternion.Euler(90f, 0f, 0f);
			if (LOD)
			{
				gameObject.transform.position += gameObject.transform.forward * 0.05f;
				Utility.SetLayerRecursively(gameObject, 0);
			}
		}
		if (SS && silencedMuzzleFlashName != string.Empty)
		{
			GameObject gameObject2 = SingletoneForm<PoolManager>.Instance[silencedMuzzleFlashName].Spawn();
			Utility.ChangeParent(gameObject2.transform, BulletHolder);
			if (player is ClientNetPlayer)
			{
				gameObject2.transform.position = StartData.WeaponShaders.Replace.ModifyVec(BulletHolder.position);
			}
			else
			{
				gameObject2.transform.position = BulletHolder.position;
			}
			gameObject2.transform.rotation = BulletHolder.rotation * Quaternion.Euler(90f, 0f, 0f);
			if (LOD)
			{
				gameObject2.transform.position += gameObject2.transform.forward * 0.05f;
				Utility.SetLayerRecursively(gameObject2, 0);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void AudioReloadEnd()
	{
		Audio.Play(GetComponent<PoolItem>(), reloadSounds[4], forcePlay: true, audio.minDistance, audio.maxDistance);
	}
}
