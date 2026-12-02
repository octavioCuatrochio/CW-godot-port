using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/MatchResultGUI")]
internal class MatchResultGUI : Form, CW.UI.INativeDraw
{
	private readonly List<MatchResultPlayerData> _bearList = new List<MatchResultPlayerData>();

	private readonly List<MatchResultPlayerData> _usecList = new List<MatchResultPlayerData>();

	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public Texture2D avatar;

	public Texture2D[] result_window;

	public Texture2D[] resultKillStreaks;

	public AudioClip expTickSound;

	public AudioClip matchEndSound;

	[HideInInspector]
	public Vector2 scrollPos = Vector2.zero;

	private float showXP1;

	private float showXP2;

	private MatchResultData results;

	private int autoChangeTab = 1;

	private MatchResultTab TabSelected;

	private Alpha overallA = new Alpha();

	private Alpha yoursA = new Alpha();

	private Alpha firstPlayerA = new Alpha();

	private Texture2D originAvatar;

	private Texture2D wwwTexture;

	private async CW.Port.Routine DownloadAvatar()
	{
		string bestPlayerPhoto = results.bestPlayer.playerInfo.socialInfo.photo;
		if (string.IsNullOrEmpty(bestPlayerPhoto))
		{
			return;
		}
		CW.Port.WebRequest www = new CW.Port.WebRequest(bestPlayerPhoto);
		await www;
		if (www.error != null)
		{
			return;
		}
		if ((bool)wwwTexture)
		{
			CW.Port.Object.DestroyImmediate(wwwTexture);
			wwwTexture = null;
		}
		if ((bool)www.texture)
		{
			if (!originAvatar)
			{
				originAvatar = avatar;
			}
			wwwTexture = www.texture;
			avatar = wwwTexture;
		}
		www.Dispose();
	}

	[Obfuscation(Exclude = true)]
	private void ShowMatchEndResult(object obj)
	{
		Clear();
		autoChangeTab = 1;
		results = new MatchResultData();
		results.Read(ArrayUtility.FromJSON((obj as object[])[0] as string, string.Empty));
		List<MatchResultPlayerData> list = new List<MatchResultPlayerData>(results.players);
		list.Sort(SortPlayers);
		results.players = list.ToArray();
		showXP1 = 0f;
		showXP2 = 0f;
		if (audio == null)
		{
			gameObject.AddComponent<AudioSource>();
		}
		Show(0.5f, 0f);
		TabSelected = MatchResultTab.tab_overall;
		overallA.Show(0.5f, 0f);
		CW.Port.Routine.Start(this, DownloadAvatar());
		Audio.Play(matchEndSound);
		WatchlistManager.AddOnce = false;
		WatchlistManager.FirstAddOnce = false;
	}

	private int GetContractProgres(int i)
	{
		int result = 0;
		switch (i)
		{
		case 0:
			result = Main.UserInfo.contractsInfo.CurrentEasyCount * 100 / Main.UserInfo.contractsInfo.CurrentEasy.task_counter;
			break;
		case 1:
			result = Main.UserInfo.contractsInfo.CurrentNormalCount * 100 / Main.UserInfo.contractsInfo.CurrentNormal.task_counter;
			break;
		case 2:
			result = Main.UserInfo.contractsInfo.CurrentHardCount * 100 / Main.UserInfo.contractsInfo.CurrentHard.task_counter;
			break;
		}
		return result;
	}

