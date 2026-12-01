using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WireSplineGenerator : MonoBehaviour
{
	[Serializable]
	public class Wire
	{
		public Vector3[] Positins;

		public Vector3[] Normals;

		public int Parts;

		private int GetPointCount()
		{
			int num = Parts + 1;
			int num2 = num * (Positins.Length - 1);
			return num2 - (Positins.Length - 2);
		}

		public int GetTrianglesCount(Shape shape)
		{
			int pointCount = GetPointCount();
			return shape.TrisA.Length * 6 * pointCount;
		}

		public int GetVerticesCount(Shape shape)
		{
			int pointCount = GetPointCount();
			return shape.Vertices.Length * pointCount;
		}

		public void Generate(Shape shape, int vIndex, int tIndex, int[] triangles, Vector3[] positions, Vector2[] uv0, float error)
		{
			Generate(shape, GenerateVecs(Optimize(GetPoints(this), error)), vIndex, tIndex, triangles, positions, uv0);
		}

		public Point[] GenerateVecs(Vector3[] positions)
		{
			int num = positions.Length;
			int num2 = num - 1;
			Point[] array = new Point[num];
			Vector3[] array2 = new Vector3[num];
			Vector3[] array3 = new Vector3[num];
			Vector3[] array4 = new Vector3[num];
			ref Vector3 reference = ref array2[0];
			reference = (positions[1] - positions[0]).normalized;
			ref Vector3 reference2 = ref array2[num2];
			reference2 = (positions[num2] - positions[num2 - 1]).normalized;
			for (int i = 1; i < num2; i++)
			{
				ref Vector3 reference3 = ref array2[i];
				reference3 = (positions[i + 1] - positions[i - 1]).normalized;
			}
			if (array2[0].y > 0.9f || array2[0].y < -0.9f)
			{
				ref Vector3 reference4 = ref array3[0];
				reference4 = new Vector3(-1f, 0f, 0f);   // REWRITE 4.1b-2: Unity +x in Godot space
			}
			else
			{
				ref Vector3 reference5 = ref array3[0];
				reference5 = new Vector3(0f, 1f, 0f);
			}
			ref Vector3 reference6 = ref array4[0];
			reference6 = Vector3.Cross(array2[0], array3[0]).normalized;
			ref Vector3 reference7 = ref array3[0];
			reference7 = Vector3.Cross(array2[0], array4[0]).normalized;
			for (int j = 1; j < num; j++)
			{
				ref Vector3 reference8 = ref array4[j];
				reference8 = Vector3.Cross(array2[j], -array3[j - 1]).normalized;
				ref Vector3 reference9 = ref array3[j];
				reference9 = Vector3.Cross(array2[j], array4[j]).normalized;
			}
			for (int k = 0; k < num; k++)
			{
				ref Point reference10 = ref array[k];
				reference10 = new Point
				{
					Position = positions[k],
					Right = array4[k],
					Upward = array3[k]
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

	public float Error = 0.05f;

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
				wire2.Generate(shape, num4, num3, triangles, array, array2, Error);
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

	private static Vector3[] GetPoints(Wire wire)
	{
		int num = wire.Parts + 1;
		int num2 = num * (wire.Positins.Length - 1);
		num2 -= wire.Positins.Length - 2;
		Vector3[] array = new Vector3[num2];
		float num3 = 1f / (float)wire.Parts;
		Vector3[] positins = wire.Positins;
		Vector3[] normals = wire.Normals;
		int i = 1;
		int num4 = 0;
		for (; i < positins.Length; i++)
		{
			Vector3 p = positins[i - 1];
			Vector3 p2 = positins[i];
			Vector3 n = normals[i - 1];
			Vector3 n2 = normals[i];
			float num5 = 0f;
			int num6 = 0;
			while (num6 < num)
			{
				ref Vector3 reference = ref array[num4];
				reference = GetCurve(num5, p, n, n2, p2);
				num5 += num3;
				num6++;
				num4++;
			}
			num4--;
		}
		return array;
	}

	public static Vector3[] GetPoints(Vector3 p0, Vector3 p1, Vector3 n0, Vector3 n1, int parts)
	{
		int num = parts + 1;
		float num2 = 1f / (float)parts;
		Vector3[] array = new Vector3[num];
		float num3 = 0f;
		for (int i = 0; i < num; i++)
		{
			ref Vector3 reference = ref array[i];
			reference = GetCurve(num3, p0, n0, n1, p1);
			num3 += num2;
		}
		return array;
	}

	private static Vector3[] Optimize(Vector3[] points, float error)
	{
		LinkedList<Vector3> linkedList = new LinkedList<Vector3>(points);
		int num = int.MaxValue;
		while (linkedList.Count < num)
		{
			num = linkedList.Count;
			Optimize(linkedList, error);
			error *= 0.5f;
		}
		points = new Vector3[linkedList.Count];
		linkedList.CopyTo(points, 0);
		return points;
	}

	private static void Optimize(LinkedList<Vector3> points, float error)
	{
		LinkedListNode<Vector3> linkedListNode = points.First;
		while (linkedListNode.Next != null && linkedListNode.Next.Next != null)
		{
			Vector3 value = linkedListNode.Value;
			Vector3 value2 = linkedListNode.Next.Next.Value;
			Vector3 value3 = linkedListNode.Next.Value;
			Vector3 onNormal = value2 - value;
			Vector3 vector = value3 - value;
			Vector3 vector2 = Vector3.Project(vector, onNormal);
			float num = (vector - vector2).magnitude / onNormal.magnitude;
			if (num < error)
			{
				points.Remove(linkedListNode.Next);
			}
			linkedListNode = linkedListNode.Next;
		}
	}

	public static Vector3 GetCurve(float t, Vector3 p0, Vector3 n0, Vector3 n1, Vector3 p1)
	{
		return Hermite(t, p0, n0, n1, p1);
	}

	private static Vector3 Hermite(float t, Vector3 p0, Vector3 m0, Vector3 m1, Vector3 p1)
	{
		float num = t * t;
		float num2 = num * t;
		float num3 = 3f * num;
		float num4 = 2f * num2;
		return (num4 - num3 + 1f) * p0 + (num2 - 2f * num + t) * m0 + (num3 - num4) * p1 + (num2 - num) * m1;
	}

	private static Vector3 Bezier(float t, Vector3 p0, Vector3 n0, Vector3 n1, Vector3 p1)
	{
		float num = 1f - t;
		float num2 = num * num;
		float num3 = num2 * num;
		float num4 = t * t;
		float num5 = num4 * t;
		return num3 * p0 + num2 * t * n0 + num * num4 * n1 + num5 * p1;
	}
}
