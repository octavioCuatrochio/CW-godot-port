using System.Collections.Generic;

internal class ClanTransactionData : Convertible
{
	public int Amount;

	public int Currency;

	public string Date = string.Empty;

	public string Nickname = string.Empty;

	public string Firstname = string.Empty;

	public string Lastname = string.Empty;

	public int Level;

	private int exp;

	public ClanTransactionData()
	{
	}

	public ClanTransactionData(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	private int GetPlayerLevel(float exp)
	{
		for (int i = 0; i < Globals.I.expTable.Length; i++)
		{
			if (exp < (float)Globals.I.expTable[i])
			{
				return i - 1;
			}
		}
		return Globals.I.expTable.Length - 1;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "amount", ref Amount, isWrite);
		JSON.ReadWrite(dict, "currency", ref Currency, isWrite);
		JSON.ReadWrite(dict, "date", ref Date, isWrite);
		JSON.ReadWrite(dict, "user_name", ref Nickname, isWrite);
		JSON.ReadWrite(dict, "first_name", ref Firstname, isWrite);
		JSON.ReadWrite(dict, "last_name", ref Lastname, isWrite);
		JSON.ReadWrite(dict, "curr_xp", ref exp, isWrite);
		if (!isWrite)
		{
			Level = GetPlayerLevel(exp);
		}
	}
}
