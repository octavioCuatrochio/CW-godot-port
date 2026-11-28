using System.Collections.Generic;
using G = Godot;
using UColor = UnityEngine.Color;
using URect = UnityEngine.Rect;
using UVec2 = UnityEngine.Vector2;

namespace CW.UI
{
	/// MainGUI's draw helpers (gui.Picture, TextLabel, TextField, Button, BeginGroup, CompositeText, RotateGUI ...) on
	/// retained Godot nodes. A view runs the form's former drawing code against it once per frame (Begin ... End); each
	/// call reuses the node at the same position in the same group (TextureRect / Label / UiButton / clip Control), so
	/// the node order is the draw order. Colour rules are MainGUI's: `color` = accumColor (getter) / GUI.color =
	/// accumColor * value (setter); BeginGroup saves GUI.color, EndGroup restores it and resets accumColor to white;
	/// BeginGroup(rect, isDisable) sets the persistent `disabled` flag that Button honours.
	public sealed partial class UiDraw
	{
		sealed class Group { public G.Control Node; public int Used; public UColor SavedColor; public UVec2 Screen; }

		readonly G.Control m_Root;
		readonly Dictionary<G.Control, List<G.Control>> m_Pools = new();
		readonly Stack<Group> m_Stack = new();
		readonly HashSet<G.Control> m_Touched = new();
		UColor m_Accum = UColor.white;
		/// GUI.matrix (screen space, applied after the group offsets like Unity's GUIClip)
		public UnityEngine.Matrix4x4 matrix = UnityEngine.Matrix4x4.identity;

		/// GUI.color
		public UColor GuiColor = UColor.white;
		/// MainGUI.disabled
		/// MainGUI.disabled: one field shared by every form (gui.BeginGroup(rect, isDisable) sets it; it persists across frames)
		public static bool Disabled;

		public UiDraw(G.Control root) { m_Root = root; Layout = new UiLayout(this); }

		/// GUILayout
		public readonly UiLayout Layout;
		/// mouse button down/up/drag events this frame (Event.current.isMouse ran once per such event)
		public int MouseEventCount => UiRoot.MouseEventsThisFrame;

		/// a KeyUp or MouseUp IMGUI event happened this frame (UiRoot records Godot input)
		public bool KeyOrMouseUp => UiRoot.KeyOrMouseUpFrame == G.Engine.GetProcessFrames();

		/// gui.color
		public UColor color { get => m_Accum; set => GuiColor = m_Accum * value; }

		public float ScreenWidth => m_Root.Size.X;
		public float ScreenHeight => m_Root.Size.Y;

		/// the builder of the view drawing right now (helpers outside a form's Draw use it)
		public static UiDraw Current { get; private set; }

		public void Begin()
		{
			Current = this;
			Layout.Begin();
			m_Stack.Clear(); m_Touched.Clear();
			m_Stack.Push(new Group { Node = m_Root });
			m_Touched.Add(m_Root);
			m_Accum = UColor.white; GuiColor = UColor.white; matrix = UnityEngine.Matrix4x4.identity;
			upper = UVec2.zero; lastUpper.Clear();
		}

		/// MainGUI.upper / lastUpper (sum of gui.BeginGroup offsets; MainGUI.BeginScrollView adds its own)
		public UVec2 upper;
		public readonly List<UVec2> lastUpper = new();
		public bool disabled { get => Disabled; set => Disabled = value; }

		public void End()
		{
			while (m_Stack.Count > 1) EndGroup();
			Trim(m_Stack.Pop());
			// groups not reached this frame keep their last contents but are hidden with their slot
			foreach (var (parent, pool) in m_Pools)
				if (!m_Touched.Contains(parent)) foreach (var n in pool) n.Visible = false;
			MainGUIColorReset();
		}

		void MainGUIColorReset() { m_Accum = UColor.white; GuiColor = UColor.white; }

		void Trim(Group g)
		{
			if (!m_Pools.TryGetValue(g.Node, out var pool)) return;
			for (int i = g.Used; i < pool.Count; i++) pool[i].Visible = false;
		}

