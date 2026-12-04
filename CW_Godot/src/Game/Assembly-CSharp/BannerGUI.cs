using System.Collections.Generic;
using System.Reflection;
using BannerGUINamespace.BannerQueueNamespace;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/BannerGUI")]
internal class BannerGUI : Form, CW.UI.INativeDraw
{
	private static readonly Dictionary<string, Dictionary<ModType, int>> _modsCache = new Dictionary<string, Dictionary<ModType, int>>();

	/// the former per-frame parse: Split(' '), each non-empty id through ModsStorage, keyed by mod type (Add throws on a
	/// repeated type, as before; a failed parse is not cached). Callers only read the result.
	private static Dictionary<ModType, int> ParseMods(string mods)
	{
		if (_modsCache.TryGetValue(mods, out var cached))
		{
			return cached;
		}
		Dictionary<ModType, int> dictionary = new Dictionary<ModType, int>();
		foreach (string text in mods.Split(' '))
		{
			if (!string.IsNullOrEmpty(text))
			{
				MasteringMod modById = ModsStorage.Instance().GetModById(int.Parse(text));
				dictionary.Add(modById.Type, modById.Id);
			}
		}
		if (_modsCache.Count > 256)
		{
			_modsCache.Clear();
		}
		_modsCache[mods] = dictionary;
		return dictionary;
	}

	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private TacticalPoint[] tacticalPoints;

	public Texture2D red_banner;

	public Texture2D gray_banner;

	public Texture2D yellow_banner;

	public Texture2D red_glow;

	public Texture2D yellow_glow;

	public Texture2D red_exp;

	public Texture2D blue_exp;

	public Texture2D task_progress;

	public Texture2D wtask_complited;

	public Texture2D wtask_star;

	public Texture2D achiv_complited;

	public Texture2D achiv_whitecr;

	public Texture2D level_complited;

	public Texture2D killed_bar;

	public Texture2D killer_bar;

	public Texture2D[] killMethods;

	public Texture2D battleScreenContract;

	public AnimationCurve red_banner_POSY;

	public AnimationCurve red_banner_Alpha;

	public AnimationCurve red_glow_Alpha;

	public AnimationCurve red_glow_Scale;

	public AnimationCurve killstreaks_Alpha;

	public AnimationCurve killstreaks_Scale;

	public AnimationCurve yellow_glow_Alpha;

	public AnimationCurve yellow_glow_Scale;

	public AnimationCurve star_rotation;

	public AnimationCurve armstrBig_Alpha;

	public AnimationCurve armstrSmall_Alpha;

	public AnimationCurve expText_Alpha;

	public AnimationCurve exp_Alpha;

	public AnimationCurve exp_Scale;

	public AnimationCurve achiv_Alpha;

	public AnimationCurve achiv_glow_Alpha;

	public AnimationCurve buff_Alpha;

	public AnimationCurve contractWin_Alpha;

	public AudioClip exp_clip;

	public AudioClip achiv_clip;

	public AudioClip wtask_clip;

	public AudioClip levelup_clip;

	public AudioClip contract_progress;

	public AudioClip contract_complete;

	public AudioClip weaponLevelUp;

	public KillStreak[] streaks;

	public ArmstrData[] armstreaks;

	public Texture2D placement_bigicon;

	public Texture2D difuse_bigicon;

	public Texture2D[] placement_progressbar;

	public Texture2D expBack;

	public Texture2D expFore;

	public Texture2D fireBuffTexture;

	public Texture2D immortalBuffTexture;

	public Texture2D health_boostBuffTexture;

	public Texture2D placementBuffTexture;

	public Texture2D is_nightBuffTexture;

	public Texture2D VIPBuffTexture;

	public Texture2D defenderBuffTexture;

	public Texture2D bearBaseTexture;

	public Texture2D usecBaseTexture;

	public Texture2D brokenLegTexture;

	public Texture2D brokenHandTexture;

	public Texture2D bleedTexture;

	public Texture2D brunoBuffTexture;

	public Texture2D[] capturebar_blue;

	public Texture2D[] capturebar_red;

	public Texture2D usedslot;

	public Texture2D freeslot;

	public Texture2D neutralpoint;

	public Texture2D enemycaptured;

	public Texture2D youcaptured;

	public Texture2D hardcoreMark;

	public Texture2D mastering;

	public Texture2D weaponLevel;

	public Texture2D ModBorder;

	public Texture2D IconMuzzle;

	public Texture2D IconOptic;

	public Texture2D IconTactical;

	public Texture2D IconAmmo;

	private Dictionary<ModType, Texture2D> _icons;

	private HelpersGUI helpersGUI;

	private CarrierGUI carrierGUI;

	public bool bMortar;

	public bool bSonar;

	private int TC_indexShowPoint = -1;

	private int TC_AllyInPoint;

	private int TC_EnemyInPoint;

	private float TC_showingProgress;

	private TacticalPointState TC_showingState = TacticalPointState.neutral;

	private ClientTacticalConquestGame TCgame;

	public Keyframe[] red_banner_POSYKeys;

	public Keyframe[] red_banner_AlphaKeys;

	public Keyframe[] red_glow_AlphaKeys;

	public Keyframe[] red_glow_ScaleKeys;

	public Keyframe[] killstreaks_AlphaKeys;

	public Keyframe[] killstreaks_ScaleKeys;

	public Keyframe[] yellow_glow_AlphaKeys;

	public Keyframe[] yellow_glow_ScaleKeys;

	public Keyframe[] star_rotationKeys;

	public Keyframe[] armstrBig_AlphaKeys;

	public Keyframe[] armstrSmall_AlphaKeys;

	public Keyframe[] expText_AlphaKeys;

	public Keyframe[] exp_AlphaKeys;

	public Keyframe[] exp_ScaleKeys;

	public Keyframe[] achiv_AlphaKeys;

	public Keyframe[] achiv_glow_AlphaKeys;

	public Keyframe[] buff_AlphaKeys;

	public Keyframe[] contractsAlphaKeys;

	public Keyframe[] contractsWinAlphsKeys;

	private float scale;

	private bool bHintShow = true;

	private bool bVipHintWhow = true;

	private Alpha alphaHintShow = new Alpha();

	private Vector2 redPos = Vector2.zero;

	private Alpha sprint = new Alpha();

	private GraphicValue expGNAME = new GraphicValue();

	private int[] currentExp = new int[2];

	private List<int[]> ongoingExp = new List<int[]>();

	private GraphicValue achivGNAME = new GraphicValue();

	private AchivData currentAchiv;

	private List<AchivData> ongoingAchiv = new List<AchivData>();

	private GraphicValue killGNAME = new GraphicValue();

	private KillGUIState currentKill;

	private List<KillGUIState> ongoingKill = new List<KillGUIState>();

	private bool onceShowContract = true;

	private GraphicValue contractGNAME_easy = new GraphicValue();

	private ContractGUIState currentContract_easy;

	private List<ContractGUIState> ongoingContract_easy = new List<ContractGUIState>();

	private GraphicValue contractGNAME_normal = new GraphicValue();

	private ContractGUIState currentContract_normal;

	private List<ContractGUIState> ongoingContract_normal = new List<ContractGUIState>();

	private GraphicValue contractGNAME_hard = new GraphicValue();

	private ContractGUIState currentContract_hard;

	private List<ContractGUIState> ongoingContract_hard = new List<ContractGUIState>();

	private float delta;

	private Alpha fireBuff = new Alpha();

	private Alpha immortalBuff = new Alpha();

	private Alpha health_boostBuff = new Alpha();

	private Alpha is_nightBuff = new Alpha();

	private Alpha VIPBuff = new Alpha();

	private Alpha brunoBuff = new Alpha();

	private Alpha defenderBuff = new Alpha();

	private Alpha bearBaseBuff = new Alpha();

	private Alpha usecBaseBuff = new Alpha();

	private Alpha brokenLegBuff = new Alpha();

	private Alpha brokenHandBuff = new Alpha();

	private Alpha bleedBuff = new Alpha();

	private Alpha beaconUserAlpha = new Alpha();

	private Alpha placementProgress = new Alpha();

	private Alpha captureProgress = new Alpha();

	private Rect TextRect = new Rect(0f, 0f, 0f, 0f);

	private Color tmpColor;

	private Alpha KrutilkaAlpha = new Alpha();

	private Alpha masteringAlpha = new Alpha();

	private int easyContractProgress;

	private int normalContractProgress;

	private int hardContractProgress;

	private float yPos = CW.Port.Display.height - 125;

	private bool drawMastering;

	public static bool drawWeaponLevelUp;

	public static BannerGUI I;

	private List<BannerQueue> bannerQueue = new List<BannerQueue>();

	public static int KillerWeaponKillsCount;

	public static EntityNetPlayer KillerEntity;

	public UiStyle RestictedTextStyle = new UiStyle();

	private UiContent NotEnoughWarriorExp = new UiContent();

	private UiContent NotEnoughWarriorTasks = new UiContent();

	private Alpha notEnoughWarriorAlpha = new Alpha();

	private float notEnoughWarriorShowTime;

	private bool notEnoughWarrior;

	public static byte killCounter;

	private UserInfo Info => Main.UserInfo;

	public override int Width => CW.Port.Display.width;

	public override int Height => CW.Port.Display.height;

