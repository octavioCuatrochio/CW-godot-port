using System.Collections.Generic;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class TracerSystem : MonoBehaviour
{
	private class Particle
	{
		public int Pos4;

		public Vector3[] Vertices = new Vector3[8];

		public Vector2 Uv2Val;

		public Color32 Color;

		public void Calc(Vector3 start, Vector3 end, float size, float time, Color32 color)
		{
			Vector3 vector = (start - end).normalized * size;
			Vector3 vector2 = new Vector3(0f - vector.z, 0f, vector.x);
			Vector3 vector3 = new Vector3(vector.y * vector2.z, vector.z * vector2.x - vector.x * vector2.z, (0f - vector.y) * vector2.x) * 3f;
			vector2 = -vector2;   // REWRITE 4.1b-2: S of Unity's perpendicular (vector3, from the unmirrored one, already is)
			ref Vector3 reference = ref Vertices[0];
			reference = start + vector2;
			ref Vector3 reference2 = ref Vertices[1];
			reference2 = start - vector2;
			ref Vector3 reference3 = ref Vertices[2];
			reference3 = end - vector2;
			ref Vector3 reference4 = ref Vertices[3];
			reference4 = end + vector2;
			ref Vector3 reference5 = ref Vertices[4];
			reference5 = start + vector3;
			ref Vector3 reference6 = ref Vertices[5];
			reference6 = start - vector3;
			ref Vector3 reference7 = ref Vertices[6];
			reference7 = end - vector3;
			ref Vector3 reference8 = ref Vertices[7];
			reference8 = end + vector3;
			Uv2Val.x = CW.Port.GameTime.time;
			Uv2Val.y = time;
			Color = color;
		}

		public void Update(Vector3[] vertices, Vector2[] uv2, Color32[] colors)
		{
			for (int i = 0; i < 8; i++)
			{
				int num = Pos4 + i;
				ref Vector3 reference = ref vertices[num];
				reference = Vertices[i];
				ref Vector2 reference2 = ref uv2[num];
				reference2 = Uv2Val;
				ref Color32 reference3 = ref colors[num];
				reference3 = Color;
			}
		}
	}

	public int Count = 128;

	public float Size = 0.3f;

	private int _count2;

	private LinkedList<Particle> _changedParticles;

	private Particle[] _particles;

	private int _currentParticleId;

	private Vector3[] _vertices;

	private Vector3[] _normals;

	private Vector4[] _tangents;

	private Vector2[] _uv;

	private Vector2[] _uv2Vals;

	private Color32[] _colors;

	private int[] _triangles;

	private Mesh _mesh;

	private Vector3 _bMin = Vector3.zero;

	private Vector3 _bMax = Vector3.zero;

	private Material _material;

	private void Awake()
	{
		_count2 = Count << 1;
		_changedParticles = new LinkedList<Particle>();
		_particles = new Particle[Count];
		for (int i = 0; i < Count; i++)
		{
			_particles[i] = new Particle();
			_particles[i].Pos4 = i << 3;
		}
		int num = _count2 << 2;
		_vertices = new Vector3[num];
		_normals = new Vector3[num];
		_tangents = new Vector4[num];
		_uv = new Vector2[num];
		_uv2Vals = new Vector2[num];
		_colors = new Color32[num];
		_triangles = new int[_count2 * 6];
		int j = 0;
		int num2 = 0;
		for (; j < _count2; j++)
		{
			int num3 = j << 2;
			_triangles[num2++] = num3;
			_triangles[num2++] = num3 + 1;
			_triangles[num2++] = num3 + 2;
			_triangles[num2++] = num3 + 2;
			_triangles[num2++] = num3 + 3;
			_triangles[num2++] = num3;
		}
		int k = 0;
		int num4 = 0;
		for (; k < _count2; k++)
		{
			ref Vector2 reference = ref _uv[num4++];
			reference = new Vector2(0f, 0f);
			ref Vector2 reference2 = ref _uv[num4++];
			reference2 = new Vector2(0f, 1f);
			ref Vector2 reference3 = ref _uv[num4++];
			reference3 = new Vector2(1f, 1f);
			ref Vector2 reference4 = ref _uv[num4++];
			reference4 = new Vector2(1f, 0f);
		}
		_mesh = new Mesh
		{
			vertices = _vertices,
			normals = _normals,
			tangents = _tangents,
			uv = _uv,
			uv2 = _uv2Vals,
			triangles = _triangles
		};
		_mesh.MarkDynamic();
		_mesh.bounds = new Bounds(Vector3.zero, Vector3.zero);
		GetComponent<MeshFilter>().mesh = _mesh;
		_material = GetComponent<Renderer>().sharedMaterial;
	}

	private void LateUpdate()
	{
		if (_changedParticles.Count == 0)
		{
			return;
		}
		foreach (Particle changedParticle in _changedParticles)
		{
			changedParticle.Update(_vertices, _uv2Vals, _colors);
		}
		_changedParticles.Clear();
		_mesh.vertices = _vertices;
		_mesh.uv1 = _uv2Vals;
		_mesh.colors32 = _colors;
	}

	private void Update()
	{
		float time = CW.Port.GameTime.time;
		_material.SetFloat("_TimeTime", time);
	}

	public void Add(Vector3 start, Vector3 end, Color32 color)
	{
		if (_particles != null)
		{
			Particle particle = _particles[_currentParticleId];
			if (++_currentParticleId >= Count)
			{
				_currentParticleId = 0;
			}
			_changedParticles.AddLast(particle);
			particle.Calc(start, end, Size, 1f, color);
			CalcBounds(start);
			CalcBounds(end);
		}
	}

	public void Add(Vector3 start, Vector3 end, Color32 color, float size, float time = 1f)
	{
		if (_particles != null)
		{
			Particle particle = _particles[_currentParticleId];
			if (++_currentParticleId >= Count)
			{
				_currentParticleId = 0;
			}
			_changedParticles.AddLast(particle);
			particle.Calc(start, end, size, time, color);
			CalcBounds(start);
			CalcBounds(end);
		}
	}

	private void CalcBounds(Vector3 position)
	{
		if (!(position.x > _bMin.x) || !(position.y > _bMin.y) || !(position.z > _bMin.z) || !(position.x < _bMax.x) || !(position.y < _bMax.y) || !(position.z < _bMax.z))
		{
			if (position.x < _bMin.x)
			{
				_bMin.x = position.x - 50f;
			}
			if (position.y < _bMin.y)
			{
				_bMin.y = position.y - 50f;
			}
			if (position.z < _bMin.z)
			{
				_bMin.z = position.z - 50f;
			}
			if (position.x > _bMax.x)
			{
				_bMax.x = position.x + 50f;
			}
			if (position.y > _bMax.y)
			{
				_bMax.y = position.y + 50f;
			}
			if (position.z > _bMax.z)
			{
				_bMax.z = position.z + 50f;
			}
			_mesh.bounds = new Bounds
			{
				min = _bMin,
				max = _bMax
			};
		}
	}
}
