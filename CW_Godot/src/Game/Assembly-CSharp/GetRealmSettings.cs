using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Events/GetRealmSettings")]
internal class GetRealmSettings : DatabaseEvent
{
	public override void Initialize(params object[] args)
	{
		SetRealmSettings("--standalone");
	}

	[Obfuscation(Exclude = true)]
	public void SetRealmSettings(string message)
	{
		if (SingletoneComponent<SplashController>.Instance == null)
		{
			SingletoneComponent<Main>.Instance.ParseCommandLineArgs(message);
			SingletoneComponent<Main>.Instance.Init();
		}
		else
		{
			SingletoneComponent<SplashController>.Instance.ParseCommandLineArgs(message);
			CW.Port.Routine.Start(this, SingletoneComponent<SplashController>.Instance.OnGetRealmSettingsFinished());
		}
	}
}
