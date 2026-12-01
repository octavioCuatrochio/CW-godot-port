using System;
using CW.Port;
using CW.UI;

[Serializable]
public class PageText : PageElement
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public string text = string.Empty;

	public int maxLenght = 100;

	public string tooltip = string.Empty;

	public TextEditType textEdit;

	public string styleName = "unknown";

	private UiStyle style;

	private UiContent content = new UiContent();

	public override void Draw(Vector2 mousePosition, bool enabled)
	{
		if (style == null)
		{
			UiStyle[] styles = SingletoneForm<PageManager>.Instance.styles;
			style = styles[0];
			for (int i = 0; i < styles.Length; i++)
			{
				if (styleName == styles[i].name)
				{
					style = styles[i];
					break;
				}
			}
		}
		base.Draw(mousePosition, enabled);
		if (text != string.Empty)
		{
			if (textEdit == TextEditType.editable)
			{
				text = ui.GuiTextArea(Rect, text, maxLenght, style);
				return;
			}
			if (textEdit == TextEditType.selectable)
			{
				ui.GuiTextArea(Rect, text, maxLenght, style);
				return;
			}
			content.text = text;
			content.tooltip = tooltip;
			ui.Label(rect, content, style);
		}
	}
}
