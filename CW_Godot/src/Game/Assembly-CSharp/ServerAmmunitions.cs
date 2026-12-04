using System;
using System.Collections.Generic;
using System.Reflection;
using LeagueSystem;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/ServerAmmunitions")]
internal class ServerAmmunitions : BaseAmmunitions
{
	private float[] attackAngles = new float[3] { 0f, -25f, 25f };

	private float _fireLock;

	public Vector3 offset = new Vector3(0.04f, 0f, 0f);   // REWRITE 4.1b-2: Unity local (-0.04, 0, 0) in Godot space (added at runtime, never deserialized)

	private ServerNetPlayer serverPlayer => player as ServerNetPlayer;

	public override void OnPoolDespawn()
	{
		attackAngles = new float[3] { 0f, -25f, 25f };
		base.OnPoolDespawn();
	}

	protected override void TakeWeapon()
	{
		base.TakeWeapon();
		if ((bool)cSecondary)
		{
			cSecondary.transform.parent = transform;
		}
		if ((bool)cPrimary)
		{
			cPrimary.transform.parent = transform;
		}
	}

	protected override void SingleAttack(WeaponNature nature, BaseWeapon weapon = null)
	{
		base.SingleAttack(nature, weapon);
		CW.Bots.BotManager.OnShot(serverPlayer, nature, weaponEquiped ? CurrentWeapon : null);
		List<eRaycastHit> list = new List<eRaycastHit>();
		Ray ray = default;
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
		ray.origin = serverPlayer.Controller.rootCamera.position;
		if (state.isAim && CurrentWeapon.IsModable)
		{
			Vector3 position = new Vector3(serverPlayer.Controller.rootCamera.localPosition.x - MoveDelta.x + offset.x, serverPlayer.Controller.rootCamera.localPosition.y - MoveDelta.y + offset.y, serverPlayer.Controller.rootCamera.localPosition.z - MoveDelta.z + offset.z);
			ray.origin = serverPlayer.Controller.rootCamera.TransformPoint(position);
		}
		ray.direction = Quaternion.Euler(serverPlayer.Euler.x + 90f, serverPlayer.Euler.y, serverPlayer.Euler.z) * vector.normalized;
		serverPlayer.Stats.totalAmmo++;
		float num2 = 200f;
		int num3 = 1;
		if (nature == WeaponNature.knife)
		{
			num2 = 1.5f;
			num3 = 3;
		}
		for (int i = 0; i < num3; i++)
		{
			if (i != 0)
			{
				ray.direction = Quaternion.Euler(serverPlayer.Euler.x + 90f, serverPlayer.Euler.y + attackAngles[i], serverPlayer.Euler.z) * vector.normalized;
			}
			Peer.ServerGame.RaycastAll(ray, serverPlayer.playerInfo.packetLatency, list);
		}
		RaycastHit[] array = Physics.RaycastAll(ray, num2, PhysicsUtility.level_layers);
		for (int j = 0; j < array.Length; j++)
		{
			list.Add(new eRaycastHit(array[j]));
		}
		if (nature == WeaponNature.knife)
		{
			for (int k = 0; k < list.Count; k++)
			{
				if (list[k].distance >= num2)
				{
					list.RemoveAt(k);
					k = -1;
				}
			}
		}
		if (list.Count == 0)
		{
			return;
		}
		list.Sort(new eRaycastSorter());
		float num4 = 0f;
		if (nature == WeaponNature.knife)
		{
			num4 = 1000f;
		}
		else
		{
			num4 = CurrentWeapon.damage + ApAmmo;
			if (CurrentWeapon.weaponNature == WeaponNature.shotgun && !CurrentWeapon.Slug)
			{
				num4 = CurrentWeapon.damage / (float)CurrentWeapon.caseshot + ApAmmo;
			}
			else if (CurrentWeapon.weaponNature == WeaponNature.shotgun && CurrentWeapon.Slug)
			{
				num4 = CurrentWeapon.damage + ApAmmo;
			}
		}
		float num5 = num4;
		serverPlayer.Stats.StartStreak();
		for (int l = 0; l < list.Count; l++)
		{
			eRaycastHit eRaycastHit2 = list[l];
			if (l == 0 && CVars.a_grenade && serverPlayer.UserInfo.Permission >= EPermission.Admin)
			{
				Peer.ServerGame.Explosion(list[0].point);
				Peer.ServerGame.GrenadeExplosion(serverPlayer, list[0].point);
			}
			float num6 = 0f;
			float num7 = num4;
			num6 = CurrentWeapon.getDistanceReducer(eRaycastHit2.distance);
			num4 *= num6;
			if (CVars.g_damageDebug)
			{
				MonoBehaviour.print("Damage before distance check: " + num7 + " Damage after: " + num4 + " Distance: " + eRaycastHit2.distance + " Reducer: " + num6);
			}
			if (eRaycastHit2.MaterialName.Contains("blood"))
			{
				DamageX component = eRaycastHit2.transform.GetComponent<DamageX>();
				if (!component)
				{
					continue;
				}
				ServerNetPlayer serverNetPlayer = (ServerNetPlayer)component.player;
				if (!serverNetPlayer || serverPlayer == serverNetPlayer)
				{
					continue;
				}
				bool flag = false;
				if (serverNetPlayer.IsTeam(player.IsBear) && !CVars.g_friendlyfire && Main.IsTeamGame && !Peer.HardcoreMode)
				{
					flag = true;
				}
				if (serverNetPlayer.IsTeam(player.IsBear) && Peer.HardcoreMode && (ServerLeagueSystem.Enabled || Globals.I.DisableHardcoreFriendlyFire))
				{
					flag = true;
				}
				float num8 = 0f;
				if (!flag)
				{
					float num9 = 0f;
					float num10 = 0f;
					float num11 = num4;
					if (component.Armor && serverNetPlayer.Armor > 0f)
					{
						num9 = num4 * CurrentWeapon.PierceReducer;
						num8 = num9 / 2f;
						if (num8 > serverNetPlayer.Armor)
						{
							num10 = num8 - serverNetPlayer.Armor;
							num8 = serverNetPlayer.Armor;
						}
						if (component.X < 10f)
						{
							num4 = num4 - num9 + num10;
						}
						if (CVars.g_damageDebug)
						{
							MonoBehaviour.print("Base damage: " + num11 + " Body damage: " + num4 + " Armor damage: " + num8 + " Absorbed damage: " + num9 + " extra damage: " + num10 + " ARMOR:" + (serverNetPlayer.Armor - num8) + " HEALTH:" + (serverNetPlayer.Health - num4));
						}
					}
				}
				if (component.X != 10f)
				{
					num4 *= component.X;
				}
				if (!flag && component.X >= 10f && component.Armor)
				{
					component.Armor = false;
					if (num4 < 60f)
					{
						num4 = 0f;
					}
				}
				float num12 = num4;
				if (serverNetPlayer.IsBear && serverPlayer.UserInfo.skillUnlocked(Skills.car_bear))
				{
					if (CVars.g_damageDebug)
					{
						MonoBehaviour.print("Bear bonus- damage:" + num4 + " damage after: " + num4 * 1.1f);
					}
					num4 *= 1.1f;
				}
				if (!serverNetPlayer.IsBear && serverPlayer.UserInfo.skillUnlocked(Skills.car_usec))
				{
					if (CVars.g_damageDebug)
					{
						MonoBehaviour.print("Bear bonus- damage:" + num4 + " damage after: " + num4 * 1.1f);
					}
					num4 *= 1.1f;
				}
				if (flag)
				{
					num4 = 0f;
				}
				if (component.X == 10f)
				{
					num4 *= component.X;
				}
				if (Peer.HardcoreMode && !serverNetPlayer.Immortal)
				{
					if ((component.X == 0.6f || component.X == 0.8f) && num4 > 60f)
					{
						serverNetPlayer.playerInfo.buffs |= Buffs.brokenLeg;
					}
					if ((component.X == 0.5f || component.X == 0.7f) && num4 > 50f)
					{
						serverNetPlayer.playerInfo.buffs |= Buffs.brokenHand;
					}
				}
				serverPlayer.Stats.totalDamage += (int)Mathf.Min(num4, serverNetPlayer.playerInfo.Health);
				serverPlayer.Stats.totalHits++;
				if (serverNetPlayer.PlayerHit(num4, num8, serverPlayer, CurrentWeapon))
				{
					bool flag2 = false;
					bool flag3 = false;
					int num13 = (int)CurrentWeapon.type;
					if (nature == WeaponNature.knife)
					{
						num13 = 124;
					}
					if (component.X == 10f)
					{
						flag2 = true;
						num4 *= component.X;
					}
					float magnitude = (ray.origin - eRaycastHit2.transform.position).magnitude;
					if (magnitude > 15f && flag2)
					{
						flag3 = true;
					}
					float num14 = num4;
					if (!CVars.f_bigrigs && flag2)
					{
						num14 /= component.X;
					}
					if (CurrentWeapon.weaponNature == WeaponNature.shotgun)
					{
						num14 = CurrentWeapon.damage;
					}
					AchievementTarget achievementTarget = AchievementTarget.any;
					if (serverNetPlayer.playerInfo.Health < 10f)
					{
						achievementTarget |= AchievementTarget.almostDead;
					}
					if (serverNetPlayer == Peer.ServerGame.Top1InMatch())
					{
						achievementTarget |= AchievementTarget.firstInMatch;
					}
					AchievementKillType killType = AchievementKillType.kill;
					if (flag2)
					{
						killType = AchievementKillType.headshot;
					}
					if (flag3)
					{
						killType = AchievementKillType.longshot;
					}
					bool atDeath = serverPlayer.playerInfo.Health < 10f;
					bool lastClip = CurrentWeapon.state.clips == 0;
					bool farmDetected = false;
					if (Main.GameModeInfo.farmCountermeasuresDepth > 0)
					{
						if (serverPlayer.victimList.Count > 5)
						{
							serverPlayer.victimList.Clear();
						}
						if (serverPlayer.victimList.Contains(serverNetPlayer.playerInfo.playerID))
						{
							farmDetected = true;
						}
						if (!serverPlayer.victimList.Contains(serverNetPlayer.playerInfo.playerID))
						{
							serverPlayer.victimList.Enqueue(serverNetPlayer.playerInfo.playerID);
						}
						if (serverPlayer.victimList.Count > Main.GameModeInfo.farmCountermeasuresDepth)
						{
							serverPlayer.victimList.Dequeue();
						}
					}
					serverPlayer.Stats.SafeKill(serverPlayer, flag2, flag3, serverNetPlayer, nature, weapon);
					if (!serverNetPlayer.IsTeam(serverPlayer) && (ServerVars.canFarmTasksCached || serverPlayer.UserInfo.currentLevel < 10))
					{
						if (nature != WeaponNature.knife)
						{
							WtasksEngine.Kill(serverPlayer, achievementTarget, killType, serverPlayer.Stats.NowEndStreak(), atDeath, lastClip, CurrentWeapon.weaponSpecific, farmDetected);
						}
						AchievementsEngine.Kill(serverPlayer, serverNetPlayer, achievementTarget, killType, serverPlayer.Stats.NowEndStreak(), nature, atDeath, lastClip, farmDetected);
						ContractsEngine.Kill(serverPlayer, serverNetPlayer, achievementTarget, killType, serverPlayer.Stats.NowEndStreak(), nature, (Maps)Main.HostInfo.MapIndex, Main.GameMode, farmDetected);
					}
					if (nature == WeaponNature.knife)
					{
						serverNetPlayer.Kill(serverPlayer, num13, flag2, serverNetPlayer.ID, eRaycastHit2.transform.name, ray.direction);
					}
					else
					{
						serverNetPlayer.Kill(serverPlayer, num13, flag2, serverNetPlayer.ID, eRaycastHit2.transform.name, ray.direction * num14 / 100f, serverPlayer.UserInfo.userStats.weaponKills[num13]);
					}
					if (nature != WeaponNature.knife)
					{
						serverPlayer.Stats.weaponKills[(int)CurrentWeapon.type]++;
					}
				}
				if (nature != WeaponNature.knife)
				{
					num4 = num12 * 0.5f;
					if (num4 <= 0f)
					{
						break;
					}
				}
				else
				{
					num4 = 0f;
				}
			}
			else
			{
				float num15 = 0f;
				if (nature != WeaponNature.knife)
				{
					num15 = CurrentWeapon.PierceProc;
				}
				else
				{
					num4 = 0f;
				}
				string text = eRaycastHit2.transform.tag;
				if (text.Contains("piercesLight"))
				{
					num4 = ((!(num15 >= 15f)) ? 0f : (num4 - 0.2f * num5));
				}
				if (text.Contains("piercesMedium"))
				{
					num4 = ((!(num15 >= 30f)) ? 0f : (num4 - 0.5f * num5));
				}
				if (text.Contains("piercesHeavy"))
				{
					num4 = ((!(num15 >= 60f)) ? 0f : (num4 - 0.7f * num5));
				}
				if (text.Contains("Untagged"))
				{
					num4 = 0f;
				}
				if (num4 <= 0f)
				{
					break;
				}
			}
		}
		serverPlayer.Stats.EndStreak(serverPlayer);
	}

