using G = Godot;
using UColor = UnityEngine.Color;

namespace CW.UI
{
	/// In-match HUD (BattleScreenGUI), ui/BattleScreenGUI.tscn. Port of BattleScreenGUI.GameGUI (shim-checkpoint), once per
	/// frame like its Repaint pass, including its side effects (dirt pruning, Hp(), Fire(), fireGNAME.OnChange(),
	/// ShowAmmoOnReload()). `gc` follows GUI.color through the pass exactly (the dirt alpha chains from the previous colour).
	/// gui.color's setter sets GUI.color = value (MainGUI.accumColor is white outside groups); its getter returns white.
	public partial class BattleScreenView : UiView
	{
		[G.Export] public G.Texture2D ModeDamaged, ModeNoAmmo, ModeDouble, ModeBurst, ModeSingle, ModeSingleShotgun, ModeAuto;

		readonly G.TextureRect[] m_Blood = new G.TextureRect[10], m_Dirt = new G.TextureRect[5];
		G.TextureRect m_Mark, m_MarkAdd, m_Hp, m_Armor, m_KsBack, m_FireMode, m_Grenade, m_HcNoAmmo;
		G.Label m_HpLabel, m_ArmorLabel, m_KsLabel, m_KsCount, m_Support, m_Clips, m_Slash, m_Bag, m_Name, m_GrenadeCount;
		G.Control m_Stab;
		readonly G.TextureRect[] m_StabCross = new G.TextureRect[4], m_Cross = new G.TextureRect[4];
		BattleScreenGUI m_Form;

		T N<T>(string path) where T : G.Node => GetNode<T>(path);

		public override void _Ready()
		{
			for (int i = 0; i < m_Blood.Length; i++) m_Blood[i] = N<G.TextureRect>("Blood" + i);
			for (int i = 0; i < m_Dirt.Length; i++) m_Dirt[i] = N<G.TextureRect>("Dirt" + i);
			m_Mark = N<G.TextureRect>("Mark"); m_MarkAdd = N<G.TextureRect>("MarkAdditive");
			m_Hp = N<G.TextureRect>("Hp"); m_Armor = N<G.TextureRect>("Armor"); m_KsBack = N<G.TextureRect>("KsBack");
			m_FireMode = N<G.TextureRect>("FireMode"); m_Grenade = N<G.TextureRect>("Grenade"); m_HcNoAmmo = N<G.TextureRect>("HardcoreNoAmmo");
			m_HpLabel = N<G.Label>("HpLabel"); m_ArmorLabel = N<G.Label>("ArmorLabel"); m_KsLabel = N<G.Label>("KsLabel"); m_KsCount = N<G.Label>("KsCount");
			m_Support = N<G.Label>("Support"); m_Clips = N<G.Label>("Clips"); m_Slash = N<G.Label>("Slash"); m_Bag = N<G.Label>("Bag");
			m_Name = N<G.Label>("WeaponName"); m_GrenadeCount = N<G.Label>("GrenadeCount");
			m_Stab = N<G.Control>("Stab");
			string[] sides = { "Left", "Right", "Up", "Down" };
			for (int i = 0; i < 4; i++) { m_StabCross[i] = N<G.TextureRect>("Stab/Stab" + sides[i]); m_Cross[i] = N<G.TextureRect>("Cross" + sides[i]); }
		}

		void HideAll()
		{
			foreach (var c in GetChildren()) if (c is G.CanvasItem ci) ci.Visible = false;
			foreach (var c in m_Stab.GetChildren()) if (c is G.CanvasItem ci) ci.Visible = true;
		}

