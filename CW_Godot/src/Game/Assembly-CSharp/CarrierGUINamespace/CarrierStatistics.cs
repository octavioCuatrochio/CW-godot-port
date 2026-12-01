using CW.Port;
using CW.UI;

namespace CarrierGUINamespace;

internal class CarrierStatistics
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private OverviewInfo info;

	public CarrierStatistics(OverviewInfo info)
	{
		this.info = info;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		ui.DrawTexture(new Rect(663f, 55f, CarrierGUI.I.statsScrollbarBg.width, CarrierGUI.I.statsScrollbarBg.height), CarrierGUI.I.statsScrollbarBg);
		DrawStatisticBar(Language.CarrOnlineTime, info.userStats.timeOnlineStr, CarrierGUI.I.stats[1], 0f, 0f, separateString: false);
		DrawStatisticBar(Language.CarrHardcoreTime, info.userStats.timeHardcoreStr, CarrierGUI.I.stats[2], 0f, 30f, separateString: false);
		DrawStatisticBar(Language.CarrWins, info.winCount, CarrierGUI.I.stats[3], 0f, 60f);
		DrawStatisticBar(Language.CarrLoose, info.lossCount, CarrierGUI.I.stats[4], 0f, 90f);
		DrawStatisticBar(Language.CarrDamage, info.userStats.totalDamage, CarrierGUI.I.stats[5], 0f, 120f);
		DrawStatisticBar(Language.CarrUsedBullets, info.userStats.totalAmmo, CarrierGUI.I.stats[6], 0f, 150f);
		DrawStatisticBar(Language.CarrHeadShots, info.userStats.headShots, CarrierGUI.I.stats[7], 0f, 180f);
		DrawStatisticBar(Language.CarrDoubleHeadShots, info.userStats.doubleHeadShots, CarrierGUI.I.stats[8], 0f, 210f);
		DrawStatisticBar(Language.CarrLongHeadShots, info.userStats.longShots, CarrierGUI.I.stats[9], 0f, 240f);
		DrawStatisticBar(Language.CarrDoubleKills, info.userStats.doubleKills, CarrierGUI.I.stats[10], 0f, 270f);
		DrawStatisticBar(Language.CarrTripleKills, info.userStats.tripleKills, CarrierGUI.I.stats[11], 0f, 300f);
		DrawStatisticBar("RAGEKILLS", info.userStats.rageKills, CarrierGUI.I.stats[12], 0f, 330f);
		DrawStatisticBar("STORMKILLS", info.userStats.stormKills, CarrierGUI.I.stats[13], 0f, 360f);
		DrawStatisticBar("PROKILLS", info.userStats.proKills, CarrierGUI.I.stats[14], 0f, 390f);
		DrawStatisticBar(Language.CarrAssists, info.userStats.assists, CarrierGUI.I.stats[15], 0f, 420f);
		DrawStatisticBar(Language.CarrCreditSpend, info.userStats.creditsSpent, CarrierGUI.I.stats[16], 320f, 0f);
		DrawStatisticBar(Language.CarrWTaskOpened, info.WtaskOpenedCount, CarrierGUI.I.stats[17], 320f, 30f);
		DrawStatisticBar(Language.CarrAchievingGetted, AchievementsEngine.OpenedCount(info), CarrierGUI.I.stats[18], 320f, 60f);
		DrawStatisticBar(Language.CarrArmstreakGetted, info.userStats.armstreaksEarned, CarrierGUI.I.stats[19], 320f, 90f);
		DrawStatisticBar(Language.CarrSupportCaused, info.userStats.armstreaksUsed, CarrierGUI.I.stats[20], 320f, 120f);
		DrawStatisticBar(Language.CarrKnifeKill, info.userStats.knifeKills, CarrierGUI.I.stats[21], 320f, 150f);
		DrawStatisticBar(Language.CarrGrenadeKill, info.userStats.grenadeKills, CarrierGUI.I.stats[22], 320f, 180f);
		DrawStatisticBar(Language.CarrTeammateKill, info.userStats.teamKills, CarrierGUI.I.stats[23], 320f, 210f);
		DrawStatisticBar(Language.CarrSuicides, info.userStats.suicides, CarrierGUI.I.stats[24], 320f, 240f);
		DrawStatisticBar(Language.CarrBEARKills, info.userStats.bearKills, CarrierGUI.I.stats[25], 320f, 270f);
		DrawStatisticBar(Language.CarrUsecKills, info.userStats.usecKills, CarrierGUI.I.stats[26], 320f, 300f);
		DrawStatisticBar(Language.CarrFavoriteWeapon, (info.userStats.favGun != -1) ? info.weaponsStates[info.userStats.favGun].CurrentWeapon.ShortName : Language.No, CarrierGUI.I.stats[27], 320f, 330f, separateString: false);
		DrawStatisticBar(Language.CarrTotalAccuracy, (float)info.userStats.totalHits / ((float)info.userStats.totalAmmo + 0.1f) * 100f + "%", CarrierGUI.I.stats[29], 320f, 360f, separateString: false);
		DrawStatisticBar(Language.CarrMatchesCompleted, info.userStats.matchesEnded, CarrierGUI.I.stats[3], 320f, 390f);
	}

	private void DrawStatisticBar(string description, object amount, Texture2D t, float x, float y, bool separateString = true)
	{
		ui.DrawTexture(new Rect(25f + x, 60f + y, CarrierGUI.I.stats[0].width, CarrierGUI.I.stats[0].height), CarrierGUI.I.stats[0]);
		ui.DrawTexture(new Rect(25f + x, 60f + y, t.width, t.height), t);
		ui.TextLabel(new Rect(60f + x, 60f + y, 200f, 28f), description, 16, "#cccccc", TextAnchor.MiddleLeft);
		ui.TextLabel(new Rect(238f + x, 60f + y, 100f, 28f), (!separateString) ? amount.ToString() : Helpers.SeparateNumericString(amount.ToString()), 16, "#cccccc", TextAnchor.MiddleCenter);
	}
}
