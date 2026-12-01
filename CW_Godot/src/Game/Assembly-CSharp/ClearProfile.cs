using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/ClearProfile")]
internal class ClearProfile : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		HtmlLayer.Request("?action=clearProfile&user_id=" + (int)Crypt.ResolveVariable(args, 0, 0), OnResponse, OnFail, string.Empty, string.Empty);
	}

	protected override void OnResponse(string text)
	{
		Console.print(text);
	}
}
