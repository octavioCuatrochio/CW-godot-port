using CW.Port;
using CW.UI;

namespace Samples;

internal class SpawnButton : item
{
	private bool rotated;

	private bool b;

	public bool drawID;

	private int ID = -1;

	private float x;

	private float y;

	private float visibility;

	private Alpha alpha = new Alpha();

	private Color lastColor;

	public bool Enabled;

	public bool isClickable = true;

	public UiContent content;

	public SpawnEngine engine;

	public SpawnButton(float x, float y, UiContent cont, int ID, bool drawID = false)
	{
		content = cont;
		this.x = x;
		this.y = y;
		this.ID = ID;
		this.drawID = drawID;
	}

	public int GetID()
	{
		return ID;
	}

	public void SetContent(UiContent content)
	{
		this.content = content;
	}

	public void Set(SpawnEngine en)
	{
		engine = en;
	}

	public void SetPos(float x, float y)
	{
		this.x = x;
		this.y = y;
	}

	public void Reset()
	{
		b = false;
		alpha.Hide(0.15f, 0f);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!Enabled || content == null || content.image == null)
		{
			return;
		}
		ui.DrawTexture(new Rect(x - (float)(content.image.width / 2), y - (float)(content.image.height / 2), content.image.width, content.image.height), content.image);
		if (b)
		{
			if (alpha.Showing || alpha.visibility > 0f)
			{
				visibility = 1f;
				if (visibility < 0f && alpha.Showing)
				{
					visibility = 0.5f;
				}
				lastColor = ui.GuiColor;
				ui.GuiColor = Colors.alpha(ui.GuiColor, alpha.visibility * lastColor.a);
				rotated = true;
			}
			ui.DrawTexture(new Rect(x - (float)CWGUI.p.spawnChooseButtonPushed.normal.background.width * visibility / 2f, y - (float)CWGUI.p.spawnChooseButtonPushed.normal.background.height * visibility / 2f, (float)CWGUI.p.spawnChooseButtonPushed.normal.background.width * visibility, (float)CWGUI.p.spawnChooseButtonPushed.normal.background.height * visibility), CWGUI.p.spawnChooseButtonPushed.normal.background, ScaleMode.StretchToFill);
			if (rotated)
			{
				ui.GuiColor = Colors.alpha(ui.GuiColor, lastColor.a);
				rotated = false;
			}
		}
		if (ui.Button(new Rect(x - (float)content.image.width, y - (float)content.image.height, content.image.width * 2, content.image.height * 2), (!drawID) ? string.Empty : ID.ToString(), CWGUI.p.spawnChooseButton) && isClickable)
		{
			OnClick();
		}
	}

	public void OnClick()
	{
		if (!alpha.Showing)
		{
			alpha.Show(0.15f, 0f);
		}
		b = true;
		engine.OnClick(this);
	}
}
