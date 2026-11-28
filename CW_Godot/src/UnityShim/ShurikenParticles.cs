using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace UnityEngine
{
	// Shuriken ParticleSystem / ParticleSystemRenderer on the serialized Unity data (class 198 / 199).
	// Enum values follow the serialized data: MinMaxCurve state 0 Scalar, 1 Curve, 2 TwoCurves, 3 TwoConstants;
	// MinMaxGradient state 0 Color (uses maxColor), 1 Gradient, 2 TwoColors, 3 TwoGradients;
	// shape type 0 Sphere, 4 Cone, 5 Box; renderMode 0 Billboard, 1 Stretch, 2 HorizontalBillboard, 3 VerticalBillboard, 4 Mesh.
	// Modules not present in the game data (collision, sub-emitters, distance emission, mesh particles) are not simulated.

	/// Unity MinMaxCurve over the normalized lifetime t (or the emitter's normalized time for initial values).
	internal sealed class PsCurve
	{
		public int State;
		public float Scalar = 1f;
		public AnimationCurve Min, Max;

		public float Eval(float t, float r)
		{
			switch (State)
			{
				case 1: return Scalar * Max.Evaluate(t);
				case 2: return Scalar * Mathf.Lerp(Min.Evaluate(t), Max.Evaluate(t), r);
				case 3: return Scalar * Mathf.Lerp(Min.Evaluate(0f), Max.Evaluate(0f), r);
				default: return Scalar;
			}
		}
	}

	/// Unity Gradient: color keys (rgb at ctime) and alpha keys (alpha at atime), times are ushort / 65535.
	internal sealed class PsGradient
	{
		public Color[] Key = new Color[8];   // key i: rgb = color key i, a = alpha key i (both stored in the same slot)
		public float[] CTime = new float[8], ATime = new float[8];
		public int NColor, NAlpha;

		public Color Eval(float t)
		{
			var rgb = ColorAt(t);
			return new Color(rgb.r, rgb.g, rgb.b, AlphaAt(t));
		}

		Color ColorAt(float t)
		{
			if (NColor <= 0) return Color.white;
			if (t <= CTime[0] || NColor == 1) return Key[0];
			for (int i = 0; i < NColor - 1; i++)
			{
				if (t <= CTime[i + 1])
				{
					float s = (t - CTime[i]) / Math.Max(1e-6f, CTime[i + 1] - CTime[i]);
					var a = Key[i]; var b = Key[i + 1];
					return new Color(a.r + (b.r - a.r) * s, a.g + (b.g - a.g) * s, a.b + (b.b - a.b) * s, 1f);
				}
			}
			return Key[NColor - 1];
		}

		float AlphaAt(float t)
		{
			if (NAlpha <= 0) return 1f;
			if (t <= ATime[0] || NAlpha == 1) return Key[0].a;
			for (int i = 0; i < NAlpha - 1; i++)
			{
				if (t <= ATime[i + 1])
				{
					float s = (t - ATime[i]) / Math.Max(1e-6f, ATime[i + 1] - ATime[i]);
					return Key[i].a + (Key[i + 1].a - Key[i].a) * s;
				}
			}
			return Key[NAlpha - 1].a;
		}
	}

	/// Unity MinMaxGradient (startColor, ColorModule, ColorBySpeed). state 0 Color, 1 Gradient, 2 TwoColors, 3 TwoGradients.
	internal sealed class PsColorRange
	{
		public int State;
		public Color MinC, MaxC;
		public PsGradient MinG, MaxG;

		/// Unity 4 MinMaxGradient: minMaxState 0 = Color (stored in maxColor, minColor unused), 1 = Gradient, 2 = TwoColors
		/// (random between them), 3 = TwoGradients (random blend of both at t), 4 = RandomColor (same random channel as
		/// TwoColors, chosen once per particle).
		public Color Eval(float t, float r)
		{
			switch (State)
			{
				case 1: return MaxG.Eval(t);
				case 2: return Lerp(MinC, MaxC, r);
				case 3: return Lerp(MinG.Eval(t), MaxG.Eval(t), r);
				case 4: return Lerp(MinC, MaxC, r);
				default: return MaxC;
			}
		}
		static Color Lerp(Color a, Color b, float s) => new Color(a.r + (b.r - a.r) * s, a.g + (b.g - a.g) * s, a.b + (b.b - a.b) * s, a.a + (b.a - a.a) * s);
	}

	/// One live particle. Positions and velocities are in simulation space (world, or local to the emitter).
	internal sealed class PsPart
	{
		public Vector3 Pos, Vel;
		public float Age, Life, StartSize, Rot, ExtraAngVel;
		public Color StartColor;
		public float R0, R1, R2, R3;   // per-particle randoms for over-lifetime modules
	}

	/// Serialized configuration of one ParticleSystem (read once from the scene/prefab data, shared by clones).
	internal sealed class PsConfig
	{
		public float Duration = 5f, StartDelay, Speed = 1f, Dampen;
		public bool Looping, Prewarm, PlayOnAwake, LocalSpace = true;
		public int MaxParticles = 1000;
		public uint RandomSeed;
		public float GravityModifier, InheritVelocity;
		public PsCurve StartLifetime = K(5f), StartSpeed = K(5f), StartSize = K(1f), StartRotation = K(0f);
		public PsColorRange StartColor = White();

		public bool ShapeOn; public int ShapeType; public float Radius = 1f, Angle = 25f; public Vector3 Box = Vector3.one; public bool RandomDir;

		public bool EmissionOn = true; public bool EmissionByTime = true; public PsCurve Rate = K(10f);
		public int BurstCount; public float[] BurstTime = new float[4]; public int[] BurstN = new int[4];

		public bool SizeOn; public PsCurve SizeOverLife = K(1f);
		public bool RotOn; public PsCurve RotOverLife = K(0f);
		public bool ColorOn; public PsColorRange ColorOverLife = White();

		public bool UvOn; public PsCurve Frame = K(0f); public int TilesX = 1, TilesY = 1, AnimType, RowIndex; public float Cycles = 1f; public bool RandomRow;

		public bool VelOn; public bool VelWorld; public PsCurve[] Vel = { K(0f), K(0f), K(0f) };
		public bool ForceOn; public bool ForceWorld; public PsCurve[] Force = { K(0f), K(0f), K(0f) };
		public bool ClampOn; public PsCurve ClampMag = K(0f); public float ClampDampen; public bool ClampWorld;

		public bool SizeBySpeedOn; public PsCurve SizeBySpeed = K(1f); public float SpeedMin, SpeedMax = 1f;
		public bool RotBySpeedOn; public PsCurve RotBySpeed = K(0f);
		public bool ColorBySpeedOn; public PsColorRange ColorBySpeed = White();
		// CollisionModule (Unity 4: type 1 = World, 0 = Planes). The game's 2 enabled systems use World with bounce 0 /
		// dampen 0 / energy loss 1, i.e. particles stop at the surface.
		public bool CollOn; public int CollType; public float CollDampen, CollBounce, CollEnergyLoss, CollMinKillSpeed, CollRadius = 0.01f;
		public int CollMask = -1;

		internal PsConfig Copy() => (PsConfig)MemberwiseClone();
		internal static PsCurve K(float v) => new PsCurve { Scalar = v };
		internal static PsColorRange White() => new PsColorRange { MaxC = Color.white, MinC = Color.white };
	}

	public partial class ParticleSystemRenderer
	{
		public enum RenderMode { Billboard = 0, Stretch = 1, HorizontalBillboard = 2, VerticalBillboard = 3, Mesh = 4 }
		public RenderMode renderMode { get; set; }
		internal void LoadData(JsonElement d)
		{
			renderMode = (RenderMode)(int)PsJson.D(d, "m_RenderMode");
			lengthScale = (float)PsJson.D(d, "m_LengthScale", lengthScale);
			velocityScale = (float)PsJson.D(d, "m_VelocityScale", velocityScale);
			cameraVelocityScale = (float)PsJson.D(d, "m_CameraVelocityScale", cameraVelocityScale);
			maxParticleSize = (float)PsJson.D(d, "m_MaxParticleSize", maxParticleSize);
		}
		/// RenderMode.Mesh: the mesh each particle draws (serialized m_Mesh)
		internal Mesh m_Mesh;
	}

	public partial class ParticleSystem : Component
	{
		public struct Particle
		{
			public Vector3 position { get; set; }
			public Vector3 velocity { get; set; }
			public float lifetime { get; set; }
			public float startLifetime { get; set; }
			public float size { get; set; }
			public float rotation { get; set; }
			public float angularVelocity { get; set; }
			public Color32 color { get; set; }
			public uint randomSeed { get; set; }
			public Vector3 axisOfRotation { get; set; }
		}

		static readonly List<ParticleSystem> s_All = new();

		PsConfig m_Cfg;
		ParticleSystem m_CfgOwner;
		PsRuntime m_Rt;
		bool m_Started;

		public ParticleSystem() { s_All.Add(this); }   // also runs for clones (Activator), see Internals.CloneGo

		// --- runtime state: CopyFields copies references to clones, so state is owned by the instance that created it
		PsRuntime Rt { get { if (m_Rt == null || m_Rt.Owner != this) m_Rt = new PsRuntime(this); return m_Rt; } }
		// the config is copied on first write by a clone (CopyFields shares the reference)
		PsConfig Cfg { get { if (m_Cfg == null) { m_Cfg = new PsConfig(); m_CfgOwner = this; } else if (m_CfgOwner != this) { m_Cfg = m_Cfg.Copy(); m_CfgOwner = this; } return m_Cfg; } }

		// --- public API (game scripts: Tracer, ParticleSystemAdapter, DecalsAndTracersData, WinterScript)
		public bool isPlaying => Rt.Playing;
		public bool isStopped => !Rt.Playing;
		public bool isPaused { get; private set; }
		public bool loop { get => Cfg.Looping; set => Cfg.Looping = value; }
		public bool playOnAwake { get => Cfg.PlayOnAwake; set => Cfg.PlayOnAwake = value; }
		public float duration { get => Cfg.Duration; set => Cfg.Duration = value; }
		public float time => Rt.T;
		public float playbackSpeed { get => Cfg.Speed; set => Cfg.Speed = value; }
		public float emissionRate => Cfg.Rate?.Scalar ?? 0f;
		public bool enableEmission { get => Cfg.EmissionOn; set => Cfg.EmissionOn = value; }
		public float startDelay { get => Cfg.StartDelay; set => Cfg.StartDelay = value; }
		public float startSpeed { get => Cfg.StartSpeed.Scalar; set => Cfg.StartSpeed = PsConfig.K(value); }
		public float startSize { get => Cfg.StartSize.Scalar; set => Cfg.StartSize = PsConfig.K(value); }
		public float startLifetime { get => Cfg.StartLifetime.Scalar; set => Cfg.StartLifetime = PsConfig.K(value); }
		public float startRotation { get => Cfg.StartRotation.Scalar; set => Cfg.StartRotation = PsConfig.K(value); }
		public Color startColor { get => Cfg.StartColor.MaxC; set { Cfg.StartColor = PsConfig.White(); Cfg.StartColor.MaxC = value; } }
		public float gravityModifier { get => Cfg.GravityModifier; set => Cfg.GravityModifier = value; }
		public int particleCount => Rt.Parts.Count;
		public int maxParticles { get => Cfg.MaxParticles; set => Cfg.MaxParticles = value; }
		public uint randomSeed { get => Cfg.RandomSeed; set => Cfg.RandomSeed = value; }
		public float safeCollisionEventSize => 0;

		public void Play() => Play(true);
		public void Play(bool withChildren)
		{
			var rt = Rt;
			if (rt.Playing) return;
			rt.Playing = true; rt.T = 0f; rt.EmitAcc = 0f; rt.ResetBursts(); isPaused = false;
			if (Cfg.Prewarm && Cfg.Looping)
			{
				// prewarm: run one full cycle before the first frame is drawn (Unity skips startDelay here)
				float step = 1f / 30f;
				for (float s = 0f; s < Cfg.Duration; s += step) StepSim(step);
				rt.T = 0f; rt.ResetBursts();
			}
		}
		public void Stop() => Stop(true);
		public void Stop(bool withChildren) { Rt.Playing = false; Rt.EmitAcc = 0f; }
		public void Pause() => Pause(true);
		public void Pause(bool withChildren) { isPaused = true; }
		public void Clear() => Clear(true);
		public void Clear(bool withChildren) { Rt.Parts.Clear(); }

		public void Emit(int count) { for (int i = 0; i < count; i++) SpawnFromShape(NormalizedEmitterTime()); }
		public void Emit(Particle particle) => AddManual(particle.position, particle.velocity, particle.size, particle.lifetime, particle.color, particle.rotation, particle.angularVelocity);
		public void Emit(Vector3 position, Vector3 velocity, float size, float lifetime, Color32 color) => AddManual(position, velocity, size, lifetime, color, 0f, 0f);

		public int GetParticles(Particle[] particles)
		{
			var rt = Rt; int n = Math.Min(particles.Length, rt.Parts.Count);
			for (int i = 0; i < n; i++) particles[i] = ToParticle(rt.Parts[i]);
			return n;
		}
		public void SetParticles(Particle[] particles, int size)
		{
			var rt = Rt; rt.Parts.Clear();
			for (int i = 0; i < size && i < particles.Length; i++) { var p = particles[i]; AddManual(p.position, p.velocity, p.size, p.lifetime, p.color, p.rotation, p.angularVelocity); }
		}
		public bool IsAlive() => Rt.Playing || Rt.Parts.Count > 0;
		public bool IsAlive(bool withChildren) => IsAlive();
		public void Simulate(float t, bool withChildren = true, bool restart = true)
		{
			var rt = Rt;
			if (restart) { rt.Parts.Clear(); rt.T = 0f; rt.ResetBursts(); }
			for (float s = 0f; s < t; s += 1f / 30f) StepSim(Math.Min(1f / 30f, t - s));
		}

		// --- internal: driven once per frame from UnityRuntime (after Animation, before LateUpdate scripts)
		internal static void TickAll(float dt)
		{
			s_RaycastsLeft = Math.Max(0, QualitySettings.particleRaycastBudget);   // per frame, like Unity
			for (int i = s_All.Count - 1; i >= 0; i--)
			{
				var ps = s_All[i];
				if (ps.m_Destroyed || ps.gameObject == null || ps.gameObject.m_Destroyed) { ps.Retire(); s_All.RemoveAt(i); continue; }
				if (ps.gameObject.m_IsPrefabAsset) continue;
				if (!ps.gameObject.activeInHierarchy) { ps.Rt.Hide(); continue; }
				if (!ps.m_Started) { ps.m_Started = true; if (ps.Cfg.PlayOnAwake) ps.Play(); }
				if (ps.isPaused) { ps.Rt.Hide(); continue; }
				ps.StepSim(dt * ps.Cfg.Speed);
				ps.Draw();
			}
		}

		internal void LoadData(JsonElement d)
		{
			var c = new PsConfig();
			c.Duration = (float)PsJson.D(d, "lengthInSec", 5); c.StartDelay = (float)PsJson.D(d, "startDelay");
			c.Speed = (float)PsJson.D(d, "speed", 1); c.RandomSeed = (uint)PsJson.D(d, "randomSeed");
			c.Looping = PsJson.B(d, "looping"); c.Prewarm = PsJson.B(d, "prewarm"); c.PlayOnAwake = PsJson.B(d, "playOnAwake");
			c.LocalSpace = PsJson.B(d, "moveWithTransform");   // Unity 4 "Move With Transform": particles move with the emitter

			var ini = d.GetProperty("InitialModule");
			c.StartLifetime = PsJson.Curve(ini.GetProperty("startLifetime")); c.StartSpeed = PsJson.Curve(ini.GetProperty("startSpeed"));
			c.StartSize = PsJson.Curve(ini.GetProperty("startSize")); c.StartRotation = PsJson.Curve(ini.GetProperty("startRotation"));
			c.StartColor = PsJson.ColorRange(ini.GetProperty("startColor"));
			c.GravityModifier = (float)PsJson.D(ini, "gravityModifier"); c.InheritVelocity = (float)PsJson.D(ini, "inheritVelocity");
			c.MaxParticles = (int)PsJson.D(ini, "maxNumParticles", 1000);

			var sh = d.GetProperty("ShapeModule");
			c.ShapeOn = PsJson.B(sh, "enabled"); c.ShapeType = (int)PsJson.D(sh, "type"); c.Radius = (float)PsJson.D(sh, "radius", 1);
			c.Angle = (float)PsJson.D(sh, "angle", 25); c.Box = new Vector3((float)PsJson.D(sh, "boxX", 1), (float)PsJson.D(sh, "boxY", 1), (float)PsJson.D(sh, "boxZ", 1));
			c.RandomDir = PsJson.B(sh, "randomDirection");

			var em = d.GetProperty("EmissionModule");
			c.EmissionOn = PsJson.B(em, "enabled"); c.EmissionByTime = PsJson.D(em, "m_Type") == 0; c.Rate = PsJson.Curve(em.GetProperty("rate"));
			c.BurstCount = (int)PsJson.D(em, "m_BurstCount");
			for (int i = 0; i < 4; i++) { c.BurstTime[i] = (float)PsJson.D(em, "time" + i); c.BurstN[i] = (int)PsJson.D(em, "cnt" + i); }

			var sz = d.GetProperty("SizeModule");
			c.SizeOn = PsJson.B(sz, "enabled"); c.SizeOverLife = PsJson.Curve(sz.GetProperty("curve"));
			var ro = d.GetProperty("RotationModule");
			c.RotOn = PsJson.B(ro, "enabled"); c.RotOverLife = PsJson.Curve(ro.GetProperty("curve"));
			var co = d.GetProperty("ColorModule");
			c.ColorOn = PsJson.B(co, "enabled"); c.ColorOverLife = PsJson.ColorRange(co.GetProperty("gradient"));

			var uv = d.GetProperty("UVModule");
			c.UvOn = PsJson.B(uv, "enabled"); c.Frame = PsJson.Curve(uv.GetProperty("frameOverTime"));
			c.TilesX = Math.Max(1, (int)PsJson.D(uv, "tilesX", 1)); c.TilesY = Math.Max(1, (int)PsJson.D(uv, "tilesY", 1));
			c.AnimType = (int)PsJson.D(uv, "animationType"); c.RowIndex = (int)PsJson.D(uv, "rowIndex"); c.Cycles = (float)PsJson.D(uv, "cycles", 1);
			c.RandomRow = PsJson.B(uv, "randomRow");

			var vel = d.GetProperty("VelocityModule");
			c.VelOn = PsJson.B(vel, "enabled"); c.VelWorld = PsJson.B(vel, "inWorldSpace");
			c.Vel = new[] { PsJson.Curve(vel.GetProperty("x")), PsJson.Curve(vel.GetProperty("y")), PsJson.Curve(vel.GetProperty("z")) };
			var fo = d.GetProperty("ForceModule");
			c.ForceOn = PsJson.B(fo, "enabled"); c.ForceWorld = PsJson.B(fo, "inWorldSpace");
			c.Force = new[] { PsJson.Curve(fo.GetProperty("x")), PsJson.Curve(fo.GetProperty("y")), PsJson.Curve(fo.GetProperty("z")) };
			var cl = d.GetProperty("ClampVelocityModule");
			c.ClampOn = PsJson.B(cl, "enabled"); c.ClampWorld = PsJson.B(cl, "inWorldSpace"); c.ClampMag = PsJson.Curve(cl.GetProperty("magnitude"));
			c.ClampDampen = (float)PsJson.D(cl, "dampen");

			var sbs = d.GetProperty("SizeBySpeedModule");
			c.SizeBySpeedOn = PsJson.B(sbs, "enabled"); c.SizeBySpeed = PsJson.Curve(sbs.GetProperty("curve"));
			c.SpeedMin = (float)PsJson.D(sbs.GetProperty("range"), "x"); c.SpeedMax = (float)PsJson.D(sbs.GetProperty("range"), "y");
			var rbs = d.GetProperty("RotationBySpeedModule");
			c.RotBySpeedOn = PsJson.B(rbs, "enabled"); c.RotBySpeed = PsJson.Curve(rbs.GetProperty("curve"));
			var cbs = d.GetProperty("ColorBySpeedModule");
			c.ColorBySpeedOn = PsJson.B(cbs, "enabled"); c.ColorBySpeed = PsJson.ColorRange(cbs.GetProperty("gradient"));
			if (d.TryGetProperty("CollisionModule", out var clm))
			{
				c.CollOn = PsJson.B(clm, "enabled"); c.CollType = (int)PsJson.D(clm, "type");
				c.CollDampen = (float)PsJson.D(clm, "dampen"); c.CollBounce = (float)PsJson.D(clm, "bounce");
				c.CollEnergyLoss = (float)PsJson.D(clm, "energyLossOnCollision"); c.CollMinKillSpeed = (float)PsJson.D(clm, "minKillSpeed");
				c.CollRadius = (float)PsJson.D(clm, "particleRadius", 0.01);
				if (clm.TryGetProperty("collidesWith", out var cw) && cw.TryGetProperty("m_Bits", out var bits) && bits.ValueKind == JsonValueKind.Number) c.CollMask = unchecked((int)(uint)bits.GetInt64());   // m_Bits is serialized unsigned (e.g. 4294967295 = Everything)
			}
			if (c.SpeedMin == 0 && c.SpeedMax == 0) c.SpeedMax = 1f;
			m_Cfg = c; m_CfgOwner = this;
		}

		// --- simulation (runs in the emitter's frame, see PsConfig.LocalSpace)
		float NormalizedEmitterTime()
		{
			var c = Cfg; if (c.Duration <= 0f) return 0f;
			float el = Math.Max(0f, Rt.T - c.StartDelay);
			return (c.Looping ? el % c.Duration : Math.Min(el, c.Duration)) / c.Duration;
		}

		void StepSim(float dt)
		{
			var c = Cfg; var rt = Rt;
			if (dt <= 0f) return;
			Vector3 pos = transform.position;
			rt.EmitterVel = (pos - rt.LastPos) / dt; rt.LastPos = pos;

			if (rt.Playing)
			{
				float prevEl = Math.Max(0f, rt.T - c.StartDelay);
				rt.T += dt;
				float el = rt.T - c.StartDelay;
				if (el >= 0f)
				{
					float dur = Math.Max(c.Duration, 1e-4f);
					if (!c.Looping && el >= dur) { rt.Playing = false; }
					float cur = c.Looping ? el % dur : Math.Min(el, dur);
					float prv = c.Looping ? prevEl % dur : Math.Min(prevEl, dur);
					if (c.EmissionOn && c.EmissionByTime && rt.Playing)
					{
						float tn = cur / dur;
						rt.EmitAcc += c.Rate.Eval(tn, rt.Rng.NextFloat()) * dt;
						while (rt.EmitAcc >= 1f) { rt.EmitAcc -= 1f; if (rt.Parts.Count < c.MaxParticles) SpawnFromShape(tn); }
					}
					if (c.EmissionOn)
						for (int i = 0; i < c.BurstCount && i < 4; i++)
						{
							if (rt.BurstDone[i]) continue;
							float bt = c.BurstTime[i];
							bool fire = c.Looping && cur < prv ? (bt >= prv || bt < cur) : (bt >= prv && bt < cur);
							if (!fire) continue;
							rt.BurstDone[i] = true;
							for (int k = 0; k < c.BurstN[i]; k++) if (rt.Parts.Count < c.MaxParticles) SpawnFromShape(cur / dur);
						}
					if (c.Looping && cur < prv) rt.ResetBursts();
				}
			}

			for (int i = rt.Parts.Count - 1; i >= 0; i--)
			{
				var p = rt.Parts[i];
				p.Age += dt;
				if (p.Age >= p.Life) { rt.Parts[i] = rt.Parts[rt.Parts.Count - 1]; rt.Parts.RemoveAt(rt.Parts.Count - 1); continue; }
				float tn = p.Life > 0f ? p.Age / p.Life : 1f;
				Vector3 g = c.LocalSpace ? ToLocalDir(Physics.gravity) : Physics.gravity;
				p.Vel += g * (c.GravityModifier * dt);
				Vector3 prevPos = p.Pos;
				if (c.VelOn)
				{
					Vector3 v = VecCurve(c.Vel, tn, p, c.VelWorld);
					p.Pos += (p.Vel + v) * dt;
				}
				else p.Pos += p.Vel * dt;
				if (c.CollOn && c.CollType == 1) Collide(ref p, prevPos, c);
				if (c.ForceOn) p.Vel += VecCurve(c.Force, tn, p, c.ForceWorld) * dt;
				if (c.ClampOn)
				{
					float sp = p.Vel.magnitude, m = c.ClampMag.Eval(tn, p.R3);
					if (sp > m && m > 0f) p.Vel = p.Vel.normalized * (m + (sp - m) * (1f - c.ClampDampen));
				}
				float angVel = c.RotOn ? c.RotOverLife.Eval(tn, p.R1) : 0f;
				if (c.RotBySpeedOn) angVel += c.RotBySpeed.Eval(SpeedNorm(c, p.Vel.magnitude), p.R1);
				p.Rot += (angVel + p.ExtraAngVel) * dt;
			}
		}

		static float SpeedNorm(PsConfig c, float speed) => Mathf.InverseLerp(c.SpeedMin, c.SpeedMax, speed);

		Vector3 VecCurve(PsCurve[] cs, float tn, PsPart p, bool worldFlag)
		{
			var c = Cfg;
			Vector3 v = new Vector3(cs[0].Eval(tn, p.R3), cs[1].Eval(tn, Frac(p.R3 * 7.13f + 0.31f)), cs[2].Eval(tn, Frac(p.R3 * 3.71f + 0.67f)));
			if (c.LocalSpace && worldFlag) return ToLocalDir(v);
			if (!c.LocalSpace && !worldFlag) return transform.TransformDirection(v);
			return v;
		}
		static float Frac(float x) => x - (float)Math.Floor(x);

		Vector3 ToLocalDir(Vector3 worldDir) => Quaternion.Inverse(transform.rotation) * worldDir;

		void SpawnFromShape(float tn)
		{
			var c = Cfg; var rt = Rt;
			var part = new PsPart();
			part.R0 = rt.Rng.NextFloat(); part.R1 = rt.Rng.NextFloat(); part.R2 = rt.Rng.NextFloat(); part.R3 = rt.Rng.NextFloat();
			part.Life = Math.Max(1e-4f, c.StartLifetime.Eval(tn, rt.Rng.NextFloat()));
			float speed = c.StartSpeed.Eval(tn, rt.Rng.NextFloat());
			part.StartSize = c.StartSize.Eval(tn, rt.Rng.NextFloat());
			part.Rot = c.StartRotation.Eval(tn, rt.Rng.NextFloat());
			part.StartColor = c.StartColor.Eval(tn, rt.Rng.NextFloat());
			Shape(rt.Rng, out var lp, out var ld);
			if (c.LocalSpace) { part.Pos = lp; part.Vel = ld * speed; }
			else { part.Pos = transform.TransformPoint(lp); part.Vel = transform.TransformDirection(ld) * speed; }
			part.Vel += (c.LocalSpace ? ToLocalDir(rt.EmitterVel) : rt.EmitterVel) * c.InheritVelocity;
			rt.Parts.Add(part);
		}

		void Shape(PsRng rng, out Vector3 pos, out Vector3 dir)
		{
			var c = Cfg;
			if (!c.ShapeOn) { pos = Vector3.zero; dir = Vector3.up; }
			else if (c.ShapeType == 4)   // cone: disk of radius Radius at the origin, opening along +Y with half-angle Angle
			{
				float a = rng.NextFloat() * Mathf.PI * 2f, rr = c.Radius * Mathf.Sqrt(rng.NextFloat());
				pos = new Vector3(rr * Mathf.Cos(a), 0f, rr * Mathf.Sin(a));
				float th = c.Angle * Mathf.Deg2Rad * rng.NextFloat(), ph = rng.NextFloat() * Mathf.PI * 2f;
				dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
			}
			else if (c.ShapeType == 5)   // box: centred, full size boxX/boxY/boxZ, emits along +Y
			{
				pos = new Vector3((rng.NextFloat() - 0.5f) * c.Box.x, (rng.NextFloat() - 0.5f) * c.Box.y, (rng.NextFloat() - 0.5f) * c.Box.z);
				dir = Vector3.up;
			}
			else                          // sphere: uniform in the volume, outward direction
			{
				var u = rng.UnitVector();
				pos = u * (c.Radius * Mathf.Pow(rng.NextFloat(), 1f / 3f));
				dir = pos.sqrMagnitude > 1e-12f ? pos.normalized : u;
			}
			if (c.RandomDir) dir = rng.UnitVector();
		}

		void AddManual(Vector3 position, Vector3 velocity, float size, float lifetime, Color32 color, float rot, float angVel)
		{
			var c = Cfg; var rt = Rt;
			var part = new PsPart { R0 = rt.Rng.NextFloat(), R1 = rt.Rng.NextFloat(), R2 = rt.Rng.NextFloat(), R3 = rt.Rng.NextFloat() };
			part.Pos = c.LocalSpace ? transform.InverseTransformPoint(position) : position;
			part.Vel = c.LocalSpace ? ToLocalDir(velocity) : velocity;
			part.Life = Math.Max(1e-4f, lifetime); part.StartSize = size; part.Rot = rot; part.ExtraAngVel = angVel;
			part.StartColor = new Color(color.r / 255f, color.g / 255f, color.b / 255f, color.a / 255f);
			rt.Parts.Add(part);
		}

		Particle ToParticle(PsPart p)
		{
			var c = Cfg;
			Vector3 wp = c.LocalSpace ? transform.TransformPoint(p.Pos) : p.Pos;
			Vector3 wv = c.LocalSpace ? transform.TransformDirection(p.Vel) : p.Vel;
			var col = p.StartColor;
			return new Particle { position = wp, velocity = wv, lifetime = p.Life - p.Age, startLifetime = p.Life, size = p.StartSize, rotation = p.Rot, angularVelocity = p.ExtraAngVel,
				color = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(col.a * 255f)) };
		}

		void Retire() { m_Rt?.Dispose(); }

		/// Unity draws billboards per rendering camera. CW's overlay cameras (hands/weapon/optic) see only their own layers, so
		/// a system is oriented to the first active camera whose culling mask contains its layer (falling back to Camera.main);
		/// a system seen by several cameras at once is oriented to that one camera only.
		static Camera CameraFor(ParticleSystem ps)
		{
			int layer = ps.gameObject.layer;
			Camera best = null;
			foreach (var c in Camera.allCameras)
			{
				if ((c.cullingMask & (1 << layer)) == 0) continue;
				if (c.targetTexture != null) continue;   // reflection/RT cameras don't drive billboarding
				if (best == null || c.depth > best.depth) best = c;
			}
			return best ?? Camera.main;
		}

		// --- collision module (World): the particle's motion this step as a swept sphere against the physics world, budgeted
		// by QualitySettings.particleRaycastBudget like Unity. Unity's bounce/dampen/energy-loss combination is not documented
		// precisely, so this is the plain physical reading: v' = reflect(v, n) * (1 - energyLoss) * (1 - dampen) * (1 + bounce);
		// with the game's values (bounce 0, dampen 0, energy loss 1) a hit stops the particle at the surface, and a particle
		// whose speed on impact is below minKillSpeed is removed.
		internal static int s_RaycastsLeft = -1;
		void Collide(ref PsPart p, Vector3 prevPos, PsConfig c)
		{
			Vector3 d = p.Pos - prevPos; float travel = d.magnitude;
			if (travel < 1e-6f) return;
			if (s_RaycastsLeft < 0) s_RaycastsLeft = Math.Max(0, QualitySettings.particleRaycastBudget);
			if (s_RaycastsLeft == 0) return;
			s_RaycastsLeft--;
			float r = Math.Max(1e-4f, c.CollRadius);
			var mask = c.CollMask == 0 ? Physics.DefaultRaycastLayers : c.CollMask;
			if (!PhysicsBridge.CapsuleCast(prevPos, prevPos, r, d / travel, out var hit, travel, mask)) return;
			float speed = p.Vel.magnitude;
			p.Pos = hit.m_Point + hit.m_Normal * r;
			p.Vel = Vector3.Reflect(p.Vel, hit.m_Normal) * ((1f - c.CollEnergyLoss) * (1f - c.CollDampen) * (1f + c.CollBounce));
			if (speed < c.CollMinKillSpeed) p.Age = p.Life;   // Min Kill Speed
		}

		// --- drawing: CPU billboards in Unity space, mirrored once at the bridge (Transform.ToGodot)
		void Draw()
		{
			var rt = Rt;
			var rend = GetComponent<ParticleSystemRenderer>() as ParticleSystemRenderer;
			var cam = CameraFor(this);
			Material mat = rend != null && rend.m_Materials.Length > 0 ? rend.m_Materials[0] : null;
			bool meshMode = rend != null && rend.renderMode == ParticleSystemRenderer.RenderMode.Mesh;
			var pmesh = meshMode ? rend.m_Mesh?.m_Godot as G.ArrayMesh : null;
			bool show = rend != null && rend.m_Enabled && mat != null && cam != null && rt.Parts.Count > 0 && (!meshMode || (pmesh != null && pmesh.GetSurfaceCount() > 0));
			if (!show || !rend.isVisible) { rt.Hide(); return; }
			rt.EnsureNode(rend, mat);
			var c = Cfg;
			Vector3 camPos = cam.transform.position, camR = cam.transform.right, camU = cam.transform.up;
			Vector3 horizR = new Vector3(camR.x, 0f, camR.z); horizR = horizR.sqrMagnitude > 1e-10f ? horizR.normalized : Vector3.right;
			var verts = new List<G.Vector3>(); var cols = new List<G.Color>(); var uvs = new List<G.Vector2>(); var idx = new List<int>();
			List<G.Vector3> norms = null;
			if (meshMode)
			{
				// RenderMode.Mesh: each particle draws the renderer's mesh at its position, rotated by its (Z) rotation and
				// scaled by its size, coloured by the particle colour (baked in Godot space: a mirror in x makes the rotation
				// about z change sign).
				norms = new List<G.Vector3>();
				var src = pmesh.SurfaceGetArrays(0);
				var sv = src[(int)G.Mesh.ArrayType.Vertex].AsVector3Array();
				var sn = src[(int)G.Mesh.ArrayType.Normal].AsVector3Array();
				var suv = src[(int)G.Mesh.ArrayType.TexUV].AsVector2Array();
				var si = src[(int)G.Mesh.ArrayType.Index].AsInt32Array();
				var seq = si.Length == 0 ? Enumerable.Range(0, sv.Length).ToArray() : si;   // non-indexed mesh
				foreach (var p in rt.Parts)
				{
					float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
					float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
					Vector3 wp = c.LocalSpace ? transform.TransformPoint(p.Pos) : p.Pos;
					Color col = p.StartColor;
					if (c.ColorOn) col = Mul(col, c.ColorOverLife.Eval(tn, p.R2));
					var bp = new G.Basis(G.Vector3.Back, -p.Rot).Scaled(new G.Vector3(size, size, size));
					var gp = Transform.ToGodot(wp);
					int b = verts.Count;
					for (int k = 0; k < sv.Length; k++) { verts.Add(gp + bp * sv[k]); cols.Add(new G.Color(col.r, col.g, col.b, col.a)); }
					for (int k = 0; k < sn.Length; k++) norms.Add((bp * sn[k]).Normalized());
					for (int k = 0; k < suv.Length; k++) uvs.Add(suv[k]);
					for (int k = 0; k < seq.Length; k++) idx.Add(b + seq[k]);
				}
				rt.Upload(verts.ToArray(), norms?.Count == verts.Count ? norms.ToArray() : null, cols.ToArray(), uvs.ToArray(), idx.ToArray());
				rt.LogMeshMode(this, rend, pmesh, mat);
				return;
			}
			foreach (var p in rt.Parts)
			{
				float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
				float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
				Vector3 wp = c.LocalSpace ? transform.TransformPoint(p.Pos) : p.Pos;
				Vector3 wv = c.LocalSpace ? transform.TransformDirection(p.Vel) : p.Vel;
				float speed = wv.magnitude;
				if (c.SizeBySpeedOn) size *= c.SizeBySpeed.Eval(SpeedNorm(c, speed), p.R0);
				Color col = p.StartColor;
				if (c.ColorOn) col = Mul(col, c.ColorOverLife.Eval(tn, p.R2));
				if (c.ColorBySpeedOn) col = Mul(col, c.ColorBySpeed.Eval(SpeedNorm(c, speed), p.R2));
				var corners = new Vector3[4];
				float cs = Mathf.Cos(p.Rot), sn = Mathf.Sin(p.Rot);
				// corner offsets in (x, y) before rotation, bottom-left, bottom-right, top-right, top-left
				float[] ox = { -0.5f, 0.5f, 0.5f, -0.5f }, oy = { -0.5f, -0.5f, 0.5f, 0.5f };
				bool stretch = rend.renderMode == ParticleSystemRenderer.RenderMode.Stretch && speed > 1e-4f;
				for (int k = 0; k < 4; k++)
				{
					float x = ox[k], y = oy[k];
					if (rend.renderMode == ParticleSystemRenderer.RenderMode.HorizontalBillboard)
						corners[k] = wp + (new Vector3(cs, 0f, -sn) * x + new Vector3(sn, 0f, cs) * y) * size;
					else if (rend.renderMode == ParticleSystemRenderer.RenderMode.VerticalBillboard)
						corners[k] = wp + (horizR * (cs * x - sn * y) + Vector3.up * (sn * x + cs * y)) * size;
					else if (stretch)
					{
						Vector3 axis = wv / speed;
						float len = size * rend.lengthScale + speed * rend.velocityScale;
						Vector3 toCam = (camPos - wp); toCam = toCam.sqrMagnitude > 1e-10f ? toCam.normalized : -camU;
						Vector3 side = Vector3.Cross(axis, toCam); side = side.sqrMagnitude > 1e-10f ? side.normalized : camR;
						corners[k] = wp + axis * (y * len) + side * (x * size);
					}
					else corners[k] = wp + (camR * (cs * x - sn * y) + camU * (sn * x + cs * y)) * size;
				}
				// UV: tile rectangle from the UVModule (glTF convention: v grows downwards, the shader flips it)
				float u0 = 0f, u1 = 1f, v0 = 0f, v1 = 1f;
				if (c.UvOn) GetTile(c, p, tn, out u0, out v0, out u1, out v1);
				int b = verts.Count;
				for (int k = 0; k < 4; k++) verts.Add(Transform.ToGodot(corners[k]));
				cols.Add(new G.Color(col.r, col.g, col.b, col.a)); cols.Add(new G.Color(col.r, col.g, col.b, col.a));
				cols.Add(new G.Color(col.r, col.g, col.b, col.a)); cols.Add(new G.Color(col.r, col.g, col.b, col.a));
				uvs.Add(new G.Vector2(u0, v1)); uvs.Add(new G.Vector2(u1, v1)); uvs.Add(new G.Vector2(u1, v0)); uvs.Add(new G.Vector2(u0, v0));
				idx.Add(b); idx.Add(b + 1); idx.Add(b + 2); idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
			}
			rt.Upload(verts.ToArray(), null, cols.ToArray(), uvs.ToArray(), idx.ToArray());
			if (s_NearDebug && rt.Parts.Count > 0 && Time.realtimeSinceStartup - rt.LastNearLog > 1f && (rt.LastNearLog = Time.realtimeSinceStartup) > 0f)
			{
				var p0 = rt.Parts[0]; Vector3 w0 = c.LocalSpace ? transform.TransformPoint(p0.Pos) : p0.Pos;
				float d = (w0 - camPos).magnitude;
				if (d < 40f) G.GD.Print($"[shuriken-near] '{name}' (parent '{transform.parent?.name}') n={rt.Parts.Count} d={d:F2} startSize={p0.StartSize:F3} col={p0.StartColor} shader={mat.shader?.m_Name} layer={gameObject.layer} lossyScale={transform.lossyScale}");
			}
			if (CW.CWBoot.DebugMode && !rt.Logged)
			{
				rt.Logged = true; int onScreen = 0;
				foreach (var p in rt.Parts) { var sp = cam.WorldToViewportPoint(c.LocalSpace ? transform.TransformPoint(p.Pos) : p.Pos); if (sp.z > 0 && sp.x >= 0 && sp.x <= 1 && sp.y >= 0 && sp.y <= 1) onScreen++; }
				Debug.Log($"[shuriken] '{name}' drawn: {rt.Parts.Count} particles ({onScreen} inside the view), mode {rend.renderMode}, local {c.LocalSpace}, shader {mat.shader?.m_Name}");
			}
		}

		static readonly bool s_NearDebug = System.Environment.GetEnvironmentVariable("CW_PS_NEAR") == "1";
		static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);

		static void GetTile(PsConfig c, PsPart p, float tn, out float u0, out float v0, out float u1, out float v1)
		{
			int total = c.AnimType == 0 ? c.TilesX * c.TilesY : c.TilesX;
			float f = c.Frame.Eval(tn, p.R3) * c.Cycles * total;
			int idx = (int)Math.Floor(f);
			idx = ((idx % total) + total) % total;
			int col, row;
			if (c.AnimType == 0) { col = idx % c.TilesX; row = idx / c.TilesX; }
			else { col = idx; row = c.RandomRow ? Math.Min(c.TilesY - 1, (int)(p.R1 * c.TilesY)) : Math.Min(c.TilesY - 1, c.RowIndex); }
			u0 = col / (float)c.TilesX; u1 = (col + 1) / (float)c.TilesX;
			v0 = row / (float)c.TilesY; v1 = (row + 1) / (float)c.TilesY;
		}
	}

	/// Per-instance runtime state. Owned by one ParticleSystem; clones create their own.
	internal sealed class PsRuntime
	{
		public readonly ParticleSystem Owner;
		public readonly List<PsPart> Parts = new();
		public float T, EmitAcc;
		public bool Playing, Logged; public float LastNearLog;
		public readonly bool[] BurstDone = new bool[4];
		public Vector3 LastPos, EmitterVel;
		public readonly PsRng Rng;
		G.MeshInstance3D m_Node;
		G.ArrayMesh m_Mesh;
		Material m_MatSrc; G.Material m_GMat;

		public PsRuntime(ParticleSystem owner) { Owner = owner; Rng = new PsRng(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(owner) ^ unchecked((int)owner.randomSeed * 7919)); LastPos = owner.transform.position; }
		public void ResetBursts() { Array.Clear(BurstDone); }

		public void EnsureNode(ParticleSystemRenderer rend, Material mat)
		{
			if (m_Node == null || !G.GodotObject.IsInstanceValid(m_Node))
			{
				m_Node = new G.MeshInstance3D { Name = "ShurikenParticles" };
				m_Mesh = new G.ArrayMesh();
				m_Node.Mesh = m_Mesh;
				UnityRuntime.WorldRoot.AddChild(m_Node);
			}
			if (m_MatSrc != mat || m_GMat == null)
			{
				m_MatSrc = mat;
				m_GMat = SceneVisuals.GodotMaterial(mat, rend, null);
				m_Node.MaterialOverride = m_GMat;
			}
			rend.m_Godot = m_Node;
			RenderLayers.Apply(rend);
			m_Node.Visible = true;
		}

		public void Hide() { if (m_Node != null && G.GodotObject.IsInstanceValid(m_Node)) m_Node.Visible = false; }

		public void Upload(G.Vector3[] verts, G.Vector3[] norms, G.Color[] cols, G.Vector2[] uvs, int[] idx)
		{
			if (m_Node == null || !G.GodotObject.IsInstanceValid(m_Node)) return;
			m_Mesh.ClearSurfaces();
			if (verts.Length == 0) { m_Node.Visible = false; return; }
			var arr = new Godot.Collections.Array();
			arr.Resize((int)G.Mesh.ArrayType.Max);
			arr[(int)G.Mesh.ArrayType.Vertex] = verts;
			if (norms != null) arr[(int)G.Mesh.ArrayType.Normal] = norms;
			arr[(int)G.Mesh.ArrayType.Color] = cols;
			arr[(int)G.Mesh.ArrayType.TexUV] = uvs;
			arr[(int)G.Mesh.ArrayType.Index] = idx;
			m_Mesh.AddSurfaceFromArrays(G.Mesh.PrimitiveType.Triangles, arr);
			m_Node.Visible = true;
		}
		public void LogMeshMode(ParticleSystem ps, ParticleSystemRenderer rend, G.ArrayMesh mesh, Material mat)
		{
			if (Logged || !CW.CWBoot.DebugMode) return;
			Logged = true;
			Debug.Log($"[shuriken] '{ps.name}' drawn in Mesh mode: {Parts.Count} particles, mesh '{rend.m_Mesh?.name}' ({mesh.GetSurfaceCount()} surfaces), shader {mat.shader?.m_Name}");
		}

		public void Dispose() { if (m_Node != null && G.GodotObject.IsInstanceValid(m_Node)) m_Node.QueueFree(); m_Node = null; }
	}

	internal sealed class PsRng
	{
		readonly System.Random m_R;
		public PsRng(int seed) { m_R = new System.Random(seed); }
		public float NextFloat() => (float)m_R.NextDouble();
		public Vector3 UnitVector()
		{
			float z = NextFloat() * 2f - 1f, a = NextFloat() * Mathf.PI * 2f, r = Mathf.Sqrt(Math.Max(0f, 1f - z * z));
			return new Vector3(r * Mathf.Cos(a), z, r * Mathf.Sin(a));
		}
	}

	/// JSON helpers for the serialized data (names as in data/unity/*.json).
	internal static class PsJson
	{
		public static double D(JsonElement e, string k, double def = 0)
			=> e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : def;
		public static bool B(JsonElement e, string k) => D(e, k) != 0;

		static AnimationCurve Keys(JsonElement e, string k)
		{
			if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(k, out var c) || !c.TryGetProperty("m_Curve", out var arr)) return new AnimationCurve(new Keyframe(0f, 0f));
			var list = arr.EnumerateArray().Select(kf => new Keyframe((float)D(kf, "time"), (float)D(kf, "value"), (float)D(kf, "inSlope"), (float)D(kf, "outSlope"))).ToArray();
			return list.Length == 0 ? new AnimationCurve(new Keyframe(0f, 0f)) : new AnimationCurve(list);
		}

		public static PsCurve Curve(JsonElement e) => new PsCurve
		{
			State = (int)D(e, "minMaxState"), Scalar = (float)D(e, "scalar", 1),
			Min = Keys(e, "minCurve"), Max = Keys(e, "maxCurve"),
		};

		static Color Rgba(uint v) => new Color((v & 0xff) / 255f, ((v >> 8) & 0xff) / 255f, ((v >> 16) & 0xff) / 255f, ((v >> 24) & 0xff) / 255f);
		static Color Rgba(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var c) ? Rgba((uint)D(c, "rgba")) : Color.white;

		static PsGradient Gradient(JsonElement g)
		{
			var r = new PsGradient();
			for (int i = 0; i < 8; i++)
			{
				r.Key[i] = Rgba(g, "key" + i);
				r.CTime[i] = (float)D(g, "ctime" + i) / 65535f;
				r.ATime[i] = (float)D(g, "atime" + i) / 65535f;
			}
			r.NColor = (int)D(g, "m_NumColorKeys"); r.NAlpha = (int)D(g, "m_NumAlphaKeys");
			return r;
		}

		public static PsColorRange ColorRange(JsonElement e) => new PsColorRange
		{
			State = (int)D(e, "minMaxState"),
			MinC = Rgba(e, "minColor"), MaxC = Rgba(e, "maxColor"),
			MinG = e.TryGetProperty("minGradient", out var mg) ? Gradient(mg) : null,
			MaxG = e.TryGetProperty("maxGradient", out var xg) ? Gradient(xg) : null,
		};
	}
}
