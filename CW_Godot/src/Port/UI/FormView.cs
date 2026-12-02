using CW.Port;
using CW.UI;
using System;
using G = Godot;

namespace CW.UI
{
	/// A game form whose drawing code targets UiDraw instead of Unity IMGUI (its former OnGUI pass, renamed Draw).
	public interface INativeDraw
	{
		void Draw(UiDraw ui);
	}

	/// ui/<Form>.tscn root for a ported form: runs form.Draw(ui) once per frame (the Repaint pass) when the game would have
	/// called that pass (Forms.cs / MainGUI.MasterGUI):
	///   Pass 0 GameGUI      HUD: UiRoot.HudVisible and form.isRendering
	///   Pass 1 InterfaceGUI menus: MainGUI.Visible, form.isRendering and form.Visible
	///   Pass 2 LateGUI      MainGUI rendering, form.isRendering and form.Visible (Forms.LateGUI)
	///   Pass 3 MasterGUI    form.isRendering (Main.OnGUI → Forms.MasterGUI); drawn after all Pass 1 forms (MainGUI.DrawMaster)
	///   Pass 4 OnGUI        a plain MonoBehaviour: every active and enabled instance (Unity calls their OnGUI)
	///   Pass 5 PreGUI       MainGUI rendering (Forms.PreGUI calls every form)
	///   Pass 6 Popup        PopupGUI.InterfaceGUI while MainGUI is hidden in the standalone login (Forms.PopupInterfaceGUI)
	/// Method = the form's draw method for this pass (Draw, or DrawInterface / DrawGame ... for forms with two passes).
	public partial class FormView : UiView
	{
		[G.Export] public string FormType = "";
		[G.Export] public int Pass;
		[G.Export] public string Method = "Draw";
		System.Reflection.MethodInfo m_Method;

		UiDraw m_Ui;
		Type m_Type;
		Form m_Form;
		bool m_Logged;
		static readonly string s_DebugLevel = CW.Dev.DevFlags.UiDebug;
		static readonly bool s_Debug = s_DebugLevel != "";
		int m_Dumps;
		ulong m_NextDebug;

		/// CW_UIDEBUG=2: the node tree once (type, rect, visible, modulate alpha, texture / text)
		static void Dump(G.Node n, int depth)
		{
			foreach (var c in n.GetChildren())
			{
				if (c is not G.Control k) continue;
				string what = k switch { G.TextureRect t => System.IO.Path.GetFileName(t.Texture?.ResourcePath ?? t.Texture?.ResourceName ?? "(null)"), G.Label l => "'" + l.Text + "'", UiStyleBox sb => "style '" + sb.Text + "'", _ => "" };
				G.GD.Print($"[ui]   {new string(' ', depth * 2)}{k.GetType().Name} ({k.Position.X:F0},{k.Position.Y:F0} {k.Size.X:F0}x{k.Size.Y:F0}) vis={k.Visible} a={k.Modulate.A:F2} {what}");
				Dump(k, depth + 1);
			}
		}

		public override void _Ready()
		{
			MouseFilter = MouseFilterEnum.Ignore;
			m_Ui = new UiDraw(this);
			m_Type = typeof(Form).Assembly.GetType(FormType);
			if (m_Type == null) G.GD.PushError($"[ui] FormView: no type {FormType}");
		}

		bool Called(Form f)
		{
			var main = MainGUI.Instance;
			if (f == null || main == null) return false;
			return Pass switch
			{
				0 => UiRoot.HudVisible && f.isRendering,
				1 => main.isRendering && main.Visible && f.isRendering && f.Visible,
				2 => main.isRendering && f.isRendering && f.Visible,
				5 => main.isRendering,
				6 => main.isRendering && !main.Visible && CVars.IsStandaloneRealm && !Main.StandaloneLogined,
				_ => f.isRendering,
			};
		}