	[Obfuscation(Exclude = true)]
	public override void Toggle()
	{
		if (BreakableGroup || state.supportReady || useBinocular)
		{
			return;
		}
		if (!weaponEquiped)
		{
			state.equiped = state.preSupportEquiped;
			if (state.equiped == WeaponEquipedState.none)
			{
				state.equiped = WeaponEquipedState.Secondary;
			}
			lastSupport = ArmstreakEnum.none;
			Cancel();
			OutIdle();
		}
		else
		{
			if ((state.equiped == WeaponEquipedState.Secondary && !cPrimary) || (state.equiped == WeaponEquipedState.Primary && !cSecondary))
			{
				return;
			}
			Cancel();
			if (state.isAim)
			{
				player.rightClick.Hide(0.5f, 0f);
				ChangeAimMode();
				G.Invoke("Toggle", CurrentWeapon.AimIdleTime * 1.05f);
				return;
			}
			IdleOut();
			G.Invoke("AfterToggleIdleOut", CurrentWeapon.IdleOut);
			if (weaponEquiped)
			{
				serverPlayer.AnimationsThird.PlayIdleOut(CurrentWeapon.OutIdle);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterToggleIdleOut()
	{
		OutIdle();
	}

	[Obfuscation(Exclude = true)]
	protected override void GrenadeLaunch()
	{
		Transform transform = base.transform.Find("proxy/head/camera/GrenadeHolder");
		ServerEntity component = SingletoneForm<PoolManager>.Instance["server_grenade"].Spawn().GetComponent<ServerEntity>();
		component.transform.parent = Peer.ServerGame.transform;
		Peer.ServerGame.GetComponent<PoolItem>().Childs.Add(component.GetComponent<PoolItem>());
		component.state.type = EntityType.grenade;
		component.Init(serverPlayer, transform.position, transform.forward, throwPowerMult);
		Peer.ServerGame.AddEntity(component);
	}

	public override void Knife()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular)
		{
			base.Knife();
			serverPlayer.AnimationsThird.PlayKnife(KnifeDelay);
		}
	}

	[Obfuscation(Exclude = true)]
	public override void Binoculars()
	{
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

	protected override void PrepareWeapon()
	{
		GameObject gameObject = SingletoneForm<PoolManager>.Instance["server_weapon"].Spawn();
		gameObject.transform.parent = transform;
		cSecondary = gameObject.GetComponent<ServerWeapon>();
		cSecondary.LOD = true;
		cSecondary.state.isMod = state.secondaryMod;
		cSecondary.state.Mods = state.secondaryState.Mods;
		cSecondary.Init(player, state.secondaryIndex);
		cSecondary.AfterInit(state.secondaryState.repair_info);
		if (state.primaryIndex != 127)
		{
			gameObject = SingletoneForm<PoolManager>.Instance["server_weapon"].Spawn();
			gameObject.transform.parent = transform;
			cPrimary = gameObject.GetComponent<ServerWeapon>();
			cPrimary.LOD = true;
			cPrimary.state.isMod = state.primaryMod;
			cPrimary.state.Mods = state.primaryState.Mods;
			cPrimary.Init(player, state.primaryIndex);
			cPrimary.AfterInit(state.primaryState.repair_info);
		}
	}

	protected override void OnFire()
	{
		if ((CW.Port.GameTime.realtimeSinceStartup) - attackerDelay > 0.3f)
		{
			attackerDelay = (CW.Port.GameTime.realtimeSinceStartup);
			Peer.ServerGame.AddAttacker(serverPlayer, CurrentWeapon.SS);
		}
	}

	protected override void OnPlayReload()
	{
		serverPlayer.AnimationsThird.PlayReload(CurrentWeapon.ReloadTime);
	}

	protected override void OnPlayPompovikReload()
	{
		serverPlayer.AnimationsThird.PlayReload(CurrentWeapon.ReloadTime);
	}

	[Obfuscation(Exclude = true)]
	public override void Grenade()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular && !G.IsInvoking("AfterAimIdle") && state.grenadeCount != 0)
		{
			state.grenadeCount--;
			state.isAim = false;
			_isStartAim = false;
			Cancel();
			G.Invoke("AfterGrenade", 0.85f);
			OnGrenade();
			grenadeTime = (CW.Port.GameTime.realtimeSinceStartup);
		}
	}

