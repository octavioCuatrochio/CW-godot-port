using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class WaitRound : SpecHint
{
	private float lastVisibility;

	public void Draw(CW.UI.UiDraw ui)
	{
		if (SpectactorGUI.I.bfirstGame)
		{
			Rect rect = new Rect((float)CW.Port.Display.width * 0.5f - 145f, (float)CW.Port.Display.height * 0.5f, MainGUI.Instance.Width, MainGUI.Instance.Height);
			lastVisibility = ui.color.a;
			ui.color = Colors.alpha(ui.color, 1f);
			ui.CompositeText(ref rect, Language.SpecWaitForBeginRound, 16, "#ffffff", TextAnchor.UpperCenter, 1f);
			ui.CompositeText(ref rect, MainGUI.Instance.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 16, Colors.RadarRedWeb, TextAnchor.UpperCenter, 1f);
			ui.color = Colors.alpha(Color.white, lastVisibility);
		}
	}
}