		readonly System.Collections.Generic.List<CW.Port.Object> m_Found = new();
		protected override void GuiFrame()
		{
			if (m_Type == null) return;
			if (Pass == 4)
			{
				// HOTSPOTS H11b: same instances and order as FindObjectsOfType, into a reused list (no array per frame)
				var all = m_Found; all.Clear();
				if (typeof(CW.Port.Component).IsAssignableFrom(m_Type) && !m_Type.IsInterface) CW.Port.UnityRuntime.FindComponentsOfType(m_Type, false, all);
				else all.AddRange(CW.Port.Object.FindObjectsOfType(m_Type));
				bool any = false;
				m_Ui.Begin();
				foreach (var o in all)
				{
					if (o is not CW.Port.MonoBehaviour mb || !mb.isActiveAndEnabled || o is not INativeDraw nd) continue;
					any = true;
					try { nd.Draw(m_Ui); }
					catch (Exception e) { if (!m_Logged) { m_Logged = true; CW.Port.Log.Exception(e); } }
				}
				m_Ui.End();
				Visible = any;
				if (s_Debug && G.Time.GetTicksMsec() >= m_NextDebug)
				{
					m_NextDebug = G.Time.GetTicksMsec() + 1000;
					G.GD.Print($"[ui] {FormType} (OnGUI): instances={all.Count} drawn={any} nodes={GetChildCount()} visibleInTree={IsVisibleInTree()}" + (all.Count > 0 && all[0] is CW.Port.MonoBehaviour m0 ? $" active={m0.gameObject.activeInHierarchy} enabled={m0.enabled}" : ""));
					if (any && s_DebugLevel == "2" + FormType)
					{
						G.GD.Print($"[ui]   view {Name} size={Size} clip={ClipContents} z={ZIndex} parent={GetParent()?.Name} parentSize={(GetParent() as G.Control)?.Size} mod={Modulate} idx={GetIndex()}");
					}
					if (any && s_DebugLevel == "2" + FormType)
						foreach (var ch in GetChildren())
							if (ch is G.Control cc) G.GD.Print($"[ui]   node {cc.GetType().Name} pos={cc.GlobalPosition} size={cc.Size} rot={cc.Rotation:F2} vis={cc.IsVisibleInTree()} mod={cc.Modulate} self={cc.SelfModulate} tex={(cc is G.TextureRect tr ? tr.Texture?.GetSize().ToString() ?? "null" : cc is G.Label lb ? "'" + lb.Text + "' " + lb.GetThemeColor(SN.Of("font_color")) : "-")} kids={cc.GetChildCount()}");
					if (any && s_DebugLevel.StartsWith("2") && s_DebugLevel.Length > 2 && s_DebugLevel[2..] == FormType && m_Dumps++ == 0) Dump(this, 0);
				}
				return;
			}
			if (m_Form == null) m_Form = CW.Port.Object.FindObjectOfType(m_Type) as Form;
			OrderKey = Pass == 3 ? 2 * 10000 - 1 : UiView.Key(Pass is 2 ? 2 : Pass is 5 ? 0 : 1, m_Form);
			bool show = Called(m_Form);
			if (s_Debug && G.Time.GetTicksMsec() >= m_NextDebug)
			{
				m_NextDebug = G.Time.GetTicksMsec() + 1000;
				G.GD.Print($"[ui] {FormType}: form={(m_Form != null)} rendering={m_Form?.isRendering} called={show} hud={UiRoot.HudVisible} nodes={GetChildCount()}");
				if (s_DebugLevel.StartsWith("2") && (s_DebugLevel.Length < 3 || s_DebugLevel[2..] == FormType) && show && GetChildCount() > 0 && m_Dumps++ == 1) Dump(this, 0);
			}
			Visible = show;
			if (!show) return;
			m_Ui.Begin();
			// the MasterGUI passes ran with UiState.skin = MainGUI.skin (MainGUI.MasterGUI sets it, then resets it to null)
			var skin = CW.UI.UiState.skin;
			if (Pass != 4 && MainGUI.Instance != null) CW.UI.UiState.skin = MainGUI.Instance.skin;
			try { if (Method == "Draw") ((INativeDraw)m_Form).Draw(m_Ui); else (m_Method ??= m_Type.GetMethod(Method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)).Invoke(m_Form, new object[] { m_Ui }); }
			catch (Exception e) { if (!m_Logged) { m_Logged = true; CW.Port.Log.Exception(e); } }
			finally { CW.UI.UiState.skin = skin; }
			m_Ui.End();
		}
	}
}
