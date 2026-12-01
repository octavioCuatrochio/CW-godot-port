using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CW.Port;
using CW.UI;

internal class Helpers
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public enum HintAlignment
	{
		Left,
		Rigth
	}

	private enum Languages
	{
		Any,
		En,
		Ru
	}

	public static string SeparateNumericString(string str)
	{
		string text = string.Empty;
		int num = 0;
		if (str.Length % 3 == 0)
		{
			num = 3;
		}
		else if (str.Length % 3 == 2)
		{
			num = 2;
		}
		else if (str.Length % 3 == 1)
		{
			num = 1;
		}
		int num2 = 0;
		while (num2 < str.Length)
		{
			if (num2 == 0 && str.Length % 3 != 0)
			{
				text = text + str.Substring(num2, num) + " ";
				num2 += num;
			}
			else
			{
				text = text + str.Substring(num2, 3) + " ";
				num2 += 3;
			}
		}
		return text;
	}

	public static string KFormat(int value)
	{
		int num = value;
		string text = string.Empty;
		while (num > 1000)
		{
			num /= 1000;
			text += "k";
		}
		return num + text;
	}

	public static string GetTag(string tag)
	{
		if (string.IsNullOrEmpty(tag))
		{
			return string.Empty;
		}
		if (tag.Length == 0)
		{
			return string.Empty;
		}
		if (tag.Length < 10)
		{
			return string.Empty;
		}
		if (tag[0] == '[')
		{
			return tag.Substring(9);
		}
		return tag;
	}

	public static Color GetTagColor(string tag)
	{
		try
		{
			string text = tag.Substring(2, 6);
			float num = Convert.ToInt32(text.Substring(0, 2), 16);
			float num2 = Convert.ToInt32(text.Substring(2, 2), 16);
			float num3 = Convert.ToInt32(text.Substring(4, 2), 16);
			return new Color(num / 256f, num2 / 256f, num3 / 256f, 1f);
		}
		catch (Exception exception)
		{
			CW.Port.Log.Info("Something wrong in Helpers.GetTagColor().");
			CW.Port.Log.Exception(exception);
		}
		return default;
	}

	public static string GetTagHexColor(string tag)
	{
		try
		{
			if (tag.Length < 9)
			{
				return "#FFFFFF";
			}
			string text = tag.Substring(2, 6);
			return "#" + text;
		}
		catch (Exception exception)
		{
			CW.Port.Log.Info("Something wrong in Helpers.GetTagColor().");
			CW.Port.Log.Exception(exception);
		}
		return "#FFFFFF";
	}

	public static Color HexToColor(string hexColor)
	{
		float num = Convert.ToInt32(hexColor.Substring(0, 2), 16);
		float num2 = Convert.ToInt32(hexColor.Substring(2, 2), 16);
		float num3 = Convert.ToInt32(hexColor.Substring(4, 2), 16);
		return new Color(num / 256f, num2 / 256f, num3 / 256f, 1f);
	}

	public static string ColoredTag(string tag)
	{
		if (string.IsNullOrEmpty(tag))
		{
			return string.Empty;
		}
		if (!tag.Contains("[#"))
		{
			return tag;
		}
		string text = tag.Substring(1, 7);
		return "<color=" + text + ">" + tag.Substring(9) + "</color>";
	}

	public static string ColoredLog(object obj, string color = "#00FF00")
	{
		return string.Concat("<b><color=", color, ">This is Den's log:</color> ", obj, "</b>");
	}

	public static void Hint(Rect onHoverRect, string hint, UiStyle style, HintAlignment alignment = HintAlignment.Left, float xOffset = 0f, float yOffset = 0f)
	{
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Rect position = default;
			float num = ((!(ui.CalcWidth(hint, style.font, style.fontSize) < 300f)) ? 300f : ui.CalcWidth(hint, style.font, style.fontSize));
			float num2 = ((!(ui.CalcWidth(hint, style.font, style.fontSize) < 300f)) ? ((float)(style.fontSize + 2) * Godot.Mathf.Ceil(ui.CalcWidth(hint, style.font, style.fontSize) / 300f + 1f)) : ((float)(style.fontSize + 2)));
			if (alignment == HintAlignment.Left)
			{
				position.Set(onHoverRect.x + xOffset, onHoverRect.y - num2 + yOffset, num, num2);
			}
			else
			{
				position.Set(onHoverRect.xMax - num + xOffset, onHoverRect.y - num2 + yOffset, num, num2);
			}
			ui.DrawTexture(position, MainGUI.Instance.black);
			style.wordWrap = true;
			ui.Label(position, hint, style);
		}
	}

	public static void HintList(Rect onHoverRect, List<string> list, UiStyle style, bool left = false, float xOffset = 0f, float yOffset = 0f)
	{
		if (!onHoverRect.Contains(ui.MousePosition) || list == null || list.Count == 0)
		{
			return;
		}
		bool flag = ui.MousePosition.y > (float)(CW.Port.Display.height / 2 - 100);
		float num = ui.CalcWidth(list[0], style.font, style.fontSize);
		foreach (string item in list)
		{
			if (ui.CalcWidth(item, style.font, style.fontSize) > num)
			{
				num = ui.CalcWidth(item, style.font, style.fontSize);
			}
		}
		float num2 = list.Count * (style.fontSize + 2);
		float num3 = ((!(ui.MousePosition.x > (float)(CW.Port.Display.width / 2)) && !left) ? onHoverRect.xMax : (onHoverRect.x - num));
		float num4 = ((!flag) ? onHoverRect.yMax : onHoverRect.yMin);
		Rect position = new Rect(num3 + xOffset, num4 + yOffset - ((!flag) ? 0f : num2), num, num2);
		ui.DrawTexture(position, MainGUI.Instance.black);
		style.wordWrap = true;
		for (int i = 0; i < list.Count; i++)
		{
			float num5 = i * (2 + style.fontSize);
			ui.Label(new Rect(num3 + xOffset + 2f, num4 + yOffset + ((!flag) ? num5 : (num5 - num2)), num, num2), list[i], style);
		}
	}

	public static string ColoredText(object text, string color = "#FFFFFF")
	{
		return string.Concat("<color=", color, ">", text, "</color>");
	}

	public static string HexOnly(string str)
	{
		string pattern = "[^a-fA-F0-9]";
		string empty = string.Empty;
		Regex regex = new Regex(pattern);
		return regex.Replace(str, empty);
	}

	public static string FixedNickname(string editableName, string currentName)
	{
		if (editableName == currentName)
		{
			return currentName;
		}
		Regex regex = new Regex("[^a-zA-Zà-ÿÀ-ß0-9]");
		if (WordLanguage(editableName) == Languages.En)
		{
			regex = new Regex("[^a-zA-Z0-9]");
		}
		if (WordLanguage(editableName) == Languages.Ru)
		{
			regex = new Regex("[^à-ÿÀ-ß0-9]");
		}
		return regex.Replace(editableName, string.Empty);
	}

	public static string WeaponKitNameRegEx(string str)
	{
		Regex regex = new Regex("[^a-zA-Z0-9_ ]");
		string input = regex.Replace(str, string.Empty);
		regex = new Regex("[ ]{2,}", RegexOptions.None);
		input = regex.Replace(input, " ");
		regex = new Regex("[_]{2,}", RegexOptions.None);
		return regex.Replace(input, "_");
	}

	private static Languages WordLanguage(string s)
	{
		foreach (char c in s)
		{
			if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
			{
				return Languages.En;
			}
			if ((c >= 'à' && c <= 'ÿ') || (c >= 'À' && c <= 'ß'))
			{
				return Languages.Ru;
			}
		}
		return Languages.Any;
	}
}