		T Next<T>() where T : G.Control, new()
		{
			var g = m_Stack.Peek();
			if (!m_Pools.TryGetValue(g.Node, out var pool)) m_Pools[g.Node] = pool = new List<G.Control>();
			int i = g.Used++;
			if (i < pool.Count && pool[i] is T same) { same.Visible = true; return same; }
			// another node of this type further down (the sequence shifted): bring it here; nodes are never freed, so a
			// group keeps its children and a text field its focus
			for (int j = i + 1; j < pool.Count; j++)
				if (pool[j] is T later)
				{
					pool.RemoveAt(j); pool.Insert(i, later);
					g.Node.MoveChild(later, i);
					later.Visible = true;
					return later;
				}
			var n = new T { MouseFilter = G.Control.MouseFilterEnum.Ignore };
			if (n is G.TextureRect tr) tr.ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize;
			pool.Insert(System.Math.Min(i, pool.Count), n);
			g.Node.AddChild(n);
			g.Node.MoveChild(n, i);
			return n;
		}

		/// Unity GUI vertex colours are Color32: each channel clamped to 0..1 (a faded-out Alpha goes below 0)
		static G.Color C(UColor c) => new(Godot.Mathf.Clamp(c.r, 0f, 1f), Godot.Mathf.Clamp(c.g, 0f, 1f), Godot.Mathf.Clamp(c.b, 0f, 1f), Godot.Mathf.Clamp(c.a, 0f, 1f));
		static G.Texture2D Tex(UnityEngine.Texture t) => t switch
		{
			UnityEngine.Texture2D t2 => t2.GodotTexture,
			UnityEngine.RenderTexture rt => rt.GodotTexture,
			_ => null,
		};

		// ------------------------------------------------------------------ groups / transforms
		public void BeginGroup(URect r, bool isDisable) { Disabled = isDisable; BeginGroup(r); }

		/// gui.BeginGroup: MainGUI's lastUpper/upper (group offsets for its hover tests) + colour saved
		public void BeginGroup(URect r)
		{
			lastUpper.Add(new UVec2(r.x, r.y));
			upper += lastUpper[lastUpper.Count - 1];
			PushGroup(r);
		}

		void PushGroup(URect r)
		{
			var c = Next<G.Control>();
			c.ClipContents = true;
			c.Position = new G.Vector2(r.x, r.y); c.Size = new G.Vector2(r.width, r.height);
			c.Rotation = 0f; c.Modulate = G.Colors.White;
			var parent = m_Stack.Peek();
			m_Stack.Push(new Group { Node = c, SavedColor = GuiColor, Screen = parent.Screen + new UVec2(r.x, r.y) });
			m_Touched.Add(c);
		}

		/// GUI.BeginGroup / GUI.EndGroup (clip + offset; colour untouched, unlike gui.BeginGroup)
		public void GuiBeginGroup(URect r) { var c = GuiColor; var a = m_Accum; PushGroup(r); m_Stack.Peek().SavedColor = c; m_Accum = a; }
		public void GuiEndGroup() { var c = GuiColor; var a = m_Accum; PopGroup(); GuiColor = c; m_Accum = a; }

		public void EndGroup()
		{
			if (m_Stack.Count <= 1) return;
			if (lastUpper.Count > 0) { upper -= lastUpper[lastUpper.Count - 1]; lastUpper.RemoveAt(lastUpper.Count - 1); }
			PopGroup();
		}

		void PopGroup()
		{
			if (m_Stack.Count <= 1) return;
			var g = m_Stack.Pop();
			Trim(g);
			GuiColor = g.SavedColor;
			m_Accum = UColor.white;
		}

		/// gui.RotateGUI(angle, centre): 0 resets GUI.matrix, else GUIUtility.RotateAroundPivot
		public void RotateGUI(float angle, UVec2 center)
		{
			if (angle == 0f) matrix = UnityEngine.Matrix4x4.TRS(UnityEngine.Vector3.zero, UnityEngine.Quaternion.identity, UnityEngine.Vector3.one);
			else GuiRotateAroundPivot(angle, center);
		}

