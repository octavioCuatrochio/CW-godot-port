using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace HallOfFameNamespace;

internal class HallOfFameUnit
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static Texture2D halloffame_back;

	public static Texture2D[] TabArrows;

	public static Texture2D[] voteBtn;

	public static Texture2D[] infoBtn;

	public static Texture2D avatarSample;

	public Texture2D sameImg;

	public Texture2D classIcon;

	public Texture2D lvlIcon;

	public Texture2D avatar;

	public int userID;

	public int lvl;

	public int repa;

	public string PhotoUrl = string.Empty;

	public string HeaderInfo;

	public string Nick = "WWS Zlojopa2";

	public string Name = "Леонид Прокопенко";

	public string someValue = "99999999";

	public static MainGUI gui;

	public static float visibility;

	private int xpos;

	private int ypos;

	public void SetPos(int ix, int iy)
	{
		xpos = ix;
		ypos = iy;
	}

	public virtual void Show()
	{
		ui.TextField(new Rect(xpos, ypos - 25, 200f, 30f), HeaderInfo, 17, "#62aeea", TextAnchor.UpperCenter);
		ui.Picture(new Vector2(xpos, ypos), halloffame_back);
		if (avatar != null)
		{
			ui.PictureSized(new Vector2(xpos, ypos), avatar, new Vector2(54f, 54f));
		}
		else
		{
			ui.PictureSized(new Vector2(xpos, ypos), avatarSample, new Vector2(54f, 54f));
		}
		if (lvlIcon != null)
		{
			ui.Picture(new Vector2(xpos + 55, ypos + 10), lvlIcon);
		}
		ui.TextField(new Rect(xpos + 85, ypos + 25, 120f, 25f), Name, 14, "#a1a1a1", TextAnchor.UpperCenter);
		ui.TextField(new Rect(xpos + 95, ypos + 7, 120f, 25f), Nick, 16, "#ffffff", TextAnchor.UpperCenter);
		if (classIcon != null)
		{
			ui.Picture(new Vector2(xpos + 90, ypos + 3), classIcon);
		}
		ui.TextField(new Rect(xpos + 130, ypos + 52, 120f, 25f), someValue, 16, "#ffffff", TextAnchor.UpperCenter);
		if (userID != Main.UserInfo.userID)
		{
			ui.VoteWidget(new Vector2(xpos - 20, ypos + 52), userID, repa);
		}
		else
		{
			ui.VoteWidget(new Vector2(xpos - 20, ypos + 52), Main.UserInfo.userID, Main.UserInfo.repa);
		}
		if (infoBtn != null)
		{
			ui.Button(new Vector2(xpos + 61, ypos + 54), infoBtn[0], infoBtn[1], infoBtn[0], string.Empty);
		}
		if (sameImg != null)
		{
			ui.Picture(new Vector2(xpos + 150 - sameImg.width / 2, ypos + 64 - sameImg.height / 2), sameImg);
		}
	}

	public void Parse(Dictionary<string, object> data)
	{
		if (data.ContainsKey("userID"))
		{
			userID = (int)data["userID"];
		}
		if (data.ContainsKey("lvl"))
		{
			lvl = (int)data["lvl"];
		}
		if (data.ContainsKey("nick"))
		{
			Nick = (string)data["nick"];
		}
		if (data.ContainsKey("name"))
		{
			Name = (string)data["name"];
		}
		if (data.ContainsKey("photo"))
		{
			PhotoUrl = (string)data["photo"];
		}
		if (data.ContainsKey("someValue"))
		{
			someValue = data["someValue"].ToString();
		}
		if (data.ContainsKey("reputation"))
		{
			repa = (int)data["reputation"];
		}
		lvlIcon = ((lvl >= gui.rank_icon.Length) ? gui.rank_icon[gui.rank_icon.Length - 1] : gui.rank_icon[lvl]);
	}
}
