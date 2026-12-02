using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class Language
{
	public static string jSon = string.Empty;

	private static BaseLanguage eng = new ENGLang();

	private static BaseLanguage rus = new BaseLanguage();

	private static BaseLanguage esp;

	private static BaseLanguage sL = new BaseLanguage();

	private static string file = "ENGJson.txt";

	private static Dictionary<string, object> dict = new Dictionary<string, object>();

	private static string[] _languages;

	internal static string[] Languages
	{
		get
		{
			if (_languages == null)
			{
				_languages = Enum.GetNames(typeof(ELanguage));
			}
			return _languages;
		}
	}

	public static string CurrentLanguageStr => sL.Lang switch
	{
		ELanguage.RU => sL.RusLanguage, 
		ELanguage.EN => sL.EngLanguage, 
		ELanguage.ES => sL.EspLanguage, 
		_ => sL.EngLanguage, 
	};

	public static ELanguage CurrentLanguage
	{
		get
		{
			return sL.Lang;
		}
		set
		{
			if (value == sL.Lang)
			{
				return;
			}
			switch (value)
			{
			case ELanguage.RU:
				if (rus == null)
				{
					rus = new RUSLang();
				}
				SetLanguage(rus);
				break;
			case ELanguage.EN:
				if (eng == null)
				{
					eng = new ENGLang();
				}
				SetLanguage(eng);
				break;
			case ELanguage.ES:
				if (esp == null)
				{
					esp = new ESLang();
				}
				SetLanguage(esp);
				break;
			default:
				CW.Port.Log.Error("Unknown Language");
				break;
			}
			SpanishText.ApplyLocale(value);
			if (CVars.IsStandaloneRealm && SingletoneComponent<Main>.Instance != null && Main.UserInfo.weaponsStates != null)
			{
				for (int i = 0; i < Main.UserInfo.weaponsStates.Length; i++)
				{
					WeaponInfo weaponInfo = Main.UserInfo.weaponsStates[i];
					weaponInfo.CurrentWeapon.LoadTable(Globals.I.weapons[i]);
				}
			}
			if (CVars.IsStandaloneRealm)
			{
				CW.Port.Prefs.SetInt("Language", (int)value);
				CW.Port.Prefs.Save();
			}
		}
	}

	public static string CWMainLoading => sL.CWMainLoading;

	public static string CWMainGlobalInfoLoading => sL.CWMainGlobalInfoLoading;

	public static string CWMainGlobalInfoLoadingFinished => sL.CWMainGlobalInfoLoadingFinished;

	public static string CWMainLoginDesc => sL.CWMainLoginDesc;

	public static string CWMainLoginFinishedDesc => sL.CWMainLoginFinishedDesc;

	public static string CWMainInitUserDesc => sL.CWMainInitUserDesc;

	public static string CWMainInitUserFinishedDesc => sL.CWMainInitUserFinishedDesc;

	public static string CWMainLoad => sL.CWMainLoad;

	public static string CWMainLoadDesc => sL.CWMainLoadDesc;

	public static string CWMainLoadFinishedDesc => sL.CWMainLoadFinishedDesc;

	public static string CWMainLoadError => sL.CWMainLoadError;

	public static string CWMainLoadErrorDesc => sL.CWMainLoadErrorDesc;

	public static string CWMainSave => sL.CWMainSave;

	public static string CWMainSaveDesc => sL.CWMainSaveDesc;

	public static string CWMainSaveFinishedDesc => sL.CWMainSaveFinishedDesc;

	public static string CWMainSaveError => sL.CWMainSaveError;

	public static string CWMainSaveErrorDesc => sL.CWMainSaveErrorDesc;

	public static string CWMainWeaponUnlock => sL.CWMainWeaponUnlock;

	public static string CWMainWeaponUnlockDesc => sL.CWMainWeaponUnlockDesc;

	public static string CWMainWeaponUnlockFinishedDesc => sL.CWMainWeaponUnlockFinishedDesc;

	public static string CWMainWeaponUnlockError => sL.CWMainWeaponUnlockError;

	public static string CWMainWeaponUnlockErrorDesc => sL.CWMainWeaponUnlockErrorDesc;

	public static string CWMainSkillUnlock => sL.CWMainSkillUnlock;

	public static string CWMainSkillUnlockDesc => sL.CWMainSkillUnlockDesc;

	public static string CWMainSkillUnlockFinishedDesc => sL.CWMainSkillUnlockFinishedDesc;

	public static string CWMainSkillUnlockError => sL.CWMainSkillUnlockError;

	public static string CWMainSkillUnlockErrorDesc => sL.CWMainSkillUnlockErrorDesc;

	public static string CWMainLoadRating => sL.CWMainLoadRating;

	public static string CWMainLoadRatingDesc => sL.CWMainLoadRatingDesc;

	public static string CWMainLoadRatingFinishedDesc => sL.CWMainLoadRatingFinishedDesc;

	public static string CWMainLoadRatingError => sL.CWMainLoadRatingError;

	public static string CWMainLoadRatingErrorDesc => sL.CWMainLoadRatingErrorDesc;

	public static string DownloadAdditionalGameDataDesc => sL.DownloadAdditionalGameDataDesc;

	public static string Error => sL.Error;

	public static string Connection => sL.Connection;

	public static string TryingConnection => sL.TryingConnection;

	public static string ConnectionFailed => sL.ConnectionFailed;

	public static string ConnectionFailedOnDelay => sL.ConnectionFailedOnDelay;

	public static string ConnectionCompleted => sL.ConnectionCompleted;

	public static string ServerDisconnectYou => sL.ServerDisconnectYou;

	public static string FailedToConnectToMasterServer => sL.FailedToConnectToMasterServer;

	public static string ServerCreation => sL.ServerCreation;

	public static string ServerCreationFailed => sL.ServerCreationFailed;

	public static string BannerGUIKnife => sL.BannerGUIKnife;

	public static string BannerGUIGrenade => sL.BannerGUIGrenade;

	public static string BannerGUIMortarStrike => sL.BannerGUIMortarStrike;

	public static string Push => sL.Push;

	public static string NeedMoreWarrior => sL.NeedMoreWarrior;

	public static string CapturingPoint => sL.CapturingPoint;

	public static string EnemyCapturingYourPoint => sL.EnemyCapturingYourPoint;

	public static string NeutralizePoint => sL.NeutralizePoint;

	public static string FriendCaptured => sL.FriendCaptured;

	public static string EnemyCaptured => sL.EnemyCaptured;

	public static string PointBearCaptured => sL.PointBearCaptured;

	public static string PointUsecCaptured => sL.PointUsecCaptured;

	public static string PointPurification => sL.PointPurification;

	public static string NeedMoreBear => sL.NeedMoreBear;

	public static string NeedMoreUsec => sL.NeedMoreUsec;

	public static string[] PointName => sL.PointName;

	public static string Point => sL.Point;

	public static string DownloadWeapons => sL.DownloadWeapons;

	public static string WeaponsLoaded => sL.WeaponsLoaded;

	public static string DownloadMaps => sL.DownloadMaps;

	public static string MapsLoaded => sL.MapsLoaded;

	public static string ReceivingInformation => sL.ReceivingInformation;

	public static string ErrorDownloadingContent => sL.ErrorDownloadingContent;

	public static string WeaponSizeLoaded => sL.WeaponSizeLoaded;

	public static string SizeTotal => sL.SizeTotal;

	public static string DownloadAllWeapons => sL.DownloadAllWeapons;

	public static string MapsSizeLoaded => sL.MapsSizeLoaded;

	public static string DownloadAllMaps => sL.DownloadAllMaps;

	public static string PlayerRecieveSonar => sL.PlayerRecieveSonar;

	public static string PlayerRecieveMortar => sL.PlayerRecieveMortar;

	public static string PlayerPlacedMarker => sL.PlayerPlacedMarker;

	public static string PlayerDifuseMarker => sL.PlayerDifuseMarker;

	public static string PlayerMakeStormKill => sL.PlayerMakeStormKill;

	public static string PlayerMakeProKill => sL.PlayerMakeProKill;

	public static string PlayerMakeLegendaryKill => sL.PlayerMakeLegendaryKill;

	public static string PlayerGainedAchivment => sL.PlayerGainedAchivment;

	public static string PlayerCapturedPoint => sL.PlayerCapturedPoint;

	public static string AutoTeamBalance => sL.AutoTeamBalance;

	public static string ServerRestarting => sL.ServerRestarting;

	public static string PlayerConnected => sL.PlayerConnected;

	public static string PlayerDisconnected => sL.PlayerDisconnected;

	public static string SpecChangeCam_Spacebar => sL.SpecChangeCam_Spacebar;

	public static string SpecChangeCam_MidleButton => sL.SpecChangeCam_MidleButton;

	public static string SpecPressMToSelectTeam => sL.SpecPressMToSelectTeam;

	public static string SpecViewaAt => sL.SpecViewaAt;

	public static string SpecChooseTeam => sL.SpecChooseTeam;

	public static string SpecPremium => sL.SpecPremium;

	public static string SpecGamers => sL.SpecGamers;

	public static string SpecSpectator => sL.SpecSpectator;

	public static string SpecAutobalance => sL.SpecAutobalance;

	public static string SpecBEARWins => sL.SpecBEARWins;

	public static string SpecUSECWins => sL.SpecUSECWins;

	public static string SpecWin => sL.SpecWin;

	public static string SpecLoose => sL.SpecLoose;

	public static string No => sL.No;

	public static string LoadingProfile => sL.LoadingProfile;

	public static string LoadingBuild => sL.LoadingBuild;

	public static string LoadingProfileFailed => sL.LoadingProfileFailed;

	public static string LoadingProfileCheckConnection => sL.LoadingProfileCheckConnection;

	public static string LoadingProfileCheckSoftware => sL.LoadingProfileCheckSoftware;

	public static string LoadingProfileReloadApplication => sL.LoadingProfileReloadApplication;

	public static string PlayerAutoBallanced => sL.PlayerAutoBallanced;

	public static string killedVIP => sL.killedVIP;

	public static string VIPInYourTeam => sL.VIPInYourTeam;

	public static string VIPInEnemyTeam => sL.VIPInEnemyTeam;

	public static string[,] GameModeDescrCutted => sL.GameModeDescrCutted;

	public static string[] QuickGameDescrCutted => sL.QuickGameDescrCutted;

	public static string PlayerQuit
	{
		get
		{
			if (sL != null)
			{
				return sL.PlayerQuit;
			}
			return string.Empty;
		}
	}

	public static string[] HallOfFameHeader => sL.HallOfFameHeader;

	public static string StartGame => sL.StartGame;

	public static string anyMale => sL.anyMale;

	public static string anyFemale => sL.anyFemale;

	public static string Completed => sL.Completed;

	public static string magazPo => sL.magazPo;

	public static string patr => sL.patr;

	public static string ReturnToTheGame => sL.ReturnToTheGame;

	public static string ExitFromTheServer => sL.ExitFromTheServer;

	public static string QuickPlay => sL.QuickPlay;

	public static string SearchGames => sL.SearchGames;

	public static string Settings => sL.Settings;

	public static string Career => sL.Career;

	public static string Help => sL.Help;

	public static string GatherTheTeam => sL.GatherTheTeam;

	public static string GetGoldPoints => sL.GetGoldPoints;

	public static string GetGpNow => sL.GetGpNow;

	public static string FriendsInvited => sL.FriendsInvited;

	public static string ThePurchaseOfModification => sL.ThePurchaseOfModification;

	public static string ProgressDailyContracts => sL.ProgressDailyContracts;

	public static string SetWeapons => sL.SetWeapons;

	public static string LockedRequired => sL.LockedRequired;

	public static string Level => sL.Level;

	public static string EarlyAccessCaps => sL.EarlyAccessCaps;

	public static string EarlyAccess => sL.EarlyAccess;

	public static string TextToOpenLastSet => sL.TextToOpenLastSet;

	public static string UnlockingTheSet => sL.UnlockingTheSet;

	public static string ProfileNotLoaded => sL.ProfileNotLoaded;

	public static string FillUpBalance => sL.FillUpBalance;

	public static string Set => sL.Set;

	public static string Votes => sL.Votes;

	public static string SetOfEquipment => sL.SetOfEquipment;

	public static string SelectedSet => sL.SelectedSet;

	public static string CharacterCamouflage => sL.CharacterCamouflage;

	public static string Select => sL.Select;

	public static string CamouflageSelection => sL.CamouflageSelection;

	public static string BonusString0 => sL.BonusString0;

	public static string BonusString3 => sL.BonusString3;

	public static string BonusString10 => sL.BonusString10;

	public static string BonusString20 => sL.BonusString20;

	public static string BonusString60 => sL.BonusString60;

	public static string BonusString61 => sL.BonusString61;

	public static string BonusString62 => sL.BonusString62;

	public static string BonusString63 => sL.BonusString63;

	public static string BonusString64 => sL.BonusString64;

	public static string BonusString65 => sL.BonusString65;

	public static string BonusString66 => sL.BonusString66;

	public static string BonusString67 => sL.BonusString67;

	public static string BonusString68 => sL.BonusString68;

	public static string BonusString69 => sL.BonusString69;

	public static string BonusString70 => sL.BonusString70;

	public static string TheTerm => sL.TheTerm;

	public static string Day => sL.Day;

	public static string Days_dnya => sL.Days_dnya;

	public static string Days_dney => sL.Days_dney;

	public static string D => sL.D;

	public static string H => sL.H;

	public static string M => sL.M;

	public static string S => sL.S;

	public static string Reason => sL.Reason;

	public static string FriendText => sL.FriendText;

	public static string FollowByLink => sL.FollowByLink;

	public static string InOtherNews => sL.InOtherNews;

	public static string TextUnlockKit => sL.TextUnlockKit;

	public static string UnlockFor => sL.UnlockFor;

	public static string InsufficientFunds => sL.InsufficientFunds;

	public static string TextUnlockSet => sL.TextUnlockSet;

	public static string InsufficientFundsNeed => sL.InsufficientFundsNeed;

	public static string TextUnlockWTask => sL.TextUnlockWTask;

	public static string BuyModFor => sL.BuyModFor;

	public static string RentSkill => sL.RentSkill;

	public static string Price => sL.Price;

	public static string Cost => sL.Cost;

	public static string UnlockQuestion => sL.UnlockQuestion;

	public static string Yes => sL.Yes;

	public static string TextResetSkills => sL.TextResetSkills;

	public static string ResetSkillYouGet => sL.ResetSkillYouGet;

	public static string ResetSkillsFor => sL.ResetSkillsFor;

	public static string Or => sL.Or;

	public static string ResetSkillAttention => sL.ResetSkillAttention;

	public static string EnterPassword => sL.EnterPassword;

	public static string OK => sL.OK;

	public static string PromoHello => sL.PromoHello;

	public static string PromoHelloForResourse0 => sL.PromoHelloForResourse0;

	public static string PromoHelloForResourse1 => sL.PromoHelloForResourse1;

	public static string PromoHelloForResourse2 => sL.PromoHelloForResourse2;

	public static string HundredsOfOil => sL.HundredsOfOil;

	public static string Forever => sL.Forever;

	public static string WellcomeToCWandGetBonus => sL.WellcomeToCWandGetBonus;

	public static string CRGPSPEveryDay => sL.CRGPSPEveryDay;

	public static string Map => sL.Map;

	public static string BuySPAttention => sL.BuySPAttention;

	public static string BuySPFor => sL.BuySPFor;

	public static string Mode => sL.Mode;

	public static string GoToTheBattle => sL.GoToTheBattle;

	public static string GamesNotFound => sL.GamesNotFound;

	public static string tventyMinutes => sL.tventyMinutes;

	public static string discount => sL.discount;

	public static string discountGreeting2 => sL.discountGreeteng2;

	public static string NoSeats => sL.NoSeats;

	public static string Later => sL.Later;

	public static string JoinFight => sL.JoinFight;

	public static string AchievementWillNotCount => sL.AchievementWillNotCount;

	public static string DMHeader => sL.DMHeader;

	public static string DMDescription => sL.DMDescription;

	public static string VIPHeader => sL.VIPHeader;

	public static string VIPDescription => sL.VIPDescription;

	public static string TDSHeader => sL.TDSHeader;

	public static string TDSDescriptionB => sL.TDSDescriptionB;

	public static string TDSDescriptionU => sL.TDSDescriptionU;

	public static string TEHeader => sL.TEHeader;

	public static string TEDescription => sL.TEDescription;

	public static string TCHeader => sL.TCHeader;

	public static string TCDescription => sL.TCDescription;

	public static string YouKill => sL.YouKill;

	public static string YouKilled => sL.YouKilled;

	public static string WTaskProgress => sL.WTaskProgress;

	public static string ProgressTowards => sL.ProgressTowards;

	public static string CallForSupport => sL.CallForSupport;

	public static string BeginInstallingTheBeacon => sL.BeginInstallingTheBeacon;

	public static string ClearanceToStartBeacon => sL.ClearanceToStartBeacon;

	public static string CompletedSmall => sL.CompletedSmall;

	public static string SpecServerIsFull => sL.SpecServerIsFull;

	public static string SpecRessurectAfter => sL.SpecRessurectAfter;

	public static string Space => sL.Space;

	public static string SpecForCycleCamChanged => sL.SpecForCycleCamChanged;

	public static string MMB => sL.MMB;

	public static string ForCamChanged => sL.ForCamChanged;

	public static string LMB => sL.LMB;

	public static string SpecForBeginGame => sL.SpecForBeginGame;

	public static string SpecForChooseTeam => sL.SpecForChooseTeam;

	public static string SpecCantChangeTeam => sL.SpecCantChangeTeam;

	public static string SpecTeamIsOverpowered => sL.SpecTeamIsOverpowered;

	public static string SpecWaitForBeginRound => sL.SpecWaitForBeginRound;

	public static string[] CarrClassName => sL.CarrClassName;

	public static string CarrClassified => sL.CarrClassified;

	public static string CarrUserForbidYourself => sL.CarrUserForbidYourself;

	public static string CarrLVL => sL.CarrLVL;

	public static string CarrNameSet => sL.CarrNameSet;

	public static string CarrToTheNextRank => sL.CarrToTheNextRank;

	public static string CarrRank => sL.CarrRank;

	public static string CarrNextRank => sL.CarrNextRank;

	public static string CarrPlaceRanking => sL.CarrPlaceRanking;

	public static string CarrAchievementComplete => sL.CarrAchievementComplete;

	public static string CarrAchievementNext => sL.CarrAchievementNext;

	public static string NoSmall => sL.NoSmall;

	public static string CarrCollectCards => sL.CarrCollectCards;

	public static string CarrLastCollectedCard => sL.CarrLastCollectedCard;

	public static string CarrWTaskComplete => sL.CarrWTaskComplete;

	public static string CarrContractsComplete => sL.CarrContractsComplete;

	public static string CarrCurrentContract => sL.CarrCurrentContract;

	public static string CarrSpecialBadges => sL.CarrSpecialBadges;

	public static string CarrSpecialBadge => sL.CarrSpecialBadge;

	public static string CarrProfile => sL.CarrProfile;

	public static string CarrTopFriends => sL.CarrTopFriends;

	public static string CarrTopClans => sL.CarrTopClans;

	public static string CarrClans => sL.CarrClans;

	public static string CarrPlace => sL.CarrPlace;

	public static string CarrTOP => sL.CarrTOP;

	public static string CarrTAG => sL.CarrTAG;

	public static string CarrPlayers => sL.CarrPlayers;

	public static string CarrName => sL.CarrName;

	public static string CarrEXP => sL.CarrEXP;

	public static string CarrTop100lvl => sL.CarrTop100lvl;

	public static string CarrItemName => sL.CarrItemName;

	public static string CarrPoints => sL.CarrPoints;

	public static string CarrTop100EXP => sL.CarrTop100EXP;

	public static string CarrKills => sL.CarrKills;

	public static string CarrTop100Kills => sL.CarrTop100Kills;

	public static string CarrDeath => sL.CarrDeath;

	public static string CarrTop100Death => sL.CarrTop100Death;

	public static string CarrTop100KD => sL.CarrTop100KD;

	public static string CarrReputation => sL.CarrReputation;

	public static string SeasonReward => sL.SeasonReward;

	public static string CarrTop100Rep => sL.CarrTop100Rep;

	public static string CarrCardDescr => sL.CarrCardDescr;

	public static string CarrAvaliableAt => sL.CarrAvaliableAt;

	public static string CarrMapName => sL.CarrMapName;

	public static string CarrDaily => sL.CarrDaily;

	public static string CarrCurrentContractsCAPS => sL.CarrCurrentContractsCAPS;

	public static string CarrNextContractsCAPS => sL.CarrNextContractsCAPS;

	public static string CarrSkipContract => sL.CarrSkipContract;

	public static string CarrUpdateContractsPopupHeader => sL.CarrUpdateContractsPopupHeader;

	public static string CarrUpdateContractsPopupBody0 => sL.CarrUpdateContractsPopupBody0;

	public static string CarrUpdateContractsPopupBody1 => sL.CarrUpdateContractsPopupBody1;

	public static string CarrSkipContractPopupHeader => sL.CarrSkipContractPopupHeader;

	public static string CarrSkipContractPopupBody0 => sL.CarrSkipContractPopupBody0;

	public static string CarrSkipContractPopupBody1 => sL.CarrSkipContractPopupBody1;

	public static string CarrSkipContractPopupBody2 => sL.CarrSkipContractPopupBody2;

	public static string CarrContractRefreshDescr0 => sL.CarrContractRefreshDescr0;

	public static string CarrContractRefreshDescr1 => sL.CarrContractRefreshDescr1;

	public static string CarrContractRefreshDescr2 => sL.CarrContractRefreshDescr2;

	public static string CarrContractRefreshDescr3 => sL.CarrContractRefreshDescr3;

	public static string CarrOnlineTime => sL.CarrOnlineTime;

	public static string CarrHardcoreTime => sL.CarrHardcoreTime;

	public static string CarrWins => sL.CarrWins;

	public static string CarrLoose => sL.CarrLoose;

	public static string CarrDamage => sL.CarrDamage;

	public static string CarrUsedBullets => sL.CarrUsedBullets;

	public static string CarrHeadShots => sL.CarrHeadShots;

	public static string CarrDoubleHeadShots => sL.CarrDoubleHeadShots;

	public static string CarrLongHeadShots => sL.CarrLongHeadShots;

	public static string CarrDoubleKills => sL.CarrDoubleKills;

	public static string CarrTripleKills => sL.CarrTripleKills;

	public static string CarrAssists => sL.CarrAssists;

	public static string CarrCreditSpend => sL.CarrCreditSpend;

	public static string CarrWTaskOpened => sL.CarrWTaskOpened;

	public static string CarrAchievingGetted => sL.CarrAchievingGetted;

	public static string CarrArmstreakGetted => sL.CarrArmstreakGetted;

	public static string CarrSupportCaused => sL.CarrSupportCaused;

	public static string CarrKnifeKill => sL.CarrKnifeKill;

	public static string CarrGrenadeKill => sL.CarrGrenadeKill;

	public static string CarrTeammateKill => sL.CarrTeammateKill;

	public static string CarrSuicides => sL.CarrSuicides;

	public static string CarrBEARKills => sL.CarrBEARKills;

	public static string CarrUsecKills => sL.CarrUsecKills;

	public static string CarrFavoriteWeapon => sL.CarrFavoriteWeapon;

	public static string CarrTotalAccuracy => sL.CarrTotalAccuracy;

	public static string CarrMatchesCompleted => sL.CarrMatchesCompleted;

	public static string CarrStormtrooper => sL.CarrStormtrooper;

	public static string CarrDestroyer => sL.CarrDestroyer;

	public static string CarrSniper => sL.CarrSniper;

	public static string CarrArmorer => sL.CarrArmorer;

	public static string CarrCareerist => sL.CarrCareerist;

	public static string CarrCurrentBalance => sL.CarrCurrentBalance;

	public static string CarrResetSkills => sL.CarrResetSkills;

	public static string CarrBootSkills => sL.CarrBootSkills;

	public static string CarrBonus => sL.CarrBonus;

	public static string CarrRentTime => sL.CarrRentTime;

	public static string CarrUnlocked => sL.CarrUnlocked;

	public static string CarrYouInTheBattle => sL.CarrYouInTheBattle;

	public static string CarrTemporarilyUnavailable => sL.CarrTemporarilyUnavailable;

	public static string CarrSkills => sL.CarrSkills;

	public static string CarrRating => sL.CarrRating;

	public static string CarrSummary => sL.CarrSummary;

	public static string CarrAchievements => sL.CarrAchievements;

	public static string CarrContracts => sL.CarrContracts;

	public static string CarrStatistics => sL.CarrStatistics;

	public static string BankGet => sL.BankGet;

	public static string BankAvaliable => sL.BankAvaliable;

	public static string BankCostCAPS => sL.BankCostCAPS;

	public static string BankBuySP => sL.BankBuySP;

	public static string CWSAUpdateBalance => sL.CWSAUpdateBalance;

	public static string BankFor => sL.BankFor;

	public static string BankVote => sL.BankVote;

	public static string BankVote_golosov => sL.BankVote_golosov;

	public static string BankVote_golosa => sL.BankVote_golosa;

	public static string BankDiscount => sL.BankDiscount;

	public static string BankCurrency => sL.BankCurrency;

	public static string BankCurFS => sL.BankCurFS;

	public static string BankCurMailru => sL.BankCurMailru;

	public static string BankCurOK => sL.BankCurOK;

	public static string BankSPTitle => sL.BankSPTitle;

	public static string BankMPTitle => sL.BankMPTitle;

	public static string BankCRTitle => sL.BankCRTitle;

	public static string BankVKTitle0 => sL.BankVKTitle0;

	public static string BankVKTitle1 => sL.BankVKTitle1;

	public static string BankFRTitle0 => sL.BankFRTitle0;

	public static string BankFRTitle1 => sL.BankFRTitle1;

	public static string BankFBTitle0 => sL.BankFBTitle0;

	public static string BankFBTitle1 => sL.BankFBTitle1;

	public static string BankFSTitle0 => sL.BankFSTitle0;

	public static string BankFSTitle1 => sL.BankFSTitle1;

	public static string BankMailruTitle0 => sL.BankMailruTitle0;

	public static string BankMailruTitle1 => sL.BankMailruTitle1;

	public static string BankOKTitle0 => sL.BankOKTitle0;

	public static string BankOKTitle1 => sL.BankOKTitle1;

	public static string BankTransaction => sL.BankTransaction;

	public static string BankHistory => sL.BankHistory;

	public static string BankServices => sL.BankServices;

	public static string BankOperationHistory => sL.BankOperationHistory;

	public static string BankQuantity => sL.BankQuantity;

	public static string BankValuta => sL.BankValuta;

	public static string BankComment => sL.BankComment;

	public static string BankDate => sL.BankDate;

	public static string TabLoading => sL.TabLoading;

	public static string TabLeadingOnPoints => sL.TabLeadingOnPoints;

	public static string TabPing => sL.TabPing;

	public static string TabSuspectPlayer => sL.TabSuspectPlayer;

	public static string TabAlreadySuspectedPlayer => sL.TabAlreadySuspectedPlayer;

	public static string TabSuspected => sL.TabSuspected;

	public static string TabSuspectCheat => sL.TabSuspectCheat;

	public static string TabSuspectBugUse => sL.TabSuspectBugUse;

	public static string TabSuspectAbuse => sL.TabSuspectAbuse;

	public static string TabNeedReputation => sL.TabNeedReputation;

	public static string SettingsHigh => sL.SettingsHigh;

	public static string SettingsMiddle => sL.SettingsMiddle;

	public static string SettingsLow => sL.SettingsLow;

	public static string SettingsMax => sL.SettingsMax;

	public static string SettingsNickAllow => sL.SettingsNickAllow;

	public static string SettingsNickNotAllow => sL.SettingsNickNotAllow;

	public static string SettingsGame => sL.SettingsGame;

	public static string SettingsVideoAudio => sL.SettingsVideoAudio;

	public static string SettingsControl => sL.SettingsControl;

	public static string SettingsNetwork => sL.SettingsNetwork;

	public static string SettingsBonuses => sL.SettingsBonuses;

	public static string SettingsHopsBonus => sL.SettingsHopsBonus;

	public static string SettingsHopsBonusHint => sL.SettingsHopsBonusHint;

	public static string SettingsHopsKey => sL.SettingsHopsKey;

	public static string SettingsApply => sL.SettingsApply;

	public static string SettingsClan => sL.SettingsClan;

	public static string SettingsNickCheck => sL.SettingsNickCheck;

	public static string SettingsNickMaxLenght => sL.SettingsNickMaxLenght;

	public static string SettingsYourNickUsedInGame => sL.SettingsYourNickUsedInGame;

	public static string SettingsYouAllowToChangeNick => sL.SettingsYouAllowToChangeNick;

	public static string SettingsTimes => sL.SettingsTimes;

	public static string SettingsBuyNickChange => sL.SettingsBuyNickChange;

	public static string SettingsBuyChange => sL.SettingsBuyChange;

	public static string SettingsBuyColorChange => sL.SettingsBuyColorChange;

	public static string SettingsBuyChangePopUp => sL.SettingsBuyChangePopUp;

	public static string SettingsBuyChangeColorPopUp => sL.SettingsBuyChangeColorPopUp;

	public static string SettingsTransoprentyRadar => sL.SettingsTransoprentyRadar;

	public static string SettingsShowProgressContract => sL.SettingsShowProgressContract;

	public static string SettingsSimpleShowContract => sL.SettingsSimpleShowContract;

	public static string SettingsAlwaysShowHpDef => sL.SettingsAlwaysShowHpDef;

	public static string SettingsAutorespawn => sL.SettingsAutorespawn;

	public static string SettingsSwitchOffChat => sL.SettingsSwitchOffChat;

	public static string SettingsSecondaryEquiped => sL.SettingsSecondaryEquiped;

	public static string SettingsHideInterface => sL.SettingsHideInterface;

	public static string SettingsEnableFullScreenInBattle => sL.SettingsEnableFullScreenInBattle;

	public static string SettingsScreenRez => sL.SettingsScreenRez;

	public static string SettingsModelQuality => sL.SettingsModelQuality;

	public static string SettingsPostEffect => sL.SettingsPostEffect;

	public static string LimitFrameRate => sL.LimitFrameRate;

	public static string SettingsGraphicQuality => sL.SettingsGraphicQuality;

	public static string SettingsVeryLow => sL.SettingsVeryLow;

	public static string SettingsLowMiddle => sL.SettingsLowMiddle;

	public static string SettingsCustom => sL.SettingsCustom;

	public static string SettingsAdvancedSettingsGr => sL.SettingsAdvancedSettingsGr;

	public static string SettingsShadowRadius => sL.SettingsShadowRadius;

	public static string SettingsPaltryObjects => sL.SettingsPaltryObjects;

	public static string SettingsAudioMusic => sL.SettingsAudioMusic;

	public static string SettingsOverallVolume => sL.SettingsOverallVolume;

	public static string SettingsSoundVolume => sL.SettingsSoundVolume;

	public static string SettingsRadioVolume => sL.SettingsRadioVolume;

	public static string SettingsTextureQuality => sL.SettingsTextureQuality;

	public static string SettingsShadowQuality => sL.SettingsShadowQuality;

	public static string SettingsLightningQuality => sL.SettingsLightningQuality;

	public static string SettingsPhysicsQuality => sL.SettingsPhysicsQuality;

	public static string SettingsDefaultValue => sL.SettingsDefaultValue;

	public static string SettingsAction => sL.SettingsAction;

	public static string SettingsContolButton => sL.SettingsContolButton;

	public static string SettingsMouseSensitivity => sL.SettingsMouseSensitivity;

	public static string SettingsInvertMouse => sL.SettingsInvertMouse;

	public static string SettingsHold => sL.SettingsHold;

	public static string SettingsMoveForward => sL.SettingsMoveForward;

	public static string SettingsMoveBack => sL.SettingsMoveBack;

	public static string SettingsMoveLeft => sL.SettingsMoveLeft;

	public static string SettingsMoveRight => sL.SettingsMoveRight;

	public static string SettingsJump => sL.SettingsJump;

	public static string SettingsWalk => sL.SettingsWalk;

	public static string SettingsSit => sL.SettingsSit;

	public static string SettingsFire => sL.SettingsFire;

	public static string SettingsAim => sL.SettingsAim;

	public static string SettingsRecharge => sL.SettingsRecharge;

	public static string SettingsGrenade => sL.SettingsGrenade;

	public static string SettingsKnife => sL.SettingsKnife;

	public static string SettingsFireMode => sL.SettingsFireMode;

	public static string SettingsSwitchWeapon => sL.SettingsSwitchWeapon;

	public static string SettingsSelectPistol => sL.SettingsSelectPistol;

	public static string SettingsSelectMainWeapon => sL.SettingsSelectMainWeapon;

	public static string SettingsUse => sL.SettingsUse;

	public static string SettingsCallSupport => sL.SettingsCallSupport;

	public static string SettingsCallMortarStrike => sL.SettingsCallMortarStrike;

	public static string SettingsCallSonar => sL.SettingsCallSonar;

	public static string SettingsUseSpecEquipment => sL.SettingsUseSpecEquipment;

	public static string SettingsHideShowInterface => sL.SettingsHideShowInterface;

	public static string SettingsMatchStatistics => sL.SettingsMatchStatistics;

	public static string SettingsExitToMainMenu => sL.SettingsExitToMainMenu;

	public static string SettingsFullScreen => sL.SettingsFullScreen;

	public static string SettingsTeamChange => sL.SettingsTeamChange;

	public static string SettingsTeamMessage => sL.SettingsTeamMessage;

	public static string SettingsMessageToAll => sL.SettingsMessageToAll;

	public static string SettingsRadioCommand => sL.SettingsRadioCommand;

	public static string SettingsScreenshot => sL.SettingsScreenshot;

	public static string SettingsNetworkDescr0 => sL.SettingsNetworkDescr0;

	public static string SettingsNetworkDescr1 => sL.SettingsNetworkDescr1;

	public static string SettingsNetworkDescr2 => sL.SettingsNetworkDescr2;

	public static string SettingsNetworkDescr3 => sL.SettingsNetworkDescr3;

	public static string SettingsNetworkDescr4 => sL.SettingsNetworkDescr4;

	public static string SettingsNetworkDescr5 => sL.SettingsNetworkDescr5;

	public static string SettingsNetworkDescr6 => sL.SettingsNetworkDescr6;

	public static string GrenadeThrowMessage1 => sL.GrenadeThrowMessage1;

	public static string GrenadeThrowMessage2 => sL.GrenadeThrowMessage2;

	public static string SGGlobal => sL.SGGlobal;

	public static string SGWhithoutRating => sL.SGWhithoutRating;

	public static string SGFritends => sL.SGFritends;

	public static string SGFavorites => sL.SGFavorites;

	public static string SGLatests => sL.SGLatests;

	public static string SGServer => sL.SGServer;

	public static string SGMap => sL.SGMap;

	public static string SGRate => sL.SGRate;

	public static string SGPlayers => sL.SGPlayers;

	public static string SGMode => sL.SGMode;

	public static string SGEmpty => sL.SGEmpty;

	public static string SGFull => sL.SGFull;

	public static string SGLevel => sL.SGLevel;

	public static string SGCreateServer => sL.SGCreateServer;

	public static string SGConnect => sL.SGConnect;

	public static string ChToAll => sL.ChToAll;

	public static string ChToTeam => sL.ChToTeam;

	public static string Task => sL.Task;

	public static string Packages => sL.Packages;

	public static string IdleKick => sL.IdleKick;

	public static string PingKickHeader => sL.PingKickHeader;

	public static string PingKickBody1 => sL.PingKickBody1;

	public static string PingKickBody2 => sL.PingKickBody2;

	public static string TeamKillKick => sL.TeamKillKick;

	public static string TeamKillBan => sL.TeamKillBan;

	public static string ErrorNetworkProtocol => sL.ErrorNetworkProtocol;

	public static string FloodKick => sL.FloodKick;

	public static string ServerFullPlayers => sL.ServerFullPlayers;

	public static string ServerFullSpec => sL.ServerFullSpec;

	public static string ServerFullSlot => sL.ServerFullSlot;

	public static string ServerSlotAvaliable => sL.ServerSlotAvaliable;

	public static string ServerRestarted => sL.ServerRestarted;

	public static string UserQuited => sL.UserQuited;

	public static string ServerDisconnect => sL.ServerDisconnect;

	public static string Dead => sL.Dead;

	public static string ServerDisconnetProfileLoadError => sL.ServerDisconnetProfileLoadError;

	public static string ServerDisconnetKeepAliveError => sL.ServerDisconnetKeepaliveError;

	public static string ProjectNews => sL.ProjectNews;

	public static string BadlyFinishedBoy => sL.BadlyFinishedBoy;

	public static string ExittingFromServer => sL.ExittingFromServer;

	public static string WrongPassword => sL.WrongPassword;

	public static string YouAreAlreadyAtServer => sL.YouAreAlreadyAtServer;

	public static string ClientNotMatchTheServerVersion => sL.ClientNotMatchTheServerVersion;

	public static string ConnetionDropped => sL.ConnetionDropped;

	public static string ServerForciblyClosed => sL.ServerForciblyClosed;

	public static string VotedFor => sL.VotedFor;

	public static string SuspectedUser => sL.SuspectedUser;

	public static string PromoCodeAlreadyActivated => sL.PromoCodeAlreadyActivated;

	public static string PromoObsolete => sL.PromoObsolete;

	public static string PromoCodeAlreadyActivatedThisMember => sL.PromoCodeAlreadyActivatedThisMember;

	public static string PromoUnknownCode => sL.PromoUnknownCode;

	public static string PromoUnknownError => sL.PromoUnknownError;

	public static string PromoErrorActivation => sL.PromoErrorActivation;

	public static string PromoActivated => sL.PromoActivated;

	public static string ProcessingRequest => sL.ProcessingRequest;

	public static string FundsDelivery => sL.FundsDelivery;

	public static string FundsDeliveryFailed => sL.FundsDeliveryFailed;

	public static string ClanTransactionLoading => sL.ClanTransactionLoading;

	public static string ClanTransactionLoadingFailed => sL.ClanTransactionLoadingFailed;

	public static string BuyKit => sL.BuyKit;

	public static string BuyKitProcessing => sL.BuyKitProcessing;

	public static string KitDelivered => sL.KitDelivered;

	public static string BuySet => sL.BuySet;

	public static string BuyBox => sL.BuyBox;

	public static string BuyBoxRequest => sL.BuyBoxRequest;

	public static string BuyBoxProcessing => sL.BuyBoxProcessing;

	public static string BoxDelivered => sL.BoxDelivered;

	public static string BuyBoxAttention => sL.BuyBoxAttention;

	public static string BuyNick => sL.BuyNick;

	public static string BuyNickColor => sL.BuyNickColor;

	public static string BuyNickProcessing => sL.BuyNickProcessing;

	public static string BuyNickColorProcessing => sL.BuyNickColorProcessing;

	public static string NickDelivered => sL.NickDelivered;

	public static string CrrierBonus => sL.CrrierBonus;

	public static string GetLevel0 => sL.GetLevel0;

	public static string GetLevel1 => sL.GetLevel1;

	public static string Modification => sL.Modification;

	public static string ModificationProcessing => sL.ModificationProcessing;

	public static string Repair => sL.Repair;

	public static string EquipmentRepaired => sL.EquipmentRepaired;

	public static string RepairFailure => sL.RepairFailure;

	public static string RepairProcessing => sL.RepairProcessing;

	public static string ServerLoadOnFail0 => sL.ServerLoadOnFail0;

	public static string ServerLoadOnFail1 => sL.ServerLoadOnFail1;

	public static string ServerLoadOnFail2 => sL.ServerLoadOnFail2;

	public static string ServerLoadOnFail3 => sL.ServerLoadOnFail3;

	public static string ServerLoadOnFail4 => sL.ServerLoadOnFail4;

	public static string DailyBonus => sL.DailyBonus;

	public static string StatsOneDone => sL.StatsOneDone;

	public static string StatsMinusOne => sL.StatsMinusOne;

	public static string StatsThisOneDone => sL.StatsThisOneDone;

	public static string SUITE => sL.SUITE;

	public static string WTaskNotCount => sL.WTaskNotCount;

	public static string[] ClassName => sL.ClassName;

	public static string HGUnlock => sL.HGUnlock;

	public static string HGUnlockQuestion => sL.HGUnlockQuestion;

	public static string RepairQuestion => sL.RepairQuestion;

	public static string HGState => sL.HGState;

	public static string HGWeaponBrokenNeedRepair => sL.HGWeaponBrokenNeedRepair;

	public static string HGIndestructible => sL.HGIndestructible;

	public static string HGPayQuestion => sL.HGPayQuestion;

	public static string HGRent => sL.HGRent;

	public static string HGRentQuestion => sL.HGRentQuestion;

	public static string HGWeapon => sL.HGWeapon;

	public static string HGPremiumBuy => sL.HGPremiumBuy;

	public static string HGBuyQuestion => sL.HGBuyQuestion;

	public static string ForeverNormal => sL.ForeverNormal;

	public static string HGAvaliable => sL.HGAvaliable;

	public static string HGNotAvaliable => sL.HGNotAvaliable;

	public static string[] MHGDescr => sL.MHGDescr;

	public static string MHGHelp => sL.MHGHelp;

	public static string MRYourResult => sL.MRYourResult;

	public static string MRBestResult => sL.MRBestResult;

	public static string MRCreditsForProgress => sL.MRCreditsForProgress;

	public static string MRExpRate => sL.MRExpRate;

	public static string MRSkill => sL.MRSkill;

	public static string MRDoubleExp => sL.MRDoubleExp;

	public static string MRPlayersTax => sL.MRPlayersTax;

	public static string MRNightCredits => sL.MRNightCredits;

	public static string MRNightExp => sL.MRNightExp;

	public static string MRSPSpend => sL.MRSPSpend;

	public static string MRMPSpend => sL.MRMPSpend;

	public static string MRMatchBonus => sL.MRMatchBonus;

	public static string MRClanExpDep => sL.MRClanExpDep;

	public static string MRClanCrDep => sL.MRClanCrDep;

	public static string MRTotal => sL.MRTotal;

	public static string MREarnExp => sL.MREarnExp;

	public static string MRBestResultForMatch => sL.MRBestResultForMatch;

	public static string MRNoAchievements => sL.MRNoAchievements;

	public static string MRBestPlayer => sL.MRBestPlayer;

	public static string MRWorthPlayer => sL.MRWorthPlayer;

	public static string MRWin => sL.MRWin;

	public static string MRDraw => sL.MRDraw;

	public static string MRMatchResult => sL.MRMatchResult;

	public static string MRGameTime => sL.MRGameTime;

	public static string MRKillsTotal => sL.MRKillsTotal;

	public static string MRDeathTotal => sL.MRDeathTotal;

	public static string MainMaxMatchesDescr => sL.MainMaxMatchesDescr;

	public static string RadarBeaconSet => sL.RadarBeaconSet;

	public static string ServerGUICreatingServer => sL.ServerGUICreatingServer;

	public static string ServerGUICreate => sL.ServerGUICreate;

	public static string ServerGUIName => sL.ServerGUIName;

	public static string ServerGUIPlayersCount => sL.ServerGUIPlayersCount;

	public static string ServerGUIGameMode => sL.ServerGUIGameMode;

	public static string RadioEmpty0 => sL.RadioEmpty0;

	public static string RadioEmpty1 => sL.RadioEmpty1;

	public static string RadioStart => sL.RadioStart;

	public static string RadioStart0 => sL.RadioStart0;

	public static string RadioStart1 => sL.RadioStart1;

	public static string RadioReceived => sL.RadioReceived;

	public static string RadioReceived0 => sL.RadioReceived0;

	public static string RadioReceived1 => sL.RadioReceived1;

	public static string RadioCover => sL.RadioCover;

	public static string RadioCover0 => sL.RadioCover0;

	public static string RadioCover1 => sL.RadioCover1;

	public static string RadioAttention => sL.RadioAttention;

	public static string RadioAttention0 => sL.RadioAttention0;

	public static string RadioAttention1 => sL.RadioAttention1;

	public static string RadioClear => sL.RadioClear;

	public static string RadioClear0 => sL.RadioClear0;

	public static string RadioClear1 => sL.RadioClear1;

	public static string RadioStop => sL.RadioStop;

	public static string RadioStop0 => sL.RadioStop0;

	public static string RadioStop1 => sL.RadioStop1;

	public static string RadioGood => sL.RadioGood;

	public static string RadioGood0 => sL.RadioGood0;

	public static string RadioGood1 => sL.RadioGood1;

	public static string RadioFollowMe => sL.RadioFollowMe;

	public static string RadioFollowMe0 => sL.RadioFollowMe0;

	public static string RadioFollowMe1 => sL.RadioFollowMe1;

	public static string RadioHelp => sL.RadioHelp;

	public static string RadioHelp0 => sL.RadioHelp0;

	public static string RadioHelp1 => sL.RadioHelp1;

	public static string RadioCancel => sL.RadioCancel;

	public static string RadioCancel0 => sL.RadioCancel0;

	public static string RadioCancel1 => sL.RadioCancel1;

	public static string MatchExp => sL.MatchExp;

	public static string TeamWin => sL.TeamWin;

	public static string Accuracy => sL.Accuracy;

	public static string Impact => sL.Impact;

	public static string Damage => sL.Damage;

	public static string FireRate => sL.FireRate;

	public static string Mobility => sL.Mobility;

	public static string ReloadRate => sL.ReloadRate;

	public static string Ammunition => sL.Ammunition;

	public static string Cartridge => sL.Cartridge;

	public static string Penetration => sL.Penetration;

	public static string Objective => sL.Objective;

	public static string EffectiveDistance => sL.EffectiveDistance;

	public static string ShotGrouping => sL.ShotGrouping;

	public static string HearDistance => sL.HearDistance;

	public static string MainGUIFreeChooseWeapon => sL.MainGUIFreeChooseWeapon;

	public static string MainGUIBlocked => sL.MainGUIBlocked;

	public static string MainGUIChooseSavedSets => sL.MainGUIChooseSavedSets;

	public static string Unlock => sL.Unlock;

	public static string WeaponView => sL.WeaponView;

	public static string Spectators => sL.Spectators;

	public static string InviteFriends => sL.InviteFriends;

	public static string YouMadeDoubleHeadshot => sL.YouMadeDoubleHeadshot;

	public static string YouMadeTripleKill => sL.YouMadeTripleKill;

	public static string YouMadeQuadKill => sL.YouMadeQuadKill;

	public static string YouMadeRageKill => sL.YouMadeRageKill;

	public static string YouMadeStormKill => sL.YouMadeStormKill;

	public static string YouMadeProKill => sL.YouMadeProKill;

	public static string YouMadeLegendaryKill => sL.YouMadeLegendaryKill;

	public static string[] MHGtabs => sL.MHGtabs;

	public static string ChooseDislocate => sL.ChooseDislocate;

	public static string Dislocate => sL.Dislocate;

	public static string SettingsCharacterQuality => sL.SettingsCharacterQuality;

	public static string Ready => sL.Ready;

	public static string TutorHintFitstTime => sL.TutorHintFitstTime;

	public static string TutorNickname => sL.TutorNickname;

	public static string TutorExpBar => sL.TutorExpBar;

	public static string TutorContracts => sL.TutorContracts;

	public static string TutorBalance => sL.TutorBalance;

	public static string TutorBuyWeapon => sL.TutorBuyWeapon;

	public static string TutorConfirmPayment => sL.TutorConfirmPayment;

	public static string TutorEquipPrimary => sL.TutorEquipPrimary;

	public static string TutorInstallWtask => sL.TutorInstallWtask;

	public static string TutorEquipSecondary => sL.TutorEquipSecondary;

	public static string TutorSaveWeaponKit => sL.TutorSaveWeaponKit;

	public static string TutorSelectedKit => sL.TutorSelectedKit;

	public static string TutorQuickMatchOpen => sL.TutorQuickMatchOpen;

	public static string TutorQuickMatchGo => sL.TutorQuickMatchGo;

	public static string TutorFullScreen => sL.TutorFullScreen;

	public static string TutorHeader1 => sL.TutorHeader1;

	public static string TutorHeader2 => sL.TutorHeader2;

	public static string TutorHeader3 => sL.TutorHeader3;

	public static string TutorInGameControlHeader => sL.TutorInGameControlHeader;

	public static string TutorInGameWeaponChange => sL.TutorInGameWeaponChange;

	public static string TutorInGameMenu => sL.TutorInGameMenu;

	public static string TutorInGameFSmode => sL.TutorInGameFSmode;

	public static string TutorInGameWalk => sL.TutorInGameWalk;

	public static string TutorInGameMovement => sL.TutorInGameMovement;

	public static string TutorInGameReload => sL.TutorInGameReload;

	public static string TutorInGameCrouch => sL.TutorInGameCrouch;

	public static string TutorInGameKnife => sL.TutorInGameKnife;

	public static string TutorInGameJump => sL.TutorInGameJump;

	public static string TutorInGameFire => sL.TutorInGameFire;

	public static string TutorInGameAim => sL.TutorInGameAim;

	public static string TutorInGameContinue => sL.TutorInGameContinue;

	public static string TutorInGameGameplayHeader => sL.TutorInGameGameplayHeader;

	public static string TutorInGameGameplayHint1_1 => sL.TutorInGameGameplayHint1_1;

	public static string TutorInGameGameplayHint1_2 => sL.TutorInGameGameplayHint1_2;

	public static string TutorInGameGameplayHint2 => sL.TutorInGameGameplayHint2;

	public static string TutorInGameGameplayHint3 => sL.TutorInGameGameplayHint3;

	public static string TutorInGameGameplayHint4 => sL.TutorInGameGameplayHint4;

	public static string DN => sL.DN;

	public static string Buyed => sL.Buyed;

	public static string Cancel => sL.Cancel;

	public static string FindInFull => sL.FindInFull;

	public static string ClansInfo => sL.ClansInfo;

	public static string ClansCreate => sL.ClansCreate;

	public static string ClansJoin => sL.ClansJoin;

	public static string ClansWars => sL.ClansWars;

	public static string ClansManagment => sL.ClansManagment;

	public static string ClansLeveling => sL.ClansLeveling;

	public static string ClansName => sL.ClansName;

	public static string ClansLead => sL.ClansLead;

	public static string ClansLeadYou => sL.ClansLeadYou;

	public static string ClansStats => sL.ClansStats;

	public static string ClansYourStats => sL.ClansYourStats;

	public static string ClansYourContribution => sL.ClansYourContribution;

	public static string ClansYourContributionHint => sL.ClansYourContributionHint;

	public static string ClansExpSliderHint => sL.ClansExpSliderHint;

	public static string ClansBalanceHint => sL.ClansBalanceHint;

	public static string ClansExpSliderInGameHint => sL.ClansExpSliderInGameHint;

	public static string ClansSize => sL.ClansSize;

	public static string ClansVictory => sL.ClansVictory;

	public static string Officers => sL.Officers;

	public static string ClansYourWarrior => sL.ClansYourWarrior;

	public static string ClansRequest1 => sL.ClansRequest1;

	public static string ClansRequest2 => sL.ClansRequest2;

	public static string ClansWithdraw => sL.ClansWithdraw;

	public static string ClansCreateLabel => sL.ClansCreateLabel;

	public static string ClansRequestLeft => sL.ClansRequestLeft;

	public static string ClansRaceBtn => sL.ClansRaceBtn;

	public static string ClansWarsBtn => sL.ClansWarsBtn;

	public static string ClansArmoryBtn => sL.ClansArmoryBtn;

	public static string ClansCamouflageBtn => sL.ClansCamouflageBtn;

	public static string ClansHistory => sL.ClansHistory;

	public static string ClansClantag => sL.ClansClantag;

	public static string ClansClantagColor => sL.ClansClantagColor;

	public static string ChangeNickColor => sL.ChangeNickColor;

	public static string ClansClanName => sL.ClansClanName;

	public static string ClansBase => sL.ClansBase;

	public static string ClansExtended => sL.ClansExtended;

	public static string ClansPremium => sL.ClansPremium;

	public static string ClansCreateHint1 => sL.ClansCreateHint1;

	public static string ClansCreateHint2 => sL.ClansCreateHint2;

	public static string ClansCreateHint3 => sL.ClansCreateHint3;

	public static string ClansCreateHint4 => sL.ClansCreateHint4;

	public static string ClansCreateHint5 => sL.ClansCreateHint5;

	public static string ClansCreateHint6 => sL.ClansCreateHint6;

	public static string ClansManagmentDiscard1 => sL.ClansManagmentDiscard1;

	public static string ClansManagmentDiscard2 => sL.ClansManagmentDiscard2;

	public static string ClansManagmentExtend => sL.ClansManagmentExtend;

	public static string ClansManagmentLeave => sL.ClansManagmentLeave;

	public static string ClansManagmentRequest => sL.ClansManagmentRequest;

	public static string ClansManagmentCurrent => sL.ClansManagmentCurrent;

	public static string ClansBalance => sL.ClansBalance;

	public static string ClansSkillAccess => sL.ClansSkillAccess;

	public static string ClansMinimalTransaction => sL.ClansMinimalTransaction;

	public static string ClansTableContribution => sL.ClansTableContribution;

	public static string ClansTableDiff => sL.ClansTableDiff;

	public static string ClansRaceAttention => sL.ClansRaceAttention;

	public static string ClansRaceHint => sL.ClansRaceHint;

	public static string ClansRaceHint1 => sL.ClansRaceHint1;

	public static string ClansRaceEnding => sL.ClansRaceEnding;

	public static string ClansRaceExp => sL.ClansRaceExp;

	public static string ClansRaceKills => sL.ClansRaceKills;

	public static string ClansDisbanded => sL.ClansDisbanded;

	public static string ClansPopupError => sL.ClansPopupError;

	public static string ClansPopupCreate => sL.ClansPopupCreate;

	public static string ClansPopupCreateHint1 => sL.ClansPopupCreateHint1;

	public static string ClansPopupCreateHint2 => sL.ClansPopupCreateHint2;

	public static string ClansPopupCreateHint3 => sL.ClansPopupCreateHint3;

	public static string ClansPopupCreateHint4 => sL.ClansPopupCreateHint4;

	public static string ClansPopupCreateHint5 => sL.ClansPopupCreateHint5;

	public static string ClansPopupCreateError1 => sL.ClansPopupCreateError1;

	public static string ClansPopupCreateError2 => sL.ClansPopupCreateError1;

	public static string ClansPopupExtend => sL.ClansPopupExtend;

	public static string ClansPopupExtendHint => sL.ClansPopupExtendHint;

	public static string ClansPopupRequest => sL.ClansPopupRequest;

	public static string ClansPopupRequestFailedByOrder1 => sL.ClansPopupRequestFailedByOrder1;

	public static string ClansPopupRequestFailedByOrder2 => sL.ClansPopupRequestFailedByOrder2;

	public static string ClansPopupRequestFailedByVacancy1 => sL.ClansPopupRequestFailedByVacancy1;

	public static string ClansPopupRequestFailedByVacancy2 => sL.ClansPopupRequestFailedByVacancy2;

	public static string ClansPopupRequestFailedByVacancy3 => sL.ClansPopupRequestFailedByVacancy3;

	public static string ClansPopupDiscard => sL.ClansPopupDiscard;

	public static string ClansPopupDiscardHint => sL.ClansPopupDiscardHint;

	public static string ClansPopupDismiss => sL.ClansPopupDismiss;

	public static string ClansPopupDismissHint1 => sL.ClansPopupDismissHint1;

	public static string ClansPopupDismissHint2 => sL.ClansPopupDismissHint2;

	public static string ClansPopupLeave => sL.ClansPopupLeave;

	public static string ClansPopupLeaveHint => sL.ClansPopupLeaveHint;

	public static string ClansPopupBalance => sL.ClansPopupBalance;

	public static string ClansPopupBalanceHint => sL.ClansPopupBalanceHint;

	public static string ClansHistoryWho => sL.ClansHistoryWho;

	public static string CreateClan => sL.CreateClan;

	public static string CreateClanProcessing => sL.CreateClanProcessing;

	public static string CreateClanComplete => sL.CreateClanComplete;

	public static string ExtendClan => sL.ExtendClan;

	public static string ExtendClanProcessing => sL.ExtendClanProcessing;

	public static string ExtendClanComplete => sL.ExtendClanComplete;

	public static string DeleteAllRequest => sL.DeleteAllRequest;

	public static string DeleteAllRequestProcessing => sL.DeleteAllRequestProcessing;

	public static string DeleteAllRequestComplete => sL.DeleteAllRequestComplete;

	public static string KickFromClan => sL.KickFromClan;

	public static string KickFromClanProcessing => sL.KickFromClanProcessing;

	public static string KickFromClanComplete => sL.KickFromClanComplete;

	public static string SendRequest => sL.SendRequest;

	public static string SendRequestProcessing => sL.SendRequestProcessing;

	public static string SendRequestComplete => sL.SendRequestComplete;

	public static string RevokeRequest => sL.RevokeRequest;

	public static string RevokeRequestProcessing => sL.RevokeRequestProcessing;

	public static string RevokeRequestComplete => sL.RevokeRequestComplete;

	public static string AcceptRequest => sL.AcceptRequest;

	public static string AcceptRequestProcessing => sL.AcceptRequestProcessing;

	public static string AcceptRequestComplete => sL.AcceptRequestComplete;

	public static string DeleteRequest => sL.DeleteRequest;

	public static string DeleteRequestProcessing => sL.DeleteRequestProcessing;

	public static string DeleteRequestComplete => sL.DeleteRequestComplete;

	public static string ExitClan => sL.ExitClan;

	public static string ExitClanProcessing => sL.ExitClanProcessing;

	public static string ExitClanComplete => sL.ExitClanComplete;

	public static string ClanListLoading => sL.ClanListLoading;

	public static string ClanListLoadingDesc => sL.ClanListLoadingDesc;

	public static string ClanListLoadingFin => sL.ClanListLoadingFin;

	public static string ClanListLoadingErrDesc => sL.ClanListLoadingErrDesc;

	public static string ClanDetailLoading => sL.ClanDetailLoading;

	public static string ClanDetailLoadingDesc => sL.ClanDetailLoadingDesc;

	public static string ClanDetailLoadingFin => sL.ClanDetailLoadingFin;

	public static string ClanDetailLoadingErrDesc => sL.ClanDetailLoadingErrDesc;

	public static string ClansCheck => sL.ClansCheck;

	public static string ClansAvailable => sL.ClansAvailable;

	public static string ClansUnavailable => sL.ClansUnavailable;

	public static string CurrentColor => sL.CurrentColor;

	public static string ClansHomePage => sL.ClansHomePage;

	public static string ClansHomePageHint => sL.ClansHomePageHint;

	public static string ClansHeadquarters1 => sL.ClansHeadquarters1;

	public static string ClansHeadquarters2 => sL.ClansHeadquarters2;

	public static string ClansLeader => sL.ClansLeader;

	public static string ClansLieutenant => sL.ClansLieutenant;

	public static string ClansOfficer => sL.ClansOfficer;

	public static string ClansContractor => sL.ClansContractor;

	public static string ClansLeaderShort => sL.ClansLeaderShort;

	public static string ClansLieutenantShort => sL.ClansLieutenantShort;

	public static string ClansOfficerShort => sL.ClansOfficerShort;

	public static string ClansNotInClan => sL.ClansNotInClan;

	public static string Role => sL.Role;

	public static string Earn => sL.Earn;

	public static string ClansEditPopupHeader => sL.ClansEditPopupHeader;

	public static string ClansSetLeaderPopupHeader => sL.ClansSetLeaderPopupHeader;

	public static string ClansSetLtPopupHeader => sL.ClansSetLtPopupHeader;

	public static string ClansSetOfficerPopupHeader => sL.ClansSetOfficerPopupHeader;

	public static string ClansDismissLtPopupHeader => sL.ClansDismissLtPopupHeader;

	public static string ClansDismissOfficerPopupHeader => sL.ClansDismissOfficerPopupHeader;

	public static string ClansSetLeaderPopupBody => sL.ClansSetLeaderPopupBody;

	public static string ClansSetLtPopupBody => sL.ClansSetLtPopupBody;

	public static string ClansDismissLtPopupBody => sL.ClansDismissLtPopupBody;

	public static string ClansSetOfficerPopupBody => sL.ClansSetOfficerPopupBody;

	public static string ClansDismissOfficerPopupBody => sL.ClansDismissOfficerPopupBody;

	public static string ClansSetLeaderPopupHint => sL.ClansSetLeaderPopupHint;

	public static string ClansSetLtPopupHint => sL.ClansSetLtPopupHint;

	public static string ClansSetOfficerPopupHint => sL.ClansSetOfficerPopupHint;

	public static string ClansEditMessagePopup => sL.ClansEditMessagePopup;

	public static string ClansEditMessageCharactersleft => sL.ClansEditMessageCharactersleft;

	public static string ClansDefaultMessage => sL.ClansDefaultMessage;

	public static string ClansError1001 => sL.ClansError1001;

	public static string ClansError1002 => sL.ClansError1002;

	public static string ClansError1003 => sL.ClansError1003;

	public static string ClansError1004 => sL.ClansError1004;

	public static string ClansError1005 => sL.ClansError1005;

	public static string ClansError1006 => sL.ClansError1006;

	public static string ClansError1007 => sL.ClansError1007;

	public static string ClansError1008 => sL.ClansError1008;

	public static string ClansError1009 => sL.ClansError1009;

	public static string ClansError1010 => sL.ClansError1010;

	public static string ClansError1011 => sL.ClansError1011;

	public static string ClansError1012 => sL.ClansError1012;

	public static string ClansError1013 => sL.ClansError1013;

	public static string ClansError1014 => sL.ClansError1014;

	public static string ClansError1015 => sL.ClansError1015;

	public static string ClansError1016 => sL.ClansError1016;

	public static string ClansError1017 => sL.ClansError1017;

	public static string ClansError1018 => sL.ClansError1018;

	public static string ClansError1019 => sL.ClansError1019;

	public static string ClansError1020 => sL.ClansError1020;

	public static string ClansError1100 => sL.ClansError1100;

	public static string NotEnoughWarriorTasks => sL.NotEnoughWarriorTasks;

	public static string NotEnoughWarriorExp => sL.NotEnoughWarriorExp;

	public static string Reward => sL.Reward;

	public static string And => sL.And;

	public static string For => sL.For;

	public static string GotAchievement0 => sL.GotAchievement0;

	public static string GotAchievement1 => sL.GotAchievement1;

	public static string Roulette => sL.Roulette;

	public static string RouletteTries => sL.RouletteTries;

	public static string RouletteDescription => sL.RouletteDescription;

	public static string RouleteTriesLeft => sL.RouleteTriesLeft;

	public static string RouletteTriesAdd => sL.RouletteTriesAdd;

	public static string RouletteRoll => sL.RouletteRoll;

	public static string RouletteWin => sL.RouletteWin;

	public static string RouletteWinSpecial => sL.RouletteWinSpecial;

	public static string RouletteWinSkill => sL.RouletteWinSkill;

	public static string RouletteWinWeapon => sL.RouletteWinWeapon;

	public static string RouletteLose => sL.RouletteLose;

	public static string RouletteTryAgain => sL.RouletteTryAgain;

	public static string RouletteTriesEnded => sL.RouletteTriesEnded;

	public static string RouletteWaitOrBuy => sL.RouletteWaitOrBuy;

	public static string RouletteSkill => sL.RouletteSkill;

	public static string RouletteWeapon => sL.RouletteWeapon;

	public static string RoulettePopupHeader => sL.RoulettePopupHeader;

	public static string RoulettePopupBody => sL.RoulettePopupBody;

	public static string RouletteAttempt => sL.RouletteAttempt;

	public static string RouletteCamo => sL.RouletteCamo;

	public static string RouletteOneAttempt => sL.RouletteOneAttempt;

	public static string RouletteCamouflage => sL.RouletteCamouflage;

	public static string DataBaseFailure => sL.DataBaseFailure;

	public static string LevelFailure => sL.LevelFailure;

	public static string LeagueRank => sL.LeagueRank;

	public static string LeaguePlace => sL.LeaguePlace;

	public static string LeagueLP => sL.LeagueLP;

	public static string LeagueWins => sL.LeagueWins;

	public static string LeagueDefeats => sL.LeagueDefeats;

	public static string LeagueLeaves => sL.LeagueLeaves;

	public static string LeagueRatio => sL.LeagueRatio;

	public static string LeagueRules => sL.LeagueRules;

	public static string LeagueCurrentPrizes => sL.LeagueCurrentPrizes;

	public static string LeaguePastPrizes => sL.LeaguePastPrizes;

	public static string LeagueFuturePrizes => sL.LeagueFuturePrizes;

	public static string LeagueRating => sL.LeagueRating;

	public static string LeagueSearchGame => sL.LeagueSearchGame;

	public static string LeagueCancel => sL.LeagueCancel;

	public static string LeagueBoosters => sL.LeagueBoosters;

	public static string LeagueSeasonEnd => sL.LeagueSeasonEnd;

	public static string LeagueSeasonBreak => sL.LeagueSeasonBreak;

	public static string LeagueRatingHeaderLvl => sL.LeagueRatingHeaderLvl;

	public static string LeagueRatingHeaderNameNick => sL.LeagueRatingHeaderNameNick;

	public static string LeagueRatingHeaderLP => sL.LeagueRatingHeaderLP;

	public static string LeagueRatingHeaderWins => sL.LeagueRatingHeaderWins;

	public static string LeagueRatingHeaderDefeats => sL.LeagueRatingHeaderDefeats;

	public static string LeagueRatingHeaderLeaves => sL.LeagueRatingHeaderLeaves;

	public static string LeagueSearching => sL.LeagueSearching;

	public static string LeagueInQueue => sL.LeagueInQueue;

	public static string LeaguePlaying => sL.LeaguePlaying;

	public static string LeagueAdBoosters => sL.LeagueAdBoosters;

	public static string LeagueGameReady => sL.LeagueGameReady;

	public static string LeagueAccept => sL.LeagueAccept;

	public static string LeagueMap => sL.LeagueMap;

	public static string LeagueMode => sL.LeagueMode;

	public static string LeagueMapLoading => sL.LeagueMapLoading;

	public static string LeagueGameStarted => sL.LeagueGameStarted;

	public static string LeagueWaitingPlayers => sL.LeagueWaitingPlayers;

	public static string LeagueMatchStart => sL.LeagueMatchStart;

	public static string LeagueGoneGameResult => sL.LeagueGoneGameResult;

	public static string LeagueYourTeamWon => sL.LeagueYourTeamWon;

	public static string LeagueYourTeamLose => sL.LeagueYourTeamLose;

	public static string LeagueTie => sL.LeagueTie;

	public static string LeagueShare => sL.LeagueShare;

	public static string LeagueNext => sL.LeagueNext;

	public static string LeaguePointLeft => sL.LeaguePointLeft;

	public static string LeagueYouLeave => sL.LeagueYouLeave;

	public static string LeagueNotAvailable => sL.LeagueNotAvailable;

	public static string LeaguePrizes => sL.LeaguePrizes;

	public static string LeagueNickname => sL.LeagueNickname;

	public static string LeagueKills => sL.LeagueKills;

	public static string LeagueDeaths => sL.LeagueDeaths;

	public static string LeagueAssists => sL.LeagueAssists;

	public static string LeagueUnknown => sL.LeagueUnknown;

	public static string LeagueOffSeason => sL.LeagueOffSeason;

	public static string LeagueWinners => sL.LeagueWinners;

	public static string LeaguePopupFirst => sL.LeaguePopupFirst;

	public static string LeaguePopupSecond => sL.LeaguePopupSecond;

	public static string LeaguePopupThird => sL.LeaguePopupThird;

	public static string LeaguePopupYourResults => sL.LeaguePopupYourResults;

	public static string LeaguePopupYourRewards => sL.LeaguePopupYourRewards;

	public static string LeaguePopupCongrats => sL.LeaguePopupCongrats;

	public static string LeagueCurrent => sL.LeagueCurrent;

	public static string LeaguePast => sL.LeaguePast;

	public static string LeagueFuture => sL.LeagueFuture;

	public static string LeagueNotification1 => sL.LeagueNotification1;

	public static string LeagueNotification2 => sL.LeagueNotification2;

	public static string League => sL.League;

	public static string LeagueUpper => sL.LeagueUpper;

	public static string LeagueLoading => sL.LeagueLoading;

	public static string LeagueAvailableHintStart => sL.LeagueAvailableHintStart;

	public static string LeagueAvailableHintEnd => sL.LeagueAvailableHintEnd;

	public static string Hours => sL.Hours;

	public static string HightPacketLoss => sL.HightPacketLoss;

	public static string HighPing => sL.HighPing;

	public static string GettingServerList => sL.GettingServerList;

	public static string Sorting => sL.Sorting;

	public static string GamelistIsNotAvailable => sL.GamelistIsNotAvailable;

	public static string KillStreak => sL.KillStreak;

	public static string WeatherEffects => sL.WeatherEffects;

	public static string UnityCaching => sL.UnityCaching;

	public static string ProKillScreenShotSetting => sL.ProKillScreenShotSetting;

	public static string QuadKillScreenShotSetting => sL.QuadKillScreenShotSetting;

	public static string LevelUpScreenShotSetting => sL.LevelUpScreenShotSetting;

	public static string AchievementScreenShotSetting => sL.AchievementScreenShotSetting;

	public static string AutoScreenshotAt => sL.AutoScreenshotAt;

	public static string GoFullscreen => sL.GoFullscreen;

	public static string FriendsShort => sL.FriendsShort;

	public static string FriendsOne => sL.FriendsOne;

	public static string FriendsSeveral => sL.FriendsSeveral;

	public static string AddToFavorites => sL.AddToFavorites;

	public static string RemoveFromFavorites => sL.RemoveFromFavorites;

	public static string AddToFavoritesQuestion => sL.AddToFavoritesQuestion;

	public static string AddToFavoritesHint => sL.AddToFavoritesHint;

	public static string RemoveFromFavoritesQuestion => sL.RemoveFromFavoritesQuestion;

	public static string AllowToAddMe => sL.AllowToAddMe;

	public static string AddToFavoritesLimitReached => sL.AddToFavoritesLimitReached;

	public static string AddToFavoritesDeniedByUser => sL.AddToFavoritesDeniedByUser;

	public static string HintRatingBtnTop => sL.HintRatingBtnTop;

	public static string SeasonTop => sL.SeasonTop;

	public static string Season => sL.Season;

	public static string HintRatingBtnHardcore => sL.HintRatingBtnHardcore;

	public static string HintRatingBtnTopOnline => sL.HintRatingBtnTopOnline;

	public static string HintRatingBtnTopFriends => sL.HintRatingBtnTopFriends;

	public static string HintRatingBtnTopYourPosition => sL.HintRatingBtnTopYourPosition;

	public static string HintRatingBtnFavorites => sL.HintRatingBtnFavorites;

	public static string HintRatingBtnRefresh => sL.HintRatingBtnRefresh;

	public static string HintRatingBtnInfo => sL.HintRatingBtnInfo;

	public static string HintRatingBtnAddToFavorites => sL.HintRatingBtnAddToFavorites;

	public static string WatchlistLoadingTitle => sL.WatchlistLoadingTitle;

	public static string WatchlistLoadingBody => sL.WatchlistLoadingTitle;

	public static string WatchlistLoadedBody => sL.WatchlistLoadedBody;

	public static string BankTransactions => sL.BankTransactions;

	public static string BankTransactionsLoading => sL.BankTransactionsLoading;

	public static string BankTransactionsLoaded => sL.BankTransactionsLoaded;

	public static string RepairAllWeaponPopupHeader => sL.RepairAllWeaponPopupHeader;

	public static string RepairAllWeaponPopupBody1 => sL.RepairAllWeaponPopupBody1;

	public static string RepairAllWeaponPopupBody2 => sL.RepairAllWeaponPopupBody2;

	public static string ProfileReset => sL.ProfileReset;

	public static string ProfileResetNotification => sL.ProfileResetNotification;

	public static string ProfileResetConfirmation0 => sL.ProfileResetConfirmation0;

	public static string ProfileResetConfirmation1 => sL.ProfileResetConfirmation1;

	public static string ProfileResetConfirmation2 => sL.ProfileResetConfirmation2;

	public static string MasteringPopupMetaBuyHeader => sL.MasteringPopupMetaBuyHeader;

	public static string MasteringPopupMetaBuyBody => sL.MasteringPopupMetaBuyBody;

	public static string MasteringPopupModBuyHeader => sL.MasteringPopupModBuyHeader;

	public static string MasteringPopupModBuyBody => sL.MasteringPopupModBuyBody;

	public static string Save => sL.Save;

	public static string MasteringPopupSaveModHeader => sL.MasteringPopupSaveModHeader;

	public static string MasteringPopupSaveModProcess => sL.MasteringPopupSaveModProcess;

	public static string MasteringPopupSaveModComplete => sL.MasteringPopupSaveModComplete;

	public static string MasteringPopupSaveModError => sL.MasteringPopupSaveModError;

	public static string MasteringPopupModBuyProcess => sL.MasteringPopupModBuyProcess;

	public static string MasteringPopupModBuyComplete => sL.MasteringPopupModBuyComplete;

	public static string MasteringPopupMetaBuyProcess => sL.MasteringPopupMetaBuyProcess;

	public static string MasteringPopupMetaBuyComplete => sL.MasteringPopupMetaBuyComplete;

	public static string MasteringNotEnoughMp => sL.MasteringNotEnoughMp;

	public static string NotEnoughGp => sL.NotEnoughGp;

	public static string NotEnoughCr => sL.NotEnoughCr;

	public static string Sight => sL.Sight;

	public static string MuzzleDevice => sL.MuzzleDevice;

	public static string TacticalDevice => sL.TacticalDevice;

	public static string AmmoType => sL.AmmoType;

	public static string ModSlotUnavailable => sL.ModSlotUnavailable;

	public static string MasteringWtaskHint => sL.MasteringWtaskHint;

	public static string MasteringWeaponExp => sL.MasteringWeaponExp;

	public static string WeaponCustomization => sL.WeaponCustomization;

	public static string MpBuyError => sL.MpBuyError;

	public static string Purchase => sL.Purchase;

	public static string GetFree => sL.GetFree;

	public static string FreeCamouflage => sL.FreeCamouflage;

	public static string PopupCamouflageBuyHeader => sL.PopupCamouflageBuyHeader;

	public static string PopupCamouflageBuyBody => sL.PopupCamouflageBuyBody;

	public static string PopupCamouflageBuyComplete => sL.PopupCamouflageBuyComplete;

	public static string PopupCamouflageBuyProcess => sL.PopupCamouflageBuyProcess;

	public static string Equipped => sL.Equipped;

	public static string SortByName => sL.SortByName;

	public static string SortByPrice => sL.SortByPrice;

	public static string RouletteDiscount1 => sL.RouletteDiscount1;

	public static string RouletteDiscount2Part1 => sL.RouletteDiscount2Part1;

	public static string RouletteDiscount2Part2 => sL.RouletteDiscount2Part2;

	public static string RouletteDiscount3Part1 => sL.RouletteDiscount3Part1;

	public static string RouletteDiscount3Part2 => sL.RouletteDiscount3Part2;

	public static string Bonus => sL.Bonus;

	public static string Achievement => sL.Achievement;

	public static string StandaloneLoginCaption => sL.StandaloneLoginCaption;

	public static string StandaloneMailTextFieldCaption => sL.StandaloneMailTextFieldCaption;

	public static string StandalonePassTextFieldCaption => sL.StandalonePassTextFieldCaption;

	public static string StandaloneSignUp => sL.StandaloneSignUp;

	public static string StandaloneSignIn => sL.StandaloneSignIn;

	public static string WrongLoginData => sL.WrongLoginData;

	public static string ShowPassword => sL.ShowPassword;

	public static string RetypePassword => sL.RetypePassword;

	public static string LoginAttemptsExceeded => sL.LoginAttemptsExceeded;

	public static string Seconds => sL.Seconds;

	public static string UnknownReasonLoginFail => sL.UnknownReasonLoginFail;

	public static string TransferProfile => sL.TransferProfile;

	public static string ProfileTransferedSuccessfully => sL.ProfileTransferedSuccessfully;

	public static string ProfileAlreadyTransfered => sL.ProfileAlreadyTransfered;

	public static string ProfileTransferError => sL.ProfileTransferError;

	public static string NewLevel => sL.NewLevel;

	public static string PressToPost => sL.PressToPost;

	public static string Copy => sL.Copy;

	public static string Exit => sL.Exit;

	public static string VersionCheckCaption => sL.VersionCheckCaption;

	public static string VersionCheckDescription => sL.VersionCheckDescription;

	public static string Lang => sL.Language;

	public static string RusLanguage => sL.RusLanguage;

	public static string EngLanguage => sL.EngLanguage;

	public static string EspLanguage => sL.EspLanguage;

	public static string SavePassword => sL.SavePassword;

	public static string AreYouSure => sL.AreYouSure;

	public static string[] AwardsHints => sL.AwardsHints;

	public static string SeasonAward => sL.SeasonAward;

	public static string SeasonAwardDescription => sL.SeasonAwardDescription;

	public static string MipmapCheckFailCaption => sL.MipmapCheckFailCaption;

	public static string MipmapCheckFailDescription => sL.MipmapCheckFailDescription;

	public static string HopsKeyWonCaption => sL.HopsKeyWonCaption;

	public static string HopsKeyWonDescription => sL.HopsKeyWonDescription;

	public static string HopsActivationInstruction => sL.HopsActivationInstruction;

	private static void SetLanguage(BaseLanguage l)
	{
		if (sL != l)
		{
			sL = l;
			sL.SetLanguage();
			sL.ReAssembleMass();
		}
	}

	public static string PressM(KeyCode button)
	{
		return sL.PressM(button);
	}

	public static string Press3Mortar(KeyCode button)
	{
		return sL.Press3Mortar(button);
	}

	public static string PressMouse2(KeyCode button)
	{
		return sL.PressMouse2(button);
	}
}