		UVec2 Unclip(UVec2 p) => p + m_Stack.Peek().Screen;

		/// GUIUtility.RotateAroundPivot: GUI.matrix = T(p) R(angle) T(-p) * GUI.matrix, p = the pivot in screen space
		public void GuiRotateAroundPivot(float angle, UVec2 pivot)
		{
			var p = Unclip(pivot);
			matrix = UnityEngine.Matrix4x4.TRS(new UnityEngine.Vector3(p.x, p.y, 0f), UnityEngine.Quaternion.EulerGui(0f, 0f, angle), UnityEngine.Vector3.one)
				* UnityEngine.Matrix4x4.TRS(new UnityEngine.Vector3(-p.x, -p.y, 0f), UnityEngine.Quaternion.identity, UnityEngine.Vector3.one) * matrix;
		}

		/// GUIUtility.ScaleAroundPivot: GUI.matrix = T(p) S(scale) T(-p) * GUI.matrix
		public void GuiScaleAroundPivot(UVec2 scale, UVec2 pivot)
		{
			var p = Unclip(pivot);
			matrix = UnityEngine.Matrix4x4.TRS(new UnityEngine.Vector3(p.x, p.y, 0f), UnityEngine.Quaternion.identity, new UnityEngine.Vector3(scale.x, scale.y, 1f))
				* UnityEngine.Matrix4x4.TRS(new UnityEngine.Vector3(-p.x, -p.y, 0f), UnityEngine.Quaternion.identity, UnityEngine.Vector3.one) * matrix;
		}

		/// the node's transform for GUI.matrix: screen point s = group + (x, y) maps to A s + t; with the node's pivot at
		/// its top-left, position = A s + t - group, rotation/scale = A (rotation + scale, no shear)
		void Transform(G.Control n, float x, float y)
		{
			var m = matrix;
			n.PivotOffset = G.Vector2.Zero;
			if (m.isIdentity) { n.Rotation = 0f; n.Scale = G.Vector2.One; return; }
			var g = m_Stack.Peek().Screen;
			float a = m.m00, b = m.m10, c = m.m01, d = m.m11;
			float sx = (float)System.Math.Sqrt(a * a + b * b);
			float rot = (float)System.Math.Atan2(b, a);
			float sy = sx == 0f ? 0f : (a * d - b * c) / sx;
			float px = g.x + x, py = g.y + y;
			float tx = a * px + c * py + m.m03, ty = b * px + d * py + m.m13;
			n.Position = new G.Vector2(tx - g.x, ty - g.y);
			n.Rotation = rot;
			n.Scale = new G.Vector2(sx, sy);
		}

		/// Event.current.mousePosition (current group coordinates)
		public UVec2 MousePosition { get { var l = m_Stack.Peek().Node.GetGlobalTransformWithCanvas().AffineInverse() * UiRoot.MouseScreen; return new UVec2(l.X, l.Y); } }
		/// an Event.current ScrollWheel this frame
		public bool WheelThisFrame => UiRoot.WheelDeltaThisFrame != 0f;

		// ------------------------------------------------------------------ pictures
		/// GUI.DrawTexture(rect, tex) StretchToFill under GUI.color
		public void DrawTexture(URect r, UnityEngine.Texture tex) => DrawTexture(r, Tex(tex));
		public void DrawTexture(URect r, UnityEngine.Texture tex, UnityEngine.ScaleMode mode, bool alphaBlend = true) => DrawTexture(r, Tex(tex), mode == UnityEngine.ScaleMode.ScaleToFit, mode == UnityEngine.ScaleMode.ScaleAndCrop);

