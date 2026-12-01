using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/RouletteGUI")]
[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal class RouletteGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public static RouletteGUI I;

	private int prizeIndex;

	public float angle;

	public float StartPosition;

	public float StopPosition;

	private float distance;

	public float rotate;

	private bool isStarted;

	private bool isResult;

	private bool noTries;

	private bool requestSended;

	public AudioClip OnRollSound;

	public AudioClip OnWinSound;

	public AudioClip OnFailSound;

	public AudioClip OnBDSound;

	public PrizeType Type;

	public Texture2D BackGround;

	public Texture2D Roulette_Weapons;

	public Texture2D Roulette_Skills;

	public Texture2D Roulette_SP;

	public Texture2D Roulette_GP;

	public Texture2D Roulette_CR;

	public Texture2D Roulette_Pointer;

	public Texture2D Roulette_SpecBD;

	public Texture2D Roulette_Camo;

	public Texture2D Roulette_Camo_Border;

	public Texture2D MpIcon;

	public Texture2D MpIconBig;

	public Texture2D GpDiscountIcon;

	public Texture2D GpDiscountIconBig;

	public UiStyle LabelWhiteDINC;

	public UiStyle LabelWhiteKorataki;

	public UiStyle LabelWhiteKorataki20;

	public UiStyle LabelGray;

	public UiStyle LableWhite;

	public UiStyle LabelRed;

	public UiStyle RollButtonStyle;

	public UiStyle AddTryButtonStyle;

	public float[] TiltAngle;

	public Rect[] Position;

	private string prizeText = string.Empty;

	private Texture2D prizeTexture;

	private Texture2D skillTexture;

	private Texture2D _weaponTexture;

	private PrizeType[] aTypes = new PrizeType[12]
	{
		PrizeType.cr,
		PrizeType.sp,
		PrizeType.gp,
		PrizeType.cr,
		PrizeType.plusone,
		PrizeType.skill,
		PrizeType.mp,
		PrizeType.special,
		PrizeType.gp,
		PrizeType.weapon,
		PrizeType.gpDiscount,
		PrizeType.camo
	};

	private PrizeType[] aTypesVanilla = new PrizeType[12]
	{
		PrizeType.cr,
		PrizeType.mp,
		PrizeType.gp,
		PrizeType.cr,
		PrizeType.plusone,
		PrizeType.skill,
		PrizeType.mp,
		PrizeType.special,
		PrizeType.gp,
		PrizeType.weapon,
		PrizeType.gpDiscount,
		PrizeType.camo
	};

	private readonly int[] skillPrize = new int[18]
	{
		12, 52, 72, 124, 130, 132, 133, 137, 139, 140,
		141, 142, 143, 144, 145, 147, 150, 151
	};

	private int[] iArr;

	public static string Result = string.Empty;

	private int index;

	private int prevIndex = -1;

	private int weaponID;

	private int camoID;

	private int skillID;

	private string bdStr = string.Empty;

	public override Rect Rect => new Rect((float)(CW.Port.Display.width - 800) * 0.5f, (float)(CW.Port.Display.height - 600) * 0.5f, 800f, 600f);

	private Vector2 Pivot => new Vector2(Rect.width * 0.5f, Rect.height * 0.5f);

	private void RndStartPosition()
	{
		int[] array = new int[12];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = i * 30;
		}
		StartPosition = array[CW.Port.Random.Range(0, array.Length)];
		angle = StartPosition;
	}

	private void RndStopPosition(string s)
	{
		int[] array = new int[12];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = i * 30;
		}
		switch (s)
		{
		case "cr-3":
			StopPosition = array[0];
			return;
		case "sp-0":
			StopPosition = array[1];
			return;
		case "gp-1":
			StopPosition = array[2];
			return;
		case "cr-0":
			StopPosition = array[3];
			return;
		case "plusone-0":
			StopPosition = array[4];
			return;
		}
		if (s.Contains("skill"))
		{
			StopPosition = array[5];
			skillID = Convert.ToInt32(s.Substring(6));
			skillTexture = CarrierGUI.I.Class_skills[Convert.ToInt32(s.Substring(6))];
			return;
		}
		switch (s)
		{
		case "cr-1":
			StopPosition = array[6];
			return;
		case "blackDivision-0":
			StopPosition = array[7];
			bdStr = Globals.I.RouletteInfo.amountBD.ToString();
			return;
		case "gp-0":
			StopPosition = array[8];
			return;
		}
		if (s.Contains("weapon"))
		{
			StopPosition = array[9];
			weaponID = Convert.ToInt32(s.Substring(7));
			_weaponTexture = MainGUI.Instance.weapon_unlocked[Convert.ToInt32(s.Substring(7))];
		}
		else if (s == "cr-2")
		{
			StopPosition = array[10];
		}
		else if (s.Contains("camo"))
		{
			StopPosition = array[11];
			weaponID = Convert.ToInt32(s.Split('-')[2]);
			camoID = Convert.ToInt32(s.Split('-')[1]);
			_weaponTexture = MainGUI.Instance.weapon_unlocked[Convert.ToInt32(s.Split('-')[2])];
		}
	}

	private void RotatePointer()
	{
		ui.GuiRotateAroundPivot(angle, new Vector2(Rect.width * 0.5f, Rect.height * 0.5f));
		ui.GuiBeginGroup(new Rect(0f, 0f, Rect.width, Rect.height));
		ui.DrawTexture(new Rect(114f, 106f, Roulette_Pointer.width, Roulette_Pointer.height), Roulette_Pointer);
		ui.GuiEndGroup();
		ui.GuiRotateAroundPivot(0f - angle, new Vector2(Rect.width * 0.5f, Rect.height * 0.5f));
	}

	private void SetPointer()
	{
		distance = 360f * rotate;
		if (!(angle < 360f))
		{
			StartPosition = (angle -= 360 * ((int)angle / 360));
		}
	}

	private void Roll(float _start, float _stop, float _distance, float _velocity)
	{
		if (angle >= _distance + _stop - 0.2f)
		{
			angle = Godot.Mathf.Ceil(_distance + _stop);
			isStarted = false;
			isResult = true;
			Audio.Play((ChangeType() != PrizeType.special) ? OnWinSound : OnBDSound);
		}
		else
		{
			angle += _velocity * CW.Port.GameTime.deltaTime;
		}
	}

	private float Velocity()
	{
		return Mathf.Max(distance + StopPosition - angle, 20f);
	}

	private PrizeType ChangeType()
	{
		PrizeType[] array = ((!CVars.IsVanilla) ? aTypes : aTypesVanilla);
		if (isResult)
		{
			index = (int)StopPosition / 30;
		}
		else if (!isStarted)
		{
			if (angle < 360f)
			{
				index = (int)StartPosition / 30;
			}
		}
		else
		{
			index = ((!(angle < 360f)) ? ((int)(angle - (float)(360 * ((int)angle / 360))) / 30) : ((int)angle / 30)) + 1;
			if (index >= array.Length)
			{
				index = 0;
			}
			if (prevIndex != index)
			{
				prevIndex = index;
				Audio.Play(OnRollSound);
				if (Velocity() > 180f)
				{
					_weaponTexture = MainGUI.Instance.weapon_unlocked[CW.Port.Random.Range(1, MainGUI.Instance.weapon_unlocked.Length - 1)];
					skillTexture = CarrierGUI.I.Class_skills[skillPrize[CW.Port.Random.Range(0, skillPrize.Length - 1)]];
				}
				else
				{
					if (weaponID > 0)
					{
						_weaponTexture = MainGUI.Instance.weapon_unlocked[weaponID];
					}
					if (skillID > 0)
					{
						skillTexture = CarrierGUI.I.Class_skills[skillID];
					}
				}
			}
		}
		prizeIndex = index;
		return array[index];
	}

	private void DrawPrize(PrizeType type)
	{
		if (noTries)
		{
			ui.Label(new Rect(0f, 260f, Rect.width, 20f), Language.RouletteTriesEnded.ToUpper(), LabelRed);
			ui.Label(new Rect((Rect.width - 170f) * 0.5f, 290f, 170f, 20f), Language.RouletteWaitOrBuy, LabelGray);
			return;
		}
		switch (type)
		{
		case PrizeType.camo:
		{
			MasteringMod modById = ModsStorage.Instance().GetModById(camoID);
			Texture2D texture2D = ((modById != null) ? modById.BigIcon : Roulette_Camo);
			if (isResult)
			{
				string text = Main.UserInfo.weaponsStates[weaponID].CurrentWeapon.ShortName.ToUpper();
				ui.Label(new Rect(0f, 210f, Rect.width, 20f), Language.RouletteCamo, LabelGray);
				ui.Label(new Rect(0f, 230f, Rect.width, 20f), Language.For + " " + text, LableWhite);
				if (modById != null)
				{
					UiStyle gUIStyle = new UiStyle(LableWhite);
					gUIStyle.alignment = TextAnchor.MiddleLeft;
					UiStyle gUIStyle2 = gUIStyle;
					ui.Label(new Rect(Rect.width * 0.5f + 10f, 340f, Rect.width, 20f), modById.ShortName, gUIStyle2);
					gUIStyle2.fontSize = 14;
					string text2 = modById.Rarity.ToString();
					gUIStyle2.normal.textColor = Helpers.HexToColor(RarityColors.Colors[text2.ToLower()].ToString().Substring(1));
					ui.Label(new Rect(Rect.width * 0.5f + 10f, 360f, Rect.width, 20f), text2, gUIStyle2);
				}
				if ((bool)texture2D)
				{
					Rect position = new Rect(Rect.width * 0.5f - (float)texture2D.width, (Rect.height - (float)texture2D.height) * 0.5f + 60f, texture2D.width, texture2D.height);
					ui.DrawTexture(position, texture2D);
					ui.DrawTexture(new Rect(position.x - 41f, position.y - 42f, Roulette_Camo_Border.width, Roulette_Camo_Border.height), Roulette_Camo_Border);
				}
				if ((bool)_weaponTexture)
				{
					Rect position2 = new Rect((Rect.width - (float)_weaponTexture.width) * 0.5f, (Rect.height - (float)_weaponTexture.height) * 0.5f - 10f, _weaponTexture.width, _weaponTexture.height);
					ui.DrawTexture(position2, _weaponTexture);
				}
			}
			else
			{
				Rect position3 = new Rect((Rect.width - (float)Roulette_Camo.width) * 0.5f, (Rect.height - (float)Roulette_Camo.height) * 0.5f, Roulette_Camo.width, Roulette_Camo.height);
				ui.DrawTexture(position3, Roulette_Camo);
			}
			return;
		}
		case PrizeType.skill:
			if (isResult)
			{
				string text4 = Main.UserInfo.skillsInfos[skillID].name.ToUpper();
				ui.Label(new Rect(0f, 240f, Rect.width, 20f), Language.RouletteWinSkill, LabelGray);
				ui.Label(new Rect(0f, 340f, Rect.width, 20f), text4 + " <color=#727272>" + Language.For.ToUpper() + " " + Globals.I.RouletteInfo.SkillRentTerm + Language.Hours + "</color>", LableWhite);
			}
			ui.DrawTexture(new Rect((Rect.width - (float)skillTexture.width) * 0.5f, (Rect.height - (float)skillTexture.height) * 0.5f, skillTexture.width, skillTexture.height), skillTexture);
			return;
		case PrizeType.weapon:
			if (isResult)
			{
				string text3 = Main.UserInfo.weaponsStates[weaponID].CurrentWeapon.ShortName.ToUpper();
				ui.Label(new Rect(0f, 240f, Rect.width, 20f), Language.RouletteWinWeapon, LabelGray);
				ui.Label(new Rect(0f, 340f, Rect.width, 20f), text3 + " <color=#727272>" + Language.For.ToUpper() + " " + Globals.I.RouletteInfo.WeaponRentTerm + Language.Hours + "</color>", LableWhite);
			}
			if ((bool)_weaponTexture)
			{
				ui.DrawTexture(new Rect((Rect.width - (float)_weaponTexture.width) * 0.5f, (Rect.height - (float)_weaponTexture.height) * 0.5f, _weaponTexture.width, _weaponTexture.height), _weaponTexture);
			}
			return;
		case PrizeType.special:
			ui.DrawTexture(new Rect((Rect.width - (float)Roulette_SpecBD.width) * 0.5f, (!isResult) ? ((Rect.height - (float)Roulette_SpecBD.height) * 0.5f) : 200f, Roulette_SpecBD.width, Roulette_SpecBD.height), Roulette_SpecBD);
			if (isResult)
			{
				if (Globals.I.RouletteInfo.BDCurrency == 2)
				{
					prizeTexture = Roulette_GP;
				}
				else
				{
					prizeTexture = Roulette_CR;
				}
				ui.Label(new Rect(0f, 260f, Rect.width, 20f), Language.RouletteWinSpecial, LabelGray);
				ui.Label(new Rect(0f, 280f, Rect.width, 40f), Helpers.SeparateNumericString(bdStr), LabelWhiteKorataki20);
				ui.DrawTexture(new Rect((Rect.width - (float)prizeTexture.width) * 0.5f, 320f, prizeTexture.width, prizeTexture.height), prizeTexture);
			}
			return;
		case PrizeType.cr:
		{
			int num = ((Main.UserInfo.currentLevel <= 0) ? 1 : Main.UserInfo.currentLevel);
			prizeTexture = Roulette_CR;
			prizeText = (iArr[prizeIndex] * num).ToString();
			break;
		}
		case PrizeType.gp:
			prizeTexture = Roulette_GP;
			prizeText = iArr[prizeIndex].ToString();
			break;
		case PrizeType.sp:
			prizeTexture = Roulette_SP;
			prizeText = Globals.I.RouletteInfo.amountSP.ToString();
			break;
		case PrizeType.plusone:
			prizeTexture = MainGUI.Instance.RouletteIcon;
			prizeText = "1";
			break;
		case PrizeType.mp:
			prizeTexture = MpIconBig;
			prizeText = "1";
			break;
		case PrizeType.gpDiscount:
			prizeTexture = GpDiscountIconBig;
			break;
		}
		if (isResult && type != PrizeType.gpDiscount)
		{
			ui.Label(new Rect(0f, 260f, Rect.width, 20f), Language.RouletteWin, LabelGray);
			if (Main.UserInfo.WonAttempt)
			{
				Main.UserInfo.WonAttempt = false;
				Main.UserInfo.Attempts++;
			}
		}
		if (type == PrizeType.gpDiscount)
		{
			if (isResult)
			{
				bool wordWrap = LableWhite.wordWrap;
				LableWhite.wordWrap = true;
				string text5 = Language.RouletteDiscount1 + " " + SingletoneComponent<Globals>.Instance.GpDiscountTime + " " + Language.Hours;
				ui.Label(new Rect(0f, 200f, Rect.width, 18f), Helpers.ColoredText(text5, "#757575"), LableWhite);
				text5 = Language.RouletteDiscount2Part1 + "<color=#dbb411> +" + SingletoneComponent<Globals>.Instance.GpDiscount + "%</color> " + Language.RouletteDiscount2Part2;
				ui.Label(new Rect((Rect.width - 220f) / 2f, 230f, 220f, 36f), text5, LableWhite);
				int seconds = Main.UserInfo.PersonaBankDiscount.DiscountEnds - HtmlLayer.serverUtc;
				text5 = Language.RouletteDiscount3Part1.ToUpper() + " <color=#757575>" + MainGUI.Instance.SecondsToStringHHHMMSS(seconds) + "</color> " + Language.RouletteDiscount3Part2.ToUpper();
				int fontSize = LableWhite.fontSize;
				LableWhite.fontSize = 14;
				ui.Label(new Rect((Rect.width - 200f) / 2f, 378f, 200f, 36f), text5, LableWhite);
				LableWhite.fontSize = fontSize;
				LableWhite.wordWrap = wordWrap;
			}
			if ((bool)prizeTexture)
			{
				ui.DrawTexture(new Rect((Rect.width - (float)prizeTexture.width) * 0.5f, (Rect.height - (float)prizeTexture.height) * 0.5f + 20f, prizeTexture.width, prizeTexture.height), prizeTexture);
			}
		}
		else
		{
			ui.Label(new Rect(-3f, 280f, Rect.width, 40f), Helpers.SeparateNumericString(prizeText), LabelWhiteKorataki20);
			if ((bool)prizeTexture)
			{
				ui.DrawTexture(new Rect((Rect.width - (float)prizeTexture.width) * 0.5f, 320f, prizeTexture.width, prizeTexture.height), prizeTexture);
			}
		}
	}

	private void DrawRoulette()
	{
		if (Main.UserInfo.Attempts > 0)
		{
			noTries = false;
		}
		string text = "3eb4ff";
		if (Main.UserInfo.Attempts == 0)
		{
			text = "d10000";
		}
		string text2 = "<color=#" + text + "><size=20>" + Main.UserInfo.Attempts + "</size></color>";
		ui.DrawTexture(new Rect(0f, 0f, Rect.xMax, Rect.yMax), MainGUI.Instance.black);
		ui.Label(new Rect(10f, 5f, 100f, 20f), Language.Roulette.ToUpper(), LabelWhiteDINC);
		ui.Label(new Rect(0f, 5f, Rect.width, 20f), Language.RouletteDescription, LabelGray);
		ui.Label(new Rect(0f, 35f, 800f, 20f), Language.RouleteTriesLeft.ToUpper() + ": " + text2, LabelWhiteKorataki);
		ui.Label(new Rect(610f, 35f, 300f, 20f), "<size=14>" + Language.RouletteTriesAdd.ToUpper() + "</size>", LabelWhiteDINC);
		RotatePointer();
		if (isStarted)
		{
			Roll(StartPosition, StopPosition, distance, Velocity());
		}
		ui.DrawTexture(new Rect((Rect.width - (float)BackGround.width) * 0.5f, (Rect.height - (float)BackGround.height) * 0.5f, BackGround.width, BackGround.height), BackGround);
		if (CVars.IsVanilla)
		{
			ui.DrawTexture(new Rect(230f, 135f, (float)MpIconBig.width * 0.75f, (float)MpIconBig.height * 0.75f), MpIconBig);
		}
		else
		{
			ui.DrawTexture(new Rect(240f, 140f, Roulette_SP.width, Roulette_SP.height), Roulette_SP);
		}
		ui.DrawTexture(new Rect(332f, 90f, Roulette_GP.width, Roulette_GP.height), Roulette_GP);
		ui.DrawTexture(new Rect(435f, 475f, Roulette_GP.width, Roulette_GP.height), Roulette_GP);
		ui.DrawTexture(new Rect(430f, 90f, Roulette_CR.width, Roulette_CR.height), Roulette_CR);
		ui.DrawTexture(new Rect(560f, 330f, (float)MpIconBig.width * 0.75f, (float)MpIconBig.height * 0.75f), MpIconBig);
		ui.DrawTexture(new Rect(227f, 412f, GpDiscountIcon.width, GpDiscountIcon.height), GpDiscountIcon);
		ui.DrawTexture(new Rect(188f, 228f, Roulette_CR.width, Roulette_CR.height), Roulette_CR);
		ui.DrawTexture(new Rect(532f, 150f, MainGUI.Instance.RouletteIcon.width, MainGUI.Instance.RouletteIcon.height), MainGUI.Instance.RouletteIcon);
		ui.DrawTexture(new Rect(568f, 232f, Roulette_Skills.width, Roulette_Skills.height), Roulette_Skills);
		ui.DrawTexture(new Rect(307f, 468f, Roulette_Weapons.width, Roulette_Weapons.height), Roulette_Weapons);
		UiState.enabled = !isStarted && !requestSended && !PopupGUI.IsAnyPopupShow;
		if (ui.Button(new Rect((Rect.width - (float)RollButtonStyle.normal.background.width) * 0.5f, 545f, RollButtonStyle.normal.background.width, RollButtonStyle.normal.background.height), Language.RouletteRoll.ToUpper(), RollButtonStyle))
		{
			if (Main.UserInfo.Attempts > 0)
			{
				Main.AddDatabaseRequestCallBack<RouletteGetPrize>(() =>
				{
					RndStopPosition(Result);
					isStarted = true;
					requestSended = false;
					Main.UserInfo.Attempts--;
				}, () =>
				{
					isStarted = false;
					requestSended = false;
				}, new object[0]);
				SetPointer();
				isResult = false;
				requestSended = true;
			}
			else
			{
				noTries = true;
			}
		}
		if (ui.Button(new Rect(570f, 34f, AddTryButtonStyle.normal.background.width, AddTryButtonStyle.normal.background.height), string.Empty, AddTryButtonStyle))
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.BuyAttempt, Language.RoulettePopupHeader, string.Empty, PopupState.buyAttempt, isError: false, Closable: true, string.Empty, string.Empty));
		}
		if (ui.Button(new Rect(Rect.width - (float)CWGUI.p.closeButton.normal.background.width, 0f, CWGUI.p.closeButton.normal.background.width, CWGUI.p.closeButton.normal.background.height), string.Empty, CWGUI.p.closeButton))
		{
			Hide();
		}
		UiState.enabled = true;
	}

	private void DrawInnerLabel(float[] angle, Rect[] rect)
	{
		int fontSize = LabelGray.fontSize;
		LabelGray.fontSize = 15;
		int num = ((Main.UserInfo.currentLevel <= 0) ? 1 : Main.UserInfo.currentLevel);
		ui.GuiRotateAroundPivot(angle[0], Pivot);
		ui.Label(rect[0], Helpers.SeparateNumericString((Globals.I.RouletteInfo.amountCR[0] * num).ToString()) + " CR", LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[0], Pivot);
		ui.GuiRotateAroundPivot(angle[1], Pivot);
		ui.Label(rect[1], Language.RouletteSkill, LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[1], Pivot);
		ui.GuiRotateAroundPivot(angle[2], Pivot);
		ui.Label(rect[2], Helpers.SeparateNumericString(Globals.I.RouletteInfo.amountMP[0].ToString()) + " MP", LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[2], Pivot);
		ui.GuiRotateAroundPivot(angle[3], Pivot);
		ui.Label(rect[3], Helpers.SeparateNumericString(Globals.I.RouletteInfo.amountGP[0].ToString()) + " GP", LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[3], Pivot);
		ui.GuiRotateAroundPivot(angle[4], Pivot);
		ui.Label(rect[4], Language.RouletteWeapon, LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[4], Pivot);
		ui.GuiRotateAroundPivot(angle[5], Pivot);
		ui.Label(rect[5], Helpers.ColoredText("GP BONUS", "#dbb411"), LableWhite);
		ui.GuiRotateAroundPivot(0f - angle[5], Pivot);
		ui.GuiRotateAroundPivot(angle[6], Pivot);
		ui.Label(rect[6], Helpers.SeparateNumericString((Globals.I.RouletteInfo.amountCR[1] * num).ToString()) + " CR", LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[6], Pivot);
		ui.GuiRotateAroundPivot(angle[7], Pivot);
		if (CVars.IsVanilla)
		{
			ui.Label(rect[7], Helpers.SeparateNumericString(Globals.I.RouletteInfo.amountMP[1].ToString()) + " MP", LabelGray);
		}
		else
		{
			ui.Label(rect[7], Globals.I.RouletteInfo.amountSP + " SP", LabelGray);
		}
		ui.GuiRotateAroundPivot(0f - angle[7], Pivot);
		ui.GuiRotateAroundPivot(angle[8], Pivot);
		ui.Label(rect[8], Helpers.SeparateNumericString(Globals.I.RouletteInfo.amountGP[1].ToString()) + " GP", LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[8], Pivot);
		ui.GuiRotateAroundPivot(angle[9], Pivot);
		ui.Label(rect[9], Language.RouletteOneAttempt.ToUpper(), LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[9], Pivot);
		ui.GuiRotateAroundPivot(angle[10], Pivot);
		ui.Label(rect[10], Language.RouletteCamouflage.ToUpper(), LabelGray);
		ui.GuiRotateAroundPivot(0f - angle[10], Pivot);
		LabelGray.fontSize = fontSize;
	}

	[Obfuscation(Exclude = true)]
	private void ShowRoulette(object obj)
	{
		Show(0.5f, 0f);
		isResult = false;
		_weaponTexture = MainGUI.Instance.weapon_unlocked[CW.Port.Random.Range(1, MainGUI.Instance.weapon_unlocked.Length - 1)];
		skillTexture = CarrierGUI.I.Class_skills[skillPrize[CW.Port.Random.Range(0, skillPrize.Length - 1)]];
		iArr = new int[12]
		{
			Globals.I.RouletteInfo.amountCR[1],
			Globals.I.RouletteInfo.amountMP[1],
			Globals.I.RouletteInfo.amountGP[1],
			Globals.I.RouletteInfo.amountCR[0],
			0,
			0,
			Globals.I.RouletteInfo.amountMP[0],
			0,
			Globals.I.RouletteInfo.amountGP[0],
			0,
			0,
			0
		};
	}

	[Obfuscation(Exclude = true)]
	private void HideRoulette(object obj)
	{
		Hide();
	}

	public override void Register()
	{
		EventFactory.Register("ShowRoulette", this);
		EventFactory.Register("HideRoulette", this);
	}

	public override void MainInitialize()
	{
		isRendering = true;
		I = this;
		base.MainInitialize();
		RndStartPosition();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.color = Colors.alpha(Color.white, visibility);
		ui.PictureSized(new Vector2(0f, 0f), gui.black, new Vector2(CW.Port.Display.width, CW.Port.Display.height));
		ui.color = Colors.alpha(ui.color, visibility);
		ui.GuiBeginGroup(Rect);
		DrawRoulette();
		DrawInnerLabel(TiltAngle, Position);
		DrawPrize(ChangeType());
		ui.GuiEndGroup();
	}
}
