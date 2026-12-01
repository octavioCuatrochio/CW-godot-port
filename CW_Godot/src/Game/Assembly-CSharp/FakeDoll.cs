using CW.Port;
using CW.UI;

internal class FakeDoll : MonoBehaviour
{
	private const float MoveDelta = 4f;

	private const float TimeDelta = 4f;

	private float _step;

	private float _lerpTime;

	private Vector3 _initPosition;

	private Vector3 _startPosition;

	private Vector3 _endPosition;

	private void Start()
	{
		_lerpTime = Random.Range(0f, 4f);
		_initPosition = transform.position;
		_startPosition = transform.position;
		_endPosition = _initPosition + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
	}

	private void Update()
	{
		_step += CW.Port.GameTime.deltaTime;
		if (_step < _lerpTime)
		{
			transform.position = Vector3.Lerp(_startPosition, _endPosition, _step);
			return;
		}
		_lerpTime = Random.Range(0f, 4f);
		_step = 0f;
		_startPosition = transform.position;
		_endPosition = _initPosition + new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f));
	}
}
