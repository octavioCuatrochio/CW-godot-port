using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class GameModeInfo : Convertible
{
	public float expCoef;

	public float incomeCoef;

	private Dictionary<Realms, float> _expCoefs;

	public float matchRoundTime;

	public float roundPreparingTime = 6f;

	public float matchResultTime = 30f;

	public int matchNeededPoints;

	public int matchNeededKills;

	public int matchNeededTeamKills;

	public bool isBearPlacement;

	public float beaconPlacing;

	public float beaconDePlacing;

	public float beaconTimer;

	public int farmCountermeasuresDepth;

	public int playersRequiredForExp;

	public int playersRequiredForTasks;

	public int LeagueMatchNeededTeamKills;

	public int LeagueMatchNeededPoints;

	public float GetExpCoefByRealm(Realms realm)
	{
		return (_expCoefs != null) ? _expCoefs[realm] : expCoef;
	}

	public void Convert(Dictionary<string, object> dict, bool set)
	{
		ConvertCoefsDict(dict, ref _expCoefs);
		JSON.ReadWrite(dict, "expCoef", ref expCoef, set);
		JSON.ReadWrite(dict, "incomeCoef", ref incomeCoef, set);
		JSON.ReadWrite(dict, "matchRoundTime", ref matchRoundTime, set);
		JSON.ReadWrite(dict, "roundPreparingTime", ref roundPreparingTime, set);
		JSON.ReadWrite(dict, "matchResultTime", ref matchResultTime, set);
		JSON.ReadWrite(dict, "matchNeededPoints", ref matchNeededPoints, set);
		JSON.ReadWrite(dict, "matchNeededKills", ref matchNeededKills, set);
		JSON.ReadWrite(dict, "matchNeededTeamKills", ref matchNeededTeamKills, set);
		JSON.ReadWrite(dict, "isBearPlacement", ref isBearPlacement, set);
		JSON.ReadWrite(dict, "beaconPlacing", ref beaconPlacing, set);
		JSON.ReadWrite(dict, "beaconDePlacing", ref beaconDePlacing, set);
		JSON.ReadWrite(dict, "beaconTimer", ref beaconTimer, set);
		JSON.ReadWrite(dict, "farmCountermeasuresDepth", ref farmCountermeasuresDepth, set);
		JSON.ReadWrite(dict, "playersRequiredForExp", ref playersRequiredForExp, set);
		JSON.ReadWrite(dict, "playersRequiredForTasks", ref playersRequiredForTasks, set);
		JSON.ReadWrite(dict, "LeagueMatchNeededTeamKills", ref LeagueMatchNeededTeamKills, set);
		JSON.ReadWrite(dict, "LeagueMatchNeededPoints", ref LeagueMatchNeededPoints, set);
	}

	private void ConvertCoefsDict(Dictionary<string, object> dict, ref Dictionary<Realms, float> dictToConvert)
	{
		try
		{
			if (!dict.TryGetValue("expCoefs", out var value) || !(value is Dictionary<string, object> dictionary))
			{
				return;
			}
			dictToConvert = new Dictionary<Realms, float>();
			foreach (KeyValuePair<string, object> item in dictionary)
			{
				Realms key = (Realms)(int)Enum.Parse(typeof(Realms), item.Key);
				float value2 = ((!(item.Value is int)) ? ((float)item.Value) : ((float)(int)item.Value));
				dictToConvert.Add(key, value2);
			}
		}
		catch (Exception)
		{
			dictToConvert = null;
			CW.Port.Log.Error("Can't convert dict");
		}
	}
}
