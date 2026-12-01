using System.Reflection;
using CW.Port;
using CW.UI;

[AddComponentMenu("Image Effects/Desaturate")]
[Obfuscation(Exclude = true)]
[ExecuteInEditMode]
public class DesaturateEffect : ImageEffectBase
{
	public float desaturateAmount;

	public Texture textureRamp;

	public float rampOffsetR;

	public float rampOffsetG;

	public float rampOffsetB;

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		material.SetTexture("_RampTex", textureRamp);
		material.SetFloat("_Desat", desaturateAmount);
		material.SetVector("_RampOffset", new Vector4(rampOffsetR, rampOffsetG, rampOffsetB, 0f));
		Graphics.Blit(source, destination, material);
	}
}
