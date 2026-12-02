using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;

namespace CW.UI
{
	/// Kill feed (KillsGUI), ui/KillsGUI.tscn. Port of KillsGUI.GameGUI: same rows, curves, tints and labels.
	public partial class KillsView : UiView
	{
		[G.Export] public G.Texture2D Background;
		[G.Export] public G.Collections.Array<G.Texture2D> KillMethods;

		const int MaxRows = 5;   // KillsGUI.AddBeef keeps the last 5
		readonly List<Row> m_Rows = new();
		KillsGUI m_Form;

		sealed class Row
		{
			public G.Control Root; public G.TextureRect Background, Headshot, Weapon; public G.Label Killer, Victim;
		}

		public override void _Ready()
		{
			var template = GetNode<G.Control>("Row");
			for (int i = 0; i < MaxRows; i++)
			{
				var r = i == 0 ? template : (G.Control)template.Duplicate();
				if (i > 0) AddChild(r);
				m_Rows.Add(new Row
				{
					Root = r,
					Background = r.GetNode<G.TextureRect>("Background"), Headshot = r.GetNode<G.TextureRect>("Headshot"),
					Weapon = r.GetNode<G.TextureRect>("Weapon"), Killer = r.GetNode<G.Label>("Killer"), Victim = r.GetNode<G.Label>("Victim"),
				});
			}
		}

		static G.Color Grey(float v, float a) => new(v, v, v, a);

		protected override void GuiFrame()
		{
			m_Form ??= UiRoot.Find<KillsGUI>();
			OrderKey = Key(1, m_Form);
			var f = m_Form;
			bool show = f != null && Background != null && KillMethods != null && UiRoot.HudVisible && f.isRendering && !Main.UserInfo.settings.graphics.HideInterface;
			Visible = show;
			if (!show) return;

			var kills = f.Kills;
			float bw = Background.GetWidth(), bh = Background.GetHeight();
			float now = CW.Port.GameTime.realtimeSinceStartup;
			for (int i = 0; i < m_Rows.Count; i++)
			{
				var row = m_Rows[i];
				row.Root.Visible = i < kills.Count;
				if (i >= kills.Count) continue;
				var k = kills[i];
				float t = now - k.LifeTime;
				int textureIndex = (int)k.method;
				float colorAlpha = f.showKillCurve.Evaluate(t), wr = f.whiteToRedCurve.Evaluate(t);

				row.Root.Position = new G.Vector2(Size.X - bw * 2 - 2, 5 + (kills.Count - i - 1) * (bh + 2) - bh);
				var c = Grey(0.9f, colorAlpha);
				row.Background.Modulate = c;
				row.Headshot.Visible = k.headShot;
				row.Headshot.Modulate = c;
				if (textureIndex < 101 && Main.UserInfo.weaponsStates[textureIndex].CurrentWeapon.isPremium)
					c = Colors.alpha(Colors.RadarWhite * wr * 0.9f + Colors.RadarYellow * (1f - wr) * 0.9f, colorAlpha).ToGodot();
				var tex = k.self ? KillMethods[123] : textureIndex < KillMethods.Count ? KillMethods[textureIndex] : null;
				row.Weapon.Visible = tex != null;
				if (tex != null)
				{
					row.Weapon.Texture = tex;
					row.Weapon.Position = k.self ? new G.Vector2(400f, 14f) : new G.Vector2(369f, 14f);
					row.Weapon.Size = tex.GetSize();
					row.Weapon.Modulate = c;
				}

				var tc = Grey(0.83f, f.showKillCurve.Evaluate(t));
				string killerColor, victimColor;
				if (Main.IsTeamGame)
				{
					killerColor = k.isBearKiller ^ !Peer.ClientGame.LocalPlayer.IsBear ? "#8fcce4" : "#e9e9e9";
					victimColor = k.isBearBeef ^ !Peer.ClientGame.LocalPlayer.IsBear ? "#8fcce4" : "#e9e9e9";
				}
				else { killerColor = k.killerColor; victimColor = k.beefColor; }
				UiText.Set(row.Killer, k.killer, 14, killerColor, tc);
				UiText.Place(row.Killer, 155f, 13f, 200f, 25f, CW.UI.TextAnchor.UpperRight, true);
				UiText.Set(row.Victim, k.beef, 14, victimColor, tc);
				UiText.Place(row.Victim, 418f, 13f, 200f, 25f, CW.UI.TextAnchor.UpperLeft, true);
			}
		}
	}
}
