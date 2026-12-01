using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class StartData : MonoBehaviour
{
	[Serializable]
	internal class ThermalVision
	{
		public AnimationCurve blackFlashGoingToOn;

		public AnimationCurve blackFlashGoingToOff;

		public AnimationCurve HighlightImpulse;

		public AudioClip SwitchOn;

		public AudioClip SwitchOff;

		public Texture mask;

		public Shader ThermalShaderW;
	}

	[Serializable]
	internal class Shaders
	{
		public Texture noise;

		public Shader Tonemapper2;

		public Shader Noise;
	}

	[Serializable]
	internal class Binocular
	{
		public Texture2D Reticle;

		public AnimationCurve blackFlashGoingToOn;

		public AnimationCurve blackFlashGoingToOff;

		public float GoingToOnTimeMax;

		public float GoingToOffTimeMax;

		public AudioClip SwitchOn;

		public AudioClip SwitchOff;

		public LayerMask LayerMask;
	}

	[Serializable]
	internal class Sun
	{
		public Color SunColor;

		public Texture ScreenTexture;

		public Shader ScreenShader;

		public Shader VisibilityCheckerShader;

		public CustomLensFlare LensFlares;

		public Texture SunBackTexture;

		public AnimationCurve SunCurve;

		public Shader SunShaftsShader;

		public Shader SunShaftsClearShader;
	}

	[Serializable]
	internal class WeaponShaders
	{
		[Serializable]
		internal class ReplaceShader
		{
			public Shader Shader;

			public string Name;
		}

		internal class Replace
		{
			private static Transform _camera;

			private static float _startZScale = 0.664f;

			private static float _lastWeaponAspect = -1f;

			public void Init()
			{
				_camera = SunOnGlass.SunOnGlassInstance.transform;
				GameObject armsRoot = GameObject.Find("Arms_root");
				if (armsRoot == null)   // hands not attached yet at spawn: ClientNetPlayer calls this again 1 s later
				{
					return;
				}
				Transform transform = armsRoot.transform;
				weaponShaders.ReplaceInWeapons(transform.gameObject);
				Camera[] componentsInChildren = transform.gameObject.GetComponentsInChildren<Camera>();
				if (componentsInChildren == null || componentsInChildren.Length == 0)
				{
					return;
				}
				Camera[] array = componentsInChildren;
				foreach (Camera camera in array)
				{
					if (camera.name == "optic_camera" && SingletoneForm<LevelSettings>.Instance.ModOpticCameraNearClipPlane != 0f)
					{
						camera.near = SingletoneForm<LevelSettings>.Instance.ModOpticCameraNearClipPlane;
					}
					else
					{
						camera.near = 0.02f;
					}
				}
			}

			public static void SetWeaponAspect(float weaponAspect)
			{
				if (_lastWeaponAspect != weaponAspect)
				{
					Shader.SetGlobalVector("_WeaponScale", new Vector4(1f, 1f, weaponAspect, 1f));
					_lastWeaponAspect = weaponAspect;
				}
			}

			public static Vector3 ModifyVec(Vector3 vec)
			{
				vec = _camera.InverseTransformPoint(vec);
				vec.z *= _lastWeaponAspect;
				vec = _camera.TransformPoint(vec);
				return vec;
			}
		}

		public ReplaceShader[] Shaders;

		public ReplaceShader[] ShadersInvert;

		private static Dictionary<string, Shader> _shaders;

		private static Dictionary<string, Shader> _invertShaders;

		private void shadersCheck()
		{
			if (_shaders == null)
			{
				_shaders = new Dictionary<string, Shader>();
				ReplaceShader[] shaders = Shaders;
				foreach (ReplaceShader replaceShader in shaders)
				{
					_shaders.Add(replaceShader.Name, replaceShader.Shader);
				}
				_invertShaders = new Dictionary<string, Shader>();
				ReplaceShader[] shadersInvert = ShadersInvert;
				foreach (ReplaceShader replaceShader2 in shadersInvert)
				{
					_invertShaders.Add(replaceShader2.Name, replaceShader2.Shader);
				}
			}
		}

		private void ReplaceInWeapons(GameObject obj)
		{
			if (obj == null)
			{
				CW.Port.Log.Error("ReplaceInWeapons: obj = null");
				return;
			}
			shadersCheck();
			Renderer[] componentsInChildren = obj.GetComponentsInChildren<Renderer>(includeInactive: true);
			Renderer[] array = componentsInChildren;
			foreach (Renderer renderer in array)
			{
				renderer.castShadows = false;
				Material[] materials = renderer.materials;
				Material[] array2 = materials;
				foreach (Material material in array2)
				{
					if (_shaders.TryGetValue(material.shader.name, out var value))
					{
						material.shader = value;
					}
					else if (!material.shader.name.EndsWith("W"))
					{
						CW.Port.Log.Info("ReplaceInWeapons: shader " + material.shader.name + " not replaced");
					}
				}
			}
		}

		private void ReplaceInArms(GameObject obj)
		{
			if (obj == null)
			{
				return;
			}
			shadersCheck();
			Renderer renderer = obj.renderer;
			renderer.castShadows = false;
			Material[] materials = renderer.materials;
			Material[] array = materials;
			foreach (Material material in array)
			{
				if (_shaders.TryGetValue(material.shader.name, out var value))
				{
					material.shader = value;
				}
				else if (material.shader.name[material.shader.name.Length - 1] != 'W')
				{
					CW.Port.Log.Info("give oleg next line\n" + material.shader.name);
				}
			}
		}

		public void ReplaceEntity(GameObject obj)
		{
			ReplaceInWeapons(obj);
		}

		public void ReplaceEntityInvert(GameObject obj)
		{
			if (obj == null)
			{
				return;
			}
			shadersCheck();
			Renderer[] componentsInChildren = obj.GetComponentsInChildren<Renderer>(includeInactive: true);
			Renderer[] array = componentsInChildren;
			foreach (Renderer renderer in array)
			{
				renderer.castShadows = false;
				Material[] materials = renderer.materials;
				Material[] array2 = materials;
				foreach (Material material in array2)
				{
					if (_invertShaders.TryGetValue(material.shader.name, out var value))
					{
						material.shader = value;
					}
				}
			}
		}
	}

	private static StartData _instance;

	private LinkedList<Material> mats;

	public ThermalVision _thermalVision;

	public Shaders _shaders;

	public Binocular _binocular;

	public Sun _sun;

	public WeaponShaders _weaponShaders;

	public Shader[] ShitCode;

	public static StartData Instance
	{
		get
		{
			if (_instance == null)
			{
				_instance = (StartData)CW.Port.Object.FindObjectOfType(typeof(StartData));
			}
			return _instance;
		}
	}

	public static ThermalVision thermalVision => Instance._thermalVision;

	public static Shaders shaders => Instance._shaders;

	public static Binocular binocular => Instance._binocular;

	public static Sun sun => Instance._sun;

	public static WeaponShaders weaponShaders => Instance._weaponShaders;

	public static event Action UpdateForStatic = () =>
	{
	};

	private void Awake()
	{
		_instance = this;
		UtilsScreen.Check();
		Shader.SetGlobalFloat("_Snow", 2f);
		Shader.SetGlobalFloat("_SnowFalling", 0f);
	}

	private bool Empty()
	{
		return true;
	}

	private void Update()
	{
		UtilsScreen.Check();
		UpdateForStatic();
	}
}
