using System;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WireGenerator : MonoBehaviour
{
	[Serializable]
	public class Wire
	{
		public Vector3 A;

		public Vector3 B;

		public float Gravity;

		public int Parts;

		public int GetTrianglesCount(Shape shape)
		{
			return shape.TrisA.Length * 6 * Parts;
		}

		public int GetVerticesCount(Shape shape)
		{
			return shape.Vertices.Length * (Parts + 1);
		}

		public void Generate(Shape shape, int vIndex, int tIndex, int[] triangles, Vector3[] positions, Vector2[] uv0)
		{
			Generate(shape, GenerateVecs(), vIndex, tIndex, triangles, positions, uv0);
		}

		public Vector3[] GetPoints()
		{
			int parts = Parts;
			int num = parts + 1;
			Vector3[] array = new Vector3[num];
			Vector3 a = A;
			Vector3 b = B;
			Vector3 vector = b - a;
			float num2 = 1f / (float)parts;
			Vector3 vector2 = vector * num2;
			Vector3 vector3 = a;
			for (int i = 0; i < num; i++)
			{
				array[i] = vector3;
				vector3 += vector2;
			}
			float num3 = 0f;
			for (int j = 0; j < num; j++)
			{
				float num4 = Godot.Mathf.Abs(0.5f - num3) * 2f;
				array[j].y -= (1f - num4 * num4) * Gravity;
				num3 += num2;
			}
			return array;
		}

		public Point[] GenerateVecs()
		{
			int parts = Parts;
			int num = parts + 1;
			Point[] array = new Point[num];
			Vector3[] array2 = new Vector3[num];
			Vector3[] array3 = new Vector3[num];
			Vector3[] array4 = new Vector3[num];
			Vector3 a = A;
			Vector3 b = B;
			Vector3 vector = b - a;
			float num2 = 1f / (float)parts;
			Vector3 vector2 = vector * num2;
			Vector3 normalized = new Vector3(0f - vector.z, 0f, vector.x).normalized;   // REWRITE 4.1b-2: S of Unity's perpendicular
			Vector3 vector3 = a;
			for (int i = 0; i < num; i++)
			{
				array2[i] = vector3;
				vector3 += vector2;
			}
			float num3 = 0f;
			for (int j = 0; j < num; j++)
			{
				float num4 = Godot.Mathf.Abs(0.5f - num3) * 2f;
				array2[j].y -= (1f - num4 * num4) * Gravity;
				num3 += num2;
			}
			ref Vector3 reference = ref array3[0];
			reference = (array2[1] - array2[0]).normalized;
			ref Vector3 reference2 = ref array3[parts];
			reference2 = (array2[parts] - array2[parts - 1]).normalized;
			for (int k = 1; k < parts; k++)
			{
				ref Vector3 reference3 = ref array3[k];
				reference3 = (array2[k + 1] - array2[k - 1]).normalized;
			}
			for (int l = 0; l < num; l++)
			{
				ref Vector3 reference4 = ref array4[l];
				reference4 = Vector3.Cross(array3[l], normalized).normalized;
			}
			for (int m = 0; m < num; m++)
			{
				ref Point reference5 = ref array[m];
				reference5 = new Point
				{
					Position = array2[m],
					Right = normalized,
					Upward = array4[m]
				};
			}
			return array;
		}

		public static void Generate(Shape shape, Point[] points, int vIndex, int tIndex, int[] triangles, Vector3[] positions, Vector2[] uv0)
		{
			int num = vIndex;
			int num2 = tIndex;
			for (int i = 0; i < points.Length; i++)
			{
				Point point = points[i];
				for (int j = 0; j < shape.Vertices.Length; j++)
				{
					ref Vector3 reference = ref positions[num + j];
					reference = point.Position + shape.Vertices[j].x * point.Right + shape.Vertices[j].y * point.Upward;
				}
				if (shape.Uv != null)
				{
					for (int k = 0; k < shape.Vertices.Length; k++)
					{
						ref Vector2 reference2 = ref uv0[num + k];
						reference2 = new Vector2(shape.Uv[k], 0f);
					}
				}
				if (i != 0)
				{
					for (int l = 0; l < shape.TrisA.Length; l++)
					{
						int num3 = num + shape.TrisA[l];
						int num4 = num3 - shape.Vertices.Length;
						int num5 = num + shape.TrisB[l];
						int num6 = num5 - shape.Vertices.Length;
						int num7 = num2 + l * 6;
						triangles[num7] = num3;
						triangles[num7 + 1] = num4;
						triangles[num7 + 2] = num6;
						triangles[num7 + 3] = num6;
						triangles[num7 + 4] = num5;
						triangles[num7 + 5] = num3;
					}
					num2 += shape.TrisA.Length * 6;
				}
				num += shape.Vertices.Length;
			}
		}
	}

	public class Shape
	{
		public Vector2[] Vertices;

		public float[] Uv;

		public int[] TrisA;

		public int[] TrisB;
	}

	public struct Point
	{
		public Vector3 Position;

		public Vector3 Upward;

		public Vector3 Right;
	}

	public Wire[] Wires;

	public int ShapeDetails = 5;

	public float ShapeSize = 0.1f;

	private MeshFilter _meshFilter;

	public Mesh Mesh;

	private static Shape CreateShape(int details, float size)
	{
		Shape shape = new Shape();
		if (details > 2)
		{
			shape.Vertices = new Vector2[details];
			float num = (float)Math.PI * 2f / (float)details;
			float num2 = 0f;
			for (int i = 0; i < details; i++)
			{
				ref Vector2 reference = ref shape.Vertices[i];
				reference = new Vector2(Godot.Mathf.Sin(num2), Godot.Mathf.Cos(num2)) * size;
				num2 += num;
			}
			shape.TrisA = new int[details];
			shape.TrisB = new int[details];
			for (int j = 0; j < details; j++)
			{
				shape.TrisA[j] = j;
				shape.TrisB[j] = ((j <= 0) ? (details - 1) : (j - 1));
			}
		}
		else if (details == 2)
		{
			shape.Vertices = new Vector2[4]
			{
				new Vector2(0f, size),
				new Vector2(0f, 0f - size),
				new Vector2(size, 0f),
				new Vector2(0f - size, 0f)
			};
			shape.Uv = new float[4] { 0f, 1f, 0f, 1f };
			shape.TrisA = new int[2] { 0, 2 };
			shape.TrisB = new int[2] { 1, 3 };
		}
		else if (details == 1)
		{
			shape.Vertices = new Vector2[2]
			{
				new Vector2(0f, size),
				new Vector2(0f, 0f - size)
			};
			shape.Uv = new float[2] { 0f, 1f };
			shape.TrisA = new int[1];
			shape.TrisB = new int[1] { 1 };
		}
		else if (details < 1)
		{
			shape.Vertices = new Vector2[2]
			{
				new Vector2(size, 0f),
				new Vector2(0f - size, 0f)
			};
			shape.Uv = new float[2] { 0f, 1f };
			shape.TrisA = new int[1];
			shape.TrisB = new int[1] { 1 };
		}
		return shape;
	}

	public void Generate()
	{
		if (Wires != null && Wires.Length != 0)
		{
			Shape shape = CreateShape(ShapeDetails, ShapeSize);
			int num = 0;
			int num2 = 0;
			Wire[] wires = Wires;
			foreach (Wire wire in wires)
			{
				num += wire.GetTrianglesCount(shape);
				num2 += wire.GetVerticesCount(shape);
			}
			int[] triangles = new int[num];
			Vector3[] array = new Vector3[num2];
			Vector2[] array2 = new Vector2[num2];
			int num3 = 0;
			int num4 = 0;
			Wire[] wires2 = Wires;
			foreach (Wire wire2 in wires2)
			{
				wire2.Generate(shape, num4, num3, triangles, array, array2);
				num3 += wire2.GetTrianglesCount(shape);
				num4 += wire2.GetVerticesCount(shape);
			}
			if (_meshFilter == null)
			{
				_meshFilter = GetComponent<MeshFilter>() ?? gameObject.AddComponent<MeshFilter>();
			}
			if (Mesh == null)
			{
				_meshFilter.mesh = (Mesh = new Mesh
				{
					vertices = array,
					triangles = triangles,
					uv = array2
				});
			}
			else
			{
				Mesh.Clear();
				Mesh.vertices = array;
				Mesh.triangles = triangles;
				Mesh.uv = array2;
			}
			Mesh.RecalculateBounds();
			Mesh.RecalculateNormals();
		}
	}
}
