using CW.Port;
using CW.UI;

namespace GUIComponent.Radar;

internal class Radar : IRadar
{
	/// the native draw target (CW.UI.UiDraw.Current) for helpers drawing outside Draw
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	private Vector3 _mapSize = default;

	public Vector3 UpperLeft = default;

	public Vector3 LowerRight = default;

	public Vector2 RadarSize = default;

	public Vector2 RadarPos = new Vector2(500f, 500f);

	private Matrix4x4 lastMatrix = default;

	public Vector3 MapSize
	{
		get
		{
			return _mapSize;
		}
		set
		{
			_mapSize.x = Godot.Mathf.Abs(value.x);
			_mapSize.y = Godot.Mathf.Abs(value.y);
			_mapSize.z = Godot.Mathf.Abs(value.z);
		}
	}

	protected Vector2 WorldPosToRadar(Vector3 pos)
	{
		return new Vector2(Godot.Mathf.Abs(UpperLeft.x - pos.x) / _mapSize.x * RadarSize.x + RadarPos.x, Godot.Mathf.Abs(UpperLeft.z - pos.z) / _mapSize.z * RadarSize.y + RadarPos.y);
	}

	protected void DrawPoint(Vector2 pos, Texture2D icon)
	{
		if (icon != null)
		{
			ui.DrawTexture(new Rect(pos.x - (float)icon.width / 2f, pos.y - (float)icon.height / 2f, icon.width, icon.height), icon, ScaleMode.ScaleToFit, alphaBlend: true);
		}
	}

	public void DrawPoint(Vector3 pos, Texture2D icon)
	{
		DrawPoint(WorldPosToRadar(pos), icon);
	}

	protected void DrawRotatePoint(Vector2 pos, float rotation, Texture2D icon)
	{
		if (icon != null)
		{
			pos.x -= RadarPos.x;
			pos.y -= RadarPos.y;
			lastMatrix = ui.matrix;
			ui.matrix = Matrix4x4.TRS(pos, Quaternion.EulerGui(0f, 0f, rotation), Vector3.one) * Matrix4x4.TRS(-pos, Quaternion.identity, Vector3.one);
			ui.DrawTexture(new Rect(pos.x - (float)icon.width / 2f, pos.y - (float)icon.height / 2f, icon.width, icon.height), icon, ScaleMode.ScaleToFit, alphaBlend: true);
			ui.matrix = lastMatrix;
		}
	}

	public void DrawRotatePoint(Vector3 pos, float rotation, Texture2D icon)
	{
		DrawRotatePoint(WorldPosToRadar(pos), rotation, icon);
	}
}
