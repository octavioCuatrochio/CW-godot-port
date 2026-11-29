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
		public Vector3 SubLast; public float SubAcc; public bool SubStarted;   // birth sub-emitter: last game-world position, emission accumulator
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
		internal void LoadData(JVal d)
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
		public static double D(JVal e, string k, double def = 0)
			=> e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : def;
		public static bool B(JVal e, string k) => D(e, k) != 0;

		static AnimationCurve Keys(JVal e, string k)
		{
			if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(k, out var c) || !c.TryGetProperty("m_Curve", out var arr)) return new AnimationCurve(new Keyframe(0f, 0f));
			var list = arr.EnumerateArray().Select(kf => new Keyframe((float)D(kf, "time"), (float)D(kf, "value"), (float)D(kf, "inSlope"), (float)D(kf, "outSlope"))).ToArray();
			return list.Length == 0 ? new AnimationCurve(new Keyframe(0f, 0f)) : new AnimationCurve(list);
		}

		public static PsCurve Curve(JVal e) => new PsCurve
		{
			State = (int)D(e, "minMaxState"), Scalar = (float)D(e, "scalar", 1),
			Min = Keys(e, "minCurve"), Max = Keys(e, "maxCurve"),
		};

		static Color Rgba(uint v) => new Color((v & 0xff) / 255f, ((v >> 8) & 0xff) / 255f, ((v >> 16) & 0xff) / 255f, ((v >> 24) & 0xff) / 255f);
		static Color Rgba(JVal e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var c) ? Rgba((uint)D(c, "rgba")) : Color.white;

		static PsGradient Gradient(JVal g)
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

		public static PsColorRange ColorRange(JVal e) => new PsColorRange
		{
			State = (int)D(e, "minMaxState"),
			MinC = Rgba(e, "minColor"), MaxC = Rgba(e, "maxColor"),
			MinG = e.TryGetProperty("minGradient", out var mg) ? Gradient(mg) : null,
			MaxG = e.TryGetProperty("maxGradient", out var xg) ? Gradient(xg) : null,
		};
	}
}
