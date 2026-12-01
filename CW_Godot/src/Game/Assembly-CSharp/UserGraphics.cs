using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class UserGraphics : Convertible
{
	private QualityLevelUser level = QualityLevelUser.High;

	private int shadowCascades = 4;

	private int pixelLightCount = 4;

	private AnisotropicFiltering anisotropicFiltering = AnisotropicFiltering.Enable;

	private float shadowDistance = 30f;

	private float smallDistance = 1f;

	private float selfRagDollTime;

	private bool softParticles;

	public bool bShowingContractProgress = true;

	private bool bShowSimpleContractProgress = true;

	private bool bAllwaysShowHP;

	private bool bAllwaysShowDef;

	private bool autorespawn;

	private bool _shouldSwitchOffChat;

	private bool hideInterface;

	private bool enableFullScreenInBattle;

	private bool secondaryEquiped;

	private bool weatherEffects = true;

	private bool _favorites;

	private bool postEffects;

	private int iOldMaxQueuedFrames;

	private int iMaxQueuedFrames = -1;

	private bool bMaxQueuedFrames;

	private bool ss_levelup = true;

	private bool ss_wtask = true;

	private bool ss_achievement = true;

	private bool ss_streak = true;

	private bool pro_kill_take_screen;

	private bool quad_kill_take_screen;

	private bool level_up_take_screen;

	private bool achievement_take_screen;

	public Int textureQuality = new Int(0);

	private SimpleQuality shadowQuality;

	private Quality lighting;

	private SimpleQuality physics;

	private bool startSet = true;

	private bool modelsLQ;

	private bool characterLQ;

	public float radioLoudness = 1f;

	private bool _shouldLimitFrameRate;

	public QualityLevelUser Level
	{
		get
		{
			return level;
		}
		set
		{
			if (level != value || startSet)
			{
				level = value;
				if (level == QualityLevelUser.Max)
				{
					SetMax();
				}
				if (level == QualityLevelUser.High)
				{
					SetHigh();
				}
				if (level == QualityLevelUser.Middle)
				{
					SetMiddle();
				}
				if (level == QualityLevelUser.LowMiddle)
				{
					SetLowMiddle();
				}
				if (level == QualityLevelUser.Low)
				{
					SetLow();
				}
				if (level == QualityLevelUser.VeryLow)
				{
					SetVeryLow();
				}
				startSet = false;
			}
		}
	}

	public bool Anisotropic
	{
		get
		{
			return anisotropicFiltering == AnisotropicFiltering.Enable;
		}
		set
		{
			if ((!value || anisotropicFiltering != AnisotropicFiltering.Enable) && (value || anisotropicFiltering != AnisotropicFiltering.Disable))
			{
				if (value)
				{
					anisotropicFiltering = AnisotropicFiltering.Enable;
				}
				else
				{
					anisotropicFiltering = AnisotropicFiltering.Disable;
				}
				level = QualityLevelUser.Custom;
			}
		}
	}

	public float ShadowDistance
	{
		get
		{
			return shadowDistance;
		}
		set
		{
			if (shadowDistance != value)
			{
				shadowDistance = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public float SmallDistance
	{
		get
		{
			return (!(smallDistance < 35f)) ? smallDistance : 35f;
		}
		set
		{
			if (smallDistance != value)
			{
				smallDistance = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public bool IsTurnOnMaxQueuedFrames
	{
		get
		{
			return bMaxQueuedFrames;
		}
		set
		{
			if (bMaxQueuedFrames == value)
			{
				return;
			}
			bMaxQueuedFrames = value;
			if (CVars.maxQueuedFrames == 0)
			{
				if (bMaxQueuedFrames)
				{
					iMaxQueuedFrames = -1;
				}
				else
				{
					iMaxQueuedFrames = 0;
				}
			}
			else
			{
				iMaxQueuedFrames = CVars.maxQueuedFrames;
			}
		}
	}

	public bool ShowingContractProgress
	{
		get
		{
			return bShowingContractProgress;
		}
		set
		{
			if (bShowingContractProgress != value)
			{
				bShowingContractProgress = value;
			}
		}
	}

	public bool ShowingSimpleContractProgress
	{
		get
		{
			return bShowSimpleContractProgress;
		}
		set
		{
			if (bShowSimpleContractProgress != value)
			{
				bShowSimpleContractProgress = value;
			}
		}
	}

	public bool AllwaysShowHP
	{
		get
		{
			return bAllwaysShowHP;
		}
		set
		{
			if (bAllwaysShowHP != value)
			{
				bAllwaysShowHP = value;
			}
		}
	}

	public bool AllwaysShowDef
	{
		get
		{
			return bAllwaysShowDef;
		}
		set
		{
			if (bAllwaysShowDef != value)
			{
				bAllwaysShowDef = value;
			}
		}
	}

	public bool AllwaysShowHPDef
	{
		get
		{
			return bAllwaysShowHP && bAllwaysShowDef;
		}
		set
		{
			if (bAllwaysShowHP != value || bAllwaysShowDef != value)
			{
				bAllwaysShowDef = value;
			}
			bAllwaysShowHP = value;
		}
	}

	public bool Autorespawn
	{
		get
		{
			return false;
		}
		set
		{
			autorespawn = value;
		}
	}

	public bool ShouldSwitchOffChat
	{
		get
		{
			return _shouldSwitchOffChat;
		}
		set
		{
			_shouldSwitchOffChat = value;
		}
	}

	public bool HideInterface
	{
		get
		{
			return hideInterface;
		}
		set
		{
			hideInterface = value;
		}
	}

	public bool EnableFullScreenInBattle
	{
		get
		{
			return enableFullScreenInBattle;
		}
		set
		{
			enableFullScreenInBattle = value;
		}
	}

	public bool SecondaryEquiped
	{
		get
		{
			return secondaryEquiped;
		}
		set
		{
			secondaryEquiped = value;
		}
	}

	public bool ProKillTakeScreen
	{
		get
		{
			return pro_kill_take_screen;
		}
		set
		{
			pro_kill_take_screen = value;
		}
	}

	public bool QuadKillTakeScreen
	{
		get
		{
			return quad_kill_take_screen;
		}
		set
		{
			quad_kill_take_screen = value;
		}
	}

	public bool LevelUpTakeScreen
	{
		get
		{
			return level_up_take_screen;
		}
		set
		{
			level_up_take_screen = value;
		}
	}

	public bool AchievementTakeScreen
	{
		get
		{
			return achievement_take_screen;
		}
		set
		{
			achievement_take_screen = value;
		}
	}

	public bool Favorites
	{
		get
		{
			return _favorites;
		}
		set
		{
			_favorites = value;
		}
	}

	public bool SS_LevelUp
	{
		get
		{
			return ss_levelup;
		}
		set
		{
			ss_levelup = value;
		}
	}

	public bool SS_WTask
	{
		get
		{
			return ss_wtask;
		}
		set
		{
			ss_wtask = value;
		}
	}

	public bool SS_Achievement
	{
		get
		{
			return ss_achievement;
		}
		set
		{
			ss_achievement = value;
		}
	}

	public bool SS_Streak
	{
		get
		{
			return ss_streak;
		}
		set
		{
			ss_streak = value;
		}
	}

	public bool PostEffects
	{
		get
		{
			return postEffects;
		}
		set
		{
			if (postEffects != value)
			{
				postEffects = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public bool ShouldLimitFrameRate
	{
		get
		{
			return _shouldLimitFrameRate;
		}
		set
		{
			_shouldLimitFrameRate = value;
			CW.Port.App.targetFrameRate = ((!value || CW.Port.App.targetFrameRate <= 60) ? CW.Port.App.targetFrameRate : 60);
		}
	}

	public bool ModelsLQ
	{
		get
		{
			return modelsLQ;
		}
		set
		{
			if (modelsLQ != value)
			{
				modelsLQ = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public bool CharacterLQ
	{
		get
		{
			return characterLQ;
		}
		set
		{
			if (characterLQ != value)
			{
				characterLQ = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public Quality TextureQ
	{
		get
		{
			return (Quality)textureQuality.Value;
		}
		set
		{
			if (textureQuality.Value != (int)value)
			{
				textureQuality.Value = (int)value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public SimpleQuality ShadowQ
	{
		get
		{
			return shadowQuality;
		}
		set
		{
			if (shadowQuality != value)
			{
				shadowQuality = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public Quality LightingQ
	{
		get
		{
			return (lighting >= Quality.max) ? ((lighting <= Quality.low) ? lighting : Quality.low) : Quality.max;
		}
		set
		{
			if (lighting != value)
			{
				if (value == Quality.high)
				{
					ModelsLQ = true;
				}
				if (value == Quality.average)
				{
					ModelsLQ = true;
				}
				lighting = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public SimpleQuality PhysicsQ
	{
		get
		{
			return (physics >= SimpleQuality.low) ? ((physics <= SimpleQuality.high) ? physics : SimpleQuality.high) : SimpleQuality.low;
		}
		set
		{
			if (physics != value)
			{
				physics = value;
				level = QualityLevelUser.Custom;
			}
		}
	}

	public float RagDollTime
	{
		get
		{
			if (PhysicsQ == SimpleQuality.high)
			{
				return 4f;
			}
			if (PhysicsQ == SimpleQuality.average)
			{
				return 2.5f;
			}
			return 1.5f;
		}
	}

	public float SelfRagDollTime
	{
		get
		{
			if (selfRagDollTime == 0f)
			{
				return RagDollTime;
			}
			return selfRagDollTime;
		}
		set
		{
			selfRagDollTime = ((!(value > 0f)) ? 0f : value);
		}
	}

	internal static event Action ProfileChanged = () =>
	{
	};

	public void test()
	{
		textureQuality = 9;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWriteEnum(dict, "level", ref level, isWrite);
		JSON.ReadWrite(dict, "shadowCascades", ref shadowCascades, isWrite);
		JSON.ReadWrite(dict, "pixelLightCount", ref pixelLightCount, isWrite);
		JSON.ReadWriteEnum(dict, "anisotropicFiltering", ref anisotropicFiltering, isWrite);
		JSON.ReadWrite(dict, "shadowDistance", ref shadowDistance, isWrite);
		JSON.ReadWrite(dict, "smallDistance", ref smallDistance, isWrite);
		JSON.ReadWrite(dict, "modelsLQ", ref modelsLQ, isWrite);
		JSON.ReadWrite(dict, "characterLQ", ref characterLQ, isWrite);
		JSON.ReadWrite(dict, "softParticles", ref softParticles, isWrite);
		JSON.ReadWrite(dict, "postEffects", ref postEffects, isWrite);
		if (isWrite && (textureQuality.Value > 3 || textureQuality.Value < 0))
		{
			textureQuality = 0;
		}
		Quality obj = (Quality)textureQuality.Value;
		JSON.ReadWriteEnum(dict, "textureQuality", ref obj, isWrite);
		textureQuality = (int)obj;
		if (!isWrite && (textureQuality.Value > 3 || textureQuality.Value < 0))
		{
			textureQuality = 0;
		}
		JSON.ReadWriteEnum(dict, "shadowQuality", ref shadowQuality, isWrite);
		JSON.ReadWriteEnum(dict, "physics", ref physics, isWrite);
		JSON.ReadWriteEnum(dict, "lighting", ref lighting, isWrite);
		JSON.ReadWrite(dict, "bShowingContractProgress", ref bShowingContractProgress, isWrite);
		JSON.ReadWrite(dict, "bAllwaysShowHP", ref bAllwaysShowHP, isWrite);
		JSON.ReadWrite(dict, "bAllwaysShowDef", ref bAllwaysShowDef, isWrite);
		JSON.ReadWrite(dict, "autorespawn", ref autorespawn, isWrite);
		JSON.ReadWrite(dict, "hideInterface", ref hideInterface, isWrite);
		JSON.ReadWrite(dict, "enableFullScreenInBattle", ref enableFullScreenInBattle, isWrite);
		JSON.ReadWrite(dict, "secondaryEquiped", ref secondaryEquiped, isWrite);
		JSON.ReadWrite(dict, "weatherEffects", ref weatherEffects, isWrite);
		JSON.ReadWrite(dict, "favorites", ref _favorites, isWrite);
		JSON.ReadWrite(dict, "bShowSimpleContractProgress", ref bShowSimpleContractProgress, isWrite);
		JSON.ReadWrite(dict, "bIsTurnOnMaxQueuedFrames", ref bMaxQueuedFrames, isWrite);
		JSON.ReadWrite(dict, "radioLoudness", ref radioLoudness, isWrite);
		JSON.ReadWrite(dict, "pro_kill_take_screen", ref pro_kill_take_screen, isWrite);
		JSON.ReadWrite(dict, "quad_kill_take_screen", ref quad_kill_take_screen, isWrite);
		JSON.ReadWrite(dict, "level_up_take_screen", ref level_up_take_screen, isWrite);
		JSON.ReadWrite(dict, "achievement_take_screen", ref achievement_take_screen, isWrite);
		if (bMaxQueuedFrames)
		{
			iMaxQueuedFrames = -1;
		}
		else
		{
			iMaxQueuedFrames = 0;
		}
		if (CVars.maxQueuedFrames != 0)
		{
			iMaxQueuedFrames = CVars.maxQueuedFrames;
		}
	}

	public void OnProfileChanged(bool checkQuality = false)
	{
		if (Peer.Dedicated)
		{
			return;
		}
		Audio.RefreshLoudness();
		if (QualitySettings.GetQualityLevel() != (int)level)
		{
			if (level != QualityLevelUser.Custom)
			{
				QualitySettings.SetQualityLevel((int)level);
			}
			else if (shadowQuality == SimpleQuality.high)
			{
				QualitySettings.SetQualityLevel(5);
			}
			else if (shadowQuality == SimpleQuality.average)
			{
				QualitySettings.SetQualityLevel(3);
			}
			else if (shadowQuality == SimpleQuality.low)
			{
				QualitySettings.SetQualityLevel(1);
			}
		}
		if (checkQuality)
		{
			if (textureQuality.Value > 3 || textureQuality.Value < 0)
			{
				QualitySettings.masterTextureLimit = 0;
				textureQuality.Value = 0;
			}
			else
			{
				QualitySettings.masterTextureLimit = textureQuality.Value;
			}
			if (QualitySettings.masterTextureLimit > 3 || QualitySettings.masterTextureLimit < 0)
			{
				Main.AddDatabaseRequest<HoneyPot>(new object[2]
				{
					"CE/Artmoney",
					ViolationType.CeArtmoney
				});
				CW.Port.App.targetFrameRate = 1;
			}
		}
		if (QualitySettings.maxQueuedFrames != iMaxQueuedFrames)
		{
			QualitySettings.maxQueuedFrames = iMaxQueuedFrames;
		}
		if (QualitySettings.pixelLightCount != pixelLightCount)
		{
			QualitySettings.pixelLightCount = pixelLightCount;
		}
		if (QualitySettings.shadowCascades != shadowCascades)
		{
			QualitySettings.shadowCascades = shadowCascades;
		}
		if (QualitySettings.shadowDistance != shadowDistance)
		{
			QualitySettings.shadowDistance = shadowDistance;
		}
		if ((bool)PrefabFactory.Sun)
		{
			LevelSettings.OnProfileChanged();
			SetLightingQuality();
			CameraListener.OnProfileChanged();
		}
		if ((bool)PrefabFactory.CurrentLevel)
		{
			AutoCustomLod[] array = (AutoCustomLod[])CW.Port.Object.FindObjectsOfType(typeof(AutoCustomLod));
			if (modelsLQ)
			{
				for (int i = 0; i < array.Length; i++)
				{
					array[i].ShowLQ();
				}
			}
			else
			{
				for (int j = 0; j < array.Length; j++)
				{
					array[j].Show();
				}
			}
		}
		MipmapCheck.Check();
		ProfileChanged();
	}

	public void SetLightingQuality()
	{
		if (lighting == Quality.low)
		{
			PrefabFactory.Sun.enabled = false;
			PrefabFactory.Sun.transform.FindChild("sunSecond").light.enabled = false;
			RenderSettings.ambientLight = SingletoneForm<LevelSettings>.Instance.ambientLightLQ2;
			if ((bool)PrefabFactory.Terrain)
			{
				PrefabFactory.Terrain.lightmapIndex = 255;
			}
			for (int i = 0; i < PrefabFactory.Renderers.Length; i++)
			{
				if (PrefabFactory.RenderersIndex[i] != -1)
				{
					PrefabFactory.Renderers[i].lightmapIndex = 255;
				}
			}
		}
		if (lighting == Quality.average)
		{
			ModelsLQ = true;
			PrefabFactory.Sun.enabled = false;
			PrefabFactory.Sun.transform.FindChild("sunSecond").light.enabled = false;
			RenderSettings.ambientLight = SingletoneForm<LevelSettings>.Instance.ambientLightLQ2;
			LightmapSettings.lightmapsMode = LightmapsMode.Single;
			if ((bool)PrefabFactory.Terrain)
			{
				PrefabFactory.Terrain.lightmapIndex = PrefabFactory.TerrainLightmapIndex;
			}
			for (int j = 0; j < PrefabFactory.Renderers.Length; j++)
			{
				if (PrefabFactory.RenderersIndex[j] != -1)
				{
					PrefabFactory.Renderers[j].lightmapIndex = PrefabFactory.RenderersIndex[j];
				}
			}
		}
		if (lighting == Quality.high)
		{
			LightmapSettings.lightmapsMode = SingletoneForm<LevelSettings>.Instance.lightmapsMode;
			if (LightmapSettings.lightmapsMode == LightmapsMode.Dual)
			{
				LightingQualityMax();
			}
			else
			{
				LightningQualityHight();
			}
		}
		if (lighting == Quality.max)
		{
			LightmapSettings.lightmapsMode = SingletoneForm<LevelSettings>.Instance.lightmapsMode;
			if (LightmapSettings.lightmapsMode == LightmapsMode.Dual)
			{
				LightningQualityHight();
			}
			else
			{
				LightingQualityMax();
			}
		}
	}

	private void LightningQualityHight()
	{
		ModelsLQ = true;
		PrefabFactory.Sun.enabled = true;
		PrefabFactory.Sun.transform.FindChild("sunSecond").light.enabled = false;
		RenderSettings.ambientLight = SingletoneForm<LevelSettings>.Instance.ambientLightLQ;
		if ((bool)PrefabFactory.Terrain)
		{
			PrefabFactory.Terrain.lightmapIndex = PrefabFactory.TerrainLightmapIndex;
		}
		LightmapSettings.lightmapsMode = SingletoneForm<LevelSettings>.Instance.lightmapsMode;
		for (int i = 0; i < PrefabFactory.Renderers.Length; i++)
		{
			if (PrefabFactory.RenderersIndex[i] != -1)
			{
				PrefabFactory.Renderers[i].lightmapIndex = PrefabFactory.RenderersIndex[i];
			}
		}
	}

	private void LightingQualityMax()
	{
		PrefabFactory.Sun.enabled = true;
		PrefabFactory.Sun.transform.FindChild("sunSecond").light.enabled = true;
		if ((bool)PrefabFactory.Terrain)
		{
			PrefabFactory.Terrain.lightmapIndex = 255;
		}
		for (int i = 0; i < PrefabFactory.Renderers.Length; i++)
		{
			if (PrefabFactory.RenderersIndex[i] != -1)
			{
				PrefabFactory.Renderers[i].lightmapIndex = 255;
			}
		}
	}

	public void OnLevelLoaded()
	{
		OnProfileChanged(checkQuality: true);
	}

	private void SetMax()
	{
		shadowCascades = 2;
		pixelLightCount = 8;
		shadowDistance = 50f;
		smallDistance = 80f;
		softParticles = true;
		postEffects = true;
		textureQuality.Value = 0;
		shadowQuality = SimpleQuality.average;
		lighting = Quality.max;
		physics = SimpleQuality.high;
		characterLQ = false;
		modelsLQ = false;
	}

	private void SetHigh()
	{
		shadowCascades = 2;
		pixelLightCount = 4;
		shadowDistance = 40f;
		smallDistance = 60f;
		postEffects = true;
		textureQuality.Value = 0;
		shadowQuality = SimpleQuality.average;
		lighting = Quality.max;
		physics = SimpleQuality.high;
		characterLQ = false;
		modelsLQ = false;
	}

	private void SetMiddle()
	{
		shadowCascades = 2;
		pixelLightCount = 3;
		shadowDistance = 30f;
		smallDistance = 45f;
		postEffects = true;
		textureQuality.Value = 0;
		shadowQuality = SimpleQuality.average;
		lighting = Quality.high;
		physics = SimpleQuality.average;
		characterLQ = false;
		modelsLQ = false;
	}

	private void SetLowMiddle()
	{
		shadowCascades = 2;
		pixelLightCount = 3;
		anisotropicFiltering = AnisotropicFiltering.Disable;
		shadowDistance = 20f;
		smallDistance = 35f;
		postEffects = false;
		textureQuality.Value = 1;
		shadowQuality = SimpleQuality.low;
		lighting = Quality.average;
		physics = SimpleQuality.average;
		characterLQ = true;
		modelsLQ = true;
	}

	private void SetLow()
	{
		shadowCascades = 2;
		pixelLightCount = 3;
		anisotropicFiltering = AnisotropicFiltering.Disable;
		shadowDistance = 10f;
		smallDistance = 35f;
		postEffects = false;
		textureQuality.Value = 1;
		shadowQuality = SimpleQuality.low;
		lighting = Quality.average;
		physics = SimpleQuality.low;
		characterLQ = true;
		modelsLQ = true;
	}

	private void SetVeryLow()
	{
		shadowCascades = 1;
		pixelLightCount = 2;
		anisotropicFiltering = AnisotropicFiltering.Disable;
		shadowDistance = 5f;
		smallDistance = 35f;
		postEffects = false;
		textureQuality.Value = 1;
		shadowQuality = SimpleQuality.low;
		lighting = Quality.low;
		physics = SimpleQuality.low;
		characterLQ = true;
		modelsLQ = true;
	}

	public static string SimpleQualityString(SimpleQuality quality)
	{
		return quality switch
		{
			SimpleQuality.low => Language.SettingsLow, 
			SimpleQuality.average => Language.SettingsMiddle, 
			SimpleQuality.high => Language.SettingsHigh, 
			_ => "xplode your mind", 
		};
	}

	public static string QualityString(Quality quality)
	{
		return quality switch
		{
			Quality.low => Language.SettingsLow, 
			Quality.average => Language.SettingsMiddle, 
			Quality.high => Language.SettingsHigh, 
			Quality.max => Language.SettingsMax, 
			_ => "shadows in your mind", 
		};
	}
}
