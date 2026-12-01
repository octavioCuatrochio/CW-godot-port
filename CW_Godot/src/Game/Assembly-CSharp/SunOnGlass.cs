using System;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(Camera))]
[AddComponentMenu("Image Effects/SunOnGlass")]
[ExecuteInEditMode]
internal class SunOnGlass : MonoBehaviour
{
	[Serializable]
	internal class SunBack
	{
		public Transform Light;

		public Texture SunTexture;

		public Color SunColor;

		public float size = 100f;

		public Transform _trans;

		private Vector3 _position;

		public void Initialize(bool formEditor = false)
		{
			_trans = CreatePolygon();
			_trans.gameObject.hideFlags = HideFlags.DontSave;
			_trans.name = "SunSprite";
			_trans.rotation = Light.rotation;
			_position = Light.rotation * Vector3.back * 800f;
			_trans.position = _position;
			_trans.localScale = new Vector3(size, size, 0.1f);
			string contents = "Shader \"f2e8\" {Properties {_MainTex (\"Base\", 2D) = \"white\" {}}SubShader {Tags {\"Queue\" = \"Transparent\" } Fog { Mode Off } ZWrite Off  Blend One One Pass { SetTexture [_MainTex] {constantColor (" + SunColor.r * 1.3f + "," + SunColor.g * 1.3f + "," + SunColor.b * 1.3f + ",0)  combine constant * texture}}}} ";
			Material material = new Material(contents);
			material.hideFlags = HideFlags.HideAndDontSave;
			_trans.renderer.material = material;
			material.mainTexture = SunTexture;
		}

		public void UpdatePos(Vector3 camPos)
		{
			if (!(_trans == null))
			{
				_position = Light.rotation * Vector3.back * 800f;
				_trans.position = _position + camPos;
			}
		}

		public Transform GetSun()
		{
			return _trans;
		}

		public Transform CreatePolygon()
		{
			GameObject gameObject = new GameObject("SunBack", typeof(MeshFilter), typeof(MeshRenderer));
			gameObject.GetComponent<MeshFilter>().mesh = new Mesh
			{
				vertices = new Vector3[4]
				{
					new Vector3(0.5f, -0.5f),   // REWRITE 4.1b-2: literal Unity-local vertices, x mirrored (keeps the faces Unity's: mesh data is Godot-local)
					new Vector3(0.5f, 0.5f),
					new Vector3(-0.5f, -0.5f),
					new Vector3(-0.5f, 0.5f)
				},
				uv = new Vector2[4]
				{
					new Vector2(0f, 0f),
					new Vector2(0f, 1f),
					new Vector2(1f, 0f),
					new Vector2(1f, 1f)
				},
				triangles = new int[6] { 0, 2, 3, 3, 1, 0 }
			};
			return gameObject.transform;
		}
	}

	private static SunOnGlass _sunOnGlassInstance;

	private static SunShafts _sunShaftsInstance;

	public float Size = 1f;

	public Transform Sun;

	public Texture ScreenTexture;

	public Shader ScreenShader;

	public Shader VisibilityCheckerShader;

	public CustomLensFlare LensFlares;

	public SunBack SunBackGround;

	public Color SunColor;

	public AnimationCurve SunCurve;

	private bool _sunScratchesEnabled = true;

	private bool _lensFlaresEnabled = true;

	private bool _sunBackEnabled = true;

	private Texture _fallofTex;

	private Material _material;

	private Material _materialvc;

	private Camera _camera;

	private Transform _cameraTransform;

	private Texture2D _visibilityTexture;

	private RenderTexture _vc1;

	private RenderTexture _vc2;

	private Rect _oneRect;

	public static SunOnGlass SunOnGlassInstance
	{
		get
		{
			if (_sunOnGlassInstance == null)
			{
				_sunOnGlassInstance = (SunOnGlass)CW.Port.Object.FindObjectOfType(typeof(SunOnGlass));
			}
			return _sunOnGlassInstance;
		}
	}

