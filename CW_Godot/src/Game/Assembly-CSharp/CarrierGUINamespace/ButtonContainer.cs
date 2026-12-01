using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class ButtonContainer : IconContainer
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	protected Rect hintRect = default;

	protected float TextHeight;

	public string Hint { get; private set; }

	public ButtonContainer(bool isSeasonTopAward = false)
		: base(isSeasonTopAward)
	{
	}

	public ButtonContainer(Texture2D texture, string hint, bool isSeasonTopAward = false)
		: base(isSeasonTopAward)
	{
		image = texture;
		Hint = hint;
	}

	public override void DrawAt(float x, float y)
	{
		base.DrawAt(x, y);
		if (!string.IsNullOrEmpty(Hint) && rect.Contains(ui.MousePosition))
		{
			ui.Label(hintRect, Hint, CWGUI.p.awardsStyle);
		}
	}

	public override void OnChangedRect()
	{
		float num = CWGUI.p.awardsStyle.CalcHeight(new UiContent(Hint), 100f);
		hintRect.Set(rect.x + rect.width / 2f - 50f, rect.y - num, 100f, num);
	}
}
