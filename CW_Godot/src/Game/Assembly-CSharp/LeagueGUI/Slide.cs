using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class Slide
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private readonly CurveEval _alpha = new CurveEval(LeagueWindow.I.AlphaCurve);

	public Texture2D Banner;

	public string Title;

	public string Description;

	public void Awake()
	{
		_alpha.Start();
	}

	public void DrawSlide(float x = 0f, float y = 0f)
	{
		Color color = ui.GuiColor;
		ui.GuiColor = new Color(1f, 1f, 1f, _alpha.Value);
		ui.DrawTexture(new Rect(x, y, Banner.width, Banner.height), Banner);
		ui.Label(new Rect(x, y + 330f, 0f, 0f), Title, LeagueWindow.I.Styles.WhiteLabel16);
		ui.Label(new Rect(x, y + 350f, 0f, 0f), Description, LeagueWindow.I.Styles.GrayWhiteLabel);
		ui.GuiColor = color;
	}
}