		/// GUI.DrawTexture with imageAspect: a non-zero aspect replaces the texture's own (ScaleToFit fits a rect of that
		/// aspect, centred, as GUI.CalculateScaledTextureRects; ScaleAndCrop keeps the texture's aspect)
		public void DrawTexture(URect r, UnityEngine.Texture tex, UnityEngine.ScaleMode mode, bool alphaBlend, float imageAspect)
		{
			if (imageAspect == 0f || mode != UnityEngine.ScaleMode.ScaleToFit) { DrawTexture(r, tex, mode, alphaBlend); return; }
			float ra = r.width / r.height;
			if (ra > imageAspect) { float w = r.height * imageAspect; r = new URect(r.x + (r.width - w) * 0.5f, r.y, w, r.height); }
			else { float h = r.width / imageAspect; r = new URect(r.x, r.y + (r.height - h) * 0.5f, r.width, h); }
			DrawTexture(r, Tex(tex));
		}

		public void DrawTexture(URect r, G.Texture2D tex, bool scaleToFit = false, bool scaleAndCrop = false)
		{
			if (tex == null) return;
			var n = Next<G.TextureRect>();
			n.Texture = tex;
			n.StretchMode = scaleToFit ? G.TextureRect.StretchModeEnum.KeepAspectCentered : scaleAndCrop ? G.TextureRect.StretchModeEnum.KeepAspectCovered : G.TextureRect.StretchModeEnum.Scale;
			n.Material = null;
			n.Position = new G.Vector2(r.x, r.y); n.Size = new G.Vector2(r.width, r.height);
			n.Modulate = C(GuiColor);
			Transform(n, r.x, r.y);
		}

		static readonly G.Shader s_UnlitTransparent = G.GD.Load<G.Shader>("res://ui/shaders/unlit_transparent.gdshader");

		/// Graphics.DrawTexture(screenRect, tex, sourceRect, borders, colour, mat) in GUI space. The console's
		/// "p0/Unlit/Transparent" material: its own colour and _MainTex scale/offset (ui/shaders/unlit_transparent);
		/// the muzzle flash's "Particles/AdditiveSimple" (ui/shaders/additive_simple); any other material: the texture
		/// under the given colour.
		public void GraphicsDrawTexture(URect r, UnityEngine.Texture tex, URect sourceRect, int l, int rr, int t, int b, UColor color, UnityEngine.Material mat = null)
		{
			var gt = Tex(tex);
			if (gt == null) return;
			var n = Next<G.TextureRect>();
			n.Texture = gt; n.StretchMode = G.TextureRect.StretchModeEnum.Scale;
			n.Position = new G.Vector2(r.x, r.y); n.Size = new G.Vector2(r.width, r.height);
			if (mat != null && mat.shader != null && mat.shader.name == "p0/Unlit/Transparent")
			{
				var sm = n.Material as G.ShaderMaterial;
				if (sm == null || sm.Shader != s_UnlitTransparent) n.Material = sm = new G.ShaderMaterial { Shader = s_UnlitTransparent };
				var mc = mat.color; var sc = mat.mainTextureScale; var of = mat.mainTextureOffset;
				sm.SetShaderParameter("tint", new G.Color(mc.r, mc.g, mc.b, mc.a));
				sm.SetShaderParameter("uv_scale", new G.Vector2(sc.x, sc.y));
				sm.SetShaderParameter("uv_offset", new G.Vector2(of.x, of.y));
				sm.SetShaderParameter("tex", gt);
				n.Modulate = G.Colors.White;
			}
			else if (mat != null && mat.shader != null && mat.shader.name == "Particles/AdditiveSimple")
			{
				var sm = n.Material as G.ShaderMaterial;
				if (sm == null || sm.Shader != s_AdditiveSimple) n.Material = sm = new G.ShaderMaterial { Shader = s_AdditiveSimple };
				sm.SetShaderParameter("vcolor", new G.Vector4(color.r, color.g, color.b, color.a));
				sm.SetShaderParameter("tex", gt);
				n.Modulate = G.Colors.White;
			}
			else { n.Material = null; n.Modulate = C(color); }
			Transform(n, r.x, r.y);
		}

		static readonly G.Shader s_AdditiveSimple = G.GD.Load<G.Shader>("res://ui/shaders/additive_simple.gdshader");

		static readonly G.Shader s_TexCoords = G.GD.Load<G.Shader>("res://ui/shaders/texcoords.gdshader");

