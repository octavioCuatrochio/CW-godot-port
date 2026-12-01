using System;
using CW.Port;
using CW.UI;

internal class Binocular : MonoBehaviour, CW.UI.INativeDraw
{
	public static bool UnLocked;

	public float Speed = 1f;

	public float[] Vals;

	private GUIMaskTex _mask;

	private BinocularHighLighting _highLighting;

	private StateSwitcher _switcher;

	private GUIScreenTex _flash;

	private int _layerMask;

	private bool _on;

	private int _i;

	private float _targetFov;

	private float _fov;

	private float _currentMultiplicity;

	private float _sensitivity = 1f;

	private Camera _camera;

	private float baseTangent;

	public static Binocular Instance { get; private set; }

	public static bool Exist => Instance != null;

	public static bool HighLight
	{
		get
		{
			return Instance._highLighting.Enable;
		}
		set
		{
			Instance._highLighting.Enable = value;
		}
	}

	public float FOV => (!_on) ? 60f : _fov;

	public bool On => _on;

	private void Awake()
	{
		Instance = this;
		enabled = false;
		_on = false;
		_mask = new GUIMaskTex(MainGUI.Instance.binoculars);
		_highLighting = new BinocularHighLighting();
		Vals = new float[4] { 1.5f, 2f, 4f, 8f };
		_switcher = new StateSwitcher();
		_switcher.SwitchingOn = StartData.binocular.blackFlashGoingToOn;
		_switcher.SwitchingOff = StartData.binocular.blackFlashGoingToOff;
		_switcher.AddCase(StartData.binocular.GoingToOnTimeMax, () =>
		{
			Switch(on: true);
		}, switchingOn: true);
		_switcher.AddCase(StartData.binocular.GoingToOffTimeMax, () =>
		{
			Switch(on: false);
		}, switchingOn: false);
		_flash = new GUIScreenTex(TexUtils.GetTexture(1, 1, Color.black));
		_layerMask = StartData.binocular.LayerMask.value;
	}

	private void Start()
	{
		_camera = camera;
		baseTangent = Godot.Mathf.Tan(_camera.fieldOfView * ((float)Math.PI / 180f));
		OnActivate();
	}

	private void OnActivate()
	{
		if (!(_camera == null))
		{
			_currentMultiplicity = Vals[0];
			_fov = (_targetFov = MultiplicityToFov(_currentMultiplicity));
			SetSensitivity();
		}
	}

	private void Update()
	{
		_highLighting.Update();
		_switcher.Process(CW.Port.GameTime.deltaTime);
		if (!_on)
		{
			return;
		}
		if (CW.Port.GameInput.GetMouseButtonDown(1))
		{
			_highLighting.Start(1.5f);
		}
		if (CW.Port.GameInput.GetMouseButtonUp(1))
		{
			_highLighting.Stop();
		}
		float axisRaw = CW.Port.GameInput.GetAxisRaw("Mouse ScrollWheel");
		if (axisRaw != 0f)
		{
			_i += (int)(axisRaw * 10f);
			if (_i < 0)
			{
				_i = 0;
			}
			else if (_i >= Vals.Length)
			{
				_i = Vals.Length - 1;
			}
			_currentMultiplicity = Vals[_i];
			_targetFov = MultiplicityToFov(_currentMultiplicity);
			SetSensitivity();
		}
		if (_targetFov != _fov)
		{
			float num = _targetFov - _fov;
			bool flag = num < 0f;
			float num2 = Speed * CW.Port.GameTime.deltaTime * _fov;
			if (num2 < ((!flag) ? num : (0f - num)))
			{
				_fov += ((!flag) ? num2 : (0f - num2));
			}
			else
			{
				_fov = _targetFov;
			}
		}
		_highLighting.DistanceText = GetDistance(_camera);
		_highLighting.MultiplicityText = $"{FovToMultiplicity(_fov):0.0}X";
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (_switcher.InProcess)
		{
			_flash.Draw(_switcher.Value);
		}
		if (_on)
		{
			_mask.Draw();
			_highLighting.Draw();
		}
	}

	private float MultiplicityToFov(float multiplicity)
	{
		return 57.29578f * Godot.Mathf.Atan(baseTangent / multiplicity);
	}

	private float FovToMultiplicity(float fov)
	{
		return baseTangent / Godot.Mathf.Tan(fov * ((float)Math.PI / 180f));
	}

	private void SetSensitivity()
	{
		_sensitivity = 1f / _currentMultiplicity;
	}

	public static float GetSensitivity()
	{
		return Instance._sensitivity;
	}

	private string GetDistance(Camera camera)
	{
		Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
		if (Physics.Raycast(ray, out var hitInfo, 1000f, _layerMask))
		{
			float distance = hitInfo.distance;
			return string.Format((!(distance > 20f)) ? "{0:0.0}M" : "{0:0}M", distance);
		}
		return "Infinity";
	}

	public static Binocular AddTo(GameObject gameObject)
	{
		Binocular[] array = (Binocular[])CW.Port.Object.FindObjectsOfType(typeof(Binocular));
		Binocular[] array2 = array;
		foreach (Binocular obj in array2)
		{
			CW.Port.Object.Destroy(obj);
		}
		return gameObject.AddComponent<Binocular>();
	}

	private void Switch(bool on)
	{
		_on = on;
		if (on)
		{
			OnActivate();
		}
	}

	public static void StartSwitch(bool on)
	{
		if (!(Instance == null) && !Instance._switcher.InProcess)
		{
			if (on)
			{
				Instance.enabled = true;
			}
			if (Instance._switcher.Switch(on))
			{
				Audio2DPlayer.Play((!on) ? StartData.binocular.SwitchOff : StartData.binocular.SwitchOn);
			}
		}
	}

	public static void ForceSwitchOff()
	{
		if (!(Instance == null))
		{
			Instance._switcher.ForceSwitch(on: false);
			Instance.Switch(on: false);
		}
	}
}
