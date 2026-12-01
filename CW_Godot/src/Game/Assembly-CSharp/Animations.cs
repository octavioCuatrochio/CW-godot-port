using System;
using System.Collections;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Foundation/Animations")]
internal class Animations : PoolableBehaviour
{
	public GameObject Arms;

	private Animation general2d;

	private string prename = string.Empty;

	private CircleRandom fireRand = new CircleRandom();

	private CircleRandom fireAimRand = new CircleRandom();

	private AnimationState _stateRef;

	public Animation handsAnimation => general2d;

	public override void OnPoolDespawn()
	{
		Arms = null;
		general2d = null;
		prename = string.Empty;
		fireRand = new CircleRandom();
		fireAimRand = new CircleRandom();
		base.OnPoolDespawn();
	}

	public void Init()
	{
		general2d = transform.FindChild("proxy/hands").GetComponent<Animation>();
		general2d.Stop();
		Arms = transform.FindChild("proxy/hands/Arms").gameObject;
	}

	public void SetWeapon(int maxFire, int maxAimFire)
	{
		fireRand.InitNew(maxFire - 1);
		fireAimRand.InitNew(maxAimFire - 1);
	}

	public void Knife(float time)
	{
		general2d["knife"].speed = general2d["knife"].length / time;
		general2d.Play("knife");
	}

	public void Grenade()
	{
		general2d.Play("grenade");
	}

	public void CrossFade(string s, float fade = 0.05f)
	{
		general2d.CrossFade(prename + s, fade);
	}

	public AnimationState Get(string s)
	{
		return general2d[prename + s];
	}

	public void SetPreName(string n)
	{
		prename = n + "_";
	}

	public void PlayFire(Action<float> boltDistort = null)
	{
		general2d.Stop();
		string text = prename + "fire" + fireRand.GetI();
		general2d.Play(text);
		if (boltDistort != null)
		{
			CW.Port.Routine.Start(this, DelayedBoltDistort(general2d[text].length, boltDistort));
		}
	}

	private async CW.Port.Routine DelayedBoltDistort(float time, Action<float> boltDistort)
	{
		await CW.Port.Wait.Seconds(time);
		if (!general2d.IsPlaying("knife"))
		{
			general2d.Stop();
			general2d.Play(prename + "bolt");
			boltDistort(0f);
		}
	}

	public void PlayBoltDistort()
	{
		general2d.Stop();
		general2d.Play(prename + "bolt");
	}

	public void PlayFireSince(float normalizeTime)
	{
		general2d.Stop();
		int i = fireRand.GetI();
		general2d[prename + "fire" + i].normalizedTime = normalizeTime;
		general2d.Play(prename + "fire" + i);
	}

	public void PlayExtraFire()
	{
		general2d.Stop();
		general2d.Play(prename + "fire" + fireRand.GetI() + "_extra");
	}

