using CW.Port;
using CW.UI;

internal class Tonemapping2 : MonoBehaviour
{
	private Material tonemapMaterial;

	private Texture2D curveTex;

	public AnimationCurve remapCurve;

	public Thermal Thermal;

	private void Start()
	{
		if (tonemapMaterial == null)
		{
			tonemapMaterial = new Material(StartData.shaders.Tonemapper2);
		}
		UpdateCurve();
	}

	public void UpdateCurve()
	{
		if (remapCurve == null)
		{
			remapCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.1f, 0.2f), new Keyframe(0.2f, 0.1f), new Keyframe(0.8f, 1.8f));
		}
		curveTex = CurveToTexture(remapCurve, 255, curveTex);
	}

	public Texture2D CurveToTexture(AnimationCurve curve, int length, Texture2D texture = null)
	{
		if (curve == null)
		{
			return null;
		}
		if (texture == null)
		{
			texture = new Texture2D(length, 1, TextureFormat.ARGB32, mipmap: false, linear: true);
			texture.filterMode = FilterMode.Bilinear;
			texture.wrapMode = TextureWrapMode.Clamp;
			texture.hideFlags = HideFlags.DontSave;
		}
		float num = 1f / (float)length;
		for (int i = 0; i <= length; i++)
		{
			float num2 = remapCurve.Evaluate((float)i * num);
			texture.SetPixel(i, 0, new Color(num2, num2, num2));
		}
		texture.Apply();
		return texture;
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		tonemapMaterial.SetTexture("_Curve", curveTex);
		Graphics.Blit(source, destination, tonemapMaterial);
		if (Thermal != null)
		{
			Thermal.DrawMask();
		}
	}
}
