using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

public class MultiFlare : MonoBehaviour
{
	private class LightForUpdate
	{
		private Light _lightObject;

		private Vector3 _position;

		private int _vStart;

		private int _vEnd;

		private float _lastAlpha = 255f;

		private float _lastIntensity;

		private float _lightI;

		public bool ProcessOffScreen(Vector3 camPos, int rayCastMask, float delta, Color32[] colors)
		{
			if (_lightObject != null && _lightObject.intensity != _lastIntensity)
			{
				_lastIntensity = _lightObject.intensity;
				_lightI = _lastIntensity * 0.125f;
			}
			bool flag = !Physics.Linecast(camPos, _position, rayCastMask);
			if (_lastAlpha == ((!flag) ? 0f : 1f) && _lightObject == null)
			{
				return false;
			}
			_lastAlpha += ((!flag) ? (0f - delta) : delta);
			if (flag)
			{
				if (_lastAlpha > 1f)
				{
					_lastAlpha = 1f;
				}
			}
			else if (_lastAlpha < 0f)
			{
				_lastAlpha = 0f;
			}
			byte a = (byte)(_lastAlpha * _lightI * 255f);
			for (int i = _vStart; i < _vEnd; i++)
			{
				colors[i].a = a;
			}
			return true;
		}

		public static LightForUpdate GetLightOffScreen(MultiFlareLight light, int start, int end)
		{
			MultiFlareLight.Flare[] flares = light.Flares;
			bool flag = false;
			MultiFlareLight.Flare[] array = flares;
			foreach (MultiFlareLight.Flare flare in array)
			{
				if (flare.Type == FlareType.OffScreen)
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				return null;
			}
			LightForUpdate lightForUpdate = new LightForUpdate();
			lightForUpdate._vStart = start;
			lightForUpdate._vEnd = end;
			lightForUpdate._position = light.transform.position;
			lightForUpdate._lightObject = light.LightObject;
			return lightForUpdate;
		}

		public bool Process(Color32[] colors)
		{
			if (_lightObject != null && _lightObject.intensity != _lastIntensity)
			{
				_lastIntensity = _lightObject.intensity;
				byte a = (byte)(_lastIntensity * 31.875f);
				for (int i = _vStart; i < _vEnd; i++)
				{
					colors[i].a = a;
				}
				return true;
			}
			return false;
		}

		public static LightForUpdate GetLight(MultiFlareLight light, int start, int end)
		{
			if (light.LightObject == null)
			{
				return null;
			}
			LightForUpdate lightForUpdate = new LightForUpdate();
			lightForUpdate._vStart = start;
			lightForUpdate._vEnd = end;
			lightForUpdate._position = light.transform.position;
			lightForUpdate._lightObject = light.LightObject;
			return lightForUpdate;
		}
	}

	public enum FlareType
	{
		Normal,
		OffScreen,
		Shit
	}

	public enum RotationType
	{
		None,
		Normal,
		Inverse
	}

	private const int TypesCount = 3;

	public ProFlareAtlas Atlas;

	public Material NormalMat;

	public Material OffScreenMat;

	public Material ShitMat;

	public LayerMask RayCastMask;

	public float Speed;

	public MultiFlareLight[] Lights = new MultiFlareLight[0];

	private MeshFilter[] _filters = new MeshFilter[3];

	private Bounds _bounds = default;

	private Mesh _offScreenMesh;

	private Mesh _screenMesh;

	private Mesh _shitMesh;

	private Color32[] _offScreenColors;

	private Color32[] _screenColors;

	private Color32[] _shitColors;

	private LightForUpdate[] _offScreenLights;

	private LightForUpdate[] _screenLights;

	private LightForUpdate[] _shitLights;

	private void Start()
	{
		if (base.transform.childCount > 0)
		{
			foreach (Transform item in base.transform)
			{
				CW.Port.Object.Destroy(item.gameObject);
			}
		}
		GenerateMesh();
	}

