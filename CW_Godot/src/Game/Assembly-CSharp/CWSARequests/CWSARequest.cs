using System.Collections.Generic;

namespace CWSARequests;

internal class CWSARequest : DatabaseEvent
{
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
