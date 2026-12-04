using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/KillsGUI")]
internal class KillsGUI : Form
{
	/// still read by RadarGUI (IMGUI); the native kill feed has its own copy in ui/KillsGUI.tscn
	public Texture2D[] killMethods;

	public AnimationCurve showKillCurve;

	public AnimationCurve whiteToRedCurve;

	private List<KillData> kills = new List<KillData>();

	/// drawn by the native kill feed (ui/KillsGUI.tscn, CW.UI.KillsView)
	internal List<KillData> Kills => kills;

	[Obfuscation(Exclude = true)]
	public void AddBeef(object obj)
	{
		object[] array = (object[])obj;
		KillData killData = new KillData();
		killData.headShot = (bool)array[3];
		if ((int)array[2] == 123)
		{
			killData.self = true;
		}
		else
		{
			killData.method = (Weapons)(int)array[2];
		}
		killData.beef = (string)array[4];
		killData.beefColor = (string)array[5];
		killData.killer = (string)array[0];
		killData.killerColor = (string)array[1];
		killData.isBearBeef = (bool)array[7];
		killData.isBearKiller = (bool)array[6];
		killData.LifeTime = (CW.Port.GameTime.realtimeSinceStartup);
		kills.Add(killData);
		if (kills.Count > 5)
		{
			kills.RemoveAt(0);
		}
	}

	public override void MainInitialize()
	{
		Clear();
		isUpdating = true;
		base.MainInitialize();
	}

	public override void OnConnected()
	{
		isRendering = true;
		Clear();
	}

	public override void OnDisconnect()
	{
		isRendering = false;
		Clear();
	}

	public override void Clear()
	{
		kills = new List<KillData>();
	}

	public override void Register()
	{
		EventFactory.Register("AddBeef", this);
	}

	public override void OnUpdate()
	{
		if (Main.IsGameLoaded)
		{
		}
	}
}
