using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class IconContainer
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D image;

	protected Rect rect = default;

	protected bool _isSeasonTopAward;

	public int Width => (image != null) ? image.width : 0;

	public int Height => (image != null) ? image.height : 0;

	public IconContainer(bool isSeasonTopAward = false)
	{
		_isSeasonTopAward = isSeasonTopAward;
	}

	public virtual void DrawAt(float x, float y)
	{
		if (_isSeasonTopAward)
		{
			y += 15f;
		}
		if (image != null)
		{
			if (rect.x != x || rect.y != y)
			{
				rect.Set(x, y, image.width, image.height);
				OnChangedRect();
			}
			ui.DrawTexture(new Rect(rect), image);
		}
	}

	public virtual void OnChangedRect()
	{
	}
}
