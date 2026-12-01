using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/Ban")]
internal class Ban : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		int num2 = (int)Crypt.ResolveVariable(args, 0, 1);
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 2);
		if (num2 < 0)
		{
			num2 = -1;
		}
		string obj = text.Trim();
		Dictionary<string, object> dict = new Dictionary<string, object>();
		JSON.ReadWrite(dict, "reason", ref obj, isWrite: true);
		string data = ArrayUtility.ToJSON(dict);
		HtmlLayer.SendCompressed("?action=ban&user_id=" + num + "&hours=" + num2, data, OnResponse);
	}

	protected override void OnResponse(string text)
	{
		Console.print(text);
	}
}
