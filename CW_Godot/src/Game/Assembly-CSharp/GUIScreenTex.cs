using CW.Port;
using CW.UI;

internal class GUIScreenTex
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture Texture;

	private Rect _screenPos;

	public GUIScreenTex(Texture texture)
	{
		Texture = texture;
		_screenPos = UtilsScreen.Rect;
		UtilsScreen.OnScreenChange += UpdateSize;
	}

	private void UpdateSize()
	{
		_screenPos = UtilsScreen.Rect;
	}

	public void Draw()
	{
		ui.DrawTexture(_screenPos, Texture);
	}

	public void Draw(float alpha)
	{
		Color color = ui.GuiColor;
		ui.GuiColor = new Color(0f, 0f, 0f, alpha);
		ui.DrawTexture(_screenPos, Texture);
		ui.GuiColor = color;
	}

	public void DrawGL(Color color)
	{
	}
}
