using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/DBLog")]
internal class DBLog : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		string text = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		string text2 = (string)Crypt.ResolveVariable(args, string.Empty, 1);
		HtmlLayer.ExceptionRequest("error_log.php?action=" + text + "&user_id=" + (int)Crypt.ResolveVariable(args, IDUtil.NoID, 2), OnResponse, OnFail, "error_msg=" + text2, "error_msg=" + CW.Port.WebRequest.EscapeURL(text2));
	}

	protected override void OnResponse(string text)
	{
		Console.print(text);
	}
}
