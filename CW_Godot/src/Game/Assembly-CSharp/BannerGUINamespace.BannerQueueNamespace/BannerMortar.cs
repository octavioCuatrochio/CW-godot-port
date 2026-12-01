using CW.Port;
using CW.UI;

namespace BannerGUINamespace.BannerQueueNamespace;

internal class BannerMortar : BannerQueueItem
{
	public string button = string.Empty;

	public float buttonWidth;

	public ArmstrData currentArmstr = new ArmstrData();

	private Rect TextRect = default;

	public override void Init(float speed)
	{
		inited = true;
		base.speed = speed;
		if (currentArmstr.ready != null && !Peer.HardcoreMode)
		{
			Audio.Play(currentArmstr.ready);
		}
		initTimer = BannerGUI.I.armstrBig_AlphaKeys[BannerGUI.I.armstrBig_AlphaKeys.Length - 1].time;
		GNAME.InitTimer(initTimer / base.speed);
	}

	public override void Draw(CW.UI.UiDraw ui)
	{
		base.Draw(ui);
		if (buttonWidth == 0f)
		{
			buttonWidth = ui.CalcWidth(Language.Push + button + Language.CallForSupport, MainGUI.Instance.fontDNC57, 16);
		}
		ui.color = new Color(1f, 1f, 1f, BannerGUI.I.armstrBig_Alpha.Evaluate(GNAME.Get() * speed));
		ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, currentArmstr.tex_big.height / 2), currentArmstr.tex_big, Vector2.one);
		TextRect.Set((float)(CW.Port.Display.width / 2) - buttonWidth / 2f, CW.Port.Display.height - 100, buttonWidth, 20f);
		ui.CompositeText(ref TextRect, Language.Push, 16, "#FFFFFF", TextAnchor.UpperCenter, BannerGUI.I.armstrBig_Alpha.Evaluate(GNAME.Get() * speed));
		ui.CompositeText(ref TextRect, button, 16, "#62aeea", TextAnchor.UpperCenter, BannerGUI.I.armstrBig_Alpha.Evaluate(GNAME.Get() * speed));
		ui.CompositeText(ref TextRect, Language.CallForSupport, 16, "#FFFFFF", TextAnchor.UpperCenter, BannerGUI.I.armstrBig_Alpha.Evaluate(GNAME.Get() * speed));
	}
}
