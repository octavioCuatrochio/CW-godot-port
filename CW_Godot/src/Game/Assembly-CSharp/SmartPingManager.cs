using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SmartPingManager : MonoBehaviour
{
	public static bool IPObtained = false;

	public static bool PingObtained = false;

	private static List<string> uniqueIP = new List<string>();

	private static Dictionary<string, PingSample> pingDict = new Dictionary<string, PingSample>();

	private static SmartPingManager mgr = null;

	private void Awake()
	{
		mgr = this;
	}

	public PingSample GetPing(string IP)
	{
		if (pingDict.TryGetValue(IP, out var value))
		{
			return value;
		}
		value = new PingSample();
		pingDict.Add(IP, value);
		CW.Port.Routine.Start(this, value.getPing(IP));
		return value;
	}

	public static void Refresh()
	{
		pingDict.Clear();
	}

	public static PingSample GetPing1(string IP)
	{
		return mgr.GetPing(IP);
	}
}