		/// texCoords outside 0..1 (GUIMaskTex fitting a mask, GUITiledTex tiling): sampled with the texture's wrap mode
		void DrawTextureWrapped(URect r, UnityEngine.Texture tex, G.Texture2D gt, URect uv)
		{
			var n = Next<G.TextureRect>();
			n.Texture = gt; n.StretchMode = G.TextureRect.StretchModeEnum.Scale;
			var sm = n.Material as G.ShaderMaterial;
			if (sm == null || sm.Shader != s_TexCoords) n.Material = sm = new G.ShaderMaterial { Shader = s_TexCoords };
			sm.SetShaderParameter("uv_rect", new G.Vector4(uv.x, uv.y, uv.width, uv.height));
			sm.SetShaderParameter("repeat_uv", tex.wrapMode == UnityEngine.TextureWrapMode.Repeat);
			sm.SetShaderParameter("tex", gt);
			n.Position = new G.Vector2(r.x, r.y); n.Size = new G.Vector2(r.width, r.height);
			n.Modulate = C(GuiColor);
			Transform(n, r.x, r.y);
		}

		/// GUI.DrawTextureWithTexCoords: texCoords in Unity UVs (origin bottom-left) as a region of the texture
		public void DrawTextureWithTexCoords(URect r, UnityEngine.Texture tex, URect uv, bool alphaBlend = true)
		{
			var gt = Tex(tex);
			if (gt == null) return;
			if (uv.x < 0f || uv.y < 0f || uv.xMax > 1f || uv.yMax > 1f) { DrawTextureWrapped(r, tex, gt, uv); return; }
			float tw = gt.GetWidth(), th = gt.GetHeight();
			var n = Next<G.TextureRect>();
			var at = n.Texture as G.AtlasTexture;
			if (at == null || at.Atlas != gt) n.Texture = at = new G.AtlasTexture { Atlas = gt };
			at.Region = new G.Rect2(uv.x * tw, (1f - uv.y - uv.height) * th, uv.width * tw, uv.height * th);
			n.StretchMode = G.TextureRect.StretchModeEnum.Scale; n.Material = null;
			n.Position = new G.Vector2(r.x, r.y); n.Size = new G.Vector2(r.width, r.height);
			n.Modulate = C(GuiColor);
			Transform(n, r.x, r.y);
		}

		public void Picture(UVec2 pos, UnityEngine.Texture t) { if (t != null) DrawTexture(new URect(pos.x, pos.y, t.width, t.height), t); }
		public void Picture(UVec2 pos, UnityEngine.Texture t, UVec2 scale) { if (t != null) DrawTexture(new URect(pos.x, pos.y, t.width * scale.x, t.height * scale.y), t); }
		public void PictureSized(UVec2 pos, UnityEngine.Texture t, UVec2 size) { if (t != null) DrawTexture(new URect(pos.x, pos.y, size.x, size.y), t); }
		public void PictureCentered(UVec2 pos, UnityEngine.Texture t, UVec2 scale)
		{
			if (t == null) return;
			var v = new UVec2(t.width * scale.x, t.height * scale.y);
			DrawTexture(new URect(pos.x - v.x / 2f, pos.y - v.y / 2f, v.x, v.y), Tex(t), scaleToFit: true);
		}
		/// non-additive path (the additive one is BattleScreenView's mark)
		public void PictureCentereNoScale(UVec2 pos, UnityEngine.Texture t, UVec2 scale)
		{
			if (t == null) return;
			var v = new UVec2(t.width * scale.x, t.height * scale.y);
			DrawTexture(new URect(pos.x - v.x / 2f, pos.y - v.y / 2f, v.x, v.y), t);
		}

		// ------------------------------------------------------------------ text
		/// gui.TextLabel
		public void TextLabel(URect r, object content, int textSize = 16, string textColor = "#FFFFFF", UnityEngine.TextAnchor alignment = UnityEngine.TextAnchor.UpperLeft, bool wordWrap = true)
		{
			var l = Next<G.Label>();
			UiText.Set(l, content?.ToString() ?? "", textSize, textColor, C(GuiColor));
			UiText.Place(l, r.x, r.y, r.width, r.height, alignment, wordWrap);
			Transform(l, l.Position.X, l.Position.Y);
		}