	private void DrawPlayer(Vector2 pos, MatchResultPlayerData player, int i = 0)
	{
		ui.Picture(new Vector2(pos.x, pos.y), result_window[9]);
		if (player.clanTag.Length > 0)
		{
			ui.TextField(new Rect(pos.x + 90f, pos.y - 2f, 200f, 28f), player.clanTag, 20, "#d40000", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(pos.x + 90f + ui.CalcWidth(player.clanTag, gui.fontDNC57, 20), pos.y - 2f, 200f, 28f), player.nick, 20, player.nickColor, TextAnchor.MiddleLeft);
		}
		else
		{
			ui.TextField(new Rect(pos.x + 90f, pos.y - 2f, 200f, 28f), player.nick, 20, player.nickColor, TextAnchor.MiddleLeft);
		}
		ui.TextFieldfloat(new Rect(pos.x + -13f, pos.y + 6f, 80f, 28f), i + 1, 20, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.TextField(new Rect(pos.x + 100f, pos.y + 15f, 200f, 28f), player.socialInfo.firstName + " " + player.socialInfo.lastName, 15, "#999999");
		ui.Picture(new Vector2(pos.x + 58f, pos.y), gui.rank_icon[player.level]);
		ui.TextFieldfloat(new Rect(pos.x + 254f, pos.y + 6f, 80f, 28f), player.expa, 20, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.TextFieldfloat(new Rect(pos.x + 335f, pos.y + 6f, 80f, 28f), player.killCount, 20, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.TextFieldfloat(new Rect(pos.x + 400f, pos.y + 6f, 80f, 28f), player.deathCount, 20, "#FFFFFF", TextAnchor.MiddleCenter);
		ui.TextField(new Rect(pos.x + 452f, pos.y + 6f, 80f, 28f), player.kd_string, 20, "#FFFFFF", TextAnchor.MiddleCenter);
		if (ui.VoteWidget(new Vector2(pos.x + 530f, pos.y + 6f), player.userID, player.reputation, i))
		{
			Peer.ClientGame.LocalPlayer.MessageVoitingFor(player.nick);
			autoChangeTab = -1;
		}
	}

	private void ShowPlayerInfo(Alpha alpha, MatchResultData data, ref float showXP)
	{
		UnityDictionarySI unityDictionarySI = new UnityDictionarySI();
		ui.color = new Color(1f, 1f, 1f, alpha.visibility);
		ui.BeginGroup(new Rect(10f, 15f, result_window[0].width, result_window[0].height));
		float num = 50f;
		float num2 = 0f;
		float num3 = data.newXP - ((!data.teamWin) ? 0f : CVars.g_teamWinBonus) - data.oldXP;
		unityDictionarySI[Language.MatchExp] = (int)num3;
		if (data.teamWin)
		{
			unityDictionarySI[Language.TeamWin] = (int)CVars.g_teamWinBonus;
		}
		if (TabSelected == MatchResultTab.tab_yours)
		{
			ui.TextField(new Rect(60f, 22f, 670f, 30f), Language.MRYourResult, 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
		}
		if (TabSelected == MatchResultTab.tab_firstPlayer)
		{
			ui.TextField(new Rect(60f, 22f, 670f, 30f), Language.MRBestResult, 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
		}
		for (int i = 0; i < unityDictionarySI.Count; i++)
		{
			ui.TextField(new Rect(530f, num + (float)(14 * i), 200f, 130f), unityDictionarySI[i], 14, "#ffa800");
			ui.TextField(new Rect(605f, num + (float)(14 * i), 130f, 130f), ((unityDictionarySI[unityDictionarySI[i]] <= 0) ? string.Empty : "+") + unityDictionarySI[unityDictionarySI[i]], 14, (unityDictionarySI[unityDictionarySI[i]] <= 0) ? "#cc0000" : "#ffa800", TextAnchor.UpperRight);
			num2 += (float)unityDictionarySI[unityDictionarySI[i]];
			ui.Picture(new Vector2(740f, num + (float)(14 * i) + 4f), result_window[16]);
		}
		num2 = data.newXP - data.oldXP;
		int count = unityDictionarySI.Count;
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRMatchBonus, 14, "#ffa800");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.matchEndBonus.ToString(), 14, "#ffa800", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[16]);
		count++;
		if (TabSelected == MatchResultTab.tab_yours)
		{
			ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRSkill + " \"" + Language.MRDoubleExp + "\"", 14, "#ffa800");
			if (Main.UserInfo.skillUnlocked(Skills.car_exp2) || Main.UserInfo.skillUnlocked(Skills.car_exp3))
			{
				ui.TextField(new Rect(729f, num + (float)(14 * count), 130f, 130f), (!Main.UserInfo.skillUnlocked(Skills.car_exp3)) ? "x2" : "x3", 14, "#ffa800");
			}
			else
			{
				ui.TextField(new Rect(729f, num + (float)(14 * count), 130f, 130f), Language.No, 14, "#ffa800");
			}
			count++;
		}
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRSkill + " \"" + Language.MRPlayersTax + "\"", 14, "#ffa800");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.tax, 14, "#ffa800", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[16]);
		count++;
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRSkill + " \"" + Language.MRNightExp + "\"", 14, "#ffa800");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.IsNight ? ((int)(num2 * 0.3f)) : 0, 14, "#ffa800", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[16]);
		count++;
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRSkill + " \"" + Language.MRNightCredits + "\"", 14, "#ffffff");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.IsNight ? ((int)((float)data.gainedCR * 0.3f)) : 0, 14, "#ffffff", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[14]);
		count++;
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRCreditsForProgress, 14, "#ffffff");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.AchievementCR, 14, "#ffffff", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[14]);
		count++;
		ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRSPSpend, 14, "#019fde");
		ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.sp_gained, 14, "#019fde", TextAnchor.UpperRight);
		ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[15]);
		count++;
		if (TabSelected == MatchResultTab.tab_yours)
		{
			ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRMPSpend, 14, "#019fde");
			ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), data.MpGained, 14, "#019fde", TextAnchor.UpperRight);
			ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[17]);
			count++;
		}
		if ((Main.UserInfo.clanID != 0 && TabSelected == MatchResultTab.tab_yours) || (data.playerInfo.clanTag != string.Empty && TabSelected == MatchResultTab.tab_firstPlayer))
		{
			ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRClanExpDep, 14, "#ffa800");
			ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), (num3 * data.ClanEarnProc).ToString("F0"), 14, "#ffa800", TextAnchor.UpperRight);
			ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[16]);
			count++;
			ui.TextField(new Rect(530f, num + (float)(14 * count), 200f, 130f), Language.MRClanCrDep, 14, "#ffffff");
			ui.TextField(new Rect(605f, num + (float)(14 * count), 130f, 130f), (num3 * data.ClanEarnProc).ToString("F0"), 14, "#ffffff", TextAnchor.UpperRight);
			ui.Picture(new Vector2(740f, num + (float)(14 * count) + 4f), result_window[14]);
			count++;
		}
		if (showXP < num2)
		{
			showXP += CW.Port.GameTime.deltaTime * num2 / 2f;
			if (showXP > num2)
			{
				showXP = num2;
			}
			if (audio.clip != expTickSound || !audio.isPlaying)
			{
				audio.clip = expTickSound;
				audio.volume = Audio.soundVolume;
				audio.loop = true;
				audio.Play();
			}
		}
		else if (showXP == num2 && audio.isPlaying && audio.clip == expTickSound)
		{
			audio.Stop();
			audio.loop = false;
		}
		ui.Picture(new Vector2(33f, 143f), result_window[8]);
		ui.TextField(new Rect(40f, 120f, 670f, 30f), Language.MREarnExp, 18, "#ffffff", TextAnchor.MiddleLeft);
		ui.BeginGroup(new Rect(38f, 149f, 457f, 30f));
		float num4 = Globals.I.expTable[Main.UserInfo.getLevel(data.oldXP + showXP)];
		float num5 = Globals.I.expTable[Main.UserInfo.getLevel(data.oldXP + showXP) + 1];
		float num6;
		if (Main.UserInfo.getLevel(data.oldXP) == Main.UserInfo.getLevel(data.oldXP + showXP))
		{
			ui.ProgressBar(new Vector2(0f, 0f), 457f, (data.oldXP + showXP - Main.UserInfo.minXP(data.oldXP)) / (Main.UserInfo.maxXP(data.oldXP) - Main.UserInfo.minXP(data.oldXP)), result_window[3], 0f);
			ui.ProgressBar(new Vector2(0f, 0f), 457f, (data.oldXP - Main.UserInfo.minXP(data.oldXP)) / (Main.UserInfo.maxXP(data.oldXP) - Main.UserInfo.minXP(data.oldXP)), result_window[1], 0f);
			num6 = (data.oldXP + showXP - Main.UserInfo.minXP(data.oldXP)) / (Main.UserInfo.maxXP(data.oldXP) - Main.UserInfo.minXP(data.oldXP));
			ui.Picture(new Vector2(457f * num6 - (float)result_window[2].width, 2f), result_window[2]);
		}
		else
		{
			ui.ProgressBar(new Vector2(0f, 0f), 457f, (data.oldXP + showXP - num4) / (num5 - num4), result_window[3], 0f);
			num6 = (data.oldXP + showXP - num4) / (num5 - num4);
			ui.Picture(new Vector2(457f * num6 - (float)result_window[2].width, 2f), result_window[2]);
		}
		ui.EndGroup();
		ui.TextLabel(new Rect(39f, 145f, 670f, 30f), Helpers.SeparateNumericString(num4.ToString("F0")), 18, "#000000", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(38f, 145f, 670f, 30f), Helpers.SeparateNumericString(num4.ToString("F0")), 18, "#ffffff", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(391f, 145f, 100f, 30f), Helpers.SeparateNumericString(num5.ToString("F0")), 18, "#000000", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(390f, 145f, 100f, 30f), Helpers.SeparateNumericString(num5.ToString("F0")), 18, "#ffffff", TextAnchor.MiddleRight);
		float num7 = num6;
		if (showXP == num2)
		{
			num7 = Math.Min(0.845f, num6);
		}
		ui.TextLabel(new Rect(457f * num7 - 10f, 170f, 100f, 30f), Helpers.SeparateNumericString(showXP.ToString("F0")), 18, "#ffa800", TextAnchor.MiddleCenter);
		if (showXP == num2)
		{
			int num8 = (int)((float)data.gainedCR * data.CR_map_mult + 0.5f) + data.AchievementCR;
			float num9 = ui.CalcWidth(Helpers.SeparateNumericString(showXP.ToString("F0")), MainGUI.Instance.fontDNC57, 14);
			string text = showXP.ToString("F0") + " + " + num8;
			float num10 = ui.CalcWidth(text, MainGUI.Instance.fontDNC57, 18) + 20f;
			if (data.IsNight)
			{
				num8 = (int)((float)num8 * 1.3f);
			}
			ui.TextLabel(new Rect(457f * num7 + num9, 170f, 100f, 30f), " + " + Helpers.SeparateNumericString(num8.ToString()), 18, "#ffffff", TextAnchor.MiddleCenter);
			ui.Picture(new Vector2(457f * num7 + num10, 173f), result_window[4]);
		}
		if (TabSelected == MatchResultTab.tab_yours)
		{
			ui.Picture(new Vector2(30f, 62f), gui.rank_icon[Main.UserInfo.getLevel(data.oldXP + showXP)]);
			ui.TextField(new Rect(75f, 59f, 130f, 130f), Language.CarrRank, 15, "#6f6f6f");
			ui.TextField(new Rect(75f, 77f, 170f, 130f), gui.rank_text[Main.UserInfo.getLevel(data.oldXP + showXP)], 17, "#cccccc");
			ui.Picture(new Vector2(280f, 62f), gui.rank_icon[Main.UserInfo.getLevel(data.oldXP + showXP) + 1]);
			ui.TextField(new Rect(325f, 59f, 130f, 130f), Language.CarrNextRank, 15, "#6f6f6f");
			ui.TextField(new Rect(325f, 77f, 170f, 130f), gui.rank_text[Main.UserInfo.getLevel(data.oldXP + showXP) + 1], 17, "#cccccc");
		}
		else if (TabSelected == MatchResultTab.tab_firstPlayer)
		{
			ui.Picture(new Vector2(280f, 62f), gui.rank_icon[Main.UserInfo.getLevel(data.oldXP + showXP)]);
			ui.TextField(new Rect(325f, 59f, 130f, 130f), Language.CarrRank, 15, "#6f6f6f");
			ui.TextField(new Rect(325f, 77f, 170f, 130f), gui.rank_text[Main.UserInfo.getLevel(data.oldXP + showXP)], 17, "#cccccc");
			ui.DrawTexture(new Rect(27f, 58f, 50f, 50f), avatar, ScaleMode.StretchToFill);
			ui.TextField(new Rect(81f, 55f, 326f, 23f), data.playerInfo.nick, 21, data.playerInfo.nickColor, TextAnchor.MiddleLeft);
			ui.TextField(new Rect(81f, 73f, 326f, 22f), data.playerInfo.socialInfo.firstName + " " + data.playerInfo.socialInfo.lastName, 15, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(81f, 90f, 326f, 23f), "K:", 15, "#999999", TextAnchor.MiddleLeft);
			ui.TextFieldInt(new Rect(93f, 90f, 326f, 23f), data.playerInfo.killCount, 15, "#ffffff", TextAnchor.MiddleLeft);
			float num11 = ((data.playerInfo.deathCount <= 0) ? ((float)data.playerInfo.killCount) : ((float)data.playerInfo.killCount / (float)data.playerInfo.deathCount));
			ui.TextField(new Rect(124f, 90f, 326f, 23f), "K/D:", 15, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(149f, 90f, 326f, 23f), $"{num11:0.00}", 15, "#ffffff", TextAnchor.MiddleLeft);
			if (data.playerInfo.userID != Main.UserInfo.userID)
			{
				ui.VoteWidget(new Vector2(156f, 88f), data.playerInfo.userID, data.playerInfo.reputation);
				UiState.enabled = !WatchlistManager.FirstAddOnce;
				Rect rect = new Rect(238f, 90f, 23f, 23f);
				if (ui.Button(rect, string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(data.playerInfo.userID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
				{
					WatchlistManager.FirstAddOnce = true;
					bool remove = Main.UserInfo.WatchlistUsersId.Contains(data.playerInfo.userID);
					Main.AddDatabaseRequestCallBack<EditWatchlist>(() =>
					{
						if (remove)
						{
							Main.UserInfo.WatchlistUsersId.Remove(data.playerInfo.userID);
						}
						else
						{
							Main.UserInfo.WatchlistUsersId.Add(data.playerInfo.userID);
						}
					}, () =>
					{
					}, new object[2]
					{
						data.playerInfo.userID,
						remove
					});
				}
				UiState.enabled = true;
				if (rect.Contains(ui.MousePosition))
				{
					Helpers.Hint(rect, Language.HintRatingBtnAddToFavorites, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
				}
			}
			else
			{
				ui.VoteWidget(new Vector2(180f, 88f), Main.UserInfo.userID, (float)data.playerInfo.reputation);
			}
		}
		ui.TextLabel(new Rect(145f, 107f, 300f, 50f), ((!(showXP > 0f)) ? string.Empty : "+") + Helpers.SeparateNumericString(showXP.ToString("F0")), 24, (!(num2 > 0f)) ? "#cc0000_Micra" : "#ffa800_Micra", TextAnchor.MiddleRight);
		ui.Picture(new Vector2(448f, 119f), result_window[5]);
		int[] array = new int[3] { -1, -1, -1 };
		int[] array2 = new int[3];
		if (data.recordValues != null)
		{
			int record = data.record;
			int[] recordValues = data.recordValues;
			List<int> list = BIT.INDEXES(record);
			SortedList<int, int> sortedList = new SortedList<int, int>();
			for (int num12 = 0; num12 < list.Count; num12++)
			{
				sortedList.Add(list[num12], Globals.I.streakExp[list[num12]]);
			}
			if (list.Count >= 3)
			{
				array[2] = sortedList.Keys[sortedList.Count - 3];
				array2[2] = recordValues[sortedList.Keys[sortedList.Count - 3]];
			}
			if (list.Count >= 2)
			{
				array[1] = sortedList.Keys[sortedList.Count - 2];
				array2[1] = recordValues[sortedList.Keys[sortedList.Count - 2]];
			}
			if (list.Count >= 1)
			{
				array[0] = sortedList.Keys[sortedList.Count - 1];
				array2[0] = recordValues[sortedList.Keys[sortedList.Count - 1]];
			}
		}
		ui.TextField(new Rect(60f, 211f, 670f, 30f), Language.MRBestResultForMatch, 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
		bool flag = false;
		for (int num13 = 0; num13 < 3 && array[num13] != -1; num13++)
		{
			ui.Picture(new Vector2(15 + 250 * num13, 240f), resultKillStreaks[array[num13]]);
			ui.BeginGroup(new Rect(15 + 250 * num13, 240f, resultKillStreaks[array[num13]].width, resultKillStreaks[array[num13]].height + 30));
			ui.TextField(new Rect(33f, 300f, 130f, 30f), ((KillStreakEnumIndexes)(array[num13] + 1)).ToString(), 18, "#cccccc", TextAnchor.LowerLeft);
			ui.TextFieldint(new Rect(155f, 293f, 50f, 40f), array2[num13], 30, "#999999", TextAnchor.LowerRight);
			ui.EndGroup();
			flag = true;
		}
		if (!flag)
		{
			ui.TextField(new Rect(60f, 383f, 670f, 30f), Language.MRNoAchievements, 16, "#666666_Micra", TextAnchor.MiddleCenter);
		}
		ui.EndGroup();
	}

	private int SortPlayers(MatchResultPlayerData p1, MatchResultPlayerData p2)
	{
		if (p1.expa > p2.expa)
		{
			return -1;
		}
		if (p1.expa < p2.expa)
		{
			return 1;
		}
		return 0;
	}

	public override void MainInitialize()
	{
		isGameHandler = true;
		isRendering = true;
		base.MainInitialize();
	}

	public override void OnConnected()
	{
		base.OnConnected();
		Clear();
	}

	public override void Clear()
	{
		base.Clear();
		showXP1 = 0f;
		showXP2 = 0f;
		results = null;
		TabSelected = MatchResultTab.tab_overall;
		overallA = new Alpha();
		yoursA = new Alpha();
		firstPlayerA = new Alpha();
		if ((bool)originAvatar)
		{
			avatar = originAvatar;
		}
		scrollPos = Vector2.zero;
		if ((bool)audio)
		{
			audio.Stop();
		}
	}

	public override void Register()
	{
		EventFactory.Register("ShowMatchEndResult", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!Visible)
		{
			return;
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.BeginGroup(rect, isDisable: false);
		ui.Picture(new Vector2(10f, 15f), result_window[0]);
		ui.color = new Color(1f, 1f, 1f, visibility);
		if (ui.Button(new Vector2(29f, 33f), result_window[6], result_window[6], result_window[6], string.Empty).Clicked)
		{
			if (TabSelected == MatchResultTab.tab_firstPlayer)
			{
				firstPlayerA.Hide(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_overall)
			{
				overallA.Hide(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_yours)
			{
				yoursA.Hide(0.5f, 0f);
			}
			TabSelected--;
			if (TabSelected < MatchResultTab.tab_overall)
			{
				TabSelected = MatchResultTab.tab_firstPlayer;
			}
			if (TabSelected == MatchResultTab.tab_firstPlayer)
			{
				firstPlayerA.Show(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_yours)
			{
				yoursA.Show(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_overall)
			{
				overallA.Show(0.5f, 0f);
			}
			autoChangeTab = -1;
		}
		if (ui.Button(new Vector2(696f, 33f), result_window[7], result_window[7], result_window[7], string.Empty).Clicked)
		{
			if (TabSelected == MatchResultTab.tab_firstPlayer)
			{
				firstPlayerA.Hide(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_overall)
			{
				overallA.Hide(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_yours)
			{
				yoursA.Hide(0.5f, 0f);
			}
			TabSelected++;
			if (TabSelected > MatchResultTab.tab_firstPlayer)
			{
				TabSelected = MatchResultTab.tab_overall;
			}
			if (TabSelected == MatchResultTab.tab_firstPlayer)
			{
				firstPlayerA.Show(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_yours)
			{
				yoursA.Show(0.5f, 0f);
			}
			if (TabSelected == MatchResultTab.tab_overall)
			{
				overallA.Show(0.5f, 0f);
			}
			autoChangeTab = -1;
		}
		if (Main.IsGameLoaded)
		{
			ui.TextField(new Rect(299f, 23f, 200f, 30f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 11, "#000000_Micra", TextAnchor.UpperCenter);
			ui.TextField(new Rect(301f, 23f, 200f, 30f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 11, "#000000_Micra", TextAnchor.UpperCenter);
			ui.TextField(new Rect(300f, 23f, 200f, 30f), gui.SecondsToStringMS((int)Peer.ClientGame.ElapsedNextEventTime), 11, Colors.RadarWhiteWeb + "_Micra", TextAnchor.UpperCenter);
			if (autoChangeTab >= 0 && (int)Peer.ClientGame.ElapsedNextEventTime > 5)
			{
				if (autoChangeTab < (int)Peer.ClientGame.ElapsedNextEventTime)
				{
					autoChangeTab = (int)Peer.ClientGame.ElapsedNextEventTime;
				}
				if (autoChangeTab >= (int)Peer.ClientGame.ElapsedNextEventTime + 7)
				{
					if (TabSelected == MatchResultTab.tab_firstPlayer)
					{
						firstPlayerA.Hide(0.5f, 0f);
					}
					if (TabSelected == MatchResultTab.tab_overall)
					{
						overallA.Hide(0.5f, 0f);
					}
					if (TabSelected == MatchResultTab.tab_yours)
					{
						yoursA.Hide(0.5f, 0f);
					}
					TabSelected++;
					if (TabSelected > MatchResultTab.tab_firstPlayer)
					{
						TabSelected = MatchResultTab.tab_overall;
					}
					if (TabSelected == MatchResultTab.tab_firstPlayer)
					{
						firstPlayerA.Show(0.5f, 0f);
					}
					if (TabSelected == MatchResultTab.tab_yours)
					{
						yoursA.Show(0.5f, 0f);
					}
					if (TabSelected == MatchResultTab.tab_overall)
					{
						overallA.Show(0.5f, 0f);
					}
					autoChangeTab = (int)Peer.ClientGame.ElapsedNextEventTime;
				}
			}
		}
		if (yoursA.Visible)
		{
			ShowPlayerInfo(yoursA, results, ref showXP1);
		}
		if (firstPlayerA.Visible)
		{
			ShowPlayerInfo(firstPlayerA, results.bestPlayer, ref showXP2);
		}
		if (TabSelected == MatchResultTab.tab_overall)
		{
			ui.color = new Color(1f, 1f, 1f, overallA.visibility);
			ui.BeginGroup(new Rect(10f, 15f, result_window[0].width, result_window[0].height));
			MatchResultPlayerData playerInfo = results.bestPlayer.playerInfo;
			if (!Main.IsTeamGame)
			{
				ui.Picture(new Vector2(30f, 62f), gui.rank_icon[results.bestPlayer.playerInfo.level]);
				ui.TextField(new Rect(75f, 59f, 130f, 130f), Language.MRBestPlayer, 15, "#6f6f6f");
				ui.TextField(new Rect(75f, 77f, 170f, 130f), playerInfo.nick, 17, playerInfo.nickColor);
				MatchResultPlayerData playerInfo2 = results.worstPlayer.playerInfo;
				ui.Picture(new Vector2(280f, 62f), gui.rank_icon[results.worstPlayer.playerInfo.level]);
				ui.TextField(new Rect(325f, 59f, 130f, 130f), Language.MRWorthPlayer, 15, "#6f6f6f");
				ui.TextField(new Rect(325f, 77f, 170f, 130f), playerInfo2.nick, 17, playerInfo2.nickColor);
			}
			else
			{
				ui.Picture(new Vector2(280f, 62f), gui.rank_icon[results.bestPlayer.playerInfo.level]);
				ui.TextField(new Rect(325f, 59f, 130f, 130f), Language.MRBestPlayer, 15, "#6f6f6f");
				ui.TextField(new Rect(325f, 77f, 170f, 130f), playerInfo.nick, 17, playerInfo.nickColor);
				bool flag = false;
				if (Main.IsTeamElimination || Main.IsTargetDesignation || Main.IsTacticalConquest)
				{
					flag = Peer.ClientGame.UsecWinCount < Peer.ClientGame.BearWinCount;
				}
				if (Peer.ClientGame.UsecWinCount != Peer.ClientGame.BearWinCount || Main.IsTargetDesignation)
				{
					ui.Picture(new Vector2(25f, 52f), (!flag) ? result_window[13] : result_window[12]);
					ui.TextField(new Rect(101f, 64f, 170f, 130f), Language.MRWin, 25, "#999999");
					ui.TextField(new Rect(171f, 64f, 170f, 130f), (!flag) ? "USEC" : "BEAR", 25, "#ffffff");
				}
				else if (Peer.ClientGame.UsecWinCount == Peer.ClientGame.BearWinCount)
				{
					ui.TextField(new Rect(101f, 64f, 170f, 130f), Language.MRDraw, 25, "#999999");
				}
			}
			ui.EndGroup();
			ui.TextField(new Rect(60f, 37f, 670f, 30f), Language.MRMatchResult, 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(60f, 226f, 670f, 30f), Language.CarrPlayers, 16, "#ffffff_Micra", TextAnchor.MiddleCenter);
			ui.TextField(new Rect(540f, 70f, 200f, 130f), Language.MRGameTime, 15, "#cccccc");
			ui.TextField(new Rect(640f, 70f, 130f, 130f), gui.SecondsToStringMS(results.gameTotalTime), 15, "#ffa800", TextAnchor.UpperRight);
			ui.TextField(new Rect(540f, 87f, 200f, 130f), Language.MRKillsTotal, 15, "#cccccc");
			ui.TextField(new Rect(640f, 87f, 130f, 130f), results.gameTotalKills.ToString(), 15, "#ffa800", TextAnchor.UpperRight);
			ui.TextField(new Rect(540f, 104f, 200f, 130f), Language.MRDeathTotal, 15, "#cccccc");
			ui.TextField(new Rect(640f, 104f, 130f, 130f), results.gameTotalDeaths.ToString(), 15, "#ffa800", TextAnchor.UpperRight);
			ui.TextField(new Rect(540f, 121f, 200f, 130f), Language.MRExpRate, 15, "#cccccc");
			ui.TextField(new Rect(640f, 121f, 130f, 130f), (!Peer.HardcoreMode) ? ("x" + results.XP_map_mult.ToString("F1")) : ("x" + (results.XP_map_mult * CVars.g_hardcorexpCoef).ToString("F1")), 15, "#ffa800", TextAnchor.UpperRight);
			ui.TextField(new Rect(126f, 255f, 100f, 20f), Language.CarrPlace, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(180f, 255f, 100f, 20f), Language.CarrLVL, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(204f, 255f, 100f, 20f), Language.CarrItemName, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(396f, 255f, 100f, 20f), Language.CarrPoints, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(465f, 255f, 100f, 20f), Language.CarrKills, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(534f, 255f, 100f, 20f), Language.CarrDeath, 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(597f, 255f, 100f, 20f), "K/D", 16, "#999999", TextAnchor.MiddleLeft);
			ui.TextField(new Rect(659f, 255f, 100f, 20f), Language.CarrReputation, 16, "#999999", TextAnchor.MiddleLeft);
			int num = results.players.Length * 40;
			if (Main.IsTeamGame)
			{
				num += 20;
			}
			if (scrollPos.y > (float)num)
			{
				scrollPos.y = num;
			}
			scrollPos = ui.BeginScrollView(new Rect(35f, 276f, 742f, 308f), scrollPos, new Rect(0f, 0f, 645f, num));
			if (!Main.IsTeamGame)
			{
				int num2 = 0;
				for (int i = 0; i < results.players.Length; i++)
				{
					if (!results.players[i].spectactor)
					{
						DrawPlayer(new Vector2(80f, 40 * num2), results.players[i], num2);
						num2++;
					}
				}
			}
			else
			{
				// perf (HOTSPOTS H20): two reused lists instead of two new ones per frame (same contents, same sort)
				List<MatchResultPlayerData> list = _bearList;
				List<MatchResultPlayerData> list2 = _usecList;
				list.Clear();
				list2.Clear();
				for (int j = 0; j < results.players.Length; j++)
				{
					if (!results.players[j].spectactor)
					{
						if (results.players[j].isBear)
						{
							list.Add(results.players[j]);
						}
						else
						{
							list2.Add(results.players[j]);
						}
					}
				}
				int num3 = 0;
				ui.Picture(new Vector2(-7f, 40 * num3 + 5), result_window[10]);
				ui.TextField(new Rect(26f, 3f, 50f, 30f), "BEAR", 25, "#ffffffff");
				ui.TextField(new Rect(24f, 33f, 50f, 30f), Peer.ClientGame.BearWinCount, 11, "#ffffff_Micra", TextAnchor.UpperCenter);
				list.Sort(SortPlayers);
				list2.Sort(SortPlayers);
				foreach (MatchResultPlayerData item in list)
				{
					DrawPlayer(new Vector2(80f, 40 * num3), (!(item.socialID == results.bestPlayer.playerInfo.socialID)) ? item : results.bestPlayer.playerInfo, num3);
					num3++;
				}
				int num4 = 0;
				ui.Picture(new Vector2(-4f, 20 + 40 * list.Count + 40 * num4 + 4), result_window[11]);
				ui.TextField(new Rect(28f, 20 + 40 * list.Count, 50f, 30f), "USEC", 25, "#ffffffff");
				ui.TextField(new Rect(24f, 20 + 40 * list.Count + 30, 50f, 30f), Peer.ClientGame.UsecWinCount, 11, "#ffffff_Micra", TextAnchor.UpperCenter);
				foreach (MatchResultPlayerData item2 in list2)
				{
					DrawPlayer(new Vector2(80f, 20 + 40 * list.Count + 40 * num4), (!(item2.socialID == results.bestPlayer.playerInfo.socialID)) ? item2 : results.bestPlayer.playerInfo, num4);
					num4++;
				}
			}
			ui.EndScrollView();
		}
		ui.EndGroup();
	}

	public override void OnSpawn()
	{
		Clear();
	}

	public override void OnDie()
	{
		Clear();
	}

	public override void OnRoundStart()
	{
		Clear();
	}

	public override void OnRoundEnd()
	{
	}

	public override void OnMatchStart()
	{
		Clear();
	}

	public override void OnDestroy()
	{
		avatar = originAvatar;
		if ((bool)wwwTexture)
		{
			CW.Port.Object.DestroyImmediate(wwwTexture);
			wwwTexture = null;
		}
	}
}
