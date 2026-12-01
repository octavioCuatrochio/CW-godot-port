using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/GUI/LoginGUI")]
internal class LoginGUI : MonoBehaviour, CW.UI.INativeDraw
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private delegate void CurrentGUI();

	private delegate void ModalGUI();

	public static bool Login = true;

	private string _username;

	private string _password;

	private CurrentGUI _pCurrentGUI;

	private ModalGUI _pModalGUI;

	public int Width => 800;

	public int Height => 600;

	private void Awake()
	{
		CW.Port.Log.Info("Awake Login splash!");
		_pCurrentGUI = LoginScreen;
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (_pCurrentGUI != null)
		{
			_pCurrentGUI();
		}
		if (_pModalGUI != null)
		{
			_pModalGUI();
		}
	}

	private void LoginScreen()
	{
		ui.Layout.BeginVertical("box");
		ui.Layout.Button("push me");
		ui.Layout.Button("or me!");
		ui.Layout.Button("or me!");
		ui.Layout.Button("or me!");
		ui.Layout.EndVertical();
	}

	private void RegisterScreen()
	{
	}

	private void CodeAttempt()
	{
	}
}
