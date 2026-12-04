using System.Collections;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/GUI/MainHelpGUI")]
internal class MainHelpGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Texture2D[] tHelpImages = new Texture2D[4];

	private string[] sImageName = new string[4] { "help_mainmenu.png", "help_weapons.png", "help_skills.png", "help_battle.png" };

	public Texture2D[] tab_buttons;

	public Texture2D line;

	private int iTabIndex;

	private Vector2 vTabVector = new Vector2(100f, 0f);

	private int iHintFontSize = 9;

	private string sHintSummaryColor = "#4aa8ff_Tahoma";

	private string sHintDescriptionColor = "#a1a1a1_Tahoma";

	private Alpha[] HintsAlpha = new Alpha[20];

	private Alpha mainPictureAlpha = new Alpha();

	private int lastIndex;

	public override int Width => gui.Width;

	public override int Height => gui.Height;

	[Obfuscation(Exclude = true)]
	public void ShowMainHelpGUI(object obj)
	{
		for (int i = 0; i < tHelpImages.Length; i++)
		{
			if (tHelpImages[i] == null)
			{
				CW.Port.Routine.Start(this, downloadHelpImage(i, sImageName[i]));
			}
		}
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	public void HideMainHelpGUI(object obj)
	{
		for (int i = 0; i < HintsAlpha.Length; i++)
		{
			HintsAlpha[i].Hide(0.5f, 0f);
		}
		Hide();
	}

	private void HideTab()
	{
		for (int i = 0; i < HintsAlpha.Length; i++)
		{
			HintsAlpha[i].Hide(0.5f, 0f);
		}
		mainPictureAlpha.Hide(0.5f, 0f);
	}

	private void ExitWindowButton()
	{
		float num = 0f;
		num = ((CVars.realm == "mailru" || CVars.realm == "ok" || CVars.realm == "fb") ? 40 : 0);
		if (ui.Button(new Vector2((float)(Width - gui.server_window[3].width) - num, 0f), gui.server_window[3], gui.server_window[4], null, string.Empty).Clicked)
		{
			HideMainHelpGUI(null);
		}
	}

	private void HelpPage0()
	{
		if (tHelpImages[0] == null)
		{
			KrutilkaOnLoading();
			return;
		}
		DrawMainPicture(tHelpImages[0], mainPictureAlpha.visibility * visibility);
		DrawingHint(new Rect(9f, 159f, 120f, 30f), Language.MHGDescr[0], string.Empty, new Vector2(180f, 169f), HintsAlpha[0].visibility * visibility);
		DrawingHint(new Rect(9f, 206f, 132f, 50f), Language.MHGDescr[1], string.Empty, new Vector2(180f, 214f), HintsAlpha[1].visibility * visibility);
		DrawingHint(new Rect(9f, 247f, 117f, 30f), Language.MHGDescr[2], string.Empty, new Vector2(196f, 256f), HintsAlpha[2].visibility * visibility);
		DrawingHint(new Rect(9f, 267f, 134f, 30f), Language.MHGDescr[3], Language.MHGDescr[4], new Vector2(223f, 284f), HintsAlpha[3].visibility * visibility);
		DrawingHint(new Rect(9f, 304f, 160f, 30f), Language.MHGDescr[5], Language.MHGDescr[6], new Vector2(188f, 311f), HintsAlpha[4].visibility * visibility);
		DrawingHint(new Rect(9f, 342f, 110f, 30f), Language.MHGDescr[7], Language.MHGDescr[8], new Vector2(180f, 351f), HintsAlpha[5].visibility * visibility);
		DrawingHint(new Rect(9f, 377f, 136f, 30f), Language.MHGDescr[9], Language.MHGDescr[10], new Vector2(174f, 385f), HintsAlpha[6].visibility * visibility);
		DrawingHint(new Rect(125f, 507f, 166f, 30f), Language.MHGDescr[11], Language.MHGDescr[12], new Vector2(268f, 268f), HintsAlpha[7].visibility * visibility);
		DrawingHint(new Rect(295f, 507f, 178f, 30f), Language.MHGDescr[13], string.Empty, new Vector2(300f, 412f), HintsAlpha[8].visibility * visibility);
		DrawingHint(new Rect(479f, 507f, 204f, 30f), Language.MHGDescr[14], Language.MHGDescr[15], new Vector2(560f, 449f), HintsAlpha[9].visibility * visibility);
		DrawingHint(new Rect(635f, 401f, 136f, 30f), Language.MHGDescr[16], Language.MHGDescr[17], new Vector2(609f, 411f), HintsAlpha[10].visibility * visibility);
		DrawingHint(new Rect(635f, 292f, 130f, 30f), Language.MHGDescr[18], Language.MHGDescr[19], new Vector2(456f, 305f), HintsAlpha[11].visibility * visibility);
		DrawingHint(new Rect(635f, 223f, 130f, 30f), Language.MHGDescr[20], string.Empty, new Vector2(613f, 229f), HintsAlpha[12].visibility * visibility);
		DrawingHint(new Rect(635f, 203f, 135f, 30f), Language.MHGDescr[21], string.Empty, new Vector2(585f, 213f), HintsAlpha[13].visibility * visibility);
		DrawingHint(new Rect(635f, 162f, 143f, 30f), Language.MHGDescr[22], string.Empty, new Vector2(585f, 175f), HintsAlpha[14].visibility * visibility);
		DrawingHint(new Rect(635f, 127f, 143f, 30f), Language.MHGDescr[23], string.Empty, new Vector2(615f, 141f), HintsAlpha[15].visibility * visibility);
		DrawingHint(new Rect(407f, 108f, 269f, 30f), Language.MHGDescr[24], string.Empty, new Vector2(415f, 168f), HintsAlpha[16].visibility * visibility);
		DrawingHint(new Rect(317f, 89f, 192f, 30f), Language.MHGDescr[25], string.Empty, new Vector2(336f, 168f), HintsAlpha[17].visibility * visibility);
		DrawingHint(new Rect(180f, 44f, 188f, 30f), Language.MHGDescr[26], Language.MHGDescr[27], new Vector2(186f, 146f), HintsAlpha[18].visibility * visibility);
		SetShowAlpha(19, invert: true);
	}

	private void HelpPage1()
	{
		if (tHelpImages[1] == null)
		{
			KrutilkaOnLoading();
			return;
		}
		DrawMainPicture(tHelpImages[1], mainPictureAlpha.visibility * visibility);
		DrawingHint(new Rect(7f, 186f, 140f, 30f), Language.MHGDescr[28], Language.MHGDescr[29], new Vector2(171f, 197f), HintsAlpha[0].visibility * visibility);
		DrawingHint(new Rect(7f, 263f, 150f, 30f), Language.MHGDescr[30], Language.MHGDescr[31], new Vector2(184f, 266f), HintsAlpha[1].visibility * visibility);
		DrawingHint(new Rect(162f, 499f, 193f, 30f), Language.MHGDescr[32], Language.MHGDescr[33], new Vector2(346f, 349f), HintsAlpha[2].visibility * visibility);
		DrawingHint(new Rect(366f, 499f, 139f, 30f), Language.MHGDescr[34], string.Empty, new Vector2(366f, 395f), HintsAlpha[3].visibility * visibility);
		DrawingHint(new Rect(637f, 280f, 110f, 30f), Language.MHGDescr[35], string.Empty, new Vector2(595f, 288f), HintsAlpha[4].visibility * visibility);
		DrawingHint(new Rect(637f, 227f, 134f, 30f), Language.MHGDescr[36], string.Empty, new Vector2(624f, 237f), HintsAlpha[5].visibility * visibility);
		DrawingHint(new Rect(637f, 205f, 139f, 30f), Language.MHGDescr[37], string.Empty, new Vector2(607f, 217f), HintsAlpha[6].visibility * visibility);
		DrawingHint(new Rect(637f, 159f, 103f, 30f), Language.MHGDescr[38], string.Empty, new Vector2(618f, 172f), HintsAlpha[7].visibility * visibility);
		DrawingHint(new Rect(411f, 131f, 236f, 30f), Language.MHGDescr[39], string.Empty, new Vector2(495f, 175f), HintsAlpha[8].visibility * visibility);
		DrawingHint(new Rect(327f, 67f, 79f, 30f), Language.MHGDescr[40], string.Empty, new Vector2(395f, 173f), HintsAlpha[9].visibility * visibility);
		DrawingHint(new Rect(215f, 98f, 181f, 30f), Language.MHGDescr[41], string.Empty, new Vector2(386f, 190f), HintsAlpha[10].visibility * visibility);
		DrawingHint(new Rect(135f, 120f, 242f, 30f), Language.MHGDescr[42], string.Empty, new Vector2(368f, 243f), HintsAlpha[11].visibility * visibility);
		DrawingHint(new Rect(169f, 143f, 185f, 30f), Language.MHGDescr[43], string.Empty, new Vector2(341f, 167f), HintsAlpha[12].visibility * visibility);
		SetShowAlpha(13, invert: true);
	}

	private void HelpPage3()
	{
		if (tHelpImages[3] == null)
		{
			KrutilkaOnLoading();
			return;
		}
		DrawMainPicture(tHelpImages[3], mainPictureAlpha.visibility * visibility);
		DrawingHint(new Rect(8f, 184f, 123f, 30f), Language.MHGDescr[44], string.Empty, new Vector2(175f, 190f), HintsAlpha[0].visibility * visibility);
		DrawingHint(new Rect(8f, 209f, 129f, 30f), Language.MHGDescr[45], Language.MHGDescr[46], new Vector2(184f, 208f), HintsAlpha[1].visibility * visibility);
		DrawingHint(new Rect(8f, 292f, 142f, 30f), Language.MHGDescr[47], Language.MHGDescr[48], new Vector2(221f, 298f), HintsAlpha[2].visibility * visibility);
		DrawingHint(new Rect(8f, 442f, 155f, 30f), Language.MHGDescr[49], Language.MHGDescr[50], new Vector2(182f, 450f), HintsAlpha[3].visibility * visibility);
		DrawingHint(new Rect(156f, 526f, 49f, 30f), Language.MHGDescr[51], string.Empty, new Vector2(195f, 478f), HintsAlpha[4].visibility * visibility);
		DrawingHint(new Rect(226f, 526f, 35f, 30f), Language.MHGDescr[52], string.Empty, new Vector2(249f, 478f), HintsAlpha[5].visibility * visibility);
		DrawingHint(new Rect(219f, 548f, 123f, 30f), Language.MHGDescr[53], Language.MHGDescr[54], new Vector2(320f, 482f), HintsAlpha[6].visibility * visibility);
		DrawingHint(new Rect(364f, 548f, 146f, 30f), Language.MHGDescr[55], string.Empty, new Vector2(364f, 482f), HintsAlpha[7].visibility * visibility);
		DrawingHint(new Rect(435f, 503f, 120f, 30f), Language.MHGDescr[56], string.Empty, new Vector2(547f, 482f), HintsAlpha[8].visibility * visibility);
		DrawingHint(new Rect(441f, 524f, 155f, 30f), Language.MHGDescr[57], string.Empty, new Vector2(585f, 482f), HintsAlpha[9].visibility * visibility);
		DrawingHint(new Rect(592f, 569f, 155f, 30f), Language.MHGDescr[58], string.Empty, new Vector2(593f, 464f), HintsAlpha[10].visibility * visibility);
		DrawingHint(new Rect(611f, 525f, 142f, 30f), Language.MHGDescr[59], string.Empty, new Vector2(616f, 478f), HintsAlpha[11].visibility * visibility);
		DrawingHint(new Rect(637f, 433f, 142f, 30f), Language.MHGDescr[60], Language.MHGDescr[61], new Vector2(623f, 440f), HintsAlpha[12].visibility * visibility);
		DrawingHint(new Rect(637f, 372f, 142f, 30f), Language.MHGDescr[62], Language.MHGDescr[63], new Vector2(621f, 380f), HintsAlpha[13].visibility * visibility);
		DrawingHint(new Rect(637f, 238f, 151f, 30f), Language.MHGDescr[64], string.Empty, new Vector2(621f, 246f), HintsAlpha[14].visibility * visibility);
		DrawingHint(new Rect(551f, 48f, 147f, 30f), Language.MHGDescr[65], Language.MHGDescr[66], new Vector2(551f, 118f), HintsAlpha[15].visibility * visibility);
		DrawingHint(new Rect(394f, 48f, 147f, 30f), Language.MHGDescr[67], Language.MHGDescr[68], new Vector2(403f, 118f), HintsAlpha[16].visibility * visibility);
		DrawingHint(new Rect(383f, 27f, 125f, 30f), Language.MHGDescr[69], string.Empty, new Vector2(386f, 233f), HintsAlpha[17].visibility * visibility);
		DrawingHint(new Rect(219f, 69f, 165f, 30f), Language.MHGDescr[70], Language.MHGDescr[71], new Vector2(361f, 286f), HintsAlpha[18].visibility * visibility);
		DrawingHint(new Rect(164f, 46f, 118f, 30f), Language.MHGDescr[72], string.Empty, new Vector2(187f, 125f), HintsAlpha[19].visibility * visibility);
		SetShowAlpha(20, invert: true);
	}

	private void HelpPage2()
	{
		if (tHelpImages[2] == null)
		{
			KrutilkaOnLoading();
			return;
		}
		DrawMainPicture(tHelpImages[2], mainPictureAlpha.visibility * visibility);
		DrawingHint(new Rect(10f, 151f, 134f, 30f), Language.MHGDescr[73], string.Empty, new Vector2(181f, 154f), HintsAlpha[0].visibility * visibility);
		DrawingHint(new Rect(10f, 183f, 104f, 30f), Language.MHGDescr[74], string.Empty, new Vector2(264f, 189f), HintsAlpha[1].visibility * visibility);
		DrawingHint(new Rect(10f, 216f, 121f, 30f), Language.MHGDescr[75], string.Empty, new Vector2(307f, 224f), HintsAlpha[2].visibility * visibility);
		DrawingHint(new Rect(10f, 242f, 114f, 30f), Language.MHGDescr[76], string.Empty, new Vector2(271f, 252f), HintsAlpha[3].visibility * visibility);
		DrawingHint(new Rect(10f, 284f, 96f, 30f), Language.MHGDescr[77], string.Empty, new Vector2(234f, 283f), HintsAlpha[4].visibility * visibility);
		DrawingHint(new Rect(635f, 446f, 121f, 30f), Language.MHGDescr[78], string.Empty, new Vector2(596f, 454f), HintsAlpha[5].visibility * visibility);
		DrawingHint(new Rect(635f, 279f, 152f, 30f), Language.MHGDescr[79], Language.MHGDescr[80], new Vector2(614f, 287f), HintsAlpha[6].visibility * visibility);
		DrawingHint(new Rect(635f, 217f, 152f, 30f), Language.MHGDescr[81], Language.MHGDescr[82], new Vector2(614f, 225f), HintsAlpha[7].visibility * visibility);
		DrawingHint(new Rect(604f, 51f, 128f, 30f), Language.MHGDescr[83], string.Empty, new Vector2(613f, 154f), HintsAlpha[8].visibility * visibility);
		DrawingHint(new Rect(435f, 51f, 146f, 30f), Language.MHGDescr[84], Language.MHGDescr[85], new Vector2(508f, 168f), HintsAlpha[9].visibility * visibility);
		SetShowAlpha(10, invert: true);
	}

	private async CW.Port.Routine downloadHelpImage(int iImageIndex, string sImageName)
	{
		CW.Port.WebRequest www = new CW.Port.WebRequest(WWWUtil.rootWWWNoExtension("img/help/" + sImageName));
		await www;
		if (www != null && www.error == null)
		{
			tHelpImages[iImageIndex] = www.texture;
			await CW.Port.Wait.Seconds(1f);
			www.Dispose();
			www = null;
		}
	}

	private void SetShowAlpha(int count = 0, bool invert = false)
	{
		if (!mainPictureAlpha.Showing && lastIndex == iTabIndex)
		{
			mainPictureAlpha.Show(0.2f, 0f);
		}
		if (!mainPictureAlpha.MaxVisible)
		{
			return;
		}
		if (!invert)
		{
			if (!MaxVisible)
			{
				return;
			}
			for (int i = 0; i < HintsAlpha.Length; i++)
			{
				if (i == 0)
				{
					if (!HintsAlpha[i].Showing && !HintsAlpha[i].MaxVisible)
					{
						HintsAlpha[i].Show(0.1f, 0f);
					}
				}
				else if (HintsAlpha[i - 1].visibility > 0.7f && !HintsAlpha[i].Showing && !HintsAlpha[i].MaxVisible)
				{
					HintsAlpha[i].Show(0.1f, 0f);
				}
			}
		}
		else
		{
			if (!MaxVisible)
			{
				return;
			}
			if (count >= HintsAlpha.Length || count == 0)
			{
				count = HintsAlpha.Length - 1;
			}
			for (int num = count; num > 0; num--)
			{
				if (num == count)
				{
					if (!HintsAlpha[num].Showing && !HintsAlpha[num].MaxVisible)
					{
						HintsAlpha[num].Show(0.1f, 0f);
					}
				}
				else if (HintsAlpha[num + 1].visibility > 0.7f && !HintsAlpha[num].Showing && !HintsAlpha[num].MaxVisible)
				{
					HintsAlpha[num].Show(0.1f, 0f);
				}
			}
		}
	}

	private void DrawingTab()
	{
		Vector2 pos = vTabVector;
		for (int i = 0; i < Language.MHGtabs.Length; i++)
		{
			if (i == iTabIndex)
			{
				ui.Picture(new Vector2(pos.x + 3f, pos.y + (float)(tab_buttons[0].height / 2)), tab_buttons[3]);
			}
			if (ui.Button(pos, (i != iTabIndex) ? tab_buttons[0] : tab_buttons[2], (i != iTabIndex) ? tab_buttons[1] : tab_buttons[2], tab_buttons[2], Language.MHGtabs[i], 12, (i != iTabIndex) ? "#000000" : "#ffffff").Clicked)
			{
				iTabIndex = i;
				if (lastIndex != iTabIndex)
				{
					HideTab();
				}
			}
			pos.Set(pos.x + (float)tab_buttons[0].width, pos.y);
		}
	}

	private void DrawingHint(Rect rHintRect, string summary, string description, Vector2 vLinetoPoint, float alpha = 1f)
	{
		ui.color = Colors.alpha(ui.color, alpha * visibility);
		Rect rect = new Rect(rHintRect.xMin, rHintRect.yMin, rHintRect.width, ui.CalcHeight(summary, rHintRect.width, gui.fontTahoma, iHintFontSize));
		Rect rect2 = ((description.Length >= 1) ? new Rect(rHintRect.xMin, rHintRect.yMin + rect.height - 5f, rHintRect.width, ui.CalcHeight(description, rHintRect.width, gui.fontTahoma, iHintFontSize)) : new Rect(rHintRect.xMin, rHintRect.yMin, 0f, 0f));
		Vector2 vector = default;
		Vector2 pos = default;
		ui.TextLabel(rect, summary, iHintFontSize, sHintSummaryColor);
		ui.TextLabel(rect2, description, iHintFontSize, sHintDescriptionColor);
		rHintRect.Set(rHintRect.xMin, rHintRect.yMin, rHintRect.width, rect.height + rect2.height);
		if (rHintRect.xMin <= vLinetoPoint.x && rHintRect.xMax <= vLinetoPoint.x && rHintRect.yMax <= vLinetoPoint.x && rHintRect.yMin <= vLinetoPoint.x)
		{
			if (vLinetoPoint.y - rHintRect.yMax > vLinetoPoint.x - rHintRect.xMax)
			{
				pos.Set(rHintRect.xMax, rHintRect.yMax);
				vector.Set(rHintRect.xMax, vLinetoPoint.y);
			}
			else
			{
				pos.Set(rHintRect.xMax, rHintRect.yMax);
				vector.Set(vLinetoPoint.x, rHintRect.yMax);
			}
		}
		if (rHintRect.xMin <= vLinetoPoint.x && rHintRect.xMax >= vLinetoPoint.x && rHintRect.yMax <= vLinetoPoint.y && rHintRect.yMin <= vLinetoPoint.y)
		{
			pos.Set(vLinetoPoint.x, rHintRect.yMax);
			vector.Set(vLinetoPoint.x, vLinetoPoint.y);
		}
		if (rHintRect.xMin >= vLinetoPoint.x && rHintRect.xMax >= vLinetoPoint.x && rHintRect.yMax <= vLinetoPoint.y && rHintRect.yMin <= vLinetoPoint.y)
		{
			if (vLinetoPoint.y - rHintRect.yMax > rHintRect.xMin - vLinetoPoint.x)
			{
				pos.Set(rHintRect.xMin, rHintRect.yMax);
				vector.Set(rHintRect.xMin, vLinetoPoint.y);
			}
			else
			{
				pos.Set(rHintRect.xMin, rHintRect.yMax);
				vector.Set(vLinetoPoint.x, rHintRect.yMax);
			}
		}
		if (rHintRect.xMin >= vLinetoPoint.x && rHintRect.xMax >= vLinetoPoint.x && rHintRect.yMax >= vLinetoPoint.y && rHintRect.yMin <= vLinetoPoint.y)
		{
			pos.Set(rHintRect.xMin, vLinetoPoint.y);
			vector.Set(vLinetoPoint.x, vLinetoPoint.y);
		}
		if (rHintRect.xMin >= vLinetoPoint.x && rHintRect.xMax >= vLinetoPoint.x && rHintRect.yMax >= vLinetoPoint.y && rHintRect.yMin >= vLinetoPoint.y)
		{
			if (rHintRect.yMin - vLinetoPoint.y > rHintRect.xMin - vLinetoPoint.x)
			{
				pos.Set(rHintRect.xMin, rHintRect.yMin);
				vector.Set(rHintRect.xMin, vLinetoPoint.y);
			}
			else
			{
				pos.Set(rHintRect.xMin, rHintRect.yMin);
				vector.Set(vLinetoPoint.x, rHintRect.yMin);
			}
		}
		if (rHintRect.xMin <= vLinetoPoint.x && rHintRect.xMax >= vLinetoPoint.x && rHintRect.yMax >= vLinetoPoint.y && rHintRect.yMin >= vLinetoPoint.y)
		{
			pos.Set(vLinetoPoint.x, rHintRect.yMin);
			vector.Set(vLinetoPoint.x, vLinetoPoint.y);
		}
		if (rHintRect.xMin <= vLinetoPoint.x && rHintRect.xMax <= vLinetoPoint.x && rHintRect.yMax >= vLinetoPoint.y && rHintRect.yMin >= vLinetoPoint.y)
		{
			if (rHintRect.yMin - vLinetoPoint.y > vLinetoPoint.x - rHintRect.xMax)
			{
				pos.Set(rHintRect.xMax, rHintRect.yMin);
				vector.Set(rHintRect.xMax, vLinetoPoint.y);
			}
			else
			{
				pos.Set(rHintRect.xMax, rHintRect.yMin);
				vector.Set(vLinetoPoint.x, rHintRect.yMin);
			}
		}
		if (rHintRect.xMin <= vLinetoPoint.x && rHintRect.xMax <= vLinetoPoint.x && rHintRect.yMax >= vLinetoPoint.y && rHintRect.yMin <= vLinetoPoint.y)
		{
			pos.Set(rHintRect.xMax, vLinetoPoint.y);
			vector.Set(vLinetoPoint.x, vLinetoPoint.y);
		}
		ui.PictureSized(pos, line, new Vector2(vector.x - pos.x + 1f, vector.y - pos.y + 1f));
		ui.color = Colors.alpha(ui.color, visibility);
	}

	private void DrawMainPicture(Texture2D picture, float pictureAlpha)
	{
		ui.color = Colors.alpha(ui.color, pictureAlpha * visibility);
		ui.PictureCentered(new Vector2(Width / 2, Height / 2), picture, new Vector2(1f, 1f));
		ui.color = Colors.alpha(ui.color, visibility);
	}

	private bool KrutilkaOnLoading()
	{
		float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.RotateGUI(angle, new Vector2(rect.center.x, rect.center.y));
		ui.Picture(new Vector2(rect.center.x - (float)(gui.settings_window[9].width / 2), rect.center.y - (float)(gui.settings_window[9].height / 2)), gui.settings_window[9]);
		ui.RotateGUI(0f, Vector2.zero);
		return false;
	}

	public override void MainInitialize()
	{
		for (int i = 0; i < HintsAlpha.Length; i++)
		{
			HintsAlpha[i] = new Alpha();
		}
		for (int j = 0; j < tHelpImages.Length; j++)
		{
			tHelpImages[j] = null;
		}
		isRendering = true;
		base.MainInitialize();
	}

	public override void OnInitialized()
	{
	}

	public override void OnDestroy()
	{
	}

	public override void Clear()
	{
		base.Clear();
	}

	public override void Register()
	{
		EventFactory.Register("ShowMainHelpGUI", this);
		EventFactory.Register("HideMainHelpGUI", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = Colors.alpha(Color.white, 0.9f * visibility);
		ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		ui.color = Colors.alpha(ui.color, visibility);
		Rect rect = ((!(CVars.realm == "mailru") && !(CVars.realm == "ok") && !(CVars.realm == "fb")) ? new Rect((CW.Port.Display.width - gui.Width) / 2, (CW.Port.Display.height - gui.Height) / 2, Width, Height) : new Rect((CW.Port.Display.width + 30 - gui.Width) / 2, (CW.Port.Display.height - gui.Height) / 2, Width, Height));
		ui.BeginGroup(rect, windowID != gui.FocusedWindow);
		ExitWindowButton();
		ui.TextField(new Rect(0f, 0f, 100f, 20f), Language.MHGHelp, 16, "#ffffff", TextAnchor.UpperCenter);
		DrawingTab();
		if (!mainPictureAlpha.Visible)
		{
			lastIndex = iTabIndex;
		}
		switch (lastIndex)
		{
		case 0:
			HelpPage0();
			break;
		case 1:
			HelpPage1();
			break;
		case 2:
			HelpPage2();
			break;
		case 3:
			HelpPage3();
			break;
		default:
			HelpPage0();
			break;
		}
		ui.EndGroup();
	}
}
