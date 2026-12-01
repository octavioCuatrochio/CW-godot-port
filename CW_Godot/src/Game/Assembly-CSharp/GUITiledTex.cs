using CW.Port;
using CW.UI;

internal class GUITiledTex
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture _texture;

	private Rect _screenPos;

	private Rect UvPos;

	private float _scale;

	public bool HorTile;

	public bool VerTile;

	public Texture Texture
	{
		get
		{
			return _texture;
		}
		set
		{
			if (!(value == _texture))
			{
				_texture = value;
				Culc();
			}
		}
	}

	public GUITiledTex(Texture texture, float scale, bool horTile = false, bool verTile = false)
	{
		HorTile = horTile;
		VerTile = verTile;
		_scale = scale;
		_texture = texture;
		_screenPos = UtilsScreen.Rect;
		UtilsScreen.OnScreenChange += UpdateSize;
		Culc();
	}

	private void UpdateSize()
	{
		_screenPos = UtilsScreen.Rect;
		Culc();
	}

	private void Culc()
	{
		float height = ((!VerTile) ? 1f : (_screenPos.height / ((float)_texture.height * _scale)));
		float width = ((!HorTile) ? 1f : (_screenPos.width / ((float)_texture.width * _scale)));
		UvPos = new Rect(0f, 0f, width, height);
	}

	public void Draw()
	{
		ui.DrawTextureWithTexCoords(_screenPos, _texture, UvPos);
	}
}