		/// Unity GUI vertex colours are Color32: each channel clamped to 0..1 (a faded-out Alpha goes below 0)
		static G.Color C(UColor c) => new(Godot.Mathf.Clamp(c.r, 0f, 1f), Godot.Mathf.Clamp(c.g, 0f, 1f), Godot.Mathf.Clamp(c.b, 0f, 1f), Godot.Mathf.Clamp(c.a, 0f, 1f));
		static void Show(G.TextureRect t, float x, float y, float w, float h, UColor c)
		{
			t.Visible = true; t.Position = new G.Vector2(x, y); t.Size = new G.Vector2(w, h); t.Modulate = C(c);
		}
		/// gui.PictureCentereNoScale(pos, tex, Vector2.one) without additive: DrawTexture(pos - size/2, size)
		static void Centered(G.TextureRect t, float px, float py, UColor c)
		{
			var s = t.Texture.GetSize();
			Show(t, px - s.X / 2f, py - s.Y / 2f, s.X, s.Y, c);
		}
		/// gui.Picture(pos, tex): DrawTexture at the texture's size
		static void Picture(G.TextureRect t, G.Texture2D tex, float x, float y, UColor c)
		{
			t.Texture = tex;
			Show(t, x, y, tex.GetWidth(), tex.GetHeight(), c);
		}
		static void TextLabel(G.Label l, float x, float y, float w, float h, string text, int size, string color, UnityEngine.TextAnchor a, UColor tint)
		{
			l.Visible = true;
			UiText.Set(l, text, size, color, C(tint));
			UiText.Place(l, x, y, w, h, a, true);
		}
		/// GUI.Label(rect, text, CWGUI.healthStyle): style text colour white x GUI.color
		static void HealthLabel(G.Label l, float x, float y, string text, UColor tint)
		{
			l.Visible = true;
			if (l.Text != text) l.Text = text;
			l.AddThemeColorOverride("font_color", C(tint));
			UiText.Place(l, x, y, 150f, 300f, UnityEngine.TextAnchor.UpperLeft, false, 0f, 0f, 0f, 0f);
		}