	public static SunShafts SunShaftsInstance
	{
		get
		{
			if (_sunShaftsInstance == null)
			{
				_sunShaftsInstance = (SunShafts)CW.Port.Object.FindObjectOfType(typeof(SunShafts));
			}
			return _sunShaftsInstance;
		}
	}

	public int Settings
	{
		set
		{
			switch (value)
			{
			case 0:
				_sunScratchesEnabled = false;
				_lensFlaresEnabled = false;
				_sunBackEnabled = true;
				break;
			case 1:
				_sunScratchesEnabled = false;
				_lensFlaresEnabled = true;
				_sunBackEnabled = true;
				break;
			case 2:
				_sunScratchesEnabled = true;
				_lensFlaresEnabled = true;
				_sunBackEnabled = true;
				break;
			default:
				_sunScratchesEnabled = true;
				_lensFlaresEnabled = true;
				_sunBackEnabled = true;
				break;
			}
		}
	}

	public void Start()
	{
		_sunOnGlassInstance = this;
		if (ScreenShader == null)
		{
			CW.Port.Log.Info("Shader are not set up! Disabling effect.");
			enabled = false;
		}
		_camera = camera;
		_cameraTransform = _camera.transform;
		camera.depthTextureMode = DepthTextureMode.Depth;
		LensFlares.Initialize();
		_fallofTex = GetTexFromCurve(SunCurve);
	}

	private void Update()
	{
		if (_sunBackEnabled)
		{
			SunBackGround.UpdatePos(transform.position);
		}
	}

	private Material GetVisibilityCheckerMaterial()
	{
		if (_materialvc == null)
		{
			_materialvc = new Material(VisibilityCheckerShader);
			_materialvc.hideFlags = HideFlags.HideAndDontSave;
		}
		return _materialvc;
	}

	private Material GetMaterial()
	{
		if (_material == null)
		{
			_material = new Material(ScreenShader);
			_material.hideFlags = HideFlags.HideAndDontSave;
			_material.SetTexture("_ScreenTex", ScreenTexture);
			_material.SetTexture("_FallofTex", _fallofTex);
		}
		return _material;
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		if ((!_sunScratchesEnabled && !_lensFlaresEnabled) || !LightVisible(-Sun.forward, out var onScreen))
		{
			Graphics.Blit(source, destination);
			return;
		}
		Vector4 vector = new Vector4(onScreen.x, onScreen.y, (float)CW.Port.Display.width / (float)CW.Port.Display.height, Size);
		VisibilityChecker(source, destination, vector);
		if (_sunScratchesEnabled)
		{
			Material material = GetMaterial();
			Shader.SetGlobalColor("_SunColor", ColorCorrector(SunColor));
			material.SetVector("_SunPos", vector);
			Graphics.Blit(source, destination, material);
		}
		else
		{
			Graphics.Blit(source, destination);
		}
		if (_lensFlaresEnabled)
		{
			LensFlares.Draw(onScreen);
		}
	}

	private void OnDestroy()
	{
		if (SunBackGround != null && (bool)SunBackGround.GetSun())
		{
			CW.Port.Object.DestroyImmediate(SunBackGround.GetSun().gameObject);
		}
	}

	private void OnApplicationQuit()
	{
		CW.Port.Object.DestroyImmediate(SunBackGround.GetSun().gameObject);
	}

	private void VisibilityChecker(RenderTexture source, RenderTexture destination, Vector4 sunPos)
	{
		Material visibilityCheckerMaterial = GetVisibilityCheckerMaterial();
		visibilityCheckerMaterial.SetVector("_SunPos", sunPos);
		if (_vc1 == null)
		{
			_vc1 = new RenderTexture(4, 4, 0);
		}
		if (_vc2 == null)
		{
			_vc2 = new RenderTexture(1, 1, 0);
			Shader.SetGlobalTexture("_SunVisible", _vc2);
		}
		Graphics.Blit(source, destination, visibilityCheckerMaterial, 2);
		Graphics.Blit(destination, _vc1, visibilityCheckerMaterial, 0);
		Graphics.Blit(_vc1, _vc2, visibilityCheckerMaterial, 1);
	}

