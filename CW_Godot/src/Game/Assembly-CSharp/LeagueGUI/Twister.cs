using CW.Port;
using CW.UI;

namespace LeagueGUI;

internal class Twister
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture2D _twister;

	private Rect _rect;

	private float _width;

	private float _height;

	public Twister()
	{
		_twister = LeagueWindow.I.Textures.Twister;
		_width = _twister.width;
		_height = _twister.height;
		_rect.Set(0f, 0f, _width, _height);
	}

	public void DrawAt(float xOffset = 0f, float yOffset = 0f, float speed = 180f)
	{
		_rect.Set(xOffset, yOffset, _width, _height);
		float x = _rect.xMin + _width * 0.5f;
		float y = _rect.yMin + _height * 0.5f;
		ui.GuiRotateAroundPivot(speed * CW.Port.GameTime.time, new Vector2(x, y));
		ui.DrawTexture(_rect, _twister);
		ui.GuiRotateAroundPivot((0f - speed) * CW.Port.GameTime.time, new Vector2(x, y));
	}
}
