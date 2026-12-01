using System.Collections;
using CW.Port;
using CW.UI;

internal class StandaloneKeepalive
{
	public delegate CW.Port.Routine StartDelegate(CW.Port.Routine routine);

	private const float KEEPALIVE_INTERVAL = 300f;

	private StartDelegate _startCoroutine;

	private static StandaloneKeepalive _instance;

	public static StandaloneKeepalive Instance
	{
		get
		{
			if (_instance == null)
			{
				_instance = new StandaloneKeepalive();
			}
			return _instance;
		}
	}

	public void Init(StartDelegate startCoroutine)
	{
		_startCoroutine = startCoroutine;
		_startCoroutine(Instance.KeepAlive());
	}

	private async CW.Port.Routine KeepAlive()
	{
		await CW.Port.Wait.Seconds(45f);
		while (true)
		{
			Main.AddDatabaseRequest<StandaloneKeepaliveRequest>(new object[0]);
			await CW.Port.Wait.Seconds(300f);
		}
	}
}