	private static Color ColorCorrector(Color color)
	{
		float num = 1f / ((color.r + color.g + color.b) / 3f);
		color.a = num - 1f;
		return color;
	}

	private bool LightVisible(Vector3 lightDirection, out Vector2 onScreen)
	{
		Vector3 position = _cameraTransform.position;
		Vector3 vector = _camera.WorldToViewportPoint(position + lightDirection);
		onScreen = vector;
		if (vector.z < 0f)
		{
			return false;
		}
		if (!LightVisibleOnScreen(vector))
		{
			return false;
		}
		return true;
	}

	private bool LightVisibleOnScreen(Vector2 lightPos)
	{
		if (lightPos.x < -0.2f)
		{
			return false;
		}
		if (lightPos.x > 1.2f)
		{
			return false;
		}
		if (lightPos.y < -0.2f)
		{
			return false;
		}
		if (lightPos.y > 1.2f)
		{
			return false;
		}
		return true;
	}

	public static Texture2D GetTexFromCurve(AnimationCurve curve, int width = 255)
	{
		Texture2D texture2D = new Texture2D(width, 1, TextureFormat.Alpha8, mipmap: false);
		texture2D.wrapMode = TextureWrapMode.Clamp;
		float num = 1f / (float)width;
		float num2 = 0f;
		for (int i = 0; i < width; i++)
		{
			float num3 = Godot.Mathf.Clamp(curve.Evaluate(num2), 0f, 1f);
			texture2D.SetPixel(i, 0, new Color(num3, num3, num3, num3));
			num2 += num;
		}
		texture2D.Apply();
		return texture2D;
	}