		protected override void GuiFrame()
		{
			m_Form ??= UiRoot.Find<BattleScreenGUI>();
			OrderKey = Key(1, m_Form);
			var f = m_Form;
			bool show = f != null && UiRoot.HudVisible && f.isRendering;
			Visible = show;
			if (!show) return;
			HideAll();

			int W = (int)Size.X, H = (int)Size.Y;
			float num = f.visibility;
			if (num > 1f) num = 1f;
			UColor gc = Colors.alpha(UColor.white, num);

			// blood shards (BloodShard.OnGUI): RotateGUI(angle, pivot) + DrawTexture(pos, size * scale)
			var shards = f.BloodShards;
			for (int i = 0; i < shards.Count && i < m_Blood.Length; i++)
			{
				var b = shards[i];
				if (!(b.Alpha > 0.01f)) continue;
				gc = new UColor(1f, 1f, 1f, b.Alpha);
				var t = m_Blood[i]; var ts = t.Texture.GetSize();
				Show(t, b.X, b.Y, ts.X * b.Scale, ts.Y * b.Scale, gc);
				t.PivotOffset = new G.Vector2(b.HalfWidth * b.Scale, b.HalfHeight * b.Scale);
				t.RotationDegrees = b.Angle;
			}
			// screen dirt: drawn while visible, removed (index not stepped back, as the game) when done
			var dirt = f.DirtArray;
			int shown = 0;
			for (int j = 0; j < dirt.Count; j++)
			{
				if (dirt[j].Visibility > 0f)
				{
					gc = Colors.alpha(gc, dirt[j].Visibility);
					if (shown < m_Dirt.Length)
					{
						var t = m_Dirt[shown++]; var r = dirt[j].Rect;
						Show(t, r.x, r.y, r.width, r.height, gc);
						t.PivotOffset = new G.Vector2(dirt[j].Center.x - r.x, dirt[j].Center.y - r.y);
						t.RotationDegrees = dirt[j].angle;
					}
				}
				else dirt.RemoveAt(j);
			}
			if (!Main.IsAlive) return;

			var player = Peer.ClientGame.LocalPlayer;
			BaseWeapon currentWeapon = player.Ammo.CurrentWeapon;
			if (player.Ammo.IsAim && !currentWeapon.Optic && (bool)currentWeapon.markTexture && currentWeapon.showMarks)
			{
				gc = new UColor(1f, 1f, 1f, UnityEngine.Mathf.Clamp01((1f - f.accuracy - 0.5f) * 2f));
				var tex = (currentWeapon.markTexture as UnityEngine.Texture2D)?.GodotTexture ?? (currentWeapon.markTexture as UnityEngine.RenderTexture)?.GodotTexture;
				if (tex != null)
				{
					// PictureCentereNoScale(additive: CVars.i_useAdditiveShader): Graphics.DrawTexture(..., MainGUI.color / 2,
					// Additive-GUITexture) = texture * colour * 2, Blend SrcAlpha One; MainGUI.color is white here
					bool additive = CVars.i_useAdditiveShader;
					var t = additive ? m_MarkAdd : m_Mark;
					t.Texture = tex;
					Centered(t, W / 2 - 1, H / 2 - 1, additive ? UColor.white : gc);
				}
			}
			if (Main.UserInfo.settings.graphics.HideInterface) return;

			int grenadeCount = player.Ammo.state.grenadeCount;
			float health = player.Health, armor = player.Armor;
			if (player.IsRegen) f.Hp();
			float num2 = f.HpHit.Value;
			float num3 = ((Main.UserInfo.settings.graphics.AllwaysShowHP || num2 > 0f || health < 25f) && !Peer.HardcoreMode) || (health < 15f && Peer.HardcoreMode) ? 1 : 0;
			if (!f.IsHit) num2 = -1f;
			if (health < 25f) num2 = 1f;
			gc = new UColor(!(num2 < 0f) ? 0.72f + (1f - num2) : 1f, !(num2 > 0f) ? 1f : 1f - num2, !(num2 > 0f) ? 1f : 1f - num2, num3);
			var hpSize = m_Hp.Texture.GetSize();
			Show(m_Hp, 10f, H - 67 + 12, hpSize.X, hpSize.Y, gc);
			HealthLabel(m_HpLabel, 23 + (int)hpSize.X - 5, H - 64 + 11, health.ToString("F0"), gc);
			if (!Peer.HardcoreMode)
			{
				gc = new UColor(1f, 1f, 1f, num3);
				var aSize = m_Armor.Texture.GetSize();
				Show(m_Armor, 174f, H - 67 + 12, aSize.X, aSize.Y, gc);
				HealthLabel(m_ArmorLabel, 23 + (int)hpSize.X + 154, H - 64 + 11, armor.ToString("F0"), gc);
				gc = new UColor(1f, 1f, 1f, 0.5f * Main.UserInfo.settings.radarAlpha);
				Show(m_KsBack, 13f, 240f, 190f, 20f, gc);
				TextLabel(m_KsLabel, 15f, 240f, 190f, 20f, Language.KillStreak + ": ", 16, "#FFFFFF", UnityEngine.TextAnchor.MiddleLeft, gc);
				TextLabel(m_KsCount, 13f, 240f, 185f, 22f, BannerGUI.killCounter.ToString(), 18, "#62AEEA", UnityEngine.TextAnchor.MiddleRight, gc);
				gc = UColor.white;   // gui.color = tmpColor (gui.color's getter = white)
			}
			var camera = CameraListener.Camera;
			if (!currentWeapon)
			{
				gc = Colors.alpha(UColor.white, 1f);
				string support = player.Ammo.lastSupport == ArmstreakEnum.mortar ? Language.SettingsCallMortarStrike
					: player.Ammo.lastSupport == ArmstreakEnum.sonar ? Language.SettingsCallSonar : null;
				if (support != null) TextLabel(m_Support, W - 210, H - 50, 200f, 30f, support, 14, "#FFFFFF_Micra", UnityEngine.TextAnchor.MiddleRight, gc);
			}
			if (!currentWeapon || !camera) return;

			var fire = f.FireTimer;
			if (Peer.HardcoreMode) f.ShowAmmoOnReload();
			if ((!Peer.HardcoreMode && fire.Exist()) || BattleScreenGUI.showAmmo)
			{
				if (currentWeapon.state.clips < 6)
				{
					f.Fire();
					if (fire.OnChange()) gc = new UColor(0.72f, 0f, 0f, fire.Get());
				}
				else gc = new UColor(1f, 1f, 1f, fire.Get());
				TextLabel(m_Clips, W - 194, H - 110, 110f, 100f, currentWeapon.state.clips.ToString(), 30, "#FFFFFF_Micra", UnityEngine.TextAnchor.LowerRight, gc);
				TextLabel(m_Slash, W - 167, H - 112, 110f, 100f, "/", 30, "#FFFFFF_Micra", UnityEngine.TextAnchor.LowerRight, gc);
				gc = new UColor(1f, 1f, 1f, fire.Get());
				TextLabel(m_Bag, W - 108 + 49, H - 36, 100f, 100f, currentWeapon.state.bagSize.ToString(), 14, "#FFFFFF_Micra", UnityEngine.TextAnchor.UpperLeft, gc);
				TextLabel(m_Name, W - 550 + 22, H - 37, 350f, 100f, currentWeapon.guiInterfaceName, 14, "#FFFFFF_Micra", UnityEngine.TextAnchor.UpperRight, gc);
				gc = new UColor(1f, 1f, 1f, fire.Get());
				G.Texture2D mode = null;
				if (currentWeapon.BagSize == 0 && currentWeapon.state.clips == 0) mode = ModeNoAmmo;
				else if (currentWeapon.Damaged) mode = ModeDamaged;
				else if (currentWeapon.duplet || (currentWeapon.state.singleShot && currentWeapon.type == Weapons.an94)) mode = ModeDouble;
				else if (currentWeapon.weaponNature != WeaponNature.shotgun && currentWeapon.state.singleShot && !currentWeapon.duplet) mode = ModeSingle;
				else if (currentWeapon.weaponNature == WeaponNature.shotgun && currentWeapon.state.singleShot && !currentWeapon.duplet) mode = ModeSingleShotgun;
				else if (currentWeapon.auto) mode = ModeAuto;
				else if (currentWeapon.burst) mode = ModeBurst;
				if (mode != null) Picture(m_FireMode, mode, W - 158, H - 63, gc);
				if (grenadeCount > 0)
				{
					Picture(m_Grenade, (G.Texture2D)m_Grenade.Texture, W - 84 + 6, H - 108 - 31, gc);
					if (grenadeCount > 1)
						TextLabel(m_GrenadeCount, W - 500 + 22 + 163, H - 44 - 55, 300f, 100f, "x" + grenadeCount, 12, "#FFFFFF_Micra", UnityEngine.TextAnchor.UpperRight, gc);
				}
			}
			if (Peer.HardcoreMode)
			{
				gc = new UColor(1f, 1f, 1f, fire.Get());
				if (currentWeapon.BagSize == 0 && currentWeapon.state.clips == 0) Picture(m_HcNoAmmo, (G.Texture2D)m_HcNoAmmo.Texture, W - 125, H - 50, gc);
			}
			if (Peer.HardcoreMode) return;

			float dl = f.DeltaLen; var d = f.delta; float aspect = camera.aspect;
			if (f.stab_alpha.Visible)
			{
				gc = Colors.alpha(UColor.red, f.stab_alpha.visibility);
				m_Stab.Visible = true;
				m_Stab.PivotOffset = new G.Vector2(W / 2, H / 2);   // RotateGUI(45, (Screen.width / 2, Screen.height / 2))
				Crosses(m_StabCross, 4f, W, H, dl, d, aspect, gc);
			}
			gc = new UColor(1f, 1f, 1f, f.accuracy);
			Crosses(m_Cross, 8f, W, H, dl, d, aspect, gc);
		}

		/// the four PictureCentereNoScale crosshair arms at gap k / deltaLen + spread
		static void Crosses(G.TextureRect[] t, float k, int W, int H, float dl, UnityEngine.Vector2 d, float aspect, UColor c)
		{
			int gap = (int)(k / dl), sx = (int)(W * d.x), sy = (int)(H * d.x * aspect);
			Centered(t[0], W / 2 - gap - sx - 1, H / 2 - 1, c);
			Centered(t[1], W / 2 + gap + sx - 1, H / 2 - 1, c);
			Centered(t[2], W / 2 - 1, H / 2 - gap - sy - 1, c);
			Centered(t[3], W / 2 - 1, H / 2 + gap + sy - 1, c);
		}
	}
}
