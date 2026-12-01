using System.Collections;
using CW.Port;
using CW.UI;

internal class PingSample
{
	private Ping ping;

	public int Ping = 999;

	private static bool done = true;

	public async CW.Port.Routine getPing(string IP)
	{
		while (!done)
		{
			await CW.Port.Wait.Seconds(0.01f);
		}
		if (ping == null)
		{
			ping = new Ping(IP);
		}
		while (!ping.isDone)
		{
			await CW.Port.Wait.Seconds(0.01f);
		}
		await CW.Port.Wait.Seconds(0.01f);
		done = ping.isDone;
		Ping = ping.time;
		ping.DestroyPing();
	}
}
