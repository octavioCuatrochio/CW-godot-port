using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class GameplayHint : SpecHint
{
	private bool showed;

	public Alpha alpha = new Alpha();

	public void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame.MatchState == MatchState.match_result || Peer.ClientGame.MatchState == MatchState.round_ended || Peer.ClientGame.MatchState == MatchState.round_pre_ended)
		{
			return;
		}
		if (Main.UserInfo.currentLevel != 0)
		{
			SpectactorGUI.I.GameplayTutorShowed = true;
			return;
		}
		if (showed && !alpha.Visible)
		{
			SpectactorGUI.I.GameplayTutorShowed = true;
		}
		if (alpha.MaxVisible && ui.KeyOrMouseUp)
		{
			showed = true;
			alpha.Hide(0.5f, 0f);
		}
		Color color = ui.GuiColor;
		ui.GuiColor = new Color(1f, 1f, 1f, (!(alpha.visibility < 0.75f) || !alpha.Hiding) ? 0.75f : alpha.visibility);
		ui.DrawTexture(new Rect(0f, CW.Port.Display.height - 250, CW.Port.Display.width, 250f), MainGUI.Instance.black);
		ui.GuiColor = color;
		if (SpectactorGUI.I.ControlTutorShowed && !alpha.Hiding && !showed)
		{
			alpha.Show(1f, 0f);
		}
		if (alpha.visibility > 0f)
		{
			ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility);
			SpectactorGUI.I.WhiteLabelStyle.alignment = TextAnchor.MiddleCenter;
			ui.Label(new Rect(0f, CW.Port.Display.height - 250, CW.Port.Display.width, 30f), Language.TutorInGameGameplayHeader, SpectactorGUI.I.BlueLabelStyle);
			ui.Label(new Rect(0f - ui.CalcWidth(Language.TutorInGameGameplayHint1_2, MainGUI.Instance.fontDNC57, 18), CW.Port.Display.height - 200, CW.Port.Display.width, 30f), Language.TutorInGameGameplayHint1_1, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(0f, CW.Port.Display.height - 165, CW.Port.Display.width, 30f), Language.TutorInGameGameplayHint2, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(0f, CW.Port.Display.height - 130, CW.Port.Display.width, 30f), Language.TutorInGameGameplayHint3, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(0f - ui.CalcWidth(Language.And, MainGUI.Instance.fontDNC57, 18), CW.Port.Display.height - 95, CW.Port.Display.width, 30f), Language.TutorInGameGameplayHint4, SpectactorGUI.I.WhiteLabelStyle);
			ui.Label(new Rect(0f, CW.Port.Display.height - 30, CW.Port.Display.width, 30f), Language.TutorInGameContinue, SpectactorGUI.I.GrayLabelStyle);
			ui.Label(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint4, MainGUI.Instance.fontDNC57, 18)) / 2f, CW.Port.Display.height - 95, 36f, 30f), Language.And, SpectactorGUI.I.WhiteLabelStyle);
			SpectactorGUI.I.WhiteLabelStyle.alignment = TextAnchor.MiddleLeft;
			ui.Label(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint1_1, MainGUI.Instance.fontDNC57, 18)) / 2f - 15f, CW.Port.Display.height - 200, 100f, 30f), Language.TutorInGameGameplayHint1_2, SpectactorGUI.I.WhiteLabelStyle);
			ui.DrawTexture(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint1_1, MainGUI.Instance.fontDNC57, 18)) / 2f - ui.CalcWidth(Language.TutorInGameGameplayHint1_2, MainGUI.Instance.fontDNC57, 18), CW.Port.Display.height - 200, SpectactorGUI.I.ExpIcon.width, SpectactorGUI.I.ExpIcon.height), SpectactorGUI.I.ExpIcon);
			ui.DrawTexture(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint1_1 + Language.TutorInGameGameplayHint1_2, MainGUI.Instance.fontDNC57, 18) + (float)SpectactorGUI.I.ExpIcon.width) / 2f, CW.Port.Display.height - 200, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
			ui.DrawTexture(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint2, MainGUI.Instance.fontDNC57, 18)) / 2f, CW.Port.Display.height - 165, MainGUI.Instance.spIcon_med.width, MainGUI.Instance.spIcon_med.height), MainGUI.Instance.spIcon_med);
			ui.DrawTexture(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint4, MainGUI.Instance.fontDNC57, 18)) / 2f - ui.CalcWidth(Language.And, MainGUI.Instance.fontDNC57, 18), CW.Port.Display.height - 95, MainGUI.Instance.crIcon.width, MainGUI.Instance.crIcon.height), MainGUI.Instance.crIcon);
			ui.DrawTexture(new Rect(((float)CW.Port.Display.width + ui.CalcWidth(Language.TutorInGameGameplayHint4 + Language.And, MainGUI.Instance.fontDNC57, 18)) / 2f + (float)MainGUI.Instance.crIcon.width, CW.Port.Display.height - 95, MainGUI.Instance.spIcon_med.width, MainGUI.Instance.spIcon_med.height), MainGUI.Instance.spIcon_med);
		}
	}
}
