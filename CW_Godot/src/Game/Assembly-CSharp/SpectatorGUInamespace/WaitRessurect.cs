using CW.Port;
using CW.UI;

namespace SpectatorGUInamespace;

internal class WaitRessurect : SpecHint
{
	public void Draw(CW.UI.UiDraw ui)
	{
		if (SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc > 0)
		{
			Rect rect = new Rect((float)(CW.Port.Display.width - MainGUI.Instance.Width) * 0.5f, (float)(CW.Port.Display.height - MainGUI.Instance.Height) * 0.5f, MainGUI.Instance.Width, MainGUI.Instance.Height);
			ui.color = Colors.alpha(Color.white, 1f);
			ui.BeginGroup(rect, isDisable: false);
			float num = ui.CalcWidth(Language.SpecRessurectAfter + "00", MainGUI.Instance.fontDNC57, 16);
			Rect rect2 = new Rect((rect.width - num) * 0.5f, 450f, rect.width, 50f);
			ui.CompositeText(ref rect2, Language.SpecRessurectAfter, 16, Colors.greyDDDDDD, TextAnchor.UpperCenter, 1f);
			ui.CompositeText(ref rect2, (SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc).ToString("D2"), 16, Colors.RadarBlueWeb, TextAnchor.UpperCenter, 1f);
			ui.EndGroup();
		}
	}
}