	public void GenerateMesh()
	{
		if (Atlas == null)
		{
			return;
		}
		_offScreenLights = LightsForUpdateInit(FlareType.OffScreen);
		_screenLights = LightsForUpdateInit(FlareType.Normal);
		_shitLights = LightsForUpdateInit(FlareType.Shit);
		for (int j = 0; j < 3; j++)
		{
			GenerateMesh((FlareType)j);
		}
	}

	private void GenerateMesh(FlareType type)
	{
		bool flag = true;
		MultiFlareLight[] lights = Lights;
		foreach (MultiFlareLight multiFlareLight in lights)
		{
			MultiFlareLight.Flare[] flares = multiFlareLight.Flares;
			foreach (MultiFlareLight.Flare flare in flares)
			{
				if (flare.Type == type)
				{
					flag = false;
					break;
				}
			}
		}
		if (flag && _filters[(int)type] != null && _filters[(int)type].mesh != null && _filters[(int)type].mesh.vertexCount == 0)
		{
			return;
		}
		if (_filters[(int)type] == null)
		{
			GameObject gameObject = new GameObject(type.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
			_filters[(int)type] = gameObject.GetComponent<MeshFilter>();
			switch (type)
			{
			case FlareType.Normal:
				gameObject.renderer.material = NormalMat;
				break;
			case FlareType.OffScreen:
				gameObject.renderer.material = OffScreenMat;
				break;
			case FlareType.Shit:
				gameObject.renderer.material = ShitMat;
				break;
			}
			gameObject.transform.parent = transform;
			gameObject.transform.position = Vector3.zero;
			gameObject.transform.rotation = Quaternion.identity;
			gameObject.renderer.castShadows = false;
			gameObject.renderer.receiveShadows = false;
		}
		Mesh mesh = GetMesh(type);
		_filters[(int)type].mesh = mesh;
		switch (type)
		{
		case FlareType.OffScreen:
			_offScreenMesh = mesh;
			_offScreenMesh.MarkDynamic();
			break;
		case FlareType.Normal:
			if (_screenLights.Length != 0)
			{
				_screenMesh = mesh;
				_screenMesh.MarkDynamic();
			}
			break;
		}
		if (type == FlareType.Shit && _shitLights.Length != 0)
		{
			_shitMesh = mesh;
			_shitMesh.MarkDynamic();
		}
	}

	private void LateUpdate()
	{
		if (_offScreenMesh != null)
		{
			Camera camera = Camera.current ?? Camera.mainCamera ?? Camera.main;
			if (camera != null)
			{
				Vector3 position = camera.transform.position;
				int rayCastMask = RayCastMask;
				float value = Speed * CW.Port.GameTime.deltaTime;
				value = Mathf.Clamp01(value);
				bool flag = false;
				LightForUpdate[] offScreenLights = _offScreenLights;
				foreach (LightForUpdate lightForUpdate in offScreenLights)
				{
					flag |= lightForUpdate.ProcessOffScreen(position, rayCastMask, value, _offScreenColors);
				}
				if (flag)
				{
					_offScreenMesh.colors32 = _offScreenColors;
				}
			}
		}
		if (_screenMesh != null)
		{
			bool flag2 = false;
			LightForUpdate[] screenLights = _screenLights;
			foreach (LightForUpdate lightForUpdate2 in screenLights)
			{
				flag2 |= lightForUpdate2.Process(_screenColors);
			}
			if (flag2)
			{
				_screenMesh.colors32 = _screenColors;
			}
		}
		if (_shitMesh != null)
		{
			bool flag3 = false;
			LightForUpdate[] shitLights = _shitLights;
			foreach (LightForUpdate lightForUpdate3 in shitLights)
			{
				flag3 |= lightForUpdate3.Process(_shitColors);
			}
			if (flag3)
			{
				_shitMesh.colors32 = _shitColors;
			}
		}
	}

	private Mesh GetMesh(FlareType type)
	{
		int num = 0;
		MultiFlareLight[] lights = Lights;
		foreach (MultiFlareLight multiFlareLight in lights)
		{
			MultiFlareLight.Flare[] flares = multiFlareLight.Flares;
			foreach (MultiFlareLight.Flare flare in flares)
			{
				if (flare.Type == type)
				{
					num++;
				}
			}
		}
		int num2 = num << 2;
		Vector3[] vertices = new Vector3[num2];
		Vector4[] tangents = new Vector4[num2];
		Vector3[] normals = new Vector3[num2];
		Vector2[] array = new Vector2[num2];
		Vector2[] uv = new Vector2[num2];
		Color32[] array2 = new Color32[num2];
		int[] array3 = new int[num * 6];
		int k = 0;
		int num3 = 0;
		for (; k < num; k++)
		{
			int num4 = k << 2;
			array3[num3++] = num4;
			array3[num3++] = num4 + 3;
			array3[num3++] = num4 + 2;
			array3[num3++] = num4 + 2;
			array3[num3++] = num4 + 1;
			array3[num3++] = num4;
		}
		int l = 0;
		int pI = 0;
		for (; l < Lights.Length; l++)
		{
			Lights[l].FillMesh(ref pI, type, Atlas, vertices, tangents, normals, array, uv, array2);
		}
		for (int m = 0; m < num2; m++)
		{
			array2[m].a = byte.MaxValue;
		}
		switch (type)
		{
		case FlareType.OffScreen:
			_offScreenColors = array2;
			break;
		case FlareType.Normal:
			_screenColors = array2;
			break;
		case FlareType.Shit:
			_shitColors = array2;
			break;
		}
		MultiFlareLight[] lights2 = Lights;
		foreach (MultiFlareLight multiFlareLight2 in lights2)
		{
			CalcBounds(multiFlareLight2.transform.position);
		}
		Mesh mesh = new Mesh();
		mesh.vertices = vertices;
		mesh.normals = normals;
		mesh.tangents = tangents;
		mesh.uv = array;
		mesh.uv1 = uv;
		mesh.colors32 = array2;
		mesh.triangles = array3;
		mesh.bounds = _bounds;
		return mesh;
	}

	private void CalcBounds(Vector3 position)
	{
		Vector3 min = _bounds.min;
		Vector3 max = _bounds.max;
		if (!(position.x > min.x) || !(position.y > min.y) || !(position.z > min.z) || !(position.x < max.x) || !(position.y < max.y) || !(position.z < max.z))
		{
			if (position.x < min.x)
			{
				min.x = position.x - 50f;
			}
			if (position.y < min.y)
			{
				min.y = position.y - 50f;
			}
			if (position.z < min.z)
			{
				min.z = position.z - 50f;
			}
			if (position.x > max.x)
			{
				max.x = position.x + 50f;
			}
			if (position.y > max.y)
			{
				max.y = position.y + 50f;
			}
			if (position.z > max.z)
			{
				max.z = position.z + 50f;
			}
			_bounds.SetMinMax(min, max);
		}
	}

	private LightForUpdate[] LightsForUpdateInit(FlareType type)
	{
		LinkedList<LightForUpdate> linkedList = new LinkedList<LightForUpdate>();
		Func<MultiFlareLight, int, int, LightForUpdate> func = LightForUpdate.GetLight;
		if (type == FlareType.OffScreen)
		{
			func = LightForUpdate.GetLightOffScreen;
		}
		int i = 0;
		int num = 0;
		for (; i < Lights.Length; i++)
		{
			int arg = num;
			MultiFlareLight.Flare[] flares = Lights[i].Flares;
			MultiFlareLight.Flare[] array = flares;
			foreach (MultiFlareLight.Flare flare in array)
			{
				if (flare.Type == type)
				{
					num += 4;
				}
			}
			LightForUpdate lightForUpdate = func(Lights[i], arg, num);
			if (lightForUpdate != null)
			{
				linkedList.AddLast(lightForUpdate);
			}
		}
		LightForUpdate[] array2 = new LightForUpdate[linkedList.Count];
		linkedList.CopyTo(array2, 0);
		return array2;
	}
}
