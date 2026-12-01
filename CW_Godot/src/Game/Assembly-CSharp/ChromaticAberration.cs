using CW.Port;
using CW.UI;

[AddComponentMenu("Image Effects/ChromaticAberration")]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
public class ChromaticAberration : MonoBehaviour
{
	public float Shift = 0.01f;

	public int Aniso = 3;

	public bool Simple;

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
			CW.Port.Log.Info("Noise shaders are not set up! Disabling noise effect.");
			enabled = false;
		}
		else if (!shader.isSupported)
		{
			enabled = false;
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
		material.SetVector("_Shift", new Vector4(1f - Shift, 1f + Shift, 1f - Shift * 0.5f, 1f + Shift * 0.5f));
		source.anisoLevel = Aniso;
		source.filterMode = FilterMode.Bilinear;
		Graphics.Blit(source, destination, material, (!Simple) ? 1 : 0);
	}
}
