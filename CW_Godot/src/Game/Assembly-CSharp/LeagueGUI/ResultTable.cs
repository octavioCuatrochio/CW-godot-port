using System;
using System.Collections.Generic;
using ClanSystemGUI;
using LeagueSystem;

namespace LeagueGUI;

internal class ResultTable : IScrollListItem, IComparable
{
	private List<ResultBar> usecList = new List<ResultBar>();

	private List<ResultBar> bearList = new List<ResultBar>();

	private ResultTableHeader usecHeader;

	private ResultTableHeader bearHeader;

	private MatchJsonData matchData = new MatchJsonData();

	public float Width => 0f;

	public float Height => 0f;

	public ResultTable()
	{
	}

	public ResultTable(MatchJsonData matchData)
	{
		this.matchData = matchData;
		foreach (PlayerJsonData player in matchData.players)
		{
			if (player.team == 2)
			{
				usecList.Add(new ResultBar(new Player(player)));
			}
			if (player.team == 1)
			{
				bearList.Add(new ResultBar(new Player(player)));
			}
		}
		usecHeader = new ResultTableHeader(IsBear: false, ref matchData.usec_points, matchData.usec_points > matchData.bear_points);
		bearHeader = new ResultTableHeader(IsBear: true, ref matchData.bear_points, matchData.bear_points > matchData.usec_points);
	}

	public int CompareTo(object obj)
	{
		return 0;
	}

	public void DrawAt(float x, float y, int index)
	{
		usecHeader.DrawAt(x, y, index);
		for (int i = 0; i < usecList.Count; i++)
		{
			usecList[i].DrawAt(x, y + usecHeader.Height + usecList[0].Height * (float)i, index);
		}
		bearHeader.DrawAt(x, y + usecHeader.Height + (float)(usecList.Count * 27), index);
		for (int j = 0; j < bearList.Count; j++)
		{
			bearList[j].DrawAt(x, y + bearList[0].Height * (float)j + usecList[0].Height * (float)usecList.Count + usecHeader.Height * 2f, index);
		}
	}
}
