using CW.Port;
using CW.UI;

internal class GUIMaskTex
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Material _material;

	private Texture _texture;

	private Rect _screenPos;

	private Rect _maskUvPos;

	private Vector3[] _texCoords;

	public bool HorAlign;

	public Texture Texture
	{
		get
		{
			return _texture;
		}
		set
		{
			if (!(value == _texture))
			{
				_texture = value;
				Culc();
			}
		}
	}

	public GUIMaskTex(Texture texture, bool horAlign = false)
	{
		HorAlign = horAlign;
		_texture = texture;
		_screenPos = UtilsScreen.Rect;
		UtilsScreen.OnScreenChange += UpdateSize;
		Culc();
	}

	private void UpdateSize()
	{
		_screenPos = UtilsScreen.Rect;
		Culc();
	}

	private void Culc()
	{
		float num = _screenPos.width / (float)_texture.width;
		float num2 = _screenPos.height / (float)_texture.height;
		if (HorAlign)
		{
			float num3 = num / num2;
			_maskUvPos = new Rect((1f - num3) * 0.5f, 0f, num3, 1f);
		}
		else
		{
			float num4 = num2 / num;
			_maskUvPos = new Rect(0f, (1f - num4) * 0.5f, 1f, num4);
		}
		float x = _maskUvPos.x;
		float y = _maskUvPos.y;
		float x2 = x + _maskUvPos.width;
		float y2 = y + _maskUvPos.height;
		_texCoords = new Vector3[4]
		{
			new Vector3(x, y, 0f),
			new Vector3(x, y2, 0f),
			new Vector3(x2, y2, 0f),
			new Vector3(x2, y, 0f)
		};
	}

	public void Draw()
	{
		ui.DrawTextureWithTexCoords(_screenPos, _texture, _maskUvPos);
	}

	public void DrawGL()
	{
		if (_material == null)
		{
			string contents = "Shader \"Unlit/Transparent\" { Properties { _MainTex (\"Base (RGB) Trans (A)\", 2D) = \"white\" {}}SubShader {Tags {\"Queue\"=\"Transparent\" \"IgnoreProjector\"=\"True\" \"RenderType\"=\"Transparent\"}ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Pass { Lighting Off SetTexture [_MainTex] { combine texture } } }}";
			_material = new Material(contents);
			_material.mainTexture = _texture;
		}
		GL.PushMatrix();
		_material.SetPass(0);
		GL.LoadOrtho();
		GL.Begin(7);
		GL.TexCoord(_texCoords[0]);
		GL.Vertex3(0f, 0f, 0f);
		GL.TexCoord(_texCoords[1]);
		GL.Vertex3(0f, 1f, 0f);
		GL.TexCoord(_texCoords[2]);
		GL.Vertex3(1f, 1f, 0f);
		GL.TexCoord(_texCoords[3]);
		GL.Vertex3(1f, 0f, 0f);
		GL.End();
		GL.PopMatrix();
	}
}
