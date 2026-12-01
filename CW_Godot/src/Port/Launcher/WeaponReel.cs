using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// The launcher's full-screen background: a slow cinematic reel over the game's weapon models (its own 3D world in a
	/// SubViewport). Each weapon gets one shot, alternating a close glide along the gun and a three-quarter orbit, with a
	/// fade through black between shots (FadeRect, a ColorRect the launcher draws over this).
	/// The gun is held by the first-person arms (<weapon>-hands: a skinned rig; the gun sits on its Arms_Weapons_Bone like
	/// ClientAmmunitions parents it in game) in their idle pose. Now and then a shot plays the reload (the arms' clip and
	/// the gun's together) or fires a burst or two (per round: an arms fire clip, the gun's bolt cycling, the game's muzzle
	/// flash sprite, a light pop). Clips are the original Unity ones (data/unity/clips/<guid>.json, listed by each
	/// prefab's Animation component).
	public partial class WeaponReel : G.SubViewportContainer
	{
		/// AK-12 only for now (the hands are being tried out); the rest load the same way: "acr_cs", "awm_cs", "auga3_cs",
		/// "an94", "vss_cs", "hk416c_cs", "kriss_cs"
		static readonly string[] Weapons = { "ak12_cs" };
		/// off: the first-person arms only look right from the player's own camera; from the reel's side and orbit angles
		/// the rig shows its first-person tricks (oversized upper arms, cut-off shoulders, the gun tilted in the hand)
		const bool ShowHands = false;
		const double Shot = 7.0, FadeTime = 0.9;
		const double RoundTime = 0.11;   // ~550 rounds/min: a burst you can follow

		/// black overlay the reel fades between shots (owned by the launcher, drawn above this container)
		internal G.ColorRect FadeRect;

		readonly List<string> m_Names = new();
		readonly G.RandomNumberGenerator m_Rng = new();
		G.SubViewport m_Viewport;
		G.Node3D m_Pivot, m_Holder;
		G.Camera3D m_Camera;
		G.DirectionalLight3D m_Key;
		int m_Index = -1;
		double m_T;

		// the arms' skeleton (null without hands) and its bone attachments (Arms_Weapons_Bone hangs on the right hand)
		G.Skeleton3D m_Skel;
		readonly List<G.BoneAttachment3D> m_Attachments = new();
		readonly List<G.Node3D> m_Spare = new();   // the reload's spare magazine (node + mesh), hidden outside a reload

		// clips: the gun's (reload, fire) and the arms' (idle, reload, fire1..4)
		Clip m_Reload, m_Fire, m_ArmsIdle, m_ArmsReload;
		readonly List<Clip> m_ArmsFire = new();
		G.Node3D m_MuzzleNode;
		float m_MuzzleSign = 1f;

		// what this shot does
		enum Act { None, Reload, Burst }
		Act m_Act;
		double m_ActAt;
		int m_Bursts, m_RoundsLeft, m_RoundsFired;
		double m_NextRound;
		float m_Recoil;

		/// a clip playing on the gun or the arms; at its end `Done` runs (back to the rest / idle pose)
		sealed class Playback { public Clip Clip; public double T; public float Speed; public Action Done; }
		Playback m_GunPlay, m_ArmsPlay;

		// muzzle flash: a billboard of the game's flash sprite (4 frames) + a light pop
		G.MeshInstance3D m_Flash;
		G.StandardMaterial3D m_FlashMat;
		G.OmniLight3D m_FlashLight;
		double m_FlashT = 1;
		double? m_FlashHold;

		// cinematic layer: depth of field, a glint light sweeping along the metal, muzzle smoke, brass, slow-mo
		G.CameraAttributesPractical m_Attr;
		G.SpotLight3D m_Sweep;
		G.CpuParticles3D[] m_Puffs;
		G.CpuParticles3D m_Wisp;
		int m_PuffNext;
		G.Node3D m_ShellPort;
		G.CylinderMesh m_ShellMesh;
		readonly List<(G.MeshInstance3D node, G.Vector3 vel, G.Vector3 spinAxis, float spin, float life)> m_Shells = new();
		double m_Clock;              // real time, for the handheld drift
		float m_TimeScale = 1f;      // the reel's own clock rate (slow motion on a burst's first round)
		double m_SlowT;              // real seconds of slow motion left
		int m_BurstRound;            // rounds fired in the current burst
		bool m_AlwaysSlow;           // this shot's bursts always go into slow motion (the first two shots)
		int m_FixedRounds;           // rounds per burst this shot (0: 3..7 at random)
		G.Environment m_Env;

		/// a shot starts: the weapon's display name and kind (the launcher's lower-third caption)
		internal event Action<string, string> ShotStarted;

		static readonly Dictionary<string, (string name, string kind)> s_Titles = new()
		{
			["ak12_cs"] = ("AK-12", "ASSAULT RIFLE"),
			["acr_cs"] = ("REMINGTON ACR", "ASSAULT RIFLE"),
			["awm_cs"] = ("AWM", "SNIPER RIFLE"),
			["auga3_cs"] = ("STEYR AUG A3", "ASSAULT RIFLE"),
			["an94"] = ("AN-94", "ASSAULT RIFLE"),
			["vss_cs"] = ("VSS VINTOREZ", "MARKSMAN RIFLE"),
			["hk416c_cs"] = ("HK416C", "CARBINE"),
			["kriss_cs"] = ("KRISS VECTOR", "SUBMACHINE GUN"),
		};

		/// three camera moves in turn: 0 a close glide along the gun, 1 a three-quarter orbit, 2 a low macro push-in on the
		/// receiver
		int ShotKind => ((m_Shot % 3) + 3) % 3;

		public override void _Ready()
		{
			Stretch = true;
			MouseFilter = MouseFilterEnum.Ignore;
			SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);   // in the tree already: anchors alone would keep the 0x0 size
			foreach (var w in Weapons)
				if (G.ResourceLoader.Exists(GlbPath(w))) m_Names.Add(w);
			m_Viewport = new G.SubViewport { OwnWorld3D = true, Msaa3D = G.Viewport.Msaa.Msaa4X };
			AddChild(m_Viewport);

			var env = new G.Environment
			{
				BackgroundMode = G.Environment.BGMode.Color,
				BackgroundColor = new G.Color(0.018f, 0.02f, 0.024f),
				AmbientLightSource = G.Environment.AmbientSource.Color,
				AmbientLightColor = new G.Color(0.42f, 0.46f, 0.52f),
				AmbientLightEnergy = 0.75f,
				// film look: filmic tonemap (ACES crushed the dark gunmetal to black), a touch more contrast, a little less
				// saturation, bloom on the hot parts (flash, glints), contact shadows
				TonemapMode = G.Environment.ToneMapper.Filmic,
				TonemapExposure = 1.15f,
				GlowEnabled = true,
				GlowIntensity = 0.8f,
				GlowBloom = 0.1f,
				GlowHdrThreshold = 0.9f,
				SsaoEnabled = true,
				AdjustmentEnabled = true,
				AdjustmentContrast = 1.04f,
				AdjustmentSaturation = 0.94f,
			};
			m_Viewport.AddChild(new G.WorldEnvironment { Environment = env });
			m_Env = env;

			// warm key from above-front (sweeps during a shot), cool rim from behind, a soft fill from below
			m_Key = new G.DirectionalLight3D { LightColor = new G.Color(1f, 0.86f, 0.66f), LightEnergy = 3.2f, ShadowEnabled = true };
			m_Viewport.AddChild(m_Key);
			var rim = new G.DirectionalLight3D { LightColor = new G.Color(0.55f, 0.7f, 1f), LightEnergy = 1.6f };
			rim.RotationDegrees = new G.Vector3(-20, 160, 0);
			m_Viewport.AddChild(rim);
			m_Viewport.AddChild(new G.OmniLight3D { LightColor = new G.Color(0.95f, 0.55f, 0.25f), LightEnergy = 0.6f, OmniRange = 3f, Position = new G.Vector3(0.2f, -0.6f, 0.6f) });

			m_Pivot = new G.Node3D();
			m_Viewport.AddChild(m_Pivot);
			m_Camera = new G.Camera3D { Fov = 30f, Near = 0.01f, Far = 50f, Current = true };
			m_Viewport.AddChild(m_Camera);

			const string flashTex = Launcher.AssetsDir + "textures/pistol_muzzleflash.png";
			m_FlashMat = new G.StandardMaterial3D
			{
				ShadingMode = G.BaseMaterial3D.ShadingModeEnum.Unshaded,
				Transparency = G.BaseMaterial3D.TransparencyEnum.Alpha,
				BillboardMode = G.BaseMaterial3D.BillboardModeEnum.Enabled,
				BillboardKeepScale = true,
				CullMode = G.BaseMaterial3D.CullModeEnum.Disabled,   // mirrored (negative X scale) for a muzzle on the left
				AlbedoColor = new G.Color(1.6f, 1.35f, 1.05f),
				Uv1Scale = new G.Vector3(0.5f, 0.5f, 1f),
				AlbedoTexture = G.ResourceLoader.Exists(flashTex) ? G.GD.Load<G.Texture2D>(flashTex) : null,
			};
			m_Flash = new G.MeshInstance3D { Mesh = new G.QuadMesh { Size = G.Vector2.One }, MaterialOverride = m_FlashMat, Visible = false, CastShadow = G.GeometryInstance3D.ShadowCastingSetting.Off };
			m_Pivot.AddChild(m_Flash);
			m_FlashLight = new G.OmniLight3D { LightColor = new G.Color(1f, 0.72f, 0.35f), LightEnergy = 0f, OmniRange = 0.9f };
			m_Pivot.AddChild(m_FlashLight);
			BuildCinematics();
			Next();
		}

		/// a soft round dot (smoke puffs)
		static G.GradientTexture2D SoftDot()
		{
			var g = new G.Gradient();
			g.SetColor(0, new G.Color(1, 1, 1, 1));
			g.SetColor(1, new G.Color(1, 1, 1, 0));
			return new G.GradientTexture2D { Gradient = g, Fill = G.GradientTexture2D.FillEnum.Radial, FillFrom = new G.Vector2(0.5f, 0.5f), FillTo = new G.Vector2(1f, 0.5f), Width = 64, Height = 64 };
		}

		static G.Gradient Ramp(params (float at, G.Color c)[] stops)
		{
			var g = new G.Gradient();
			g.SetColor(0, stops[0].c); g.SetOffset(0, stops[0].at);
			g.SetColor(1, stops[^1].c); g.SetOffset(1, stops[^1].at);
			for (int i = 1; i < stops.Length - 1; i++) g.AddPoint(stops[i].at, stops[i].c);
			return g;
		}

		void BuildCinematics()
		{
			// depth of field, re-focused on the gun every frame (_Process)
			m_Attr = new G.CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurNearEnabled = true, DofBlurAmount = 0.09f };
			m_Camera.Attributes = m_Attr;

			// a narrow light travelling along the gun during a shot: a glint running over the metal
			m_Sweep = new G.SpotLight3D { LightColor = new G.Color(1f, 0.93f, 0.8f), LightEnergy = 7f, SpotRange = 3f, SpotAngle = 10f, SpotAngleAttenuation = 2f };
			m_Viewport.AddChild(m_Sweep);

			// muzzle smoke, lit by the scene (the key light, the flash): per round a dense puff blasting out of the barrel,
			// slowing at once, swelling and thinning (game texture smoke_0); after a burst a thin wisp trailing out for a
			// few seconds, rising, turning and spreading (smoke.png). Puffs take turns over a few emitters so rapid fire
			// doesn't cut one short.
			var grow = new G.Curve();
			grow.AddPoint(new G.Vector2(0f, 0.3f));
			grow.AddPoint(new G.Vector2(0.35f, 0.8f));
			grow.AddPoint(new G.Vector2(1f, 1f));
			m_Puffs = new G.CpuParticles3D[4];
			for (int i = 0; i < m_Puffs.Length; i++)
			{
				m_Puffs[i] = new G.CpuParticles3D
				{
					Emitting = false, OneShot = true, Amount = 10, Lifetime = 1.4, Explosiveness = 0.95f, Randomness = 0.3f,
					Mesh = new G.QuadMesh { Size = new G.Vector2(0.15f, 0.15f), Material = SmokeMaterial(Launcher.AssetsDir + "textures/smoke_0.png") },
					EmissionShape = G.CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.01f,
					Spread = 16f, InitialVelocityMin = 0.3f, InitialVelocityMax = 0.65f, DampingMin = 1.3f, DampingMax = 2.2f,
					Gravity = new G.Vector3(0f, 0.05f, 0f), AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -30f, AngularVelocityMax = 30f,
					ScaleAmountMin = 0.5f, ScaleAmountMax = 1.1f, ScaleAmountCurve = grow,
					ColorRamp = Ramp((0f, new G.Color(0.85f, 0.82f, 0.78f, 0f)), (0.05f, new G.Color(0.85f, 0.82f, 0.78f, 0.38f)), (0.45f, new G.Color(0.75f, 0.74f, 0.73f, 0.16f)), (1f, new G.Color(0.65f, 0.65f, 0.67f, 0f))),
				};
				m_Viewport.AddChild(m_Puffs[i]);
			}
			var wispGrow = new G.Curve();
			wispGrow.AddPoint(new G.Vector2(0f, 0.35f));
			wispGrow.AddPoint(new G.Vector2(1f, 1f));
			m_Wisp = new G.CpuParticles3D
			{
				Emitting = false, OneShot = true, Amount = 18, Lifetime = 3.6, Explosiveness = 0f, Randomness = 0.4f,
				Mesh = new G.QuadMesh { Size = new G.Vector2(0.17f, 0.17f), Material = SmokeMaterial(Launcher.AssetsDir + "textures/smoke.png") },
				EmissionShape = G.CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.008f,
				Spread = 14f, InitialVelocityMin = 0.04f, InitialVelocityMax = 0.1f, DampingMin = 0.15f, DampingMax = 0.3f,
				Gravity = new G.Vector3(0f, 0.035f, 0f), AngleMin = -180f, AngleMax = 180f, AngularVelocityMin = -14f, AngularVelocityMax = 14f,
				ScaleAmountMin = 0.6f, ScaleAmountMax = 1.2f, ScaleAmountCurve = wispGrow,
				ColorRamp = Ramp((0f, new G.Color(0.82f, 0.8f, 0.78f, 0f)), (0.1f, new G.Color(0.82f, 0.8f, 0.78f, 0.24f)), (0.6f, new G.Color(0.75f, 0.75f, 0.76f, 0.1f)), (1f, new G.Color(0.7f, 0.7f, 0.72f, 0f))),
			};
			m_Viewport.AddChild(m_Wisp);

			// spent brass
			m_ShellMesh = new G.CylinderMesh
			{
				TopRadius = 0.0065f, BottomRadius = 0.0075f, Height = 0.05f, RadialSegments = 10, Rings = 1,
				Material = new G.StandardMaterial3D { AlbedoColor = new G.Color(0.86f, 0.63f, 0.27f), Metallic = 1f, Roughness = 0.28f },
			};
		}

		static string GlbPath(string w) => $"{Launcher.AssetsDir}models/{w}_weapons.glb";
		/// the visible arms: a <weapon>-hands bundle only carries the arm skeleton's clips (its mesh is a 3-vertex stub); the
		/// game draws the faction arms (models/add/hands_bear|hands_usec: the same Arms_* bones) and drives them with those
		const string ArmsPath = Launcher.AssetsDir + "models/hands_bear.glb";   // not shipped while ShowHands is off

		/// the next weapon (in the arms' idle pose), the gun centred at the origin, its long axis along X, 1 unit long;
		/// then what this shot will do
		void Next()
		{
			m_T = 0;
			m_Shot++;
			ClearShells();
			m_SlowT = 0;
			m_GunPlay = m_ArmsPlay = null;
			m_Act = Act.None;
			if (m_Names.Count == 0) return;
			m_Holder?.QueueFree();
			m_Holder = null;
			m_Index = (m_Index + 1) % m_Names.Count;
			string name = m_Names[m_Index];
			if (G.GD.Load<G.PackedScene>(GlbPath(name))?.Instantiate() is not G.Node3D gun) return;
			var holder = new G.Node3D();
			m_Pivot.AddChild(holder);
			m_Holder = holder;
			m_Pivot.Rotation = G.Vector3.Zero;
			m_Pivot.Position = G.Vector3.Zero;

			// the arms, the gun on their Arms_Weapons_Bone (as ClientAmmunitions parents it: the gun keeps its own local
			// transform). Only when this weapon has arm clips (<weapon>-hands prefab): without them the arms can't hold it.
			m_Skel = null; m_Attachments.Clear();
			G.Node3D arms = null;
			string handsPrefab = $"{Launcher.AssetsDir}data/{name}-hands.prefab.json";
			if (ShowHands && G.FileAccess.FileExists(handsPrefab) && G.ResourceLoader.Exists(ArmsPath) && G.GD.Load<G.PackedScene>(ArmsPath)?.Instantiate() is G.Node3D a)
			{
				holder.AddChild(a);
				var skel = a.FindChildren("*", "Skeleton3D", true, false).OfType<G.Skeleton3D>().FirstOrDefault();
				if (skel != null && a.FindChild("Arms_Weapons_Bone", true, false) is G.Node3D weaponBone)
				{
					arms = a; m_Skel = skel;
					weaponBone.AddChild(gun);
					m_Attachments.AddRange(a.FindChildren("*", "BoneAttachment3D", true, false).OfType<G.BoneAttachment3D>());
					if (a.FindChild("knife", true, false) is G.Node3D knife) knife.Visible = false;   // the rig's knife mesh
					// a skinned mesh keeps its bind-pose AABB: widen it so animated arms aren't culled
					foreach (var mi in a.FindChildren("*", "MeshInstance3D", true, false).OfType<G.MeshInstance3D>()) mi.ExtraCullMargin = 2f;
				}
				else
				{
					if (CWBoot.DebugMode) CW.Port.Log.Info($"[reel] arms: skeleton={skel?.Name} weapon bone={a.FindChild("Arms_Weapons_Bone", true, false)?.GetClass()}");
					holder.RemoveChild(a); a.Free();
				}
			}
			if (m_Skel == null) holder.AddChild(gun);

			// the first-person rig parks a spare magazine (reload animation) far from the gun: shown only while reloading
			m_Spare.Clear();
			foreach (var n in gun.FindChildren("*Magazine2", "", true, false))
				if (n is G.Node3D n3) { n3.Visible = false; m_Spare.Add(n3); }

			LoadClips(name, gun, arms);
			m_ArmsIdle?.Apply(0f);
			UpdateAnchor();

			var box = Bounds(gun);
			if (box.Size.X <= 0f) return;
			// side view of the gun: the long axis (barrel) along X, the height axis (sights up) along Y, the thin axis toward
			// the camera. Signs from the rig's markers: aim_camera sits above the gun, silencer at the muzzle (-> +X)
			var s = box.Size;
			int li = s.X >= s.Y && s.X >= s.Z ? 0 : s.Y >= s.Z ? 1 : 2;
			int ti = s.X <= s.Y && s.X <= s.Z ? 0 : s.Y <= s.Z ? 1 : 2;
			if (ti == li) ti = (li + 1) % 3;
			int ui = 3 - li - ti;
			G.Vector3 Axis(int i) => i == 0 ? G.Vector3.Right : i == 1 ? G.Vector3.Up : G.Vector3.Back;
			var c = box.GetCenter();
			float Sign(string marker, G.Vector3 axis) => gun.FindChild(marker, true, false) is G.Node3D m && (Local(m) - c).Dot(axis) < 0f ? -1f : 1f;
			var axL = Axis(li) * Sign("silencer", Axis(li));
			var axU = Axis(ui) * Sign("aim_camera", Axis(ui));
			var axT = axL.Cross(axU);
			var toSide = new G.Basis(axL, axU, axT).Transposed();   // maps axL -> X, axU -> Y, axT -> Z
			holder.Basis = toSide * holder.Basis;
			box = Bounds(gun);
			// 1 unit long; mirrored along X: the converted models come out mirrored (stamped text reads backwards). Godot
			// flips face culling for a mirrored transform by itself.
			float k = 1f / Math.Max(box.Size.X, 1e-4f);
			holder.Basis = holder.Basis.Scaled(new G.Vector3(-k, k, k));
			var center = box.GetCenter();
			holder.Position = new G.Vector3(center.X * k, -center.Y * k, -center.Z * k);

			m_MuzzleNode = gun.FindChild("silencer", true, false) as G.Node3D;
			m_MuzzleSign = m_MuzzleNode != null && Local(m_MuzzleNode).X < 0f ? -1f : 1f;
			m_ShellPort = gun.FindChild("Weapons_shellHolder", true, false) as G.Node3D;   // where the brass comes out

			PlanAction();
			var title = s_Titles.TryGetValue(name, out var tt) ? tt : (name.Replace("_cs", "").ToUpperInvariant(), "");
			ShotStarted?.Invoke(title.Item1, title.Item2);
			if (CWBoot.DebugMode)
			{
				CW.Port.Log.Info($"[reel] {name} hands={m_Skel != null} reload={m_Reload?.Length:F2}s fire={m_Fire?.Length:F2}s arms idle={m_ArmsIdle != null} reload={m_ArmsReload?.Length:F2}s fire={m_ArmsFire.Count} act={m_Act}");
				CWBoot.Event("reel " + name);   // dev harness: "@reel <weapon>+<s>" times a shot from this weapon's start
				CWBoot.Event("reel shot " + m_Shot);   // "@reel shot 2+1.5": 1.5 s into the third shot
			}
		}

		/// after posing the bones: the skeleton's global poses now, and the nodes hanging on bones (the weapon bone, hence
		/// the gun) follow at once instead of at the skeleton's next update
		void UpdateAnchor()
		{
			if (m_Skel == null) return;
			m_Skel.ForceUpdateAllBoneTransforms();
			foreach (var att in m_Attachments) att.OnSkeletonUpdate();
		}

		void ShowSpare(bool on) { foreach (var n in m_Spare) if (G.GodotObject.IsInstanceValid(n)) n.Visible = on; }

		/// glides (the receiver fills the frame) reload about half the time; orbits (muzzle in view) fire one or two bursts
		/// about 60% of the time; macro shots (the ejection port up close) fire half the time — brass flying past the
		/// lens — or reload; the rest just look
		void PlanAction()
		{
			float r = m_Rng.Randf();
			// --cw-debug + CW_REEL_ACT=reload|burst: every shot that can, does that (to look at it)
			string force = CWBoot.DebugMode ? System.Environment.GetEnvironmentVariable("CW_REEL_ACT") : null;
			if (force is "reload" or "burst") r = 0f;
			bool canReload = m_Reload != null && force != "burst", canFire = m_MuzzleNode != null && force != "reload";
			// the second shot (an orbit) always fires, and always in slow motion
			m_AlwaysSlow = m_Shot == 1 && m_MuzzleNode != null;
			if (m_AlwaysSlow) { Burst(); return; }
			m_FixedRounds = 0;
			if (m_Shot == 0)
			{
				// the hero reveal ends on one round, in slow motion, once the camera has settled
				if (canFire) { m_Act = Act.Burst; m_ActAt = Shot * 0.74; m_Bursts = 1; m_RoundsLeft = 0; m_FixedRounds = 1; m_AlwaysSlow = true; }
				return;
			}
			switch (ShotKind)
			{
				case 0 when r < 0.45f && canReload: Reload(); break;
				case 1 when r < 0.6f && canFire: Burst(); break;
				case 2 when r < 0.5f && canFire: Burst(); break;
				case 2 when r < 0.8f && canReload: Reload(); break;
			}
			void Reload() { m_Act = Act.Reload; m_ActAt = 1.5; }
			void Burst() { m_Act = Act.Burst; m_ActAt = 2.0 + m_Rng.Randf() * 0.6; m_Bursts = m_Rng.RandiRange(1, 2); m_RoundsLeft = 0; }
		}

		/// shots so far (the camera move alternates per shot, also when the reel has one weapon)
		int m_Shot = -1;

		void TickAction(double dt)
		{
			m_FlashT += dt;   // before a new round resets it, so every flash shows for at least one frame
			if (m_Act == Act.Reload && m_T >= m_ActAt && m_GunPlay == null)
			{
				m_Act = Act.None;
				ShowSpare(true);
				m_GunPlay = Start(m_Reload, 1f, () => { m_Reload.Apply(0f); ShowSpare(false); });
				m_ArmsPlay = Start(m_ArmsReload, 1f, () => m_ArmsIdle?.Apply(0f));
			}
			else if (m_Act == Act.Burst && m_T >= m_ActAt)
			{
				if (m_RoundsLeft == 0 && m_Bursts > 0) { m_RoundsLeft = m_FixedRounds > 0 ? m_FixedRounds : m_Rng.RandiRange(3, 7); m_Bursts--; m_NextRound = m_T; m_BurstRound = 0; }
				if (m_RoundsLeft > 0 && m_T >= m_NextRound)
				{
					FireRound();
					m_RoundsLeft--;
					m_NextRound = m_T + RoundTime;
					if (m_RoundsLeft == 0)
					{
						PuffSmoke();
						if (m_Bursts > 0) m_ActAt = m_T + 0.6 + m_Rng.Randf() * 0.3;   // pause between bursts
						else m_Act = Act.None;
					}
				}
			}

			Advance(ref m_GunPlay, dt, true);
			Advance(ref m_ArmsPlay, dt, false);
			UpdateAnchor();

			// flash and recoil decay (--cw-debug + CW_REEL_ACT=burst holds each flash 0.5 s, so a slow offscreen render sees it)
			double hold = m_FlashHold ??= CWBoot.DebugMode && System.Environment.GetEnvironmentVariable("CW_REEL_ACT") == "burst" ? 0.5 : 0.045;
			m_Flash.Visible = m_FlashT < hold;
			m_FlashLight.LightEnergy = (float)Math.Max(0, 7.0 * (1 - m_FlashT / (hold + 0.025)));
			m_Recoil *= (float)Math.Exp(-dt * 18.0);
		}

		static Playback Start(Clip clip, float speed, Action done) => clip == null ? null : new Playback { Clip = clip, Speed = speed, Done = done };

		void Advance(ref Playback p, double dt, bool gun)
		{
			if (p == null) return;
			double before = p.T;
			p.T += dt * p.Speed;
			// dev harness: "@reel reload 2" = halfway through a reload (quarters 1..3), whatever the frame rate
			if (gun && CWBoot.DebugMode && p.Clip.Name == "reload")
				for (int q = 1; q <= 3; q++)
					if (before < p.Clip.Length * q / 4 && p.T >= p.Clip.Length * q / 4) CWBoot.Event("reel reload " + q);
			if (p.T >= p.Clip.Length) { var done = p.Done; p = null; done?.Invoke(); }
			else p.Clip.Apply((float)p.T);
		}

		/// one round: the arms' kick (a random fire clip), the gun's bolt cycling (sped up to the round time), the flash
		/// sprite (random frame) at the muzzle where the arms hold it now, a light pop, a little extra recoil
		void FireRound()
		{
			if (m_Fire != null) m_GunPlay = Start(m_Fire, (float)(m_Fire.Length / RoundTime), () => m_Fire.Apply(0f));
			if (m_ArmsFire.Count > 0)
			{
				var kick = m_ArmsFire[m_Rng.RandiRange(0, m_ArmsFire.Count - 1)];
				m_ArmsPlay = Start(kick, kick.Length / 0.3f, () => m_ArmsIdle?.Apply(0f));
			}
			m_FlashT = 0;
			int frame = m_Rng.RandiRange(0, 3);
			m_FlashMat.Uv1Offset = new G.Vector3(frame % 2 * 0.5f, frame / 2 * 0.5f, 0f);
			float size = 0.36f + m_Rng.Randf() * 0.12f;
			var muzzle = Local(m_MuzzleNode) + new G.Vector3(0.05f * m_MuzzleSign, 0f, 0f);   // just past the barrel
			// the sprite's flames point right: mirror it for a muzzle on the left
			m_Flash.Scale = new G.Vector3(size * m_MuzzleSign, size, size);
			m_Flash.Position = muzzle + new G.Vector3(size * 0.25f * m_MuzzleSign, 0f, 0f);
			m_FlashLight.Position = muzzle;
			m_Recoil = m_Skel != null ? 0.5f : 1f;   // the arms' clip already kicks
			EjectShell();
			PuffRound();
			// the first round of most bursts drops into slow motion for a moment
			if (m_BurstRound++ == 0 && (m_AlwaysSlow || m_Rng.Randf() < 0.75f)) m_SlowT = 1.2;
			if (CWBoot.DebugMode) CWBoot.Event("reel round " + ++m_RoundsFired);   // dev harness: "@reel round 1"
		}

		/// a spent case out of the ejection port: up, back and toward the lens, tumbling, falling (in world space, so the
		/// gun's recoil doesn't drag it along)
		void EjectShell()
		{
			if (m_ShellPort == null || m_Shells.Count > 24) return;
			var node = new G.MeshInstance3D { Mesh = m_ShellMesh };
			m_Viewport.AddChild(node);
			node.GlobalPosition = m_ShellPort.GlobalPosition;
			node.Rotation = new G.Vector3(m_Rng.Randf() * 3f, m_Rng.Randf() * 3f, m_Rng.Randf() * 3f);
			var vel = m_Pivot.GlobalBasis * new G.Vector3((-0.3f + m_Rng.Randf() * 0.15f) * m_MuzzleSign, 1.15f + m_Rng.Randf() * 0.35f, 0.45f + m_Rng.Randf() * 0.25f);
			var axis = new G.Vector3(m_Rng.Randf() - 0.5f, m_Rng.Randf() - 0.5f, m_Rng.Randf() - 0.5f).Normalized();
			m_Shells.Add((node, vel, axis == G.Vector3.Zero ? G.Vector3.Up : axis, 10f + m_Rng.Randf() * 8f, 0f));
		}

		void TickShells(float dt)
		{
			for (int i = m_Shells.Count - 1; i >= 0; i--)
			{
				var (node, vel, axis, spin, life) = m_Shells[i];
				life += dt;
				if (life > 1.8f || !G.GodotObject.IsInstanceValid(node)) { node?.QueueFree(); m_Shells.RemoveAt(i); continue; }
				vel += new G.Vector3(0f, -6.5f * dt, 0f);
				node.GlobalPosition += vel * dt;
				node.Rotate(axis, spin * dt);
				m_Shells[i] = (node, vel, axis, spin, life);
			}
		}

		void ClearShells()
		{
			foreach (var s in m_Shells) s.node?.QueueFree();
			m_Shells.Clear();
		}

		/// a lit, soft smoke sprite (alpha-blended, facing the camera, turned per particle); the plain soft dot if the
		/// game texture is missing
		static G.StandardMaterial3D SmokeMaterial(string texture) => new()
		{
			ShadingMode = G.BaseMaterial3D.ShadingModeEnum.PerPixel, Roughness = 1f, DisableReceiveShadows = true,
			Transparency = G.BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = G.BaseMaterial3D.BillboardModeEnum.Particles,
			VertexColorUseAsAlbedo = true,
			AlbedoTexture = G.ResourceLoader.Exists(texture) ? G.GD.Load<G.Texture2D>(texture) : SoftDot(),
		};

		/// the muzzle, just past the barrel, and the barrel's direction (world space)
		(G.Vector3 at, G.Vector3 dir) MuzzleWorld() =>
			(m_MuzzleNode.GlobalPosition + m_Pivot.GlobalBasis * new G.Vector3(0.03f * m_MuzzleSign, 0f, 0f), m_Pivot.GlobalBasis * new G.Vector3(m_MuzzleSign, 0f, 0f));

		/// a round's puff: blasted out along the barrel (a little upward), from the next emitter in turn
		void PuffRound()
		{
			if (m_MuzzleNode == null) return;
			var (at, dir) = MuzzleWorld();
			var e = m_Puffs[m_PuffNext++ % m_Puffs.Length];
			e.GlobalPosition = at;
			e.Direction = dir + new G.Vector3(0f, 0.12f, 0f);
			e.Restart();
			e.Emitting = true;
		}

		/// after a burst: a thin wisp trailing out of the barrel, rising
		void PuffSmoke()
		{
			if (m_MuzzleNode == null) return;
			var (at, dir) = MuzzleWorld();
			m_Wisp.GlobalPosition = at;
			m_Wisp.Direction = dir * 0.35f + G.Vector3.Up;
			m_Wisp.Restart();
			m_Wisp.Emitting = true;
		}

		G.Vector3 Local(G.Node3D n) => m_Pivot.GlobalTransform.AffineInverse() * n.GlobalPosition;

		/// AABB of every visible mesh under `root`, in the pivot's space
		G.Aabb Bounds(G.Node3D root)
		{
			var inv = m_Pivot.GlobalTransform.AffineInverse();
			G.Aabb? acc = null;
			var stack = new Stack<G.Node>();
			stack.Push(root);
			while (stack.Count > 0)
			{
				var n = stack.Pop();
				if (n is G.MeshInstance3D mi && mi.Mesh != null && mi.IsVisibleInTree())
				{
					var b = inv * mi.GlobalTransform * mi.GetAabb();
					acc = acc is { } a ? a.Merge(b) : b;
				}
				foreach (var ch in n.GetChildren()) stack.Push(ch);
			}
			return acc ?? new G.Aabb();
		}

		static float Ease(float t) => t * t * (3f - 2f * t);

		public override void _Process(double delta)
		{
			if (m_Names.Count == 0) return;
			m_Clock += delta;
			// slow motion: drop to a quarter speed, hold, then ease back (the reel's own clock; particles follow it)
			if (m_SlowT > 0) m_SlowT -= delta;
			float target = m_SlowT > 0.45 ? 0.25f : 1f;
			m_TimeScale = G.Mathf.Lerp(m_TimeScale, target, 1f - (float)Math.Exp(-delta * (target < m_TimeScale ? 14.0 : 3.5)));
			foreach (var pe in m_Puffs) pe.SpeedScale = m_TimeScale;
			m_Wisp.SpeedScale = m_TimeScale;
			double dt = delta * m_TimeScale;

			double tBefore = m_T;
			m_T += dt;
			// dev harness: "@reel shot 0 q2" = halfway through the first shot in reel time (quarters 1..3)
			if (CWBoot.DebugMode)
				for (int q = 1; q <= 3; q++)
					if (tBefore < Shot * q / 4 && m_T >= Shot * q / 4) CWBoot.Event($"reel shot {m_Shot} q{q}");
			if (m_T >= Shot) Next();
			TickAction(dt);
			TickShells((float)dt);
			float t = (float)(m_T / Shot), e = Ease(t);

			// handheld drift: a few slow sines, a camera operator's breathing
			float c = (float)m_Clock;
			var drift = new G.Vector3(0.0035f * G.Mathf.Sin(c * 1.3f) + 0.0015f * G.Mathf.Sin(c * 3.1f), 0.003f * G.Mathf.Sin(c * 1.7f + 1f), 0.002f * G.Mathf.Sin(c * 0.9f));

			G.Vector3 rot, eye, focus;
			float blur = 0.08f;
			switch (m_Shot == 0 ? -1 : ShotKind)
			{
				case -1:
				{
					// the first shot, the hero reveal: tight on the muzzle crown looking down the barrel in the dark, then a
					// pull-back (fast, settling) swinging round to a low three-quarter angle on the whole rifle while the key
					// light comes up; it ends on a single round in slow motion (PlanAction)
					// hold on the muzzle past the fade-in, then pull back (ease-out) between 16% and 66% of the shot
					float u = Math.Clamp((t - 0.16f) / 0.5f, 0f, 1f);
					float p = 1f - (1f - u) * (1f - u) * (1f - u);
					float s = m_MuzzleSign;
					float th = G.Mathf.Lerp(0.02f, 0.95f, p), rr = G.Mathf.Lerp(0.64f, 1.25f, p);
					eye = new G.Vector3(s * rr * G.Mathf.Cos(th), G.Mathf.Lerp(0.025f, -0.11f, p), rr * G.Mathf.Sin(th));
					focus = new G.Vector3(s * G.Mathf.Lerp(0.5f, 0.02f, p), G.Mathf.Lerp(0.03f, 0.02f, p), 0f);
					// after the pull-back, a slow creep in toward the hero framing
					eye += (focus - eye).Normalized() * 0.08f * Math.Clamp((t - 0.66f) / 0.34f, 0f, 1f);
					rot = new G.Vector3(0f, G.Mathf.Lerp(0.05f, -0.04f, p), 0f);
					blur = G.Mathf.Lerp(0.16f, 0.08f, p);
					break;
				}
				case 0:
				{
					// close glide along the gun
					float x = G.Mathf.Lerp(-0.26f, 0.26f, e);
					eye = new G.Vector3(x, 0.04f + 0.02f * G.Mathf.Sin(t * 3f), 0.85f);
					focus = new G.Vector3(x * 0.6f, -0.01f, 0f);
					rot = new G.Vector3(0.05f, G.Mathf.Lerp(-0.18f, 0.12f, e), 0f);
					break;
				}
				case 1:
				{
					// three-quarter orbit around the whole gun
					float a = G.Mathf.Lerp(0.45f, 1.05f, e);
					eye = new G.Vector3(1.35f * G.Mathf.Sin(a), 0.22f, 1.35f * G.Mathf.Cos(a));
					focus = new G.Vector3(0f, -0.02f, 0f);
					rot = new G.Vector3(0f, G.Mathf.Lerp(0.1f, -0.1f, e), 0f);
					break;
				}
				default:
				{
					// low macro push-in on the receiver / ejection port, shallow focus
					var port = m_ShellPort != null ? m_ShellPort.GlobalPosition : new G.Vector3(-0.05f * m_MuzzleSign, 0.05f, 0f);
					focus = port + new G.Vector3(0f, -0.01f, 0f);
					eye = focus + new G.Vector3(G.Mathf.Lerp(0.2f, 0.07f, e) * m_MuzzleSign, G.Mathf.Lerp(-0.1f, -0.035f, e), G.Mathf.Lerp(0.62f, 0.4f, e));
					rot = new G.Vector3(0.02f, G.Mathf.Lerp(0.08f, -0.05f, e), 0f);
					blur = 0.15f;
					break;
				}
			}
			m_Camera.LookAtFromPosition(eye + drift, focus + drift * 0.4f, G.Vector3.Up);
			// focus on the gun: blur what's nearer or farther (stronger in the macro shot)
			float dist = eye.DistanceTo(focus);
			m_Attr.DofBlurNearDistance = Math.Max(0.02f, dist - (ShotKind == 2 ? 0.08f : 0.22f));
			m_Attr.DofBlurNearTransition = ShotKind == 2 ? 0.06f : 0.15f;
			m_Attr.DofBlurFarDistance = dist + (ShotKind == 2 ? 0.1f : 0.3f);
			m_Attr.DofBlurFarTransition = ShotKind == 2 ? 0.2f : 0.5f;
			m_Attr.DofBlurAmount = blur;

			// recoil: kicked back away from the muzzle, muzzle climbing (+Z rotation raises the +X end)
			m_Pivot.Rotation = rot + new G.Vector3(0f, 0f, 0.035f * m_Recoil * m_MuzzleSign);
			m_Pivot.Position = new G.Vector3(-0.018f * m_Recoil * m_MuzzleSign, 0f, 0f);
			m_Key.RotationDegrees = new G.Vector3(-38f, G.Mathf.Lerp(-55f, 15f, e), 0f);
			// the hero reveal opens in the dark (rim light only) and brings the key and ambient up as the camera pulls back
			float lightsUp = m_Shot == 0 ? G.Mathf.SmoothStep(0.2f, 0.55f, t) : 1f;
			m_Key.LightEnergy = 3.2f * lightsUp;
			m_Env.AmbientLightEnergy = G.Mathf.Lerp(0.15f, 0.75f, lightsUp);
			// the glint: a narrow light passing over the gun, from one end to the other, once per shot
			float sx = G.Mathf.Lerp(-0.9f, 0.9f, Ease(Math.Clamp((t - 0.15f) / 0.7f, 0f, 1f))) * m_MuzzleSign;
			var sweepPos = new G.Vector3(sx, 0.6f, 0.5f);
			m_Sweep.LookAtFromPosition(sweepPos, new G.Vector3(sx * 0.7f, 0f, 0f), G.Vector3.Up);

			if (FadeRect != null)
			{
				double f = m_T < FadeTime ? 1 - m_T / FadeTime : m_T > Shot - FadeTime ? (m_T - (Shot - FadeTime)) / FadeTime : 0;
				FadeRect.Color = new G.Color(0, 0, 0, (float)Math.Clamp(f, 0, 1));
			}
		}

		// ------------------------------------------------------------------ Unity clips

		/// the gun's clips (its prefab's Animation component) and the arms' (the hands prefab's)
		void LoadClips(string name, G.Node3D gun, G.Node3D arms)
		{
			m_Reload = m_Fire = m_ArmsIdle = m_ArmsReload = null;
			m_ArmsFire.Clear();
			foreach (var clip in PrefabClips($"{Launcher.AssetsDir}data/{name}_weapons.prefab.json", gun, null))
				if (clip.Name == "reload") m_Reload = clip;
				else if (clip.Name == "fire") m_Fire = clip;
			if (arms == null) return;
			foreach (var clip in PrefabClips($"{Launcher.AssetsDir}data/{name}-hands.prefab.json", arms, m_Skel))
				if (clip.Name.EndsWith("_idle")) m_ArmsIdle = clip;
				else if (clip.Name.EndsWith("_reload")) m_ArmsReload = clip;
				else if (clip.Name.Contains("_fire")) m_ArmsFire.Add(clip);
		}

		/// clips listed by a prefab's Animation component, each data/unity/clips/<guid>.json
		static List<Clip> PrefabClips(string prefab, G.Node3D root, G.Skeleton3D skel)
		{
			var list = new List<Clip>();
			if (!G.FileAccess.FileExists(prefab)) return list;
			try
			{
				using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString(prefab));
				foreach (var o in doc.RootElement.GetProperty("objects").EnumerateObject())
				{
					if (!o.Value.TryGetProperty("type", out var ty) || ty.GetString() != "Animation") continue;
					foreach (var a in o.Value.GetProperty("data").GetProperty("m_Animations").EnumerateArray())
						if (a.TryGetProperty("guid", out var g) && Clip.Load($"{Launcher.AssetsDir}data/clips/{g.GetString()}.json", root, skel) is { } clip)
							list.Add(clip);
				}
			}
			catch (Exception ex) { CW.Port.Log.Warning($"[reel] {prefab}: {ex.Message}"); }
			return list;
		}

		/// a Unity transform clip bound to a rig: a track drives a skeleton bone when its last path name is one (the arms),
		/// else a node (the gun's parts). Keys are [time, values.., in slopes.., out slopes..] in Unity space; sampled
		/// linearly (they're baked at 30 fps) and converted like UnityLoader.LoadClip: position x and rotation y, z change
		/// sign.
		sealed class Clip
		{
			public string Name;
			public float Length;
			readonly List<(G.Node3D node, G.Skeleton3D skel, int bone, int kind, int n, float[] times, float[] values)> m_Tracks = new();

			public static Clip Load(string path, G.Node3D root, G.Skeleton3D skel)
			{
				if (!G.FileAccess.FileExists(path)) return null;
				using var doc = JsonDocument.Parse(G.FileAccess.GetFileAsString(path));
				var r = doc.RootElement;
				var clip = new Clip { Name = r.GetProperty("name").GetString() };
				clip.Add(r, "position", 0, 3, root, skel);
				clip.Add(r, "rotation", 1, 4, root, skel);
				clip.Add(r, "scale", 2, 3, root, skel);
				return clip.m_Tracks.Count > 0 ? clip : null;
			}

			void Add(JsonElement r, string key, int kind, int n, G.Node3D root, G.Skeleton3D skel)
			{
				if (!r.TryGetProperty(key, out var arr)) return;
				foreach (var tr in arr.EnumerateArray())
				{
					string path = tr.GetProperty("path").GetString() ?? "";
					string last = path[(path.LastIndexOf('/') + 1)..];
					int bone = skel != null && last.Length > 0 ? skel.FindBone(last) : -1;
					var node = bone >= 0 ? null : Resolve(root, path);
					if (bone < 0 && node == null) continue;
					var keys = tr.GetProperty("keys");
					int count = keys.GetArrayLength();
					if (count == 0) continue;
					var times = new float[count];
					var values = new float[count * n];
					int i = 0;
					foreach (var k in keys.EnumerateArray())
					{
						times[i] = Num(k[0]);
						for (int c = 0; c < n; c++) values[i * n + c] = Num(k[1 + c]);
						i++;
					}
					Length = Math.Max(Length, times[count - 1]);
					m_Tracks.Add((node, bone >= 0 ? skel : null, bone, kind, n, times, values));
				}
			}

			/// "Weapons_Root/Weapons_Magazine": the first name anywhere under the root, the rest as child names
			static G.Node3D Resolve(G.Node3D root, string path)
			{
				var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 0) return null;
				G.Node node = root.FindChild(parts[0], true, false);
				for (int i = 1; i < parts.Length && node != null; i++) node = node.GetNodeOrNull(parts[i]);
				// a node below a skeleton bone (Arms_Weapons_Bone) isn't on that path in Godot (the bones aren't nodes)
				return node as G.Node3D ?? (parts.Length > 1 ? root.FindChild(parts[^1], true, false) as G.Node3D : null);
			}

			static float Num(JsonElement e) => e.ValueKind == JsonValueKind.String ? float.Parse(e.GetString(), System.Globalization.CultureInfo.InvariantCulture) : e.GetSingle();

			public void Apply(float t)
			{
				foreach (var (node, skel, bone, kind, n, times, values) in m_Tracks)
				{
					int last = times.Length - 1, i = 0;
					if (t >= times[last]) i = last;
					else while (i < last && times[i + 1] <= t) i++;
					int j = Math.Min(i + 1, last);
					float f = j == i || times[j] <= times[i] ? 0f : Math.Clamp((t - times[i]) / (times[j] - times[i]), 0f, 1f);
					float V(int c) => G.Mathf.Lerp(values[i * n + c], values[j * n + c], f);
					switch (kind)
					{
						case 0:
						{
							var p = new G.Vector3(-V(0), V(1), V(2));
							if (skel != null) skel.SetBonePosePosition(bone, p); else node.Position = p;
							break;
						}
						case 1:
						{
							var a = new G.Quaternion(values[i * n], -values[i * n + 1], -values[i * n + 2], values[i * n + 3]).Normalized();
							var b = new G.Quaternion(values[j * n], -values[j * n + 1], -values[j * n + 2], values[j * n + 3]).Normalized();
							var q = a.Slerp(b, f);
							if (skel != null) skel.SetBonePoseRotation(bone, q); else node.Quaternion = q;
							break;
						}
						default:
						{
							var s = new G.Vector3(V(0), V(1), V(2));
							if (skel != null) skel.SetBonePoseScale(bone, s); else node.Scale = s;
							break;
						}
					}
				}
			}
		}
	}
}
