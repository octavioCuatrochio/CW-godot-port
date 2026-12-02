using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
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
		// SubModule (Unity 4 sub-emitters): systems that emit at the birth (following the particle), collision or death of
		// this system's particles. A system used as a sub-emitter does not emit on its own (Unity drives it from the events).
		internal ParticleSystem m_SubBirth, m_SubBirth1, m_SubCollision, m_SubCollision1, m_SubDeath, m_SubDeath1;
		internal bool m_IsSubEmitter;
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

		// The CPU simulation runs in Unity space (its module data is Unity data); the game and the scene are in Godot space
		// (REWRITE 4.1b-2), so the transform it reads and the particles it takes or hands out cross the mirror here.
		Vector3 UPos => CW.Port.UnitySpace.Point(transform.position);
		Quaternion URot => CW.Port.UnitySpace.Rotation(transform.rotation);
		Vector3 UTransformPoint(Vector3 p) => CW.Port.UnitySpace.Point(transform.TransformPoint(CW.Port.UnitySpace.Point(p)));
		Vector3 UTransformDirection(Vector3 d) => CW.Port.UnitySpace.Point(transform.TransformDirection(CW.Port.UnitySpace.Point(d)));
		Vector3 UInverseTransformPoint(Vector3 p) => CW.Port.UnitySpace.Point(transform.InverseTransformPoint(CW.Port.UnitySpace.Point(p)));
		public void Emit(int count) { for (int i = 0; i < count; i++) SpawnFromShape(NormalizedEmitterTime()); }
		public void Emit(Particle particle) => AddManual(CW.Port.UnitySpace.Point(particle.position), CW.Port.UnitySpace.Point(particle.velocity), particle.size, particle.lifetime, particle.color, particle.rotation, particle.angularVelocity);
		public void Emit(Vector3 position, Vector3 velocity, float size, float lifetime, Color32 color) => AddManual(CW.Port.UnitySpace.Point(position), CW.Port.UnitySpace.Point(velocity), size, lifetime, color, 0f, 0f);

		public int GetParticles(Particle[] particles)
		{
			var rt = Rt; int n = Math.Min(particles.Length, rt.Parts.Count);
			for (int i = 0; i < n; i++) particles[i] = ToParticle(rt.Parts[i]);
			return n;
		}
		public void SetParticles(Particle[] particles, int size)
		{
			var rt = Rt; rt.Parts.Clear();
			for (int i = 0; i < size && i < particles.Length; i++) { var p = particles[i]; AddManual(CW.Port.UnitySpace.Point(p.position), CW.Port.UnitySpace.Point(p.velocity), p.size, p.lifetime, p.color, p.rotation, p.angularVelocity); }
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
				if (CW.CWBoot.Dedicated) continue;   // HOTSPOTS S06: simulated (state, isPlaying, lifetimes as before), never drawn
				if (ps.DrawPrepare() is { } d) s_Draws.Add(d);
			}
			// REWRITE.md: the vertex arrays on the job threads, then the uploads in TickAll's order
			if (s_Draws.Count > 0)
			{
				Jobs.Run(s_Draws.Count, s_Build);
				if (s_Verify) foreach (var d in s_Draws) VerifyDraw(d);
				foreach (var d in s_Draws) { try { d.ps.DrawFinish(d); } catch (Exception ex) { CW.Port.Log.Exception(ex); } }
				s_Draws.Clear();
			}
		}
		static readonly List<DrawItem> s_Draws = new();
		// CW_JOBS_VERIFY=1: every job-built vertex buffer is built again here and compared bit for bit
		static readonly bool s_Verify = System.Environment.GetEnvironmentVariable("CW_JOBS_VERIFY") == "1";
		internal static long VerifiedVerts, VerifyMismatch;
		static void VerifyDraw(DrawItem d)
		{
			var v = d.verts.ToArray(); var n = d.norms.ToArray(); var c = d.cols.ToArray(); var u = d.uvs.ToArray(); var ix = d.idx.ToArray();
			d.verts.Clear(); d.norms.Clear(); d.cols.Clear(); d.uvs.Clear(); d.idx.Clear();
			bool was = Jobs.InJob; Jobs.InJob = true; try { DrawBuild(d); } finally { Jobs.InJob = was; }
			static bool Same<T>(T[] a, List<T> b) where T : unmanaged => System.MemoryExtensions.SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes<T>(a), System.Runtime.InteropServices.MemoryMarshal.AsBytes<T>(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(b)));
			VerifiedVerts += v.Length;
			if (!(Same(v, d.verts) && Same(n, d.norms) && Same(c, d.cols) && Same(u, d.uvs) && Same(ix, d.idx)) && VerifyMismatch++ < 20)
				CW.Port.Log.Warning($"[jobs-verify] particle vertices differ: {d.ps.name}");
		}
		static readonly Action<int> s_Build = i => DrawBuild(s_Draws[i]);

		internal void LoadData(JVal d)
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
			Vector3 pos = UPos;
			rt.EmitterVel = (pos - rt.LastPos) / dt; rt.LastPos = pos;

			if (rt.Playing && !m_IsSubEmitter)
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
				if (p.Age >= p.Life)
				{
					if (m_SubDeath != null || m_SubDeath1 != null) { var w = GameWorld(p.Pos); SubEvent(m_SubDeath, w); SubEvent(m_SubDeath1, w); }
					rt.Parts[i] = rt.Parts[rt.Parts.Count - 1]; rt.Parts.RemoveAt(rt.Parts.Count - 1); continue;
				}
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
				if (m_SubBirth != null || m_SubBirth1 != null) { BirthTrail(m_SubBirth, p, dt); BirthTrail(m_SubBirth1, p, dt); p.SubLast = GameWorld(p.Pos); p.SubStarted = true; }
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
			if (!c.LocalSpace && !worldFlag) return UTransformDirection(v);
			return v;
		}
		static float Frac(float x) => x - (float)Math.Floor(x);

		Vector3 ToLocalDir(Vector3 worldDir) => Quaternion.Inverse(URot) * worldDir;

		void SpawnFromShape(float tn) => SpawnFromShape(tn, null);
		/// originU: emit from this Unity-space world point instead of the emitter's own position (sub-emitter events)
		void SpawnFromShape(float tn, Vector3? originU)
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
			if (originU is { } o)
			{
				var wpos = o + URot * lp;   // the sub-emitter's shape at the event point, oriented like the sub-system
				part.Pos = c.LocalSpace ? UInverseTransformPoint(wpos) : wpos;
				part.Vel = (c.LocalSpace ? ld : UTransformDirection(ld)) * speed;
			}
			else if (c.LocalSpace) { part.Pos = lp; part.Vel = ld * speed; }
			else { part.Pos = UTransformPoint(lp); part.Vel = UTransformDirection(ld) * speed; }
			if (originU == null) part.Vel += (c.LocalSpace ? ToLocalDir(rt.EmitterVel) : rt.EmitterVel) * c.InheritVelocity;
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
			part.Pos = c.LocalSpace ? UInverseTransformPoint(position) : position;
			part.Vel = c.LocalSpace ? ToLocalDir(velocity) : velocity;
			part.Life = Math.Max(1e-4f, lifetime); part.StartSize = size; part.Rot = rot; part.ExtraAngVel = angVel;
			part.StartColor = new Color(color.r / 255f, color.g / 255f, color.b / 255f, color.a / 255f);
			rt.Parts.Add(part);
		}

		Particle ToParticle(PsPart p)
		{
			var c = Cfg;
			Vector3 wp = c.LocalSpace ? UTransformPoint(p.Pos) : p.Pos;
			Vector3 wv = c.LocalSpace ? UTransformDirection(p.Vel) : p.Vel;
			var col = p.StartColor;
			return new Particle { position = CW.Port.UnitySpace.Point(wp), velocity = CW.Port.UnitySpace.Point(wv), lifetime = p.Life - p.Age, startLifetime = p.Life, size = p.StartSize, rotation = p.Rot, angularVelocity = p.ExtraAngVel,
				color = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(col.a * 255f)) };
		}

		void Retire() { m_Rt?.Dispose(); }


		// --- collision module (World): the particle's motion this step as a swept sphere against the physics world, budgeted
		// by QualitySettings.particleRaycastBudget like Unity. Unity's bounce/dampen/energy-loss combination is not documented
		// precisely, so this is the plain physical reading: v' = reflect(v, n) * (1 - energyLoss) * (1 - dampen) * (1 + bounce);
		// with the game's values (bounce 0, dampen 0, energy loss 1) a hit stops the particle at the surface, and a particle
		// whose speed on impact is below minKillSpeed is removed.
		internal static int s_RaycastsLeft = -1;
		// ---- simulation space (Unity space, world or emitter-local) <-> game world space
		Vector3 GameWorld(Vector3 simPos) => Cfg.LocalSpace ? transform.TransformPoint(CW.Port.UnitySpace.Point(simPos)) : CW.Port.UnitySpace.Point(simPos);
		Vector3 SimPoint(Vector3 game) => Cfg.LocalSpace ? CW.Port.UnitySpace.Point(transform.InverseTransformPoint(game)) : CW.Port.UnitySpace.Point(game);
		Vector3 SimDirection(Vector3 game) => Cfg.LocalSpace ? CW.Port.UnitySpace.Point(transform.InverseTransformDirection(game)) : CW.Port.UnitySpace.Point(game);

		// ---- sub-emitters (Unity 4 SubModule). Collision/death: the sub-system emits its immediate bursts (time 0) at the event
		// point, from its own shape and initial values. Birth: the sub-system emits along the particle's path while it lives,
		// by distance (EmissionModule type Distance) or by time, plus its time-0 bursts where the particle is born.
		void SubEvent(ParticleSystem sub, Vector3 gameWorld)
		{
			if (sub == null || !sub || sub.gameObject == null || !sub.gameObject.activeInHierarchy) return;
			var sc = sub.Cfg; if (!sc.EmissionOn) return;
			int n = 0;
			for (int i = 0; i < sc.BurstCount && i < 4; i++) if (sc.BurstTime[i] <= 0f) n += sc.BurstN[i];
			var o = CW.Port.UnitySpace.Point(gameWorld);
			for (int k = 0; k < n && sub.Rt.Parts.Count < sc.MaxParticles; k++) sub.SpawnFromShape(0f, o);
		}
		void BirthTrail(ParticleSystem sub, PsPart p, float dt)
		{
			if (sub == null || !sub || sub.gameObject == null || !sub.gameObject.activeInHierarchy) return;
			var sc = sub.Cfg; if (!sc.EmissionOn) return;
			var now = GameWorld(p.Pos);
			if (!p.SubStarted) { SubEvent(sub, now); return; }   // birth: the immediate bursts
			float rate = sc.Rate.Eval(0f, sub.Rt.Rng.NextFloat());
			if (sc.EmissionByTime) p.SubAcc += rate * dt;
			else p.SubAcc += rate * (now - p.SubLast).magnitude;
			int n = (int)p.SubAcc; p.SubAcc -= n;
			for (int k = 0; k < n && sub.Rt.Parts.Count < sc.MaxParticles; k++)
			{
				float f = (k + 1f) / n;   // spread along this step's path
				sub.SpawnFromShape(0f, CW.Port.UnitySpace.Point(Vector3.Lerp(p.SubLast, now, f)));
			}
		}

		void Collide(ref PsPart p, Vector3 prevPos, PsConfig c)
		{
			Vector3 d = p.Pos - prevPos; float travel = d.magnitude;
			if (travel < 1e-6f) return;
			if (s_RaycastsLeft < 0) s_RaycastsLeft = Math.Max(0, QualitySettings.particleRaycastBudget);
			if (s_RaycastsLeft == 0) return;
			s_RaycastsLeft--;
			float r = Math.Max(1e-4f, c.CollRadius);
			var mask = c.CollMask == 0 ? Physics.DefaultRaycastLayers : c.CollMask;
			// the simulation is in Unity space (world, or the emitter's local frame); physics is in game space: cast there and
			// bring the hit back (before, the cast used the simulation's coordinates directly, i.e. x-mirrored since REWRITE 4.1b)
			Vector3 g0 = GameWorld(prevPos), g1 = GameWorld(p.Pos), gd = g1 - g0; float gt = gd.magnitude;
			if (gt < 1e-6f || !PhysicsBridge.CapsuleCast(g0, g0, r, gd / gt, out var hit, gt, mask)) return;
			var hitPos = hit.m_Point + hit.m_Normal * r;
			var nSim = SimDirection(hit.m_Normal);
			float speed = p.Vel.magnitude;
			p.Pos = SimPoint(hitPos);
			p.Vel = Vector3.Reflect(p.Vel, nSim) * ((1f - c.CollEnergyLoss) * (1f - c.CollDampen) * (1f + c.CollBounce));
			SubEvent(m_SubCollision, hitPos); SubEvent(m_SubCollision1, hitPos);
			if (speed < c.CollMinKillSpeed) p.Age = p.Life;   // Min Kill Speed
		}

	}
}
