using System.Collections.Generic;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(MeshFilter))]
public class DecalSystem : MonoBehaviour
{
	private class Decal
	{
		public int Pos4;

		public Vector3[] Vertices = new Vector3[4];

		public Vector3 Normal;

		public Vector4 Tangent;

		public Vector2 Uv2Val;

		public Vector2[] Uv;

		public void FastCalcWithoutRotation(Vector3 position, Vector3 normal, float radius)
		{
			Vector3 vector;
			Vector3 vector2;
			float num;
			if (normal.x < 0.95f && normal.x > -0.95f)
			{
				vector = new Vector3(0f, normal.z, 0f - normal.y);
				num = radius / Godot.Mathf.Sqrt(vector.y * vector.y + vector.z * vector.z);
				vector2 = -new Vector3(normal.y * (0f - normal.y) - normal.z * normal.z, (0f - normal.x) * (0f - normal.y), normal.x * normal.z);   // REWRITE 4.1b-2: hand-written cross, mirrored (= S of Unity's)
			}
			else
			{
				vector = new Vector3(0f - normal.z, 0f, normal.x);
				num = radius / Godot.Mathf.Sqrt(vector.x * vector.x + vector.z * vector.z);
				vector2 = new Vector3(normal.y * vector.z, normal.z * vector.x - normal.x * vector.z, (0f - normal.y) * vector.x);
				vector = -vector;   // REWRITE 4.1b-2: S of Unity's perpendicular (vector2 above, from the unmirrored one, already is)
			}
			vector *= num;
			vector2 *= num;
			ref Vector3 reference = ref Vertices[0];
			reference = position - vector;
			ref Vector3 reference2 = ref Vertices[1];
			reference2 = position - vector2;
			ref Vector3 reference3 = ref Vertices[2];
			reference3 = position + vector;
			ref Vector3 reference4 = ref Vertices[3];
			reference4 = position + vector2;
			num = 0.7071f / radius;
			Tangent = new Vector4((Vertices[3].x - Vertices[0].x) * num, (Vertices[3].y - Vertices[0].y) * num, (Vertices[3].z - Vertices[0].z) * num, -1f);
			Normal = normal;
		}

		public void Calc(Vector3 position, Vector3 normal, float radius)
		{
			Vector3 vector = Vector3.Cross(normal, FastRndom.VectorNormalized());
			vector *= radius / vector.magnitude;
			Vector3 vector2 = Vector3.Cross(normal, vector);
			ref Vector3 reference = ref Vertices[0];
			reference = position - vector;
			ref Vector3 reference2 = ref Vertices[1];
			reference2 = position - vector2;
			ref Vector3 reference3 = ref Vertices[2];
			reference3 = position + vector;
			ref Vector3 reference4 = ref Vertices[3];
			reference4 = position + vector2;
			float num = 0.7071f / radius;
			Tangent = new Vector4((Vertices[3].x - Vertices[0].x) * num, (Vertices[3].y - Vertices[0].y) * num, (Vertices[3].z - Vertices[0].z) * num, -1f);
			Normal = normal;
		}

		public void Update(Vector3[] vertices, Vector3[] normals, Vector4[] tangents)
		{
			for (int i = 0; i < 4; i++)
			{
				int num = Pos4 + i;
				ref Vector3 reference = ref vertices[num];
				reference = Vertices[i];
				ref Vector3 reference2 = ref normals[num];
				reference2 = Normal;
				ref Vector4 reference3 = ref tangents[num];
				reference3 = Tangent;
			}
		}

		public void Update(Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector2[] uv)
		{
			for (int i = 0; i < 4; i++)
			{
				int num = Pos4 + i;
				ref Vector3 reference = ref vertices[num];
				reference = Vertices[i];
				ref Vector3 reference2 = ref normals[num];
				reference2 = Normal;
				ref Vector4 reference3 = ref tangents[num];
				reference3 = Tangent;
				ref Vector2 reference4 = ref uv[num];
				reference4 = Uv[i];
			}
		}
	}

	public int Count = 2048;

	public float SizeMin = 1f;

	public float SizeRandomRange;

	private bool _sizeRandom;

	public int TileSheetRows = 1;

	public int TileSheetColumns = 1;

	private Vector2[][] _tiles;

	private int _tilesCount = 1;

	private bool _updateUv;

	private LinkedList<Decal> _changedDecals;

	private int _currentDecalId;

