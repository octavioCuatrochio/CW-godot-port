using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;
using UColor = CW.Port.Color;
using URect = CW.Port.Rect;
using UVec2 = CW.Port.Vector2;

namespace CW.UI
{
	/// MainGUI's draw helpers (gui.Picture, TextLabel, TextField, Button, BeginGroup, CompositeText, RotateGUI ...) on
	/// retained Godot nodes. A view runs the form's former drawing code against it once per frame (Begin ... End); each
	/// call reuses the node at the same position in the same group (TextureRect / Label / UiButton / clip Control), so
	/// the node order is the draw order. Colour rules are MainGUI's: `color` = accumColor (getter) / UiState.color =
	/// accumColor * value (setter); BeginGroup saves UiState.color, EndGroup restores it and resets accumColor to white;
	/// BeginGroup(rect, isDisable) sets the persistent `disabled` flag that Button honours.
	public sealed partial class UiDraw
	{
		sealed class Group { public G.Control Node; public int Used; public UColor SavedColor; public UVec2 Screen; }

		readonly G.Control m_Root;
		readonly Dictionary<G.Control, List<G.Control>> m_Pools = new();
		readonly Stack<Group> m_Stack = new();
		readonly HashSet<G.Control> m_Touched = new();
		UColor m_Accum = UColor.white;
		/// UiState.matrix (screen space, applied after the group offsets like Unity's GUIClip)
		public CW.Port.Matrix4x4 matrix = CW.Port.Matrix4x4.identity;

		/// UiState.color
		public UColor GuiColor = UColor.white;
		/// MainGUI.disabled
		/// MainGUI.disabled: one field shared by every form (gui.BeginGroup(rect, isDisable) sets it; it persists across frames)
		public static bool Disabled;

		public UiDraw(G.Control root) { m_Root = root; Layout = new UiLayout(this); }

		/// UiLayoutOptions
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
			m_Accum = UColor.white; GuiColor = UColor.white; matrix = CW.Port.Matrix4x4.identity;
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
				if (!m_Touched.Contains(parent)) foreach (var n in pool) SetVisible(n, false);
			MainGUIColorReset();
		}

		void MainGUIColorReset() { m_Accum = UColor.white; GuiColor = UColor.white; }

		void Trim(Group g)
		{
			if (!m_Pools.TryGetValue(g.Node, out var pool)) return;
			for (int i = g.Used; i < pool.Count; i++) SetVisible(pool[i], false);
		}

		T Next<T>() where T : G.Control, new()
		{
			var g = m_Stack.Peek();
			if (!m_Pools.TryGetValue(g.Node, out var pool)) m_Pools[g.Node] = pool = new List<G.Control>();
			int i = g.Used++;
			// exact type: every node is a Control, so `is T` let a group (T = Control) take over a button or label node, which then
			// kept its texture/text stretched to the group's rect (settings: GAME tab's price buttons smeared over VIDEO/AUDIO)
			if (i < pool.Count && pool[i].GetType() == typeof(T)) { var same = (T)pool[i]; SetVisible(same, true); return same; }
			// another node of this type further down (the sequence shifted): bring it here; nodes are never freed, so a
			// group keeps its children and a text field its focus
			for (int j = i + 1; j < pool.Count; j++)
				if (pool[j].GetType() == typeof(T) && pool[j] is T later)
				{
					pool.RemoveAt(j); pool.Insert(i, later);
					g.Node.MoveChild(later, i);
					SetVisible(later, true);
					return later;
				}
			var n = new T { MouseFilter = G.Control.MouseFilterEnum.Ignore };
			Track(n);
			if (n is G.TextureRect tr) tr.ExpandMode = G.TextureRect.ExpandModeEnum.IgnoreSize;
			pool.Insert(System.Math.Min(i, pool.Count), n);
			g.Node.AddChild(n);
			g.Node.MoveChild(n, i);
			return n;
		}

