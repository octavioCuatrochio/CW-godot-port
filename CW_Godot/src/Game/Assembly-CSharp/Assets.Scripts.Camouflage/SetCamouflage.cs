using System.Collections.Generic;

namespace Assets.Scripts.Camouflage;

internal class SetCamouflage : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		object obj = Crypt.ResolveVariable(args, 0, 0);
		object obj2 = Crypt.ResolveVariable(args, 0, 1);
		string actions = string.Concat("adm.php?q=customization/player/camo/set/", obj, "/", obj2);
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
