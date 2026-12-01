using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/PageManager")]
public class PageManager : SingletoneForm<PageManager>, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Page editPage;

	public Page[] pages;

	public UiStyle[] styles;

	public override Rect Rect => new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height);

	public override void MainInitialize()
	{
		isRendering = true;
		base.MainInitialize();
		Show(0.5f, 0f);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = new Color(1f, 1f, 1f, 1f);
		ui.BeginGroup(Rect, isDisable: true);
		for (int i = 0; i < pages.Length; i++)
		{
			pages[i].Paint(new Vector2(CW.Port.GameInput.mousePosition.x, (float)CW.Port.Display.height - CW.Port.GameInput.mousePosition.y), enabled: true);
		}
		ui.EndGroup();
	}
}
