using System.Collections;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true)]
public class RainController : Form
{
	[SerializeField]
	private GameObject _rainColliderPrefab;

	[SerializeField]
	private float _minDistortion;

	[SerializeField]
	private float _maxDistortion = 0.05f;

	[SerializeField]
	private GameObject _rainEffects;

	[SerializeField]
	public AudioSource _indorAudio;

	[SerializeField]
	public AudioSource _outdorAudio;

	[SerializeField]
	public float _maxAudioVolume = 0.5f;

	[SerializeField]
	public AnimationCurve _fadeCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

	[SerializeField]
	public float _transitionTime = 2f;

	private ScreenWater _screenWater;

	private float _timer;

	private int _indoor = -1;

	private GameObject _rainCollider;

	private GameObject _rainFollow;

	public void Init(Transform camTransform)
	{
		if (_rainCollider != null || _rainFollow != null)
		{
			return;
		}
		_rainCollider = Object.Instantiate(_rainColliderPrefab) as GameObject;
		if (_rainCollider == null)
		{
			enabled = false;
			return;
		}
		_rainFollow = Object.Instantiate(_rainEffects) as GameObject;
		if (_rainFollow == null)
		{
			enabled = false;
			return;
		}
		_rainFollow.GetComponent<RainFollow>().Init(camTransform);
		_rainCollider.transform.parent = camTransform;
		_rainCollider.transform.localPosition = Vector3.zero;
		_rainCollider.transform.localEulerAngles = Vector3.zero;
		RainCollider component = _rainCollider.GetComponent<RainCollider>();
		component.OnEnter += () =>
		{
			_indoor = 1;
		};
		component.OnExit += () =>
		{
			_indoor = -1;
		};
		_screenWater = camTransform.GetComponent<ScreenWater>();
		_indorAudio.Play();
		_outdorAudio.Play();
		if (_screenWater != null)
		{
			CW.Port.Routine.Start(this, EnableScreenWater());
		}
	}

	private async CW.Port.Routine EnableScreenWater()
	{
		await CW.Port.Wait.Seconds(0.99f);
		if (_screenWater != null)
		{
			_screenWater.enabled = true;
		}
	}

	private void Update()
	{
		if (!(_screenWater == null))
		{
			if (_rainCollider != null)
			{
				_rainCollider.SetActive(value: true);
			}
			float num = CW.Port.GameTime.deltaTime / _transitionTime;
			_timer = Mathf.Clamp01(_timer + num * (float)_indoor);
			float num2 = _fadeCurve.Evaluate(_timer);
			_screenWater.Intens = Mathf.Lerp(_maxDistortion, _minDistortion, num2);
			_indorAudio.volume = Mathf.Lerp(0f, _maxAudioVolume * Main.UserInfo.settings.soundLoudness, num2);
			_outdorAudio.volume = Mathf.Lerp(0f, _maxAudioVolume * Main.UserInfo.settings.soundLoudness, 1f - num2);
		}
	}

	public override void OnLevelUnloaded()
	{
		if (_rainFollow != null)
		{
			Object.Destroy(_rainFollow);
		}
		base.OnLevelUnloaded();
	}
}