		/// gui.TextField (display only; editable fields are native LineEdit/TextEdit nodes in the views)
		public void TextField(URect r, object content, int textSize = 16, string textColor = "#FFFFFF", UnityEngine.TextAnchor alignment = UnityEngine.TextAnchor.UpperLeft)
		{
			var l = Next<G.Label>();
			UiText.Field(l, content?.ToString() ?? "", textSize, textColor, C(GuiColor));
			UiText.Place(l, r.x, r.y, r.width, r.height, alignment, true);
			Transform(l, l.Position.X, l.Position.Y);
		}

		/// gui.TextField(rect, text, size, colour, alignment, editable, selectable): editable (and not disabled) = a
		/// GUI.TextArea(rect, text, textMaxSize, skin.label with the font/size/alignment/colour set); else a label
		public string TextField(URect r, string text, int textSize, string textColor, UnityEngine.TextAnchor alignment, bool editable, bool selectable = false)
		{
			if (!(editable && !Disabled)) { TextField(r, text, textSize, textColor, alignment); return text; }
			if (text.Length > 2 && text[0] == '[' && text[1] == '#' && text.Length > 9) { textColor = text.Substring(1, 7); text = text.Remove(0, 9); }
			textColor = textColor.Trim();
			if (textColor.Length < 7) textColor = "#FFFFFF";
			var st = new UnityEngine.GUIStyle(MainGUI.Instance.skin.label) { fontSize = textSize, font = MainGUI.Instance.fontDNC57, alignment = alignment };
			if (textColor.Length > 7)
				switch (textColor[8]) { case 'D': st.font = MainGUI.Instance.fontDNC57; break; case 'T': st.font = MainGUI.Instance.fontTahoma; break; case 'M': st.font = MainGUI.Instance.fontMicra; break; case 'A': st.font = null; break; }
			int rr = 0, gg = 0, bb = 0;
			if (System.Text.RegularExpressions.Regex.IsMatch(textColor.Substring(1, 6), "^[0-9,A-F,a-f]+$")) { rr = System.Convert.ToInt32(textColor.Substring(1, 2), 16); gg = System.Convert.ToInt32(textColor.Substring(3, 2), 16); bb = System.Convert.ToInt32(textColor.Substring(5, 2), 16); }
			st.normal.textColor = new UColor(rr / 256f, gg / 256f, bb / 256f);
			// a one-line field in the label style (LineEdit: the style's alignment; Return is the game's key, never a newline)
			return TextOf(TextInput(r, text, MainGUI.Instance.textMaxSize, st, false, false, '*'));
		}

		/// gui.TextField(rect, Int/int, ...) (MainGUI's overload: the value as text)
		public string TextField(URect r, int value, int textSize, string textColor, UnityEngine.TextAnchor alignment, bool editable, bool selectable = false) => TextField(r, value.ToString(), textSize, textColor, alignment, editable, selectable);

		/// gui.TextFieldBacgr: a black box at 0.4 alpha behind centred text
		public void TextFieldBacgr(URect textRect, string str, int fontsize, string colortext, UnityEngine.TextAnchor alignment = UnityEngine.TextAnchor.UpperCenter, float backgrAlpha = 1f)
		{
			var font = UiText.DNC57;
			if (colortext.Length >= 8) { if (colortext[8] == 'T') font = UiText.Tahoma; if (colortext[8] == 'M') font = UiText.Micra; }
			if (backgrAlpha > 1f) backgrAlpha = 1f;
			color = Colors.alpha(color, backgrAlpha * 0.4f);
			float w = UiText.CalcWidth(str, font, fontsize);
			PictureSized(new UVec2((textRect.xMax + textRect.xMin - w) / 2f, textRect.yMin + 2f), MainGUI.Instance.black, new UVec2(w + 2f, UiText.CalcHeight(str, textRect.width, font, fontsize) - 5f));
			color = Colors.alpha(color, backgrAlpha);
			TextLabel(textRect, str, fontsize, colortext, alignment);
		}

