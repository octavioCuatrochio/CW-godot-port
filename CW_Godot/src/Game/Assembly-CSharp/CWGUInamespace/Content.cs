using System;
using CW.Port;
using CW.UI;

namespace CWGUInamespace;

[Serializable]
internal class Content
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public enum types
	{
		unknown,
		Button,
		Label,
		Image
	}

	public delegate void SomeAction();

	public string Description = "test";

	public types ContentType;

	public Rect rect = default;

	public UiStyle style = new UiStyle();

	public UiContent guiContent = new UiContent();

	public ScaleMode scaleMode;

	public SomeAction action = () =>
	{
	};

	public bool SetRealContentSize;

	public bool SetRealBackgroundSize;

	public void Draw(CW.UI.UiDraw ui)
	{
		if (ContentType == types.Label)
		{
			ui.Label(rect, guiContent, style);
		}
		else if (ContentType == types.Button)
		{
			if (ui.Button(rect, guiContent, style))
			{
				action();
			}
		}
		else if (ContentType == types.Image)
		{
			ui.DrawTexture(rect, guiContent.image, scaleMode);
		}
		RecalcParams();
	}

	public void RecalcParams()
	{
		if (SetRealContentSize || SetRealBackgroundSize)
		{
			if (SetRealContentSize)
			{
				rect.Set(rect.x, rect.y, guiContent.image.width, guiContent.image.height);
			}
			if (SetRealBackgroundSize)
			{
				rect.Set(rect.x, rect.y, style.normal.background.width, style.normal.background.height);
			}
			SetRealContentSize = (SetRealBackgroundSize = false);
		}
	}
}
