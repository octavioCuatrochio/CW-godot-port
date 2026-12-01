using System.Collections.Generic;

namespace Assets.Scripts.Camouflage;

internal class PurchaseCamouflage : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		string actions = "adm.php?q=customization/player/camo/buy/" + num;
		HtmlLayer.Request(actions, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		Dictionary<string, object> dictionary = ArrayUtility.FromJSON(text, string.Empty);
		if (dictionary.TryGetValue("result", out var value))
		{
			if ((int)value == 0)
			{
				SuccessAction();
			}
			else
			{
				FailedAction();
			}
		}
		else
		{
			FailedAction();
		}
		base.OnResponse(text);
	}
}
