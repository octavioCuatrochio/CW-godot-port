using System.Collections.Generic;

internal class RouletteInfo : Convertible
{
	public bool Enabled;

	public int AttemptCost;

	public int amountSP;

	public int[] amountGP;

	public int[] amountCR;

	public int[] amountMP;

	public int BDCurrency;

	public int amountBD;

	public int WeaponRentTerm;

	public int SkillRentTerm;

	public Dictionary<string, object> d;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "enabled", ref Enabled, isWrite);
		JSON.ReadWrite(dict, "attemptCost", ref AttemptCost, isWrite);
		Dictionary<string, object> dictionary = (Dictionary<string, object>)dict["rent"];
		Dictionary<string, object> dictionary2 = (Dictionary<string, object>)dict["bonus"];
		SkillRentTerm = (int)dictionary["skill"];
		WeaponRentTerm = (int)dictionary["weapon"];
		BDCurrency = (int)dict["blackDivisionCurrency"];
		if (dictionary2.TryGetValue("cr", out var value))
		{
			InitBonusArray(ref amountCR, value);
		}
		if (dictionary2.TryGetValue("gp", out value))
		{
			InitBonusArray(ref amountGP, value);
		}
		if (dictionary2.TryGetValue("mp", out value))
		{
			InitBonusArray(ref amountMP, value);
		}
		else
		{
			amountMP = new int[2];
		}
		if (dictionary2.TryGetValue("sp", out value))
		{
			InitBonus(ref amountSP, value);
		}
		if (dictionary2.TryGetValue("blackDivision", out value))
		{
			InitBonus(ref amountBD, value);
		}
	}

	private void InitBonus(ref int bonus, object obj)
	{
		if (obj is object[] array)
		{
			for (int i = 0; i < array.Length; i++)
			{
				bonus = (int)(array[i] as Dictionary<string, object>)["amount"];
			}
		}
	}

	private void InitBonusArray(ref int[] arr, object obj)
	{
		if (obj is object[] array)
		{
			arr = new int[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				arr[i] = (int)(array[i] as Dictionary<string, object>)["amount"];
			}
		}
	}
}
