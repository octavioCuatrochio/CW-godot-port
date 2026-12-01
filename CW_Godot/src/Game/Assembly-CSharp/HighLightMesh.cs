using CW.Port;
using CW.UI;

[ExecuteInEditMode]
public class HighLightMesh : MonoBehaviour
{
	public class Part
	{
		private Mesh _mesh;

		private Transform _transform;

		public Part(MeshFilter meshFilter)
		{
			_mesh = meshFilter.sharedMesh;
			_transform = meshFilter.transform;
		}

		public void Draw()
		{
			Graphics.DrawMeshNow(_mesh, _transform.localToWorldMatrix);
		}
	}

	public Shader TheShader;

	public Color Color;

	public float LineWidth;

	public bool Always;

	public Transform Target;

	private Transform _lastTarget;

	private float _lastLineWidth;

	private Material _material;

	private Color _lastColor;

	private Part[] _targetParts;

	private int _lastWidth;

	private int _lastHeight;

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
		_material = null;
		_lastColor = Color.black;
		_lastWidth = 0;
		_lastTarget = null;
	}

	private void OnPostRender()
	{
		Material mat = Mat;
		if (_lastColor != Color)
		{
			_lastColor = Color;
			mat.SetColor("_Color", Color);
		}
		if (_lastWidth != (int)camera.pixelWidth || _lastHeight != (int)camera.pixelHeight || _lastLineWidth != LineWidth)
		{
			_lastWidth = (int)camera.pixelWidth;
			_lastHeight = (int)camera.pixelHeight;
			_lastLineWidth = LineWidth;
			mat.SetVector("_Offset", new Vector4(LineWidth / camera.pixelWidth, LineWidth / (float)(int)camera.pixelHeight, 0f, 0f));
		}
		if (_lastTarget != Target)
		{
			_lastTarget = Target;
			Renderer[] componentsInChildren = Target.GetComponentsInChildren<Renderer>(includeInactive: false);
			_targetParts = new Part[componentsInChildren.Length];
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				_targetParts[i] = new Part(componentsInChildren[i].GetComponent<MeshFilter>());
			}
		}
		DrawOnScreen(mat, 0);
		if (Always)
		{
			mat.SetPass(3);
			DrawMeshes();
		}
		else
		{
			mat.SetPass(1);
			DrawMeshes();
			mat.SetPass(2);
			DrawMeshes();
		}
		DrawOnScreen(mat, 5);
		DrawOnScreen(mat, 6, camera.renderingPath == RenderingPath.DeferredLighting);
	}

	private void DrawOnScreen(Material material, int pass, bool flipY = false)
	{
		GL.PushMatrix();
		material.SetPass(pass);
		GL.LoadOrtho();
		GL.Begin(7);
		if (flipY)
		{
			GL.TexCoord(new Vector3(0f, 1f));
			GL.Vertex3(0f, 1f, 0f);
			GL.TexCoord(new Vector3(0f, 0f));
			GL.Vertex3(0f, 0f, 0f);
			GL.TexCoord(new Vector3(1f, 0f));
			GL.Vertex3(1f, 0f, 0f);
			GL.TexCoord(new Vector3(1f, 1f));
			GL.Vertex3(1f, 1f, 0f);
		}
		else
		{
			GL.TexCoord(new Vector3(0f, 0f));
			GL.Vertex3(0f, 1f, 0f);
			GL.TexCoord(new Vector3(0f, 1f));
			GL.Vertex3(0f, 0f, 0f);
			GL.TexCoord(new Vector3(1f, 1f));
			GL.Vertex3(1f, 0f, 0f);
			GL.TexCoord(new Vector3(1f, 0f));
			GL.Vertex3(1f, 1f, 0f);
		}
		GL.End();
		GL.PopMatrix();
	}

	private void DrawMeshes()
	{
		if (_targetParts != null)
		{
			Part[] targetParts = _targetParts;
			foreach (Part part in targetParts)
			{
				part.Draw();
			}
		}
	}
}
