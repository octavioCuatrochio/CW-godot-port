using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	// ---------------------------------------------------------------- rendering
	public class Renderer : Component
	{
		internal int[] m_SubsetIndices = Array.Empty<int>();   // static batching: submeshes of the combined mesh (world space)
		internal Material[] m_Materials = Array.Empty<Material>();
		internal bool m_Enabled = true;
		internal Godot.GeometryInstance3D m_Godot;
		internal event Action MaterialsChanged;
		public bool enabled { get => m_Enabled; set { m_Enabled = value; ApplyVisible(); } }
		internal bool m_LodCulled;   // set by an owning LODGroup (disabled group / level not selected)
		internal void ApplyVisible() { if (m_Godot != null && Godot.GodotObject.IsInstanceValid(m_Godot)) m_Godot.Visible = m_Enabled && !m_LodCulled && gameObject.activeInHierarchy; }
		public bool isVisible => m_Enabled && gameObject.activeInHierarchy;
		// which slots already hold this renderer's own copy (Unity .material/.materials); sized lazily because the loader
		// and the cloner assign m_Materials directly
		bool[] Inst { get { if (m_Instanced.Length < Math.Max(1, m_Materials.Length)) Array.Resize(ref m_Instanced, Math.Max(1, m_Materials.Length)); return m_Instanced; } }
		public Material material { get { if (m_Materials.Length == 0) return null; if (!Inst[0]) { m_Materials[0] = new Material(m_Materials[0]); m_Instanced[0] = true; MaterialsChanged?.Invoke(); } return m_Materials[0]; } set { if (m_Materials.Length == 0) sharedMaterials = new[] { value }; else { m_Materials[0] = value; MaterialsChanged?.Invoke(); } } }
		public Material sharedMaterial { get => m_Materials.Length > 0 ? m_Materials[0] : null; set => material = value; }
		bool[] m_Instanced = new bool[1];
		public Material[] materials { get { var inst = Inst; for (int i = 0; i < m_Materials.Length; i++) if (!inst[i]) { m_Materials[i] = new Material(m_Materials[i]); m_Instanced[i] = true; } MaterialsChanged?.Invoke(); return (Material[])m_Materials.Clone(); } set => sharedMaterials = value; }
		public Material[] sharedMaterials { get => (Material[])m_Materials.Clone(); set { m_Materials = value ?? Array.Empty<Material>(); m_Instanced = new bool[Math.Max(1, m_Materials.Length)]; MaterialsChanged?.Invoke(); } }
		public bool castShadows { get; set; } = true;
		public bool receiveShadows { get; set; } = true;
		// the game changes these at runtime (UserGraphics.SetLightingQuality: 255 = realtime-lit); a bound renderer's Godot
		// materials are rebuilt then, as Unity switches the renderer between its LIGHTMAP_ON and LIGHTMAP_OFF programs
		int m_LightmapIndex = 255;
		Vector4 m_LightmapTilingOffset = new Vector4(1, 1, 0, 0);
		public int lightmapIndex { get => m_LightmapIndex; set { if (m_LightmapIndex == value) return;
				m_LightmapIndex = value; MaterialsChanged?.Invoke(); } }
		public Vector4 lightmapTilingOffset { get => m_LightmapTilingOffset; set { if (m_LightmapTilingOffset == value) return; m_LightmapTilingOffset = value; MaterialsChanged?.Invoke(); } }
		public bool useLightProbes { get; set; }
		public Transform lightProbeAnchor { get; set; }
		public int sortingOrder { get; set; }
		/// world-space AABB (Unity semantics, Godot space): the mesh's Godot local bounds through
		/// localToWorldMatrix; no mesh -> zero-size box at the position
		public Bounds bounds
		{
			get
			{
				// Unity: a SkinnedMeshRenderer's bounds come from localBounds through its transform (the Godot AABB of a
				// skinned mesh does not follow the bones). Used by shadow caster extents, projectors and gameplay.
				if (this is SkinnedMeshRenderer smr && smr.localBounds.size.sqrMagnitude > 0f)
				{
					var lb = smr.localBounds; var mw = transform.localToWorldMatrix;
					Bounds sb = default; bool firstS = true;
					for (int i = 0; i < 8; i++)
					{
						var c = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
						var w = mw.MultiplyPoint3x4(c);
						if (firstS) { sb = new Bounds(w, Vector3.zero); firstS = false; } else sb.Encapsulate(w);
					}
					return sb;
				}
				if (m_Godot is Godot.VisualInstance3D vi && Godot.GodotObject.IsInstanceValid(vi))
				{
					var a = vi.GetAabb();
					// static batching: the combined mesh is already in world space (Unity: the batch's own bounds)
					var m = m_SubsetIndices.Length > 0 ? Matrix4x4.identity : transform.localToWorldMatrix;
					Bounds bb = default; bool first = true;
					for (int i = 0; i < 8; i++)
					{
						var c = a.Position + new Godot.Vector3((i & 1) != 0 ? a.Size.X : 0, (i & 2) != 0 ? a.Size.Y : 0, (i & 4) != 0 ? a.Size.Z : 0);
						var w = m.MultiplyPoint3x4(new Vector3(c.X, c.Y, c.Z));   // Godot local/world (REWRITE 4.1b-2)
						if (first) { bb = new Bounds(w, Vector3.zero); first = false; } else bb.Encapsulate(w);
					}
					return bb;
				}
				return new Bounds(transform.position, Vector3.zero);
			}
		}
		public Matrix4x4 localToWorldMatrix => transform.localToWorldMatrix;
		public Matrix4x4 worldToLocalMatrix => transform.worldToLocalMatrix;
		internal override void OnActiveChanged(bool active) { if (m_Godot != null && Godot.GodotObject.IsInstanceValid(m_Godot)) m_Godot.Visible = active && m_Enabled && !m_LodCulled; }
	}
	public class MeshRenderer : Renderer { }
	public class SkinnedMeshRenderer : Renderer
	{
		public Mesh sharedMesh { get; set; }
		public Transform[] bones { get; set; } = Array.Empty<Transform>();
		public Transform rootBone { get; set; }
		public bool updateWhenOffscreen { get; set; }
		public SkinQuality quality { get; set; }
		public Bounds localBounds { get; set; }
		public void BakeMesh(Mesh mesh) { }
	}
	public enum SkinQuality { Auto = 0, Bone1 = 1, Bone2 = 2, Bone4 = 4 }
	public class MeshFilter : Component
	{
		Mesh m_Mesh;
		public Mesh sharedMesh { get => m_Mesh; set { m_Mesh = value; MeshChanged?.Invoke(); SceneVisuals.OnMeshAssigned(this); } }
		public Mesh mesh { get => m_Mesh; set => sharedMesh = value; }
		internal event Action MeshChanged;
	}
	public class LineRenderer : Renderer
	{
		public bool useWorldSpace { get; set; } = true;
		public void SetVertexCount(int count) { }
		public void SetPosition(int index, Vector3 position) { }
		public void SetWidth(float start, float end) { }
		public void SetColors(Color start, Color end) { }
	}
	public class TrailRenderer : Renderer { public float time { get; set; } public float startWidth { get; set; } public float endWidth { get; set; } public bool autodestruct { get; set; } }
	public class ParticleRenderer : Renderer { }
	public partial class ParticleSystemRenderer : Renderer { public float lengthScale { get; set; } = 2f; public float velocityScale { get; set; } public float cameraVelocityScale { get; set; } public float maxParticleSize { get; set; } = 0.5f; }
	/// Unity 4 LODGroup: renders the first level whose screen-relative height threshold the object reaches (or the forced
	/// level); below the last threshold, or while the group is disabled, none of its renderers draw (CW disables the local
	/// player's own group to hide its third-person body in first person). Evaluated each frame by LODGroup.UpdateAll.
	public class LODGroup : Component
	{
		internal float m_Size = 1f; internal Vector3 m_LocalReference;
		internal List<(float height, Renderer[] renderers)> m_Lods = new();
		internal int m_Forced = -1; bool m_EnabledFlag = true;
		static readonly List<LODGroup> s_All = new();
		public LODGroup() { s_All.Add(this); }
		internal override void DestroyNow() { s_All.Remove(this); base.DestroyNow(); }
		public bool enabled { get => m_EnabledFlag; set { m_EnabledFlag = value; Update(); } }
		public void ForceLOD(int index) { m_Forced = index; Update(); }
		public int lodCount => m_Lods.Count;
		internal static void UpdateAll() { foreach (var g in s_All.ToArray()) if (g) g.Update(); }
		void Update()
		{
			if (m_Lods.Count == 0 || !gameObject) return;
			int pick = -1;
			if (m_EnabledFlag && gameObject.activeInHierarchy)
			{
				if (m_Forced >= 0) pick = Math.Min(m_Forced, m_Lods.Count - 1);
				else if (Camera.main is Camera cam)
				{
					var t = transform; Vector3 ls = t.lossyScale;
					float size = m_Size * Math.Max(Math.Abs(ls.x), Math.Max(Math.Abs(ls.y), Math.Abs(ls.z)));
					float dist = Math.Max(1e-3f, (t.TransformPoint(m_LocalReference) - cam.transform.position).magnitude);
					// Unity: LOD heights are scaled by QualitySettings.lodBias, and maximumLODLevel removes the most detailed
					// levels (0 = no limit, 1 = start at LOD 1, ...)
					float rel = size / (2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * QualitySettings.lodBias;
					int first = Math.Min(Math.Max(0, QualitySettings.maximumLODLevel), m_Lods.Count - 1);
					for (int i = first; i < m_Lods.Count; i++) if (rel >= m_Lods[i].height) { pick = i; break; }
				}
			}
			var on = new HashSet<Renderer>(pick >= 0 ? m_Lods[pick].renderers.Where(r => r) : Enumerable.Empty<Renderer>());
			foreach (var lv in m_Lods) foreach (var r in lv.renderers) if (r) { bool cull = !on.Contains(r); if (r.m_LodCulled != cull) { r.m_LodCulled = cull; r.ApplyVisible(); } }
		}
	}

	public class WindZone : Behaviour
	{
		// Unity 4 wind zone (6 in the data). The tree shaders take the global _Wind from TreeShake; the zone fields are read
		// so the component loads (an unhandled class would be skipped) and are available for terrain detail wind.
		public int mode { get; set; }
		public float radius { get; set; } = 1f;
		public float windMain { get; set; } = 1f;
		public float windTurbulence { get; set; }
		public float windPulseMagnitude { get; set; }
		public float windPulseFrequency { get; set; }
	}
	public class Projector : Behaviour
	{
		public float nearClipPlane { get; set; } = 0.1f;
		public float farClipPlane { get; set; } = 100f;
		public float fieldOfView { get; set; } = 60f;
		public float aspectRatio { get; set; } = 1f;
		public bool orthographic { get; set; }
		public float orthographicSize { get; set; } = 10f;
		public int ignoreLayers { get; set; }
		public Material material { get; set; }
	}

	public class Skybox : Behaviour { public Material material { get; set; } }
	public class Flare : Object { }
	public class LensFlare : Behaviour { public float brightness { get; set; } = 1f; public Color color { get; set; } = Color.white; public Flare flare { get; set; } }
	public class Halo : Behaviour { }

	// ---------------------------------------------------------------- lighting
	public enum LightType { Spot = 0, Directional = 1, Point = 2, Area = 3 }
	public enum LightShadows { None = 0, Hard = 1, Soft = 2 }
	public enum LightRenderMode { Auto = 0, ForcePixel = 1, ForceVertex = 2 }
	public class Light : Behaviour
	{
		internal Godot.Light3D m_Godot;
		public LightType type { get; set; } = LightType.Point;
		public Color color { get; set; } = Color.white;
		public float intensity { get; set; } = 1f;
		public float range { get; set; } = 10f;
		public float spotAngle { get; set; } = 30f;
		public LightShadows shadows { get; set; }
		public float shadowStrength { get; set; } = 1f;
		public float shadowBias { get; set; } = 0.05f;
		internal int m_ShadowResolution = -1;   // -1 = use QualitySettings (Unity Light m_Shadows.m_Resolution)
		public int cullingMask { get; set; } = -1;
		public LightRenderMode renderMode { get; set; }
		public Texture cookie { get; set; }
		public Flare flare { get; set; }
		internal int m_Lightmapping = 1; // serialized value; every CW light (incl. runtime muzzle/explosion lights) has 1 = Auto
		internal Vector2 m_AreaSize = Vector2.one;
		internal float m_CookieSize = 10f;
		public static Light[] GetLights(LightType type, int layer) => Object.FindObjectsOfType<Light>().Where(l => l.type == type).ToArray();
	}

	// ---------------------------------------------------------------- camera
	public enum CameraClearFlags { Skybox = 1, Color = 2, SolidColor = 2, Depth = 3, Nothing = 4 }
	public enum RenderingPath { UsePlayerSettings = -1, VertexLit = 0, Forward = 1, DeferredLighting = 2 }
	public class Camera : Behaviour
	{
		internal Godot.Camera3D m_Godot;
		static readonly List<Camera> s_All = new();
		public Camera() { s_All.Add(this); m_EnableSeq = ++s_Seq; }
		// Unity draws cameras sorted by depth; equal depths keep the order in which they became enabled (later = on top).
		internal int m_EnableSeq; static int s_Seq;
		internal override void OnEnabledChanged() { if (m_Enabled) m_EnableSeq = ++s_Seq; }
		internal override void OnActiveChanged(bool active) { if (active && m_Enabled) m_EnableSeq = ++s_Seq; }
		internal override void DestroyNow() { s_All.Remove(this); base.DestroyNow(); }
		public static Camera main => s_All.Where(c => c && c.isActiveAndEnabled && c.tag == "MainCamera").OrderBy(c => c.depth).FirstOrDefault() ?? s_All.FirstOrDefault(c => c && c.isActiveAndEnabled);
		/// Unity: the camera being rendered while render callbacks run, null otherwise (Camera.main is the tagged camera).
		internal static Camera s_Current;
		public static Camera current => s_Current;
		public static Camera mainCamera => main;
		public bool isOrthoGraphic { get => orthographic; set => orthographic = value; }
		public static Camera[] allCameras => s_All.Where(c => c && c.isActiveAndEnabled).ToArray();
		public float fieldOfView { get; set; } = 60f;
		public float fov { get => fieldOfView; set => fieldOfView = value; }
		public float nearClipPlane { get; set; } = 0.3f;
		public float near { get => nearClipPlane; set => nearClipPlane = value; }
		public float farClipPlane { get; set; } = 1000f;
		public float far { get => farClipPlane; set => farClipPlane = value; }
		public float depth { get; set; }
		public float aspect { get => _customAspect.HasValue ? _customAspect.Value : (pixelHeight > 0 ? (float)pixelWidth / pixelHeight : 1f); set => _customAspect = value; }
		float? _customAspect;
		public bool orthographic { get; set; }
		public float orthographicSize { get; set; } = 5f;
		public int cullingMask { get; set; } = -1;
		public float[] layerCullDistances { get; set; } = new float[32];
		public bool layerCullSpherical { get; set; }
		public Color backgroundColor { get; set; } = new Color(0.192157f, 0.301961f, 0.474510f, 1f);
		public CameraClearFlags clearFlags { get; set; } = CameraClearFlags.Skybox;
		public Rect rect { get; set; } = new Rect(0, 0, 1, 1);
		public Rect pixelRect { get => new Rect(rect.x * Display.width, rect.y * Display.height, rect.width * Display.width, rect.height * Display.height); set { } }
		public int pixelWidth => (int)(rect.width * Display.width);
		public int pixelHeight => (int)(rect.height * Display.height);
		public RenderTexture targetTexture { get; set; }
		public RenderingPath renderingPath { get; set; } = RenderingPath.UsePlayerSettings;
		/// Unity: the path actually used = the camera's setting, or the Player Settings path when it is UsePlayerSettings.
		/// ProjectSettings/GraphicsSettings renders with Deferred Lighting (m_RenderingPath 2, PROGRESS §3); every camera that
		/// draws the visible scene serializes -1, the explicit Forward ones being the depth-0 water helper cameras.
		public RenderingPath actualRenderingPath => renderingPath == RenderingPath.UsePlayerSettings ? PlayerRenderingPath : renderingPath;
		public static RenderingPath PlayerRenderingPath { get; set; } = RenderingPath.DeferredLighting;
		public DepthTextureMode depthTextureMode { get; set; }
		public bool hdr { get; set; }
		public bool useOcclusionCulling { get; set; } = true;
		public Matrix4x4 projectionMatrix { get => _customProjection.HasValue ? _customProjection.Value : Matrix4x4.Perspective(fieldOfView, aspect, nearClipPlane, farClipPlane); set => _customProjection = value; }
		public Matrix4x4 worldToCameraMatrix { get { if (_customWorldToCamera.HasValue) return _customWorldToCamera.Value; var m = Matrix4x4.Scale(new Vector3(-1, 1, -1)) * transform.worldToLocalMatrix; return m; } set => _customWorldToCamera = value; }   // REWRITE 4.1b-2: Godot world -> Unity's camera space (camera local x is mirrored: Unity right = -x)
		Matrix4x4? _customProjection;
		Matrix4x4? _customWorldToCamera;
		public Matrix4x4 cameraToWorldMatrix => worldToCameraMatrix.inverse;
		public Vector3 velocity => Vector3.zero;
		public void ResetProjectionMatrix() { _customProjection = null; }
		public void ResetWorldToCameraMatrix() { _customWorldToCamera = null; }
		public void ResetAspect() { _customAspect = null; }
		public void Render() => CameraBridge.RenderNow(this);
		public void CopyFrom(Camera other) { fieldOfView = other.fieldOfView; nearClipPlane = other.nearClipPlane; farClipPlane = other.farClipPlane; cullingMask = other.cullingMask; backgroundColor = other.backgroundColor; clearFlags = other.clearFlags; rect = other.rect; depth = other.depth; orthographic = other.orthographic; orthographicSize = other.orthographicSize; }
		public void SetReplacementShader(Shader shader, string replacementTag) { }
		public void ResetReplacementShader() { }
		public void RenderWithShader(Shader shader, string replacementTag) { }
		// Unity screen space: origin bottom-left, pixels; z = distance in world units along view
		public Vector3 WorldToScreenPoint(Vector3 position)
		{
			Vector3 v = WorldToViewportPoint(position);
			return new Vector3(pixelRect.x + v.x * pixelWidth, pixelRect.y + v.y * pixelHeight, v.z);
		}
		public Vector3 WorldToViewportPoint(Vector3 position)
		{
			Vector3 cam = worldToCameraMatrix.MultiplyPoint3x4(position);  // OpenGL-style camera space (looks down -Z)
			Vector4 c = projectionMatrix * new Vector4(cam.x, cam.y, cam.z, 1f);
			if (Math.Abs(c.w) < 1e-12f) return new Vector3(0.5f, 0.5f, -cam.z);
			return new Vector3((c.x / c.w + 1f) * 0.5f, (c.y / c.w + 1f) * 0.5f, -cam.z);
		}
		public Vector3 ScreenToViewportPoint(Vector3 p) => new Vector3((p.x - pixelRect.x) / pixelWidth, (p.y - pixelRect.y) / pixelHeight, p.z);
		public Vector3 ViewportToScreenPoint(Vector3 p) => new Vector3(pixelRect.x + p.x * pixelWidth, pixelRect.y + p.y * pixelHeight, p.z);
		public Vector3 ViewportToWorldPoint(Vector3 p)
		{
			Matrix4x4 inv = (projectionMatrix * worldToCameraMatrix).inverse;
			Vector4 ndc = new Vector4(p.x * 2f - 1f, p.y * 2f - 1f, 0.95f, 1f);
			Vector3 dir = ((Vector3)(inv * ndc) / (inv * ndc).w - transform.position).normalized;
			Vector3 fwd = transform.forward; float d = Vector3.Dot(dir, fwd);
			return transform.position + dir * (p.z / Math.Max(1e-6f, d));
		}
		public Vector3 ScreenToWorldPoint(Vector3 p) => ViewportToWorldPoint(ScreenToViewportPoint(p));
		public Ray ViewportPointToRay(Vector3 p) { Vector3 far = ViewportToWorldPoint(new Vector3(p.x, p.y, 1f)); Vector3 o = transform.position; return new Ray(o, far - o); }
		public Ray ScreenPointToRay(Vector3 p) => ViewportPointToRay(ScreenToViewportPoint(p));
	}
	public class GUILayer : Behaviour { public GUIElement HitTest(Vector3 screenPosition) => null; }
	public class FlareLayer : Behaviour { }
	public class AudioListener : Behaviour { internal static AudioListener s_Current; public static float volume { get => Godot.AudioServer.GetBusVolumeLinear(0); set => Godot.AudioServer.SetBusVolumeLinear(0, value); }
		/// Unity: pauses every AudioSource (playback position kept); sources paused by the game stay paused on resume.
		static bool s_Pause;
		public static bool pause { get => s_Pause; set { if (s_Pause == value) return; s_Pause = value; AudioBridge.SetGlobalPause(value); } } internal override void OnActiveChanged(bool active) { if (active) s_Current = this; else if (s_Current == this) s_Current = null; } }

	// ---------------------------------------------------------------- GUI elements (legacy)
	public class GUIElement : Behaviour { public bool HitTest(Vector3 screenPosition) => false; public Rect GetScreenRect() => default; }
	public class GUITexture : GUIElement { public Texture texture { get; set; } public Color color { get; set; } = new Color(0.5f, 0.5f, 0.5f, 0.5f); public Rect pixelInset { get; set; } public int border { get; set; } }
	public class GUIText : GUIElement { public string text { get; set; } public Material material { get; set; } public Font font { get; set; } public int fontSize { get; set; } public TextAnchor anchor { get; set; } public TextAlignment alignment { get; set; } public Vector2 pixelOffset { get; set; } public Color color { get; set; } = Color.white; }

	// ---------------------------------------------------------------- particles (legacy + shuriken surfaces used by the game)
	public class ParticleEmitter : Component
	{
		public bool emit { get; set; } = true;
		public float minSize { get; set; } = 0.1f;
		public float maxSize { get; set; } = 0.1f;
		public float minEnergy { get; set; } = 3f;
		public float maxEnergy { get; set; } = 3f;
		public float minEmission { get; set; } = 50f;
		public float maxEmission { get; set; } = 50f;
		public Vector3 worldVelocity { get; set; }
		public Vector3 localVelocity { get; set; }
		public Vector3 rndVelocity { get; set; }
		public bool useWorldSpace { get; set; } = true;
		public bool enabled { get; set; } = true;
		public int particleCount => 0;
		public Particle[] particles { get; set; } = Array.Empty<Particle>();
		public void Emit() { }
		public void Emit(int count) { }
		public void Emit(Vector3 pos, Vector3 velocity, float size, float energy, Color color) { }
		public void ClearParticles() { }
		public void Simulate(float deltaTime) { }
	}
	public struct Particle { public Vector3 position { get; set; } public Vector3 velocity { get; set; } public float energy { get; set; } public float startEnergy { get; set; } public float size { get; set; } public float rotation { get; set; } public float angularVelocity { get; set; } public Color color { get; set; } }
	public class ParticleAnimator : Component { public bool autodestruct { get; set; } }

	// ---------------------------------------------------------------- terrain (data needed by game scripts)
	public class Terrain : Behaviour
	{
		public TerrainData terrainData { get; set; }
		public float detailObjectDistance { get; set; } = 80f;
		public float detailObjectDensity { get; set; } = 1f;
		internal bool drawTreesAndFoliage { get; set; } = true;   // Unity 4 Terrain.m_DrawTreesAndFoliage (internal property)
		public float treeDistance { get; set; } = 5000f;
		public float treeBillboardDistance { get; set; } = 50f;
		public float heightmapPixelError { get; set; } = 5f;
		public float basemapDistance { get; set; } = 1000f;
		public int heightmapMaximumLOD { get; set; }
		public bool castShadows { get; set; }
		int m_LightmapIndex = -1;
		internal event Action LightmapChanged;   // SceneVisuals.SetupTerrain: updates the bound terrain material
		public int lightmapIndex { get => m_LightmapIndex; set { if (m_LightmapIndex == value) return; m_LightmapIndex = value; LightmapChanged?.Invoke(); } }
		Material m_MaterialTemplate;
		/// Unity 4 Terrain.materialTemplate: a custom material replaces the terrain's splat rendering entirely (AdditiveReplacer
		/// sets the "terrain_bump Snow" material). SceneVisuals re-binds the terrain mesh when it changes.
		public Material materialTemplate { get => m_MaterialTemplate; set { if (m_MaterialTemplate == value) return; m_MaterialTemplate = value; MaterialTemplateChanged?.Invoke(); } }
		internal event Action MaterialTemplateChanged;
		public static Terrain activeTerrain => Object.FindObjectOfType<Terrain>();
		/// the heightmap grid is Unity data (along Unity +x = Godot -x): positions go back to Unity space for the lookup
		public float SampleHeight(Vector3 worldPosition)
		{
			var w = CW.Port.UnitySpace.Point(worldPosition); var o = CW.Port.UnitySpace.Point(transform.position);
			return terrainData?.GetInterpolatedHeight((w.x - o.x) / Math.Max(1e-6f, terrainData.size.x), (w.z - o.z) / Math.Max(1e-6f, terrainData.size.z)) ?? 0f;
		}
		public void Flush() { }
	}
	public class TerrainCollider : Collider { public TerrainData terrainData { get; set; } }
	public class TerrainData : Object
	{
		public int heightmapWidth { get; set; }
		public int heightmapHeight { get; set; }
		public Vector3 heightmapScale { get; set; } = Vector3.one;
		internal float[,] m_Heights;
		public Vector3 size => new Vector3(heightmapScale.x * (heightmapWidth - 1), heightmapScale.y, heightmapScale.z * (heightmapHeight - 1));
		public float GetHeight(int x, int y) => m_Heights == null ? 0f : m_Heights[Mathf.Clamp(y, 0, heightmapHeight - 1), Mathf.Clamp(x, 0, heightmapWidth - 1)] * heightmapScale.y;
		public float GetInterpolatedHeight(float x, float y)
		{
			if (m_Heights == null) return 0f;
			float fx = Mathf.Clamp01(x) * (heightmapWidth - 1), fy = Mathf.Clamp01(y) * (heightmapHeight - 1);
			int x0 = (int)fx, y0 = (int)fy, x1 = Math.Min(x0 + 1, heightmapWidth - 1), y1 = Math.Min(y0 + 1, heightmapHeight - 1);
			float tx = fx - x0, ty = fy - y0;
			float h = Mathf.Lerp(Mathf.Lerp(m_Heights[y0, x0], m_Heights[y0, x1], tx), Mathf.Lerp(m_Heights[y1, x0], m_Heights[y1, x1], tx), ty);
			return h * heightmapScale.y;
		}
		public DetailPrototype[] detailPrototypes { get; set; } = Array.Empty<DetailPrototype>();
		public SplatPrototype[] splatPrototypes { get; set; } = Array.Empty<SplatPrototype>();
		internal Texture2D[] m_Alphamaps = Array.Empty<Texture2D>();   // m_SplatDatabase.m_AlphaTextures (control maps)
		public int alphamapLayers => splatPrototypes.Length;
		/// Unity's heightmap normal (CWClient.exe FUN_00575930, _reference/unity_player_decomp/terrain_details_helpers.c): 3x3
		/// Sobel (weights -1/2, DAT_00b77870 / DAT_00b6c730) on heights raw/32766 * scale.y (_DAT_00b80408), gradients divided
		/// by the grid spacing, normal = normalize(-dX, 5, -dZ) (DAT_00b70bd0 = 5.0, read from the executable); samples clamped
		/// at the borders. The terrain mesh normals.
		internal Vector3 CalculateNormalSobel(int x, int z)
		{
			float H(int i, int j) => GetHeight(i, j);
			float dX = -H(x - 1, z - 1) - 2f * H(x - 1, z) - H(x - 1, z + 1) + H(x + 1, z - 1) + 2f * H(x + 1, z) + H(x + 1, z + 1);
			float dZ = -H(x - 1, z - 1) - 2f * H(x, z - 1) - H(x + 1, z - 1) + H(x - 1, z + 1) + 2f * H(x, z + 1) + H(x + 1, z + 1);
			dX /= heightmapScale.x; dZ /= heightmapScale.z;
			return new Vector3(-dX, 5f, -dZ).normalized;
		}
		public Vector3 GetInterpolatedNormal(float x, float y) { float e = 1f / Math.Max(heightmapWidth - 1, 1); float hl = GetInterpolatedHeight(x - e, y), hr = GetInterpolatedHeight(x + e, y), hd = GetInterpolatedHeight(x, y - e), hu = GetInterpolatedHeight(x, y + e); return CW.Port.UnitySpace.Point(new Vector3(hl - hr, 2f * e * size.x, hd - hu).normalized); }   // grid normal: Unity space -> Godot space
		public float wavingGrassStrength { get; set; }
		public float wavingGrassAmount { get; set; }
		public float wavingGrassSpeed { get; set; }
		public Color wavingGrassTint { get; set; }
	}
	public enum DetailRenderMode { GrassBillboard = 0, VertexLit = 1, Grass = 2 }
	public sealed class DetailPrototype { public GameObject prototype { get; set; } public Texture2D prototypeTexture { get; set; } public float minWidth { get; set; } = 1f; public float maxWidth { get; set; } = 2f; public float minHeight { get; set; } = 1f; public float maxHeight { get; set; } = 2f; public float noiseSpread { get; set; } = 0.1f; public float bendFactor { get; set; } = 0.1f; public Color healthyColor { get; set; } = Color.white; public Color dryColor { get; set; } = Color.white; public DetailRenderMode renderMode { get; set; } public bool usePrototypeMesh { get; set; } }
}
