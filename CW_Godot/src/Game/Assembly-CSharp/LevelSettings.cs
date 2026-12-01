using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Game/Components/LevelSettings")]
public class LevelSettings : SingletoneForm<LevelSettings>
{
	public Color ambientLight;

	public Color ambientLightLQ = new Color(154f / 255f, 162f / 255f, 166f / 255f);

	public Color ambientLightLQ2 = new Color(154f / 255f, 162f / 255f, 166f / 255f);

	public float flareStrength;

	public bool fog;

	public Color fogColor;

	public float fogDensity;

	public float fogEndDistance;

	public FogMode fogMode;

	public bool configureOpticFogMultiplierAtRuntime;

	[Range(0f, 1f)]
	public float opticFogMultiplier;

	public float fogStartDistance;

	public float haloStrength;

	public Material skybox;

	public LightmapsMode lightmapsMode;

	public float PlayerCameraFarClipPlane;

	public float PlayerCameraNearClipPlane;

	public float ModOpticCameraNearClipPlane;

	private Color ambientLight_temp;

	private float flareStrength_temp;

	private bool fog_temp;

	private Color fogColor_temp;

	private float fogDensity_temp;

	private float fogEndDistance_temp;

	private FogMode fogMode_temp;

	private float fogStartDistance_temp;

	private float haloStrength_temp;

	private Material skybox_temp;

	private LightmapsMode lightmapsMode_temp;

	public Color SunColor = new Color32(byte.MaxValue, 209, 145, byte.MaxValue);

	public float SunScratchesIntensity = 6f;

	public float SunShaftsIntensity = 0.2f;

	public float SunShaftsDensity = 0.15f;

	public bool SunLensFlares = true;

	public bool SunBackGroung = true;

	public Texture2D radar;

	public float scale = 1f;

	public float LODMult = 1f;

	protected override void Awake()
	{
		base.Awake();
		ambientLight_temp = RenderSettings.ambientLight;
		flareStrength_temp = RenderSettings.flareStrength;
		fog_temp = RenderSettings.fog;
		fogColor_temp = RenderSettings.fogColor;
		fogDensity_temp = RenderSettings.fogDensity;
		fogEndDistance_temp = RenderSettings.fogEndDistance;
		fogMode_temp = RenderSettings.fogMode;
		fogStartDistance_temp = RenderSettings.fogStartDistance;
		haloStrength_temp = RenderSettings.haloStrength;
		skybox_temp = RenderSettings.skybox;
		lightmapsMode_temp = LightmapSettings.lightmapsMode;
		Shader.SetGlobalFloat("_FogMultiplier", opticFogMultiplier);
	}

	private void Start()
	{
		TerrainCollider terrainCollider = (TerrainCollider)Object.FindObjectOfType(typeof(TerrainCollider));
		if (terrainCollider != null)
		{
			switch (Peer.Info.MapName)
			{
			case "day7":
			case "bay5":
			case "bay7":
			case "terminal":
			case "terminal2":
			case "terminal_dm":
			case "station":
			case "develop":
				terrainCollider.material = new PhysicMaterial("concrete");
				break;
			default:
				terrainCollider.material = new PhysicMaterial("soil");
				break;
			}
		}
	}

	private void Update()
	{
		if (configureOpticFogMultiplierAtRuntime)
		{
			Shader.SetGlobalFloat("_FogMultiplier", opticFogMultiplier);
		}
	}

	public static void OnProfileChanged()
	{
		OnProfileChanged(fast: false);
	}

	public static void OnProfileChanged(bool fast)
	{
		RenderSettings.ambientLight = SingletoneForm<LevelSettings>.Instance.ambientLight;
		if (!fast)
		{
			RenderSettings.flareStrength = SingletoneForm<LevelSettings>.instance.flareStrength;
		}
		RenderSettings.fog = SingletoneForm<LevelSettings>.instance.fog;
		RenderSettings.fogColor = SingletoneForm<LevelSettings>.instance.fogColor;
		RenderSettings.fogDensity = SingletoneForm<LevelSettings>.instance.fogDensity;
		RenderSettings.fogEndDistance = SingletoneForm<LevelSettings>.instance.fogEndDistance;
		RenderSettings.fogMode = SingletoneForm<LevelSettings>.instance.fogMode;
		RenderSettings.fogStartDistance = SingletoneForm<LevelSettings>.instance.fogStartDistance;
		if (!fast)
		{
			RenderSettings.haloStrength = SingletoneForm<LevelSettings>.instance.haloStrength;
		}
		RenderSettings.skybox = SingletoneForm<LevelSettings>.instance.skybox;
		LightmapSettings.lightmapsMode = SingletoneForm<LevelSettings>.instance.lightmapsMode_temp;
	}

	public override void OnDisconnect()
	{
		RenderSettings.ambientLight = ambientLight_temp;
		RenderSettings.flareStrength = flareStrength_temp;
		RenderSettings.fog = fog_temp;
		RenderSettings.fogColor = fogColor_temp;
		RenderSettings.fogDensity = fogDensity_temp;
		RenderSettings.fogEndDistance = fogEndDistance_temp;
		RenderSettings.fogMode = fogMode_temp;
		RenderSettings.fogStartDistance = fogStartDistance_temp;
		RenderSettings.haloStrength = haloStrength_temp;
		RenderSettings.skybox = skybox_temp;
		LightmapSettings.lightmapsMode = lightmapsMode_temp;
		SingletoneForm<LevelSettings>.instance = null;
	}
}