	[Obfuscation(Exclude = true)]
	private void Armstreak(object obj)
	{
		ArmstreakEnum armstreakEnum = (ArmstreakEnum)(int)obj;
		ArmstrData armstrData = armstreaks[(int)armstreakEnum];
		if (Peer.HardcoreMode)
		{
			if ((armstreakEnum == ArmstreakEnum.mortar || armstreakEnum == ArmstreakEnum.sonar) && ((!bMortar && armstreakEnum == ArmstreakEnum.mortar) || (!bSonar && armstreakEnum == ArmstreakEnum.sonar)))
			{
				armstrData.window.Show(0.5f, 0f);
				if (armstreakEnum == ArmstreakEnum.mortar)
				{
					bMortar = true;
				}
				if (armstreakEnum == ArmstreakEnum.sonar)
				{
					bSonar = true;
				}
			}
		}
		else if ((armstreakEnum == ArmstreakEnum.mortar || armstreakEnum == ArmstreakEnum.sonar) && ((!bMortar && armstreakEnum == ArmstreakEnum.mortar) || (!bSonar && armstreakEnum == ArmstreakEnum.sonar)))
		{
			armstrData.window.Show(0.5f, 0f);
			BannerMortar bannerMortar = new BannerMortar();
			if (armstreakEnum == ArmstreakEnum.mortar)
			{
				bannerMortar.button = Main.UserInfo.settings.binds.mortar.ToString().Replace("Alpha", string.Empty);
			}
			if (armstreakEnum == ArmstreakEnum.sonar)
			{
				bannerMortar.button = Main.UserInfo.settings.binds.support.ToString().Replace("Alpha", string.Empty);
			}
			bannerMortar.buttonWidth = 0f;
			bannerMortar.currentArmstr = armstrData;
			bannerQueue.Add(bannerMortar);
			if (armstreakEnum == ArmstreakEnum.mortar)
			{
				bMortar = true;
			}
			if (armstreakEnum == ArmstreakEnum.sonar)
			{
				bSonar = true;
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void ArmstreakUsed(object obj)
	{
		ArmstreakEnum armstreakEnum = (ArmstreakEnum)(int)obj;
		ArmstrData armstrData = armstreaks[(int)armstreakEnum];
		armstrData.window.Hide(0.5f, 0f);
		if (armstreakEnum == ArmstreakEnum.mortar)
		{
			bMortar = false;
		}
		if (armstreakEnum == ArmstreakEnum.sonar)
		{
			bSonar = false;
		}
	}

	[Obfuscation(Exclude = true)]
	private void Wtask(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			object[] array = (object[])obj;
			string text = (string)array[0];
			int num = (int)array[1];
			int num2 = (int)array[2];
			AchivData achivData = new AchivData();
			achivData.type = AchivDataType.wtask;
			achivData.text = text;
			achivData.left = num.ToString();
			achivData.right = "/" + num2;
			ongoingAchiv.Add(achivData);
		}
	}

	[Obfuscation(Exclude = true)]
	private void WtaskGained(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			string tempName = (string)obj;
			BannerWtask bannerWtask = new BannerWtask();
			bannerWtask.current.type = BannerInfoType.wtask;
			bannerWtask.current.wtask = new WtaskStreak();
			bannerWtask.current.wtask.tempName = tempName;
			bannerQueue.Add(bannerWtask);
		}
	}

	[Obfuscation(Exclude = true)]
	private void WtaskFailed(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			object[] array = (object[])obj;
			int num = (int)array[1];
			int num2 = (int)array[2];
			AchivData achivData = new AchivData();
			achivData.type = AchivDataType.wtask;
			achivData.text = Language.WTaskNotCount;
			achivData.left = num.ToString();
			achivData.right = "/" + num2;
			ongoingAchiv.Add(achivData);
		}
	}

	[Obfuscation(Exclude = true)]
	private void Achievement(object obj)
	{
		if (Peer.HardcoreMode)
		{
			return;
		}
		int num = (int)obj;
		bool flag = true;
		if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
		{
			for (int i = 0; i < ongoingAchiv.Count; i++)
			{
				if (ongoingAchiv[i].difficult == Main.UserInfo.achievementsInfos[num].difficult && ongoingAchiv[i].weapNature == Main.UserInfo.achievementsInfos[num].weaponNature)
				{
					flag = false;
				}
			}
		}
		if (flag)
		{
			AchivData achivData = new AchivData();
			achivData.type = AchivDataType.achievement;
			achivData.text = Main.UserInfo.achievementsInfos[num].name;
			achivData.left = Main.UserInfo.achievementsInfos[num].current.ToString();
			achivData.right = "/" + Main.UserInfo.achievementsInfos[num].count;
			achivData.difficult = Main.UserInfo.achievementsInfos[num].difficult;
			achivData.weapNature = Main.UserInfo.achievementsInfos[num].weaponNature;
			ongoingAchiv.Add(achivData);
		}
	}

