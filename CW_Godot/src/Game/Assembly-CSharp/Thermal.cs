using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class Thermal : MonoBehaviour, CW.UI.INativeDraw
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private class Bloom
	{
		private BloomAndLensFlares bloom;

		private GameObject gameObject;

		private float savedIntensity;

		private float savedThreshhold;

		private float savedSpread;

		public Bloom(GameObject gameObject)
		{
			this.gameObject = gameObject;
		}

		public void FindReferences()
		{
			if (!(bloom != null))
			{
				bloom = gameObject.GetComponent<BloomAndLensFlares>();
				savedIntensity = bloom.bloomIntensity;
				savedThreshhold = bloom.bloomThreshhold;
				savedSpread = bloom.sepBlurSpread;
			}
		}

		public void Switch(bool on)
		{
			if (Main.UserInfo.settings.graphics.PostEffects)
			{
				bloom.enabled = !on;
			}
			if (on)
			{
				bloom.bloomIntensity = 0.36f;
				bloom.bloomThreshhold = -0.05f;
				bloom.sepBlurSpread = 5.53f;
			}
			else
			{
				bloom.bloomIntensity = savedIntensity;
				bloom.bloomThreshhold = savedThreshhold;
				bloom.sepBlurSpread = savedSpread;
			}
		}
	}

	private class Materials
	{
		private class RendererSwitcher
		{
			public static Material[] _bearMaterials;

			public static Material[] _usecMaterials;

			public static Material[] _bearMaterials1;

			public static Material[] _usecMaterials1;

			private Renderer _renderer;

			private Material[] _savedMaterials;

			private Material[] _newMaterials;

			public RendererSwitcher(Renderer r, Material material)
			{
				_renderer = r;
				_savedMaterials = _renderer.materials;
				string name = r.transform.parent.name;
				bool flag = r.name == "LOD0";
				if (name == "client_bear")
				{
					if (flag)
					{
						if (_bearMaterials == null)
						{
							_bearMaterials = _savedMaterials;
						}
						else
						{
							_savedMaterials = _bearMaterials;
						}
					}
					else if (_bearMaterials1 == null)
					{
						_bearMaterials1 = _savedMaterials;
					}
					else
					{
						_savedMaterials = _bearMaterials1;
					}
				}
				else if (name == "client_usec")
				{
					if (flag)
					{
						if (_usecMaterials == null)
						{
							_usecMaterials = _savedMaterials;
						}
						else
						{
							_savedMaterials = _usecMaterials;
						}
					}
					else if (_usecMaterials1 == null)
					{
						_usecMaterials1 = _savedMaterials;
					}
					else
					{
						_savedMaterials = _usecMaterials1;
					}
				}
				_newMaterials = new Material[_savedMaterials.Length];
				for (int i = 0; i < _newMaterials.Length; i++)
				{
					_newMaterials[i] = material;
				}
			}

			public void Switch(bool on)
			{
				Material[] sharedMaterials = _renderer.sharedMaterials;
				foreach (Material material in sharedMaterials)
				{
					if (material.name.Contains("client_fake"))
					{
						return;
					}
				}
				_renderer.materials = ((!on) ? _savedMaterials : _newMaterials);
			}
		}

		private class RendererSwitcher2
		{
			private class MaterialSwitcher
			{
				private Material _material;

				private string[] _names;

				private Color[] _savedColors;

				private Color[] _newColors;

				public MaterialSwitcher(Material material, string[] propertys, Color[] colors)
				{
					_material = material;
					int num = 0;
					for (int i = 0; i < propertys.Length; i++)
					{
						if (material.HasProperty(propertys[i]))
						{
							num++;
						}
					}
					_names = new string[num];
					_savedColors = new Color[num];
					_newColors = new Color[num];
					num = 0;
					for (int j = 0; j < propertys.Length; j++)
					{
						if (material.HasProperty(propertys[j]))
						{
							_names[num] = propertys[j];
							ref Color reference = ref _savedColors[num];
							reference = material.GetColor(propertys[j]);
							ref Color reference2 = ref _newColors[num];
							reference2 = colors[j];
							num++;
						}
					}
				}

				public void Switch(bool on)
				{
					for (int i = 0; i < _names.Length; i++)
					{
						_material.SetColor(_names[i], (!on) ? _savedColors[i] : _newColors[i]);
					}
				}
			}

			private Renderer renderer;

			private MaterialSwitcher[] materials;

			public RendererSwitcher2(Renderer r, string[] propertys, Color[] colors)
			{
				renderer = r;
				Material[] array = renderer.materials;
				materials = new MaterialSwitcher[array.Length];
				for (int i = 0; i < array.Length; i++)
				{
					materials[i] = new MaterialSwitcher(array[i], propertys, colors);
				}
			}

			public void Switch(bool on)
			{
				for (int i = 0; i < materials.Length; i++)
				{
					materials[i].Switch(on);
				}
			}
		}

		private Material ThermalMat;

		private Material ThermalMatW;

		private Dictionary<Renderer, RendererSwitcher> renderers;

		private Dictionary<Renderer, RendererSwitcher2> renderers2;

		private BaseAmmunitions _bamm;

		public Materials()
		{
			RendererSwitcher._bearMaterials = null;
			RendererSwitcher._bearMaterials1 = null;
			RendererSwitcher._usecMaterials = null;
			RendererSwitcher._usecMaterials1 = null;
		}

		private void FindAndOff()
		{
			string[] array = new string[9] { "p0/Detailed Bumped Specular", "p0/Reflective/Bumped Specular", "p0/Reflective/Specular", "p0/Bumped Specular", "p0/Specular", "p0/Transparent/Reflective/Specular", "Transparent/Cutout/Bumped Specular", "Transparent/Cutout/Specular", "Reflective/Bumped Specular" };
		}

		public void FindReferences()
		{
			if (ThermalMat == null)
			{
				ThermalMat = new Material("Shader \"Unlit a7efd2 \" { SubShader { Pass { Lighting Off Color (1,1,1,0) }}}");
				ThermalMatW = new Material(StartData.thermalVision.ThermalShaderW);
			}
			if (renderers == null)
			{
				renderers = new Dictionary<Renderer, RendererSwitcher>();
				if (!FindBodies())
				{
					renderers = null;
					return;
				}
			}
			if (renderers2 == null)
			{
				renderers2 = new Dictionary<Renderer, RendererSwitcher2>();
			}
			FindWeapons();
		}

		private bool FindBodies()
		{
			GameObject gameObject = GameObject.Find("Arms");
			if (gameObject == null)
			{
				return false;
			}
			Renderer renderer = gameObject.renderer;
			if (renderer == null)
			{
				return false;
			}
			renderers.Add(renderer, new RendererSwitcher(renderer, ThermalMatW));
			SkinnedMeshRenderer[] array = (SkinnedMeshRenderer[])Object.FindObjectsOfType(typeof(SkinnedMeshRenderer));
			if (array.Length == 0)
			{
				return false;
			}
			SkinnedMeshRenderer[] array2 = array;
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in array2)
			{
				if (!renderers.ContainsKey(skinnedMeshRenderer))
				{
					renderers.Add(skinnedMeshRenderer, new RendererSwitcher(skinnedMeshRenderer, (!(skinnedMeshRenderer.name == "Arms")) ? ThermalMat : ThermalMatW));
				}
			}
			return true;
		}

		private bool FindWeapons()
		{
			if (_bamm == null)
			{
				_bamm = Peer.ClientGame.LocalPlayer.Ammo;
			}
			if (_bamm == null)
			{
				return false;
			}
			Object[] array = new Object[2] { _bamm.cPrimary, _bamm.cSecondary };
			if (array.Length == 0)
			{
				return false;
			}
			Object[] array2 = array;
			foreach (Object obj in array2)
			{
				if (obj == null)
				{
					continue;
				}
				GameObject gameObject = ((ClientWeapon)obj).gameObject;
				if (!gameObject.active)
				{
					continue;
				}
				Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>(includeInactive: false);
				for (int j = 0; j < componentsInChildren.Length; j++)
				{
					if (!renderers2.ContainsKey(componentsInChildren[j]))
					{
						renderers2.Add(componentsInChildren[j], new RendererSwitcher2(componentsInChildren[j], new string[2] { "_SpecColor", "_ReflectColor" }, new Color[2]
						{
							Color.black,
							Color.black
						}));
					}
				}
			}
			return true;
		}

		public void Refrash(GameObject obj)
		{
			SkinnedMeshRenderer[] componentsInChildren = obj.GetComponentsInChildren<SkinnedMeshRenderer>();
			SkinnedMeshRenderer[] array = componentsInChildren;
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in array)
			{
				if (!renderers.ContainsKey(skinnedMeshRenderer))
				{
					if (skinnedMeshRenderer.material == null)
					{
						break;
					}
					RendererSwitcher rendererSwitcher = new RendererSwitcher(skinnedMeshRenderer, ThermalMat);
					rendererSwitcher.Switch(Instance._on);
					renderers.Add(skinnedMeshRenderer, rendererSwitcher);
				}
			}
		}

		public void Switch(bool on)
		{
			if (renderers == null || renderers2 == null)
			{
				return;
			}
			foreach (KeyValuePair<Renderer, RendererSwitcher> renderer in renderers)
			{
				renderer.Value.Switch(on);
			}
			foreach (KeyValuePair<Renderer, RendererSwitcher2> item in renderers2)
			{
				item.Value.Switch(on);
			}
		}
	}

	private class LightQuality
	{
		private Material BlackSkybox;

		private Material savedSkybox;

		private Light sun;

		private Light sunSecond;

		private Quality lastRenderQuality;

		private bool _on;

		private int ferstLightmapedRenderer = -1;

		public void FindReferences()
		{
			if (sun == null)
			{
				Object[] array = Object.FindObjectsOfType(typeof(Light));
				for (int i = 0; i < array.Length; i++)
				{
					if (sun != null)
					{
						break;
					}
					if (array[i].name == "sun")
					{
						sun = (Light)array[i];
					}
					else if (array[i].name == "sunSecond")
					{
						sunSecond = (Light)array[i];
					}
				}
			}
			if (BlackSkybox == null)
			{
				BlackSkybox = new Material(Shader.Find("RenderFX/Skybox Cubed"));
				BlackSkybox.SetColor("_Tint", Color.black);
			}
			if (savedSkybox == null)
			{
				savedSkybox = RenderSettings.skybox;
			}
		}

		public void CheckChanges()
		{
			if (!_on && !(sun == null) && RenderSettings.skybox != BlackSkybox)
			{
				Off();
			}
		}

		public void Switch(bool on)
		{
			_on = on;
			if (on)
			{
				On();
			}
			else
			{
				Off();
			}
		}

		private void On()
		{
			LevelSettings.OnProfileChanged(fast: true);
			Main.UserInfo.settings.graphics.SetLightingQuality();
			SunOnGlass.UpdateSettings();
		}

		private void Off()
		{
			if ((bool)PrefabFactory.Terrain)
			{
				PrefabFactory.Terrain.lightmapIndex = 255;
			}
			for (int i = 0; i < PrefabFactory.Renderers.Length; i++)
			{
				if (PrefabFactory.RenderersIndex[i] != -1)
				{
					PrefabFactory.Renderers[i].lightmapIndex = 255;
				}
			}
			if (sun != null)
			{
				sun.enabled = false;
			}
			if (sunSecond != null)
			{
				sunSecond.enabled = false;
			}
			RenderSettings.skybox = BlackSkybox;
			RenderSettings.fogColor = Color.black;
			if (Peer.ClientGame.LocalPlayer.playerInfo.clanSkillUnlocked(Cl_Skills.cl_storm3))
			{
				RenderSettings.fogDensity = 0.03f;
			}
			else
			{
				RenderSettings.fogDensity = 0.05f;
			}
			RenderSettings.fogMode = FogMode.ExponentialSquared;
			RenderSettings.ambientLight = new Color32(125, 147, 160, byte.MaxValue);
			SunOnGlass.SunOnGlassInstance.enabled = false;
			SunOnGlass.SunShaftsInstance.enabled = false;
		}
	}

	private class HighLighting
	{
		private class Player
		{
			public Transform Tr;

			public float RndVal;

			public Player(Transform tr)
			{
				Tr = tr;
				int hashCode = Tr.GetHashCode();
				RndVal = (float)(((hashCode <= 0) ? (-hashCode) : hashCode) % 8483) * 0.02351f;
				RndVal %= 1f;
			}
		}

		private Dictionary<EntityNetPlayer, Player> _players = new Dictionary<EntityNetPlayer, Player>();

		private Vector3 _vec = new Vector3(0.34f, 0f, -0.15f);   // REWRITE 4.1b-2: Unity local (-0.34, 0, -0.15) in Godot space

		private bool _bear;

		private int _lastCount;

		private Camera _camera;

		private Texture _hotspot;

		private AnimationCurve _impulse;

		public bool Enable { get; set; }

		public HighLighting()
		{
			RadarGUI radarGUI = (RadarGUI)Object.FindObjectOfType(typeof(RadarGUI));
			_hotspot = radarGUI.hotspot;
			_impulse = StartData.thermalVision.HighlightImpulse;
		}

		public void AddPlayer(EntityNetPlayer player)
		{
			if (!Enable || player == null || player.Controller == null)
			{
				return;
			}
			if (_players.ContainsKey(player))
			{
				if (player.IsBear == _bear && !player.isPlayer)
				{
					_players[player] = new Player(player.Controller.spine);
				}
				else
				{
					_players.Remove(player);
				}
			}
			else if (player.IsBear == _bear && !player.isPlayer)
			{
				_players.Add(player, new Player(player.Controller.spine));
			}
		}

		public void RefrashTransforms()
		{
			List<EntityNetPlayer> allPlayers = Peer.ClientGame.AllPlayers;
			foreach (EntityNetPlayer item in allPlayers)
			{
				AddPlayer(item);
			}
		}

		public void Update()
		{
			if (!Enable || !Main.IsTeamGame)
			{
				return;
			}
			if (_bear != Main.LocalPlayer.IsBear)
			{
				_bear = Main.LocalPlayer.IsBear;
				RefrashTransforms();
			}
			if (_camera == null)
			{
				_camera = Camera.main ?? Camera.mainCamera;
			}
			Vector3 position = _camera.transform.position;
			foreach (KeyValuePair<EntityNetPlayer, Player> player in _players)
			{
				if (!player.Key.IsSpectactor)
				{
					Player value = player.Value;
					Vector3 vector = value.Tr.TransformPoint(_vec);
					Vector3 vector2 = _camera.WorldToScreenPoint(vector);
					if (!(vector2.z < 0f) && !Physics.Linecast(vector, position, 4458496))
					{
						ui.GuiColor = new Color(1f, 1f, 1f, _impulse.Evaluate(CW.Port.GameTime.time + value.RndVal));
						int num = (int)(1000f / (vector - position).magnitude);
						int num2 = num >> 1;
						ui.DrawTexture(new Rect(vector2.x - (float)num2, (float)CW.Port.Display.height - vector2.y - (float)num2, num, num), _hotspot);
					}
				}
			}
			ui.GuiColor = Color.white;
		}
	}

	private static Thermal Instance;

	public float Offset = 0.04f;

	public float Treshold = 1.5f;

	private Shader ScreenShader;

	private Material screenMaterial;

	private Tonemapping2 tonemapping;

	private NoiseEffect noise;

	private Bloom bloom;

	private Materials materials;

	private LightQuality lightMap;

	private HighLighting highLighting;

	private LightenEffect lightenEffect;

	private ColorCorrectionCurves colorCorrection;

	private GUIMaskTex mask;

	private GUIScreenTex flash;

	private GUITiledTex gridd;

	private StateSwitcher switcher;

	private bool _on;

	public static bool Exist => Instance != null;

	public static bool HighLight
	{
		set
		{
			Instance.highLighting.Enable = value;
		}
	}

	public static bool On => Instance._on;

	private void Awake()
	{
		Instance = this;
		switcher = new StateSwitcher();
		tonemapping = gameObject.AddComponent<Tonemapping2>();
		tonemapping.enabled = false;
		tonemapping.Thermal = this;
		noise = gameObject.AddComponent<NoiseEffect>();
		noise.enabled = false;
		noise.Scale = 2f;
		noise.Intensity = 0.3f;
		lightenEffect = gameObject.GetComponent<LightenEffect>();
		colorCorrection = gameObject.GetComponent<ColorCorrectionCurves>();
		bloom = new Bloom(gameObject);
		materials = new Materials();
		lightMap = new LightQuality();
		highLighting = new HighLighting();
		mask = new GUIMaskTex(StartData.thermalVision.mask, horAlign: true);
		gridd = new GUITiledTex(TexUtils.GetTexture(1, 2, new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.1f)), 2f, horTile: false, verTile: true);
		flash = new GUIScreenTex(TexUtils.GetTexture(1, 1, Color.black));
		switcher.SwitchingOn = StartData.thermalVision.blackFlashGoingToOn;
		switcher.SwitchingOff = StartData.thermalVision.blackFlashGoingToOff;
		switcher.AddCase(getMaxValueTime(switcher.SwitchingOn), () =>
		{
			Switch(on: true);
		}, switchingOn: true);
		switcher.AddCase(getMaxValueTime(switcher.SwitchingOff), () =>
		{
			Switch(on: false);
		}, switchingOn: false);
	}

	public void Draw(CW.UI.UiDraw ui)
	{
		if (_on)
		{
			highLighting.Update();
			gridd.Draw();
		}
		if (switcher.InProcess)
		{
			flash.Draw(switcher.Value);
		}
	}

	public void DrawMask()
	{
		if (_on)
		{
			mask.DrawGL();
		}
	}

	public static void StartSwitch(bool on)
	{
		if (!(Instance == null) && !Instance.switcher.InProcess && Instance.switcher.Switch(on))
		{
			Audio2DPlayer.Play((!on) ? StartData.thermalVision.SwitchOff : StartData.thermalVision.SwitchOn);
		}
	}

	private bool Active()
	{
		if (switcher.InProcess)
		{
			return false;
		}
		if (!switcher.Switch(on: true))
		{
			return false;
		}
		Audio2DPlayer.Play(StartData.thermalVision.SwitchOn);
		return true;
	}

	private bool Deactive()
	{
		if (switcher.InProcess)
		{
			return false;
		}
		if (!switcher.Switch(on: false))
		{
			return false;
		}
		Audio2DPlayer.Play(StartData.thermalVision.SwitchOff);
		return true;
	}

	private void Update()
	{
		switcher.Process(CW.Port.GameTime.deltaTime);
		lightMap.CheckChanges();
	}

	public static void ForceSwitchOff()
	{
		if (!(Instance == null))
		{
			Instance.switcher.ForceSwitch(on: false);
			Instance.Switch(on: false);
		}
	}

	private void Switch(bool on)
	{
		FindReferences();
		lightMap.Switch(!on);
		noise.enabled = on;
		bloom.Switch(on);
		materials.Switch(on);
		if (lightenEffect != null)
		{
			lightenEffect.enabled = !on;
		}
		if (Main.UserInfo.settings.graphics.PostEffects)
		{
			colorCorrection.enabled = !on;
		}
		tonemapping.enabled = on;
		_on = on;
		highLighting.RefrashTransforms();
	}

	private void FindReferences()
	{
		bloom.FindReferences();
		materials.FindReferences();
		lightMap.FindReferences();
	}

	private static float getMaxValueTime(AnimationCurve curve)
	{
		float result = 0f;
		float num = float.MinValue;
		Keyframe[] keys = curve.keys;
		for (int i = 0; i < keys.Length; i++)
		{
			Keyframe keyframe = keys[i];
			if (keyframe.value > num)
			{
				result = keyframe.time;
				num = keyframe.value;
			}
		}
		return result;
	}

	public static void RefrashMaterials(GameObject obj)
	{
		if (!(Instance == null))
		{
			Instance.materials.Refrash(obj);
		}
	}

	public static void HighLightEntity(EntityNetPlayer player)
	{
		if (!(Instance == null))
		{
			Instance.highLighting.AddPlayer(player);
		}
	}

	public static Thermal AddTo(GameObject gameObject)
	{
		return gameObject.GetComponent<Thermal>() ?? gameObject.AddComponent<Thermal>();
	}
}
