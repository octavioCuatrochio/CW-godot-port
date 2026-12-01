using CW.Port;
using CW.UI;

[ExecuteInEditMode]
[AddComponentMenu("Image Effects/CustomGlobalFog")]
[RequireComponent(typeof(Camera))]
public class CustomGlobalFog : MonoBehaviour
{
	private const float ChangeDirectionDelta = 0.001f;

	public Shader shader;

	public float DebugVal;

	public Color FogColor;

	public float FogStrength;

	public float FogY;

	public float FogToplength;

	public float FogTopIntensity;

	public float FogMaxDistance;

	public float DirectionDifferenceThreshold = 0.047f;

	public float FuncSoftness;

	public float FuncStart;

	private AnimationCurve _fovDepthFix;

	private Material _material;

	private Material material
	{
		get
		{
			if (_material == null)
			{
				_material = new Material(shader);
				_material.hideFlags = HideFlags.HideAndDontSave;
			}
			return _material;
		}
	}

	private void Start()
	{
		if (shader == null)
		{
			CW.Port.Log.Info("Noise shaders are not set up! Disabling noise effect.");
			enabled = false;
		}
		else if (!shader.isSupported)
		{
			enabled = false;
		}
		_fovDepthFix = GetCurve(10f, 1f, 1.007f, 1.019f, 1.038f, 1.068f, 1.107f, 1.159f, 1.222f, 1.309f, 1.413f, 1.557f);
	}

	private void OnEnable()
	{
		camera.depthTextureMode |= DepthTextureMode.DepthNormals;
	}

	protected void OnDisable()
	{
		if ((bool)_material)
		{
			Object.DestroyImmediate(_material);
		}
	}

	[ImageEffectOpaque]
	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		Material material = this.material;
		Shader.SetGlobalFloat("_Debug", DebugVal);
		Vector3 direction = camera.ViewportPointToRay(new Vector2(0.5f, 0f)).direction;
		Vector3 direction2 = camera.ViewportPointToRay(new Vector2(0.5f, 1f)).direction;
		material.SetVector("_YVec0", direction);
		material.SetVector("_YVec1", direction2);
		material.SetFloat("_GFogDepthMult", _fovDepthFix.Evaluate(camera.fov));
		Shader.SetGlobalMatrix("_GFogCamToWorld", camera.cameraToWorldMatrix);
		Shader.SetGlobalFloat("_GFogMax", FogMaxDistance);
		Shader.SetGlobalColor("_GFogColor", FogColor);
		Shader.SetGlobalFloat("_GFogStrength", FogStrength);
		Shader.SetGlobalFloat("_GFogY", FogY);
		Shader.SetGlobalVector("_GFogFuncVals", new Vector4(FuncStart, FuncSoftness, FuncSoftness / FuncStart, DebugVal));
		Shader.SetGlobalVector("_GFogTopFuncVals", new Vector4(0f - FogToplength, 0.5f / FogToplength, FogTopIntensity, FuncSoftness * Mathf.Log(FuncSoftness / FuncStart)));
		source.filterMode = FilterMode.Bilinear;
		Graphics.Blit(source, destination, material);
	}

	public static AnimationCurve GetCurve(float step, params float[] vals)
	{
		Keyframe[] array = new Keyframe[vals.Length];
		int num = vals.Length - 1;
		for (int i = 1; i < num; i++)
		{
			float num2 = (vals[i + 1] - vals[i - 1]) * 0.05f;
			ref Keyframe reference = ref array[i];
			reference = new Keyframe((float)i * step, vals[i], num2, num2);
		}
		float num3 = (vals[1] - vals[0]) * 0.05f * 2f;
		ref Keyframe reference2 = ref array[0];
		reference2 = new Keyframe(0f, vals[0], num3, num3);
		float num4 = (vals[num] - vals[num - 1]) * 0.05f * 2f;
		ref Keyframe reference3 = ref array[num];
		reference3 = new Keyframe((float)num * step, vals[num], num4, num4);
		return new AnimationCurve(array);
	}

	private void CustomGraphicsBlit(RenderTexture source, RenderTexture dest, Material fxMaterial, int passNr = 0)
	{
		RenderTexture.active = dest;
		fxMaterial.SetTexture("_MainTex", source);
		GL.PushMatrix();
		GL.LoadOrtho();
		fxMaterial.SetPass(passNr);
		GL.Begin(7);
		GL.TexCoord(camera.ViewportPointToRay(new Vector2(0f, 0f)).direction);
		GL.Vertex3(0f, 0f, 0f);
		GL.TexCoord(camera.ViewportPointToRay(new Vector2(0f, 1f)).direction);
		GL.Vertex3(0f, 1f, 0f);
		GL.TexCoord(camera.ViewportPointToRay(new Vector2(1f, 1f)).direction);
		GL.Vertex3(1f, 1f, 0f);
		GL.TexCoord(camera.ViewportPointToRay(new Vector2(1f, 0f)).direction);
		GL.Vertex3(1f, 0f, 0f);
		GL.End();
		GL.PopMatrix();
	}
}