	public static void AddTo(GameObject obj)
	{
		Transform sun = null;
		CW.Port.Object[] array = CW.Port.Object.FindObjectsOfType(typeof(Light));
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i].name == "sun")
			{
				sun = ((Light)array[i]).transform;
				break;
			}
		}
		UnicMapSunlightCorrection(sun);
		LevelSettings instance = SingletoneForm<LevelSettings>.Instance;
		obj.camera.depthTextureMode = DepthTextureMode.Depth;
		SunOnGlass sunOnGlass = obj.AddComponent<SunOnGlass>();
		sunOnGlass.SunColor = instance.SunColor;
		sunOnGlass.Size = instance.SunScratchesIntensity;
		sunOnGlass.Sun = sun;
		sunOnGlass.ScreenTexture = StartData.sun.ScreenTexture;
		sunOnGlass.ScreenShader = StartData.sun.ScreenShader;
		sunOnGlass.VisibilityCheckerShader = StartData.sun.VisibilityCheckerShader;
		sunOnGlass.SunCurve = StartData.sun.SunCurve;
		sunOnGlass.LensFlares = StartData.sun.LensFlares;
		sunOnGlass.SunBackGround = new SunBack();
		sunOnGlass.SunBackGround.Light = sun;
		sunOnGlass.SunBackGround.SunTexture = StartData.sun.SunBackTexture;
		sunOnGlass.SunBackGround.SunColor = sunOnGlass.SunColor;
		sunOnGlass.SunBackGround.size = 200f;
		sunOnGlass.SunBackGround.Initialize();
		SunShafts sunShafts = obj.AddComponent<SunShafts>();
		sunShafts.resolution = SunShaftsResolution.Low;
		sunShafts.screenBlendMode = ShaftsScreenBlendMode.Screen;
		sunShafts.sunTransform = sunOnGlass.SunBackGround.GetSun();
		sunShafts.sunColor = StartData.sun.SunColor;
		sunShafts.maxRadius = instance.SunShaftsDensity;
		sunShafts.sunShaftBlurRadius = 3.5f;
		sunShafts.radialBlurIterations = 2;
		sunShafts.sunShaftIntensity = instance.SunShaftsIntensity;
		sunShafts.useSkyBoxAlpha = -30f;
		sunShafts.sunShaftsShader = StartData.sun.SunShaftsShader;
		sunShafts.simpleClearShader = StartData.sun.SunShaftsClearShader;
		sunShafts.CheckResources();
		if (!instance.SunLensFlares)
		{
			sunOnGlass.LensFlares.FlareMaterial = null;
		}
		sunShafts.sunTransform.renderer.enabled = instance.SunBackGroung;
		UnicMapSunSettings(sunOnGlass, sunShafts);
	}

	private static void UnicMapSunSettings(SunOnGlass sunOnGlass, SunShafts sunShafts)
	{
		switch (Peer.Info.MapName)
		{
		case "station":
			sunOnGlass.SunColor = Color.white;
			sunOnGlass.Size = 2f;
			sunOnGlass.LensFlares.FlareMaterial = null;
			sunShafts.sunColor = Color.white;
			sunShafts.sunTransform.renderer.enabled = false;
			sunShafts.sunShaftIntensity = 0.09f;
			sunShafts.sunShaftBlurRadius = 4.05f;
			sunShafts.useSkyBoxAlpha = -30f;
			sunShafts.maxRadius = 0.3f;
			break;
		case "evac":
			sunOnGlass.SunColor = new Color32(byte.MaxValue, 180, 145, 244);
			sunOnGlass.Size = 8f;
			sunShafts.sunColor = sunOnGlass.SunColor;
			sunShafts.sunShaftIntensity = 0.25f;
			sunShafts.sunShaftBlurRadius = 4f;
			sunShafts.useSkyBoxAlpha = -20f;
			sunShafts.maxRadius = 0.25f;
			break;
		case "bay7":
			sunOnGlass.SunColor = Color.white;
			sunOnGlass.Size = 1f;
			sunOnGlass.LensFlares.FlareMaterial = null;
			sunShafts.sunColor = Color.white;
			sunShafts.sunTransform.renderer.enabled = false;
			sunShafts.sunShaftIntensity = 0.04f;
			sunShafts.sunShaftBlurRadius = 4.05f;
			sunShafts.useSkyBoxAlpha = -30f;
			sunShafts.maxRadius = 0.3f;
			break;
		}
	}

	private static void UnicMapSunlightCorrection(Transform sun)
	{
		switch (Peer.Info.MapName)
		{
		case "station":
			sun.eulerAngles = new Vector3(37.5f, 272.3f);
			break;
		case "old_sawmill2":
			break;
		case "bay7":
			sun.eulerAngles = new Vector3(36.8f, 272f);
			break;
		}
	}

	public static void UpdateSettings()
	{
		SunOnGlass sunOnGlassInstance = SunOnGlassInstance;
		SunShafts sunShaftsInstance = SunShaftsInstance;
		if (Main.UserInfo.settings.graphics.PostEffects && Main.UserInfo.settings.graphics.Level != QualityLevelUser.VeryLow)
		{
			sunOnGlassInstance.enabled = true;
			sunShaftsInstance.enabled = true;
			sunOnGlassInstance.Settings = 2;
			if (Main.UserInfo.settings.graphics.LightingQ == Quality.high)
			{
				sunShaftsInstance.resolution = SunShaftsResolution.Normal;
			}
			else if (Main.UserInfo.settings.graphics.LightingQ == Quality.max)
			{
				sunShaftsInstance.resolution = SunShaftsResolution.Normal;
			}
			else
			{
				sunShaftsInstance.resolution = SunShaftsResolution.Low;
			}
		}
		else
		{
			sunOnGlassInstance.enabled = true;
			sunOnGlassInstance.Settings = ((Main.UserInfo.settings.graphics.Level != QualityLevelUser.VeryLow) ? 1 : 0);
			sunShaftsInstance.enabled = false;
		}
	}
}
