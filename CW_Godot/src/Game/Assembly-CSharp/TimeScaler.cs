using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Components/TimeScaler")]
internal class TimeScaler : MonoBehaviour
{
	public float StartScale = 1f;

	public void Awake()
	{
		CW.Port.GameTime.timeScale = StartScale;
	}

	public void Update()
	{
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad1))
		{
			CW.Port.GameTime.timeScale = 1f;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad2))
		{
			CW.Port.GameTime.timeScale = 0.5f;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad3))
		{
			CW.Port.GameTime.timeScale = 0.1f;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad4))
		{
			CW.Port.GameTime.timeScale = 0.05f;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad5))
		{
			CW.Port.GameTime.timeScale = 0.01f;
		}
		if (CW.Port.GameInput.GetKeyDown(KeyCode.Keypad0))
		{
			CW.Port.GameTime.timeScale = 1E-08f;
		}
	}
}
