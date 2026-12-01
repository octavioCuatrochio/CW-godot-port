using System;
using System.Collections.Generic;

[Serializable]
internal class Transaction : Convertible
{
	public int currency;

	public int amount;

	public string date;

	public string comment;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "currency", ref currency, isWrite);
		JSON.ReadWrite(dict, "amount", ref amount, isWrite);
		JSON.ReadWrite(dict, "comment", ref comment, isWrite);
		JSON.ReadWrite(dict, "date", ref date, isWrite);
	}
}
