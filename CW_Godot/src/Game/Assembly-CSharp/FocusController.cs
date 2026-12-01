using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/FocusController")]
internal class FocusController : DatabaseEvent
{
	public bool isBlured => false;

	[Obfuscation(Exclude = true)]
	public void OnBlur(string cmd)
	{
		Audio.Disable();
	}

	[Obfuscation(Exclude = true)]
	public void OnFocus(string cmd)
	{
		Audio.Enable();
	}
}
