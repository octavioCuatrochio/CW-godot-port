using System;
using CW.Port;
using CW.UI;

namespace ClanSystemGUI;

[Serializable]
internal class ClanSystemWindow
{
	[Serializable]
	internal class GroupLists
	{
		public ScrollList InfoList = new InfoList();

		public ScrollList RaceList = new RaceList();

		public ScrollList ClanList = new ClanList();

		public ScrollList MemberList = new MemberList();

		public ScrollList LeadMemberList = new LeadMemberList();

		public ScrollList ClanTransactionList = new ClanTransactionList();
	}

	[Serializable]
	internal class GroupTab
	{
		public Rect clansTabInfo = default;

		public Rect clansTabJoin = default;

		public Rect clansTabCreate = default;

		public Rect clansTabWars = default;

		public Rect clansTabManagment = default;

		public Rect clansTabLeveling = default;

		public Rect plusBtn = default;

		public Rect infoBtn = default;

		public Rect createBtn1 = default;

		public Rect createBtn2 = default;

		public Rect createBtn3 = default;

		public Rect joinRefresh = default;
	}

	[Serializable]
	internal class GroupStyle
	{
		public UiStyle styleClansWhiteTab = new UiStyle();

		public UiStyle styleClansRedTab = new UiStyle();

		public UiStyle styleWhiteLabel14 = new UiStyle();

		public UiStyle styleWhiteLabel14MC = new UiStyle();

		public UiStyle styleWhiteLabel16 = new UiStyle();

		public UiStyle styleGrayLabel = new UiStyle();

		public UiStyle styleGrayLabel14 = new UiStyle();

		public UiStyle styleGrayLabel14Left = new UiStyle();

		public UiStyle styleRedLabel = new UiStyle();

		public UiStyle styleBlackLabel = new UiStyle();

		public UiStyle styleJoinBlue = new UiStyle();

		public UiStyle styleLevelLabel = new UiStyle();

		public UiStyle stylePositionLabel = new UiStyle();

		public UiStyle styleLevel = new UiStyle();

		public UiStyle stylePosition = new UiStyle();

		public UiStyle styleRequestBtn = new UiStyle();

		public UiStyle stylePlusBtn = new UiStyle();

		public UiStyle styleInfoBtn = new UiStyle();

		public UiStyle styleCreateBtn = new UiStyle();

		public UiStyle styleCreateBtnWhite = new UiStyle();

		public UiStyle stylePopupYesNoBtn = new UiStyle();

		public UiStyle styleJoinRefreshBtn = new UiStyle();

		public UiStyle styleAcceptBtn = new UiStyle();

		public UiStyle styleCancelBtn = new UiStyle();

		public UiStyle styleBtnLabel = new UiStyle();

		public UiStyle styleUnlockSkillBtn = new UiStyle();

		public UiStyle styleAddBalanceBtn = new UiStyle();

		public UiStyle styleWhiteKoratakiLable = new UiStyle();

		public UiStyle styleWhiteTahomaLable = new UiStyle();

		public UiStyle styleGoldLabel = new UiStyle();

		public UiStyle DistinctionsLabelStyle = new UiStyle();

		public UiStyle ListHeaderLabel = new UiStyle();

		public UiStyle ClanEditBtn = new UiStyle();

		public UiStyle LeaderMessageLabel = new UiStyle();
	}

	[Serializable]
	internal class GroupTexture
	{
		public Texture2D narrowStripe;

		public Texture2D clanLeadBG;

		public Texture2D exp;

		public Texture2D createBack;

		public Texture2D clanTagBack;

		public Texture2D whiteGlow;

		public Texture2D redGlow;

		public Texture2D reputationBack;

		public Texture2D kd;

		public Texture2D yourStatsBack;

		public Texture2D statsBack;

		public Texture2D statsWtask;

		public Texture2D statsAchievement;

		public Texture2D statsProKill;

		public Texture2D disbanded;

		public Texture2D yellowBack;

		public Texture2D blueBack;

		public Texture2D progressRotate;

		public Texture2D refreshIcon;

		public Texture2D[] statsClass;

		public Texture2D[] confirm;

		public Texture2D clanSkillsGrid;

		public Texture2D[] clanSkills;

		public Texture2D clanBalanceBack;

		public Texture2D clanSkillsDescriptionBack;

		public Texture2D[] historyGlow;

		public Texture2D avatar;

		public Texture2D MessageArrow;

		public Texture2D MessageBack;
	}

	public GroupLists Lists = new GroupLists();

	public GroupTab Tabs = new GroupTab();

	public GroupStyle Styles = new GroupStyle();

	public GroupTexture Textures = new GroupTexture();

	public static ClanSystemWindow I;

	public ClanTabController controller;

	public ShortClanInfo SelectedClan = new ShortClanInfo();

	public int gpToClan;

	public int crToClan;

	public ClanSystemWindow()
	{
		I = this;
		controller = new ClanTabController();
	}

	public void Start()
	{
		controller.OnStart();
	}

	public void Update()
	{
		controller.OnUpdate();
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (CarrierGUI.I.IsFocused || true)
		{
			controller.Draw(ui);
		}
	}
}
