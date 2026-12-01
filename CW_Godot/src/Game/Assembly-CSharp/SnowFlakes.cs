using CW.Port;
using CW.UI;

public class SnowFlakes : MonoBehaviour
{
	private const int MaxCount = 16383;

	private const int MidCount = 8191;

	private const int MinCount = 4095;

	public float CloseSize;

	public float FarSize;

	public Material Close;

	public Material Far;

	private MeshRenderer[] _flakesRenderers;

	private bool _lastThermal;

	private bool _lowMemory;

	private string AddLog(string n, object t)
	{
		return $"\n {n}:\t\t\t\t\t{t,-60}";
	}

	private void Start()
	{
		_lowMemory = (int)((long)Godot.OS.GetMemoryInfo()["physical"] / (1024 * 1024)) < 2000;
		if (!_lowMemory)
		{
			_flakesRenderers = new MeshRenderer[4];
			_flakesRenderers[0] = AddObject(8191, Close);
			_flakesRenderers[1] = AddObject(16383, Close);
			_flakesRenderers[2] = AddObject(16383, Far);
			_flakesRenderers[3] = AddObject(16383, Far);
		}
		else
		{
			_flakesRenderers = new MeshRenderer[2];
			_flakesRenderers[0] = AddObject(8191, Close);
			_flakesRenderers[1] = AddObject(16383, Close);
		}
		PerformanceMeter.OnFPSChange += OnFPSChange;
		UtilsScreen.OnScreenChange += OnScreenChange;
		OnScreenChange();
	}

	private void OnFPSChange()
	{
		if (_flakesRenderers == null || _flakesRenderers[0] == null || !_flakesRenderers[0].gameObject)
		{
			return;
		}
		PerformanceMeter.PerfRating performanceRating = PerformanceMeter.PerformanceRating;
		if (performanceRating >= PerformanceMeter.PerfRating.FPS60)
		{
			_flakesRenderers[0].gameObject.SetActive(value: true);
			_flakesRenderers[1].gameObject.SetActive(value: true);
			if (!_lowMemory)
			{
				_flakesRenderers[2].gameObject.SetActive(value: true);
				_flakesRenderers[3].gameObject.SetActive(value: true);
			}
		}
		else if (performanceRating >= PerformanceMeter.PerfRating.FPS36)
		{
			_flakesRenderers[0].gameObject.SetActive(value: false);
			_flakesRenderers[1].gameObject.SetActive(value: true);
			if (!_lowMemory)
			{
				_flakesRenderers[2].gameObject.SetActive(value: true);
				_flakesRenderers[3].gameObject.SetActive(value: false);
			}
		}
		else if (performanceRating >= PerformanceMeter.PerfRating.FPS24)
		{
			_flakesRenderers[0].gameObject.SetActive(value: true);
			_flakesRenderers[1].gameObject.SetActive(value: false);
			if (!_lowMemory)
			{
				_flakesRenderers[2].gameObject.SetActive(value: false);
				_flakesRenderers[3].gameObject.SetActive(value: false);
			}
		}
	}

	private void OnScreenChange()
	{
		Close.SetVector("_Size", new Vector2((float)CW.Port.Display.height / (float)CW.Port.Display.width, 1f) * CloseSize);
		Far.SetVector("_Size", new Vector2((float)CW.Port.Display.height / (float)CW.Port.Display.width, 1f) * FarSize);
	}

	private void Update()
	{
		if (Thermal.Exist && _lastThermal != Thermal.On)
		{
			_lastThermal = Thermal.On;
			MeshRenderer[] flakesRenderers = _flakesRenderers;
			foreach (MeshRenderer meshRenderer in flakesRenderers)
			{
				meshRenderer.enabled = !_lastThermal;
			}
		}
	}

	private MeshRenderer AddObject(int particlesCount, Material material)
	{
		GameObject gameObject = new GameObject("SnowFlakes(" + particlesCount + ")");
		gameObject.transform.parent = transform;
		gameObject.AddComponent<MeshFilter>().mesh = GetMesh(particlesCount);
		MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
		meshRenderer.castShadows = false;
		meshRenderer.material = material;
		return meshRenderer;
	}

	private static Mesh GetMesh(int count)
	{
		int num = count << 2;
		Vector3[] array = new Vector3[num];
		Vector4[] array2 = new Vector4[num];
		Vector3[] array3 = new Vector3[num];
		Vector2[] array4 = new Vector2[num];
		Vector2[] array5 = new Vector2[num];
		int[] array6 = new int[count * 6];
		int i = 0;
		int num2 = 0;
		for (; i < count; i++)
		{
			int num3 = i << 2;
			array6[num2++] = num3;
			array6[num2++] = num3 + 1;
			array6[num2++] = num3 + 2;
			array6[num2++] = num3 + 2;
			array6[num2++] = num3 + 3;
			array6[num2++] = num3;
		}
		int j = 0;
		int num4 = 0;
		for (; j < count; j++)
		{
			int num5 = num4++;
			int num6 = num4++;
			int num7 = num4++;
			int num8 = num4++;
			ref Vector2 reference = ref array4[num5];
			reference = new Vector2(0f, 1f);
			ref Vector2 reference2 = ref array4[num6];
			reference2 = new Vector2(0f, 0f);
			ref Vector2 reference3 = ref array4[num7];
			reference3 = new Vector2(1f, 0f);
			ref Vector2 reference4 = ref array4[num8];
			reference4 = new Vector2(1f, 1f);
			Vector2 vector = new Vector2(Random.value - 0.5f, 0f);
			float num9 = (Random.value - 0.5f) * 0.3f;
			vector.y = ((!(vector.x > 0f)) ? (-1f - vector.x) : (1f - vector.x));
			Vector2 vector2 = new Vector2(0f - vector.y, vector.x + num9);
			array5[num5] = vector;
			array5[num6] = vector2;
			vector.y -= num9;
			ref Vector2 reference5 = ref array5[num7];
			reference5 = -vector;
			vector2.x += num9;
			ref Vector2 reference6 = ref array5[num8];
			reference6 = -vector2;
			ref Vector3 reference7 = ref array[num5];
			ref Vector3 reference8 = ref array[num6];
			ref Vector3 reference9 = ref array[num7];
			ref Vector3 reference10 = ref array[num8];
			reference7 = (reference8 = (reference9 = (reference10 = new Vector3(Random.value, Random.value, Random.value))));
			ref Vector4 reference11 = ref array2[num5];
			ref Vector4 reference12 = ref array2[num6];
			ref Vector4 reference13 = ref array2[num7];
			ref Vector4 reference14 = ref array2[num8];
			reference11 = (reference12 = (reference13 = (reference14 = new Vector4((Random.value - 0.5f) * 100f, (Random.value - 0.5f) * 100f, (Random.value - 0.5f) * 100f, (Random.value - 0.5f) * 100f))));
			ref Vector3 reference15 = ref array3[num5];
			ref Vector3 reference16 = ref array3[num6];
			ref Vector3 reference17 = ref array3[num7];
			ref Vector3 reference18 = ref array3[num8];
			reference15 = (reference16 = (reference17 = (reference18 = Vector3.zero)));
		}
		Mesh mesh = new Mesh();
		mesh.vertices = array;
		mesh.normals = array3;
		mesh.tangents = array2;
		mesh.uv = array4;
		mesh.uv1 = array5;
		mesh.triangles = array6;
		mesh.bounds = new Bounds(Vector3.zero, Vector3.one * float.MaxValue);
		return mesh;
	}
}
