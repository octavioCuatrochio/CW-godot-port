using System;
using CW.Port;
using CW.UI;

[ExecuteInEditMode]
public class MultiFlareLight : MonoBehaviour
{
	[Serializable]
	public class Flare
	{
		public int TextureId;

		public MultiFlare.FlareType Type;

		public Vector2 Scale;

		public float Alpha;

		public float CenterShift = 1f;

		public float MinDist;

		public float MaxDist;

		public float MinScale;

		public float MaxScale;

		public float MinAlpha;

		public float MaxAlpha;

		public float SvWidth;

		public float SvShift;

		public MultiFlare.RotationType RotType;

		public Color Color;

		public void FillMesh(int pI, ProFlareAtlas atlas, MultiFlareLight light, Vector4[] tangents, Vector3[] normals, Vector2[] uv0, Vector2[] uv1, Color32[] colors)
		{
			Vector2 vector = Scale * MinScale * light.Scale;
			float num = Alpha * MinAlpha * light.Alpha;
			float y = 1f / (MaxDist - MinDist);
			int num2 = pI << 2;
			int num3 = num2++;
			int num4 = num2++;
			int num5 = num2++;
			Rect uV = atlas.elementsList[TextureId].UV;
			if (RotType == MultiFlare.RotationType.Normal)
			{
				uV.xMin -= 2f;
				uV.xMax -= 2f;
			}
			else if (RotType == MultiFlare.RotationType.Inverse)
			{
				uV.yMin -= 2f;
				uV.yMax -= 2f;
			}
			ref Vector2 reference = ref uv0[num3];
			reference = new Vector2(uV.xMin, uV.yMax);
			ref Vector2 reference2 = ref uv0[num4];
			reference2 = new Vector2(uV.xMin, uV.yMin);
			ref Vector2 reference3 = ref uv0[num5];
			reference3 = new Vector2(uV.xMax, uV.yMin);
			ref Vector2 reference4 = ref uv0[num2];
			reference4 = new Vector2(uV.xMax, uV.yMax);
			ref Vector2 reference5 = ref uv1[num3];
			reference5 = new Vector2(0f - vector.x, vector.y);
			ref Vector2 reference6 = ref uv1[num4];
			reference6 = new Vector2(0f - vector.x, 0f - vector.y);
			ref Vector2 reference7 = ref uv1[num5];
			reference7 = new Vector2(vector.x, 0f - vector.y);
			ref Vector2 reference8 = ref uv1[num2];
			reference8 = new Vector2(vector.x, vector.y);
			Color32 color = Color * light.Color * num;
			color.a = 1;
			ref Color32 reference9 = ref colors[num3];
			ref Color32 reference10 = ref colors[num4];
			ref Color32 reference11 = ref colors[num5];
			reference9 = (reference10 = (reference11 = (colors[num2] = color)));
			ref Vector3 reference12 = ref normals[num3];
			ref Vector3 reference13 = ref normals[num4];
			ref Vector3 reference14 = ref normals[num5];
			ref Vector3 reference15 = ref normals[num2];
			reference12 = (reference13 = (reference14 = (reference15 = new Vector3(MinDist, y, CenterShift))));
			ref Vector4 reference16 = ref tangents[num3];
			ref Vector4 reference17 = ref tangents[num4];
			ref Vector4 reference18 = ref tangents[num5];
			ref Vector4 reference19 = ref tangents[num2];
			reference16 = (reference17 = (reference18 = (reference19 = new Vector4((MaxScale - MinScale) / MinScale, (MaxAlpha - MinAlpha) / MinAlpha, SvShift, SvWidth))));
		}
	}

	public MultiFlare Parent;

	public Light LightObject;

	public float Scale = 1f;

	public float Alpha = 1f;

	public Color Color = Color.white;

	public Flare[] Flares;

	private void OnEnable()
	{
	}

	public void FillMesh(ref int pI, MultiFlare.FlareType type, ProFlareAtlas atlas, Vector3[] vertices, Vector4[] tangents, Vector3[] normals, Vector2[] uv0, Vector2[] uv1, Color32[] colors)
	{
		int num = pI << 2;
		Flare[] flares = Flares;
		foreach (Flare flare in flares)
		{
			if (flare.Type == type)
			{
				int num2 = num++;
				int num3 = num++;
				int num4 = num++;
				int num5 = num++;
				ref Vector3 reference = ref vertices[num2];
				ref Vector3 reference2 = ref vertices[num3];
				ref Vector3 reference3 = ref vertices[num4];
				ref Vector3 reference4 = ref vertices[num5];
				reference = (reference2 = (reference3 = (reference4 = transform.position)));
				flare.FillMesh(pI, atlas, this, tangents, normals, uv0, uv1, colors);
				pI++;
			}
		}
	}
}
