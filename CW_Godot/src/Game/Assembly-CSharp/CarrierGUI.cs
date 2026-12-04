using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Assets.Scripts.Game.Foundation;
using CarrierGUINamespace;
using ClanSystemGUI;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
[AddComponentMenu("Scripts/GUI/CarrierGUI")]
internal class CarrierGUI : Form, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	[Serializable]
	internal class GroupRatingStyles
	{
		public UiStyle RatingLabel = new UiStyle();

		public UiStyle RatingOnlineBtn = new UiStyle();

		public UiStyle RatingSearchBtn = new UiStyle();

		public UiStyle RatingHardcoreToggle = new UiStyle();
	}

	private enum WatchlistSortingBy
	{
		Exp,
		Kill,
		Death,
		Kd,
		Reputation
	}

	private class SortOrder
	{
		public WatchlistSortingBy sortingBy;

		public bool invers;

		public bool complete;
	}

	public static CarrierGUI I;

	private ScrollableLine awardScroll = new ScrollableLine(new Rect(395f, 340f, 255f, 40f));

	public ClanSystemWindow clanSystemWindow = new ClanSystemWindow();

	public ScrollList TopRatingList = new ScrollList();

	public ScrollList WatchList = new WatchlistList();

	public GroupRatingStyles RatingStyles = new GroupRatingStyles();

	private bool bcontractComplete;

	private float _ratingRefreshCooldown;

	private bool _showWatchlist;

	private bool _watchlistLoaded;

	private ContractInfo[] nextContract;

	private CarrierStatistics statistics;

	private AwardsManager _awardsManager;

	public Texture2D top_bg;

	public Texture2D progressBar;

	public Texture2D infoBG;

	public Texture2D avatar;

	public Texture2D statsScrollbarBg;

	public Texture2D popup_background;

	public Texture2D popup_title;

	public Texture2D[] ratingRecord;

	public Texture2D[] carrerOverall;

	public Texture2D[] bigRanks;

	public Texture2D[] stats;

	public Texture2D[] achievementsLocked;

	public Texture2D[] achievementsUnocked;

	public Texture2D[] achievementsBig;

	public Texture2D awardPopup;

	public Texture2D expSmall;

	public Texture2D[] ContractTypeImgs;

	public Texture2D[] ContractStarsImgs;

	public Texture2D[] ContractImgs;

	public UiStyle SkipContractBtn;

	public UiStyle UpdateContractBtn;

	public Texture2D[] Class_Grid;

	public Texture2D[] Class_Grid_Vanilla;

	public Texture2D[] Class_Button;

	public Texture2D[] Class_backgr_balance;

	public Texture2D[] Class_backgr_description;

	public Texture2D[] Class_backgr_progress;

	public Texture2D[] class_unlockbutton;

	public Texture2D[] Class_skills;

	public Texture2D[] Class_skill_button;

	public Texture2D[] Class_ICON;

	public Texture2D[] Class_small_ICON;

	public Texture2D[] Skills_reset_button;

	private Color tempColor;

	private string endMinutesStr;

	private string endSecondsStr;

	private int endHours;

	private int endMinutes;

	private int endSeconds;

	private int[] Selected_skill = new int[2] { -1, -1 };

	private int Selected_prof = 5;

	private int OnHoverSkill = -1;

	private bool skillTest = true;

	public int[,] scout = new int[9, 7]
	{
		{ -1, -1, 4, -1, 5, -1, -1 },
		{ -1, -1, -1, 6, -1, -1, -1 },
		{ -1, -1, 7, -1, 8, -1, -1 },
		{ -1, 12, 10, 9, 11, 152, -1 },
		{ -1, -1, 17, 2, 18, 20, -1 },
		{ 26, 25, 14, 0, 15, 16, -1 },
		{ -1, -1, 19, 1, 21, -1, -1 },
		{ -1, -1, -1, 3, -1, -1, -1 },
		{ -1, -1, 22, 23, 24, -1, -1 }
	};

	public int[,] sniper = new int[9, 7]
	{
		{ -1, -1, -1, 64, -1, -1, -1 },
		{ -1, -1, 65, 75, 66, -1, -1 },
		{ -1, -1, 70, 78, 69, 62, -1 },
		{ -1, -1, -1, 68, -1, 76, -1 },
		{ -1, -1, 54, 71, 57, 74, -1 },
		{ -1, -1, 55, -1, 59, 77, -1 },
		{ -1, -1, 56, -1, 60, -1, -1 },
		{ -1, -1, 58, -1, 61, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] storm_trooper = new int[9, 7]
	{
		{ -1, -1, -1, 35, -1, -1, -1 },
		{ -1, -1, 36, 38, 37, 72, -1 },
		{ -1, -1, 41, 27, 42, -1, -1 },
		{ -1, -1, -1, 43, -1, -1, -1 },
		{ -1, -1, 28, 44, 30, -1, -1 },
		{ -1, -1, 29, 45, 31, -1, -1 },
		{ -1, -1, -1, 49, 32, -1, -1 },
		{ -1, -1, 50, 51, 33, -1, -1 },
		{ -1, -1, -1, -1, 34, -1, -1 }
	};

	private int[,] gunsmith = new int[9, 7]
	{
		{ -1, -1, -1, 88, -1, -1, -1 },
		{ -1, -1, -1, 89, 94, 96, -1 },
		{ 85, 82, 79, 90, 95, 97, -1 },
		{ 86, 83, 80, 91, 98, 100, -1 },
		{ 87, 84, 81, 92, 99, 101, -1 },
		{ -1, -1, -1, 93, 138, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] destroyer = new int[9, 7]
	{
		{ -1, -1, -1, 106, -1, -1, -1 },
		{ 124, 123, 103, 109, 107, 111, -1 },
		{ -1, 126, 115, 108, 116, 112, -1 },
		{ -1, 125, -1, 119, -1, 120, -1 },
		{ -1, 127, 113, 104, 114, 121, -1 },
		{ -1, -1, 128, 105, 129, 122, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] careerist = new int[9, 7]
	{
		{ -1, -1, 136, 140, 141, -1, 153 },
		{ -1, -1, -1, 142, 139, -1, 154 },
		{ -1, 137, -1, 143, -1, 130, -1 },
		{ -1, -1, 150, -1, 151, -1, -1 },
		{ -1, 147, -1, 133, -1, 131, -1 },
		{ -1, -1, -1, 145, -1, 52, -1 },
		{ -1, 148, -1, 144, -1, 149, -1 },
		{ -1, 135, -1, 132, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] storm_trooper_vanilla = new int[9, 7]
	{
		{ -1, -1, -1, 35, -1, -1, -1 },
		{ -1, -1, 36, 38, 37, -1, -1 },
		{ -1, -1, 41, 27, 42, -1, -1 },
		{ -1, -1, -1, 43, -1, -1, -1 },
		{ -1, -1, -1, 28, 30, -1, -1 },
		{ -1, -1, -1, 29, 31, -1, -1 },
		{ -1, -1, -1, 49, 32, -1, -1 },
		{ -1, -1, 50, 51, 33, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] gunsmith_vanilla = new int[9, 7]
	{
		{ -1, -1, -1, 88, -1, -1, -1 },
		{ -1, -1, -1, 89, 94, 96, -1 },
		{ 85, 82, 79, 90, 95, 97, -1 },
		{ 86, 83, 80, 91, 98, 100, -1 },
		{ 87, 84, 81, 92, 99, 44, -1 },
		{ -1, -1, -1, 93, 138, 45, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	private int[,] careerist_vanilla = new int[9, 7]
	{
		{ -1, -1, 136, 140, -1, -1, -1 },
		{ -1, -1, -1, 142, 139, -1, -1 },
		{ -1, -1, -1, 143, -1, 130, -1 },
		{ -1, -1, 150, -1, 151, -1, -1 },
		{ -1, -1, -1, -1, -1, 131, -1 },
		{ -1, -1, -1, -1, -1, 52, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 },
		{ -1, -1, -1, -1, -1, -1, -1 }
	};

	public UiStyle UnlockSkillButtonStyle = new UiStyle();

	[HideInInspector]
	public int idCached = -1;

	[HideInInspector]
	public int ratingPlaceCached = -1;

	[HideInInspector]
	public int cardIndex = -1;

	[HideInInspector]
	public int voteIndex;

	[HideInInspector]
	public string top100 = "TOP 300";

	[HideInInspector]
	public int top100type = 1;

	[HideInInspector]
	public string searchTerm = string.Empty;

	[HideInInspector]
	public int myPos;

	[HideInInspector]
	public bool voteProcessing;

	[HideInInspector]
	public bool ratingLoaded;

	[HideInInspector]
	public bool ratingLoading;

	[HideInInspector]
	public bool visible = true;

	[HideInInspector]
	public Vector2 scrollPos = Vector2.zero;

	[HideInInspector]
	public Vector2 ach_scrollPos = Vector2.zero;

	[HideInInspector]
	private OverviewInfo _info;

	private CarrierState _carrierState;

	private bool _isSeasonRating;

	private int lastIndex = -1;

	private Alpha popup = new Alpha();

	private Vector2 mousePos = Vector2.zero;

	private Texture2D avatar_back;

	private Texture2D wwwTexture;

	private PlayerClass currentPlayerClass = PlayerClass.careerist;

	private MatchResultGUI matchResultGUI;

	private string[] ClassName = Language.ClassName;

	private ButtonState ev;

	private int hbx = 47;

	private int hby;

	private bool showHint;

	private int Sk_x = 23;

	private int Sk_y = 50;

	private int SKB_width;

	private int SKW_x = 445;

	private int SKW_y = 50;

	private bool showHCOverall;

	private string HCRatingSuffix = string.Empty;

	private bool forceReloadrating;

	private bool forceReloadHCRating;

	private Texture2D tempTexture2D;

	private SortOrder _sortOrder = new SortOrder();

	private StringBuilder _top100labelBuilder = new StringBuilder();

	public AwardsManager AwardsManager
	{
		get
		{
			if (_awardsManager == null)
			{
				_awardsManager = new AwardsManager();
			}
			return _awardsManager;
		}
	}

	[Obfuscation(Exclude = true)]
	private void ShowCarrier(object obj)
	{
		ClassName = Language.CarrClassName;
		RecalcProgress();
		Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideCarrier(object obj)
	{
		Hide();
	}

	[Obfuscation(Exclude = true)]
	private void InitCarrier(object obj)
	{
		_info = (OverviewInfo)obj;
		avatar = avatar_back;
		CW.Port.Routine.Start(this, DownloadAvatar());
		idCached = _info.userID.Value;
		statistics = new CarrierStatistics(_info);
		AwardsManager.SetEarnedAwards(awardScroll, _info);
	}

	[Obfuscation(Exclude = true)]
	private void StartVoting(object obj)
	{
		voteProcessing = true;
	}

	[Obfuscation(Exclude = true)]
	private void StopVoting(object obj)
	{
		voteProcessing = false;
	}

	public void LoadInfo(int userID)
	{
		idCached = userID;
		HtmlLayer.Request("?action=overview&user_id=" + userID + "&notask=1", LoadInfoFinished, LoadInfoFailed, string.Empty, string.Empty);
		Console.print("IDLoad", Color.magenta);
	}

	private void LoadInfoFinished(string text, string url)
	{
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			Console.exception(new Exception("Data Server Error"));
			return;
		}
		if ((int)dictionary["result"] == 1)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.PopupGUI, Language.Error, Language.CarrUserForbidYourself, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		}
		if ((int)dictionary["result"] != 0)
		{
			return;
		}
		OverviewInfo overviewInfo = new OverviewInfo(forceInit: true);
		overviewInfo.Read(dictionary, WPAK: true);
		if (overviewInfo.skillUnlocked(Skills.car_block) && Main.UserInfo.Permission < EPermission.Admin && Main.UserInfo.Permission != EPermission.Moder)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.PopupGUI, Language.CarrClassified, Language.CarrUserForbidYourself, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
			Console.print("IDLoad denied", Color.magenta);
			return;
		}
		overviewInfo.userID = idCached;
		for (int i = 0; i < Globals.I.weapons.Length; i++)
		{
			overviewInfo.weaponsStates[i].Init(initWithMain: true, i);
		}
		InitCarrier(overviewInfo);
		RecalcProgress();
		_carrierState = CarrierState.OVERVIEW;
		Console.print("IDLoad Finished", Color.magenta);
	}

	private void LoadInfoFailed(Exception e, string url)
	{
		Console.print("IDLoad error", Color.red);
		Console.exception(e);
	}

	private async CW.Port.Routine DownloadAvatar()
	{
		if (string.IsNullOrEmpty(_info.socialInfo.photo))
		{
			return;
		}
		CW.Port.WebRequest www = new CW.Port.WebRequest(_info.socialInfo.photo);
		await www;
		if (www.error == null)
		{
			if ((bool)wwwTexture)
			{
				CW.Port.Object.DestroyImmediate(wwwTexture);
				wwwTexture = null;
			}
			if ((bool)www.texture)
			{
				wwwTexture = www.texture;
				avatar = wwwTexture;
			}
			www.Dispose();
		}
	}

	public void AchievementDraw(Vector2 pos, int index)
	{
		bool flag = _info.achievementsInfos[index].current == _info.achievementsInfos[index].count;
		if (ui.Button(pos, (!flag) ? achievementsLocked[index] : achievementsUnocked[index], (!flag) ? achievementsLocked[index] : achievementsUnocked[index], (!flag) ? achievementsLocked[index] : achievementsUnocked[index], string.Empty).Hover)
		{
			lastIndex = index;
			popup.Show(0.5f, 0f);
			mousePos = CW.Port.GameInput.mousePosition;
		}
	}

	private ContractInfo GetContract(OverviewInfo userInfo, int i = 0)
	{
		return i switch
		{
			0 => userInfo.contractsInfo.CurrentEasy, 
			1 => userInfo.contractsInfo.CurrentNormal, 
			_ => userInfo.contractsInfo.CurrentHard, 
		};
	}

	private int GetContractCount(OverviewInfo userInfo, int i = 0)
	{
		return i switch
		{
			0 => userInfo.contractsInfo.CurrentEasyCount, 
			1 => userInfo.contractsInfo.CurrentNormalCount, 
			_ => userInfo.contractsInfo.CurrentHardCount, 
		};
	}

	private ContractInfo[] GetArrContracts(OverviewInfo userInfo, int i = 0)
	{
		return i switch
		{
			0 => userInfo.contractsInfo.Easy, 
			1 => userInfo.contractsInfo.Normal, 
			_ => userInfo.contractsInfo.Hard, 
		};
	}

	private int GetContractID(OverviewInfo userInfo, int i = 0)
	{
		return i switch
		{
			0 => userInfo.contractsInfo.CurrentEasyIndex, 
			1 => userInfo.contractsInfo.CurrentNormalIndex, 
			2 => userInfo.contractsInfo.CurrentHardIndex, 
			_ => 0, 
		};
	}

	private void CarrierOneContractGUI(OverviewInfo userInfo, int i, ContractInfo contract, int ID)
	{
		int num = 0;
		nextContract = GetArrContracts(userInfo, i);
		num = GetContractCount(userInfo, i);
		if (num >= contract.task_counter)
		{
			bcontractComplete = true;
		}
		else
		{
			bcontractComplete = false;
		}
		if (bcontractComplete)
		{
			ui.Picture(new Vector2(0f, 0f), ContractImgs[6]);
		}
		else
		{
			ui.Picture(new Vector2(0f, 0f), ContractImgs[5]);
		}
		ui.Picture(new Vector2(16f, 15f), ContractStarsImgs[i]);
		if (ContractTypeImgs.Length > contract.imgidx)
		{
			ui.Picture(new Vector2((ContractImgs[6].height - ContractTypeImgs[0].height) / 2 - 2, (ContractImgs[6].width - ContractTypeImgs[0].width) / 2), ContractTypeImgs[contract.imgidx]);
		}
		ui.TextLabel(new Rect(160f, 158f, 50f, 50f), ID.ToString(), 12, "#FFFFFF_Micra");
		ui.TextLabel(new Rect(24f, 175f, 149f, 51f), contract.description, 9, "#FFFFFF_Tahoma", TextAnchor.UpperCenter);
		if (bcontractComplete)
		{
			ui.Picture(new Vector2(139f, 30f), ContractImgs[4]);
		}
		ui.Picture(new Vector2(20f, 202f), ContractImgs[7]);
		if (contract.prizeCR > 0)
		{
			ui.Picture(new Vector2(20 + ContractImgs[7].width - gui.crIcon.width - 5, 205f), gui.crIcon);
			ui.TextLabel(new Rect(67f, 205f, 80f, 50f), "+" + Helpers.SeparateNumericString(contract.prizeCR.ToString()), 16, "#FFFFFF", TextAnchor.UpperRight);
		}
		if (contract.prizeSP > 0)
		{
			ui.Picture(new Vector2(20 + ContractImgs[7].width - gui.crIcon.width - 6, 204f), gui.spIcon_med);
			ui.TextLabel(new Rect(67f, 205f, 80f, 50f), "+" + contract.prizeSP, 16, "#FFFFFF", TextAnchor.UpperRight);
		}
		if (contract.prizeGP > 0)
		{
			ui.Picture(new Vector2(20 + ContractImgs[7].width - gui.crIcon.width - 3, 205f), gui.gldIcon);
			ui.TextLabel(new Rect(67f, 205f, 80f, 50f), "+" + Helpers.SeparateNumericString(contract.prizeGP.ToString()), 16, "#FFFFFF", TextAnchor.UpperRight);
		}
		ui.TextLabel(new Rect(10f, 200f, 80f, 50f), num + "/" + contract.task_counter, 16, "#FFFFFF", TextAnchor.UpperCenter);
		ui.Picture(new Vector2(28f, 220f), gui.repair[2]);
		ui.PictureSized(new Vector2(30f, 222f), gui.repair[4], new Vector2((float)(gui.repair[2].width - 4) * ((float)num / (float)contract.task_counter), gui.repair[4].height));
		if (nextContract.Length > ID + 1)
		{
			NextContracts(ID + 1, 0f);
		}
		if (nextContract.Length > ID + 2)
		{
			NextContracts(ID + 2, 33f);
		}
		ui.color = Colors.alpha(ui.color, visibility);
		if (bcontractComplete)
		{
			ui.Picture(new Vector2(80f, 220f), ContractImgs[0]);
		}
		else if (userInfo.userID == Main.UserInfo.userID)
		{
			if (PopupGUI.IsAnyPopupShow || nextContract.Length == ID + 1 || Main.IsGameLoaded)
			{
				UiState.enabled = false;
			}
			if (ui.Button(new Rect(33f, 233f, SkipContractBtn.normal.background.width, SkipContractBtn.normal.background.height), Language.CarrSkipContract, SkipContractBtn))
			{
				object[] args = new object[2] { i, ID };
				EventFactory.Call("ShowPopup", new Popup(WindowsID.SkipContract, Language.CarrSkipContractPopupHeader, string.Empty, () =>
				{
				}, PopupState.skipContract, isError: false, Closable: true, args));
			}
			float num2 = ui.CalcWidth(Language.CarrSkipContract, MainGUI.Instance.fontDNC57, 16);
			float left = 33f + ((float)SkipContractBtn.normal.background.width - num2) / 2f + num2 - SkipContractBtn.contentOffset.x;
			ui.DrawTexture(new Rect(left, 234f, MainGUI.Instance.gldIcon.width, MainGUI.Instance.gldIcon.height), MainGUI.Instance.gldIcon);
			UiState.enabled = true;
		}
	}

	private void NextContracts(int id, float yPos = 0f)
	{
		string empty = string.Empty;
		if (!bcontractComplete)
		{
			ui.color = Colors.alpha(ui.color, visibility * 0.5f);
		}
		ui.Picture(new Vector2(20f, (float)(255 + ContractImgs[8].height) + yPos), ContractImgs[8]);
		if (nextContract[id].prizeCR > 0)
		{
			ui.Picture(new Vector2(15 + ContractImgs[8].width - gui.crIcon.width, (float)(258 + ContractImgs[8].height) + yPos), gui.crIcon);
			empty = Helpers.SeparateNumericString(nextContract[id].prizeCR.ToString());
		}
		else if (nextContract[id].prizeGP > 0)
		{
			ui.Picture(new Vector2(17 + ContractImgs[8].width - gui.crIcon.width, (float)(258 + ContractImgs[8].height) + yPos), gui.gldIcon);
			empty = Helpers.SeparateNumericString(nextContract[id].prizeGP.ToString());
		}
		else
		{
			ui.Picture(new Vector2(14 + ContractImgs[8].width - gui.crIcon.width, (float)(257 + ContractImgs[8].height) + yPos), gui.spIcon_med);
			empty = nextContract[id].prizeSP.ToString();
		}
		ui.TextLabel(new Rect(67f, (float)(258 + ContractImgs[8].height) + yPos, 80f, 50f), empty, 16, "#FFFFFF", TextAnchor.UpperRight);
		ui.TextLabel(new Rect(27f, (float)(258 + ContractImgs[8].height) + yPos, 80f, 50f), id.ToString(), 12, "#FFFFFF_Micra");
	}

	private void GenerateList()
	{
		TopRatingList.Clear();
		for (int i = 0; i < Main.RatingTable.Length; i++)
		{
			TopRatingList.Add(new TopRatingBar(Main.RatingTable[i], _isSeasonRating, !string.IsNullOrEmpty(HCRatingSuffix)));
		}
	}

	private void SetSort(WatchlistSortingBy sortingBy)
	{
		if (_sortOrder.sortingBy != sortingBy)
		{
			_sortOrder.sortingBy = sortingBy;
			_sortOrder.invers = false;
			_sortOrder.complete = false;
		}
		else
		{
			_sortOrder.invers = !_sortOrder.invers;
			_sortOrder.complete = false;
		}
	}

	private void WatchlistSorting()
	{
		switch (_sortOrder.sortingBy)
		{
		case WatchlistSortingBy.Exp:
			Main.Watchlist.Sort((WatchlistItem item1, WatchlistItem item2) => (!_sortOrder.invers) ? item1.PlayerExp.CompareTo(item2.PlayerExp) : item2.PlayerExp.CompareTo(item1.PlayerExp));
			break;
		case WatchlistSortingBy.Kill:
			Main.Watchlist.Sort((WatchlistItem item1, WatchlistItem item2) => (!_sortOrder.invers) ? item2.PlayerKills.CompareTo(item1.PlayerKills) : item1.PlayerKills.CompareTo(item2.PlayerKills));
			break;
		case WatchlistSortingBy.Death:
			Main.Watchlist.Sort((WatchlistItem item1, WatchlistItem item2) => (!_sortOrder.invers) ? item2.PlayerDeaths.CompareTo(item1.PlayerDeaths) : item1.PlayerDeaths.CompareTo(item2.PlayerDeaths));
			break;
		case WatchlistSortingBy.Kd:
			Main.Watchlist.Sort((WatchlistItem item1, WatchlistItem item2) => (!_sortOrder.invers) ? item2.Kd.CompareTo(item1.Kd) : item1.Kd.CompareTo(item2.Kd));
			break;
		case WatchlistSortingBy.Reputation:
			Main.Watchlist.Sort((WatchlistItem item1, WatchlistItem item2) => (!_sortOrder.invers) ? item2.PlayerReputation.CompareTo(item1.PlayerReputation) : item1.PlayerReputation.CompareTo(item2.PlayerReputation));
			break;
		}
		AssembleWatchlist();
		_sortOrder.complete = true;
	}

	private void GenerateWatchlist()
	{
		WatchList.Clear();
		SetSort(WatchlistSortingBy.Exp);
		foreach (WatchlistItem item in Main.Watchlist)
		{
			WatchList.Add(new WatchlistBar(item));
		}
	}

	private void AssembleWatchlist()
	{
		WatchList.Clear();
		foreach (WatchlistItem item in Main.Watchlist)
		{
			WatchList.Add(new WatchlistBar(item));
		}
	}

	private void CarrierOverall()
	{
		ui.Picture(new Vector2(26f, 76f), matchResultGUI.result_window[5]);
		ui.Picture(new Vector2(78f, 76f), progressBar);
		ui.ProgressBar(new Vector2(82f, 79f), progressBar.width - 8, (_info.currentXP.Value - OverviewInfo.MinXp(_info.currentXP.Value)) / (OverviewInfo.MaxXp(_info.currentXP.Value) - OverviewInfo.MinXp(_info.currentXP.Value)), matchResultGUI.result_window[1], 0f);
		float num = Globals.I.expTable[OverviewInfo.GetLevel(_info.currentXP.Value)];
		float num2 = Globals.I.expTable[OverviewInfo.GetLevel(_info.currentXP.Value) + 1];
		ui.TextLabel(new Rect(84f, 75f, 100f, 30f), Helpers.SeparateNumericString(num.ToString("F0")), 17, "#000000", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(83f, 75f, 100f, 30f), Helpers.SeparateNumericString(num.ToString("F0")), 17, "#ffffff", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(241f, 75f, 100f, 30f), Helpers.SeparateNumericString(num2.ToString("F0")), 17, "#000000", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(240f, 75f, 100f, 30f), Helpers.SeparateNumericString(num2.ToString("F0")), 17, "#ffffff", TextAnchor.MiddleRight);
		float num3 = (_info.currentXP.Value - OverviewInfo.MinXp(_info.currentXP.Value)) / (OverviewInfo.MaxXp(_info.currentXP.Value) - OverviewInfo.MinXp(_info.currentXP.Value));
		float num4 = (float)(progressBar.width - 8) * num3;
		if (num4 > (float)(progressBar.width - 30))
		{
			num4 = progressBar.width - 30;
		}
		ui.TextLabel(new Rect(num4 + 30f, 97f, 100f, 30f), Helpers.SeparateNumericString(_info.currentXP.Value.ToString("F0")), 17, "#62aeea", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(6f, 57f, progressBar.width, 20f), Language.CarrToTheNextRank, 15, "#999999", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(70f, 57f, progressBar.width, 20f), Helpers.SeparateNumericString((num2 - _info.currentXP.Value).ToString("F0")), 15, "#ffffff", TextAnchor.MiddleRight);
		ui.Picture(new Vector2(26f, 126f), carrerOverall[0]);
		ui.Picture(new Vector2(43f, 140f), bigRanks[_info.CurrentLevel]);
		ui.TextLabel(new Rect(22f, 120f, 160f, 30f), Language.CarrRank, 15, "#cccccc", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(22f, 290f, 160f, 30f), gui.rank_text[OverviewInfo.GetLevel(_info.currentXP.Value)], 15, "#cccccc", TextAnchor.MiddleCenter);
		ui.Picture(new Vector2(212f, 140f), bigRanks[_info.CurrentLevel + 1]);
		ui.TextLabel(new Rect(193f, 120f, 160f, 30f), Language.CarrNextRank, 15, "#999999", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(193f, 290f, 160f, 30f), gui.rank_text[OverviewInfo.GetLevel(_info.currentXP.Value) + 1], 15, "#999999", TextAnchor.MiddleCenter);
		ui.Picture(new Vector2(193f, 126f), carrerOverall[1]);
		if (ui.Button(new Vector2(26f, 326f), carrerOverall[2], carrerOverall[3], null, string.Empty, 13, "#990000").Clicked)
		{
			scrollPos.y = ((int)_info.ratingPlace - 1) * 40;
			_carrierState = CarrierState.RATING;
		}
		ui.Picture(new Vector2(330f, 343f), carrerOverall[9]);
		ui.Picture(new Vector2(25f, 325f), carrerOverall[4]);
		ui.TextLabel(new Rect(25f, 325f, 326f, 22f), Language.CarrPlaceRanking, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(25f, 329f, 326f, 64f), '#' + ((ratingPlaceCached == -1) ? ((int)_info.ratingPlace) : ratingPlaceCached).ToString(), 17, "#d6d6d6_Micra", TextAnchor.MiddleCenter);
		if (ui.Button(new Vector2(26f, 392f), carrerOverall[2], carrerOverall[3], null, string.Empty, 13, "#990000").Clicked)
		{
			_carrierState = CarrierState.ACHIEVEMENTS;
		}
		ui.Picture(new Vector2(330f, 410f), carrerOverall[9]);
		ui.Picture(new Vector2(104f, 392f), carrerOverall[5]);
		ui.TextLabel(new Rect(25f, 392f, 326f, 22f), Language.CarrAchievementComplete, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(25f, 396f, 326f, 64f), AchievementsEngine.OpenedCount(_info), 17, "#d6d6d6_Micra", TextAnchor.MiddleCenter);
		ui.Button(new Vector2(26f, 458f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
		ui.TextLabel(new Rect(25f, 458f, 326f, 22f), Language.CarrAchievementNext, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		int num5 = AchievementsEngine.Closest(_info);
		string empty = string.Empty;
		string content = string.Empty;
		if (num5 != -1)
		{
			empty = Main.UserInfo.achievementsInfos[num5].name;
			content = "(" + Math.Round(AchievementsEngine.Proc(_info, num5) * 100f) + "%)";
		}
		else
		{
			empty = Language.NoSmall;
		}
		ui.TextLabel(new Rect(25f, 455f, 326f, 64f), empty, 15, "#d6d6d6_Micra", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(25f, 475f, 326f, 64f), content, 15, "#d6d6d6_Micra", TextAnchor.MiddleCenter);
		ui.Button(new Vector2(357f, 125f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
		ui.Picture(new Vector2(357f, 125f), carrerOverall[7]);
		ui.TextLabel(new Rect(357f, 125f, 326f, 22f), Language.CarrWTaskComplete, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		ui.TextLabel(new Rect(357f, 129f, 326f, 64f), _info.WtaskOpenedCount, 17, "#d6d6d6_Micra", TextAnchor.MiddleCenter);
		ui.Button(new Vector2(357f, 191f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
		ui.Picture(new Vector2(412f, 210f), carrerOverall[8]);
		ui.TextLabel(new Rect(357f, 191f, 326f, 22f), Language.CarrContractsComplete, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		int i = 0;
		int num6 = 0;
		for (; i < ContractStarsImgs.Length; i++)
		{
			num6 = i switch
			{
				0 => (_info.contractsInfo.CurrentEasyCount < _info.contractsInfo.CurrentEasy.task_counter) ? _info.contractsInfo.CurrentEasyIndex : (_info.contractsInfo.CurrentEasyIndex + 1), 
				1 => (_info.contractsInfo.CurrentNormalCount < _info.contractsInfo.CurrentNormal.task_counter) ? _info.contractsInfo.CurrentNormalIndex : (_info.contractsInfo.CurrentNormalIndex + 1), 
				2 => (_info.contractsInfo.CurrentHardCount < _info.contractsInfo.CurrentHard.task_counter) ? _info.contractsInfo.CurrentHardIndex : (_info.contractsInfo.CurrentHardIndex + 1), 
				_ => 0, 
			};
			ui.Picture(new Vector2(450 + (ContractStarsImgs[0].width + 25) * i, 210f), ContractStarsImgs[i]);
			ui.TextLabel(new Rect(453 + (ContractStarsImgs[0].width + 25) * i, 230f, 20f, 20f), num6.ToString(), 9, "#d1d8e4_Tahoma", TextAnchor.MiddleCenter);
		}
		ui.Button(new Vector2(357f, 258f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
		ui.TextLabel(new Rect(357f, 258f, 326f, 22f), Language.ClansName.ToLower(), 18, "#d6d6d6", TextAnchor.MiddleCenter);
		if (_info.clanID != 0)
		{
			float num7 = ui.CalcWidth(Helpers.GetTag(_info.clanTag), MainGUI.Instance.fontMicra, 12);
			float num8 = num7 + ui.CalcWidth(_info.ClanName, MainGUI.Instance.fontDNC57, 16);
			float num9 = ((float)carrerOverall[2].width - num8) / 2f;
			ui.TextLabel(new Rect(357f + num9, 277f, 326f, 22f), Helpers.GetTag(_info.clanTag), 12, Helpers.GetTagHexColor(_info.clanTag) + "_M", TextAnchor.MiddleLeft);
			ui.TextLabel(new Rect(357f + num7 + num9, 277f, 326f, 22f), _info.ClanName, 16, "#FFFFFF_D", TextAnchor.MiddleLeft);
			string text = "<color=#979797>" + Language.Role + ": </color>" + _info.sClanRole + "  <color=#979797>" + Language.CarrPlace.ToLower() + ": </color>" + _info.ClanPlace + " <color=#979797>" + Language.Earn + ": </color>" + _info.ClanEarnProc * 100f + "%";
			float num10 = ui.CalcWidth(text, MainGUI.Instance.fontDNC57, 14);
			float num11 = num10 + (float)expSmall.width + ui.CalcWidth(Helpers.SeparateNumericString(_info.ClanEarn.ToString()), MainGUI.Instance.fontDNC57, 14);
			float num12 = ((float)carrerOverall[2].width - num11) / 2f - 10f;
			ui.TextLabel(new Rect(367f + num12, 300f, 326f, 20f), text, 14, "#ffffff_D", TextAnchor.MiddleLeft);
			ui.DrawTexture(new Rect(367f + num10 + num12, 304f, expSmall.width, expSmall.height), expSmall);
			ui.TextLabel(new Rect(370f + num10 + (float)expSmall.width + num12, 300f, 100f, 20f), Helpers.SeparateNumericString(_info.ClanEarn.ToString("F0")), 14, "#ffffff_D", TextAnchor.MiddleLeft);
		}
		else
		{
			ui.TextLabel(new Rect(357f, 259f, 326f, 64f), Language.ClansNotInClan, 17, "#979797_D", TextAnchor.MiddleCenter);
		}
		ui.Button(new Vector2(357f, 326f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
		ui.TextLabel(new Rect(357f, 326f, 326f, 22f), Language.CarrSpecialBadges, 18, "#d6d6d6", TextAnchor.MiddleCenter);
		awardScroll.Draw(ui);
		if (ui.TextButton(new Rect(355f, 340f, 40f, 40f), string.Empty).Hover)
		{
			awardScroll.Left();
		}
		if (ui.TextButton(new Rect(650f, 340f, 40f, 40f), string.Empty).Hover)
		{
			awardScroll.Right();
		}
		ui.DrawTexture(new Rect(357f, 57f, infoBG.width, infoBG.height), infoBG);
		ui.DrawTexture(new Rect(364f, 64f, 50f, 50f), avatar);
		if (ui.Button(new Vector2(591f, 63f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrProfile, 15, "#FFFFFF").Clicked)
		{
			if (CVars.IsStandaloneRealm)
			{
				HtmlLayer.Request("?action=profileLink&user_id=" + _info.userID, OpenProfileLink, OnGetProfileLinkFailed, string.Empty, string.Empty);
			}
			else if (!SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--mailru"))
			{
				if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--ok"))
				{
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--kg"))
				{
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fb"))
				{
				}
				else if (SingletoneComponent<Main>.Instance.commandLineArgs.HasValue("--fr"))
				{
				}
				else
				{
				}
			}
		}
		float num13 = 0f;
		if (_info.clanTag != string.Empty)
		{
			num13 = ui.CalcWidth(_info.clanTag, gui.fontDNC57, 21);
			ui.TextField(new Rect(418f, 62f, 326f, 23f), _info.clanTag, 21, "#d40000", TextAnchor.MiddleLeft);
		}
		ui.TextField(new Rect(418f + num13, 62f, 326f, 23f), _info.nick, 21, _info.nickColor, TextAnchor.MiddleLeft);
		showHCOverall = ui.HardcoreToggle(new Vector2(559f, 66f), showHCOverall);
		ui.TextLabel(new Rect(418f, 79f, 326f, 22f), _info.socialInfo.firstName + " " + _info.socialInfo.lastName, 15, "#999999", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(418f, 96f, 326f, 23f), "K:", 15, "#999999", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(430f, 96f, 326f, 23f), Helpers.SeparateNumericString(((!showHCOverall) ? _info.killCount : _info.hcKillCount).ToString()), 15, "#ffffff", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(482f, 96f, 326f, 23f), "D:", 15, "#999999", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(494f, 96f, 326f, 23f), Helpers.SeparateNumericString(((!showHCOverall) ? _info.deathCount : _info.hcDeathCount).ToString()), 15, "#ffffff", TextAnchor.MiddleLeft);
		float num14;
		if (showHCOverall)
		{
			num14 = ((!(_info.hcDeathCount > 0)) ? ((float)(int)_info.hcKillCount) : ((float)(int)_info.hcKillCount / (float)(int)_info.hcDeathCount));
		}
		else
		{
			num14 = ((!(_info.deathCount > 0)) ? ((float)(int)_info.killCount) : ((float)(int)_info.killCount / (float)(int)_info.deathCount));
		}
		ui.TextLabel(new Rect(546f, 96f, 326f, 23f), "K/D:", 15, "#999999", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(570f, 96f, 326f, 23f), num14.ToString("F2"), 15, "#ffffff", TextAnchor.MiddleLeft);
		if (_info.userID != Main.UserInfo.userID)
		{
			ui.VoteWidget(new Vector2(575f, 93f), _info.userID, _info.repa);
			float width = CWGUI.p.FavoriteButton.normal.background.width;
			float height = CWGUI.p.FavoriteButton.normal.background.height;
			if (ui.Button(new Rect(656f, 95f, width, height), string.Empty, (!Main.UserInfo.WatchlistUsersId.Contains(_info.userID)) ? CWGUI.p.NotFavoriteButton : CWGUI.p.FavoriteButton))
			{
				object[] args = new object[7]
				{
					(int)_info.userID,
					_info.PlayerLevel,
					(int)_info.playerClass,
					_info.clanTag,
					_info.nick,
					_info.socialInfo.firstName,
					_info.socialInfo.lastName
				};
				WatchlistManager.AddRemovePlayer(args);
			}
		}
		else
		{
			ui.VoteWidget(new Vector2(575f, 93f), Main.UserInfo.userID.Value, _info.repa.Value);
		}
		if (!(_info.banned != 0))
		{
			return;
		}
		Int obj = _info.bannedUntil - HtmlLayer.serverUtc;
		if (obj > 0 || _info.bannedUntil < 0)
		{
			ui.Button(new Vector2(357f, 393f), carrerOverall[2], carrerOverall[2], null, string.Empty, 13, "#990000");
			Rect position = new Rect(376f, 401f, carrerOverall[10].width, carrerOverall[10].height);
			ui.DrawTexture(position, carrerOverall[10]);
			string content2 = ((!(_info.bannedUntil < 0)) ? MainGUI.Instance.SecondsTostringDDHHMMSS(obj) : "PERMANENT");
			ui.TextLabel(new Rect(447f, 435f, 150f, 23f), content2, 15, "#bb0000", TextAnchor.LowerCenter);
			if (!string.IsNullOrEmpty(_info.bannedReason) && position.Contains(ui.MousePosition))
			{
				ui.Label(new Rect(326 + carrerOverall[10].width / 2, 385f, 100f, 10f), _info.bannedReason, CWGUI.p.awardsStyle);
			}
		}
	}

	private void OpenProfileLink(string text, string url)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		Godot.OS.ShellOpen(dictionary["url"] as string);
	}

	private void OnGetProfileLinkFailed(Exception e, string url = "")
	{
		CW.Port.Log.Error("cant get profile link");
	}

	private void CarrierRating()
	{
		if (_showWatchlist && !_sortOrder.complete)
		{
			WatchlistSorting();
		}
		ui.DrawTexture(new Rect(25f, 56f, top_bg.width, top_bg.height), top_bg);
		ui.DrawTexture(new Rect(30f, 57f, ratingRecord[15].width, ratingRecord[15].height), ratingRecord[15]);
		searchTerm = ui.TextField(new Rect(38f, 56f, 180f, 25f), searchTerm, 15, "#FFFFFF", TextAnchor.MiddleCenter, editable: true, selectable: true);
		if (searchTerm == string.Empty)
		{
			UiState.enabled = false;
		}
		if (ui.Button(new Rect(221f, 56f, 32f, 24f), string.Empty, I.RatingStyles.RatingOnlineBtn))
		{
			top100type = 0;
			Main.AddDatabaseRequest<LoadRating>(new object[6] { top100type, searchTerm, false, false, showHCOverall, _isSeasonRating });
		}
		UiState.enabled = true;
		ui.DrawTexture(new Rect(228f, 60f, ratingRecord[17].width, ratingRecord[17].height), ratingRecord[17]);
		I.RatingStyles.RatingLabel.fontSize = 16;
		_top100labelBuilder.Remove(0, _top100labelBuilder.Length);
		_top100labelBuilder.AppendLine((!_isSeasonRating) ? top100 : (Language.Season + " " + top100));
		ui.Label(new Rect(233f, 65f, 200f, 28f), _top100labelBuilder.ToString(), I.RatingStyles.RatingLabel);
		I.RatingStyles.RatingLabel.fontSize = 20;
		float width = gui.server_window[1].width;
		float height = gui.server_window[1].height;
		int num = ((!SingletoneComponent<Globals>.Instance.IsSeasonGoing) ? 438 : 403);
		Rect onHoverRect = new Rect(num, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnTop, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		if (ui.Button(new Vector2(num, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			top100type = 0;
			top100 = "ТОР 300";
			_showWatchlist = false;
		}
		ui.TextLabel(new Rect(num - 2, 58f, gui.server_window[1].width, gui.server_window[1].height), Language.CarrTOP, 14, "#FFFFFF", TextAnchor.MiddleCenter);
		if (SingletoneComponent<Globals>.Instance.IsSeasonGoing)
		{
			onHoverRect.Set(438f, 57f, width, height);
			if (onHoverRect.Contains(ui.MousePosition))
			{
				Helpers.Hint(onHoverRect, Language.SeasonTop, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
			}
			if (ui.Button(new Vector2(438f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
			{
				_isSeasonRating = !_isSeasonRating;
				Main.AddDatabaseRequest<LoadRating>(new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					false,
					_isSeasonRating
				});
				_showWatchlist = false;
			}
			int num2 = ((!_isSeasonRating) ? 19 : 20);
			ui.Picture(new Vector2(445f, 60f), ratingRecord[num2]);
		}
		onHoverRect.Set(473f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnHardcore, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		showHCOverall = ui.HardcoreToggle(new Vector2(473f, 57f), showHCOverall, ref forceReloadrating, ref forceReloadHCRating);
		if (forceReloadHCRating)
		{
			HCRatingSuffix = " HC";
			top100type = 0;
			Main.AddDatabaseRequest<LoadRating>(new object[6]
			{
				top100type,
				string.Empty,
				false,
				false,
				true,
				_isSeasonRating
			});
			forceReloadHCRating = false;
		}
		if (forceReloadrating)
		{
			HCRatingSuffix = string.Empty;
			top100type = 0;
			Main.AddDatabaseRequest<LoadRating>(new object[6]
			{
				top100type,
				string.Empty,
				false,
				false,
				false,
				_isSeasonRating
			});
			top100 = "ТОР 300";
			ratingLoaded = true;
			forceReloadrating = false;
			HCRatingSuffix = string.Empty;
		}
		onHoverRect.Set(508f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnTopOnline, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		if (ui.Button(new Vector2(508f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			top100 = "ТОР ONLINE";
			top100type = 0;
			Main.AddDatabaseRequest<LoadRating>(new object[6]
			{
				top100type,
				string.Empty,
				false,
				true,
				false,
				_isSeasonRating
			});
			showHCOverall = false;
			_showWatchlist = false;
		}
		ui.Picture(new Vector2(513f, 59f), ratingRecord[14]);
		onHoverRect.Set(542f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnTopFriends, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		if (ui.Button(new Vector2(542f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			top100type = 0;
			Main.AddDatabaseRequest<LoadRating>(new object[6]
			{
				top100type,
				string.Empty,
				true,
				false,
				false,
				_isSeasonRating
			});
			top100 = Language.CarrTopFriends;
			showHCOverall = false;
			_showWatchlist = false;
		}
		ui.Picture(new Vector2(548f, 62f), ratingRecord[16]);
		onHoverRect.Set(576f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnTopYourPosition, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		if (ui.Button(new Vector2(576f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			scrollPos.y = ((int)_info.ratingPlace - 1) * 40;
			_showWatchlist = false;
		}
		ui.Picture(new Vector2(588f, 61f), ratingRecord[18]);
		onHoverRect.Set(611f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnFavorites, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Left, 0f, 0f);
		}
		if (ui.Button(new Vector2(611f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			if (_showWatchlist)
			{
				return;
			}
			if (_watchlistLoaded)
			{
				_showWatchlist = true;
				top100 = Language.HintRatingBtnFavorites.ToUpper();
				return;
			}
			EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.WatchlistLoadingTitle, Language.WatchlistLoadingBody, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
			Main.AddDatabaseRequestCallBack<LoadWatchlist>(() =>
			{
				EventFactory.Call("HidePopup", new Popup(WindowsID.LoadRating, Language.WatchlistLoadingTitle, Language.WatchlistLoadedBody, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
				GenerateWatchlist();
				_showWatchlist = true;
				_watchlistLoaded = true;
				top100 = Language.HintRatingBtnFavorites.ToUpper();
			}, () =>
			{
			}, new object[0]);
		}
		ui.DrawTexture(new Rect(615f, 58f, CWGUI.p.FavoriteIcon.width, CWGUI.p.FavoriteIcon.height), CWGUI.p.FavoriteIcon);
		onHoverRect.Set(652f, 57f, width, height);
		if (onHoverRect.Contains(ui.MousePosition))
		{
			Helpers.Hint(onHoverRect, Language.HintRatingBtnRefresh, CWGUI.p.standartDNC5714, Helpers.HintAlignment.Rigth, 0f, 0f);
		}
		UiState.enabled = _ratingRefreshCooldown + 5f < (CW.Port.GameTime.realtimeSinceStartup);
		if (ui.Button(new Vector2(652f, 57f), gui.server_window[1], gui.server_window[2], gui.server_window[17], string.Empty).Clicked)
		{
			_ratingRefreshCooldown = (CW.Port.GameTime.realtimeSinceStartup);
			if (_showWatchlist)
			{
				EventFactory.Call("ShowPopup", new Popup(WindowsID.LoadRating, Language.WatchlistLoadingTitle, Language.WatchlistLoadingBody, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
				Main.AddDatabaseRequestCallBack<LoadWatchlist>(() =>
				{
					EventFactory.Call("HidePopup", new Popup(WindowsID.LoadRating, Language.WatchlistLoadingTitle, Language.WatchlistLoadedBody, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
					GenerateWatchlist();
				}, () =>
				{
				}, new object[0]);
			}
			else
			{
				top100type = 0;
				Main.AddDatabaseRequest<LoadRating>(new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					showHCOverall,
					_isSeasonRating
				});
				top100 = "ТОР 300";
			}
		}
		UiState.enabled = true;
		Color color = ui.color;
		if (_ratingRefreshCooldown > 0f)
		{
			ui.color = new Color(1f, ((CW.Port.GameTime.realtimeSinceStartup) - _ratingRefreshCooldown) / 5f, ((CW.Port.GameTime.realtimeSinceStartup) - _ratingRefreshCooldown) / 5f);
		}
		ui.Picture(new Vector2(659f, 61f), gui.server_window[9]);
		ui.color = color;
		ui.TextLabel(new Rect(65f, 80f, 70f, 25f), Language.CarrPlace, 18, "#9d9d9d");
		ui.TextLabel(new Rect(120f, 80f, 35f, 25f), Language.CarrLVL, 18, "#9d9d9d");
		ui.TextLabel(new Rect(148f, 80f, 70f, 25f), Language.CarrItemName, 18, "#9d9d9d");
		if (ui.TextButton(new Rect(306f, 80f, 70f, 25f), Language.CarrPoints, 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleLeft).Clicked)
		{
			if (_showWatchlist)
			{
				SetSort(WatchlistSortingBy.Exp);
			}
			else
			{
				top100type = 1;
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					showHCOverall,
					_isSeasonRating
				});
				top100 = Language.CarrTop100EXP + HCRatingSuffix;
			}
		}
		if (ui.TextButton(new Rect(377f, 80f, 70f, 25f), Language.CarrKills, 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleLeft).Clicked)
		{
			if (_showWatchlist)
			{
				SetSort(WatchlistSortingBy.Kill);
			}
			else
			{
				top100type = 2;
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					showHCOverall,
					_isSeasonRating
				});
				top100 = Language.CarrTop100Kills + HCRatingSuffix;
			}
		}
		if (!_isSeasonRating && ui.TextButton(new Rect(447f, 80f, 70f, 25f), Language.CarrDeath, 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleLeft).Clicked)
		{
			if (_showWatchlist)
			{
				SetSort(WatchlistSortingBy.Death);
			}
			else
			{
				top100type = 3;
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					showHCOverall,
					_isSeasonRating
				});
				top100 = Language.CarrTop100Death + HCRatingSuffix;
			}
		}
		int num3 = ((!_isSeasonRating) ? 517 : 457);
		if (ui.TextButton(new Rect(num3, 80f, 70f, 25f), "K/D", 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleLeft).Clicked)
		{
			if (_showWatchlist)
			{
				SetSort(WatchlistSortingBy.Kd);
			}
			else
			{
				top100type = 4;
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					showHCOverall,
					_isSeasonRating
				});
				top100 = Language.CarrTop100KD + HCRatingSuffix;
			}
		}
		if (_isSeasonRating)
		{
			Rect rect = new Rect(560f, 80f, 90f, 25f);
			string text = Language.SeasonReward.Substring(0, Language.SeasonReward.IndexOf(' '));
			ui.TextField(rect, text, 18, "#9d9d9d", TextAnchor.MiddleLeft);
			rect.y = 93f;
			string text2 = Language.SeasonReward.Substring(Language.SeasonReward.IndexOf(' ') + 1);
			ui.TextField(rect, text2, 18, "#9d9d9d", TextAnchor.MiddleLeft);
		}
		else if (ui.TextButton(new Rect(565f, 80f, 90f, 25f), Language.CarrReputation, 18, "#9d9d9d", "#FFFFFF", TextAnchor.MiddleLeft).Clicked)
		{
			if (_showWatchlist)
			{
				SetSort(WatchlistSortingBy.Reputation);
			}
			else
			{
				top100type = 5;
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					false,
					_isSeasonRating
				});
				top100 = Language.CarrTop100Rep;
				showHCOverall = false;
			}
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		if (_showWatchlist)
		{
			WatchList.Draw(ui);
		}
		else
		{
			TopRatingList.Draw(ui);
		}
	}

	private void CarrierAchievementsHint()
	{
		if (lastIndex != -1)
		{
			ui.color = new Color(1f, 1f, 1f, popup.visibility);
			if (mousePos.x >= (float)(CW.Port.Display.width / 2) && mousePos.y >= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(mousePos.x - (float)popup_background.width, (float)CW.Port.Display.height - mousePos.y, popup_background.width, popup_background.height));
			}
			else if (mousePos.x <= (float)(CW.Port.Display.width / 2) && mousePos.y >= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(mousePos.x, (float)CW.Port.Display.height - mousePos.y, popup_background.width, popup_background.height));
			}
			else if (mousePos.x >= (float)(CW.Port.Display.width / 2) && mousePos.y <= (float)(CW.Port.Display.height / 2))
			{
				ui.BeginGroup(new Rect(mousePos.x - (float)popup_background.width, (float)CW.Port.Display.height - mousePos.y - (float)popup_background.height, popup_background.width, popup_background.height));
			}
			else
			{
				ui.BeginGroup(new Rect(mousePos.x, (float)CW.Port.Display.height - mousePos.y - (float)popup_background.height, popup_background.width, popup_background.height));
			}
			ui.Picture(new Vector2(0f, 0f), popup_background);
			ui.Picture(new Vector2(11f, 11f), popup_title);
			ui.PictureCentered(new Vector2(170f, 163f), achievementsBig[lastIndex], Vector2.one);
			ui.TextLabel(new Rect(25f, 12f, 300f, 50f), _info.achievementsInfos[lastIndex].name, 19, "#c9c9c9");
			ui.TextLabel(new Rect(-105f, 12f, 400f, 50f), Helpers.SeparateNumericString(_info.achievementsInfos[lastIndex].prize.ToString()), 19, "#ffa200", TextAnchor.UpperRight);
			ui.TextLabel(new Rect(-34f, 300f, 400f, 50f), _info.achievementsInfos[lastIndex].description, 16, "#c9c9c9", TextAnchor.UpperCenter);
			float num = _info.achievementsInfos[lastIndex].current;
			float num2 = _info.achievementsInfos[lastIndex].count;
			if (_info.achievementsInfos[lastIndex].type == AchievementType.onlineTime)
			{
				num = _info.userStats.timeOnline / 3600;
				num2 = _info.achievementsInfos[lastIndex].count / 3600;
			}
			if (_info.achievementsInfos[lastIndex].type == AchievementType.wtaskComplete)
			{
				num = Mathf.Min(_info.WtaskOpenedCount, num2);
			}
			if (num > num2)
			{
				num = num2;
			}
			string content = num.ToString("F0") + "/" + num2.ToString("F0");
			float proc = num / num2;
			if (_info.achievementsInfos[lastIndex].current != _info.achievementsInfos[lastIndex].count)
			{
				ui.ProgressDoubleTextured(new Vector2(20f, 336f), 300f, proc, gui.wtask_icon[1], gui.wtask_icon[2], gui.wtask_icon[4], gui.wtask_icon[5]);
				ui.TextLabel(new Rect(-4f, 331f, gui.wtask_popup.width, 20f), content, 14, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(-5f, 330f, gui.wtask_popup.width, 20f), content, 14, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(-5f, 331f, gui.wtask_popup.width, 20f), content, 14, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			else
			{
				ui.ProgressDoubleTextured(new Vector2(20f, 336f), 300f, 1f, gui.wtask_icon[1], gui.wtask_icon[2], gui.wtask_icon[4], gui.wtask_icon[5]);
				ui.TextLabel(new Rect(-4f, 331f, gui.wtask_popup.width, 20f), Language.Completed + "!", 14, "#000000_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(-5f, 331f, gui.wtask_popup.width, 20f), Language.Completed + "!", 14, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			ui.Picture(new Vector2(297f, 13f), gui.crIcon);
			ui.EndGroup();
			lastIndex = -1;
		}
		else
		{
			popup.Hide(0.5f, 0f);
		}
	}

	private void CarrierContracts(OverviewInfo userInfo)
	{
		Rect rect = new Rect(21f, 52f, 665f, 470f);
		Rect rect2 = new Rect(0f, 0f, rect.width, rect.height);
		ui.BeginGroup(rect);
		ui.Picture(new Vector2((Class_Button[0].width - Class_Button[3].width) / 2, (Class_Button[3].height - Class_Button[0].height) / 2 - 2), Class_Button[3]);
		ui.Button(new Vector2(0f, -2f), Class_Button[0], Class_Button[1], Class_Button[2], Language.CarrDaily, 12, "#000000");
		ui.Picture(new Vector2(rect2.center.x - (float)(stats[1].width / 2), 0f), stats[1]);
		ui.Picture(new Vector2(2f, 35f), ContractImgs[2]);
		ui.Picture(new Vector2(rect2.center.x - (float)(ContractImgs[3].width / 2), 35f), ContractImgs[3]);
		if (Main.UserInfo.socialID == userInfo.socialID)
		{
			ui.TextLabel(new Rect(rect2.center.x - 80f, 31f, 190f, 100f), gui.SecondsToStringHHHMMSS((Main.UserInfo.contractsInfo.DeltaTime >= 0) ? Main.UserInfo.contractsInfo.DeltaTime : 0), 22, "#FFFFFF_Micra");
		}
		if (PopupGUI.IsAnyPopupShow || Main.IsGameLoaded)
		{
			UiState.enabled = false;
		}
		if (userInfo.userID == Main.UserInfo.userID && ui.Button(new Rect(458f, 36f, UpdateContractBtn.normal.background.width, UpdateContractBtn.normal.background.height), string.Empty, UpdateContractBtn))
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.UpdateContracts, Language.CarrUpdateContractsPopupHeader, string.Empty, PopupState.updateContracts, isError: false, Closable: true, string.Empty, string.Empty));
		}
		UiState.enabled = true;
		ui.TextLabel(new Rect(4f, 35f, 200f, 50f), Language.CarrCurrentContractsCAPS, 16, "#92c4fe");
		ui.TextLabel(new Rect(rect2.xMax - 205f, 35f, 200f, 50f), Language.CarrContractRefreshDescr0, 16, "#dddddd", TextAnchor.UpperRight);
		ui.Picture(new Vector2(2f, 315f), ContractImgs[2]);
		ui.TextLabel(new Rect(4f, 315f, 200f, 100f), Language.CarrNextContractsCAPS, 16, "#92c4fe");
		ui.TextLabel(new Rect(65f, 410f, 530f, 25f), Language.CarrContractRefreshDescr1, 15, "#FFFFFF", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(65f, 430f, 530f, 25f), Language.CarrContractRefreshDescr2, 15, "#FFFFFF", TextAnchor.UpperCenter);
		ui.TextLabel(new Rect(65f, 450f, 530f, 25f), Language.CarrContractRefreshDescr3, 15, "#FFFFFF", TextAnchor.UpperCenter);
		for (int i = 0; i < 3; i++)
		{
			ui.BeginGroup(new Rect(50 + i * 195, 55f, 195f, 355f));
			CarrierOneContractGUI(userInfo, i, GetContract(userInfo, i), GetContractID(userInfo, i));
			ui.EndGroup();
		}
		ui.EndGroup();
	}

	private void CarrierAchivements()
	{
		ui.Picture(new Vector2(663f, 55f), statsScrollbarBg);
		int num = 1676;
		if (ach_scrollPos.y > (float)num)
		{
			scrollPos.y = num;
		}
		ach_scrollPos = ui.BeginScrollView(new Rect(23f, 58f, 657f, 458f), ach_scrollPos, new Rect(0f, 0f, 200f, num));
		AchievementDraw(new Vector2(2f, 0f), 28);
		AchievementDraw(new Vector2(128f, 0f), 29);
		AchievementDraw(new Vector2(254f, 0f), 30);
		AchievementDraw(new Vector2(380f, 0f), 31);
		AchievementDraw(new Vector2(506f, 0f), 32);
		AchievementDraw(new Vector2(2f, 61f), 33);
		AchievementDraw(new Vector2(128f, 61f), 34);
		AchievementDraw(new Vector2(254f, 61f), 35);
		AchievementDraw(new Vector2(380f, 61f), 36);
		AchievementDraw(new Vector2(506f, 61f), 37);
		AchievementDraw(new Vector2(2f, 123f), 38);
		AchievementDraw(new Vector2(128f, 123f), 39);
		AchievementDraw(new Vector2(254f, 123f), 40);
		AchievementDraw(new Vector2(380f, 123f), 41);
		AchievementDraw(new Vector2(506f, 123f), 42);
		AchievementDraw(new Vector2(2f, 185f), 43);
		AchievementDraw(new Vector2(128f, 185f), 44);
		AchievementDraw(new Vector2(254f, 185f), 45);
		AchievementDraw(new Vector2(380f, 185f), 46);
		AchievementDraw(new Vector2(506f, 185f), 47);
		AchievementDraw(new Vector2(193f, 247f), 48);
		AchievementDraw(new Vector2(321f, 247f), 49);
		ui.BeginGroup(new Rect(0f, 302f, 657f, 1361f));
		AchievementDraw(new Vector2(14f, 0f), 0);
		AchievementDraw(new Vector2(259f, 12f), 1);
		AchievementDraw(new Vector2(482f, 32f), 2);
		AchievementDraw(new Vector2(243f, 857f), 3);
		AchievementDraw(new Vector2(110f, 144f), 4);
		AchievementDraw(new Vector2(377f, 23f), 5);
		AchievementDraw(new Vector2(327f, 130f), 6);
		AchievementDraw(new Vector2(-3f, 282f), 7);
		AchievementDraw(new Vector2(410f, 352f), 8);
		AchievementDraw(new Vector2(513f, 244f), 9);
		AchievementDraw(new Vector2(116f, 362f), 10);
		AchievementDraw(new Vector2(277f, 753f), 11);
		AchievementDraw(new Vector2(154f, 753f), 12);
		AchievementDraw(new Vector2(398f, 753f), 13);
		AchievementDraw(new Vector2(231f, 664f), 14);
		AchievementDraw(new Vector2(9f, 505f), 15);
		AchievementDraw(new Vector2(524f, 503f), 16);
		AchievementDraw(new Vector2(270f, 422f), 17);
		AchievementDraw(new Vector2(247f, 227f), 18);
		AchievementDraw(new Vector2(110f, 10f), 19);
		AchievementDraw(new Vector2(281f, 980f), 20);
		AchievementDraw(new Vector2(546f, 156f), 21);
		AchievementDraw(new Vector2(19f, 162f), 22);
		AchievementDraw(new Vector2(128f, 886f), 23);
		AchievementDraw(new Vector2(447f, 891f), 24);
		AchievementDraw(new Vector2(459f, 638f), 25);
		AchievementDraw(new Vector2(37f, 638f), 26);
		AchievementDraw(new Vector2(247f, 559f), 27);
		AchievementDraw(new Vector2(136f, 254f), 50);
		AchievementDraw(new Vector2(404f, 252f), 51);
		AchievementDraw(new Vector2(393f, 488f), 52);
		AchievementDraw(new Vector2(125f, 488f), 53);
		AchievementDraw(new Vector2(10f, 732f), 54);
		AchievementDraw(new Vector2(501f, 753f), 55);
		AchievementDraw(new Vector2(2f, 982f), 56);
		AchievementDraw(new Vector2(379f, 986f), 57);
		AchievementDraw(new Vector2(182f, 1111f), 58);
		AchievementDraw(new Vector2(332f, 1124f), 59);
		AchievementDraw(new Vector2(17f, 1237f), 60);
		AchievementDraw(new Vector2(142f, 1242f), 61);
		AchievementDraw(new Vector2(261f, 1242f), 62);
		AchievementDraw(new Vector2(381f, 1242f), 63);
		AchievementDraw(new Vector2(513f, 1235f), 64);
		ui.EndGroup();
		ui.EndScrollView();
	}

	private void CarrierSkills()
	{
		if (Selected_prof == 5)
		{
			ui.Picture(new Vector2(Sk_x + 3 + SKB_width * 0, Sk_y + Class_Button[0].height / 2), Class_Button[3]);
		}
		else
		{
			ui.Picture(new Vector2(Sk_x + 3 + SKB_width * (Selected_prof + 1), Sk_y + Class_Button[0].height / 2), Class_Button[3]);
		}
		gui.skin.button.active.textColor = Color.black;
		if (ui.Button(new Vector2(Sk_x + SKB_width * 1, Sk_y), (Selected_prof != 0) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], ClassName[0], 12, "#000000").Clicked && Selected_prof != 0)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 0;
		}
		if (ui.Button(new Vector2(Sk_x + SKB_width * 2, Sk_y), (Selected_prof != 1) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], Language.CarrStormtrooper + " ", 12, "#000000").Clicked && Selected_prof != 1)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 1;
		}
		if (ui.Button(new Vector2(Sk_x + SKB_width * 3, Sk_y), (Selected_prof != 2) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], Language.CarrDestroyer, 12, "#000000").Clicked && Selected_prof != 2)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 2;
		}
		if (ui.Button(new Vector2(Sk_x + SKB_width * 4, Sk_y), (Selected_prof != 3) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], Language.CarrSniper + " ", 12, "#000000").Clicked && Selected_prof != 3)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 3;
		}
		if (ui.Button(new Vector2(Sk_x + SKB_width * 5, Sk_y), (Selected_prof != 4) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], Language.CarrArmorer + " ", 12, "#000000").Clicked && Selected_prof != 4)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 4;
		}
		if (ui.Button(new Vector2(Sk_x + SKB_width * 0, Sk_y), (Selected_prof != 5) ? Class_Button[0] : Class_Button[2], Class_Button[1], Class_Button[2], Language.CarrCareerist + " ", 12, "#000000").Clicked && Selected_prof != 5)
		{
			Selected_skill[0] = -1;
			Selected_skill[1] = -1;
			Selected_prof = 5;
		}
		gui.skin.button.active.textColor = Color.white;
		if (Selected_prof < Class_ICON.Length)
		{
			ui.Picture(new Vector2(30f, 80f), Class_ICON[Selected_prof]);
		}
		ui.Picture(new Vector2(SKW_x, SKW_y), Class_backgr_balance[0]);
		ui.TextLabel(new Rect(SKW_x + Class_backgr_balance[0].width / 2 - 40, SKW_y + 3, 100f, 50f), Language.CarrCurrentBalance, 14);
		if (ui.Button(new Vector2(SKW_x + 202, SKW_y + 4), Class_backgr_balance[1], Class_backgr_balance[2], null, string.Empty).Clicked && Main.UserInfo.userID == _info.userID)
		{
			EventFactory.Call("ShowBankGUI");
		}
		ui.Picture(new Vector2(SKW_x + 10, SKW_y + 31), Class_backgr_balance[6]);
		ui.TextLabel(new Rect(SKW_x - 25, SKW_y + 28, 100f, 50f), (_info.SP == null) ? "-" : _info.SP.ToString(), 37, "#FFFFFF", TextAnchor.MiddleRight);
		ui.Picture(new Vector2(SKW_x + 80, SKW_y + 33), Class_backgr_balance[3]);
		ui.TextLabel(new Rect(SKW_x + 107, SKW_y + 18, 90f, 50f), Helpers.SeparateNumericString(_info.CR.ToString()), 19, "#FFFFFF", TextAnchor.MiddleRight);
		ui.TextLabel(new Rect(SKW_x + 107, SKW_y + 38, 90f, 50f), Helpers.SeparateNumericString(_info.GP.ToString()), 19, "#FFFFFF", TextAnchor.MiddleRight);
		ui.Picture(new Vector2(SKW_x + 200, SKW_y + 31), Class_backgr_balance[4]);
		ui.Picture(new Vector2(SKW_x + 201, SKW_y + 52), Class_backgr_balance[5]);
		int num = 10 + Class_backgr_balance[0].height;
		ui.Picture(new Vector2(SKW_x, SKW_y + num), Class_backgr_progress[0]);
		if (!Main.IsGameLoaded && Main.UserInfo.userID == _info.userID && ui.Button(new Vector2(SKW_x + 202, SKW_y + 103), Skills_reset_button[0], Skills_reset_button[1], Skills_reset_button[1], string.Empty).Clicked)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, Language.CarrResetSkills, string.Empty, PopupState.resetSkills, isError: false, Closable: true, string.Empty, string.Empty));
			RecalcProgress();
		}
		ui.TextLabel(new Rect(SKW_x + 90, SKW_y + 3 + num, 75f, 50f), Language.CarrBootSkills, 14);
		for (int i = 0; i < ClassName.Length - 1; i++)
		{
			bool flag = false;
			flag = ((currentPlayerClass == TranslatePlayerClass(i)) ? true : false);
			if (!flag)
			{
				ui.TextLabel(new Rect(SKW_x + 10, SKW_y + 23 + 21 * i + num, 100f, 50f), ClassName[i], 12, "#999999");
			}
			else
			{
				ui.TextLabel(new Rect(SKW_x + 10, SKW_y + 23 + 21 * i + num, 100f, 50f), ClassName[i], 12);
			}
			if (flag)
			{
				ui.Picture(new Vector2(SKW_x + 4, SKW_y + 25 + 21 * i + num), Class_backgr_progress[3]);
			}
			ui.Picture(new Vector2(SKW_x + 75, SKW_y + 29 + 21 * i + num), Class_backgr_progress[1]);
			ui.BeginGroup(new Rect(SKW_x + 75, SKW_y + 29 + 21 * i + num, 3 * GetProgress(TranslatePlayerClass(i)), Class_backgr_progress[2].height));
			ui.Picture(new Vector2(0f, 0f), Class_backgr_progress[2]);
			ui.EndGroup();
		}
		int num2 = Class_backgr_balance[0].height + Class_backgr_progress[0].height;
		ui.Picture(new Vector2(SKW_x - 59, SKW_y + 20 + num2), Class_backgr_description[0]);
		string text = string.Empty;
		ui.TextLabel(new Rect(SKW_x + 10 + 3, SKW_y + 115 + num2, 200f, 20f), Language.CarrBonus, 14, "#7EFF00");
		if (Selected_skill[0] != -1 && Selected_skill[1] != -1)
		{
			ui.Picture(new Vector2(SKW_x + 186, SKW_y + 124 + num2), GetSelectedIcon());
		}
		if (GetSelectedSkill() != -1)
		{
			if (_info.skillsInfos[GetSelectedSkill()].name != null)
			{
				if (_info.skillsInfos[GetSelectedSkill()].name[0] == '!')
				{
					text = _info.skillsInfos[GetSelectedSkill()].name;
					ui.TextLabel(new Rect(SKW_x + 10, SKW_y + 8 + num2, 220f, 50f), text.Substring(1, text.Length - 1).ToUpper(), 14, "#FFFFFF", TextAnchor.MiddleCenter);
				}
				else
				{
					ui.TextLabel(new Rect(SKW_x + 10, SKW_y + 8 + num2, 220f, 50f), _info.skillsInfos[GetSelectedSkill()].name.ToUpper(), 14, "#FFFFFF", TextAnchor.MiddleCenter);
				}
			}
			if (_info.skillsInfos[GetSelectedSkill()].function != null)
			{
				ui.TextLabel(new Rect(SKW_x + 10 + 3, SKW_y + 44 + num2, 218f, 80f), _info.skillsInfos[GetSelectedSkill()].function, 16, "#999999");
			}
			if (_info.skillsInfos[GetSelectedSkill()].bonus != null)
			{
				ui.TextLabel(new Rect(SKW_x + 10 + 3, SKW_y + 132 + num2, 175f, 60f), _info.skillsInfos[GetSelectedSkill()].bonus, 14);
			}
			if (_info.skillsInfos[GetSelectedSkill()].Unlocked)
			{
				if (_info.skillsInfos[GetSelectedSkill()].isPremium)
				{
					if (_info.skillsInfos[GetSelectedSkill()].rentEnd > 0)
					{
						int seconds = _info.skillsInfos[GetSelectedSkill()].rentEnd - HtmlLayer.serverUtc;
						ui.TextLabel(new Rect(SKW_x + 135, SKW_x + 40, 100f, 20f), gui.SecondsToStringHHHMMSS(seconds), 13, "#ffffff", TextAnchor.MiddleCenter);
						ui.Picture(new Vector2(SKW_x + 135, SKW_x + 35), stats[1]);
						ui.TextLabel(new Rect(SKW_x, SKW_x + 40, 100f, 20f), Language.CarrRentTime, 13, "#ffffff", TextAnchor.MiddleCenter);
					}
					else
					{
						ui.TextLabel(new Rect(SKW_x, SKW_x + 40, 100f, 20f), Language.CarrUnlocked, 13, "#ffffff", TextAnchor.MiddleCenter);
					}
				}
				else
				{
					ui.TextLabel(new Rect(SKW_x, SKW_x + 40, 100f, 20f), Language.CarrUnlocked, 13, "#ffffff", TextAnchor.MiddleCenter);
				}
			}
			else
			{
				ui.TextLabel(new Rect(SKW_x + 10, SKW_y + 176 + num2, 100f, 50f), Language.Cost, 14, "#92C5FF");
				if (_info.skillsInfos[GetSelectedSkill()].rentTime == null)
				{
					ui.Picture(new Vector2(SKW_x + 35, SKW_y + 208 + num2), Class_backgr_description[1]);
					ui.Picture(new Vector2(SKW_x + 113, SKW_y + 198 + num2), Class_backgr_description[2]);
					ui.Picture(new Vector2(SKW_x + 114, SKW_y + 219 + num2), Class_backgr_description[3]);
					if (_info.SP != null)
					{
						ui.TextLabel(new Rect(SKW_x - 65, SKW_y + 197 + num2, 100f, 50f), _info.skillsInfos[GetSelectedSkill()].SP.ToString(), 30, (!(_info.SP < _info.skillsInfos[GetSelectedSkill()].SP)) ? "#FFFFFF" : "#FF0000", TextAnchor.MiddleRight);
					}
					if (_info.CR < _info.skillsInfos[GetSelectedSkill()].CR)
					{
						ui.TextLabel(new Rect(SKW_x + 61, SKW_y + 200 + num2, 50f, 20f), Helpers.SeparateNumericString(_info.skillsInfos[GetSelectedSkill()].CR.ToString()), 16, "#FF0000", TextAnchor.MiddleRight);
					}
					else
					{
						ui.TextLabel(new Rect(SKW_x + 61, SKW_y + 200 + num2, 50f, 20f), Helpers.SeparateNumericString(_info.skillsInfos[GetSelectedSkill()].CR.ToString()), 16, "#FFFFFF", TextAnchor.MiddleRight);
					}
					if (_info.GP < _info.skillsInfos[GetSelectedSkill()].GP)
					{
						ui.TextLabel(new Rect(SKW_x + 61, SKW_y + 220 + num2, 50f, 20f), Helpers.SeparateNumericString(_info.skillsInfos[GetSelectedSkill()].GP.ToString()), 16, "#FF0000", TextAnchor.MiddleRight);
					}
					else
					{
						ui.TextLabel(new Rect(SKW_x + 61, SKW_y + 220 + num2, 50f, 20f), Helpers.SeparateNumericString(_info.skillsInfos[GetSelectedSkill()].GP.ToString()), 16, "#FFFFFF", TextAnchor.MiddleRight);
					}
				}
				else if (_info.skillsInfos[GetSelectedSkill()].rentPrice.Length > 0)
				{
					bool isPremium = _info.skillsInfos[GetSelectedSkill()].isPremium;
					int num3 = _info.skillsInfos[GetSelectedSkill()].rentPrice.Length - 1;
					ui.Picture(new Vector2(SKW_x + 113, SKW_y + 210 + num2), (!isPremium) ? gui.crIcon : gui.gldIcon);
					string content = _info.skillsInfos[GetSelectedSkill()].rentPrice[0] + " - " + _info.skillsInfos[GetSelectedSkill()].rentPrice[num3];
					if (_info.skillsInfos[GetSelectedSkill()].rentPrice[0] == _info.skillsInfos[GetSelectedSkill()].rentPrice[num3])
					{
						content = _info.skillsInfos[GetSelectedSkill()].rentPrice[0].ToString();
					}
					ui.TextLabel(new Rect(SKW_x - 10, SKW_y + 197 + num2, 120f, 50f), content, 30, (!isPremium) ? "#FFFFFF" : "#fbc421", TextAnchor.MiddleRight);
				}
				if (_info.skillsInfos[GetSelectedSkill()].name[0] != '!')
				{
					if (_info.nick == Main.UserInfo.nick)
					{
						if (!Main.IsGameLoaded)
						{
							if (isMayUnlock(GetSelectedSkill()) && isMayBuy(GetSelectedSkill()) && Main.UserInfo.userID == _info.userID)
							{
								if ((idCached == -1 || idCached == Main.UserInfo.userID) && ui.Button(new Vector2(SKW_x + 134, SKW_y + 197 + num2), class_unlockbutton[0], class_unlockbutton[1], null, string.Empty).Clicked && Selected_skill[0] != -1 && Selected_skill[1] != -1 && _info.skillsInfos.Length > GetSelectedSkill() && _info.skillsInfos[GetSelectedSkill()].name != null)
								{
									EventFactory.Call("ShowPopup", new Popup(WindowsID.Invite, _info.skillsInfos[GetSelectedSkill()].name, string.Empty, PopupState.unlockSkill, isError: false, Closable: true, string.Empty, string.Empty));
									RecalcProgress();
								}
								ui.Label(new Rect(SKW_x + 134, SKW_y + 197 + num2 + class_unlockbutton[0].height - 22, class_unlockbutton[0].width, 22f), Language.Unlock, UnlockSkillButtonStyle);
							}
						}
						else if (isMayUnlock(GetSelectedSkill()))
						{
							ui.TextLabel(new Rect(SKW_x + 134, SKW_y + 200 + num2, 100f, 80f), Language.CarrYouInTheBattle, 13, "#FF0000", TextAnchor.UpperCenter);
						}
					}
				}
				else
				{
					ui.TextLabel(new Rect(SKW_x + 134, SKW_y + 200 + num2, 100f, 80f), Language.CarrTemporarilyUnavailable, 13, "#FF0000", TextAnchor.UpperCenter);
				}
			}
		}
		DrawSkills(Selected_prof);
	}

	public override void MainInitialize()
	{
		I = this;
		SKB_width = Class_Button[0].width - 2;
		isRendering = true;
		base.MainInitialize();
		matchResultGUI = gui.GetComponent<MatchResultGUI>();
		avatar_back = avatar;
	}

	public override void OnDestroy()
	{
		avatar = null;
		if ((bool)wwwTexture)
		{
			CW.Port.Object.DestroyImmediate(wwwTexture);
			wwwTexture = null;
		}
	}

	public override void Clear()
	{
		base.Clear();
		_info = Main.UserInfo;
		idCached = -1;
		ratingPlaceCached = -1;
		top100 = "TOP 300";
		top100type = 1;
		searchTerm = string.Empty;
		myPos = 0;
		voteProcessing = false;
		ratingLoaded = false;
		ratingLoading = false;
		visible = true;
		scrollPos = Vector2.zero;
		ach_scrollPos = Vector2.zero;
		_carrierState = CarrierState.OVERVIEW;
		_info = null;
		lastIndex = -1;
		popup = new Alpha();
		mousePos = Vector2.zero;
		voteIndex = 0;
	}

	public override void Register()
	{
		EventFactory.Register("ShowCarrier", this);
		EventFactory.Register("HideCarrier", this);
		EventFactory.Register("InitCarrier", this);
		EventFactory.Register("StartVoting", this);
		EventFactory.Register("StopVoting", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (!skillTest)
		{
			SkillTest();
		}
		ui.color = new Color(1f, 1f, 1f, visibility);
		Rect rect = new Rect(CW.Port.Display.width / 2 - gui.Width / 2, CW.Port.Display.height / 2 - gui.Height / 2, gui.Width, gui.Height);
		ui.BeginGroup(rect, windowID != gui.FocusedWindow);
		ui.Picture(new Vector2(50f, 40f), gui.games_bg);
		ui.BeginGroup(new Rect(50f, 40f, gui.games_bg.width, gui.games_bg.height));
		int num = 89;
		if (_carrierState == CarrierState.SKILLS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(23f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrSkills, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(23f, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrSkills, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.SKILLS;
		}
		if (_carrierState == CarrierState.RATING)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 112, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrRating, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 112, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrRating, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.RATING;
			if (!ratingLoading && !ratingLoaded)
			{
				Main.AddDatabaseRequestCallBack<LoadRating>(GenerateList, () =>
				{
				}, new object[6]
				{
					top100type,
					string.Empty,
					false,
					false,
					false,
					_isSeasonRating
				});
			}
		}
		if (_carrierState == CarrierState.OVERVIEW)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 23, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrSummary, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 23, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrSummary, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.OVERVIEW;
		}
		if (_carrierState == CarrierState.ACHIEVEMENTS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 201, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrAchievements, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 201, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrAchievements, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.ACHIEVEMENTS;
		}
		if (_carrierState == CarrierState.CONTRACTS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 290, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrContracts, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 290, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrContracts, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.CONTRACTS;
		}
		if (_carrierState == CarrierState.STATISTICS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 379, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrStatistics, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 379, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrStatistics, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.STATISTICS;
		}
		if (_carrierState == CarrierState.CLANS)
		{
			ui.ButtonSelected(new ButtonState(h: false, c: false, s: true), new Vector2(num + 468, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrClans, 15, "#FFFFFF");
		}
		else if (ui.Button(new Vector2(num + 468, 23f), gui.server_window[14], gui.server_window[15], gui.server_window[16], Language.CarrClans, 15, "#FFFFFF").Clicked)
		{
			_carrierState = CarrierState.CLANS;
			if (Main.UserInfo.clanID == 0)
			{
				clanSystemWindow.controller.SetState(clanSystemWindow.controller.TabJoin);
			}
			else
			{
				clanSystemWindow.controller.SetState(clanSystemWindow.controller.TabManagment);
			}
		}
		if (ui.Button(new Vector2(655f, 27f), gui.closeSmallButton[0], gui.closeSmallButton[1], null, string.Empty).Clicked)
		{
			Hide();
		}
		if (_carrierState == CarrierState.OVERVIEW)
		{
			CarrierOverall();
		}
		if (_carrierState == CarrierState.RATING)
		{
			CarrierRating();
		}
		if (_carrierState == CarrierState.STATISTICS)
		{
			statistics.Draw(ui);
		}
		if (_carrierState == CarrierState.ACHIEVEMENTS)
		{
			CarrierAchivements();
		}
		if (_carrierState == CarrierState.SKILLS)
		{
			CarrierSkills();
		}
		if (_carrierState == CarrierState.CONTRACTS)
		{
			CarrierContracts(_info);
		}
		if (_carrierState == CarrierState.CLANS)
		{
			clanSystemWindow.Draw(ui);
		}
		ui.EndGroup();
		ui.EndGroup();
		if (_carrierState == CarrierState.ACHIEVEMENTS)
		{
			CarrierAchievementsHint();
		}
	}

	public void ClassDrawGrid(ref int[,] grid, ref Texture2D TextureGrid)
	{
		int num = 50;
		int num2 = 100;
		ui.Picture(new Vector2(num, num2), TextureGrid);
		ClassDrawGrid(ref grid, ref Selected_skill);
	}

	private void RecalcProgress()
	{
		currentPlayerClass = PlayerClass.careerist;
		float num = 0f;
		float num2 = 0f;
		for (int i = 0; i < 7; i++)
		{
			num2 = GetProgress(TranslatePlayerClass(i));
			if (num2 > num)
			{
				num = num2;
				currentPlayerClass = TranslatePlayerClass(i);
			}
		}
	}

	public void ClassDrawGrid(ref int[,] grid, ref int[] Selected_skill)
	{
		int num = 50;
		int num2 = 100;
		int num3 = 0;
		int num4 = 0;
		for (int i = 0; i < 9; i++)
		{
			for (int j = 0; j < 7; j++)
			{
				if (grid[i, j] == -1 || grid[i, j] >= Class_skills.Length || (CVars.LeagueLevel < 0 && Main.UserInfo.Permission < EPermission.Admin && (_info.skillsInfos[grid[i, j]].type == Skills.lp_gain || _info.skillsInfos[grid[i, j]].type == Skills.lp_protect)))
				{
					continue;
				}
				num3 = num - 24 + (Class_skills[0].height + 10) * j;
				num4 = num2 - 24 + Class_skills[0].height * i;
				ui.Picture(new Vector2(num3, num4), Class_skills[grid[i, j]]);
				if ((Selected_skill[0] != i || Selected_skill[1] != j) && !isMayUnlock(grid[i, j]) && !isSkillUnlock(grid[i, j]))
				{
					ui.Picture(new Vector2(num3, num4 + 1), Class_skill_button[4]);
				}
				else if (!_info.skillsInfos[grid[i, j]].Unlocked && isMayUnlock(grid[i, j]) && isMayBuy(grid[i, j]))
				{
					ui.color = Colors.alpha(Color.white, visibility * Godot.Mathf.Abs(Godot.Mathf.Sin((CW.Port.GameTime.realtimeSinceStartup))));
					ui.Picture(new Vector2(num3, num4 + 1), Class_skill_button[7]);
					ui.color = Colors.alpha(Color.white, visibility);
				}
				if (_info.skillsInfos[grid[i, j]].isPremium)
				{
					ui.Picture(new Vector2(num3, num4 + 1), Class_skill_button[2]);
				}
				if (_info.skillsInfos[grid[i, j]].Unlocked)
				{
					ui.Picture(new Vector2(num3, num4 + 1), Class_skill_button[5]);
				}
				ev = ui.Button(new Vector2(num3, num4), null, Class_skill_button[1], null, string.Empty);
				if (ev.Clicked)
				{
					Selected_skill[0] = i;
					Selected_skill[1] = j;
				}
				if (ev.Hover)
				{
					if (!_info.skillsInfos[grid[i, j]].Unlocked)
					{
						ui.Picture(new Vector2(num3 + 28, num4 + 24), Class_skill_button[6]);
					}
					showHint = true;
					hbx = num3;
					hby = num4;
					OnHoverSkill = grid[i, j];
				}
			}
		}
		if (Selected_skill[0] != -1 && Selected_skill[1] != -1)
		{
			ui.Picture(new Vector2(num - 58 + (Class_skills[0].height + 10) * Selected_skill[1], num2 - 58 + Class_skills[0].height * Selected_skill[0]), Class_skill_button[3]);
		}
	}

	private void DrawSkills(int i)
	{
		showHint = false;
		switch (i)
		{
		case 0:
			ClassDrawGrid(ref scout, ref Class_Grid[i]);
			break;
		case 3:
			ClassDrawGrid(ref sniper, ref Class_Grid[i]);
			break;
		case 5:
			if (CVars.IsVanilla)
			{
				ClassDrawGrid(ref careerist_vanilla, ref Selected_skill);
			}
			else
			{
				ClassDrawGrid(ref careerist, ref Selected_skill);
			}
			break;
		case 2:
			ClassDrawGrid(ref destroyer, ref Class_Grid[i]);
			break;
		case 4:
			if (CVars.IsVanilla)
			{
				ClassDrawGrid(ref gunsmith_vanilla, ref Class_Grid_Vanilla[i]);
			}
			else
			{
				ClassDrawGrid(ref gunsmith, ref Class_Grid[i]);
			}
			break;
		case 1:
			if (CVars.IsVanilla)
			{
				ClassDrawGrid(ref storm_trooper_vanilla, ref Class_Grid_Vanilla[i]);
			}
			else
			{
				ClassDrawGrid(ref storm_trooper, ref Class_Grid[i]);
			}
			break;
		}
		if (showHint)
		{
			if (_info.skillsInfos[OnHoverSkill].rentPrice != null && _info.skillsInfos[OnHoverSkill].rentTime != null && _info.skillsInfos[OnHoverSkill].Unlocked)
			{
				int seconds = _info.skillsInfos[OnHoverSkill].rentEnd - HtmlLayer.serverUtc;
				ShowHint(gui.SecondsToStringHHHMMSS(seconds));
			}
			else if (!_info.skillsInfos[OnHoverSkill].Unlocked && _info.skillsInfos != null)
			{
				ShowHint(_info.skillsInfos[OnHoverSkill].SP, _info.skillsInfos[OnHoverSkill].CR, _info.skillsInfos[OnHoverSkill].GP, OnHoverSkill);
			}
		}
	}

	private void ShowHint(int SP, int CR, int GP, int SkillIndex)
	{
		int num = 0;
		float num2 = 0f;
		float num3 = ui.CalcWidth("SP", gui.fontTahoma, 9);
		if (SP > 0)
		{
			num2 = ui.CalcWidth(SP.ToString(), gui.fontTahoma, 9);
			num3 = ui.CalcWidth("SP", gui.fontTahoma, 9);
			ui.PictureSized(new Vector2(hbx + 47, hby + 11 * num + 5), gui.black, new Vector2(num2 + num3 - 7f, 11f));
			if (_info.SP != null)
			{
				ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), SP.ToString(), 9, (!(_info.SP < _info.skillsInfos[OnHoverSkill].SP)) ? "#FFFFFF_Tahoma" : "#FF0000_Tahoma", TextAnchor.MiddleLeft);
			}
			ui.TextLabel(new Rect((float)(hbx + 47) + num2 - 4f, hby + 11 * num, 50f, 20f), "SP", 9, "#82afe2_Tahoma", TextAnchor.MiddleLeft);
			num++;
		}
		if (CR > 0)
		{
			num2 = ui.CalcWidth(CR.ToString(), gui.fontTahoma, 9);
			num3 = ui.CalcWidth("CR", gui.fontTahoma, 9);
			ui.PictureSized(new Vector2(hbx + 47, hby + 11 * num + 5), gui.black, new Vector2(num2 + num3 - 7f, 11f));
			if (_info.CR < _info.skillsInfos[OnHoverSkill].CR)
			{
				ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), CR.ToString(), 9, "#FF0000_Tahoma", TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), CR.ToString(), 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
			}
			ui.TextLabel(new Rect((float)(hbx + 47) + num2 - 4f, hby + 11 * num, 50f, 20f), "CR", 9, "#bfbfbf_Tahoma", TextAnchor.MiddleLeft);
			num++;
		}
		if (GP > 0)
		{
			num2 = ui.CalcWidth(GP.ToString(), gui.fontTahoma, 9);
			num3 = ui.CalcWidth("GP", gui.fontTahoma, 9);
			ui.PictureSized(new Vector2(hbx + 47, hby + 11 * num + 5), gui.black, new Vector2(num2 + num3 - 7f, 11f));
			if (_info.GP < _info.skillsInfos[OnHoverSkill].GP)
			{
				ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), GP.ToString(), 9, "#FF0000_Tahoma", TextAnchor.MiddleLeft);
			}
			else
			{
				ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), GP.ToString(), 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
			}
			ui.TextLabel(new Rect((float)(hbx + 47) + num2 - 4f, hby + 11 * num, 50f, 20f), "GP", 9, "#ff8400_Tahoma", TextAnchor.MiddleLeft);
			num++;
		}
	}

	private void ShowHint(string str)
	{
		int num = 0;
		float num2 = 0f;
		if (str.Length > 0)
		{
			num2 = ui.CalcWidth(str, gui.fontTahoma, 9);
			ui.PictureSized(new Vector2(hbx + 47, hby + 11 * num + 5), gui.black, new Vector2(num2 - 7f, 11f));
			ui.TextLabel(new Rect(hbx + 47, hby + 11 * num, 50f, 20f), str, 9, "#FFFFFF_Tahoma", TextAnchor.MiddleLeft);
		}
	}

	private Texture2D GetSelectedIcon()
	{
		if (Selected_skill[0] == -1 || Selected_skill[1] == -1)
		{
			return null;
		}
		return Selected_prof switch
		{
			0 => Class_skills[scout[Selected_skill[0], Selected_skill[1]]], 
			3 => Class_skills[sniper[Selected_skill[0], Selected_skill[1]]], 
			5 => (!CVars.IsVanilla) ? Class_skills[careerist[Selected_skill[0], Selected_skill[1]]] : Class_skills[careerist_vanilla[Selected_skill[0], Selected_skill[1]]], 
			2 => Class_skills[destroyer[Selected_skill[0], Selected_skill[1]]], 
			4 => (!CVars.IsVanilla) ? Class_skills[gunsmith[Selected_skill[0], Selected_skill[1]]] : Class_skills[gunsmith_vanilla[Selected_skill[0], Selected_skill[1]]], 
			1 => (!CVars.IsVanilla) ? Class_skills[storm_trooper[Selected_skill[0], Selected_skill[1]]] : Class_skills[storm_trooper_vanilla[Selected_skill[0], Selected_skill[1]]], 
			_ => null, 
		};
	}

	public int GetSelectedSkill()
	{
		if (Selected_skill[0] == -1 || Selected_skill[1] == -1)
		{
			return -1;
		}
		return Selected_prof switch
		{
			0 => scout[Selected_skill[0], Selected_skill[1]], 
			3 => sniper[Selected_skill[0], Selected_skill[1]], 
			5 => (!CVars.IsVanilla) ? careerist[Selected_skill[0], Selected_skill[1]] : careerist_vanilla[Selected_skill[0], Selected_skill[1]], 
			2 => destroyer[Selected_skill[0], Selected_skill[1]], 
			4 => (!CVars.IsVanilla) ? gunsmith[Selected_skill[0], Selected_skill[1]] : gunsmith_vanilla[Selected_skill[0], Selected_skill[1]], 
			1 => (!CVars.IsVanilla) ? storm_trooper[Selected_skill[0], Selected_skill[1]] : storm_trooper_vanilla[Selected_skill[0], Selected_skill[1]], 
			_ => -1, 
		};
	}

	private bool isMayUnlock(int Index)
	{
		if (_info.skillsInfos[Index].requirements == null)
		{
			return true;
		}
		if (_info.skillsInfos[Index].requirements.Length > 0)
		{
			for (int i = 0; i < _info.skillsInfos[Index].requirements.Length; i++)
			{
				if (_info.skillsInfos[(int)_info.skillsInfos[Index].requirements[i]].Unlocked)
				{
					return true;
				}
			}
			return false;
		}
		return true;
	}

	private bool isMayBuy(int Index)
	{
		if (_info.SP == null)
		{
			return false;
		}
		if ((int)_info.skillsInfos[Index].SP <= (int)_info.SP && (int)_info.skillsInfos[Index].CR <= (int)_info.CR && (int)_info.skillsInfos[Index].GP <= (int)_info.GP)
		{
			return true;
		}
		return false;
	}

	public int GetSelectedProf()
	{
		return Selected_prof;
	}

	private bool isSkillUnlock(int Index)
	{
		if (Index < _info.skillsInfos.Length)
		{
			return _info.skillsInfos[Index].Unlocked;
		}
		return false;
	}

	public int GetProgress(PlayerClass plClass)
	{
		int SkillCount = 0;
		int countUnlock = 0;
		int countSpendSP = 0;
		int countMaxSP = 0;
		switch (plClass)
		{
		case PlayerClass.scout:
			GetCountSkills(ref scout, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			break;
		case PlayerClass.sniper:
			GetCountSkills(ref sniper, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			break;
		case PlayerClass.careerist:
			if (CVars.IsVanilla)
			{
				GetCountSkills(ref careerist_vanilla, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			else
			{
				GetCountSkills(ref careerist, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			break;
		case PlayerClass.destroyer:
			GetCountSkills(ref destroyer, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			break;
		case PlayerClass.gunsmith:
			if (CVars.IsVanilla)
			{
				GetCountSkills(ref gunsmith_vanilla, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			else
			{
				GetCountSkills(ref gunsmith, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			break;
		case PlayerClass.storm_trooper:
			if (CVars.IsVanilla)
			{
				GetCountSkills(ref storm_trooper_vanilla, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			else
			{
				GetCountSkills(ref storm_trooper, out SkillCount, out countUnlock, out countSpendSP, out countMaxSP);
			}
			break;
		}
		return countSpendSP;
	}

	public void GetCountSkills(ref int[,] grid, out int SkillCount, out int countUnlock, out int countSpendSP, out int countMaxSP)
	{
		countMaxSP = 0;
		SkillCount = 0;
		countUnlock = 0;
		countSpendSP = 0;
		if (_info.skillsInfos == null && _info.skillsInfos.Length <= 1)
		{
			return;
		}
		for (int i = 0; i < 9; i++)
		{
			for (int j = 0; j < 7; j++)
			{
				int num = grid[i, j];
				if (num != -1)
				{
					Skills skills = (Skills)num;
					if (_info.skillsInfos[num].Unlocked)
					{
						countSpendSP += _info.skillsInfos[num].SP;
						countUnlock++;
					}
					countMaxSP += _info.skillsInfos[num].SP;
					SkillCount++;
				}
			}
		}
	}

	public void SetCarrerState(CarrierState i)
	{
		_carrierState = i;
	}

	public void ResetAllSkills()
	{
		for (int i = 0; i < Main.UserInfo.skillsInfos.Length; i++)
		{
			if (!isCarrierisSkill(i) && i != 124 && i != 72 && i != 12 && i != 26)
			{
				Main.UserInfo.skillsInfos[i].Unlocked = false;
			}
		}
	}

	private bool isCarrierisSkill(int index)
	{
		for (int i = 0; i < 9; i++)
		{
			for (int j = 0; j < 7; j++)
			{
				if (careerist[i, j] == index)
				{
					return true;
				}
			}
		}
		return false;
	}

	private int TranslatePlayerClass(PlayerClass plClass)
	{
		return plClass switch
		{
			PlayerClass.careerist => 5, 
			PlayerClass.destroyer => 2, 
			PlayerClass.gunsmith => 4, 
			PlayerClass.scout => 0, 
			PlayerClass.sniper => 3, 
			PlayerClass.storm_trooper => 1, 
			_ => 0, 
		};
	}

	private PlayerClass TranslatePlayerClass(int plClass)
	{
		return plClass switch
		{
			5 => PlayerClass.careerist, 
			2 => PlayerClass.destroyer, 
			4 => PlayerClass.gunsmith, 
			0 => PlayerClass.scout, 
			3 => PlayerClass.sniper, 
			1 => PlayerClass.storm_trooper, 
			_ => PlayerClass.none, 
		};
	}

	private void SkillTest()
	{
		skillTest = true;
		List<int[,]> list = new List<int[,]>();
		list.Add(scout);
		list.Add(sniper);
		list.Add((!CVars.IsVanilla) ? storm_trooper : storm_trooper_vanilla);
		list.Add(destroyer);
		list.Add((!CVars.IsVanilla) ? gunsmith : gunsmith_vanilla);
		list.Add((!CVars.IsVanilla) ? careerist : careerist_vanilla);
		Skills[] array = (Skills[])Enum.GetValues(typeof(Skills));
		for (int i = 0; i < array.Length; i++)
		{
			for (int j = 0; j < list.Count; j++)
			{
				for (int k = 0; k < 9; k++)
				{
					for (int l = 0; l < 7; l++)
					{
						if (array[i] == (Skills)list[j][k, l])
						{
							array[i] = Skills.none;
						}
					}
				}
			}
		}
		string text = string.Empty;
		for (int m = 0; m < array.Length; m++)
		{
			if (array[m] != Skills.none)
			{
				string text2 = text;
				text = string.Concat(text2, "UnusedSkill: ", array[m], "\n");
			}
		}
		CW.Port.Log.Info(text);
	}
}
