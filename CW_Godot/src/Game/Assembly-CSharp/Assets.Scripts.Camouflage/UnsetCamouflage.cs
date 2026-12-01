using System.Collections.Generic;
using CW.Port;
using CW.UI;

namespace Assets.Scripts.Camouflage;

internal class UnsetCamouflage : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		object obj = Crypt.ResolveVariable(args, 0, 0);
		HtmlLayer.Request("adm.php?q=customization/player/camo/unset/" + obj, OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		CW.Port.Log.Info(text);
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