	private Decal[] _decals;

	private Vector3[] _vertices;

	private Vector3[] _normals;

	private Vector4[] _tangents;

	private Vector2[] _uv;

	private Vector2[] _uv2Vals;

	private int[] _triangles;

	private Mesh _mesh;

	private Vector3 _bMin = Vector3.zero;

	private Vector3 _bMax = Vector3.zero;

	private void Awake()
	{
		_sizeRandom = SizeRandomRange > float.Epsilon;
		_changedDecals = new LinkedList<Decal>();
		_decals = new Decal[Count];
		for (int i = 0; i < Count; i++)
		{
			_decals[i] = new Decal();
			_decals[i].Pos4 = i << 2;
		}
		int num = Count << 2;
		_vertices = new Vector3[num];
		_normals = new Vector3[num];
		_tangents = new Vector4[num];
		_uv = new Vector2[num];
		_uv2Vals = new Vector2[num];
		_triangles = new int[Count * 6];
		int j = 0;
		int num2 = 0;
		for (; j < Count; j++)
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
		for (; k < Count; k++)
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
		_tilesCount = TileSheetRows * TileSheetColumns;
		_updateUv = _tilesCount > 1;
		if (_updateUv)
		{
			_tiles = new Vector2[_tilesCount][];
			float num5 = 1f / (float)TileSheetRows;
			float num6 = 1f / (float)TileSheetColumns;
			int l = 0;
			int num7 = 0;
			int num8 = 0;
			for (; l < _tilesCount; l++)
			{
				float x = num5 * (float)num7;
				float x2 = num5 * (float)(num7 + 1);
				float y = num6 * (float)num8;
				float y2 = num6 * (float)(num8 + 1);
				_tiles[l] = new Vector2[4];
				ref Vector2 reference5 = ref _tiles[l][0];
				reference5 = new Vector2(x, y);
				ref Vector2 reference6 = ref _tiles[l][1];
				reference6 = new Vector2(x, y2);
				ref Vector2 reference7 = ref _tiles[l][2];
				reference7 = new Vector2(x2, y2);
				ref Vector2 reference8 = ref _tiles[l][3];
				reference8 = new Vector2(x2, y);
				num7++;
				if (num7 >= TileSheetRows)
				{
					num8++;
					num7 = 0;
				}
			}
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
	}

	private void LateUpdate()
	{
		if (_changedDecals.Count == 0)
		{
			return;
		}
		if (_updateUv)
		{
			foreach (Decal changedDecal in _changedDecals)
			{
				changedDecal.Update(_vertices, _normals, _tangents, _uv);
			}
		}
		else
		{
			foreach (Decal changedDecal2 in _changedDecals)
			{
				changedDecal2.Update(_vertices, _normals, _tangents);
			}
		}
		_changedDecals.Clear();
		_mesh.vertices = _vertices;
		_mesh.normals = _normals;
		if (_updateUv)
		{
			_mesh.uv = _uv;
		}
		_mesh.tangents = _tangents;
	}

	public void Clear()
	{
		_vertices = new Vector3[Count << 2];
		_mesh.vertices = _vertices;
		_mesh.bounds = new Bounds(Vector3.zero, Vector3.zero);
		_bMin = Vector3.zero;
		_bMax = Vector3.zero;
		_changedDecals.Clear();
	}

	public void Add(Vector3 position, Vector3 normal)
	{
		float radius = ((!_sizeRandom) ? SizeMin : (SizeMin + FastRndom.Float() * SizeRandomRange));
		Decal decal = _decals[_currentDecalId];
		if (++_currentDecalId >= Count)
		{
			_currentDecalId = 0;
		}
		_changedDecals.AddLast(decal);
		decal.Calc(position, normal, radius);
		if (_updateUv)
		{
			decal.Uv = _tiles[FastRndom.Int(_tilesCount)];
		}
		CalcBounds(position);
	}

	public void Add(Vector3 position, Vector3 normal, int tile)
	{
		float radius = ((!_sizeRandom) ? SizeMin : (SizeMin + FastRndom.Float() * SizeRandomRange));
		Decal decal = _decals[_currentDecalId];
		if (++_currentDecalId >= Count)
		{
			_currentDecalId = 0;
		}
		_changedDecals.AddLast(decal);
		decal.Calc(position, normal, radius);
		decal.Uv = _tiles[tile];
		CalcBounds(position);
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