	protected override void OnGrenade()
	{
		serverPlayer.AnimationsThird.PlayGrenade(0.4f);
		G.Invoke("GrenadeLaunch", 0f);
	}

	protected override void OnMortarStrike()
	{
		ServerEntity component = SingletoneForm<PoolManager>.Instance["server_marker"].Spawn().GetComponent<ServerEntity>();
		component.transform.parent = Peer.ServerGame.transform;
		Peer.ServerGame.GetComponent<PoolItem>().Childs.Add(component.GetComponent<PoolItem>());
		component.state.playerID = player.ID;
		component.state.isBear = player.IsBear;
		component.state.type = EntityType.mortar;
		Transform transform = base.transform.Find("proxy/head/camera/GrenadeHolder");
		component.Init(serverPlayer, transform.position, transform.forward, ThrowPower);
		Peer.ServerGame.AddEntity(component);
		base.OnMortarStrike();
	}

	protected override void OnSupportFire()
	{
		ServerEntity component = SingletoneForm<PoolManager>.Instance["server_marker"].Spawn().GetComponent<ServerEntity>();
		component.transform.parent = Peer.ServerGame.transform;
		Peer.ServerGame.GetComponent<PoolItem>().Childs.Add(component.GetComponent<PoolItem>());
		component.state.playerID = player.ID;
		component.state.isBear = player.IsBear;
		component.state.type = EntityType.sonar;
		Transform transform = base.transform.Find("proxy/head/camera/GrenadeHolder");
		component.Init(serverPlayer, transform.position, transform.forward, ThrowPower);
		Peer.ServerGame.AddEntity(component);
		base.OnSupportFire();
	}
}
