using System;
using System.Collections.Generic;
using UnityEngine;

namespace CW.UI
{
	/// GUILayout on UiDraw: the shim's layout algorithm (UnityShim/GUIRoot.cs GUILayout, an approximation of Unity's:
	/// rows advance by the control height, nested horizontal groups by 22 px, vertical groups in a row by 100 px),
	/// kept so layout-built forms (DebugAnimations, LoginGUI) place their controls as before.
	public sealed class UiLayout
	{
		sealed class Group { public Rect rect; public bool horizontal; public float cursor; }
		readonly Stack<Group> m_Groups = new();
		readonly UiDraw m_Ui;
		internal UiLayout(UiDraw ui) { m_Ui = ui; }
		internal void Begin() { m_Groups.Clear(); m_Groups.Push(new Group { rect = new Rect(0, 0, m_Ui.ScreenWidth, m_Ui.ScreenHeight) }); }

		Rect Next(GUIStyle style, GUIContent content, GUILayoutOption[] opts)
		{
			var g = m_Groups.Count > 0 ? m_Groups.Peek() : new Group { rect = new Rect(0, 0, m_Ui.ScreenWidth, m_Ui.ScreenHeight) };
			Vector2 sz = style != null && content != null ? style.CalcSize(content) : new Vector2(0, 0);
			float w = g.horizontal ? sz.x : g.rect.width, h = sz.y;
			foreach (var o in opts ?? Array.Empty<GUILayoutOption>()) { if (o.type == 0) w = o.value; else if (o.type == 1) h = o.value; else if (o.type == 2) w = Math.Max(w, o.value); else if (o.type == 3) h = Math.Max(h, o.value); else if (o.type == 4) w = Math.Min(w, o.value); else if (o.type == 5) h = Math.Min(h, o.value); }
			Rect r = g.horizontal ? new Rect(g.rect.x + g.cursor, g.rect.y, w, h) : new Rect(g.rect.x, g.rect.y + g.cursor, w, h);
			g.cursor += (g.horizontal ? w : h) + (style?.margin?.vertical ?? 0) * 0.5f;
			return r;
		}

		public void Label(string text, params GUILayoutOption[] o) => m_Ui.Label(Next(GUI.skin.label, new GUIContent(text), o), text);
		public void Label(string text, GUIStyle style, params GUILayoutOption[] o) => m_Ui.Label(Next(style, new GUIContent(text), o), text, style);
		public void Box(string text, params GUILayoutOption[] o) => m_Ui.Box(Next(GUI.skin.box, new GUIContent(text), o), text, GUI.skin.box);
		public void Box(string text, GUIStyle style, params GUILayoutOption[] o) => m_Ui.Box(Next(style, new GUIContent(text), o), text, style);
		public bool Button(string text, params GUILayoutOption[] o) => m_Ui.Button(Next(GUI.skin.button, new GUIContent(text), o), text);
		public bool Button(string text, GUIStyle style, params GUILayoutOption[] o) => m_Ui.Button(Next(style, new GUIContent(text), o), text, style);
		public bool Toggle(bool v, string text, params GUILayoutOption[] o) => m_Ui.GuiToggle(Next(GUI.skin.toggle, new GUIContent(text), o), v, text);
		public string TextField(string text, params GUILayoutOption[] o) => m_Ui.GuiTextField(Next(GUI.skin.textField, new GUIContent(text), o), text);
		public float HorizontalSlider(float v, float l, float r, params GUILayoutOption[] o) => m_Ui.GuiHorizontalSlider(Next(GUI.skin.horizontalSlider, new GUIContent(""), o), v, l, r);
		public void Space(float pixels) { if (m_Groups.Count > 0) m_Groups.Peek().cursor += pixels; }
		public void FlexibleSpace() { }
		public void BeginHorizontal(params GUILayoutOption[] o) => Push(true);
		public void BeginHorizontal(GUIStyle style, params GUILayoutOption[] o) => Push(true);
		public void EndHorizontal() => Pop();
		public void BeginVertical(params GUILayoutOption[] o) => Push(false);
		public void BeginVertical(GUIStyle style, params GUILayoutOption[] o) => Push(false);
		public void EndVertical() => Pop();
		public void BeginArea(Rect screenRect) { m_Groups.Push(new Group { rect = screenRect }); }
		public void BeginArea(Rect screenRect, GUIStyle style) => BeginArea(screenRect);
		public void EndArea() { if (m_Groups.Count > 1) m_Groups.Pop(); }

		void Push(bool horiz)
		{
			var parent = m_Groups.Count > 0 ? m_Groups.Peek() : new Group { rect = new Rect(0, 0, m_Ui.ScreenWidth, m_Ui.ScreenHeight) };
			Rect r = parent.horizontal ? new Rect(parent.rect.x + parent.cursor, parent.rect.y, parent.rect.width - parent.cursor, parent.rect.height) : new Rect(parent.rect.x, parent.rect.y + parent.cursor, parent.rect.width, parent.rect.height - parent.cursor);
			m_Groups.Push(new Group { rect = r, horizontal = horiz });
		}

		void Pop()
		{
			if (m_Groups.Count <= 1) return;
			var g = m_Groups.Pop(); var p = m_Groups.Peek();
			p.cursor += g.horizontal ? (p.horizontal ? g.cursor : 22f) : (p.horizontal ? 100f : g.cursor);
		}
	}
}
