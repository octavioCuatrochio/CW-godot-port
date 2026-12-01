using CW.Port;
using CW.UI;
using cygwin_x32;

internal class NetEmulation : MonoBehaviour
{
	public static bool Enabled;

	private bool _isJoinedGame;

	private bool _antiCheatStarted;

	private void Awake()
	{
		CygWin32L.Instance.OnJsonDataFalse += () =>
		{
			HtmlLayer.Cookies.Clear();
			Main.AddDatabaseRequest<InitUser>(new object[1] { true });
		};
	}

	private void Update()
	{
		if (Enabled)
		{
			CygWin32L.Instance.EmuHost = CVars.n_protocol + WWWUtil.databaseWWW;
			CygWin32L.Instance.SystemInfo = HtmlLayer.Cookies;
			CygWin32L.Instance.UserId = Main.UserInfo.userID;
			if (!_antiCheatStarted)
			{
				// the shipped client never started the anti-cheat (nothing calls Init); the port does, so the checks
				// and the packet counter it puts in the state stream are live. CW_AC selects the mode.
				_antiCheatStarted = true;
				CygWin32L.Instance.Init(this);
			}
			if (Main.IsGameLoaded && !_isJoinedGame)
			{
				_isJoinedGame = !_isJoinedGame;
				CygWin32L.Instance.EmulateUniCon(Main.HostInfo.OnlineInfo());
			}
			if (!Main.IsGameLoaded && _isJoinedGame)
			{
				_isJoinedGame = !_isJoinedGame;
				CygWin32L.Instance.EmulateUniCon();
			}
		}
	}
}