		/// Unity GUI vertex colours are Color32: each channel clamped to 0..1 (a faded-out Alpha goes below 0)
		static G.Color C(UColor c) => new(Godot.Mathf.Clamp(c.r, 0f, 1f), Godot.Mathf.Clamp(c.g, 0f, 1f), Godot.Mathf.Clamp(c.b, 0f, 1f), Godot.Mathf.Clamp(c.a, 0f, 1f));
		static G.Texture2D Tex(CW.Port.Texture t) => t switch
		{
			CW.Port.Texture2D t2 => t2.GodotTexture,
			CW.Port.RenderTexture rt => rt.GodotTexture,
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
			SetClip(c, true);
			SetRect(c, new G.Vector2(r.x, r.y), new G.Vector2(r.width, r.height));
			SetRotation(c, 0f); SetModulate(c, G.Colors.White);
			var parent = m_Stack.Peek();
			m_Stack.Push(new Group { Node = c, SavedColor = GuiColor, Screen = parent.Screen + new UVec2(r.x, r.y) });
			m_Touched.Add(c);
		}

		/// UiState.BeginGroup / UiState.EndGroup (clip + offset; colour untouched, unlike gui.BeginGroup)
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

		/// gui.RotateGUI(angle, centre): 0 resets UiState.matrix, else UiUtility.RotateAroundPivot
		public void RotateGUI(float angle, UVec2 center)
		{
			if (angle == 0f) matrix = CW.Port.Matrix4x4.TRS(CW.Port.Vector3.zero, CW.Port.Quaternion.identity, CW.Port.Vector3.one);
			else GuiRotateAroundPivot(angle, center);
		}

		UVec2 Unclip(UVec2 p) => p + m_Stack.Peek().Screen;

		/// UiUtility.RotateAroundPivot: UiState.matrix = T(p) R(angle) T(-p) * UiState.matrix, p = the pivot in screen space
		public void GuiRotateAroundPivot(float angle, UVec2 pivot)
		{
			var p = Unclip(pivot);
			matrix = CW.Port.Matrix4x4.TRS(new CW.Port.Vector3(p.x, p.y, 0f), CW.Port.Quaternion.EulerGui(0f, 0f, angle), CW.Port.Vector3.one)
				* CW.Port.Matrix4x4.TRS(new CW.Port.Vector3(-p.x, -p.y, 0f), CW.Port.Quaternion.identity, CW.Port.Vector3.one) * matrix;
		}

		/// UiUtility.ScaleAroundPivot: UiState.matrix = T(p) S(scale) T(-p) * UiState.matrix
		public void GuiScaleAroundPivot(UVec2 scale, UVec2 pivot)
		{
			var p = Unclip(pivot);
			matrix = CW.Port.Matrix4x4.TRS(new CW.Port.Vector3(p.x, p.y, 0f), CW.Port.Quaternion.identity, new CW.Port.Vector3(scale.x, scale.y, 1f))
				* CW.Port.Matrix4x4.TRS(new CW.Port.Vector3(-p.x, -p.y, 0f), CW.Port.Quaternion.identity, CW.Port.Vector3.one) * matrix;
		}

		/// the node's transform for UiState.matrix: screen point s = group + (x, y) maps to A s + t; with the node's pivot at
		/// its top-left, position = A s + t - group, rotation/scale = A (rotation + scale, no shear)
		void Transform(G.Control n, float x, float y)
		{
			var m = matrix;
			SetPivot(n, G.Vector2.Zero);
			if (m.isIdentity) { SetRotation(n, 0f); SetScale(n, G.Vector2.One); return; }
			var g = m_Stack.Peek().Screen;
			float a = m.m00, b = m.m10, c = m.m01, d = m.m11;
			float sx = (float)System.Math.Sqrt(a * a + b * b);
			float rot = (float)System.Math.Atan2(b, a);
			float sy = sx == 0f ? 0f : (a * d - b * c) / sx;
			float px = g.x + x, py = g.y + y;
			float tx = a * px + c * py + m.m03, ty = b * px + d * py + m.m13;
			if (n is G.TextureRect) SetPosition(n, new G.Vector2(tx - g.x, ty - g.y)); else n.Position = new G.Vector2(tx - g.x, ty - g.y);
			SetRotation(n, rot);
			SetScale(n, new G.Vector2(sx, sy));
		}

		/// Event.current.mousePosition (current group coordinates)
		public UVec2 MousePosition { get { var l = m_Stack.Peek().Node.GetGlobalTransformWithCanvas().AffineInverse() * UiRoot.MouseScreen; return new UVec2(l.X, l.Y); } }
		/// an Event.current ScrollWheel this frame
		public bool WheelThisFrame => UiRoot.WheelDeltaThisFrame != 0f;

