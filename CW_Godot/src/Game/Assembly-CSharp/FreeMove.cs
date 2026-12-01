using CW.Port;
using CW.UI;

internal class FreeMove : MonoBehaviour
{
	private Vector3 _originPosition = default;

	private Quaternion _originalRotation = default;

	private Vector3 _deltaRotation = default;

	public float SensitivityY = 5f;

	public float MoveSpeed = 0.01f;

	private void Start()
	{
		_originPosition = transform.position;
		_originalRotation = transform.localRotation;
		CW.Port.Display.lockCursor = true;
	}

	private void Update()
	{
		float num = CW.Port.GameInput.GetAxis("Mouse X") * SensitivityY;
		float num2 = (0f - CW.Port.GameInput.GetAxis("Mouse Y")) * SensitivityY;
		float axis = CW.Port.GameInput.GetAxis("Vertical");
		float axis2 = CW.Port.GameInput.GetAxis("Mouse ScrollWheel");
		if (Godot.Mathf.Abs(axis2) > 0.001f)
		{
			MoveSpeed += axis2;
		}
		if (Godot.Mathf.Abs(num) > 0.001f || Godot.Mathf.Abs(num2) > 0.001f)
		{
			Vector3 localEulerAngles = transform.localEulerAngles;
			localEulerAngles.z = 0f;
			localEulerAngles.x += num2;
			localEulerAngles.y += num;
			localEulerAngles.y = ClampAngle(localEulerAngles.y);
			localEulerAngles.x = ClampAngle(localEulerAngles.x);
			transform.localEulerAngles = localEulerAngles;
		}
		if (Godot.Mathf.Abs(axis) > 0.001f)
		{
			transform.Translate(Vector3.forward * MoveSpeed * axis);
		}
	}

	public static float ClampAngle(float angle)
	{
		if (angle < -360f)
		{
			angle += 360f;
		}
		if (angle > 360f)
		{
			angle -= 360f;
		}
		return angle;
	}
}
