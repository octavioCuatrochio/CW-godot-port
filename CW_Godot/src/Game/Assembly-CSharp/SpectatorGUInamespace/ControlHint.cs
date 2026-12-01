using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class ControlHint : SpecHint
{
	public Alpha alpha = new Alpha();

	private Rect rect = default;

	private int bigBtnWidth = 64;

	private int smallBtnWidth = 34;

	private int smallBtnHeight = 33;

	public void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame.MatchState == MatchState.match_result || Peer.ClientGame.MatchState == MatchState.round_ended || Peer.ClientGame.MatchState == MatchState.round_pre_ended)
		{
			return;
		}
		if (Main.UserInfo.currentLevel != 0)
		{
			SpectactorGUI.I.ControlTutorShowed = true;
			return;
		}
		rect = new Rect(CW.Port.Display.width / 2 - 400, CW.Port.Display.height - 300, 800f, 300f);
		if (alpha.MaxVisible && ui.KeyOrMouseUp)
		{
			SpectactorGUI.I.ControlTutorShowed = true;
		}
		Color color = ui.GuiColor;
		ui.GuiColor = new Color(1f, 1f, 1f, (!(alpha.visibility < 0.75f)) ? 0.75f : alpha.visibility);
		ui.DrawTexture(new Rect(0f, CW.Port.Display.height - 250, CW.Port.Display.width, 250f), MainGUI.Instance.black);
		ui.GuiColor = color;
		if (!LoadingGUI.I.Visible)
		{
			alpha.Show(1f, 0f);
		}
		if (alpha.visibility > 0f)
		{
			ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility);
			ui.Label(new Rect(0f, CW.Port.Display.height - 250, CW.Port.Display.width, 30f), Language.TutorInGameControlHeader, SpectactorGUI.I.BlueLabelStyle);
			ui.Label(new Rect(0f, CW.Port.Display.height - 30, CW.Port.Display.width, 30f), Language.TutorInGameContinue, SpectactorGUI.I.GrayLabelStyle);
			ui.GuiBeginGroup(rect);
			SpectactorGUI.I.WhiteLabelStyle.alignment = TextAnchor.MiddleCenter;
			ui.DrawTexture(new Rect(600f, 90f, SpectactorGUI.I.MBLeft.width, SpectactorGUI.I.MBLeft.height), SpectactorGUI.I.MBLeft);
			ui.DrawTexture(new Rect(660f, 90f, SpectactorGUI.I.MBRight.width, SpectactorGUI.I.MBRight.height), SpectactorGUI.I.MBRight);
			ui.DrawTexture(new Rect(720f, 87f, SpectactorGUI.I.MBMiddle.width, SpectactorGUI.I.MBMiddle.height), SpectactorGUI.I.MBMiddle);
			ui.Label(new Rect(593f, 145f, 50f, 30f), Language.TutorInGameFire, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(653f, 145f, 50f, 30f), Language.TutorInGameAim, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(713f, 145f, 50f, 30f), Language.TutorInGameWeaponChange, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(227f, 155f, 100f, 30f), Language.TutorInGameReload, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(132f, 182f, 100f, 30f), Language.TutorInGameMovement, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(55f, 223f, 50f, 30f), Language.TutorInGameWalk, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(225f, 223f, 100f, 30f), Language.TutorInGameCrouch, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(332f, 223f, 50f, 30f), Language.TutorInGameKnife, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(417f, 223f, 50f, 30f), Language.TutorInGameJump, SpectactorGUI.I.WhiteLabelStyle);
			SpectactorGUI.I.WhiteLabelStyle.alignment = TextAnchor.MiddleLeft;
			ui.Label(new Rect(120f, 90f, 200f, 30f), Language.TutorInGameWeaponChange, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(300f, 90f, 200f, 30f), Language.TutorInGameMenu, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(450f, 90f, 200f, 30f), Language.TutorInGameFSmode, SpectactorGUI.I.WhiteLabelStyle);
			ui.Button(new Rect(50f, 90f, smallBtnWidth, smallBtnHeight), "1", SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(80f, 90f, smallBtnWidth, smallBtnHeight), "2", SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(260f, 90f, smallBtnWidth, smallBtnHeight), "F10", SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(410f, 90f, smallBtnWidth, smallBtnHeight), "F12", SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(165f, 132f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.up.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(135f, 160f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.left.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(165f, 160f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.down.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(195f, 160f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.right.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(260f, 132f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.reload.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(260f, 200f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.sit.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(340f, 200f, smallBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.knife.ToString(), SpectactorGUI.I.SmallButton);
			ui.Button(new Rect(50f, 200f, bigBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.walk.ToString(), SpectactorGUI.I.BigButton);
			ui.Button(new Rect(410f, 200f, bigBtnWidth, smallBtnHeight), Main.UserInfo.settings.binds.jump.ToString(), SpectactorGUI.I.BigButton);
			ui.GuiEndGroup();
		}
	}
}
