using System.Collections.Generic;

namespace CWSARequests;

internal class CWSAUpdateBalanceRequest : CWSARequest
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=getBalance", OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		base.OnResponse(text);
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.ContainsKey("gp"))
		{
			Main.UserInfo.GP = int.Parse(dictionary["gp"].ToString());
		}
		if (dictionary.ContainsKey("cr"))
		{
			Main.UserInfo.CR = int.Parse(dictionary["cr"].ToString());
		}
	}
}
