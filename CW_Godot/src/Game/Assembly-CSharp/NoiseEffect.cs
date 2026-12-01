using CW.Port;
using CW.UI;

[AddComponentMenu("Image Effects/NoiseEffect")]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
internal class NoiseEffect : MonoBehaviour
{
	public float Scale = 1f;

	public float Intensity = 1f;

	public Texture grainTexture;

	public Shader shader;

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
			shader = StartData.shaders.Noise;
		}
		if (shader == null)
		{
			CW.Port.Log.Info("Noise shaders are not set up! Disabling noise effect.");
			enabled = false;
		}
		else if (!shader.isSupported)
		{
			enabled = false;
		}
		if (grainTexture == null)
		{
			grainTexture = StartData.shaders.noise;
		}
	}

	protected void OnDisable()
	{
		if ((bool)_material)
		{
			Object.DestroyImmediate(_material);
		}
	}

	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		Material material = this.material;
		material.SetTexture("_GrainTex", grainTexture);
		material.SetVector("_Vals", new Vector4(Random.value, Random.value, Scale, Intensity));
		Graphics.Blit(source, destination, material);
	}
}
