using CW.Port;
using CW.UI;

namespace CWGUInamespace.Tutor;

internal class Animate
{
	public float fadePeriod = 0.7f;

	private item itemToAnim;

	private Rect rect = default;

	private Rect animatedRect = default;

	private Alpha alpha = new Alpha();

	public Rect Rect => rect;

	public Animate(item animItem)
	{
		alpha.Show(0f, 0f);
		itemToAnim = animItem;
	}

	public void DrawAt(float x, float y)
	{
		SetRect(x, y);
		if (itemToAnim != null)
		{
			itemToAnim.DrawAt(animatedRect);
			if (alpha.visibility <= 0f && !alpha.Showing)
			{
				alpha.Show(fadePeriod, 0f);
			}
			if (alpha.visibility >= 1f && !alpha.Hiding)
			{
				alpha.Hide(fadePeriod, 0f);
			}
		}
	}

	private void SetRect(float x, float y)
	{
		if (rect.x != x || rect.y != y)
		{
			rect.Set(x, y, rect.width, rect.height);
		}
		animatedRect.Set(rect.x + 10f * ((!(alpha.visibility > 0f)) ? 0f : alpha.visibility), rect.y, rect.width, rect.height);
	}
}
