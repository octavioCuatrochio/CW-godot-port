using CW.Port;
using CW.UI;

[ExecuteInEditMode]
public class RainFollow : MonoBehaviour
{
	[SerializeField]
	private float _offset = 10f;

	private Transform _target;

	private Transform _transform;

	public void Init(Transform target)
	{
		_transform = GetComponent<Transform>();
		_target = target;
	}

	private void Update()
	{
		if (!(_target == null))
		{
			_transform.position = _target.position + new Vector3(0f, _offset, 0f);
		}
	}
}
