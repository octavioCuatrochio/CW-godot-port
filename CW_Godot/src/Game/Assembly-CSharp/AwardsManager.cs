using System;
using System.Collections;
using System.Collections.Generic;
using CarrierGUINamespace;
using JsonFx.Json;
using CW.Port;
using CW.UI;

internal class AwardsManager
{
	public Texture2D[] SeasonAwards;

	public int[] AwardPlaces;

	private AwardInfo[] _awards;

	internal AwardsManager()
	{
		HtmlLayer.Request("adm.php?q=setting/getAwards", (string text, string url) =>
		{
			if (!(JsonReader.Deserialize(text) is Dictionary<string, object>[] array))
			{
				CW.Port.Log.Error("cant parse awards data");
			}
			else
			{
				_awards = new AwardInfo[array.Length];
				for (int i = 0; i < array.Length; i++)
				{
					_awards[i] = new AwardInfo(array[i]);
				}
				SetSeasonAwards();
			}
		}, (Exception exception, string url) =>
		{
			CW.Port.Log.Error("Error downloading award icons");
		}, string.Empty, string.Empty);
	}

	internal Texture2D GetAwardIconByPlace(int place, bool hc)
	{
		int awardIndex = GetAwardIndex(place, hc);
		if (SeasonAwards == null || awardIndex < 0)
		{
			return null;
		}
		return SeasonAwards[awardIndex];
	}

	private int GetAwardIndex(int place, bool hc)
	{
		if (AwardPlaces == null)
		{
			return -1;
		}
		int num = (hc ? AwardPlaces.Length : 0);
		if (place == 1)
		{
			return num;
		}
		num++;
		int num2 = 0;
		while (num2 < AwardPlaces.Length - 1)
		{
			if (place > AwardPlaces[num2] && place <= AwardPlaces[num2 + 1])
			{
				return num;
			}
			num2++;
			num++;
		}
		return -1;
	}

	private void SetSeasonAwards()
	{
		HtmlLayer.Request("adm.php?q=setting/getSeasonAwardsPath", OnSeasonAwardsDataLoaded, (Exception exception, string url) =>
		{
			CW.Port.Log.Error("Error downloading season award urls");
		}, string.Empty, string.Empty);
	}

	private void OnSeasonAwardsDataLoaded(string text, string url)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		string[] array = dictionary["urls"] as string[];
		AwardPlaces = dictionary["places"] as int[];
		if (array == null || AwardPlaces == null || 2 * AwardPlaces.Length != array.Length)
		{
			CW.Port.Log.Error("Wrong awards data format");
			return;
		}
		SeasonAwards = new Texture2D[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			string url2 = array[i];
			CoroutineRunner.RunCoroutine(DownloadSeasonAwardIcon(url2, i));
		}
	}

	private async CW.Port.Routine DownloadSeasonAwardIcon(string url, int index)
	{
		CW.Port.WebRequest www = new CW.Port.WebRequest(url);
		await www;
		SeasonAwards[index] = www.texture;
	}

	internal void SetEarnedAwards(ScrollableLine awardScroll, OverviewInfo info)
	{
		awardScroll.ClearContainer();
		foreach (KeyValuePair<string, int[]> award in info.Awards)
		{
			CoroutineRunner.RunCoroutine(SetEarnedAwardCoroutine(award, awardScroll));
		}
	}

	private async CW.Port.Routine SetEarnedAwardCoroutine(KeyValuePair<string, int[]> awardData, ScrollableLine awardScroll)
	{
		while (_awards == null)
		{
			await CW.Port.Wait.EndOfFrame;
		}
		int awardIndex = int.Parse(awardData.Key);
		if (awardIndex >= _awards.Length)
		{
			CW.Port.Log.Error("award index is out of range");
			return;
		}
		AwardInfo award = _awards[awardIndex];
		if (award.Icon == null)
		{
			CW.Port.WebRequest www = new CW.Port.WebRequest(award.Url);
			await www;
			award.Icon = www.texture;
		}
		for (int i = 0; i < awardData.Value.Length; i++)
		{
			int hintIndex = awardData.Value[i];
			awardScroll.SetImage(new ButtonContainer(hint: award.AwardsByLanguage[hintIndex], texture: award.Icon));
		}
	}
}
