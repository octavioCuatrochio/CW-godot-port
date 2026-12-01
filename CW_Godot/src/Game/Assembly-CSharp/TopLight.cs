using CW.Port;
using CW.UI;

[AddComponentMenu("Image Effects/TopLight")]
[RequireComponent(typeof(Camera))]
[ExecuteInEditMode]
public class TopLight : MonoBehaviour
{
	public Shader TheShader;

	public Color Color;

	private Material _material;

	private Color _lastColor;

	private Material Mat
	{
		get
		{
			if (_material == null)
			{
				_material = new Material(TheShader);
				_material.hideFlags = HideFlags.HideAndDontSave;
				_material.SetColor("_Color", Color);
			}
			return _material;
		}
	}

	private void Start()
	{
		if (TheShader == null)
		{
			string text = GetType().Name;
			CW.Port.Log.Info(text + " shaders are not set up! Disabling " + text + " effect.");
			enabled = false;
		}
		else if (!TheShader.isSupported)
		{
			string text2 = GetType().Name;
			CW.Port.Log.Info(text2 + " shaders are not supported! Disabling " + text2 + " effect.");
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

	[ImageEffectOpaque]
	private void OnRenderImage(RenderTexture source, RenderTexture destination)
	{
		Material mat = Mat;
		if (_lastColor != Color)
		{
			_lastColor = Color;
			mat.SetColor("_Color", Color);
		}
		source.anisoLevel = 0;
		source.filterMode = FilterMode.Point;
		Graphics.Blit(source, destination, mat);
	}
}