		/// gui.CompositeText: one run of a sentence, advancing rect.x; BackgrAlpha > 1 = MainGUI.visibility
		public void CompositeText(ref URect rect, string str, int fontsize, string colr, UnityEngine.TextAnchor alignment = UnityEngine.TextAnchor.UpperCenter, float backgrAlpha = 2f)
		{
			if (backgrAlpha > 1f) backgrAlpha = MainGUI.Instance.visibility;
			float width = UiText.CalcWidth(str, UiText.DNC57, fontsize);
			rect.Set(rect.xMin, rect.yMin, width, rect.height);
			TextFieldBacgr(rect, str, fontsize, colr, alignment, backgrAlpha);
			rect.Set(rect.xMax + 2f, rect.y, rect.width, rect.height);
		}

		public void CompositeTextClean(ref URect rect, string str, int fontsize, string colr, UnityEngine.TextAnchor alignment = UnityEngine.TextAnchor.UpperCenter)
		{
			float width = UiText.CalcWidth(str, UiText.DNC57, fontsize);
			rect.Set(rect.xMin, rect.yMin, width, rect.height);
			TextLabel(rect, str, fontsize, colr, alignment);
			rect.Set(rect.xMax + 2f, rect.y, rect.width, rect.height);
		}

		public float CalcWidth(string text, UnityEngine.Font font, int size) => UiText.CalcWidth(text, UiText.FontOf(font), size);
		public float CalcHeight(string text, float width, UnityEngine.Font font, int size) => UiText.CalcHeight(text, width, UiText.FontOf(font), size);

		// ------------------------------------------------------------------ GUIStyle-drawn (GUI.Label / Box / Button)
		UiStyleBox StyleBox(URect r, string text, UnityEngine.GUIStyle style, bool interactive)
		{
			var b = Next<UiStyleBox>();
			b.Style = style == null ? null : new UnityEngine.GUIStyle(style);   // as drawn now (callers swap skin textures around calls)
			b.Text = text ?? ""; b.Interactive = interactive && UnityEngine.GUI.enabled;
			b.Position = new G.Vector2(r.x, r.y); b.Size = new G.Vector2(r.width, r.height);
			b.Tint = C(GuiColor * UnityEngine.GUI.contentColor);
			b.BgTint = C(GuiColor * UnityEngine.GUI.backgroundColor);
			Transform(b, r.x, r.y);
			return b;
		}

