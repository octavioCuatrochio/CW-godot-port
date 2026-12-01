using CW.Port;
using CW.UI;

internal class ActionCamera : MonoBehaviour
{
	public bool Enable = true;

	public AnimationCurve jumpCameraRotate = new AnimationCurve();

	public AnimationCurve jumpCameraTranslate = new AnimationCurve();

	public AnimationCurve sitCameraRotate = new AnimationCurve();

	public AnimationCurve sitCameraTranslate = new AnimationCurve();

	private void Start()
	{
	}

	private void Update()
	{
		if (Enable)
		{
			if (CW.Port.GameInput.GetKey(KeyCode.Keypad5))
			{
			}
			if (CW.Port.GameInput.GetKey(KeyCode.Keypad2))
			{
				MonoBehaviour.print("On sit");
				transform.Translate(0f, 0f, 0f);
				transform.Rotate(0f, 0f, sitCameraRotate.Evaluate(CW.Port.GameTime.time));
			}
			if (CW.Port.GameInput.GetKey(KeyCode.Keypad8))
			{
				MonoBehaviour.print("On jump");
				transform.Translate(0f, 0f, 0f);
				transform.Rotate(jumpCameraRotate.Evaluate(CW.Port.GameTime.time), 0f, 0f);
			}
		}
	}
}