		// ------------------------------------------------------------------ pictures
		/// UiState.DrawTexture(rect, tex) StretchToFill under UiState.color
		public void DrawTexture(URect r, CW.Port.Texture tex) => DrawTexture(r, Tex(tex));
		public void DrawTexture(URect r, CW.Port.Texture tex, CW.UI.ScaleMode mode, bool alphaBlend = true) => DrawTexture(r, Tex(tex), mode == CW.UI.ScaleMode.ScaleToFit, mode == CW.UI.ScaleMode.ScaleAndCrop);

		/// UiState.DrawTexture with imageAspect: a non-zero aspect replaces the texture's own (ScaleToFit fits a rect of that
		/// aspect, centred, as UiState.CalculateScaledTextureRects; ScaleAndCrop keeps the texture's aspect)
		public void DrawTexture(URect r, CW.Port.Texture tex, CW.UI.ScaleMode mode, bool alphaBlend, float imageAspect)
		{
			if (imageAspect == 0f || mode != CW.UI.ScaleMode.ScaleToFit) { DrawTexture(r, tex, mode, alphaBlend); return; }
			float ra = r.width / r.height;
			if (ra > imageAspect) { float w = r.height * imageAspect; r = new URect(r.x + (r.width - w) * 0.5f, r.y, w, r.height); }
			else { float h = r.width / imageAspect; r = new URect(r.x, r.y + (r.height - h) * 0.5f, r.width, h); }
			DrawTexture(r, Tex(tex));
		}

		/// Unity draws a rect with a negative width/height extending left/up from its position, the image mirrored (the weapon
		/// stat bars rely on it: ProgressBarLineInvert grows each segment leftwards); a Godot Control can't have a negative size
		static void SetFlip(G.TextureRect n, bool fx, bool fy)
		{
			if (n.FlipH != fx) n.FlipH = fx;
			if (n.FlipV != fy) n.FlipV = fy;
		}

		public void DrawTexture(URect r, G.Texture2D tex, bool scaleToFit = false, bool scaleAndCrop = false)
		{
			if (tex == null) return;
			var n = Next<G.TextureRect>();
			bool fx = r.width < 0f, fy = r.height < 0f;
			if (fx) r = new URect(r.x + r.width, r.y, -r.width, r.height);
			if (fy) r = new URect(r.x, r.y + r.height, r.width, -r.height);
			SetFlip(n, fx, fy);
			SetTexture(n, tex);
			SetStretch(n, scaleToFit ? G.TextureRect.StretchModeEnum.KeepAspectCentered : scaleAndCrop ? G.TextureRect.StretchModeEnum.KeepAspectCovered : G.TextureRect.StretchModeEnum.Scale);
			SetMaterial(n, null);
			SetRect(n, new G.Vector2(r.x, r.y), new G.Vector2(r.width, r.height));
			SetModulate(n, C(GuiColor));
			Transform(n, r.x, r.y);
		}

		static readonly G.Shader s_UnlitTransparent = G.GD.Load<G.Shader>("res://ui/shaders/unlit_transparent.gdshader");

