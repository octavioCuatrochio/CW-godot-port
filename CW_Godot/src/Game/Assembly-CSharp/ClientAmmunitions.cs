using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ClientAmmunitions")]
internal class ClientAmmunitions : BaseAmmunitions
{
	private GameObject marker;

	private Transform Arms_root_Animated;

	private Vector3 Arms_root_Animated_StartPos = Vector3.zero;

	private Vector3 Arms_root_Animated_StartRot = Vector3.zero;

	private Vector3 cockshot = Vector3.zero;

	private float cockShotDist;

	private float prevDelta = -1f;

	private float nowDelta;

	private float speedDelta = 2f;

	private float prevCamFov = 60f;

	private float nowCamFov = 40f;

	private float speedCamFov = 1f;

	private float prevWeapFov = 40f;

	private float nowWeapFov = 40f;

	private float speedWeapFov = 1f;

	private int layerMask;

	private int dirtMask;

	protected Transform knife;

	private BattleScreenGUI battleScreen;

	private float BoltDistortStartTime => CurrentWeapon.type switch
	{
		Weapons.awm => 0.3f, 
		Weapons.mosina => 0.126f, 
		Weapons.vihlop => 0.255f, 
		_ => 0.124f, 
	};

	private void DestroyMarker()
	{
		if ((bool)marker)
		{
			SingletoneForm<PoolManager>.Instance[marker.name].Despawn(marker.GetComponent<PoolItem>());
			marker = null;
		}
	}

	public override void OnPoolDespawn()
	{
		DestroyMarker();
		Arms_root_Animated = null;
		Arms_root_Animated_StartPos = Vector3.zero;
		Arms_root_Animated_StartRot = Vector3.zero;
		cockshot = Vector3.zero;
		cockShotDist = 0f;
		prevDelta = 0f;
		nowDelta = 0f;
		speedDelta = 2f;
		prevCamFov = Main.UserInfo.settings.fov;
		nowCamFov = 40f;
		speedCamFov = 1f;
		prevWeapFov = 40f;
		nowWeapFov = 40f;
		speedWeapFov = 1f;
		layerMask = 0;
		if ((bool)knife)
		{
			knife.renderer.enabled = false;
		}
		knife = null;
		battleScreen = null;
		if ((bool)player && (bool)player.MainCamera)
		{
			player.MainCamera.fov = Main.UserInfo.settings.fov;
		}
		if ((bool)player && player.GetType() == typeof(ClientNetPlayer))
		{
			StartData.WeaponShaders.Replace.SetWeaponAspect(0.66f);
		}
		base.OnPoolDespawn();
	}

	public override void OnPoolSpawn()
	{
		base.OnPoolSpawn();
	}

	protected override void TakeWeapon()
	{
		base.TakeWeapon();
		if ((bool)cSecondary)
		{
			Utility.ChangeParent(cSecondary.transform, gunHolderBone.transform);
			cSecondary.transform.localPosition = Vector3.zero;
			cSecondary.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		}
		if ((bool)cPrimary)
		{
			Utility.ChangeParent(cPrimary.transform, gunHolderBone.transform);
			cPrimary.transform.localPosition = Vector3.zero;
			cPrimary.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		}
	}

