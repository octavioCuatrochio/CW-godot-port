using System;
using System.Collections.Generic;
using Assets.Scripts.Game.Foundation;
using CW.Port;
using CW.UI;

internal class RouletteGetPrize : DatabaseEvent
{
	private static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

	private static int ConvertToTimestamp(DateTime value)
	{
		return (int)(value - Epoch).TotalSeconds;
	}

	public override void Initialize(params object[] args)
	{
		Console.print("Roll", Color.grey);
		HtmlLayer.Request("?action=spinRoulette", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text, string url)
	{
		if (string.IsNullOrEmpty(text))
		{
			Console.print(new Exception(text));
			FailedAction();
			return;
		}
		Dictionary<string, object> dictionary;
		try
		{
			dictionary = ArrayUtility.FromJSON(text, string.Empty);
		}
		catch (Exception ex)
		{
			if (Peer.Dedicated)
			{
				Console.print(ex.ToString());
				Console.print(text);
			}
			OnFail(new Exception(Language.DataBaseFailure));
			return;
		}
		if ((int)dictionary["result"] != 0)
		{
			Console.print("result is: " + (int)dictionary["result"], Color.red);
			OnFail(new Exception(Language.DataBaseFailure));
		}
		else
		{
			if (!dictionary.ContainsKey("index"))
			{
				return;
			}
			string text2 = (RouletteGUI.Result = dictionary["index"].ToString());
			if (text2.Contains("plusone"))
			{
				Main.UserInfo.WonAttempt = true;
			}
			if (text2.Contains("camo"))
			{
				string[] array = dictionary["index"].ToString().Split('-');
				int item = int.Parse(array[1]);
				int key = int.Parse(array[2]);
				if (Main.UserInfo.Mastering.WeaponsStats.ContainsKey(key))
				{
					Main.UserInfo.Mastering.WeaponsStats[key].Camouflages.Add(item);
				}
			}
			if (text2.Contains("cr"))
			{
				int num = Mathf.Max(Main.UserInfo.currentLevel, 1);
				Main.UserInfo.CR += Globals.I.RouletteInfo.amountCR[Convert.ToInt32(text2.Substring(3))] * num;
			}
			if (text2.Contains("gp"))
			{
				Main.UserInfo.GP += Globals.I.RouletteInfo.amountGP[Convert.ToInt32(text2.Substring(3))];
			}
			if (text2.Contains("mp"))
			{
				Main.UserInfo.Mastering.MasteringPoints += Globals.I.RouletteInfo.amountMP[Convert.ToInt32(text2.Substring(3))];
			}
			if (text2.Contains("sp"))
			{
				Main.UserInfo.SP += Globals.I.RouletteInfo.amountSP;
			}
			if (text2.Contains("gpdiscount"))
			{
				Main.UserInfo.PersonaBankDiscount = new PersonalBankDiscount();
			}
			if (text2.Contains("blackDivision"))
			{
				if (Globals.I.RouletteInfo.BDCurrency == 1)
				{
					Main.UserInfo.CR += Globals.I.RouletteInfo.amountBD;
				}
				if (Globals.I.RouletteInfo.BDCurrency == 2)
				{
					Main.UserInfo.GP += Globals.I.RouletteInfo.amountBD;
				}
			}
			if (text2.Contains("weapon"))
			{
				try
				{
					int num2 = Convert.ToInt32(text2.Substring(7));
					Main.UserInfo.weaponsStates[num2].Unlocked = true;
					Main.UserInfo.weaponsStates[num2].rentEnd = ConvertToTimestamp(DateTime.UtcNow) + Globals.I.RouletteInfo.WeaponRentTerm * 3600;
				}
				catch (Exception ex2)
				{
					CW.Port.Log.Info(ex2.ToString());
					CW.Port.Log.Info("On response: " + text);
				}
			}
			if (text2.Contains("skill"))
			{
				int num3 = Convert.ToInt32(dictionary["index"].ToString().Substring(6));
				Main.UserInfo.skillsInfos[num3].Unlocked = true;
				Main.UserInfo.skillsInfos[num3].rentEnd = ConvertToTimestamp(DateTime.UtcNow) + Globals.I.RouletteInfo.SkillRentTerm * 3600;
			}
			SuccessAction();
		}
	}

	protected override void OnFail(Exception e)
	{
		base.OnFail(e);
		FailedAction();
	}
}