		/// GUI.Label/Button with a GUIContent: its image (scaled down to fit, aligned in the padding like GUIRoot.DrawStyle)
		/// then its text
		void ContentImage(URect r, UnityEngine.GUIContent c, UnityEngine.GUIStyle s)
		{
			if (c?.image == null || s == null || s.imagePosition == UnityEngine.ImagePosition.TextOnly) return;
			var inner = new URect(r.x + s.padding.left + s.contentOffset.x, r.y + s.padding.top + s.contentOffset.y, r.width - s.padding.horizontal, r.height - s.padding.vertical);
			float iw = c.image.width, ih = c.image.height;
			float sc = System.Math.Min(1f, System.Math.Min(inner.width / System.Math.Max(iw, 1), inner.height / System.Math.Max(ih, 1))); iw *= sc; ih *= sc;
			int h = (int)s.alignment % 3, v = (int)s.alignment / 3;
			float x = h == 0 ? inner.x : h == 1 ? inner.x + (inner.width - iw) * 0.5f : inner.xMax - iw;
			float y = v == 0 ? inner.y : v == 1 ? inner.y + (inner.height - ih) * 0.5f : inner.yMax - ih;
			if (s.imagePosition == UnityEngine.ImagePosition.ImageLeft && !string.IsNullOrEmpty(c.text)) x = inner.x;
			var save = GuiColor; GuiColor = GuiColor * UnityEngine.GUI.contentColor;
			DrawTexture(new URect(x, y, iw, ih), c.image);
			GuiColor = save;
		}
		public void Label(URect position, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { StyleBox(position, content?.text, style, false); ContentImage(position, content, style); }
		public void Label(URect position, UnityEngine.GUIContent content) => Label(position, content, UnityEngine.GUI.skin.label);
		public void Label(URect position, UnityEngine.Texture image) => Label(position, new UnityEngine.GUIContent(image), UnityEngine.GUI.skin.label);
		public void Label(URect position, UnityEngine.Texture image, UnityEngine.GUIStyle style) => Label(position, new UnityEngine.GUIContent(image), style);
		public bool Button(URect position, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { var b = StyleBox(position, content?.text, style, true); ContentImage(position, content, style); return b.TakeClick(); }
		public bool Button(URect position, UnityEngine.GUIContent content) => Button(position, content, UnityEngine.GUI.skin.button);
		public bool Button(URect position, UnityEngine.Texture image, UnityEngine.GUIStyle style) => Button(position, new UnityEngine.GUIContent(image), style);
		public bool Button(URect position, UnityEngine.Texture image) => Button(position, new UnityEngine.GUIContent(image), UnityEngine.GUI.skin.button);
		public void Box(URect position, string text) => Box(position, text, UnityEngine.GUI.skin.box);
		public void Box(URect position, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { StyleBox(position, content?.text, style, false); ContentImage(position, content, style); }

		/// GUI.Label(rect, text, style)
		public void Label(URect position, string text, UnityEngine.GUIStyle style) => StyleBox(position, text, style, false);
		/// GUI.Label(rect, text) with the current skin's label
		public void Label(URect position, string text) => StyleBox(position, text, UnityEngine.GUI.skin.label, false);
		/// GUI.Box(rect, text, style)
		public void Box(URect position, string text, UnityEngine.GUIStyle style) => StyleBox(position, text, style, false);
		/// GUI.Button(rect, text, style): true on the release over it
		public bool Button(URect position, string text, UnityEngine.GUIStyle style) { var b = StyleBox(position, text, style, true); return b.TakeClick(); }
		public bool Button(URect position, string text) => Button(position, text, UnityEngine.GUI.skin.button);

		// ------------------------------------------------------------------ buttons
		/// gui.Button: a pooled UiButton; Clicked is the click since the last frame
		public ButtonState Button(UVec2 pos, UnityEngine.Texture2D idle = null, UnityEngine.Texture2D over = null, UnityEngine.Texture2D selected = null, string text = "", int textSize = 24, string textColor = "#ffffff", UnityEngine.TextAnchor anchor = UnityEngine.TextAnchor.MiddleCenter, ButtonState? state = null, UVec2? scale = null, UnityEngine.AudioClip hoverSound = null, UnityEngine.AudioClip clickSound = null)
		{
			var b = Next<UiButton>();
			b.MouseFilter = G.Control.MouseFilterEnum.Stop;
			b.AutoToggle = false;
			b.Idle = idle?.GodotTexture; b.Over = over?.GodotTexture; b.SelectedTex = selected?.GodotTexture;
			b.Text = text ?? ""; b.TextSize = textSize; b.TextColor = textColor; b.Anchor = anchor;
			b.Scale = scale is { } s ? new G.Vector2(s.x, s.y) : null;
			b.Disabled = Disabled || !UnityEngine.GUI.enabled;
			b.HoverSound = hoverSound; b.ClickSound = clickSound;
			b.Tint = C(GuiColor);
			b.Position = new G.Vector2(pos.x, pos.y);
			if (state.HasValue && b.Selected == null) b.Selected = state.Value.Selected;
			if (!state.HasValue) b.Selected = null;
			bool clicked = b.TakeClick();
			if (Disabled) return new ButtonState(h: false, c: false, s: false);
			if (!b.Hover && !clicked) return new ButtonState(h: false, c: false, s: false);
			var result = state ?? default;
			result.Hover = b.Hover; result.Clicked = clicked;
			if (clicked && selected != null && state.HasValue) result.Selected = !result.Selected;
			b.Selected = state.HasValue ? result.Selected : null;
			return result;
		}
	}
}
