using System.Collections.Generic;

internal class ClanSystemData
{
	public int ongoing_race;

	public string race_end = string.Empty;

	public ShortClanInfo[] clanShortInfoList = new ShortClanInfo[0];

	public DetailClanInfo SelectedClanInfo = new DetailClanInfo();

	public ClanMemberInfo[] clanMemberList = new ClanMemberInfo[0];

	public ClanRequestInfo[] clanRequestList = new ClanRequestInfo[0];

	public ClanTransactionData[] clanTransactionList = new ClanTransactionData[0];

	public void ParseClanInfo(Dictionary<string, object>[] dict)
	{
		clanShortInfoList = new ShortClanInfo[dict.Length];
		for (int i = 0; i < dict.Length; i++)
		{
			clanShortInfoList[i] = new ShortClanInfo(dict[i]);
		}
	}

	public void ParseDetailClanInfo(Dictionary<string, object> dict)
	{
		SelectedClanInfo = new DetailClanInfo(dict);
	}

	public void ParseClanMemberList(Dictionary<string, object>[] dict)
	{
		clanMemberList = new ClanMemberInfo[dict.Length];
		for (int i = 0; i < dict.Length; i++)
		{
			clanMemberList[i] = new ClanMemberInfo(dict[i]);
		}
	}

	public void ParseRequestList(Dictionary<string, object>[] dict)
	{
		if (dict.Length != 0)
		{
			clanRequestList = new ClanRequestInfo[dict.Length];
			for (int i = 0; i < dict.Length; i++)
			{
				clanRequestList[i] = new ClanRequestInfo(dict[i]);
			}
		}
	}

	public void ParseClanTransaction(Dictionary<string, object>[] dict)
	{
		if (dict.Length != 0)
		{
			clanTransactionList = new ClanTransactionData[dict.Length];
			for (int i = 0; i < dict.Length; i++)
			{
				clanTransactionList[i] = new ClanTransactionData(dict[i]);
			}
		}
	}
}
