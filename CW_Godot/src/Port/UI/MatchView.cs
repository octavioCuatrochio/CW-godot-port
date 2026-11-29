using CW.Port;
using CW.UI;
using G = Godot;

namespace CW.UI
{
	/// MatchGUI, ui/MatchGUI.tscn. Port of MatchGUI.GameGUI: the hit "blink" + crashed-screen overlay and the round-end
	/// team banner (800x600 group centred on screen).
	public partial class MatchView : UiView
	{
		G.TextureRect m_Blink, m_Crashed, m_Bear, m_Usec;
		G.Control m_Victory;
		G.Label m_Team, m_Result;
		MatchGUI m_Form;

		public override void _Ready()
		{
			m_Blink = GetNode<G.TextureRect>("Blink"); m_Crashed = GetNode<G.TextureRect>("Crashed");
			m_Victory = GetNode<G.Control>("Victory");
			m_Bear = m_Victory.GetNode<G.TextureRect>("Bear"); m_Usec = m_Victory.GetNode<G.TextureRect>("Usec");
			m_Team = m_Victory.GetNode<G.Label>("Team"); m_Result = m_Victory.GetNode<G.Label>("Result");
		}

		static G.Color White(float a) => new(1f, 1f, 1f, a);

		protected override void GuiFrame()
		{
			m_Form ??= UiRoot.Find<MatchGUI>();
			OrderKey = Key(1, m_Form);
			var f = m_Form;
			bool show = f != null && UiRoot.HudVisible && f.isRendering;
			Visible = show;
			if (!show) return;

			bool blink = f.BlinkTimer.Exist() && (bool)CameraListener.Camera;
			m_Blink.Visible = m_Crashed.Visible = blink;
			if (blink)
			{
				float t = f.BlinkTimer.Get();
				// PictureCentered at WorldToScreenPoint (Unity screen y, used as GUI y unchanged, as the game does)
				var pos = CameraListener.Camera.WorldToScreenPoint(f.BlinkPosition);
				var tex = m_Blink.Texture;
				float sc = f.blink_scale.Evaluate(t);
				var size = new G.Vector2(tex.GetWidth() * sc, tex.GetHeight() * sc);
				m_Blink.Position = new G.Vector2(pos.x - size.X / 2f, pos.y - size.Y / 2f);
				m_Blink.Size = size;
				m_Blink.Modulate = White(f.blink_alpha.Evaluate(t));
				m_Crashed.Modulate = White(f.crashedWindow_alpha.Evaluate(t));
			}

			var va = f.VictoryAlpha;
			m_Victory.Visible = va.Visible;
			if (!va.Visible) return;
			var main = MainGUI.Instance;
			int gw = main.Width, gh = main.Height;
			m_Victory.Position = new G.Vector2((int)Size.X / 2 - gw / 2, (int)Size.Y / 2 - gh / 2);
			var tint = White(va.visibility);
			m_Bear.Visible = f.BearWins; m_Usec.Visible = !f.BearWins;
			m_Bear.Modulate = m_Usec.Modulate = tint;
			Result(m_Team, f.BearWins ? Language.SpecBEARWins : Language.SpecUSECWins, "#FFFFFF", UiText.DNC57, 55, gw, gh, tint);
			m_Result.Visible = !Main.IsPlayerSpectactor;
			if (m_Result.Visible)
			{
				if (Peer.ClientGame.LocalPlayer.IsTeam(f.BearWins)) Result(m_Result, Language.SpecWin, "#6daf07_Micra", UiText.Micra, 75, gw, gh, tint);
				else Result(m_Result, Language.SpecLoose, "#ad0505_Micra", UiText.Micra, 75, gw, gh, tint);
			}
		}

		/// MatchGUI.TextMatchResult: TextField(((Width - w) / 2, Height / 2 + y, w, 50), str, 20, colour), w = CalcWidth(str, font, 20)
		static void Result(G.Label l, string str, string color, G.Font font, int y, int gw, int gh, G.Color tint)
		{
			float w = UiText.CalcWidth(str, font, 20);
			UiText.Field(l, str, 20, color, tint);
			UiText.Place(l, (gw - w) / 2f, gh / 2 + y, w, 50f, CW.UI.TextAnchor.UpperLeft, true);
		}
	}
}
