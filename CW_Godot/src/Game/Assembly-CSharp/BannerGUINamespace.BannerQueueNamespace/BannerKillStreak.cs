using CW.Port;
using CW.UI;

namespace BannerGUINamespace.BannerQueueNamespace;

internal class BannerKillStreak : BannerQueueItem
{
	private float scale = 1f;

	public Vector2 redPos = Vector2.zero;

	public BannerInfo current = new BannerInfo();

	public override void Init(float speed)
	{
		switch (current.streak.tempName)
		{
		case "quadkill":
			screenShotEvent = ScreenShotEvent.quadkill;
			screenableBanner = Main.UserInfo.settings.graphics.QuadKillTakeScreen;
			break;
		case "prokill":
			screenShotEvent = ScreenShotEvent.prokill;
			screenableBanner = Main.UserInfo.settings.graphics.ProKillTakeScreen;
			break;
		case "legendarykill":
			screenShotEvent = ScreenShotEvent.legendarykill;
			screenableBanner = Main.UserInfo.settings.graphics.ProKillTakeScreen;
			break;
		}
		inited = true;
		base.speed = speed;
		if (current.streak.clip != null)
		{
			Audio.Play(current.streak.clip);
		}
		initTimer = BannerGUI.I.red_banner_POSYKeys[BannerGUI.I.red_banner_POSYKeys.Length - 1].time;
		GNAME.InitTimer(initTimer / base.speed);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
		ui.BeginGroup(new Rect(0f, -15f, CW.Port.Display.width, CW.Port.Display.height));
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.red_banner_Alpha.Evaluate(GNAME.Get() * speed));
		redPos = new Vector2(CW.Port.Display.width / 2 - BannerGUI.I.red_banner.width / 2, BannerGUI.I.red_banner_POSY.Evaluate(GNAME.Get() * speed) * (float)BannerGUI.I.red_banner.height - (float)BannerGUI.I.red_banner.height);
		if (current.streak.type == KillStreakEnum.suicide)
		{
			ui.Picture(redPos, BannerGUI.I.gray_banner);
		}
		else
		{
			ui.Picture(redPos, BannerGUI.I.red_banner);
		}
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.red_glow_Alpha.Evaluate(GNAME.Get() * speed));
		scale = BannerGUI.I.red_glow_Scale.Evaluate(GNAME.Get());
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, BannerGUI.I.red_banner.height / 2 - 15), BannerGUI.I.red_glow, new Vector2(scale, scale));
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.killstreaks_Alpha.Evaluate(GNAME.Get() * speed));
		scale = BannerGUI.I.killstreaks_Scale.Evaluate(GNAME.Get() * speed);
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, BannerGUI.I.red_banner.height / 2 - 15), current.streak.texture, new Vector2(scale, scale));
		ui.EndGroup();
	}
}
