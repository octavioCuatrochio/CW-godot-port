using System.Collections.Generic;
using G = Godot;

namespace CW.UI
{
	/// perf: C#-side copy of the properties UiDraw writes on its pooled nodes, so a write that repeats last frame's value
	/// skips the Godot interop call (the menus write every node every frame). Only UiDraw writes these properties on its
	/// pooled nodes (created by Next with Godot's defaults), and Godot never changes them by itself; Position/Size are
	/// cached only for node types without a minimum size (TextureRect IgnoreSize, plain Control groups, UiBar).
	public sealed partial class UiDraw
	{
		sealed class NodeState
		{
			public bool Visible = true, Clip;
			public G.Vector2 Pos, Size, Scale = G.Vector2.One, Pivot;
			public float Rot;
			public G.Color Mod = G.Colors.White;
			public G.Texture2D Tex;
			public G.TextureRect.StretchModeEnum Stretch = G.TextureRect.StretchModeEnum.Scale;
			public G.Material Mat;
			public G.Control.MouseFilterEnum Filter = G.Control.MouseFilterEnum.Ignore;   // Next creates every node with Ignore
		}
		readonly Dictionary<G.Control, NodeState> m_State = new();
		NodeState St(G.Control n)
		{
			if (!m_State.TryGetValue(n, out var s)) m_State[n] = s = new NodeState();
			return s;
		}
		/// a node created by Next: its state is Godot's defaults
		void Track(G.Control n) => m_State[n] = new NodeState();

		void SetVisible(G.Control n, bool v) { var s = St(n); if (s.Visible != v) { n.Visible = v; s.Visible = v; } }
		void SetClip(G.Control n, bool v) { var s = St(n); if (s.Clip != v) { n.ClipContents = v; s.Clip = v; } }
		void SetRotation(G.Control n, float v) { var s = St(n); if (s.Rot != v) { n.Rotation = v; s.Rot = v; } }
		void SetScale(G.Control n, G.Vector2 v) { var s = St(n); if (s.Scale != v) { n.Scale = v; s.Scale = v; } }
		void SetPivot(G.Control n, G.Vector2 v) { var s = St(n); if (s.Pivot != v) { n.PivotOffset = v; s.Pivot = v; } }
		void SetModulate(G.Control n, G.Color v) { var s = St(n); if (s.Mod != v) { n.Modulate = v; s.Mod = v; } }
		void SetTexture(G.TextureRect n, G.Texture2D v) { var s = St(n); if (s.Tex != v) { n.Texture = v; s.Tex = v; } }
		void SetStretch(G.TextureRect n, G.TextureRect.StretchModeEnum v) { var s = St(n); if (s.Stretch != v) { n.StretchMode = v; s.Stretch = v; } }
		void SetMaterial(G.CanvasItem n, G.Material v) { var s = St((G.Control)n); if (s.Mat != v) { n.Material = v; s.Mat = v; } }
		void SetMouseFilter(G.Control n, G.Control.MouseFilterEnum v) { var s = St(n); if (s.Filter != v) { n.MouseFilter = v; s.Filter = v; } }
		/// Position then Size (Godot's order matters only for nodes with a minimum size, which are not cached)
		void SetRect(G.Control n, G.Vector2 pos, G.Vector2 size)
		{
			var s = St(n);
			if (s.Pos != pos) { n.Position = pos; s.Pos = pos; }
			if (s.Size != size) { n.Size = size; s.Size = size; }
		}
		void SetPosition(G.Control n, G.Vector2 pos) { var s = St(n); if (s.Pos != pos) { n.Position = pos; s.Pos = pos; } }
	}
}