		/// Graphics.DrawTexture(screenRect, tex, sourceRect, borders, colour, mat) in GUI space. The console's
		/// "p0/Unlit/Transparent" material: its own colour and _MainTex scale/offset (ui/shaders/unlit_transparent);
		/// the muzzle flash's "Particles/AdditiveSimple" (ui/shaders/additive_simple); any other material: the texture
		/// under the given colour.
		public void GraphicsDrawTexture(URect r, CW.Port.Texture tex, URect sourceRect, int l, int rr, int t, int b, UColor color, CW.Port.Material mat = null)
		{
			var gt = Tex(tex);
			if (gt == null) return;
			var n = Next<G.TextureRect>();
			SetFlip(n, false, false);
			SetTexture(n, gt); SetStretch(n, G.TextureRect.StretchModeEnum.Scale);
			SetRect(n, new G.Vector2(r.x, r.y), new G.Vector2(r.width, r.height));
			if (mat != null && mat.shader != null && mat.shader.name == "p0/Unlit/Transparent")
			{
				var sm = St(n).Mat as G.ShaderMaterial;
				if (sm == null || sm.Shader != s_UnlitTransparent) SetMaterial(n, sm = new G.ShaderMaterial { Shader = s_UnlitTransparent });
				var mc = mat.color; var sc = mat.mainTextureScale; var of = mat.mainTextureOffset;
				sm.SetShaderParameter(SN.Of("tint"), new G.Color(mc.r, mc.g, mc.b, mc.a));
				sm.SetShaderParameter(SN.Of("uv_scale"), new G.Vector2(sc.x, sc.y));
				sm.SetShaderParameter(SN.Of("uv_offset"), new G.Vector2(of.x, of.y));
				sm.SetShaderParameter(SN.Of("tex"), gt);
				SetModulate(n, G.Colors.White);
			}
			else if (mat != null && mat.shader != null && mat.shader.name == "Particles/AdditiveSimple")
			{
				var sm = St(n).Mat as G.ShaderMaterial;
				if (sm == null || sm.Shader != s_AdditiveSimple) SetMaterial(n, sm = new G.ShaderMaterial { Shader = s_AdditiveSimple });
				sm.SetShaderParameter(SN.Of("vcolor"), new G.Vector4(color.r, color.g, color.b, color.a));
				sm.SetShaderParameter(SN.Of("tex"), gt);
				SetModulate(n, G.Colors.White);
			}
			else { SetMaterial(n, null); SetModulate(n, C(color)); }
			Transform(n, r.x, r.y);
		}

		static readonly G.Shader s_AdditiveSimple = G.GD.Load<G.Shader>("res://ui/shaders/additive_simple.gdshader");

		static readonly G.Shader s_TexCoords = G.GD.Load<G.Shader>("res://ui/shaders/texcoords.gdshader");

		/// texCoords outside 0..1 (GUIMaskTex fitting a mask, GUITiledTex tiling): sampled with the texture's wrap mode
		void DrawTextureWrapped(URect r, CW.Port.Texture tex, G.Texture2D gt, URect uv)
		{
			var n = Next<G.TextureRect>();
			SetFlip(n, false, false);
			SetTexture(n, gt); SetStretch(n, G.TextureRect.StretchModeEnum.Scale);
			var sm = St(n).Mat as G.ShaderMaterial;
			if (sm == null || sm.Shader != s_TexCoords) SetMaterial(n, sm = new G.ShaderMaterial { Shader = s_TexCoords });
			sm.SetShaderParameter(SN.Of("uv_rect"), new G.Vector4(uv.x, uv.y, uv.width, uv.height));
			sm.SetShaderParameter(SN.Of("repeat_uv"), tex.wrapMode == CW.Port.TextureWrapMode.Repeat);
			sm.SetShaderParameter(SN.Of("tex"), gt);
			SetRect(n, new G.Vector2(r.x, r.y), new G.Vector2(r.width, r.height));
			SetModulate(n, C(GuiColor));
			Transform(n, r.x, r.y);
		}

		/// UiState.DrawTextureWithTexCoords: texCoords in Unity UVs (origin bottom-left) as a region of the texture
		public void DrawTextureWithTexCoords(URect r, CW.Port.Texture tex, URect uv, bool alphaBlend = true)
		{
			var gt = Tex(tex);
			if (gt == null) return;
			if (uv.x < 0f || uv.y < 0f || uv.xMax > 1f || uv.yMax > 1f) { DrawTextureWrapped(r, tex, gt, uv); return; }
			float tw = gt.GetWidth(), th = gt.GetHeight();
			var n = Next<G.TextureRect>();
			SetFlip(n, false, false);
			var at = St(n).Tex as G.AtlasTexture;
			if (at == null || at.Atlas != gt) SetTexture(n, at = new G.AtlasTexture { Atlas = gt });
			at.Region = new G.Rect2(uv.x * tw, (1f - uv.y - uv.height) * th, uv.width * tw, uv.height * th);
			SetStretch(n, G.TextureRect.StretchModeEnum.Scale); SetMaterial(n, null);
			SetRect(n, new G.Vector2(r.x, r.y), new G.Vector2(r.width, r.height));
			SetModulate(n, C(GuiColor));
			Transform(n, r.x, r.y);
		}

