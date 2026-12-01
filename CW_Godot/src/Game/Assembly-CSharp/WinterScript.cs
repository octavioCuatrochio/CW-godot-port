using System.Collections;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class WinterScript : MonoBehaviour
{
	public class AudioLerper
	{
		private AudioClip _sourceClip;

		private float[] _data;

		private float[] _sourceData;

		private float[] _addData;

		private int _length;

		public AudioLerper(AudioClip sourceClip, float[] addData)
		{
			if (sourceClip == null)
			{
				CW.Port.Log.Info("sourceClip is null");
			}
			if (addData == null)
			{
				CW.Port.Log.Info("addData is null");
			}
			_sourceClip = sourceClip;
			_sourceData = new float[sourceClip.samples];
			sourceClip.GetData(_sourceData, 0);
			_data = new float[_sourceData.Length];
			for (int i = 0; i < _data.Length; i++)
			{
				_data[i] = _sourceData[i];
			}
			_addData = addData;
			_length = ((sourceClip.samples >= addData.Length) ? addData.Length : sourceClip.samples);
		}

		public void Add(float f)
		{
			int n = System.Math.Min(_length, System.Math.Min(_data.Length, System.Math.Min(_sourceData.Length, _addData.Length)));
			for (int i = 0; i < n; i++)
			{
				_data[i] = _sourceData[i] + (_addData[i] - _sourceData[i]) * f;
			}
			_sourceClip.SetData(_data, 0);
		}
	}

	public class TerrainDetailsRepaint
	{
		private class DetailColorLerper
		{
			private static readonly Color White = Color.white;

			private DetailPrototype _prototype;

			private Color _dryColor;

			private Color _healthyColor;

			public DetailColorLerper(DetailPrototype prototype)
			{
				_prototype = prototype;
				_dryColor = prototype.dryColor;
				_healthyColor = prototype.healthyColor;
			}

			public void Lerp(float t)
			{
				if (t >= 1f)
				{
					_prototype.dryColor = White;
					_prototype.healthyColor = White;
				}
				else
				{
					_prototype.dryColor = Lerp(_dryColor, White, t);
					_prototype.healthyColor = Lerp(_healthyColor, White, t);
				}
			}

			private static Color Lerp(Color a, Color b, float t)
			{
				return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
			}
		}

		private TerrainData _terrainData;

		private DetailPrototype[] _prototypes;

		private DetailColorLerper[] _lerpers;

		private int[] _green;

		private Color32[] _source;

		private Color32[] _current;

		private Texture2D _texture;

		private float _lastT;

		public TerrainDetailsRepaint(Terrain terrain, Texture2D detailTex)
		{
			CW.Port.Log.Info("TerrainDetailsRepaint Ctr");
			if (terrain == null)
			{
				CW.Port.Log.Info("terrain is null");
			}
			if (detailTex == null)
			{
				CW.Port.Log.Info("detailTex is null");
			}
			_terrainData = terrain.terrainData;
			_prototypes = _terrainData.detailPrototypes;
			if (_terrainData == null)
			{
				CW.Port.Log.Info("_terrainData is null");
			}
			if (_prototypes == null)
			{
				CW.Port.Log.Info("_prototypes is null");
			}
			if (_prototypes.Length == 0)
			{
				CW.Port.Log.Info("_prototypes.Length equal 0");
			}
			if (_prototypes.Length > 0)
			{
				_source = detailTex.GetPixels32();
				_current = new Color32[_source.Length];
				for (int i = 0; i < _current.Length; i++)
				{
					ref Color32 reference = ref _current[i];
					reference = _source[i];
				}
				_texture = new Texture2D(detailTex.width, detailTex.height, TextureFormat.RGBA32, mipmap: true);
				_lerpers = new DetailColorLerper[_prototypes.Length];
				for (int j = 0; j < _prototypes.Length; j++)
				{
					_prototypes[j].prototypeTexture = _texture;
					_lerpers[j] = new DetailColorLerper(_prototypes[j]);
				}
			}
			_green = new int[256];
		}

		public void Update(float t)
		{
			if (Godot.Mathf.Abs(_lastT - t) < 0.02f)
			{
				return;
			}
			_lastT = t;
			int num = (int)(t * 140f) - 50;
			t *= 2f;
			if (_lerpers == null)
			{
				CW.Port.Log.Info("Terrain._lerpers is null");
			}
			DetailColorLerper[] lerpers = _lerpers;
			foreach (DetailColorLerper detailColorLerper in lerpers)
			{
				if (detailColorLerper == null)
				{
					CW.Port.Log.Info("Terrain.lerper is null");
				}
			}
			DetailColorLerper[] lerpers2 = _lerpers;
			foreach (DetailColorLerper detailColorLerper2 in lerpers2)
			{
				detailColorLerper2.Lerp(t);
			}
			for (int k = 0; k < 256; k++)
			{
				int num2 = (k >> 1) + num;
				if (num2 < 0)
				{
					num2 = 0;
				}
				if (num2 > 255)
				{
					num2 = 255;
				}
				_green[k] = num2;
			}
			CalcWithoutShader(_source, _current, _green);
			if (_texture == null)
			{
				CW.Port.Log.Info("_texture is null");
			}
			if (_terrainData == null)
			{
				CW.Port.Log.Info("_terrainData2 is null");
			}
			if (_prototypes == null)
			{
				CW.Port.Log.Info("_prototypes2 is null");
			}
			_texture.SetPixels32(_current);
			_texture.Apply(updateMipmaps: true);
			_terrainData.detailPrototypes = _prototypes;
		}

		private static void CalcWithoutShader(Color32[] source, Color32[] current, int[] green)
		{
			for (int i = 0; i < source.Length; i++)
			{
				int b = green[source[i].g];
				current[i].r = Add(source[i].r, b);
				current[i].g = Add(source[i].g, b);
				current[i].b = Add(source[i].b, b);
			}
		}

		private static byte Add(byte a, int b)
		{
			b += a;
			if (b > 255)
			{
				b = 255;
			}
			return (byte)b;
		}
	}

	public float debugValue;

	public bool debugWrite;

	public Texture SnowTex;

	public float StartTime;

	public AnimationCurve SnowLevelCurve;

	public AnimationCurve SnowFallingCurve;

	public AnimationCurve DesaturateSunCurve;

	public AnimationCurve SunIntensityCurve = AnimationCurve.Linear(0f, 1f, 100f, 1f);

	public AnimationCurve SoundsLerpCurve;

	public AudioClip[] SnowStepClip;

	public AudioClip SnowyWind;

	public AnimationCurve MusicFadeOut;

	public AnimationCurve MusicFadeIn;

	public AnimationCurve BreathCurve;

	public float FadeShadow = 0.4f;

	public float FadeScratches = 0.7f;

	public float FadeFog = 1.2f;

	private float _snowFallingSpeed;

	private float _timeShift;

	private Light _sun;

	private Color _sourceSunColor;

	private Color _sourceFogColor;

	private Color _desaturatedSunColor;

	private Color _desaturatedFogColor;

	private float _sunIntensity;

	private float _shadowStrength;

	private float _fogDensity;

	private float _lastStepLerpVal;

	private AudioSource _oldMusic;

	private AudioSource _newMusic;

	private LinkedList<AudioLerper> _lerpers = new LinkedList<AudioLerper>();

	public Transform BreathSystem;

	private Transform _breathTr;

	private ParticleSystem _breathPs;

	private Transform _cameraParent;

	public LayerMask DepthRendererMask;

	public Material DepthMaterial;

	public Material TerrainMaterial;

	private TerrainDetailsRepaint _terrainDetailsRepaint;

	public AnimationCurve TerrainDetailCurve;

	public Texture2D[] TerrainDetails;

	private bool _renderDepthLocked;

	private float TdsStartedAgo
	{
		get
		{
			if (Main.GameMode != GameMode.TargetDesignation)
			{
				return 0f;
			}
			float matchRoundTime = Globals.I.maps[Main.HostInfo.MapIndex].GameModes[GameMode.TargetDesignation].matchRoundTime;
			BaseClientGame clientGame = Peer.ClientGame;
			int num = clientGame.BearWinCount + clientGame.UsecWinCount;
			return matchRoundTime * (float)num;
		}
	}

	private void Start()
	{
		StartLevel();
		RenderSnowDepth();
		Terrain activeTerrain = Terrain.activeTerrain;
		if (activeTerrain == null)
		{
			CW.Port.Log.Info("terrain is null");
		}
		_terrainDetailsRepaint = null;
		if (activeTerrain != null)
		{
			if (TerrainDetails == null)
			{
				CW.Port.Log.Info("TerrainDetails is null");
			}
			if (TerrainDetails.Length == 0)
			{
				CW.Port.Log.Info("TerrainDetails.Length equal 0");
			}
			Texture2D detailTex = TerrainDetails[0];
			if (activeTerrain.terrainData == null)
			{
				CW.Port.Log.Info("terrain.terrainData is null");
			}
			if (activeTerrain.terrainData.detailPrototypes == null)
			{
				CW.Port.Log.Info("terrain.terrainData.detailPrototypes is null");
			}
			DetailPrototype[] detailPrototypes = activeTerrain.terrainData.detailPrototypes;
			if (detailPrototypes == null)
			{
				CW.Port.Log.Info("prototypes is null");
			}
			if (detailPrototypes.Length == 0)
			{
				CW.Port.Log.Info("prototypes.Length equal 0");
			}
			if (detailPrototypes != null && detailPrototypes.Length > 0)
			{
				string text = null;
				DetailPrototype[] array = detailPrototypes;
				foreach (DetailPrototype detailPrototype in array)
				{
					if (detailPrototype.prototypeTexture != null)
					{
						text = detailPrototype.prototypeTexture.name;
						break;
					}
				}
				if (text == null)
				{
					CW.Port.Log.Info("detailName is null");
				}
				if (text != null)
				{
					Texture2D[] terrainDetails = TerrainDetails;
					foreach (Texture2D texture2D in terrainDetails)
					{
						if (texture2D.name == text)
						{
							detailTex = texture2D;
						}
					}
					_terrainDetailsRepaint = new TerrainDetailsRepaint(activeTerrain, detailTex);
				}
			}
		}
		UtilsScreen.OnScreenChange += RenderSnowDepth;
		UserGraphics.ProfileChanged += RenderSnowDepth;
	}

	private void Update()
	{
		float num = TdsStartedAgo - StartTime;
		if (Peer.ClientGame != null && Peer.ClientGame.MatchState == MatchState.round_going)
		{
			num = Peer.ClientGame.MatchPassedTime + TdsStartedAgo - StartTime;
		}
		Shader.SetGlobalFloat("_Snow", SnowLevelCurve.Evaluate(num));
		float num2 = SnowFallingCurve.Evaluate(num);
		Shader.SetGlobalFloat("_SnowFalling", num2);
		if (_sun != null)
		{
			_sun.color = Color.Lerp(_sourceSunColor, _desaturatedSunColor, DesaturateSunCurve.Evaluate(num));
			float num3 = 1f - num2 * FadeShadow;
			_sun.intensity = _sunIntensity * num3 * SunIntensityCurve.Evaluate(num);
			_sun.shadowStrength = _shadowStrength * num3;
			if (SunOnGlass.SunOnGlassInstance != null)
			{
				Color sunColor = _sun.color * (1f - num2 * FadeScratches);
				SunOnGlass.SunOnGlassInstance.SunColor = sunColor;
				SunOnGlass.SunShaftsInstance.sunColor = sunColor;
			}
		}
		if (Thermal.Exist && !Thermal.On)
		{
			RenderSettings.fogDensity = _fogDensity * (1f + num2 * FadeFog);
			RenderSettings.fogColor = Color.Lerp(_sourceFogColor, _desaturatedFogColor, DesaturateSunCurve.Evaluate(num));
		}
		float num4 = SoundsLerpCurve.Evaluate(num);
		if (Godot.Mathf.Abs(_lastStepLerpVal - num4) > 0.04f)
		{
			_lastStepLerpVal = num4;
			if (_lerpers == null)
			{
				CW.Port.Log.Info("_lerpers is null");
			}
			foreach (AudioLerper lerper in _lerpers)
			{
				if (lerper == null)
				{
					CW.Port.Log.Info("lerper is null");
				}
			}
			foreach (AudioLerper lerper2 in _lerpers)
			{
				lerper2.Add(num4);
			}
		}
		if (_oldMusic != null)
		{
			_oldMusic.volume = MusicFadeOut.Evaluate(num);
			if (MusicFadeOut[MusicFadeOut.length - 1].time < num)
			{
				Object.Destroy(_oldMusic);
				_oldMusic = null;
			}
		}
		if (_newMusic != null)
		{
			_newMusic.volume = MusicFadeIn.Evaluate(num);
			if (MusicFadeIn[MusicFadeIn.length - 1].time < num)
			{
				_newMusic = null;
			}
		}
		if (_breathPs != null)
		{
			_breathPs.startColor = new Color(1f, 1f, 1f, BreathCurve.Evaluate(num));
			if (CameraListener.Camera.transform.parent != _cameraParent)
			{
				_cameraParent = CameraListener.Camera.transform.parent;
				if (_cameraParent.name == "Head_Camera")
				{
					_breathTr.parent = CameraListener.Camera.transform;
					_breathTr.localPosition = new Vector3(0f, -0.015f, 0.0301f);
					_breathTr.localRotation = Quaternion.identity;
					_breathPs.gameObject.SetActive(value: true);
					_breathPs.enableEmission = true;
					_breathPs.Play(withChildren: false);
				}
				else
				{
					_breathPs.gameObject.SetActive(value: false);
					_breathPs.enableEmission = false;
					_breathPs.Pause(withChildren: false);
				}
			}
		}
		if (_terrainDetailsRepaint != null)
		{
			_terrainDetailsRepaint.Update(TerrainDetailCurve.Evaluate(num));
		}
	}

	private void StartLevel()
	{
		_timeShift = CW.Port.GameTime.time + StartTime;
		Shader.SetGlobalTexture("_SnowTexture", SnowTex);
		_sun = GameObject.Find("sun").light;
		_sourceSunColor = _sun.color;
		_sunIntensity = _sun.intensity;
		_shadowStrength = _sun.shadowStrength;
		LevelSettings levelSettings = (LevelSettings)Object.FindObjectOfType(typeof(LevelSettings));
		_fogDensity = levelSettings.fogDensity;
		_sourceFogColor = levelSettings.fogColor;
		_desaturatedFogColor = Desaturate(_sourceFogColor);
		_desaturatedSunColor = Desaturate(_sourceSunColor);
		SoundInit();
		AudioSource[] componentsInChildren = levelSettings.gameObject.GetComponentsInChildren<AudioSource>();
		AudioSource[] array = componentsInChildren;
		foreach (AudioSource audioSource in array)
		{
			if (audioSource.playOnAwake && audioSource.loop)
			{
				_oldMusic = audioSource;
				_newMusic = audioSource.gameObject.AddComponent<AudioSource>();
				_newMusic.clip = SnowyWind;
				_newMusic.loop = true;
				_newMusic.Play();
				break;
			}
		}
		_breathTr = (Transform)Object.Instantiate(BreathSystem);
		_breathTr.gameObject.name = "Breath";
		_breathPs = _breathTr.GetComponent<ParticleSystem>();
		FixTerrainSpecular();
	}

	private void FixTerrainSpecular()
	{
		switch (Peer.Info.MapName)
		{
		case "lake":
		case "evac":
		case "old_sawmill_dm":
		case "old_sawmill":
		case "parkside":
		case "interchange_dm":
			TerrainMaterial.SetColor("_SpecColor", Color.black);
			break;
		}
	}

	private void SoundInit()
	{
		DecalFactory instance = SingletoneForm<DecalFactory>.Instance;
		List<SurfaceDescription> surfaces = instance.surfaces;
		float[][] array = new float[SnowStepClip.Length][];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new float[SnowStepClip[i].samples];
			SnowStepClip[i].GetData(array[i], 0);
		}
		foreach (SurfaceDescription item in surfaces)
		{
			for (int j = 0; j < item.walkSounds.Count; j++)
			{
				AudioClip sourceClip = item.walkSounds[j];
				_lerpers.AddLast(new AudioLerper(sourceClip, array[(j >= array.Length) ? (j - array.Length) : j]));
			}
		}
	}

	private static Color Desaturate(Color color)
	{
		float num = (color.r + color.g + color.b) / 3f;
		return new Color(num, num, num, color.a);
	}

	private void RenderSnowDepth()
	{
		if (_renderDepthLocked)
		{
			return;
		}
		_renderDepthLocked = true;
		GameObject gameObject = ((LevelSettings)Object.FindObjectOfType(typeof(LevelSettings))).gameObject;
		Vector3 position = gameObject.GetComponentInChildren<UpperLeftPoint>().transform.position;
		Vector3 position2 = gameObject.GetComponentInChildren<LowerRightPoint>().transform.position;
		Vector2 vector = new Vector2(Mathf.Max(position.x, position2.x), Mathf.Max(position.z, position2.z));
		Vector2 vector2 = new Vector2(Mathf.Min(position.x, position2.x), Mathf.Min(position.z, position2.z));
		Vector2 vector3 = (vector + vector2) * 0.5f;
		Vector2 vector4 = vector - vector2;
		Vector2 minMaxY = GetMinMaxY();
		float num = Mathf.Max(vector4.x, vector4.y);
		float num2 = minMaxY.y - minMaxY.x;
		GameObject gameObject2 = new GameObject("SnowCam", typeof(Camera));
		gameObject2.transform.position = new Vector3(vector3.x, minMaxY.y, vector3.y);
		gameObject2.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
		Camera component = gameObject2.GetComponent<Camera>();
		component.orthographic = true;
		component.orthographicSize = num;
		component.aspect = 1f;
		component.farClipPlane = num2;
		component.depthTextureMode = DepthTextureMode.Depth;
		LinkedList<Renderer> linkedList = FindTrees();
		foreach (Renderer item in linkedList)
		{
			item.enabled = false;
		}
		RenderTexture renderTexture = new RenderTexture(2048, 2048, 1, RenderTextureFormat.Default);
		component.cullingMask = DepthRendererMask.value;
		component.targetTexture = RenderTexture.GetTemporary(2048, 2048, 1, RenderTextureFormat.Default);
		component.Render();
		Graphics.Blit(component.targetTexture, renderTexture, DepthMaterial);
		RenderTexture.ReleaseTemporary(component.targetTexture);
		foreach (Renderer item2 in linkedList)
		{
			item2.enabled = true;
		}
		Vector3 vector5 = new Vector3(0f - vector3.x - num, minMaxY.x, vector3.y - num);   // REWRITE 4.1b-2: the Unity-space snow shader's start x (centre x mirrored)
		Vector3 vector6 = new Vector3(0.5f / num, 1f / num2, 0.5f / num);
		Shader.SetGlobalVector("_SnowMapStart", vector5);
		Shader.SetGlobalVector("_SnowMapScale", vector6);
		Shader.SetGlobalTexture("_SnowMap", renderTexture);
		Object.Destroy(gameObject2);
		CW.Port.Routine.Start(this, UnlockDepth());
	}

	private async CW.Port.Routine UnlockDepth()
	{
		await CW.Port.Wait.EndOfFrame;
		_renderDepthLocked = false;
	}

	private static LinkedList<Renderer> FindTrees()
	{
		LevelSettings levelSettings = (LevelSettings)Object.FindObjectOfType(typeof(LevelSettings));
		GameObject gameObject = levelSettings.gameObject;
		HashSet<string> hashSet = new HashSet<string>(new string[7] { "Hidden/Nature/Tree Creator Bark Optimized Snow", "Hidden/Nature/Tree Creator Bark Optimized", "Hidden/Nature/Tree Creator Leaves Optimized Snow 2", "Hidden/Nature/Tree Creator Leaves Optimized", "Hidden/TerrainEngine/Details/WavingDoublePass", "Hidden/TerrainEngine/Details/BillboardWavingDoublePass", "Transparent/Cutout/Diffuse TreesSnow 1" });
		LinkedList<Renderer> linkedList = new LinkedList<Renderer>();
		Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>();
		Renderer[] array = componentsInChildren;
		foreach (Renderer renderer in array)
		{
			Material[] materials = renderer.materials;
			Material[] array2 = materials;
			foreach (Material material in array2)
			{
				if (material?.shader != null && hashSet.Contains(material.shader.name))
				{
					linkedList.AddLast(renderer);
					break;
				}
			}
		}
		return linkedList;
	}

	private static Vector2 GetMinMaxY()
	{
		return Peer.Info.MapName switch
		{
			"interchange" => new Vector2(-12f, 20f), 
			"bay5" => new Vector2(-12f, 12f), 
			"terminal" => new Vector2(-12f, 15f), 
			_ => new Vector2(-50f, 60f), 
		};
	}
}
