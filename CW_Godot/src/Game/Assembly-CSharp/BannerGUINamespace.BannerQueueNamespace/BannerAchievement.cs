using CW.Port;
using CW.UI;

namespace BannerGUINamespace.BannerQueueNamespace;

internal class BannerAchievement : BannerQueueItem
{
	private float scale = 1f;

	public Vector2 redPos = Vector2.zero;

	public BannerInfo current = new BannerInfo();

	public BannerAchievement()
	{
		clip = BannerGUI.I.achiv_clip;
	}

	public override void Init(float speed)
	{
		screenableBanner = Main.UserInfo.settings.graphics.AchievementTakeScreen;
		base.Init(speed);
		base.speed = speed;
		initTimer = BannerGUI.I.red_banner_POSYKeys[BannerGUI.I.red_banner_POSYKeys.Length - 1].time;
		GNAME.InitTimer(initTimer / base.speed);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
		ui.BeginGroup(new Rect(0f, -15f, CW.Port.Display.width, CW.Port.Display.height));
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.red_banner_Alpha.Evaluate(GNAME.Get() * speed));
		redPos = new Vector2(CW.Port.Display.width / 2 - BannerGUI.I.red_banner.width / 2, BannerGUI.I.red_banner_POSY.Evaluate(GNAME.Get() * speed) * (float)BannerGUI.I.red_banner.height - (float)BannerGUI.I.red_banner.height);
		ui.Picture(redPos, BannerGUI.I.yellow_banner);
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.killstreaks_Alpha.Evaluate(GNAME.Get() * speed));
		scale = BannerGUI.I.killstreaks_Scale.Evaluate(GNAME.Get() * speed);
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, BannerGUI.I.red_banner.height / 2), CarrierGUI.I.achievementsUnocked[current.achievement.index], new Vector2(scale, scale));
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, BannerGUI.I.red_banner.height / 2 - 85), BannerGUI.I.achiv_complited, new Vector2(1f, 1f));
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.achiv_glow_Alpha.Evaluate(GNAME.Get() * speed));
		scale = BannerGUI.I.yellow_glow_Scale.Evaluate(GNAME.Get() * speed);
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, BannerGUI.I.red_banner.height / 2 + 15), BannerGUI.I.yellow_glow, new Vector2(scale, scale));
		ui.BeginGroup(new Rect(CW.Port.Display.width / 2 - BannerGUI.I.yellow_glow.width / 2, 0f, BannerGUI.I.yellow_glow.width, BannerGUI.I.yellow_glow.height * 2));
		ui.TextLabel(new Rect(-128f, 78f, BannerGUI.I.yellow_glow.width, BannerGUI.I.yellow_glow.height), "+" + Main.UserInfo.achievementsInfos[current.achievement.index].prize, 19, "#FFFFFF_Micra", TextAnchor.MiddleRight);
		ui.PictureCentered(new Vector2(190f, 125f), BannerGUI.I.achiv_whitecr, Vector2.one);
		ui.EndGroup();
		ui.EndGroup();
	}
}
