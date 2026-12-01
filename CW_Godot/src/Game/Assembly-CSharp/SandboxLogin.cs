using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/SandboxLogin")]
internal class SandboxLogin : Login
{
	public override void Initialize(params object[] args)
	{
		string str = (string)Crypt.ResolveVariable(args, string.Empty, 0);
		if (!LoadProfile.splashScreenOn)
		{
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Login, Language.CWMainLoading, Language.CWMainLoginDesc, PopupState.progress, isError: false, Closable: false, string.Empty, string.Empty));
		}
		Console.print("Login", Color.grey);
		OnResponse(str);
	}
}