		public void Picture(UVec2 pos, CW.Port.Texture t) { if (t != null) DrawTexture(new URect(pos.x, pos.y, t.width, t.height), t); }
		public void Picture(UVec2 pos, CW.Port.Texture t, UVec2 scale) { if (t != null) DrawTexture(new URect(pos.x, pos.y, t.width * scale.x, t.height * scale.y), t); }
		public void PictureSized(UVec2 pos, CW.Port.Texture t, UVec2 size) { if (t != null) DrawTexture(new URect(pos.x, pos.y, size.x, size.y), t); }
		public void PictureCentered(UVec2 pos, CW.Port.Texture t, UVec2 scale)
		{
			if (t == null) return;
			var v = new UVec2(t.width * scale.x, t.height * scale.y);
			DrawTexture(new URect(pos.x - v.x / 2f, pos.y - v.y / 2f, v.x, v.y), Tex(t), scaleToFit: true);
		}
		/// non-additive path (the additive one is BattleScreenView's mark)
		public void PictureCentereNoScale(UVec2 pos, CW.Port.Texture t, UVec2 scale)
		{
			if (t == null) return;
			var v = new UVec2(t.width * scale.x, t.height * scale.y);
			DrawTexture(new URect(pos.x - v.x / 2f, pos.y - v.y / 2f, v.x, v.y), t);
		}

		// ------------------------------------------------------------------ text
		/// gui.TextLabel
		public void TextLabel(URect r, object content, int textSize = 16, string textColor = "#FFFFFF", CW.UI.TextAnchor alignment = CW.UI.TextAnchor.UpperLeft, bool wordWrap = true)
		{
			var l = Next<G.Label>();
			UiText.Set(l, content?.ToString() ?? "", textSize, textColor, C(GuiColor));
			UiText.Place(l, r.x, r.y, r.width, r.height, alignment, wordWrap);
			if (matrix.isIdentity) Transform(l, 0f, 0f); else Transform(l, l.Position.X, l.Position.Y);   // perf: x/y only matter under a matrix
		}

		/// gui.TextField (display only; editable fields are native LineEdit/TextEdit nodes in the views)
		public void TextField(URect r, object content, int textSize = 16, string textColor = "#FFFFFF", CW.UI.TextAnchor alignment = CW.UI.TextAnchor.UpperLeft)
		{
			var l = Next<G.Label>();
			UiText.Field(l, content?.ToString() ?? "", textSize, textColor, C(GuiColor));
			UiText.Place(l, r.x, r.y, r.width, r.height, alignment, true);
			if (matrix.isIdentity) Transform(l, 0f, 0f); else Transform(l, l.Position.X, l.Position.Y);   // perf: x/y only matter under a matrix
		}

		/// gui.TextField(rect, text, size, colour, alignment, editable, selectable): editable (and not disabled) = a
		/// UiState.TextArea(rect, text, textMaxSize, skin.label with the font/size/alignment/colour set); else a label
		public string TextField(URect r, string text, int textSize, string textColor, CW.UI.TextAnchor alignment, bool editable, bool selectable = false)
		{
			if (!(editable && !Disabled)) { TextField(r, text, textSize, textColor, alignment); return text; }
			if (text.Length > 2 && text[0] == '[' && text[1] == '#' && text.Length > 9) { textColor = text.Substring(1, 7); text = text.Remove(0, 9); }
			textColor = textColor.Trim();
			if (textColor.Length < 7) textColor = "#FFFFFF";
			var st = new CW.UI.UiStyle(MainGUI.Instance.skin.label) { fontSize = textSize, font = MainGUI.Instance.fontDNC57, alignment = alignment };
			if (textColor.Length > 7)
				switch (textColor[8]) { case 'D': st.font = MainGUI.Instance.fontDNC57; break; case 'T': st.font = MainGUI.Instance.fontTahoma; break; case 'M': st.font = MainGUI.Instance.fontMicra; break; case 'A': st.font = null; break; }
			int rr = 0, gg = 0, bb = 0;
			if (System.Text.RegularExpressions.Regex.IsMatch(textColor.Substring(1, 6), "^[0-9,A-F,a-f]+$")) { rr = System.Convert.ToInt32(textColor.Substring(1, 2), 16); gg = System.Convert.ToInt32(textColor.Substring(3, 2), 16); bb = System.Convert.ToInt32(textColor.Substring(5, 2), 16); }
			st.normal.textColor = new UColor(rr / 256f, gg / 256f, bb / 256f);
			// a one-line field in the label style (LineEdit: the style's alignment; Return is the game's key, never a newline)
			return TextOf(TextInput(r, text, MainGUI.Instance.textMaxSize, st, false, false, '*'));
		}

