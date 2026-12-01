using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/EntityAmmunitions")]
internal class EntityAmmunitions : ClientAmmunitions
{
	public bool locked;

	private float toggleTimer;

	public override void OnPoolDespawn()
	{
		locked = false;
		Transform transform = Utility.FindHierarchy(base.transform, "knife");
		if ((bool)transform)
		{
			transform.renderer.enabled = false;
		}
		base.OnPoolDespawn();
	}

	[Obfuscation(Exclude = true)]
	public override void Toggle()
	{
		if (!BreakableGroup && !useBinocular && !state.supportReady && !G.IsInvoking("Toggle") && !(toggleTimer > CW.Port.GameTime.time) && weaponEquiped && weaponEquiped && CurrentWeapon != null)
		{
			Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.ChangeWeaponSound, forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterToggleIdleOut()
	{
		OutIdle();
	}

	public override void Cancel()
	{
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

	public override void Knife()
	{
		if (!BreakableGroup && !useBinocular)
		{
			base.Knife();
			player.AnimationsThird.PlayKnife(0.9f);
		}
	}

	public override void Show()
	{
		if (!locked)
		{
			if ((bool)cPrimary)
			{
				cPrimary.audio.mute = false;
				(cPrimary as ClientWeapon).StopLoopSound();
			}
			if ((bool)cSecondary)
			{
				cSecondary.audio.mute = false;
				(cSecondary as ClientWeapon).StopLoopSound();
			}
			base.Show();
		}
	}

	protected override void OnPlayReload()
	{
		player.AnimationsThird.PlayReload(CurrentWeapon.ReloadTime);
		Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.ReloadSound[0], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
		G.Invoke("OnPlayReloadEnd", 1.5f);
	}

	protected override void OnPlayReloadEnd()
	{
		Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.ReloadSound[1], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
	}

	[Obfuscation(Exclude = true)]
	public override void Binoculars()
	{
		if (!BreakableGroup && CanUseBinocular && !state.supportReady && state.equiped != WeaponEquipedState.Marker && !(player == Peer.ClientGame.LocalPlayer))
		{
			useBinocular = !useBinocular;
		}
	}

	public override void CallLateUpdate()
	{
		base.CallLateUpdate();
	}

	protected override void OnPlayPompovikReload()
	{
		player.AnimationsThird.PlayReload(CurrentWeapon.ReloadTime);
		Audio.Play(GetComponent<PoolItem>(), SingletoneForm<SoundFactory>.Instance.ReloadSound[0], forcePlay: true, CVars.pl_minStepDistance, CVars.pl_maxStepDistance);
		G.Invoke("OnPlayReloadEnd", 1.5f);
	}

	[Obfuscation(Exclude = true)]
	public override void Grenade()
	{
		if (!BreakableGroup && !state.supportReady && !useBinocular && !G.IsInvoking("AfterAimIdle") && state.grenadeCount != 0)
		{
			state.grenadeCount--;
			OnGrenade();
		}
	}

	[Obfuscation(Exclude = true)]
	protected override void AfterSupport()
	{
		base.AfterSupport();
	}

	protected override void OnGrenade()
	{
		player.AnimationsThird.PlayGrenade(0.3f);
	}

	protected override void OnMortarStrike()
	{
		player.AnimationsThird.PlayGrenade(0.4f);
		base.OnMortarStrike();
	}

	protected override void OnSupportFire()
	{
		player.AnimationsThird.PlayGrenade(0.4f);
		base.OnSupportFire();
	}
}
