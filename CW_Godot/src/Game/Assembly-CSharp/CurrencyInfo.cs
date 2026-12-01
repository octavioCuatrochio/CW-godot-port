using System.Collections.Generic;

internal class CurrencyInfo : Convertible
{
	public float[] PricesGp = new float[5];

	public float[] PricesCr = new float[4];

	public float[] AmounGp = new float[5];

	public float[] AmounCr = new float[5];

	public string CurrencyName = string.Empty;

	public string CurrencySymbol = string.Empty;

	public bool PrefixSymbol;

	public int MultiplierGp;

	public int MultiplierCr;

	public CurrencyInfo()
	{
		PricesGp[0] = 1f;
		PricesGp[1] = 2f;
		PricesGp[2] = 5f;
		PricesGp[3] = 10f;
		PricesGp[4] = 20f;
		PricesCr[0] = 1f;
		PricesCr[1] = 2f;
		PricesCr[2] = 5f;
		PricesCr[3] = 10f;
		AmounGp[0] = 3f;
		AmounGp[1] = 8f;
		AmounGp[2] = 20f;
		AmounGp[3] = 55f;
		AmounGp[4] = 135f;
		AmounCr[0] = 12f;
		AmounCr[1] = 30f;
		AmounCr[2] = 90f;
		AmounCr[3] = 240f;
		CurrencyName = "USD";
		CurrencySymbol = "$";
		PrefixSymbol = true;
		MultiplierGp = 10;
		MultiplierCr = 1000;
	}

	public void ParsePrices(Dictionary<string, object> dict)
	{
		int num = 0;
		PricesGp = new float[((Dictionary<string, object>)dict["gp"]).Count];
		foreach (KeyValuePair<string, object> item in (Dictionary<string, object>)dict["gp"])
		{
			float.TryParse(item.Value.ToString(), out PricesGp[num]);
			float.TryParse(item.Key, out AmounGp[num]);
			num++;
		}
		num = 0;
		PricesCr = new float[((Dictionary<string, object>)dict["cr"]).Count];
		foreach (KeyValuePair<string, object> item2 in (Dictionary<string, object>)dict["cr"])
		{
			float.TryParse(item2.Value.ToString(), out PricesCr[num]);
			float.TryParse(item2.Key, out AmounCr[num]);
			num++;
		}
	}

	public void ParseMultipliers(Dictionary<string, object> dict)
	{
		MultiplierGp = (int)dict["gp"];
		MultiplierCr = (int)dict["cr"];
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "name", ref CurrencyName, isWrite);
		JSON.ReadWrite(dict, "symbol", ref CurrencySymbol, isWrite);
		JSON.ReadWrite(dict, "pre", ref PrefixSymbol, isWrite);
	}
}