		/// gui.TextField(rect, Int/int, ...) (MainGUI's overload: the value as text)
		public string TextField(URect r, int value, int textSize, string textColor, CW.UI.TextAnchor alignment, bool editable, bool selectable = false) => TextField(r, value.ToString(), textSize, textColor, alignment, editable, selectable);

		/// gui.TextFieldBacgr: a black box at 0.4 alpha behind centred text
		public void TextFieldBacgr(URect textRect, string str, int fontsize, string colortext, CW.UI.TextAnchor alignment = CW.UI.TextAnchor.UpperCenter, float backgrAlpha = 1f)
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
		public void CompositeText(ref URect rect, string str, int fontsize, string colr, CW.UI.TextAnchor alignment = CW.UI.TextAnchor.UpperCenter, float backgrAlpha = 2f)
		{
			if (backgrAlpha > 1f) backgrAlpha = MainGUI.Instance.visibility;
			float width = UiText.CalcWidth(str, UiText.DNC57, fontsize);
			rect.Set(rect.xMin, rect.yMin, width, rect.height);
			TextFieldBacgr(rect, str, fontsize, colr, alignment, backgrAlpha);
			rect.Set(rect.xMax + 2f, rect.y, rect.width, rect.height);
		}

		public void CompositeTextClean(ref URect rect, string str, int fontsize, string colr, CW.UI.TextAnchor alignment = CW.UI.TextAnchor.UpperCenter)
		{
			float width = UiText.CalcWidth(str, UiText.DNC57, fontsize);
			rect.Set(rect.xMin, rect.yMin, width, rect.height);
			TextLabel(rect, str, fontsize, colr, alignment);
			rect.Set(rect.xMax + 2f, rect.y, rect.width, rect.height);
		}

		public float CalcWidth(string text, CW.Port.Font font, int size) => UiText.CalcWidth(text, UiText.FontOf(font), size);
		public float CalcHeight(string text, float width, CW.Port.Font font, int size) => UiText.CalcHeight(text, width, UiText.FontOf(font), size);

		// ------------------------------------------------------------------ UiStyle-drawn (UiState.Label / Box / Button)
		UiStyleBox StyleBox(URect r, string text, CW.UI.UiStyle style, bool interactive)
		{
			var b = Next<UiStyleBox>();
			// as drawn now (callers swap skin textures around calls): a copy, refreshed in place in the node's own style object
			// (HOTSPOTS H10: the copy constructor allocated 13 objects per widget per frame)
			if (style == null) b.Style = null;
			else { b.m_OwnStyle ??= new CW.UI.UiStyle(); b.m_OwnStyle.CopyFrom(style); b.Style = b.m_OwnStyle; }
			b.Text = SpanishText.Ui(text) ?? ""; b.Interactive = interactive && CW.UI.UiState.enabled;
			b.Position = new G.Vector2(r.x, r.y); b.Size = new G.Vector2(r.width, r.height);
			b.Tint = C(GuiColor * CW.UI.UiState.contentColor);
			b.BgTint = C(GuiColor * CW.UI.UiState.backgroundColor);
			Transform(b, r.x, r.y);
			return b;
		}

