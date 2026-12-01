using CW.Port;
using CW.UI;

internal class GUIProgressBar
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture _backGround;

	private Texture _foreGround;

	private float _value;

	private Rect _screenPos;

	private Rect _backGroundRect;

	private Rect _foreGroundRect;

	private Rect _foreGroundUv;

	private Vector2 _scale;

	public Texture BackGround
	{
		get
		{
			return _backGround;
		}
		set
		{
			if (!(value == _backGround))
			{
				_backGround = value;
				Culc();
			}
		}
	}

	public Texture ForeGround
	{
		get
		{
			return _foreGround;
		}
		set
		{
			if (!(value == _foreGround))
			{
				_foreGround = value;
				Culc();
			}
		}
	}

	public float Value
	{
		get
		{
			return _value;
		}
		set
		{
			if (value != _value)
			{
				_value = value;
				_foreGroundUv.width = _value;
				_foreGroundRect.width = _backGroundRect.width * _value;
			}
		}
	}

	public GUIProgressBar(Texture backGround, Texture foreGround, Vector2 scale)
	{
		_backGround = backGround;
		_foreGround = foreGround;
		_screenPos = UtilsScreen.Rect;
		UtilsScreen.OnScreenChange += UpdateSize;
		_scale = scale;
		Culc();
		_foreGroundUv = new Rect(0f, 0f, 1f, 1f);
	}

	private void UpdateSize()
	{
		_screenPos = UtilsScreen.Rect;
		Culc();
	}

	private void Culc()
	{
		_backGroundRect = new Rect((_screenPos.width - (float)_backGround.width * _scale.x) * 0.5f, _screenPos.height - 200f, (float)_backGround.width * _scale.x, (float)_backGround.height * _scale.y);
		_foreGroundRect = _backGroundRect;
	}

	public void Draw()
	{
		ui.DrawTexture(_backGroundRect, _backGround);
		ui.DrawTextureWithTexCoords(_foreGroundRect, _foreGround, _foreGroundUv);
	}
}
