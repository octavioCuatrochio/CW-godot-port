using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[ExecuteInEditMode]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class LocalDustParticlesParent : MonoBehaviour
{
	public LocalDustParticles[] Childs;

	public float TimeSpeed;

	public float Size;

	public int QuadTileSetSide = 2;

	public float UvTilePadding;

	private Material _material;

	private static Vector2 _size;

	private Vector3 _time = new Vector3(41.234f, 50.43f, 60.753f);

	private float _editorLastTime;

	private void Awake()
	{
		GenerateMesh();
	}

	public void GenerateMesh()
	{
		_material = renderer.sharedMaterial;
		_size = new Vector2(Size, Size);
		Vector2[][] tileUv = GetTileUv(QuadTileSetSide, QuadTileSetSide, UvTilePadding);
		Childs = Remove(Childs, (LocalDustParticles ldp) => !ldp);
		if (Childs.Length == 0)
		{
			return;
		}
		int num = 0;
		LocalDustParticles[] childs = Childs;
		foreach (LocalDustParticles localDustParticles in childs)
		{
			num += localDustParticles.Count;
		}
		Vector3[] array = new Vector3[num << 2];
		Vector4[] tangents = new Vector4[num << 2];
		Vector2[] array2 = new Vector2[num << 2];
		Vector2[] uv = new Vector2[num << 2];
		Color32[] array3 = new Color32[num << 2];
		int[] triangles = new int[num * 6];
		int num3 = 0;
		Bounds bounds = new Bounds(Childs[0].transform.position, Vector3.zero);
		LocalDustParticles[] childs2 = Childs;
		foreach (LocalDustParticles localDustParticles2 in childs2)
		{
			Transform transform = localDustParticles2.transform;
			Matrix4x4 localToWorldMatrix = transform.localToWorldMatrix;
			float sideSpeed = localDustParticles2.SideSpeed;
			Bounds bounds2 = new Bounds(transform.position, transform.localScale * (1.5f + sideSpeed));
			bounds.Encapsulate(bounds2);
			int count = localDustParticles2.Count;
			Vector2[][] rotatedShifts = GetRotatedShifts(_size, 6, localDustParticles2.SizeRandomness);
			Color32[] randomColors = GetRandomColors(localDustParticles2.ParticlesColor, 16, localDustParticles2.AlphaRandomness);
			for (int num5 = 0; num5 < count; num5++)
			{
				GetPlane(num3++, triangles, array, array2, uv, tangents, array3, localToWorldMatrix, sideSpeed, tileUv, rotatedShifts, randomColors);
			}
		}
		base.transform.position = Vector3.zero;
		Mesh mesh = new Mesh();
		mesh.vertices = array;
		mesh.triangles = triangles;
		mesh.uv = array2;
		mesh.uv1 = uv;
		mesh.tangents = tangents;
		mesh.colors32 = array3;
		mesh.bounds = bounds;
		Mesh mesh2 = mesh;
		GetComponent<MeshFilter>().mesh = mesh2;
	}

	private void GetPlane(int i, int[] triangles, Vector3[] positions, Vector2[] uv0, Vector2[] uv1, Vector4[] tangents, Color32[] colors, Matrix4x4 matrix, float sideSpeed, Vector2[][] uvs, Vector2[][] shifts, Color32[] rndColors)
	{
		int num = i << 2;
		int num2 = num++;
		int num3 = num++;
		int num4 = num++;
		int num5 = num;
		int num6 = i * 6;
		triangles[num6++] = num2;
		triangles[num6++] = num3;
		triangles[num6++] = num5;
		triangles[num6++] = num5;
		triangles[num6++] = num4;
		triangles[num6] = num2;
		Vector3 vector = matrix.MultiplyPoint(new Vector3(CW.Port.Random.value - 0.5f, CW.Port.Random.value - 0.5f, CW.Port.Random.value - 0.5f));
		ref Vector3 reference = ref positions[num2];
		ref Vector3 reference2 = ref positions[num3];
		ref Vector3 reference3 = ref positions[num4];
		reference = (reference2 = (reference3 = (positions[num5] = vector)));
		ref Vector4 reference4 = ref tangents[num2];
		ref Vector4 reference5 = ref tangents[num3];
		ref Vector4 reference6 = ref tangents[num4];
		ref Vector4 reference7 = ref tangents[num5];
		reference4 = (reference5 = (reference6 = (reference7 = new Vector4(CW.Port.Random.value * 3f, CW.Port.Random.value * 3f, CW.Port.Random.value * 3f, (0.1f + CW.Port.Random.value * 0.2f) * sideSpeed))));
		ref Color32 reference8 = ref colors[num2];
		ref Color32 reference9 = ref colors[num3];
		ref Color32 reference10 = ref colors[num4];
		ref Color32 reference11 = ref colors[num5];
		reference8 = (reference9 = (reference10 = (reference11 = rndColors[CW.Port.Random.Range(0, rndColors.Length - 1)])));
		Vector2[] array = uvs[CW.Port.Random.Range(0, uvs.Length - 1)];
		ref Vector2 reference12 = ref uv0[num2];
		reference12 = array[0];
		ref Vector2 reference13 = ref uv0[num3];
		reference13 = array[1];
		ref Vector2 reference14 = ref uv0[num4];
		reference14 = array[2];
		ref Vector2 reference15 = ref uv0[num5];
		reference15 = array[3];
		Vector2[] array2 = shifts[CW.Port.Random.Range(0, shifts.Length - 1)];
		ref Vector2 reference16 = ref uv1[num2];
		reference16 = array2[0];
		ref Vector2 reference17 = ref uv1[num3];
		reference17 = array2[1];
		ref Vector2 reference18 = ref uv1[num4];
		reference18 = array2[2];
		ref Vector2 reference19 = ref uv1[num5];
		reference19 = array2[3];
	}

	private Color32[] GetRandomColors(Color color, int count, float randomnessAlpha)
	{
		float min = color.a - randomnessAlpha;
		float max = color.a + randomnessAlpha;
		Color32[] array = new Color32[count];
		for (int i = 0; i < count; i++)
		{
			color.a = CW.Port.Random.Range(min, max);
			ref Color32 reference = ref array[i];
			reference = color;
		}
		return array;
	}

	private void Update()
	{
		float num = CW.Port.GameTime.deltaTime * TimeSpeed;
		float num2 = 0.5f * num;
		_time += new Vector3(num, num, num);
		_time += new Vector3(1f + Mathf.PerlinNoise(_time.y, 0.5f), 1f + Mathf.PerlinNoise(_time.z, 743f), 1f + Mathf.PerlinNoise(_time.x, -424f)) * num2;
		_material.SetVector("_SelfTime", new Vector4(_time.x, _time.y, _time.z, 0f));
	}

	private static Vector2[][] GetRotatedShifts(Vector2 size, int steps, float randomnessSize)
	{
		Vector2[][] array = new Vector2[steps][];
		float num = (float)Math.PI * 2f / (float)steps;
		float num2 = 0f;
		for (int i = 0; i < steps; i++)
		{
			float num3 = CW.Port.Random.Range(1f - randomnessSize, 1f + randomnessSize);
			Vector2 vector = new Vector2(Godot.Mathf.Sin(num2), Godot.Mathf.Cos(num2));
			vector.x *= size.x * num3;
			vector.y *= size.y * num3;
			Vector2 vector2 = new Vector2(vector.y, 0f - vector.x);
			num2 += num;
			array[i] = new Vector2[4]
			{
				vector,
				-vector2,
				vector2,
				-vector
			};
		}
		return array;
	}

	private static Vector2[][] GetTileUv(int width, int heigth, float padding = 0f)
	{
		int num = width * heigth;
		Vector2[][] array = new Vector2[num][];
		float num2 = 1f / (float)width;
		float num3 = 1f / (float)heigth;
		float num4 = padding * num2;
		float num5 = (1f - padding) * num2;
		float num6 = padding * num3;
		float num7 = (1f - padding) * num3;
		int num8 = 0;
		for (int i = 0; i < width; i++)
		{
			for (int j = 0; j < heigth; j++)
			{
				Vector2[] array2 = new Vector2[4];
				float x = (float)i * num2 + num4;
				float x2 = (float)i * num2 + num5;
				float y = (float)j * num3 + num6;
				float y2 = (float)j * num3 + num7;
				ref Vector2 reference = ref array2[0];
				reference = new Vector2(x, y);
				ref Vector2 reference2 = ref array2[1];
				reference2 = new Vector2(x, y2);
				ref Vector2 reference3 = ref array2[2];
				reference3 = new Vector2(x2, y);
				ref Vector2 reference4 = ref array2[3];
				reference4 = new Vector2(x2, y2);
				array[num8++] = array2;
			}
		}
		return array;
	}

	private static T[] Remove<T>(T[] array, Func<T, bool> needToRemove)
	{
		LinkedList<T> linkedList = new LinkedList<T>(array);
		for (LinkedListNode<T> linkedListNode = linkedList.First; linkedListNode != null; linkedListNode = linkedListNode.Next)
		{
			if (needToRemove(linkedListNode.Value))
			{
				linkedList.Remove(linkedListNode);
			}
		}
		array = new T[linkedList.Count];
		linkedList.CopyTo(array, 0);
		return array;
	}

	private static Texture2D[] GetTextures(Texture3D tex)
	{
		Color[] pixels = tex.GetPixels();
		int width = tex.width;
		int height = tex.height;
		int depth = tex.depth;
		Texture2D[] array = new Texture2D[depth];
		for (int i = 0; i < array.Length; i++)
		{
			Color[] array2 = new Color[width * height];
			int num = array2.Length * i;
			for (int j = 0; j < array2.Length; j++)
			{
				ref Color reference = ref array2[j];
				reference = pixels[j + num];
			}
			array[i] = new Texture2D(width, height, TextureFormat.Alpha8, mipmap: false);
			array[i].SetPixels(array2);
			array[i].Apply();
		}
		return array;
	}

	private static Texture3D Built(Texture2D[] textures)
	{
		int width = textures[0].width;
		int num = width * width;
		int num2 = textures.Length;
		Color[] array = new Color[num * num2];
		for (int i = 0; i < num2; i++)
		{
			Color[] pixels = textures[i].GetPixels();
			int num3 = i * num;
			for (int j = 0; j < num; j++)
			{
				ref Color reference = ref array[num3 + j];
				reference = pixels[j];
			}
		}
		Texture3D texture3D = new Texture3D(width, width, num2, TextureFormat.Alpha8, mipmap: false);
		texture3D.SetPixels(array);
		texture3D.Apply();
		return texture3D;
	}

	private static Texture2D ResizeTex(Texture2D tex, int width, int height, float xScale, float yScale, float xOffset, float yOffset)
	{
		Texture2D texture2D = new Texture2D(width, height, tex.format, mipmap: false);
		float num = yScale / (float)height;
		float num2 = xScale / (float)width;
		float num3 = (1f - yScale) * 0.5f + yOffset;
		float num4 = (1f - xScale) * 0.5f + xOffset;
		float num5 = num3;
		for (int i = 0; i < height; i++)
		{
			float num6 = num4;
			for (int j = 0; j < width; j++)
			{
				Color pixelBilinear = tex.GetPixelBilinear(num6, num5);
				texture2D.SetPixel(j, i, pixelBilinear);
				num6 += num2;
			}
			num5 += num;
		}
		texture2D.Apply();
		return texture2D;
	}

	private static void Qweqwe(Texture2D[] textures, int width, int height)
	{
		float num = 1f / (float)textures.Length;
		float num2 = 0f;
		for (int i = 0; i < textures.Length; i++)
		{
			float num3 = Mathf.Lerp(0.16f, 1f, num2);
			textures[i] = ResizeTex(textures[i], width, height, num3, num3, 0.065f, -0.015f);
			num2 += num;
		}
	}
}
