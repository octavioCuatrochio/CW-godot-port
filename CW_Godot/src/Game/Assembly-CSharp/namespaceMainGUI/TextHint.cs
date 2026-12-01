using CW.Port;
using CW.UI;

namespace namespaceMainGUI;

internal class TextHint
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Rect rect = default;

	public string Hint = string.Empty;

	public GetText obj;

	public HoverEvent hoverEvent;

	protected Rect hintRect = default;

	protected float TextHeight;

	public int width = 78;

	private bool onceOnHover;

	public float xoffset;

	public float yoffset;

	public void ReCalcWidth()
	{
		float minWidth = 0f;
		float maxWidth = 0f;
		if (obj != null)
		{
			CWGUI.p.awardsStyle.CalcMinMaxWidth(new UiContent(obj.GetText()), out minWidth, out maxWidth);
		}
		else
		{
			CWGUI.p.awardsStyle.CalcMinMaxWidth(new UiContent(Hint), out minWidth, out maxWidth);
		}
		width = (int)maxWidth + 10;
	}

	public void ReCalcWidth(string str)
	{
		float minWidth = 0f;
		float maxWidth = 0f;
		CWGUI.p.awardsStyle.CalcMinMaxWidth(new UiContent(str), out minWidth, out maxWidth);
		width = (int)maxWidth + 10;
	}

	public void DrawAt(float x, float y)
	{
		if (rect.x != x || rect.y != y)
		{
			rect.Set(x, y, rect.width, rect.height);
			OnChangedRect();
		}
		if (rect.Contains(ui.MousePosition))
		{
			if (obj == null)
			{
				if (Hint != string.Empty)
				{
					ui.Label(hintRect, Hint, CWGUI.p.awardsStyle);
				}
			}
			else
			{
				ui.Label(hintRect, obj.GetText(), CWGUI.p.awardsStyle);
			}
			if (hoverEvent != null)
			{
				hoverEvent.OnHover();
				onceOnHover = true;
			}
		}
		else if (onceOnHover)
		{
			hoverEvent.OnNormal();
			onceOnHover = false;
		}
	}

	public void OnChangedRect()
	{
		float num = CWGUI.p.awardsStyle.CalcHeight(new UiContent(Hint), width);
		hintRect.Set(rect.x + xoffset, rect.y - num + yoffset, width, num);
	}
}