	[Obfuscation(Exclude = true)]
	private void AchievementFailed(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			AchivData achivData = new AchivData();
			achivData.type = AchivDataType.achievement;
			achivData.text = Language.AchievementWillNotCount;
			achivData.left = string.Empty;
			achivData.right = "0";
			ongoingAchiv.Add(achivData);
		}
	}

	[Obfuscation(Exclude = true)]
	private void AchievementGained(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			int index = (int)obj;
			BannerAchievement bannerAchievement = new BannerAchievement();
			bannerAchievement.current.type = BannerInfoType.achievement;
			bannerAchievement.current.achievement = new AchievementBannerInfo
			{
				index = index
			};
			BannerAchievement item = bannerAchievement;
			bannerQueue.Add(item);
		}
	}

	[Obfuscation(Exclude = true)]
	private void Card(object obj)
	{
		if (Peer.HardcoreMode)
		{
			return;
		}
		int num = (int)obj;
		int count = Main.UserInfo.achievementsInfos[num].count;
		if (count > 100)
		{
			if (count % 20 != 0)
			{
				return;
			}
		}
		else if (count > 15 && count % 20 != 0)
		{
			return;
		}
		AchivData achivData = new AchivData();
		achivData.type = AchivDataType.cards;
		ongoingAchiv.Add(achivData);
	}

	[Obfuscation(Exclude = true)]
	private void CardGained(object obj)
	{
		BannerInfo bannerInfo = new BannerInfo();
		bannerInfo.type = BannerInfoType.cards;
	}

	[Obfuscation(Exclude = true)]
	private void LevelUp(object[] args)
	{
		if (!Peer.HardcoreMode)
		{
			int level = (int)Crypt.ResolveVariable(args, 0, 0);
			int sp = (int)Crypt.ResolveVariable(args, 0, 1);
			BannerLevelUP bannerLevelUP = new BannerLevelUP();
			bannerLevelUP.current.level = level;
			bannerLevelUP.current.sp = sp;
			bannerLevelUP.current.type = BannerInfoType.levelup;
			bannerQueue.Add(bannerLevelUP);
		}
	}

	[Obfuscation(Exclude = true)]
	private void GainMp(object[] args)
	{
		drawWeaponLevelUp = true;
	}

	[Obfuscation(Exclude = true)]
	private void KillStreak(object obj)
	{
		if (Peer.HardcoreMode)
		{
			return;
		}
		KillStreakEnum killStreakEnum = (KillStreakEnum)(int)obj;
		for (int i = 0; i < streaks.Length; i++)
		{
			if ((streaks[i].type & killStreakEnum) != 0)
			{
				BannerKillStreak bannerKillStreak = new BannerKillStreak();
				bannerKillStreak.current.streak = streaks[i];
				bannerKillStreak.current.type = BannerInfoType.killstreak;
				bannerQueue.Add(bannerKillStreak);
			}
		}
	}

	[Obfuscation(Exclude = true)]
	private void Exp(object obj)
	{
		object[] array = (object[])obj;
		int num = (int)array[0];
		int num2 = (int)array[1];
		ongoingExp.Add(new int[2] { num, num2 });
	}

	[Obfuscation(Exclude = true)]
	private void DeadBanner(object obj)
	{
		if (!Peer.HardcoreMode)
		{
			object[] array = (object[])obj;
			Weapons killMethod = (Weapons)(int)array[0];
			string playerName = (string)array[1];
			string playerNameColor = (string)array[2];
			int playerRank = (int)array[3];
			bool flag = (bool)array[5];
			KillGUIState killGUIState = new KillGUIState();
			killGUIState.playerName = playerName;
			killGUIState.playerNameColor = playerNameColor;
			killGUIState.playerRank = playerRank;
			killGUIState.killMethod = killMethod;
			killGUIState.wtask = flag;
			killGUIState.clanTag = (string)array[4];
			if (killGUIState.killMethod == Weapons.knife)
			{
				killGUIState.killMethodName = Language.BannerGUIKnife;
			}
			else if (killGUIState.killMethod == Weapons.grenade)
			{
				killGUIState.killMethodName = Language.BannerGUIGrenade;
			}
			else if (killGUIState.killMethod == Weapons.mortar)
			{
				killGUIState.killMethodName = Language.BannerGUIMortarStrike;
			}
			else if (flag)
			{
				killGUIState.killMethodName = Main.UserInfo.weaponsStates[(int)killGUIState.killMethod].CurrentWeapon.ModInterfaceName;
			}
			else
			{
				killGUIState.killMethodName = Main.UserInfo.weaponsStates[(int)killGUIState.killMethod].CurrentWeapon.InterfaceName;
			}
			killGUIState.kill = true;
			ongoingKill.Add(killGUIState);
		}
		killCounter = 0;
	}

	[Obfuscation(Exclude = true)]
	private void KillBanner(object obj)
	{
		notEnoughWarrior = false;
		if (!Peer.HardcoreMode)
		{
			object[] array = (object[])obj;
			string playerName = (string)array[0];
			string playerNameColor = (string)array[1];
			int playerRank = (int)array[2];
			KillGUIState killGUIState = new KillGUIState();
			killCounter++;
			killGUIState.playerName = playerName;
			killGUIState.playerNameColor = playerNameColor;
			killGUIState.playerRank = playerRank;
			if (array.Length > 3)
			{
				killGUIState.clanTag = (string)array[3];
			}
			killGUIState.kill = false;
			ongoingKill.Add(killGUIState);
		}
	}

	[Obfuscation(Exclude = true)]
	private void ClearKillBanner(object obj)
	{
		ongoingKill.Clear();
		killGNAME = new GraphicValue();
		currentKill = null;
	}

	[Obfuscation(Exclude = true)]
	private void ContractGained(object obj)
	{
		if (Peer.HardcoreMode || obj == null)
		{
			return;
		}
		object[] array = (object[])obj;
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		ContractTaskType contractTaskType = (ContractTaskType)(int)array[0];
		switch (contractTaskType)
		{
		case ContractTaskType.EasyTask:
		{
			ContractGUIState contractGUIState = null;
			num = Main.UserInfo.contractsInfo.CurrentEasyIndex;
			num2 = (int)array[1];
			num3 = Main.UserInfo.contractsInfo.CurrentEasy.task_counter;
			contractGUIState = new ContractGUIState(num, num2, num3, contractTaskType, Main.UserInfo.contractsInfo.CurrentEasy);
			ContractSoundAndAlpha(num3, num2);
			if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
			{
				if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress && IsSimpleShowContract(contractGUIState, num2, ref easyContractProgress))
				{
					ongoingContract_easy.Add(contractGUIState);
				}
				else
				{
					currentContract_easy = contractGUIState;
				}
			}
			else
			{
				ongoingContract_easy.Add(contractGUIState);
			}
			return;
		}
		case ContractTaskType.NormalTask:
		{
			ContractGUIState contractGUIState2 = null;
			num = Main.UserInfo.contractsInfo.CurrentNormalIndex;
			num2 = (int)array[1];
			num3 = Main.UserInfo.contractsInfo.CurrentNormal.task_counter;
			contractGUIState2 = new ContractGUIState(num, num2, num3, contractTaskType, Main.UserInfo.contractsInfo.CurrentNormal);
			ContractSoundAndAlpha(num3, num2);
			if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
			{
				if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress && IsSimpleShowContract(contractGUIState2, num2, ref normalContractProgress))
				{
					ongoingContract_normal.Add(contractGUIState2);
				}
				else
				{
					currentContract_normal = contractGUIState2;
				}
			}
			else
			{
				ongoingContract_normal.Add(contractGUIState2);
			}
			return;
		}
		}
		ContractGUIState contractGUIState3 = null;
		num = Main.UserInfo.contractsInfo.CurrentHardIndex;
		num2 = (int)array[1];
		num3 = Main.UserInfo.contractsInfo.CurrentHard.task_counter;
		contractGUIState3 = new ContractGUIState(num, num2, num3, contractTaskType, Main.UserInfo.contractsInfo.CurrentHard);
		ContractSoundAndAlpha(num3, num2);
		if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
		{
			if (Main.UserInfo.settings.graphics.ShowingSimpleContractProgress && IsSimpleShowContract(contractGUIState3, num2, ref hardContractProgress))
			{
				ongoingContract_hard.Add(contractGUIState3);
			}
			else
			{
				currentContract_hard = contractGUIState3;
			}
		}
		else
		{
			ongoingContract_hard.Add(contractGUIState3);
		}
	}

	private void ContractSoundAndAlpha(int maxCount, int current)
	{
		if (maxCount > 0)
		{
			if (current >= maxCount)
			{
				Audio.Play(contract_complete);
			}
			else
			{
				Audio.Play(contract_progress);
			}
		}
	}

	private bool IsSimpleShowContract(ContractGUIState contract, int current, ref int progress)
	{
		bool result = false;
		if (progress < 1)
		{
			if (contract.MaxProgress > 10)
			{
				progress = current / (contract.MaxProgress / 10) * contract.MaxProgress / 10;
			}
			else
			{
				progress = 1;
			}
		}
		if (progress <= contract.currentProgress && Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
		{
			if (contract.MaxProgress > 10)
			{
				progress += contract.MaxProgress / 10;
			}
			else
			{
				progress++;
			}
			if (progress > contract.MaxProgress)
			{
				progress = contract.MaxProgress;
			}
			result = true;
		}
		else if (!Main.UserInfo.settings.graphics.ShowingSimpleContractProgress)
		{
			result = true;
		}
		return result;
	}

	[Obfuscation(Exclude = true)]
	private void ContractShowAtStart(object obj)
	{
		if (Peer.HardcoreMode || obj == null)
		{
			return;
		}
		object[] array = (object[])obj;
		int num = 0;
		int current = 0;
		int num2 = 0;
		ContractTaskType contractTaskType = (ContractTaskType)(int)array[0];
		switch (contractTaskType)
		{
		case ContractTaskType.EasyTask:
			num = Main.UserInfo.contractsInfo.CurrentEasyIndex;
			if (array.Length > 1)
			{
				current = (((int)array[1] != 0) ? ((int)array[1]) : Main.UserInfo.contractsInfo.CurrentEasyCount);
			}
			num2 = Main.UserInfo.contractsInfo.CurrentEasy.task_counter;
			currentContract_easy = new ContractGUIState(num, current, num2, contractTaskType, Main.UserInfo.contractsInfo.CurrentEasy);
			ongoingContract_easy.Add(currentContract_easy);
			break;
		case ContractTaskType.NormalTask:
			num = Main.UserInfo.contractsInfo.CurrentNormalIndex;
			current = Main.UserInfo.contractsInfo.CurrentNormalCount;
			num2 = Main.UserInfo.contractsInfo.CurrentNormal.task_counter;
			currentContract_normal = new ContractGUIState(num, current, num2, contractTaskType, Main.UserInfo.contractsInfo.CurrentNormal);
			ongoingContract_normal.Add(currentContract_normal);
			break;
		default:
			num = Main.UserInfo.contractsInfo.CurrentHardIndex;
			current = Main.UserInfo.contractsInfo.CurrentHardCount;
			num2 = Main.UserInfo.contractsInfo.CurrentHard.task_counter;
			currentContract_hard = new ContractGUIState(num, current, num2, contractTaskType, Main.UserInfo.contractsInfo.CurrentHard);
			ongoingContract_hard.Add(currentContract_hard);
			break;
		}
	}

	[Obfuscation(Exclude = true)]
	private void ShowPlacementProgress(object obj)
	{
		placementProgress.Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HidePlacementProgress(object obj)
	{
		placementProgress.Hide(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void ShowBeaconUser(object obj)
	{
		beaconUserAlpha.Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void HideBeaconUser(object obj)
	{
		beaconUserAlpha.Hide(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void SprintShow(object obj)
	{
		sprint.Show(0.5f, 0f);
	}

	[Obfuscation(Exclude = true)]
	private void SprintHide(object obj)
	{
		sprint.Hide(0.5f, 0f);
	}

	private void TacticalConquestGUI(TacticalPointState state, float progress, int pointIndex, int AllyInPoint, int enemyInPoint, string name)
	{
		if (pointIndex < 0 || Main.UserInfo.settings.graphics.HideInterface)
		{
			return;
		}
		TacticalPoint tacticalPoint = tacticalPoints[pointIndex];
		if (Peer.ClientGame.LocalPlayer.IsBear && state == TacticalPointState.usec_captured && tacticalPoint.InAction)
		{
			ui.ProgressDualTexturedTCMode(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 50), 200f, progress, placement_progressbar[0], capturebar_red[1], rightBar: false);
		}
		else if (Peer.ClientGame.LocalPlayer.IsBear && tacticalPoint.InAction)
		{
			ui.ProgressDualTexturedTCMode(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 50), 200f, progress, placement_progressbar[0], capturebar_blue[1]);
		}
		else if (!Peer.ClientGame.LocalPlayer.IsBear && state == TacticalPointState.bear_captured && tacticalPoint.InAction)
		{
			ui.ProgressDualTexturedTCMode(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 50), 200f, progress, placement_progressbar[0], capturebar_red[1], rightBar: false);
		}
		else if (!Peer.ClientGame.LocalPlayer.IsBear && tacticalPoint.InAction)
		{
			ui.ProgressDualTexturedTCMode(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 50), 200f, progress, placement_progressbar[0], capturebar_blue[1]);
		}
		if (tacticalPoint.InAction)
		{
			AllyInPoint = tacticalPoint.playersNeeded;
		}
		DrawSlot(tacticalPoint, AllyInPoint, state);
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == -1 && progress == 1f)
		{
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 30), enemycaptured, Vector2.one);
		}
		if (state == TacticalPointState.neutral)
		{
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 30), neutralpoint, Vector2.one);
		}
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == 1)
		{
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 30), youcaptured, Vector2.one);
		}
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == -1 && progress < 1f)
		{
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 30), enemycaptured, Vector2.one);
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 30), neutralpoint, Vector2.one);
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2 + 100, CW.Port.Display.height - 30), youcaptured, Vector2.one);
		}
		TextRect.Set(CW.Port.Display.width / 2 - 180, CW.Port.Display.height - 80, 360f, 50f);
		if (!tacticalPoint.InAction && (BaseClientGame.BearCount < 3 || BaseClientGame.UsecCount < 3))
		{
			if (BaseClientGame.BearCount == BaseClientGame.UsecCount)
			{
				ui.TextLabel(TextRect, (!Peer.ClientGame.LocalPlayer.IsBear) ? Language.NeedMoreUsec : Language.NeedMoreBear, 16, "#FF0000", TextAnchor.UpperCenter);
			}
			else if (BaseClientGame.BearCount < BaseClientGame.UsecCount)
			{
				ui.TextLabel(TextRect, Language.NeedMoreBear, 16, "#FF0000", TextAnchor.UpperCenter);
			}
			else
			{
				ui.TextLabel(TextRect, Language.NeedMoreUsec, 16, "#FF0000", TextAnchor.UpperCenter);
			}
			return;
		}
		if (AllyInPoint != 0 && enemyInPoint != 0)
		{
			ui.TextLabel(TextRect, Language.PointPurification, 16, "#ffffff", TextAnchor.UpperCenter);
			return;
		}
		if (tacticalPoint.InAction && !tacticalPoint.InEnemyPoint(Peer.ClientGame.LocalPlayer))
		{
			ui.TextLabel(TextRect, Language.CapturingPoint + " " + name, 16, "#ffffff", TextAnchor.UpperCenter);
		}
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == -1 && progress != 1f)
		{
			ui.TextLabel(TextRect, Language.NeutralizePoint + " " + name, 16, "#ffffff", TextAnchor.UpperCenter);
		}
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == 1 && progress == 1f)
		{
			ui.TextLabel(TextRect, Language.Point + " " + name + " " + Language.FriendCaptured, 16, "#ffffff", TextAnchor.UpperCenter);
		}
		if (tacticalPoint.isEnemy(Peer.ClientGame.LocalPlayer) == -1 && progress == 1f)
		{
			ui.TextLabel(TextRect, Language.Point + " " + name + " " + Language.EnemyCaptured, 16, "#ffffff", TextAnchor.UpperCenter);
		}
		if (state == TacticalPointState.neutral && !tacticalPoint.InAction)
		{
			ui.TextLabel(TextRect, Language.NeedMoreWarrior, 16, "#ffffff", TextAnchor.UpperCenter);
		}
	}

	private void DrawSlot(TacticalPoint point, int slotUsed, TacticalPointState state)
	{
		if (point.isEnemy(Peer.ClientGame.LocalPlayer) != 1)
		{
			for (int i = 0; i < point.playersNeeded; i++)
			{
				ui.PictureCentered(new Vector2((float)(CW.Port.Display.width / 2 + (usedslot.width - 16) / 2) - (float)((usedslot.width - 16) * point.playersNeeded) / 2f + (float)((usedslot.width - 16) * i), CW.Port.Display.height - 110), (i >= slotUsed) ? freeslot : usedslot, Vector2.one);
			}
		}
	}

	private void Splash(Vector2 pos, Texture2D tex)
	{
		ui.color = Colors.alpha(ui.color, ui.color.a);
		ui.PictureCentered(pos, tex, Vector2.one * CW.Port.GameTime.fixedTime * 2.5f);
	}

	private void DrawBuff(Buffs buffs, Buffs buff, Alpha alpha, Texture2D texture, bool blink = true)
	{
		if (Main.UserInfo.settings.graphics.HideInterface)
		{
			return;
		}
		if (alpha.Visible)
		{
			if (blink)
			{
				ui.color = new Color(1f, 1f, 1f, alpha.visibility * buff_Alpha.Evaluate((CW.Port.GameTime.realtimeSinceStartup)));
			}
			else
			{
				ui.color = new Color(1f, 1f, 1f, 1f);
			}
			ui.Picture(new Vector2(delta, CW.Port.Display.height - 160), texture, Vector2.one);
			if (Peer.Info.TestVip && (buff == Buffs.defender || buff == Buffs.VIP))
			{
				foreach (EntityNetPlayer allPlayer in Peer.ClientGame.AllPlayers)
				{
					if (allPlayer.IsVip && allPlayer.IsTeam(Peer.ClientGame.LocalPlayer))
					{
						ui.TextLabel(new Rect(delta, CW.Port.Display.height - 170, texture.width, 20f), "x" + allPlayer.LifeTimeExpCoef.ToString("F1"), 16, "#FFFFFF", TextAnchor.MiddleCenter);
					}
				}
			}
		}
		if (BIT.AND((int)buffs, (int)buff))
		{
			alpha.Show(0.5f, 0f);
			delta += texture.width - 20;
		}
		else
		{
			alpha.Hide(0.5f, 0f);
		}
	}

	private void HintGameMode()
	{
		int num = CW.Port.Display.height / 4;
		if (bVipHintWhow && Peer.ClientGame.LocalPlayer.IsVip)
		{
			bHintShow = true;
			bVipHintWhow = false;
		}
		else if (!bHintShow && !Peer.ClientGame.LocalPlayer.IsVip)
		{
			bVipHintWhow = true;
		}
		if (bHintShow)
		{
			alphaHintShow.Show(7f, 0f);
			bHintShow = false;
		}
		if (!(alphaHintShow.visibility > 0f) && !alphaHintShow.MaxVisible)
		{
			return;
		}
		ui.color = Colors.alpha(ui.color, alphaHintShow.visibility);
		if (Peer.HardcoreMode)
		{
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2 - 108, CW.Port.Display.height / 2 + (num - 10)), hardcoreMark, Vector2.one);
			CenterdTextPosBacgr(CW.Port.Display.width, num - 23, "HARDCORE", 18, "#ffffff_Micra");
		}
		if (Main.IsDeathMatch)
		{
			CenterdTextPosBacgr(CW.Port.Display.width, num, Language.DMHeader, 22, "#ffffff_Micra");
			CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.DMDescription, 16, "#62aeea");
		}
		else if (Peer.ClientGame.LocalPlayer.IsVip)
		{
			CenterdTextPosBacgr(CW.Port.Display.width, num, Language.VIPHeader, 22, "#ffffff_Micra");
			CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.VIPDescription, 16, "#62aeea");
		}
		else if (Main.IsTargetDesignation)
		{
			if (Peer.ClientGame.LocalPlayer.IsBear)
			{
				CenterdTextPosBacgr(CW.Port.Display.width, num, Language.TDSHeader, 22, "#ffffff_Micra");
				CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.TDSDescriptionB, 16, "#62aeea");
			}
			else
			{
				CenterdTextPosBacgr(CW.Port.Display.width, num, Language.TDSHeader, 22, "#ffffff_Micra");
				CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.TDSDescriptionU, 16, "#62aeea");
			}
		}
		else if (Main.IsTeamElimination)
		{
			CenterdTextPosBacgr(CW.Port.Display.width, num, Language.TEHeader, 22, "#ffffff_Micra");
			CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.TEDescription, 16, "#62aeea");
		}
		else if (Main.IsTacticalConquest)
		{
			CenterdTextPosBacgr(CW.Port.Display.width, num, Language.TCHeader, 22, "#ffffff_Micra");
			CenterdTextPosBacgr(CW.Port.Display.width, num + 28, Language.TCDescription, 16, "#62aeea");
		}
		ui.color = Colors.alpha(Color.white, visibility);
		if (alphaHintShow.MaxVisible)
		{
			alphaHintShow.Hide(1f, 0f);
		}
	}

	private void CenterdTextPosBacgr(float width, float height, string str, int fontsize, string colortext)
	{
		Font font = gui.fontDNC57;
		float num = 0f;
		float num2 = 0f;
		if (colortext.Length >= 8)
		{
			if (colortext[8] == 'T')
			{
				font = gui.fontTahoma;
			}
			if (colortext[8] == 'M')
			{
				font = gui.fontMicra;
			}
		}
		num = ui.CalcWidth(str, font, fontsize);
		num2 = ui.CalcHeight(str, num, font, fontsize);
		ui.TextFieldBacgr(new Rect(Godot.Mathf.Abs((width - num) / 2f), (float)(CW.Port.Display.height / 2) + height, num, num2), str, fontsize, colortext, TextAnchor.UpperCenter, (!alphaHintShow.Showing) ? alphaHintShow.visibility : (alphaHintShow.visibility * 4f));
	}

	private void CenterdTextPosBacgrMicra(float width, float height, string str, int fontsize, string colortext)
	{
		Font font = gui.fontMicra;
		float num = 0f;
		float num2 = 0f;
		if (colortext.Length >= 8)
		{
			if (colortext[8] == 'T')
			{
				font = gui.fontTahoma;
			}
			if (colortext[8] == 'M')
			{
				font = gui.fontMicra;
			}
		}
		num = ui.CalcWidth(str, font, fontsize);
		num2 = ui.CalcHeight(str, num, font, fontsize);
		ui.TextFieldBacgr(new Rect(Godot.Mathf.Abs((width - num) / 2f), height, num, num2), str, fontsize, colortext, TextAnchor.UpperCenter, 1f);
	}

	private void WeaponLevelUpBanner()
	{
		drawMastering = true;
		masteringAlpha.Show(0.25f, 0f);
		Audio.Play(weaponLevelUp);
		yPos = CW.Port.Display.height - 125;
	}

	public static void DrawWeaponLevelUpBanner()
	{
		if (I != null)
		{
			I.WeaponLevelUpBanner();
		}
	}

	public void SpectateForBanner(EntityNetPlayer watched, Alpha watchedAlpha)
	{
		ui.color = new Color(1f, 1f, 1f, achiv_Alpha.Evaluate(watchedAlpha.visibility));
		redPos = new Vector2(0f, (float)(killer_bar.height - 10) - red_banner_POSY.Evaluate(watchedAlpha.visibility) * (float)killer_bar.height);
		ui.BeginGroup(new Rect(0f, redPos.y, CW.Port.Display.width, CW.Port.Display.height));
		ui.TextLabel(new Rect(295f + (float)(CW.Port.Display.width - killed_bar.width) * 0.5f, -5 + CW.Port.Display.height - killed_bar.height, 200f, 25f), Language.SpecViewaAt, 20, "#ffffff", TextAnchor.MiddleLeft);
		Rect rect = new Rect((float)(CW.Port.Display.width - killed_bar.width) * 0.5f, CW.Port.Display.height - killed_bar.height, killed_bar.width, killed_bar.height);
		ui.BeginGroup(rect);
		ui.Picture(new Vector2(0f, 0f), killed_bar);
		ui.Picture(new Vector2(23f, 22f), helpersGUI.weaponFrame);
		if (watched != null && watched.Ammo != null)
		{
			if (watched.IsAlive || watched.Ammo.weaponEquiped)
			{
				if (watched.Ammo.CurrentWeapon != null)
				{
					if (watched.Ammo.CurrentWeapon.type < Weapons.lastWeapon)
					{
						if (watched.Ammo.CurrentWeapon.state.isMod)
						{
							ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - gui.weapon_wtask[(int)watched.Ammo.CurrentWeapon.type].width) / 2, 22f), gui.weapon_wtask[(int)watched.Ammo.CurrentWeapon.type]);
						}
						else
						{
							ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - gui.weapon_unlocked[(int)watched.Ammo.CurrentWeapon.type].width) / 2, 22f), gui.weapon_unlocked[(int)watched.Ammo.CurrentWeapon.type]);
						}
					}
					else
					{
						ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - killMethods[(int)watched.Ammo.CurrentWeapon.type].width) / 2, 22f), killMethods[(int)watched.Ammo.CurrentWeapon.type]);
					}
					ui.TextLabel(new Rect(29f, 64f, 200f, 19f), watched.Ammo.CurrentWeapon.guiInterfaceName, 14, "#ffffff", TextAnchor.MiddleLeft);
				}
			}
			else
			{
				ui.TextLabel(new Rect(29f, 64f, 200f, 19f), Language.No, 14, "#ffffff", TextAnchor.MiddleLeft);
			}
			float num = ui.CalcWidth(watched.playerInfo.clanTag, gui.fontDNC57, 22);
			ui.Picture(new Vector2(270f, 34f), gui.rank_icon[watched.playerInfo.level]);
			ui.TextField(new Rect(300f, 42f, 200f, 25f), watched.playerInfo.clanTag, 22, "#d40000", TextAnchor.MiddleLeft);
			ui.TextField(new Rect((!(watched.playerInfo.clanTag == string.Empty)) ? (300f + num) : 300f, 42f, 200f, 25f), watched.playerInfo.Nick, 22, watched.playerInfo.NickColor, TextAnchor.MiddleLeft);
			if (watched.Ammo.CurrentWeapon != null && watched.Ammo.CurrentWeapon.IsModable)
			{
				// perf (HOTSPOTS H19): the parsed mod list is cached per mods string (it was split, parsed and put in a new
				// dictionary every frame); same entries in the same order
				Dictionary<ModType, int> dictionary = ParseMods((!watched.Ammo.CurrentWeapon.IsPrimary) ? watched.Ammo.state.secondaryState.Mods : watched.Ammo.state.primaryState.Mods);
				int num2 = 0;
				foreach (KeyValuePair<ModType, int> item in dictionary)
				{
					MasteringMod modById2 = ModsStorage.Instance().GetModById(item.Value);
					Texture2D texture2D = _icons[modById2.Type];
					int num3 = 490 + num2 * ModBorder.width;
					int num4 = 24;
					if (modById2.BigIcon != null)
					{
						ui.DrawTexture(new Rect(num3, num4, ModBorder.width, ModBorder.height), ModBorder);
						ui.DrawTexture(new Rect((float)num3 + (float)(ModBorder.width - modById2.BigIcon.width) * 0.5f, (float)num4 + (float)(ModBorder.height - modById2.BigIcon.height) * 0.5f - 2f, modById2.BigIcon.width, modById2.BigIcon.height), modById2.BigIcon);
						if (texture2D != null)
						{
							ui.DrawTexture(new Rect(num3 + 3, num4 + 3, texture2D.width, texture2D.height), texture2D);
						}
						string text2 = (string)RarityColors.Colors[modById2.Rarity.ToString().ToLower()];
						Rect rect2 = new Rect(num3 - 1, num4 + ModBorder.height - 4, ModBorder.width, 18f);
						ui.TextLabel(rect2, modById2.ShortName, 12, (!modById2.IsCamo) ? "#FFFFFF" : text2, TextAnchor.UpperCenter, wordWrap: false);
					}
					num2++;
				}
			}
		}
		ui.EndGroup();
		ui.EndGroup();
	}

	public void TextFieldBacgr(Rect textRect, string str, int fontsize, string colortext, TextAnchor alignment = TextAnchor.UpperCenter, float BackgrAlpha = 1f)
	{
		ui.color = Colors.alpha(ui.color, BackgrAlpha * 0.4f);
		ui.PictureSized(new Vector2((textRect.xMax + textRect.xMin - ui.CalcWidth(str, gui.fontDNC57, fontsize)) / 2f, textRect.yMin + 2f), gui.black, new Vector2(ui.CalcWidth(str, gui.fontDNC57, fontsize) + 2f, ui.CalcHeight(str, textRect.width, gui.fontDNC57, fontsize) - 5f));
		ui.color = Colors.alpha(ui.color, BackgrAlpha);
		ui.TextLabel(textRect, str, fontsize, colortext, alignment);
	}

	private void CompositeText(ref Rect rect, string str, int fontsize, string colr, TextAnchor alignment = TextAnchor.UpperCenter, float BackgrAlpha = 2f)
	{
		if (BackgrAlpha > 1f)
		{
			BackgrAlpha = visibility;
		}
		float width = ui.CalcWidth(str, gui.fontDNC57, fontsize);
		rect.Set(rect.xMin, rect.yMin, width, rect.height);
		TextFieldBacgr(rect, str, fontsize, colr, alignment, BackgrAlpha);
		rect.Set(rect.xMax + 2f, rect.y, rect.width, rect.height);
	}

	public override void MainInitialize()
	{
		I = this;
		isRendering = true;
		base.MainInitialize();
		helpersGUI = gui.GetComponent<HelpersGUI>();
		carrierGUI = gui.GetComponent<CarrierGUI>();
		_icons = new Dictionary<ModType, Texture2D>
		{
			{
				ModType.silencer,
				IconMuzzle
			},
			{
				ModType.optic,
				IconOptic
			},
			{
				ModType.tactical,
				IconTactical
			},
			{
				ModType.camo,
				null
			},
			{
				ModType.ammo,
				IconAmmo
			}
		};
	}

	public override void OnConnected()
	{
		NotEnoughWarriorExp.text = Language.NotEnoughWarriorExp.ToUpper();
		NotEnoughWarriorTasks.text = Language.NotEnoughWarriorTasks.ToUpper();
		TC_indexShowPoint = -1;
		ClearOnExpMatch();
		base.OnConnected();
		Clear();
		if (Main.IsTacticalConquest && Peer.ClientGame != null)   // null on the dedicated server
		{
			tacticalPoints = (Peer.ClientGame as ClientTacticalConquestGame).TacticalPoints;
		}
	}

	public override void OnDisconnect()
	{
		ClearOnExpMatch();
		base.OnDisconnect();
		Clear();
		onceShowContract = true;
	}

	private void ClearOnExpMatch()
	{
		if (Main.UserInfo.contractsInfo.CurrentEasy.task_type == ContractType.ExpMatch && Main.UserInfo.contractsInfo.CurrentEasy.task_counter > Main.UserInfo.contractsInfo.CurrentEasyCount)
		{
			Main.UserInfo.contractsInfo.CurrentEasyCount = 0;
		}
		if (Main.UserInfo.contractsInfo.CurrentNormal.task_type == ContractType.ExpMatch && Main.UserInfo.contractsInfo.CurrentNormal.task_counter > Main.UserInfo.contractsInfo.CurrentNormalCount)
		{
			Main.UserInfo.contractsInfo.CurrentNormalCount = 0;
		}
		if (Main.UserInfo.contractsInfo.CurrentHard.task_type == ContractType.ExpMatch && Main.UserInfo.contractsInfo.CurrentHard.task_counter > Main.UserInfo.contractsInfo.CurrentHardCount)
		{
			Main.UserInfo.contractsInfo.CurrentHardCount = 0;
		}
	}

	public override void OnEnable()
	{
		red_banner_POSYKeys = red_banner_POSY.keys;
		red_banner_AlphaKeys = red_banner_Alpha.keys;
		red_glow_AlphaKeys = red_glow_Alpha.keys;
		red_glow_ScaleKeys = red_glow_Scale.keys;
		killstreaks_AlphaKeys = killstreaks_Alpha.keys;
		killstreaks_ScaleKeys = killstreaks_Scale.keys;
		yellow_glow_AlphaKeys = yellow_glow_Alpha.keys;
		yellow_glow_ScaleKeys = yellow_glow_Scale.keys;
		star_rotationKeys = star_rotation.keys;
		armstrBig_AlphaKeys = armstrBig_Alpha.keys;
		armstrSmall_AlphaKeys = armstrSmall_Alpha.keys;
		expText_AlphaKeys = expText_Alpha.keys;
		exp_AlphaKeys = exp_Alpha.keys;
		exp_ScaleKeys = exp_Scale.keys;
		achiv_AlphaKeys = achiv_Alpha.keys;
		achiv_glow_AlphaKeys = achiv_glow_Alpha.keys;
		buff_AlphaKeys = buff_Alpha.keys;
		contractsAlphaKeys = red_banner_POSYKeys;
		contractsWinAlphsKeys = contractWin_Alpha.keys;
		base.OnEnable();
	}

	public override void Clear()
	{
		bHintShow = true;
		bVipHintWhow = true;
		scale = 0f;
		redPos = Vector2.zero;
		easyContractProgress = 0;
		normalContractProgress = 0;
		hardContractProgress = 0;
		expGNAME = new GraphicValue();
		currentExp = new int[2];
		ongoingExp = new List<int[]>();
		bannerQueue.Clear();
		achivGNAME = new GraphicValue();
		currentAchiv = null;
		ongoingAchiv = new List<AchivData>();
		contractGNAME_easy = new GraphicValue();
		currentContract_easy = new ContractGUIState(Main.UserInfo.contractsInfo.CurrentEasyIndex, Main.UserInfo.contractsInfo.CurrentEasyCount, Main.UserInfo.contractsInfo.CurrentEasy.task_counter, ContractTaskType.EasyTask, Main.UserInfo.contractsInfo.CurrentEasy);
		ongoingContract_easy = new List<ContractGUIState>();
		contractGNAME_normal = new GraphicValue();
		currentContract_normal = new ContractGUIState(Main.UserInfo.contractsInfo.CurrentNormalIndex, Main.UserInfo.contractsInfo.CurrentNormalCount, Main.UserInfo.contractsInfo.CurrentNormal.task_counter, ContractTaskType.NormalTask, Main.UserInfo.contractsInfo.CurrentNormal);
		ongoingContract_normal = new List<ContractGUIState>();
		contractGNAME_hard = new GraphicValue();
		currentContract_hard = new ContractGUIState(Main.UserInfo.contractsInfo.CurrentHardIndex, Main.UserInfo.contractsInfo.CurrentHardCount, Main.UserInfo.contractsInfo.CurrentHard.task_counter, ContractTaskType.HardTask, Main.UserInfo.contractsInfo.CurrentHard);
		ongoingContract_hard = new List<ContractGUIState>();
		killGNAME = new GraphicValue();
		currentKill = null;
		ongoingKill = new List<KillGUIState>();
		armstreaks[0].window = new Alpha();
		armstreaks[1].window = new Alpha();
		delta = 0f;
		fireBuff = new Alpha();
		immortalBuff = new Alpha();
		health_boostBuff = new Alpha();
		is_nightBuff = new Alpha();
		VIPBuff = new Alpha();
		defenderBuff = new Alpha();
		brokenLegBuff = new Alpha();
		brokenHandBuff = new Alpha();
		bleedBuff = new Alpha();
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		notEnoughWarrior = false;
		notEnoughWarriorAlpha = new Alpha();
		notEnoughWarriorShowTime = 0f;
		killCounter = 0;
	}

	public override void Register()
	{
		EventFactory.Register("Armstreak", this);
		EventFactory.Register("ArmstreakUsed", this);
		EventFactory.Register("Wtask", this);
		EventFactory.Register("WtaskGained", this);
		EventFactory.Register("WtaskFailed", this);
		EventFactory.Register("Achievement", this);
		EventFactory.Register("AchievementGained", this);
		EventFactory.Register("AchievementFailed", this);
		EventFactory.Register("Card", this);
		EventFactory.Register("CardGained", this);
		EventFactory.Register("LevelUp", this);
		EventFactory.Register("GainMp", this);
		EventFactory.Register("KillStreak", this);
		EventFactory.Register("Exp", this);
		EventFactory.Register("DeadBanner", this);
		EventFactory.Register("KillBanner", this);
		EventFactory.Register("SprintShow", this);
		EventFactory.Register("SprintHide", this);
		EventFactory.Register("ClearKillBanner", this);
		EventFactory.Register("ContractGained", this);
		EventFactory.Register("ShowPlacementProgress", this);
		EventFactory.Register("HidePlacementProgress", this);
		EventFactory.Register("ShowBeaconUser", this);
		EventFactory.Register("HideBeaconUser", this);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (Peer.ClientGame.LocalPlayer.DBRunning || KrutilkaAlpha.visibility > 0.05f)
		{
			if (Peer.ClientGame.LocalPlayer.DBRunning && !KrutilkaAlpha.Showing)
			{
				KrutilkaAlpha.Show(0.5f, 0f);
			}
			if (!Peer.ClientGame.LocalPlayer.DBRunning && !KrutilkaAlpha.Hiding)
			{
				KrutilkaAlpha.Hide(0.5f, 0f);
			}
			ui.color = Colors.alpha(ui.color, KrutilkaAlpha.visibility);
			float angle = 180f * (CW.Port.GameTime.realtimeSinceStartup) * 1.5f;
			ui.RotateGUI(angle, new Vector2((float)CW.Port.Display.width - (float)gui.settings_window[9].width * 0.5f - 15f, (float)CW.Port.Display.height - (float)gui.settings_window[9].height * 0.5f - 15f));
			ui.Picture(new Vector2(CW.Port.Display.width - gui.settings_window[9].width + 1 - 15, CW.Port.Display.height - gui.settings_window[9].height + 1 - 15), gui.settings_window[9]);
			ui.RotateGUI(0f, Vector2.zero);
			ui.color = Colors.alpha(ui.color, visibility);
		}
		if (onceShowContract && SingletoneForm<Loader>.Instance.IsGameLoadedAndClicked && !Main.UserInfo.settings.graphics.HideInterface)
		{
			ContractShowAtStart(new object[2]
			{
				ContractTaskType.EasyTask,
				Main.UserInfo.contractsInfo.easyCounter
			});
			ContractShowAtStart(new object[2]
			{
				ContractTaskType.NormalTask,
				Main.UserInfo.contractsInfo.normalCounter
			});
			ContractShowAtStart(new object[2]
			{
				ContractTaskType.HardTask,
				Main.UserInfo.contractsInfo.hardCounter
			});
			Audio.Play(contract_progress);
			onceShowContract = false;
		}
		if (!Peer.HardcoreMode && !Main.UserInfo.settings.graphics.HideInterface)
		{
			if (!killGNAME.ExistTime())
			{
				if (ongoingKill.Count != 0)
				{
					currentKill = ongoingKill[0];
					ongoingKill.RemoveAt(0);
					if (currentKill.kill)
					{
						Vector2[] v = new Vector2[3]
						{
							new Vector2(0f, 0f),
							new Vector2(0.5f, 0.5f),
							new Vector2(float.MaxValue, 0.5f)
						};
						killGNAME.Init(v);
					}
					else if (ongoingKill.Count != 0)
					{
						killGNAME.InitFastTimer(red_banner_POSYKeys[red_banner_POSYKeys.Length - 1].time * 0.625f, red_banner_POSYKeys[red_banner_POSYKeys.Length - 1].time);
					}
					else
					{
						killGNAME.InitTimer(red_banner_POSYKeys[red_banner_POSYKeys.Length - 1].time);
					}
				}
			}
			else
			{
				redPos = new Vector2(0f, (float)(killer_bar.height - 10) - red_banner_POSY.Evaluate(killGNAME.Get()) * (float)killer_bar.height);
				ui.color = new Color(1f, 1f, 1f, achiv_Alpha.Evaluate(killGNAME.Get()));
				ui.BeginGroup(new Rect(0f, redPos.y, CW.Port.Display.width, CW.Port.Display.height));
				if (!currentKill.kill)
				{
					float num = ui.CalcWidth(currentKill.clanTag, gui.fontDNC57, 22);
					float num2 = ((float)killer_bar.width - ui.CalcWidth(currentKill.clanTag, gui.fontDNC57, 22) - ui.CalcWidth(currentKill.playerName, gui.fontDNC57, 22) - (float)gui.rank_icon[currentKill.playerRank].width) / 2f;
					ui.TextLabel(new Rect(96 + (CW.Port.Display.width - killer_bar.width) / 2, -16 + CW.Port.Display.height - killer_bar.height, 200f, 25f), Language.YouKill, 20, "#ffffff", TextAnchor.MiddleLeft);
					ui.Picture(new Vector2((CW.Port.Display.width - killer_bar.width) / 2, CW.Port.Display.height - killer_bar.height), killer_bar);
					ui.BeginGroup(new Rect((CW.Port.Display.width - killer_bar.width) / 2, CW.Port.Display.height - killer_bar.height, killer_bar.width, killer_bar.height));
					ui.Picture(new Vector2(num2, 27f), gui.rank_icon[currentKill.playerRank]);
					ui.TextField(new Rect(num2 + 32f, 36f, 100f, 25f), currentKill.clanTag, 22, "#d40000", TextAnchor.MiddleLeft);
					ui.TextField(new Rect((!(currentKill.clanTag == string.Empty)) ? (num2 + 32f + num) : (num2 + 32f), 36f, 200f, 25f), currentKill.playerName, 22, currentKill.playerNameColor, TextAnchor.MiddleLeft);
					ui.EndGroup();
				}
				else if (SpectactorGUI.I.fSpawnTimer - HtmlLayer.serverUtc > 0)
				{
					ui.TextLabel(new Rect(316 + (CW.Port.Display.width - killed_bar.width) / 2, -16 + CW.Port.Display.height - killed_bar.height, 200f, 25f), Language.YouKilled, 20, "#ffffff", TextAnchor.MiddleLeft);
					Rect rect = new Rect((CW.Port.Display.width - killed_bar.width) / 2, CW.Port.Display.height - killed_bar.height, killed_bar.width, killed_bar.height);
					ui.BeginGroup(rect);
					ui.Picture(new Vector2(0f, 0f), killed_bar);
					ui.Picture(new Vector2(23f, 22f), helpersGUI.weaponFrame);
					if (currentKill.killMethod < Weapons.lastWeapon)
					{
						if (currentKill.wtask)
						{
							ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - gui.weapon_wtask[(int)currentKill.killMethod].width) / 2, 22f), gui.weapon_wtask[(int)currentKill.killMethod]);
						}
						else
						{
							ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - gui.weapon_unlocked[(int)currentKill.killMethod].width) / 2, 22f), gui.weapon_unlocked[(int)currentKill.killMethod]);
						}
						if (KillerEntity != null && KillerEntity.Ammo != null && KillerEntity.Ammo.CurrentWeapon != null && KillerEntity.Ammo.CurrentWeapon.IsModable)
						{
							// perf (HOTSPOTS H19): the parsed mod list is cached per mods string (it was split, parsed and put in a new
							// dictionary every frame); same entries in the same order
							Dictionary<ModType, int> dictionary = ParseMods((!KillerEntity.Ammo.CurrentWeapon.IsPrimary) ? KillerEntity.Ammo.state.secondaryState.Mods : KillerEntity.Ammo.state.primaryState.Mods);
							int num3 = 0;
							foreach (KeyValuePair<ModType, int> item in dictionary)
							{
								MasteringMod modById2 = ModsStorage.Instance().GetModById(item.Value);
								Texture2D texture2D = _icons[modById2.Type];
								int num4 = 490 + num3 * ModBorder.width;
								int num5 = 24;
								if (modById2.BigIcon != null)
								{
									ui.DrawTexture(new Rect(num4, num5, ModBorder.width, ModBorder.height), ModBorder);
									ui.DrawTexture(new Rect((float)num4 + (float)(ModBorder.width - modById2.BigIcon.width) * 0.5f, (float)num5 + (float)(ModBorder.height - modById2.BigIcon.height) * 0.5f - 2f, modById2.BigIcon.width, modById2.BigIcon.height), modById2.BigIcon);
									if (texture2D != null)
									{
										ui.DrawTexture(new Rect(num4 + 3, num5 + 3, texture2D.width, texture2D.height), texture2D);
									}
									string text2 = (string)RarityColors.Colors[modById2.Rarity.ToString().ToLower()];
									Rect rect2 = new Rect(num4 - 1, num5 + ModBorder.height - 4, ModBorder.width, 18f);
									ui.TextLabel(rect2, modById2.ShortName, 12, (!modById2.IsCamo) ? "#FFFFFF" : text2, TextAnchor.UpperCenter, wordWrap: false);
								}
								num3++;
							}
						}
						else
						{
							ui.Picture(new Vector2(helpersGUI.weaponFrame.width - weaponLevel.width / 2 - 4, helpersGUI.weaponFrame.height + 3), weaponLevel);
							ui.TextLabel(new Rect(0f, 0f, helpersGUI.weaponFrame.width + 15, helpersGUI.weaponFrame.height + 20), Info.getWeaponLevel(KillerWeaponKillsCount).ToString(), 10, "#ff9314_Micra", TextAnchor.LowerRight);
						}
					}
					else
					{
						ui.Picture(new Vector2(23 + (helpersGUI.weaponFrame.width - killMethods[(int)currentKill.killMethod].width) / 2, 22f), killMethods[(int)currentKill.killMethod]);
					}
					ui.TextLabel(new Rect(29f, 64f, 200f, 19f), currentKill.killMethodName, 14, "#ffffff", TextAnchor.MiddleLeft);
					float num6 = ui.CalcWidth(currentKill.clanTag, gui.fontDNC57, 22);
					ui.Picture(new Vector2(270f, 34f), gui.rank_icon[currentKill.playerRank]);
					ui.TextField(new Rect(300f, 42f, 200f, 25f), currentKill.clanTag, 22, "#d40000", TextAnchor.MiddleLeft);
					ui.TextField(new Rect((!(currentKill.clanTag == string.Empty)) ? (300f + num6) : 300f, 42f, 200f, 25f), currentKill.playerName, 22, currentKill.playerNameColor, TextAnchor.MiddleLeft);
					ui.EndGroup();
				}
				ui.EndGroup();
			}
			if (!achivGNAME.ExistTime())
			{
				if (ongoingAchiv.Count != 0)
				{
					currentAchiv = ongoingAchiv[0];
					ongoingAchiv.RemoveAt(0);
					Audio.Play(wtask_clip);
					achivGNAME.InitTimer(achiv_AlphaKeys[achiv_AlphaKeys.Length - 1].time);
				}
			}
			else if (currentAchiv.type == AchivDataType.wtask)
			{
				ui.color = new Color(1f, 1f, 1f, achiv_Alpha.Evaluate(achivGNAME.Get()));
				ui.BeginGroup(new Rect(CW.Port.Display.width - task_progress.width, (CW.Port.Display.height - gui.Height) / 2 + 230, task_progress.width, task_progress.height));
				ui.Picture(new Vector2(0f, 0f), task_progress);
				ui.TextLabel(new Rect(0f, 0f, task_progress.width, 18f), Language.WTaskProgress, 10, "#fe7800_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(-6f, 14f, 200f, 40f), currentAchiv.text, 16, "#ffffff", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(25f, 16f, 200f, 40f), currentAchiv.left, 22, "#ffffff", TextAnchor.UpperRight);
				ui.TextLabel(new Rect(223f, 26f, 200f, 40f), currentAchiv.right, 17, "#ffffff");
				ui.EndGroup();
			}
			else if (currentAchiv.type == AchivDataType.achievement)
			{
				ui.color = new Color(1f, 1f, 1f, achiv_Alpha.Evaluate(achivGNAME.Get()));
				ui.BeginGroup(new Rect(CW.Port.Display.width - task_progress.width, (CW.Port.Display.height - gui.Height) / 2 + 230, task_progress.width, task_progress.height));
				ui.Picture(new Vector2(0f, 0f), task_progress);
				ui.TextLabel(new Rect(0f, 0f, task_progress.width, 18f), Language.ProgressTowards, 10, "#62aeea_Micra", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(-12f, 14f, 200f, 40f), currentAchiv.text, 16, "#ffffff", TextAnchor.MiddleCenter);
				ui.TextLabel(new Rect(25f, 16f, 200f, 40f), currentAchiv.left, 22, "#ffffff", TextAnchor.UpperRight);
				ui.TextLabel(new Rect(223f, 26f, 200f, 40f), currentAchiv.right, 17, "#ffffff");
				ui.EndGroup();
			}
		}
		if (Main.IsAlive)
		{
			float percentForNextLevel = Main.UserInfo.PercentForNextLevel;
			float percentForNextMpLevel = Main.UserInfo.PercentForNextMpLevel;
			float num7 = expGNAME.Get();
			if (num7 < 0f)
			{
				num7 = 0f;
			}
			ui.color = new Color(1f, 1f, 1f, 0.5f + num7);
			ui.DrawTexture(new Rect(0f, CW.Port.Display.height - expBack.height * 2, CW.Port.Display.width, expBack.height), expBack);
			ui.DrawTexture(new Rect(0f, CW.Port.Display.height - expFore.height * 2, (float)CW.Port.Display.width * percentForNextMpLevel, expBack.height), MainGUI.Instance.orange);
			ui.DrawTexture(new Rect(0f, CW.Port.Display.height - expBack.height, CW.Port.Display.width, expBack.height), expBack);
			ui.DrawTexture(new Rect(0f, CW.Port.Display.height - expFore.height, (float)CW.Port.Display.width * percentForNextLevel, expBack.height), expFore);
			ui.color = new Color(1f, 1f, 1f, 0.5f + num7);
		}
		if (!expGNAME.ExistTime())
		{
			if (ongoingExp.Count != 0)
			{
				currentExp = ongoingExp[0];
				ongoingExp.RemoveAt(0);
				if (!Peer.HardcoreMode)
				{
					Audio.Play(exp_clip);
				}
				if (ongoingExp.Count != 0)
				{
					expGNAME.InitFastTimer(exp_AlphaKeys[exp_AlphaKeys.Length - 1].time * 0.5f, exp_AlphaKeys[exp_AlphaKeys.Length - 1].time);
				}
				else
				{
					expGNAME.InitTimer(exp_AlphaKeys[exp_AlphaKeys.Length - 1].time);
				}
			}
		}
		else if (!Main.UserInfo.settings.graphics.HideInterface)
		{
			ui.color = new Color(1f, 1f, 1f, exp_Alpha.Evaluate(expGNAME.Get()));
			ui.BeginGroup(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height));
			scale = exp_Scale.Evaluate(expGNAME.Get());
			if (currentExp[0] >= 0)
			{
				if (Peer.HardcoreMode)
				{
					ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, 30f), blue_exp, new Vector2(scale / 1.5f, scale / 1.5f));
				}
				else
				{
					ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2 - 85), blue_exp, new Vector2(scale, scale));
				}
			}
			else if (Peer.HardcoreMode)
			{
				ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, 30f), red_exp, new Vector2(scale / 1.5f, scale / 1.5f));
			}
			else
			{
				ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height / 2 - 85), red_exp, new Vector2(scale, scale));
			}
			if (Peer.HardcoreMode)
			{
				string content = (int)((float)currentExp[0] * expText_Alpha.Evaluate(expGNAME.Get())) + ((currentExp[1] != 0) ? ("+" + (int)((float)currentExp[1] * expText_Alpha.Evaluate(expGNAME.Get()))) : string.Empty);
				ui.TextLabel(new Rect(CW.Port.Display.width / 2 - 90, 0f, 175f, 50f), content, 10, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			else
			{
				string content2 = (int)((float)currentExp[0] * expText_Alpha.Evaluate(expGNAME.Get())) + ((currentExp[1] != 0) ? ("+" + (int)((float)currentExp[1] * expText_Alpha.Evaluate(expGNAME.Get()))) : string.Empty);
				ui.TextLabel(new Rect(CW.Port.Display.width / 2 - 90, CW.Port.Display.height / 2 - 85 - 25, 175f, 50f), content2, 20, "#FFFFFF_Micra", TextAnchor.MiddleCenter);
			}
			ui.EndGroup();
		}
		if (!Peer.HardcoreMode && !Main.UserInfo.settings.graphics.HideInterface && bannerQueue.Count > 0)
		{
			if (bannerQueue[0].Inited())
			{
				bannerQueue[0].Draw(ui);
			}
			else
			{
				bannerQueue[0].Init(bannerQueue.Count);
			}
			if (bannerQueue[0].Complete())
			{
				bannerQueue.RemoveAt(0);
			}
		}
		if ((bMortar || bSonar) && Peer.ClientGame.LocalPlayer.IsAlive && !Main.UserInfo.settings.graphics.HideInterface)
		{
			Vector2 zero = Vector2.zero;
			if (Peer.HardcoreMode)
			{
				for (int j = 0; j < armstreaks.Length; j++)
				{
					if ((j == 0 && bMortar) || (j == 1 && bSonar))
					{
						zero.x += armstreaks[j].tex_verysmall.width;
						if (Peer.ClientGame.LocalPlayer.Ammo.lastSupport == (ArmstreakEnum)j)
						{
							ui.color = new Color(1f, 1f, 1f, armstreaks[j].window.visibility * 0.5f);
						}
						else
						{
							ui.color = new Color(1f, 1f, 1f, armstreaks[j].window.visibility);
						}
						ui.Picture(new Vector2((float)(CW.Port.Display.width / 2 - 150) - zero.x, 0f), armstreaks[j].tex_verysmall);
					}
				}
			}
			else
			{
				for (int k = 0; k < armstreaks.Length; k++)
				{
					if ((k == 0 && bMortar) || (k == 1 && bSonar))
					{
						zero.x += armstreaks[k].tex_small.width;
						if (Peer.ClientGame.LocalPlayer.Ammo.lastSupport == ArmstreakEnum.none)
						{
							ui.color = new Color(1f, 1f, 1f, armstreaks[k].window.visibility);
						}
						else if (Peer.ClientGame.LocalPlayer.Ammo.lastSupport == (ArmstreakEnum)k)
						{
							ui.color = new Color(1f, 1f, 1f, armstreaks[k].window.visibility);
						}
						else
						{
							ui.color = new Color(1f, 1f, 1f, armstreaks[k].window.visibility * 0.5f);
						}
						ui.Picture(new Vector2((float)CW.Port.Display.width - zero.x, CW.Port.Display.height * 2 / 3), armstreaks[k].tex_small);
						if (k == 0)
						{
							ui.TextLabel(new Rect((float)CW.Port.Display.width - zero.x, CW.Port.Display.height * 2 / 3 + armstreaks[k].tex_small.height - 20, armstreaks[k].tex_small.width, 20f), '"' + Main.UserInfo.settings.binds.mortar.ToString().Replace("Alpha", string.Empty) + '"', 16, "#ffffff", TextAnchor.MiddleCenter);
						}
						if (k == 1)
						{
							ui.TextLabel(new Rect((float)CW.Port.Display.width - zero.x, CW.Port.Display.height * 2 / 3 + armstreaks[k].tex_small.height - 20, armstreaks[k].tex_small.width, 20f), '"' + Main.UserInfo.settings.binds.support.ToString().Replace("Alpha", string.Empty) + '"', 16, "#ffffff", TextAnchor.MiddleCenter);
						}
					}
				}
			}
		}
		if (Main.IsAlive)
		{
			ui.color = new Color(1f, 1f, 1f, sprint.visibility);
			ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 70), gui.sprint, Vector2.one);
			float sprintDelay = Peer.ClientGame.LocalPlayer.Controller.state.sprintDelay;
			if (sprintDelay != 1f)
			{
				ui.ProgressDualTextured(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 30), 200f, sprintDelay, placement_progressbar[0], placement_progressbar[1]);
			}
		}
		if ((bool)Peer.ClientGame.Placement)
		{
			float plaecementProgress = Peer.ClientGame.Placement.plaecementProgress;
			if (placementProgress.Visible)
			{
				ui.color = new Color(1f, 1f, 1f, placementProgress.visibility);
				if (Peer.ClientGame.LocalPlayer.IsTeam(Main.GameModeInfo.isBearPlacement))
				{
					ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 70), placement_bigicon, Vector2.one);
					if (plaecementProgress != 1f)
					{
						ui.ProgressDualTextured(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 30), 200f, plaecementProgress, placement_progressbar[0], placement_progressbar[1]);
					}
					if (plaecementProgress == 0f)
					{
						ui.color = new Color(1f, 1f, 1f, placementProgress.visibility * 0.4f);
						TextRect.Set(CW.Port.Display.width / 2 - 130, CW.Port.Display.height - 120, 300f, 50f);
						CompositeText(ref TextRect, Language.Push, 16, "#ffffff", TextAnchor.UpperCenter, placementProgress.visibility);
						CompositeText(ref TextRect, Main.UserInfo.settings.binds.interaction.ToString().Replace("Alpha", string.Empty), 16, "#62aeea", TextAnchor.UpperCenter, placementProgress.visibility);
						CompositeText(ref TextRect, Language.BeginInstallingTheBeacon, 16, "#ffffff", TextAnchor.UpperCenter, placementProgress.visibility);
					}
				}
				else
				{
					ui.PictureCentered(new Vector2(CW.Port.Display.width / 2, CW.Port.Display.height - 70), difuse_bigicon, Vector2.one);
					if (plaecementProgress != 0f)
					{
						ui.ProgressDualTextured(new Vector2(CW.Port.Display.width / 2 - 100, CW.Port.Display.height - 30), 200f, plaecementProgress, placement_progressbar[0], placement_progressbar[1]);
					}
					if (plaecementProgress == 1f)
					{
						ui.color = new Color(1f, 1f, 1f, placementProgress.visibility * 0.4f);
						TextRect.Set(CW.Port.Display.width / 2 - 140, CW.Port.Display.height - 120, 300f, 50f);
						CompositeText(ref TextRect, Language.Push, 16, "#ffffff", TextAnchor.UpperCenter, 2f);
						CompositeText(ref TextRect, Main.UserInfo.settings.binds.interaction.ToString().Replace("Alpha", string.Empty), 16, "#62aeea", TextAnchor.UpperCenter, 2f);
						CompositeText(ref TextRect, Language.ClearanceToStartBeacon, 16, "#ffffff", TextAnchor.UpperCenter, 2f);
					}
				}
			}
		}
		if (Main.IsTacticalConquest && !Main.IsShowingMatchResult)
		{
			int inPoint = Peer.ClientGame.LocalPlayer.InPoint;
			if (tacticalPoints != null && tacticalPoints.Length > 0)
			{
				TC_indexShowPoint = inPoint;
				if (TC_indexShowPoint != -1)
				{
					TC_indexShowPoint = inPoint;
					TC_showingState = tacticalPoints[TC_indexShowPoint].pointState;
					TC_showingProgress = tacticalPoints[TC_indexShowPoint].captureProgress;
					if (Peer.ClientGame.LocalPlayer.IsBear)
					{
						TC_AllyInPoint = tacticalPoints[TC_indexShowPoint].bearIn;
						TC_EnemyInPoint = tacticalPoints[TC_indexShowPoint].usecIn;
					}
					else
					{
						TC_AllyInPoint = tacticalPoints[TC_indexShowPoint].usecIn;
						TC_EnemyInPoint = tacticalPoints[TC_indexShowPoint].bearIn;
					}
					if (!captureProgress.Showing)
					{
						captureProgress.Show(0.5f, 0f);
					}
					if (captureProgress.visibility > 0f || !tacticalPoints[TC_indexShowPoint].IsHomebase(Peer.ClientGame.LocalPlayer))
					{
						ui.color = Colors.alpha(ui.color, captureProgress.visibility);
						TacticalConquestGUI(TC_showingState, TC_showingProgress, TC_indexShowPoint, TC_AllyInPoint, TC_EnemyInPoint, tacticalPoints[TC_indexShowPoint].Name);
						ui.color = Colors.alpha(ui.color, visibility);
					}
					if (inPoint == -1 && !captureProgress.Hiding)
					{
						captureProgress.Hide(0.5f, 0f);
					}
				}
			}
		}
		delta = 0f;
		if (Peer.ClientGame.LocalPlayer.playerInfo.buffs != 0)
		{
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.fire, fireBuff, fireBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.bruno_helix, brunoBuff, brunoBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.immortal, immortalBuff, immortalBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.health_boost, health_boostBuff, health_boostBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.is_night, is_nightBuff, is_nightBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.VIP, VIPBuff, VIPBuffTexture);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.defender, defenderBuff, defenderBuffTexture, !Peer.Info.TestVip);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.brokenLeg, brokenLegBuff, brokenLegTexture, blink: false);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.brokenHand, brokenHandBuff, brokenHandTexture, blink: false);
			DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.bleed, bleedBuff, bleedTexture);
			if (!Peer.ClientGame.LocalPlayer.IsBear)
			{
				DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.bearBaseHurt, bearBaseBuff, bearBaseTexture);
			}
			if (Peer.ClientGame.LocalPlayer.IsBear)
			{
				DrawBuff(Peer.ClientGame.LocalPlayer.playerInfo.buffs, Buffs.usecBaseHurt, usecBaseBuff, usecBaseTexture);
			}
		}
		if (!Peer.HardcoreMode && !Main.UserInfo.settings.graphics.HideInterface)
		{
			ShowContractProgressBanner(ref contractGNAME_easy, ref ongoingContract_easy, ref currentContract_easy, 80f);
			ShowContractProgressBanner(ref contractGNAME_normal, ref ongoingContract_normal, ref currentContract_normal, 130f);
			ShowContractProgressBanner(ref contractGNAME_hard, ref ongoingContract_hard, ref currentContract_hard, 180f);
		}
		if (!Main.IsDeadOrSpectactor && Main.IsRoundGoing && !Main.UserInfo.settings.graphics.HideInterface)
		{
			HintGameMode();
		}
		if (!Main.UserInfo.settings.graphics.HideInterface)
		{
			if (!notEnoughWarrior && Peer.ClientGame.LocalPlayer.IsAlive && (BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 4194304) || BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 8388608)))
			{
				notEnoughWarriorAlpha.Show(0.5f, 0f);
				notEnoughWarrior = true;
				notEnoughWarriorShowTime = (CW.Port.GameTime.realtimeSinceStartup);
			}
			if (notEnoughWarriorAlpha.visibility > 0f)
			{
				float num8 = (float)CW.Port.Display.height * 0.2f;
				ui.color = Colors.alpha(ui.color, notEnoughWarriorAlpha.visibility * 0.75f);
				if (BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 4194304) && Main.UserInfo.PlayerLevel > 9)
				{
					ui.Label(new Rect(CW.Port.Display.width / 2 - 150, num8, 300f, 20f), NotEnoughWarriorExp, RestictedTextStyle);
				}
				if (BIT.AND((int)Peer.ClientGame.LocalPlayer.playerInfo.buffs, 8388608) && Main.UserInfo.PlayerLevel > 9)
				{
					ui.Label(new Rect(CW.Port.Display.width / 2 - 150, num8 + 20f, 300f, 20f), NotEnoughWarriorTasks, RestictedTextStyle);
				}
				ui.color = Colors.alpha(Color.white, visibility);
				if (notEnoughWarriorShowTime + 4f < (CW.Port.GameTime.realtimeSinceStartup))
				{
					notEnoughWarriorAlpha.Hide(0.5f, 0f);
				}
			}
		}
		if (Peer.ClientGame.LocalPlayer.IsAlive && drawWeaponLevelUp && !Main.UserInfo.settings.graphics.HideInterface)
		{
			drawWeaponLevelUp = false;
			DrawWeaponLevelUpBanner();
		}
		if ((drawMastering || masteringAlpha.visibility > 0f) && !Main.UserInfo.settings.graphics.HideInterface)
		{
			ui.color = new Color(1f, 1f, 1f, masteringAlpha.visibility);
			ui.Picture(new Vector2(CW.Port.Display.width - 165, yPos), mastering);
			yPos -= 2.5f;
			if (!masteringAlpha.Hiding && masteringAlpha.MaxVisible)
			{
				masteringAlpha.Hide(1f, 0f);
				drawMastering = false;
			}
		}
	}

	private void ContractsTimer()
	{
		if (Main.UserInfo.settings.graphics.ShowingContractProgress)
		{
			int num = 0;
			num = ((!((float)Main.UserInfo.contractsInfo.DeltaTime > Peer.ClientGame.ElapsedNextEventTime)) ? ((int)Peer.ClientGame.ElapsedNextEventTime) : Main.UserInfo.contractsInfo.DeltaTime);
			ui.color = Colors.alpha(ui.color, 1f);
			TextFieldBacgr(new Rect(CW.Port.Display.width - 50, (CW.Port.Display.height - gui.Height) / 2 + 60, 50f, 20f), gui.SecondsToStringHHHMMSS(num), 12, "#ffffff", TextAnchor.LowerCenter, 0.5f);
			ui.color = Colors.alpha(ui.color, visibility);
		}
	}

	private void ShowContractProgressBanner(ref GraphicValue graphicVal, ref List<ContractGUIState> list, ref ContractGUIState tmpSample, float y = 100f)
	{
		if (tmpSample == null)
		{
			if (list.Count <= 0)
			{
				return;
			}
			tmpSample = list[0];
		}
		ui.color = new Color(1f, 1f, 1f, 0.6f);
		if (!graphicVal.ExistTime())
		{
			ContractPlashka(0f, y, tmpSample);
			if (list.Count != 0)
			{
				tmpSample = list[0];
				list.RemoveAt(0);
				if (tmpSample.completed)
				{
					graphicVal.InitTimer(contractsWinAlphsKeys[contractsWinAlphsKeys.Length - 1].time);
				}
				else
				{
					graphicVal.InitTimer(contractsAlphaKeys[contractsAlphaKeys.Length - 1].time);
				}
			}
		}
		else
		{
			float num = 0f;
			ui.color = new Color(1f, 1f, 1f, 1f);
			num = ((!tmpSample.completed) ? red_banner_POSY.Evaluate(graphicVal.Get()) : contractWin_Alpha.Evaluate(graphicVal.Get()));
			ContractPlashka(num, y, tmpSample);
		}
	}

	private void ContractPlashka(float x, float y, ContractGUIState tmpSample)
	{
		if (!Main.UserInfo.settings.graphics.ShowingContractProgress || tmpSample == null)
		{
			return;
		}
		y += (float)((CW.Port.Display.height - gui.Height) / 2);
		x += (float)CW.Port.Display.width - (float)(battleScreenContract.width - 39) * x - 65f;
		ui.DrawTexture(new Rect(x, y, battleScreenContract.width, battleScreenContract.height), battleScreenContract, ScaleMode.ScaleToFit, alphaBlend: true);
		if (tmpSample.type == ContractTaskType.EasyTask)
		{
			ui.DrawTexture(new Rect(x + 25f, y + 3f, carrierGUI.ContractStarsImgs[0].width, carrierGUI.ContractStarsImgs[0].height), carrierGUI.ContractStarsImgs[0], ScaleMode.ScaleToFit, alphaBlend: true);
		}
		else if (tmpSample.type == ContractTaskType.NormalTask)
		{
			ui.DrawTexture(new Rect(x + 25f, y + 3f, carrierGUI.ContractStarsImgs[1].width, carrierGUI.ContractStarsImgs[1].height), carrierGUI.ContractStarsImgs[1], ScaleMode.ScaleToFit, alphaBlend: true);
		}
		else if (tmpSample.type == ContractTaskType.HardTask)
		{
			ui.DrawTexture(new Rect(x + 25f, y + 3f, carrierGUI.ContractStarsImgs[2].width, carrierGUI.ContractStarsImgs[2].height), carrierGUI.ContractStarsImgs[2], ScaleMode.ScaleToFit, alphaBlend: true);
		}
		ui.TextLabel(new Rect(x + 10f, y + 3f, 20f, 20f), tmpSample.iContractNum.ToString(), 12, "#ffffff", TextAnchor.UpperCenter);
		if (tmpSample.currentProgress < tmpSample.MaxProgress)
		{
			ui.TextLabel(new Rect(x + 15f, y + 25f, 50f, 20f), tmpSample.currentProgress + "/" + tmpSample.MaxProgress, 12, "#ffffff", TextAnchor.UpperCenter);
			ui.TextLabel(new Rect(x + 63f, y + 5f, battleScreenContract.width - 73, 40f), tmpSample.description, 14, "#ffffff", TextAnchor.UpperCenter);
			return;
		}
		ui.DrawTexture(new Rect(x + 38f, y + 23f, carrierGUI.ContractImgs[4].width, carrierGUI.ContractImgs[4].height), carrierGUI.ContractImgs[4], ScaleMode.ScaleToFit, alphaBlend: true);
		Rect rect = new Rect(x + 70f, y + 13f, battleScreenContract.width - 73, 40f);
		ui.CompositeTextClean(ref rect, Language.CompletedSmall, 14, "#ffffff");
		rect.Set(x + rect.xMin + 75f, y + rect.yMin, rect.width, rect.height);
		ui.CompositeTextClean(ref rect, " + ", 14, "#ffffff");
		if (tmpSample.iRewardCR > 0)
		{
			ui.CompositeTextClean(ref rect, tmpSample.iRewardCR.ToString(), 14, "#ffffff");
			ui.Picture(new Vector2(rect.xMin, rect.yMin), gui.crIcon);
		}
		else if (tmpSample.iRewardGP > 0)
		{
			ui.CompositeTextClean(ref rect, tmpSample.iRewardGP.ToString(), 14, "#ffffff");
			ui.Picture(new Vector2(rect.xMin, rect.yMin), gui.gldIcon);
		}
		else if (tmpSample.iRewardSP > 0)
		{
			ui.CompositeTextClean(ref rect, tmpSample.iRewardSP.ToString(), 14, "#ffffff");
			ui.Picture(new Vector2(rect.xMin, rect.yMin), gui.spIcon_med);
		}
	}

	public override void OnSpawn()
	{
		TC_indexShowPoint = -1;
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
		killGNAME = new GraphicValue();
		currentKill = null;
		ongoingKill.Clear();
		if (!Main.IsTargetDesignation)
		{
			killCounter = 0;
		}
	}

	public override void OnDie()
	{
		Peer.ClientGame.LocalPlayer.InPoint = -1;
		TC_indexShowPoint = -1;
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
	}

	public override void OnRoundStart()
	{
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
		killGNAME = new GraphicValue();
		currentKill = null;
		ongoingKill.Clear();
	}

	public override void OnRoundEnd()
	{
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
	}

	public override void OnMatchStart()
	{
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
		ArmstreakUsed(ArmstreakEnum.mortar);
		ArmstreakUsed(ArmstreakEnum.sonar);
		killGNAME = new GraphicValue();
		currentKill = null;
		ongoingKill.Clear();
	}

	public override void OnMatchEnd()
	{
		beaconUserAlpha = new Alpha();
		placementProgress = new Alpha();
		captureProgress = new Alpha();
		ArmstreakUsed(ArmstreakEnum.mortar);
		ArmstreakUsed(ArmstreakEnum.sonar);
	}
}
