using System.Collections.Generic;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/SBan")]
internal class SBan : Ban
{
	public override void Initialize(params object[] args)
	{
		int num = (int)Crypt.ResolveVariable(args, 0, 0);
		int num2 = (int)Crypt.ResolveVariable(args, 0, 1);
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 2);
		Dictionary<string, object> dict = new Dictionary<string, object>();
		string obj = text.Trim();
		JSON.ReadWrite(dict, "reason", ref obj, isWrite: true);
		string data = ArrayUtility.ToJSON(dict);
		HtmlLayer.SendCompressed("?action=ban&social_id=" + num + "&hours=" + num2, data);
	}
}
