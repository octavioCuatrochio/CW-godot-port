using CW.Port;
using CW.UI;

internal class GUITextLabel
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public enum XAlignment
	{
		Left,
		Center,
		Right
	}

	public enum YAlignment
	{
		Top,
		Center,
		Bottom
	}

	private UiStyle _style;

	private XAlignment _xAlig;

	private YAlignment _yAlig;

	private Vector2 _pos;

	private Vector2 _size;

	private Rect _rect;

	private bool _relatively;

	public string Text;

	public TextAnchor TextAnchor
	{
		get
		{
			return _style.alignment;
		}
		set
		{
			_style.alignment = value;
		}
	}

	public GUITextLabel(XAlignment xAlig, YAlignment yAlig, Vector2 pos, Vector2 size, bool relatively = false)
	{
		_xAlig = xAlig;
		_yAlig = yAlig;
		_pos = pos;
		_size = size;
		_relatively = relatively;
		UtilsScreen.OnScreenChange += UpdateSize;
		UpdateSize();
		if (_style == null)
		{
			_style = new UiStyle();
			_style.alignment = TextAnchor.MiddleCenter;
			_style.normal.textColor = Color.white;
		}
	}

	private void UpdateSize()
	{
		Vector2 size = UtilsScreen.Size;
		float num = _pos.x;
		float num2 = _pos.y;
		if (_relatively)
		{
			num *= size.x;
			num2 *= size.y;
		}
		switch (_xAlig)
		{
		case XAlignment.Center:
			num = (size.x - _size.x) * 0.5f + num;
			break;
		case XAlignment.Right:
			num = size.x - num;
			break;
		}
		switch (_yAlig)
		{
		case YAlignment.Center:
			num2 = (size.y - _size.y) * 0.5f + num2;
			break;
		case YAlignment.Bottom:
			num2 = size.y - num2;
			break;
		}
		_rect = new Rect(num, num2, _size.x, _size.y);
	}

	public void Draw()
	{
		ui.Label(_rect, Text, _style);
	}
}
