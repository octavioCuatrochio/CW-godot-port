using CW.Port;
using CW.UI;

internal class CameraFakeDoll : MonoBehaviour
{
	private const float MoveDelta = 2f;

	private float _step;

	private float _lerpTime;

	private Vector3 _initPosition;

	private Vector3 _startPosition;

	private Vector3 _endPosition;

	private float _speed;

	private void Start()
	{
		_lerpTime = 2f;
		_initPosition = transform.localPosition;
		_startPosition = transform.localPosition;
		_endPosition = _initPosition + new Vector3(Random.Range(-2f, 2f), Random.Range(-2f, 2f), Random.Range(-2f, 2f));
		_speed = Random.Range(1f, 3f);
	}

	private void Update()
	{
		_step += _speed * CW.Port.GameTime.deltaTime;
		if (_step < _lerpTime)
		{
			transform.localPosition = Vector3.Lerp(_startPosition, _endPosition, _step);
			return;
		}
		_lerpTime = 2f;
		_step = 0f;
		_startPosition = transform.localPosition;
		_endPosition = _initPosition + new Vector3(Random.Range(-2f, 2f), Random.Range(-2f, 2f), Random.Range(-2f, 2f));
		_speed = Random.Range(1f, 3f);
	}
}
