using System;

namespace LeagueSystem;

[Serializable]
internal class LeaguePlayerResult
{
	public int Rank;

	public int Level;

	public int Class;

	public string Nick = "Player";

	public int LP;

	public int Wins;

	public int Loses;

	public int Leaves;

	public int Exp;

	public int Kills;

	public int Deaths;

	public int Assists;

	public float KD;

	public int HeadShots;

	public int LongShots;

	public int GrenadeKills;

	public int KnifeKills;

	public int UserID = 1234;
}
