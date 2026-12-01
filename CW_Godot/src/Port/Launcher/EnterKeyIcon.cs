using G = Godot;

namespace CW.Port
{
	/// The welcome screen's Enter-key icon: a keycap outline with the return arrow (⏎), drawn so it doesn't depend on
	/// the font having the glyph.
	public partial class EnterKeyIcon : G.Control
	{
		public override void _Draw()
		{
			float w = Size.X, h = Size.Y;
			var c = new G.Color(1f, 1f, 1f, 0.95f);
			var cap = new G.StyleBoxFlat { BgColor = new G.Color(1f, 1f, 1f, 0.07f), BorderColor = c, CornerRadiusTopLeft = 7, CornerRadiusTopRight = 7, CornerRadiusBottomLeft = 7, CornerRadiusBottomRight = 7 };
			cap.SetBorderWidthAll(2);
			DrawStyleBox(cap, new G.Rect2(1, 1, w - 2, h - 2));
			// ⏎: down from the top right, then left, ending in an arrowhead
			var top = new G.Vector2(w * 0.68f, h * 0.27f);
			var corner = new G.Vector2(w * 0.68f, h * 0.60f);
			var tip = new G.Vector2(w * 0.30f, h * 0.60f);
			DrawPolyline(new[] { top, corner, tip + new G.Vector2(4f, 0f) }, c, 2.6f, true);
			float a = h * 0.14f;
			DrawColoredPolygon(new[] { tip, tip + new G.Vector2(a * 1.1f, -a), tip + new G.Vector2(a * 1.1f, a) }, c);
		}
	}
}
