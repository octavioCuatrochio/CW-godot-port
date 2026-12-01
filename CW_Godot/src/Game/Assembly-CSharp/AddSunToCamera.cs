using CW.Port;
using CW.UI;

[ExecuteInEditMode]
internal class AddSunToCamera : MonoBehaviour
{
	public Transform Sun;

	private GameObject _cameraObject;

	private Camera _camera;

	private SunOnGlass _sunOnGlass;

	private SunShafts _sunShafts;

	public LevelSettings LevelSettings;

	private Transform _sunSprite;

	private Color _savedSunColor;

	private float _savedSunScratchesIntensity;

	private float _savedSunShaftsIntensity;

	private float _savedSunShaftsDensity;

	private bool _savedSunLensFlares;

	private bool _savedSunBackGroung;

	private void OnEnable()
	{
		CW.Port.Log.Error("WARNING!!! AddSunToCamera in build!!!");
		if (!(camera == null))
		{
			_cameraObject = base.gameObject;
			GameObject gameObject = GameObject.Find("SunSprite");
			while (gameObject != null)
			{
				Object.DestroyImmediate(gameObject);
				gameObject = GameObject.Find("SunSprite");
			}
			Object.DestroyImmediate(_cameraObject.GetComponent<SunOnGlass>());
			Object.DestroyImmediate(_cameraObject.GetComponent<SunShafts>());
			_camera = _cameraObject.camera;
			_camera.cullingMask |= 1280;
			_camera.nearClipPlane = 0.03f;
			_camera.depthTextureMode = DepthTextureMode.Depth;
			if (Sun == null)
			{
				Sun = GameObject.Find("sun").transform;
			}
			LevelSettings = SingletoneForm<LevelSettings>.Instance;
			SaveChanges(LevelSettings);
			UpdateSunOnGlass(LevelSettings);
			UpdateSunShafts(LevelSettings);
		}
	}

	private void UpdateSunOnGlass(LevelSettings levelSettings)
	{
		if (_sunOnGlass == null || _sunOnGlass.gameObject == null)
		{
			_sunOnGlass = _cameraObject.GetComponent<SunOnGlass>() ?? _cameraObject.AddComponent<SunOnGlass>();
		}
		_sunOnGlass.SunColor = levelSettings.SunColor;
		_sunOnGlass.Size = levelSettings.SunScratchesIntensity;
		_sunOnGlass.Sun = Sun;
		_sunOnGlass.ScreenTexture = StartData.sun.ScreenTexture;
		_sunOnGlass.ScreenShader = StartData.sun.ScreenShader;
		_sunOnGlass.VisibilityCheckerShader = StartData.sun.VisibilityCheckerShader;
		_sunOnGlass.SunCurve = StartData.sun.SunCurve;
		_sunOnGlass.LensFlares = StartData.sun.LensFlares;
		if (_sunSprite == null)
		{
			GameObject gameObject = GameObject.Find("SunSprite");
			if (gameObject != null)
			{
				_sunSprite = gameObject.transform;
			}
		}
		if (_sunSprite != null)
		{
			Object.DestroyImmediate(_sunSprite.gameObject);
		}
		_sunOnGlass.SunBackGround = new SunOnGlass.SunBack();
		_sunOnGlass.SunBackGround.Light = Sun;
		_sunOnGlass.SunBackGround.SunTexture = StartData.sun.SunBackTexture;
		_sunOnGlass.SunBackGround.SunColor = _sunOnGlass.SunColor;
		_sunOnGlass.SunBackGround.size = 200f;
		_sunOnGlass.SunBackGround.Initialize(formEditor: true);
		_sunOnGlass.Start();
		_sunSprite = _sunOnGlass.SunBackGround.GetSun();
	}

	private void UpdateSunShafts(LevelSettings levelSettings)
	{
		if (_sunShafts == null || _sunShafts.gameObject == null)
		{
			_sunShafts = _cameraObject.GetComponent<SunShafts>() ?? _cameraObject.AddComponent<SunShafts>();
		}
		_sunShafts.resolution = SunShaftsResolution.Low;
		_sunShafts.screenBlendMode = ShaftsScreenBlendMode.Screen;
		_sunShafts.sunTransform = _sunSprite;
		_sunShafts.sunColor = StartData.sun.SunColor;
		_sunShafts.maxRadius = levelSettings.SunShaftsDensity;
		_sunShafts.sunShaftBlurRadius = 3.5f;
		_sunShafts.radialBlurIterations = 2;
		_sunShafts.sunShaftIntensity = levelSettings.SunShaftsIntensity;
		_sunShafts.useSkyBoxAlpha = -30f;
		_sunShafts.sunShaftsShader = StartData.sun.SunShaftsShader;
		_sunShafts.simpleClearShader = StartData.sun.SunShaftsClearShader;
		_sunShafts.CheckResources();
		if (!levelSettings.SunLensFlares)
		{
			_sunOnGlass.LensFlares.FlareMaterial = null;
		}
	}

	private bool SettingsChanged(LevelSettings levelSettings)
	{
		if (levelSettings.SunColor != _savedSunColor)
		{
			return true;
		}
		if (levelSettings.SunScratchesIntensity != _savedSunScratchesIntensity)
		{
			return true;
		}
		if (levelSettings.SunShaftsIntensity != _savedSunShaftsIntensity)
		{
			return true;
		}
		if (levelSettings.SunShaftsDensity != _savedSunShaftsDensity)
		{
			return true;
		}
		if (levelSettings.SunLensFlares != _savedSunLensFlares)
		{
			return true;
		}
		if (levelSettings.SunBackGroung != _savedSunBackGroung)
		{
			return true;
		}
		return false;
	}

	private void SaveChanges(LevelSettings levelSettings)
	{
		_savedSunColor = levelSettings.SunColor;
		_savedSunScratchesIntensity = levelSettings.SunScratchesIntensity;
		_savedSunShaftsIntensity = levelSettings.SunShaftsIntensity;
		_savedSunShaftsDensity = levelSettings.SunShaftsDensity;
		_savedSunLensFlares = levelSettings.SunLensFlares;
		_savedSunBackGroung = levelSettings.SunBackGroung;
	}

	private void Update()
	{
	}
}
