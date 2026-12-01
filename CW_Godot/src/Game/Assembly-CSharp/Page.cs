using System;
using CW.Port;
using CW.UI;

[Serializable]
public class Page : PageTexture
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public string name = "unknown";

	public PageElementType[] types = new PageElementType[0];

	public PageText[] texts = new PageText[0];

	public PageTexture[] textures = new PageTexture[0];

	public int Length => types.Length;

	public PageElement this[int index]
	{
		get
		{
			if (types[index] == PageElementType.Text)
			{
				return texts[Index(index)];
			}
			if (types[index] == PageElementType.Texture)
			{
				return textures[Index(index)];
			}
			return null;
		}
	}

	public int Index(int index)
	{
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < types.Length; i++)
		{
			if (types[i] == PageElementType.Text && index == i)
			{
				return num;
			}
			if (types[i] == PageElementType.Texture && index == i)
			{
				return num2;
			}
			if (types[i] == PageElementType.Text)
			{
				num++;
			}
			else if (types[i] == PageElementType.Texture)
			{
				num2++;
			}
		}
		return -1;
	}

	public void Swap(int index1, int index2)
	{
		if (types[index1] == types[index2])
		{
			if (types[index1] == PageElementType.Text)
			{
				CW.Port.Log.Warning(Index(index1));
				CW.Port.Log.Warning(Index(index2));
				PageText pageText = texts[Index(index1)];
				texts[Index(index1)] = texts[Index(index2)];
				texts[Index(index2)] = pageText;
			}
			else if (types[index1] == PageElementType.Texture)
			{
				PageTexture pageTexture = textures[Index(index1)];
				textures[Index(index1)] = textures[Index(index2)];
				textures[Index(index2)] = pageTexture;
			}
		}
		else
		{
			PageElementType pageElementType = types[index1];
			types[index1] = types[index2];
			types[index2] = pageElementType;
		}
	}

	public void RemoveAt(int index)
	{
		if (types[index] == PageElementType.Text)
		{
			ArrayUtility.RemoveAt(ref texts, Index(index));
			ArrayUtility.RemoveAt(ref types, index);
		}
		else if (types[index] == PageElementType.Texture)
		{
			ArrayUtility.RemoveAt(ref textures, Index(index));
			ArrayUtility.RemoveAt(ref types, index);
		}
	}

	public void Add(PageElement element)
	{
		if (element is PageText)
		{
			ArrayUtility.Add(ref texts, element as PageText);
			ArrayUtility.Add(ref types, PageElementType.Text);
		}
		else if (element is PageTexture)
		{
			ArrayUtility.Add(ref textures, element as PageTexture);
			ArrayUtility.Add(ref types, PageElementType.Texture);
		}
	}

	public void Clear()
	{
		types = new PageElementType[0];
		texts = new PageText[0];
		textures = new PageTexture[0];
	}

	public override void Draw(Vector2 mousePosition, bool enabled)
	{
		base.Draw(mousePosition, enabled);
		ui.GuiBeginGroup(Rect);
		for (int i = 0; i < Length; i++)
		{
			this[i].Paint(mousePosition - new Vector2(Rect.x, Rect.y), enabled);
		}
		ui.GuiEndGroup();
	}

	public override void Paint(Vector2 mousePosition, bool enabled)
	{
		base.Paint(mousePosition, enabled);
	}
}