	public void PlayAimFire()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_fire" + fireAimRand.GetNonStatic());
	}

	public void PlayAimOpticFire()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_fire" + fireAimRand.GetNonStatic() + "_optic");
	}

	public void PlayAimExtraFire()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_fire" + fireAimRand.GetNonStatic() + "_extra");
	}

	public void PlayAimOpticExtraFire()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_fire" + fireAimRand.GetNonStatic() + "_optic_extra");
	}

	public void PlayAimOpticExtraReload()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_fire" + fireAimRand.GetNonStatic() + "_optic_extra");
	}

	public void PlayAimBolt()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_bolt");
	}

	public void PlayAimOpticBolt()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_bolt_optic");
	}

	public void PlayAimOpticExtraBolt()
	{
		general2d.Stop();
		general2d.Play(prename + "aim_bolt_optic_extra");
	}

	public void PlayReload(float time)
	{
		if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.DoubleMagazine)
		{
			string text = ((!Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.FirstReload) ? "reload" : "reload2");
			general2d[prename + text].speed = general2d[prename + text].length / time;
			CrossFade(text);
		}
		else
		{
			general2d[prename + "reload"].speed = general2d[prename + "reload"].length / time;
			CrossFade("reload");
		}
	}

	public float ReloadLenght()
	{
		if (Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.DoubleMagazine)
		{
			string text = ((!Peer.ClientGame.LocalPlayer.Ammo.CurrentWeapon.FirstReload) ? "reload" : "reload2");
			return (!(general2d[prename + text] == null)) ? general2d[prename + text].length : 1f;
		}
		return (!(general2d[prename + "reload"] == null)) ? general2d[prename + "reload"].length : 1f;
	}

	public void PlayReloadStart(float time)
	{
		general2d.Stop();
		general2d[prename + "reload_start"].speed = general2d[prename + "reload_start"].length / time;
		CrossFade("reload_start");
	}

	public void PlayReloadLoop(float time)
	{
		general2d.Stop();
		general2d[prename + "reload_loop"].speed = general2d[prename + "reload_loop"].length / time;
		CrossFade("reload_loop");
	}

	public void PlayReloadEnd(float time)
	{
		general2d.Stop();
		general2d[prename + "reload_end"].speed = general2d[prename + "reload_end"].length / time;
		CrossFade("reload_end");
	}

	public float ReloadStartLenght()
	{
		if (general2d[prename + "reload_start"] == null)
		{
			return 1f;
		}
		return general2d[prename + "reload_start"].length;
	}

	public float ReloadLoopLenght()
	{
		if (general2d[prename + "reload_loop"] == null)
		{
			return 1f;
		}
		return general2d[prename + "reload_loop"].length;
	}

	public float ReloadEndLenght()
	{
		if (general2d[prename + "reload_end"] == null)
		{
			return 1f;
		}
		return general2d[prename + "reload_end"].length;
	}

	public void PlayIdleFrame()
	{
		general2d.Stop();
		try
		{
			general2d.Play(prename + "idle");
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public void PlayIdleOut(float time)
	{
		general2d[prename + "idle_to_out"].speed = general2d[prename + "idle_to_out"].length / time;
		CrossFade("idle_to_out");
	}

	public void PlayOutIdle(float time)
	{
		general2d[prename + "out_to_idle"].speed = general2d[prename + "out_to_idle"].length / time;
		CrossFade("out_to_idle");
	}

	public void PlayIdleAim(float time)
	{
		general2d[prename + "idle_to_aim"].speed = general2d[prename + "idle_to_aim"].length / time;
		general2d.Play(prename + "idle_to_aim");
	}

	public void PlayAimIdle(float time)
	{
		general2d[prename + "aim_to_idle"].speed = general2d[prename + "aim_to_idle"].length / time;
		general2d.Play(prename + "aim_to_idle");
	}

	public void PlayAimFrame()
	{
		general2d.Stop();
		try
		{
			general2d.Play(prename + "aim_idle");
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public void PlayIdleAimOptic(float time)
	{
		if (general2d[prename + "idle_to_aim_optic"] == null)
		{
			PlayIdleAim(time);
			return;
		}
		general2d[prename + "idle_to_aim_optic"].speed = general2d[prename + "idle_to_aim_optic"].length / time;
		general2d.Play(prename + "idle_to_aim_optic");
	}

	public void PlayAimIdleOptic(float time)
	{
		if (general2d[prename + "aim_to_idle_optic"] == null)
		{
			PlayAimIdle(time);
			return;
		}
		general2d[prename + "aim_to_idle_optic"].speed = general2d[prename + "aim_to_idle_optic"].length / time;
		general2d.Play(prename + "aim_to_idle_optic");
	}

	public void PlayAimOpticFrame()
	{
		general2d.Stop();
		try
		{
			general2d.Play(prename + "aim_idle_optic");
		}
		catch (Exception e)
		{
			Console.exception(e);
		}
	}

	public void SupportOutIdle(float time)
	{
		general2d["marker_out_to_idle"].speed = general2d["marker_out_to_idle"].length / time;
		general2d.Play("marker_out_to_idle");
	}

	public void SupportIdleOut(float time)
	{
		general2d["marker_idle_to_out"].speed = general2d["marker_idle_to_out"].length / time;
		general2d.Play("marker_idle_to_out");
	}

	public void ChargeSupport()
	{
		general2d.Play("marker_prior_fire1");
	}

	public void ThrowSupport()
	{
		general2d.Play("marker_fire1");
	}

	private void Update()
	{
	}

	private string GetTextDesc(AnimationState st)
	{
		return $"{st.name}: {st.wrapMode} {st.time:0.00} / {st.length:0.00} {st.speed}";
	}
}