	[Obfuscation(Exclude = true)]
	public override void Binoculars()
	{
		if (Thermal.Exist)
		{
			Thermal.StartSwitch(!Thermal.On);
		}
		if (BreakableGroup || !CanUseBinocular || state.supportReady || state.equiped == WeaponEquipedState.Marker)
		{
			return;
		}
		if (useBinocular)
		{
			state.equiped = state.preSupportEquiped;
			if (state.equiped == WeaponEquipedState.none)
			{
				state.equiped = WeaponEquipedState.Secondary;
			}
			useBinocular = false;
			Binocular.StartSwitch(on: false);
			OutIdle();
		}
		else if (state.isAim)
		{
			player.rightClick.Hide(0.5f, 0f);
			ChangeAimMode();
			G.Invoke("Binoculars", CurrentWeapon.AimIdleTime * 1.05f);
		}
		else
		{
			IdleOut();
			G.Invoke("AfterBinocularsIdleOut", CurrentWeapon.IdleOut);
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterBinocularsIdleOut()
	{
		state.preSupportEquiped = state.equiped;
		state.equiped = WeaponEquipedState.Visor;
		useBinocular = true;
		Binocular.StartSwitch(on: true);
		OutIdle();
	}

	public override void Cancel()
	{
		Binocular.StartSwitch(on: false);
		useBinocular = false;
		G.CancelInvoke();
		if ((bool)cSecondary)
		{
			cSecondary.Cancel();
		}
		if ((bool)cPrimary)
		{
			cPrimary.Cancel();
		}
	}

	public override void Init(BaseNetPlayer player)
	{
		base.Init(player);
		knife = Utility.FindHierarchy(transform, "knife");
		if (knife != null)
		{
			knife.renderer.enabled = false;
		}
		if (!LOD)
		{
			Utility.ChangeParent(knife, gunHolderBone);
			GetComponent<Animations>().Init();
			battleScreen = SingletoneComponent<Main>.Instance.GetComponentInChildren<BattleScreenGUI>();
		}
		if (player.Ammo != null && player.Ammo.CurrentWeapon != null && player.Ammo.CurrentWeapon.Optic && player.Ammo.CurrentWeapon.OpticZoomed)
		{
			player.Ammo.CurrentWeapon.OpticZoomed = false;
			ClientWeapon clientWeapon = player.Ammo.CurrentWeapon as ClientWeapon;
			if ((bool)clientWeapon)
			{
				clientWeapon.OpticCamera.fieldOfView *= 2f;
			}
		}
	}

	public override void Recover(AmmoState i)
	{
		Hide();
		base.Recover(i);
		Show();
		if (!NotLOD || !weaponEquiped)
		{
			return;
		}
		player.Animations.Arms.renderer.enabled = true;
		EventFactory.Call("Fire");
		if (CurrentWeapon.IsModable)
		{
			player.Animations.SetPreName(CurrentWeapon.type.ToString() + "_cs");
		}
		else
		{
			player.Animations.SetPreName(CurrentWeapon.type.ToString());
		}
		player.Animations.SetWeapon(CurrentWeapon.FireAnimations, CurrentWeapon.FireAimAnimations);
		CurrentWeapon.transform.parent = gunHolderBone.transform;
		CurrentWeapon.transform.localPosition = Vector3.zero;
		CurrentWeapon.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		player.Animations.Init();
		if (weaponEquiped)
		{
			if (state.isAim && (CurrentWeapon.Optic || CurrentWeapon.Kolimator))
			{
				player.Animations.PlayAimOpticFrame();
			}
			else if (state.isAim)
			{
				player.Animations.PlayAimFrame();
			}
			else
			{
				player.Animations.PlayIdleFrame();
			}
		}
	}

	public override void SwitchOptic()
	{
		if ((int)player.UserID != (int)Main.UserInfo.userID || player.playerInfo.playerClass != PlayerClass.sniper || !player.playerInfo.clanSkillUnlocked(Cl_Skills.cl_sni3) || !player.Ammo.CurrentWeapon.Optic || !IsAim)
		{
			return;
		}
		ClientWeapon clientWeapon = player.Ammo.CurrentWeapon as ClientWeapon;
		if (!(clientWeapon == null))
		{
			if (!clientWeapon.OpticZoomed)
			{
				clientWeapon.OpticCamera.fieldOfView = clientWeapon.OpticCamera.fieldOfView / 2f;
				clientWeapon.OpticZoomed = true;
			}
			else
			{
				clientWeapon.OpticCamera.fieldOfView = clientWeapon.OpticCamera.fieldOfView * 2f;
				clientWeapon.OpticZoomed = false;
			}
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.SwitchOpticSound, forcePlay: false, 10f, 150f);
		}
	}

	public override void AdditionalMagazineSound()
	{
		if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.IsPrimary && player.Ammo.CurrentWeapon.state.bagSize <= player.Ammo.CurrentWeapon.bagSize - player.Ammo.CurrentWeapon.magSize)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.AdditionalAmmunitionSound, forcePlay: false, 10f, 150f);
		}
	}

	public override void CallLateUpdate()
	{
		base.CallLateUpdate();
		if (CW.Port.Invokes.IsInvoking(this, "PatronsRendererToggle") && !CurrentWeapon.isBelt)
		{
			CW.Port.Invokes.CancelInvoke(this, "PatronsRendererToggle");
		}
		if (LOD)
		{
			return;
		}
		if (weaponEquiped && (bool)player.MainCamera)
		{
			if ((bool)cPrimary && cPrimary.correct && CurrentWeapon == cPrimary)
			{
				if (cPrimary.correctAlways)
				{
					Arms_root_Animated.localPosition = cPrimary.rootPositionCorrect;
					Arms_root_Animated.localEulerAngles = cPrimary.rootRotationCorrect;
				}
				else
				{
					Arms_root_Animated.localPosition = cPrimary.rootPositionCorrect * AimPos + (1f - AimPos) * Arms_root_Animated_StartPos;
					Arms_root_Animated.localEulerAngles = cPrimary.rootRotationCorrect * AimPos + (1f - AimPos) * Arms_root_Animated_StartRot;
				}
			}
			if ((bool)cSecondary && cSecondary.correct && CurrentWeapon == cSecondary)
			{
				if (cSecondary.correctAlways)
				{
					Arms_root_Animated.localPosition = cSecondary.rootPositionCorrect;
					Arms_root_Animated.localEulerAngles = cSecondary.rootRotationCorrect;
				}
				else
				{
					Arms_root_Animated.localPosition = cSecondary.rootPositionCorrect * AimPos + (1f - AimPos) * Arms_root_Animated_StartPos;
					Arms_root_Animated.localEulerAngles = cSecondary.rootRotationCorrect * AimPos + (1f - AimPos) * Arms_root_Animated_StartRot;
				}
			}
			cockShotDist = 10f * Godot.Mathf.Tan(CurrentWeapon.CurrentAccuracy * ((float)Math.PI / 180f));
			cockshot = player.MainCamera.transform.position + player.MainCamera.transform.forward * 10f + player.MainCamera.transform.right * cockShotDist;
			cockshot = player.MainCamera.WorldToScreenPoint(cockshot);
			cockshot.x = cockshot.x / (float)CW.Port.Display.width - 0.5f;
			cockshot.y = cockshot.y / (float)CW.Port.Display.height - 0.5f;
			cockshot.z = 0f;
			nowDelta = cockshot.magnitude;
			if (nowDelta < 0.01f)
			{
				nowDelta = 0f;
			}
			if (prevDelta == -1f)
			{
				prevDelta = nowDelta;
			}
			prevDelta += speedDelta * (nowDelta - prevDelta) * CW.Port.GameTime.deltaTime * 4f;
			battleScreen.delta.x = prevDelta;
			battleScreen.delta.y = prevDelta;
			battleScreen.accuracy = Mathf.Max(1f - prevDelta * 10f, 0f);
			if (state.isAim || CurrentWeapon.weaponSpecific == WeaponSpecific.sniper)
			{
				battleScreen.accuracy = 0f;
			}
			if (CurrentWeapon.stab_now.Enabled)
			{
				battleScreen.stab_alpha.Show(0.5f, 0f);
			}
			else
			{
				battleScreen.stab_alpha.Hide(0.5f, 0f);
			}
			float baseFov = Main.UserInfo.settings.fov;
			if (G.IsInvoking("AfterAimIdle"))
			{
				nowCamFov = baseFov - CurrentWeapon.worldAimFov + CurrentWeapon.worldAimFov * aimGNAME.Get();
				nowWeapFov = CurrentWeapon.AimFov + (40f - CurrentWeapon.AimFov) * aimWeapGNAME.Get();
			}
			else if (G.IsInvoking("AfterIdleAim"))
			{
				nowCamFov = baseFov - CurrentWeapon.worldAimFov * aimGNAME.Get();
				nowWeapFov = 40f - (40f - CurrentWeapon.AimFov) * aimWeapGNAME.Get();
			}
			else if (state.isAim)
			{
				nowCamFov = baseFov - CurrentWeapon.worldAimFov;
				nowWeapFov = CurrentWeapon.AimFov;
			}
			else
			{
				nowCamFov = baseFov;
				nowWeapFov = 40f;
			}
			prevCamFov += speedCamFov * (nowCamFov - prevCamFov) * CW.Port.GameTime.deltaTime * 10f;
			prevWeapFov += speedWeapFov * (nowWeapFov - prevWeapFov) * CW.Port.GameTime.deltaTime * 40f;
			float num = Godot.Mathf.Clamp(player.rightClick.visibility_clean - 0.5f, 0f, 0.5f) * 10f;
			player.MainCamera.fov = prevCamFov - num;
			StartData.WeaponShaders.Replace.SetWeaponAspect((nowWeapFov - num * 0.2f) * 0.0166f);
		}
		else if ((bool)player.MainCamera)
		{
			if (state.equiped == WeaponEquipedState.Visor && Binocular.Exist)
			{
				nowCamFov = Binocular.Instance.FOV;
				nowWeapFov = nowCamFov - 20f;
			}
			prevCamFov += speedCamFov * (nowCamFov - prevCamFov) * CW.Port.GameTime.deltaTime * 10f;
			prevWeapFov += speedWeapFov * (nowWeapFov - prevWeapFov) * CW.Port.GameTime.deltaTime * 10f;
			player.MainCamera.fov = prevCamFov - 5f * Mathf.Min(Mathf.Max(player.rightClick.visibility_clean - 0.5f, 0f), 0.5f) / 0.5f;
			StartData.WeaponShaders.Replace.SetWeaponAspect(nowWeapFov * 0.0166f - 5f * Mathf.Min(Mathf.Max(player.rightClick.visibility_clean - 0.5f, 0f), 0.5f) / 0.5f);
		}
	}

	protected override void SingleAttack(WeaponNature nature, BaseWeapon weapon = null)
	{
		if (useBinocular)
		{
			return;
		}
		base.SingleAttack(nature, weapon);
		bool flag = nature == WeaponNature.knife;
		Vector3 position = Peer.ClientGame.LocalPlayer.Position;
		player.OnSingleAttack(nature);
		CW.Port.Random.seed = player.Ammo.state.randomSeed;
		float f = 0f;
		if (weaponEquiped)
		{
			f = CurrentWeapon.CurrentAccuracy * ((float)Math.PI / 180f);
		}
		float num = 1f;
		if (CurrentWeapon.weaponNature == WeaponNature.shotgun && Utility.IsModableWeapon((int)CurrentWeapon.type))
		{
			num = ((!CurrentWeapon.Slug) ? CurrentWeapon.ShotGroupingProc : 1f);
		}
		Vector3 vector = new Vector3(CW.Port.Random.insideUnitCircle.x * Godot.Mathf.Sin(f) * num, CW.Port.Random.insideUnitCircle.y * Godot.Mathf.Sin(f) * num, Godot.Mathf.Cos(f));
		Ray ray = new Ray(player.MainCamera.transform.position, Quaternion.Euler(player.Euler.x + 90f, player.Euler.y, player.Euler.z) * vector.normalized);
		if (LOD)
		{
			if (!flag)
			{
				Vector3 lineEnd = ray.origin + ray.direction * 100f;
				Vector3 vector2 = Utility.ProjectPointLine(position, ray.origin, lineEnd);
				float magnitude = (vector2 - position).magnitude;
				if (magnitude < 1.5f)
				{
					AudioSource audioSource = Audio.Play(vector2, SingletoneForm<SoundFactory>.Instance.whizClips[(int)((float)SingletoneForm<SoundFactory>.Instance.whizClips.Length * CW.Port.Random.value)], -1f, -1f);
					audioSource.minDistance = 0.3f;
					audioSource.maxDistance = 2f;
				}
			}
		}
		else
		{
			BattleScreenGUI.I.Fire();
		}
		float distance = 1000f;
		if (flag)
		{
			distance = 1.5f;
		}
		if (layerMask == 0)
		{
			layerMask = (1 << LayerMask.NameToLayer("client_ragdoll")) | (1 << LayerMask.NameToLayer("Water")) | PhysicsUtility.level_layers;
		}
		RaycastHit[] array = Physics.RaycastAll(ray, distance, layerMask);
		if (array.Length == 0)
		{
			return;
		}
		StaticUtils.RaycastHitSort(array);
		if (flag && NotLOD)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.knifeSounds[1], forcePlay: false, 10f, 150f);
		}
		float num2;
		if (flag)
		{
			num2 = 1000f;
		}
		else
		{
			num2 = CurrentWeapon.damage + ApAmmo;
			if (CurrentWeapon.weaponNature == WeaponNature.shotgun && !CurrentWeapon.Slug)
			{
				num2 = CurrentWeapon.damage / (float)CurrentWeapon.caseshot + ApAmmo;
			}
			else if (CurrentWeapon.weaponNature == WeaponNature.shotgun && CurrentWeapon.Slug)
			{
				num2 = CurrentWeapon.damage + ApAmmo;
			}
		}
		RaycastHit raycastHit = default;
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit2 = array[i];
			Transform transform = raycastHit2.transform;
			string text = raycastHit2.collider.material.name;
			DamageX component = transform.GetComponent<DamageX>();
			bool flag2 = text.Contains("blood");
			if ((bool)component && component.player == player)
			{
				continue;
			}
			if (Vector3.Distance(position, raycastHit2.point) < 2f && (text.Contains("concrete") || text.Contains("soil") || text.Contains("wood")))
			{
				Vector3 vector3 = CameraListener.Camera.WorldToScreenPoint(raycastHit2.point);
				if (vector3.z >= 0f && vector3.y < (float)CW.Port.Display.height && vector3.y > 0f && vector3.x < (float)CW.Port.Display.width && vector3.x > 0f)
				{
					BattleScreenGUI.DirtToFace();
				}
			}
			if (flag2)
			{
				if (i < array.Length - 1 && !flag)
				{
					bool flag3 = false;
					for (int j = i + 1; j < array.Length; j++)
					{
						if (!array[j].collider.material.name.Contains("blood"))
						{
							DecalsAndTracersData.CreateBody(raycastHit2, array[j]);
							flag3 = true;
							break;
						}
					}
					if (!flag3)
					{
						DecalsAndTracersData.CreateBody(raycastHit2);
					}
				}
				else
				{
					DecalsAndTracersData.CreateBody(raycastHit2);
				}
			}
			else
			{
				DecalsAndTracersData.Create(raycastHit2, flag);
			}
			if (flag2)
			{
				raycastHit2.rigidbody.AddForce(-raycastHit2.normal * 50f, ForceMode.Impulse);
				raycastHit = raycastHit2;
				break;
			}
			float num3 = ((!flag) ? CurrentWeapon.PierceReducer : 1f);
			string text2 = transform.tag;
			if (text2.Contains("piercesAll"))
			{
				num2 -= 0f * num3;
			}
			if (text2.Contains("piercesLight"))
			{
				num2 -= 20f * num3;
			}
			if (text2.Contains("piercesMedium"))
			{
				num2 -= 30f * num3;
			}
			if (text2.Contains("piercesHeavy"))
			{
				num2 -= 40f * num3;
			}
			if (text2.Contains("Untagged"))
			{
				num2 -= 10000f;
			}
			if (num2 <= 0f)
			{
				raycastHit = raycastHit2;
				break;
			}
			raycastHit = raycastHit2;
		}
		if (!flag)
		{
			byte alpha = byte.MaxValue;
			if (Peer.Info.Hardcore)
			{
				alpha = 153;
			}
			if (player.playerInfo.skillUnlocked(Skills.longb_mg))
			{
				alpha = 178;
			}
			bool doubleSpeed = (int)player.ID == (int)Peer.ClientGame.LocalPlayer.ID && Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.Optic && Peer.ClientGame.LocalPlayer.Ammo.IsAim;
			Tracer.Create((CurrentWeapon as ClientWeapon).BulletHolder.position, raycastHit.point, alpha, doubleSpeed);
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void IdleOut()
	{
		base.IdleOut();
		if (NotLOD)
		{
			if (weaponEquiped)
			{
				player.Animations.PlayIdleOut(CurrentWeapon.IdleOut);
				CurrentWeapon.PlayIdleOut();
			}
			else
			{
				player.Animations.SupportIdleOut(CVars.pl_marker_idle_to_out);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void OutIdle()
	{
		knife.renderer.enabled = false;
		if (weaponEquiped)
		{
			Hide();
			Show();
			CurrentWeapon.PlayOutIdle();
			G.Invoke("PlayEquipSound", CurrentWeapon.equipTime);
		}
		if (NotLOD)
		{
			player.Animations.Arms.renderer.enabled = true;
			if (weaponEquiped)
			{
				DestroyMarker();
				if (CurrentWeapon.IsModable)
				{
					player.Animations.SetPreName(CurrentWeapon.type.ToString() + "_cs");
				}
				else
				{
					player.Animations.SetPreName(CurrentWeapon.type.ToString());
				}
				player.Animations.SetWeapon(CurrentWeapon.FireAnimations, CurrentWeapon.FireAimAnimations);
				player.Animations.PlayOutIdle(CurrentWeapon.OutIdle);
			}
			else if (state.equiped == WeaponEquipedState.Marker)
			{
				player.Animations.SupportOutIdle(CVars.pl_marker_out_to_idle);
			}
			if (CurrentWeapon.isBelt && CurrentWeapon.state.clips <= CurrentWeapon.hideAmmoCount)
			{
				PatronsRendererToggle(enable: false, CurrentWeapon.state.clips);
			}
		}
		base.OutIdle();
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterOutIdle()
	{
		base.AfterOutIdle();
		if (NotLOD && weaponEquiped)
		{
			player.Animations.PlayIdleFrame();
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterGrenade()
	{
		if (NotLOD)
		{
			player.Animations.Arms.renderer.enabled = true;
			if (player.playerInfo.hasSonar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = true;
			}
			else if (player.playerInfo.hasMortar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = true;
			}
		}
		base.AfterGrenade();
	}

	[Obfuscation(Exclude = true)]
	protected override void GrenadeLaunch()
	{
		if (!LOD)
		{
			Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.changeClips[4], -1f, -1f);
			EventFactory.Call("Grenade");
		}
	}

	public override void Knife()
	{
		if (BreakableGroup || state.supportReady || useBinocular)
		{
			return;
		}
		base.Knife();
		knife.renderer.enabled = true;
		if (!NotLOD)
		{
			return;
		}
		if (weaponEquiped)
		{
			CurrentWeapon.PlayIdle();
		}
		Audio.Play(transform.position, SingletoneForm<SoundFactory>.Instance.knifeSounds[0], -1f, -1f);
		Hide();
		player.Animations.Knife(0.9f);
		(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.knife_hit);
		EntityNetPlayer entityNetPlayer = player as EntityNetPlayer;
		if (!(entityNetPlayer != null) || !entityNetPlayer.isPlayer)
		{
			if (player.playerInfo.hasSonar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
			}
			else if (player.playerInfo.hasMortar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterKnife()
	{
		OutIdle();
		knife.renderer.enabled = false;
		if (NotLOD)
		{
			if (player.playerInfo.hasSonar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = true;
			}
			else if (player.playerInfo.hasMortar && (bool)marker)
			{
				marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = true;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void SupportOutIdle()
	{
		base.SupportOutIdle();
		if (NotLOD)
		{
			DestroyMarker();
			marker = SingletoneForm<PoolManager>.Instance["client_marker"].Spawn();
			StartData.weaponShaders.ReplaceEntity(marker);
			marker.GetComponentInChildren<SkinnedMeshRenderer>().gameObject.layer = LayerMask.NameToLayer("hands_render");
			Utility.ChangeParent(marker.transform, gunHolderBone);
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[5], forcePlay: false, 10f, 150f);
		}
		Hide();
	}

	[Obfuscation(Exclude = true)]
	protected override void SupportLight()
	{
		if (NotLOD)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[6], forcePlay: false, 10f, 150f);
			if (player.playerInfo.hasSonar && (bool)marker && lastSupport == ArmstreakEnum.sonar)
			{
				marker.transform.FindChild("marker_green").renderer.enabled = true;
				marker.transform.FindChild("marker_green").gameObject.layer = LayerMask.NameToLayer("hands_render");
			}
			else if (player.playerInfo.hasMortar && (bool)marker)
			{
				marker.transform.FindChild("marker_red").renderer.enabled = true;
				marker.transform.FindChild("marker_red").gameObject.layer = LayerMask.NameToLayer("hands_render");
			}
		}
	}

	public override void SupportAim()
	{
		if (!state.supportReady && !(marker == null))
		{
			base.SupportAim();
			if (!LOD)
			{
				marker.animation.Play();
				player.Animations.ChargeSupport();
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterSupport()
	{
		if (state.equiped != WeaponEquipedState.Primary || state.equiped != WeaponEquipedState.Secondary)
		{
			state.equiped = state.preSupportEquiped;
		}
		if (state.equiped == WeaponEquipedState.none)
		{
			state.equiped = WeaponEquipedState.Secondary;
		}
		Show();
		if (CurrentWeapon.isBelt && CurrentWeapon.state.clips <= CurrentWeapon.hideAmmoCount && NotLOD)
		{
			PatronsRendererToggle(enable: false, CurrentWeapon.state.clips);
		}
	}

	public virtual void Hide()
	{
		if ((bool)cPrimary)
		{
			(cPrimary as ClientWeapon).Hide();
		}
		if ((bool)cSecondary)
		{
			(cSecondary as ClientWeapon).Hide();
		}
	}

	public virtual void Show()
	{
		if (state.equiped == WeaponEquipedState.Secondary && cSecondary != null)
		{
			(cSecondary as ClientWeapon).Show();
		}
		if (state.equiped == WeaponEquipedState.Primary && cPrimary != null)
		{
			(cPrimary as ClientWeapon).Show();
		}
	}

	[Obfuscation(Exclude = true)]
	protected void PlayEquipSound()
	{
		if (!NotLOD)
		{
			return;
		}
		if (CurrentWeapon != null && CurrentWeapon.equip != null)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), CurrentWeapon.equip, forcePlay: false, 10f, 150f);
			return;
		}
		if (state.equiped == WeaponEquipedState.Secondary)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[1], forcePlay: false, 10f, 150f);
		}
		if (state.equiped == WeaponEquipedState.Primary)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[2], forcePlay: false, 10f, 150f);
		}
	}

	protected override void PrepareWeapon()
	{
		if (!LOD)
		{
			gunHolderBone = Utility.FindHierarchy(transform, "Arms_Weapons_Bone").transform;
			Arms_root_Animated = Utility.FindHierarchy(transform, "Arms_root_Animated").transform;
			Arms_root_Animated_StartPos = Arms_root_Animated.transform.localPosition;
			Arms_root_Animated_StartRot = Arms_root_Animated.transform.localEulerAngles;
		}
		else
		{
			gunHolderBone = transform.parent.GetComponentInChildren<WeaponHolder>().transform;
		}
		PrepareSecondary();
		PreparePrimary();
	}

	private void PreparePrimary()
	{
		if (state.primaryIndex == 127)
		{
			return;
		}
		GameObject gameObject = PoolManager.Spawn("client_weapon");
		cPrimary = gameObject.GetComponent<ClientWeapon>();
		cPrimary.state.isMod = state.primaryMod;
		cPrimary.state.Mods = state.primaryState.Mods;
		if (NotLOD)
		{
			cPrimary.Copy(PrefabFactory.GenerateWeaponWithoutCreating(state.primaryIndex).GetComponent<BaseWeapon>());
		}
		else
		{
			cPrimary.Copy(PrefabFactory.GenerateLodPrimaryWeaponWithoutCreating(state.primaryIndex).GetComponent<BaseWeapon>());
		}
		if (Utility.IsModableWeapon(state.primaryIndex))
		{
			Dictionary<ModType, int> dictionary = ((!Main.IsGameLoaded) ? MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex.Value].CurrentWeaponsMods[state.primaryIndex].Mods : Utility.StringToMods(state.primaryState.Mods));
			if (dictionary != null)
			{
				foreach (KeyValuePair<ModType, int> item in dictionary)
				{
					if (item.Value == 0)
					{
						continue;
					}
					MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
					if (modById == null || modById.IsBasic || modById.IsCamo || modById.IsAmmo)
					{
						continue;
					}
					string modPrefabName = Utility.GetModPrefabName(modById);
					string modPrefabName2 = Utility.GetModPrefabName(modById, WeaponPrefabType.Lod);
					if (NotLOD)
					{
						if (PrefabFactory.IsHolderExist(modPrefabName))
						{
							modById.Prefab = PrefabFactory.GenerateModWithoutCreating(modById);
						}
						else
						{
							Console.WriteLine("Primary -- Mod Holder not exist: " + modPrefabName, Color.red);
						}
					}
					else if (PrefabFactory.IsHolderExist(modPrefabName2))
					{
						modById.Prefab = PrefabFactory.GenerateLodModWithoutCreating(modById);
					}
				}
			}
		}
		cPrimary.Init(player, state.primaryIndex);
		cPrimary.AfterInit(state.primaryState.repair_info);
	}

	private void PrepareSecondary()
	{
		GameObject gameObject = PoolManager.Spawn("client_weapon");
		Utility.ChangeParent(gameObject.transform, transform);
		cSecondary = gameObject.GetComponent<ClientWeapon>();
		cSecondary.state.isMod = state.secondaryMod;
		cSecondary.state.Mods = state.secondaryState.Mods;
		cSecondary.Copy(LOD ? PrefabFactory.GenerateLodSecondaryWeaponWithoutCreating(state.secondaryIndex).GetComponent<BaseWeapon>() : PrefabFactory.GenerateWeaponWithoutCreating(state.secondaryIndex).GetComponent<BaseWeapon>());
		if (Utility.IsModableWeapon(state.secondaryIndex))
		{
			Dictionary<ModType, int> dictionary = ((!Main.IsGameLoaded) ? MasteringSuitsInfo.Instance.Suits[Main.UserInfo.suitNameIndex].CurrentWeaponsMods[state.secondaryIndex].Mods : Utility.StringToMods(state.secondaryState.Mods));
			if (dictionary != null)
			{
				foreach (KeyValuePair<ModType, int> item in dictionary)
				{
					if (item.Value == 0)
					{
						continue;
					}
					MasteringMod modById = ModsStorage.Instance().GetModById(item.Value);
					if (modById == null || modById.IsBasic || modById.IsCamo || modById.IsAmmo)
					{
						continue;
					}
					string modPrefabName = Utility.GetModPrefabName(modById);
					string modPrefabName2 = Utility.GetModPrefabName(modById, WeaponPrefabType.Lod);
					if (!LOD)
					{
						if (PrefabFactory.IsHolderExist(modPrefabName))
						{
							modById.Prefab = PrefabFactory.GenerateModWithoutCreating(modById);
						}
						else
						{
							Console.WriteLine("Secondary -- Mod Holder not exist: " + modPrefabName, Color.red);
						}
					}
					else if (PrefabFactory.IsHolderExist(modPrefabName2))
					{
						modById.Prefab = PrefabFactory.GenerateLodModWithoutCreating(modById);
					}
				}
			}
		}
		cSecondary.Init(player, state.secondaryIndex);
		cSecondary.AfterInit(state.secondaryState.repair_info);
	}

	protected override void OnFire()
	{
		if (useBinocular || (CurrentWeapon != null && !(CurrentWeapon as ClientWeapon).Visible))
		{
			return;
		}
		FireAnimationHands();
		if (CurrentWeapon.pompovik)
		{
			CW.Port.Invokes.Invoke(this, "ShellAnimation", 0.5f);
			return;
		}
		if (!CurrentWeapon.isBolt)
		{
			ShellAnimation();
		}
		else if (!player.Ammo.IsAim)
		{
			CW.Port.Invokes.Invoke(this, "ShellAnimation", 1f);
		}
		if (CurrentWeapon.isBelt && CurrentWeapon.state.clips <= CurrentWeapon.hideAmmoCount && !LOD)
		{
			HidePatron(CurrentWeapon.state.clips);
		}
		if (CurrentWeapon.IsAbakan && CurrentWeapon.state.clips > 1 && (CurrentWeapon.AbakanFirstShot || CurrentWeapon.state.singleShot))
		{
			CW.Port.Invokes.Invoke(this, "ShellAnimation", 0.05f);
		}
	}

	private void HidePatron(int index)
	{
		Transform transform = Utility.FindHierarchy(CurrentWeapon.transform, "patron" + index).transform;
		if ((bool)transform)
		{
			transform.renderer.enabled = false;
		}
	}

	[Obfuscation(Exclude = true)]
	private void PatronsRendererToggle(bool enable = true, int startIndex = 0)
	{
		for (int i = startIndex; i <= CurrentWeapon.hideAmmoCount; i++)
		{
			Transform transform = Utility.FindHierarchy(CurrentWeapon.transform, "patron" + i).transform;
			if ((bool)transform)
			{
				transform.renderer.enabled = enable;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void PatronsRendererToggle()
	{
		for (int i = 0; i <= CurrentWeapon.hideAmmoCount; i++)
		{
			Transform transform = Utility.FindHierarchy(CurrentWeapon.transform, "patron" + i).transform;
			if ((bool)transform)
			{
				transform.renderer.enabled = true;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void ShellAnimation()
	{
		bool flag = (bool)CameraListener.Camera && (CameraListener.Camera.transform.position - player.Position).magnitude < 10f;
		if (LOD)
		{
			flag = (bool)CameraListener.Camera && (CameraListener.Camera.transform.position - player.transform.position).magnitude < 10f;
		}
		if (CurrentWeapon.shellName != string.Empty && flag)
		{
			GameObject gameObject = SingletoneForm<PoolManager>.Instance[CurrentWeapon.shellName].Spawn();
			if (player is ClientNetPlayer)
			{
				gameObject.transform.position = StartData.WeaponShaders.Replace.ModifyVec((CurrentWeapon as ClientWeapon).ShellHolder.position);
			}
			else
			{
				gameObject.transform.position = (CurrentWeapon as ClientWeapon).ShellHolder.position;
			}
			gameObject.rigidbody.velocity = (CurrentWeapon.transform.up * 0.5f + CurrentWeapon.transform.right * 0.4f) * (1.5f + CW.Port.Random.value * 1f);
			gameObject.transform.localRotation = CW.Port.Random.rotation;
			gameObject.transform.parent = Main.Trash;
			if (LOD)
			{
				ShellManager component = gameObject.GetComponent<ShellManager>();
				component.Change();
				CW.Port.Invokes.CancelInvoke(component, "Change");
			}
		}
	}

	private void FireAnimationHands()
	{
		if (LOD)
		{
			return;
		}
		if (state.isAim)
		{
			if (CurrentWeapon.Optic || CurrentWeapon.Kolimator)
			{
				if (CurrentWeapon.duplet)
				{
					player.Animations.PlayAimOpticExtraFire();
				}
				else if (!Utility.IsModableWeapon((int)CurrentWeapon.type))
				{
					player.Animations.PlayAimOpticFire();
				}
				else
				{
					player.Animations.PlayFire();
				}
			}
			else if (CurrentWeapon.duplet)
			{
				player.Animations.PlayAimExtraFire();
			}
			else if (Utility.IsModableWeapon((int)CurrentWeapon.type))
			{
				player.Animations.PlayFire();
			}
			else
			{
				player.Animations.PlayAimFire();
			}
		}
		else if (CurrentWeapon.duplet)
		{
			player.Animations.PlayExtraFire();
		}
		else if (CurrentWeapon.isBolt && CurrentWeapon.IsModable)
		{
			player.Animations.PlayFire((CurrentWeapon as ClientWeapon).AnimationPlayBolt);
		}
		else
		{
			player.Animations.PlayFire();
		}
	}

	protected override void OnFireReload()
	{
		if (LOD)
		{
			return;
		}
		if (state.isAim)
		{
			if (CurrentWeapon.Optic || CurrentWeapon.Kolimator || CurrentWeapon.isBolt)
			{
				if (CurrentWeapon.isBolt)
				{
					if (Utility.IsModableWeapon((int)CurrentWeapon.type))
					{
						player.Animations.PlayBoltDistort();
					}
					else
					{
						player.Animations.PlayAimOpticBolt();
					}
					CW.Port.Invokes.Invoke(this, "ShellAnimation", 0.7f);
				}
				else if (CurrentWeapon.duplet)
				{
					player.Animations.PlayAimOpticExtraFire();
				}
				else if (Utility.IsModableWeapon((int)CurrentWeapon.type))
				{
					player.Animations.PlayFire();
				}
				else
				{
					player.Animations.PlayAimOpticFire();
				}
			}
			else if (CurrentWeapon.duplet)
			{
				player.Animations.PlayAimExtraFire();
			}
			else if (Utility.IsModableWeapon((int)CurrentWeapon.type))
			{
				player.Animations.PlayFire();
			}
			else
			{
				player.Animations.PlayAimFire();
			}
		}
		else if (CurrentWeapon.isBolt)
		{
			if (CurrentWeapon.IsModable)
			{
				player.Animations.PlayBoltDistort();
			}
			else
			{
				player.Animations.PlayFireSince(BoltDistortStartTime);
			}
		}
		else if (CurrentWeapon.duplet)
		{
			player.Animations.PlayExtraFire();
		}
		else
		{
			player.Animations.PlayFire();
		}
	}

	protected override void OnFirePlayReloadEnd()
	{
		if (!LOD)
		{
			float time = ((!CurrentWeapon.UseShotGunReload) ? 1f : 2.1f);
			player.Animations.PlayReloadEnd(time);
		}
	}

	public override void UpdateFireInterface()
	{
		if (NotLOD)
		{
			EventFactory.Call("Fire");
		}
	}

	protected override void OnPlayReload()
	{
		if (CurrentWeapon.isBelt && NotLOD)
		{
			CW.Port.Invokes.Invoke(this, "PatronsRendererToggle", CurrentWeapon.enableBeltTime - 10f / CurrentWeapon.reloadSpeed);
		}
		if (NotLOD)
		{
			player.Animations.PlayReload(CurrentWeapon.ReloadTime);
		}
	}

	protected override void OnPlayPompovikReload()
	{
		if (!LOD)
		{
			float time = ((!CurrentWeapon.UseShotGunReload) ? 1f : (CurrentWeapon as ClientWeapon).AniReloadStartTime);
			player.Animations.PlayReloadStart(time);
		}
	}

	protected override void UpdateAllInterface()
	{
		if (!LOD)
		{
			EventFactory.Call("Fire");
			EventFactory.Call("Hp");
		}
	}

	protected override void OnPlayReloadEnd()
	{
		if (!LOD)
		{
			float time = ((!CurrentWeapon.UseShotGunReload) ? 1f : 2f);
			player.Animations.PlayReloadEnd(time);
		}
	}

	protected override void OnPlayInsertClip()
	{
		if (!LOD)
		{
			player.Animations.PlayReloadLoop(CurrentWeapon.ReloadTime / 4f);
		}
	}

	protected override void OnPlayAfterReload()
	{
		if (!LOD)
		{
			EventFactory.Call("Fire");
			player.Animations.PlayIdleFrame();
		}
	}

	protected override void OnPlayPompovikReloadEnd()
	{
		if (!LOD)
		{
			float time = ((!CurrentWeapon.UseShotGunReload) ? 1f : 2.1f);
			player.Animations.PlayReloadEnd(time);
		}
	}

	protected override void OnPlayPompovikInsertClip()
	{
		if (NotLOD)
		{
			player.Animations.PlayReloadLoop(CurrentWeapon.ReloadTime / 4f);
		}
	}

	[Obfuscation(Exclude = true)]
	protected void DelayedAfterGranadeActions()
	{
		state.isAim = false;
		_isStartAim = false;
	}

	[Obfuscation(Exclude = true)]
	public override void Grenade()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular && !G.IsInvoking("AfterAimIdle") && state.grenadeCount != 0)
		{
			state.grenadeCount--;
			Cancel();
			G.Invoke("AfterGrenade", 0.85f);
			OnGrenade();
			grenadeTime = (CW.Port.GameTime.realtimeSinceStartup);
			G.Invoke("DelayedAfterGranadeActions", 0.1f);
		}
	}

	protected override void OnGrenade()
	{
		base.OnGrenade();
		if (LOD)
		{
			return;
		}
		if (weaponEquiped)
		{
			CurrentWeapon.PlayIdle();
		}
		Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[8], forcePlay: false, 10f, 150f);
		Hide();
		G.Invoke("GrenadeLaunch", 0f);
		player.Animations.Grenade();
		(player as ClientNetPlayer).CameraAnimations.Play(AnimationType.grenade_throw);
		if (player.playerInfo.hasSonar && (bool)marker)
		{
			marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
		}
		else if (player.playerInfo.hasMortar && (bool)marker)
		{
			marker.gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
		}
		if (Main.IsTeamGame && CVars.g_radio)
		{
			System.Random random = new System.Random();
			if (random.Next(2) == 0)
			{
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_grenade);
				Peer.ClientGame.LocalPlayer.Chat(Language.GrenadeThrowMessage1, ChatInfo.radio_message_at_hit);
			}
			else
			{
				Peer.ClientGame.LocalPlayer.Radio(RadioEnum.bear_grenade2);
				Peer.ClientGame.LocalPlayer.Chat(Language.GrenadeThrowMessage1, ChatInfo.radio_message_at_hit);
			}
		}
	}

	protected override void OnMortarStrike()
	{
		if (NotLOD)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[7], forcePlay: false, 10f, 150f);
			if (player.playerInfo.hasMortar)
			{
				EventFactory.Call("ArmstreakUsed", ArmstreakEnum.mortar);
			}
			player.Animations.ThrowSupport();
			DestroyMarker();
		}
		base.OnMortarStrike();
	}

	protected override void OnSupportFire()
	{
		if (NotLOD)
		{
			Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.changeClips[7], forcePlay: false, 10f, 150f);
			if (player.playerInfo.hasSonar)
			{
				EventFactory.Call("ArmstreakUsed", ArmstreakEnum.sonar);
			}
			player.Animations.ThrowSupport();
			DestroyMarker();
		}
		base.OnSupportFire();
	}

	protected override void OnPlayIdleAim()
	{
		if (LOD)
		{
			return;
		}
		Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.AimSound[0], forcePlay: false, 10f, 150f);
		if (CurrentWeapon.IsModable)
		{
			return;
		}
		if (CurrentWeapon.Kolimator || CurrentWeapon.Optic)
		{
			player.Animations.PlayIdleAimOptic(CurrentWeapon.IdleAimTime);
		}
		else
		{
			player.Animations.PlayIdleAim(CurrentWeapon.IdleAimTime);
		}
		if (!CurrentWeapon.isBelt)
		{
			return;
		}
		foreach (AnimationState componentInChild in CurrentWeapon.GetComponentInChildren<Animation>())
		{
			if (componentInChild.name == "idle_to_aim")
			{
				CurrentWeapon.GetComponentInChildren<Animation>().Play("idle_to_aim");
			}
		}
	}

	protected override void OnPlayAimIdle()
	{
		if (LOD)
		{
			return;
		}
		Audio.Play((player as ClientNetPlayer).MainCamera.GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.AimSound[1], forcePlay: false, 10f, 150f);
		if (CurrentWeapon.IsModable)
		{
			return;
		}
		if (CurrentWeapon.Kolimator || CurrentWeapon.Optic)
		{
			player.Animations.PlayAimIdleOptic(CurrentWeapon.AimIdleTime);
		}
		else
		{
			player.Animations.PlayAimIdle(CurrentWeapon.AimIdleTime);
		}
		if (!CurrentWeapon.isBelt)
		{
			return;
		}
		foreach (AnimationState componentInChild in CurrentWeapon.GetComponentInChildren<Animation>())
		{
			if (componentInChild.name == "aim_to_idle")
			{
				CurrentWeapon.GetComponentInChildren<Animation>().Play("aim_to_idle");
			}
		}
	}
}