		/// UiState.Label/Button with a UiContent: its image (scaled down to fit, aligned in the padding like GUIRoot.DrawStyle)
		/// then its text
		void ContentImage(URect r, CW.UI.UiContent c, CW.UI.UiStyle s)
		{
			if (c?.image == null || s == null || s.imagePosition == CW.UI.ImagePosition.TextOnly) return;
			var inner = new URect(r.x + s.padding.left + s.contentOffset.x, r.y + s.padding.top + s.contentOffset.y, r.width - s.padding.horizontal, r.height - s.padding.vertical);
			float iw = c.image.width, ih = c.image.height;
			float sc = System.Math.Min(1f, System.Math.Min(inner.width / System.Math.Max(iw, 1), inner.height / System.Math.Max(ih, 1))); iw *= sc; ih *= sc;
			int h = (int)s.alignment % 3, v = (int)s.alignment / 3;
			float x = h == 0 ? inner.x : h == 1 ? inner.x + (inner.width - iw) * 0.5f : inner.xMax - iw;
			float y = v == 0 ? inner.y : v == 1 ? inner.y + (inner.height - ih) * 0.5f : inner.yMax - ih;
			if (s.imagePosition == CW.UI.ImagePosition.ImageLeft && !string.IsNullOrEmpty(c.text)) x = inner.x;
			var save = GuiColor; GuiColor = GuiColor * CW.UI.UiState.contentColor;
			DrawTexture(new URect(x, y, iw, ih), c.image);
			GuiColor = save;
		}
		public void Label(URect position, CW.UI.UiContent content, CW.UI.UiStyle style) { StyleBox(position, content?.text, style, false); ContentImage(position, content, style); }
		public void Label(URect position, CW.UI.UiContent content) => Label(position, content, CW.UI.UiState.skin.label);
		public void Label(URect position, CW.Port.Texture image) => Label(position, new CW.UI.UiContent(image), CW.UI.UiState.skin.label);
		public void Label(URect position, CW.Port.Texture image, CW.UI.UiStyle style) => Label(position, new CW.UI.UiContent(image), style);
		public bool Button(URect position, CW.UI.UiContent content, CW.UI.UiStyle style) { var b = StyleBox(position, content?.text, style, true); ContentImage(position, content, style); return b.TakeClick(); }
		public bool Button(URect position, CW.UI.UiContent content) => Button(position, content, CW.UI.UiState.skin.button);
		public bool Button(URect position, CW.Port.Texture image, CW.UI.UiStyle style) => Button(position, new CW.UI.UiContent(image), style);
		public bool Button(URect position, CW.Port.Texture image) => Button(position, new CW.UI.UiContent(image), CW.UI.UiState.skin.button);
		public void Box(URect position, string text) => Box(position, text, CW.UI.UiState.skin.box);
		public void Box(URect position, CW.UI.UiContent content, CW.UI.UiStyle style) { StyleBox(position, content?.text, style, false); ContentImage(position, content, style); }

		/// UiState.Label(rect, text, style)
		public void Label(URect position, string text, CW.UI.UiStyle style) => StyleBox(position, text, style, false);
		/// UiState.Label(rect, text) with the current skin's label
		public void Label(URect position, string text) => StyleBox(position, text, CW.UI.UiState.skin.label, false);
		/// UiState.Box(rect, text, style)
		public void Box(URect position, string text, CW.UI.UiStyle style) => StyleBox(position, text, style, false);
		/// UiState.Button(rect, text, style): true on the release over it
		public bool Button(URect position, string text, CW.UI.UiStyle style) { var b = StyleBox(position, text, style, true); return b.TakeClick(); }
		public bool Button(URect position, string text) => Button(position, text, CW.UI.UiState.skin.button);

		// ------------------------------------------------------------------ buttons
		/// gui.Button: a pooled UiButton; Clicked is the click since the last frame
		public ButtonState Button(UVec2 pos, CW.Port.Texture2D idle = null, CW.Port.Texture2D over = null, CW.Port.Texture2D selected = null, string text = "", int textSize = 24, string textColor = "#ffffff", CW.UI.TextAnchor anchor = CW.UI.TextAnchor.MiddleCenter, ButtonState? state = null, UVec2? scale = null, CW.Port.AudioClip hoverSound = null, CW.Port.AudioClip clickSound = null)
		{
			var b = Next<UiButton>();
			SetMouseFilter(b, G.Control.MouseFilterEnum.Stop);
			b.AutoToggle = false;
			b.Idle = idle?.GodotTexture; b.Over = over?.GodotTexture; b.SelectedTex = selected?.GodotTexture;
			b.Text = SpanishText.Ui(text) ?? ""; b.TextSize = textSize; b.TextColor = textColor; b.Anchor = anchor;
			b.Scale = scale is { } s ? new G.Vector2(s.x, s.y) : null;
			b.Disabled = Disabled || !CW.UI.UiState.enabled;
			b.HoverSound = hoverSound; b.ClickSound = clickSound;
			b.Tint = C(GuiColor);
			b.Position = new G.Vector2(pos.x, pos.y);
			if (state.HasValue) b.Selected = state.Value.Selected;   // MainGUI.Button draws the caller's state every frame (a reused node kept a stale one)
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
