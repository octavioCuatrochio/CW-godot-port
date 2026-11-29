// Frozen copy of the Unity-reference math (tag shim-checkpoint: UnityShim/Vectors.cs, Matrix.cs, Mathf.cs) in its own
// namespace, only for --cw-selftest "math": the native (Godot-backed) UnityEngine math is compared against it.
#pragma warning disable
using Time = CW.Port.GameTime;
using System;
using System.Globalization;
// UnityEngine compatibility layer for the decompiled Contract Wars code.
// Math types follow Unity's reference implementation (UnityCsReference) so game logic produces the same numbers.
// All of this runs in UNITY space (left-handed, +X right); conversion to Godot happens only in the scene bridge.


namespace CW.MathRef
{
	public static class Mathf
	{
		public const float PI = 3.14159274f;
		public const float Infinity = float.PositiveInfinity;
		public const float NegativeInfinity = float.NegativeInfinity;
		public const float Deg2Rad = PI * 2f / 360f;
		public const float Rad2Deg = 1f / Deg2Rad;
		public static readonly float Epsilon = float.Epsilon;

		public static float Sin(float f) => (float)Math.Sin(f);
		public static float Cos(float f) => (float)Math.Cos(f);
		public static float Tan(float f) => (float)Math.Tan(f);
		public static float Asin(float f) => (float)Math.Asin(f);
		public static float Acos(float f) => (float)Math.Acos(f);
		public static float Atan(float f) => (float)Math.Atan(f);
		public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
		public static float Sqrt(float f) => (float)Math.Sqrt(f);
		public static float Abs(float f) => Math.Abs(f);
		public static int Abs(int value) => Math.Abs(value);
		public static float Min(float a, float b) => a < b ? a : b;
		public static float Min(params float[] values) { if (values.Length == 0) return 0; float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i]; return m; }
		public static int Min(int a, int b) => a < b ? a : b;
		public static int Min(params int[] values) { if (values.Length == 0) return 0; int m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i]; return m; }
		public static float Max(float a, float b) => a > b ? a : b;
		public static float Max(params float[] values) { if (values.Length == 0) return 0; float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i]; return m; }
		public static int Max(int a, int b) => a > b ? a : b;
		public static int Max(params int[] values) { if (values.Length == 0) return 0; int m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i]; return m; }
		public static float Pow(float f, float p) => (float)Math.Pow(f, p);
		public static float Exp(float power) => (float)Math.Exp(power);
		public static float Log(float f, float p) => (float)Math.Log(f, p);
		public static float Log(float f) => (float)Math.Log(f);
		public static float Log10(float f) => (float)Math.Log10(f);
		public static float Ceil(float f) => (float)Math.Ceiling(f);
		public static float Floor(float f) => (float)Math.Floor(f);
		public static float Round(float f) => (float)Math.Round(f);
		public static int CeilToInt(float f) => (int)Math.Ceiling(f);
		public static int FloorToInt(float f) => (int)Math.Floor(f);
		public static int RoundToInt(float f) => (int)Math.Round(f);
		public static float Sign(float f) => f >= 0f ? 1f : -1f;
		public static float Clamp(float value, float min, float max) { if (value < min) value = min; else if (value > max) value = max; return value; }
		public static int Clamp(int value, int min, int max) { if (value < min) value = min; else if (value > max) value = max; return value; }
		public static float Clamp01(float value) { if (value < 0f) return 0f; if (value > 1f) return 1f; return value; }
		public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
		public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t;
		public static float LerpAngle(float a, float b, float t) { float delta = Repeat(b - a, 360); if (delta > 180) delta -= 360; return a + delta * Clamp01(t); }
		public static float MoveTowards(float current, float target, float maxDelta) { if (Abs(target - current) <= maxDelta) return target; return current + Sign(target - current) * maxDelta; }
		public static float MoveTowardsAngle(float current, float target, float maxDelta) { float deltaAngle = DeltaAngle(current, target); if (-maxDelta < deltaAngle && deltaAngle < maxDelta) return target; target = current + deltaAngle; return MoveTowards(current, target, maxDelta); }
		public static float SmoothStep(float from, float to, float t) { t = Clamp01(t); t = -2.0F * t * t * t + 3.0F * t * t; return to * t + from * (1F - t); }
		public static float Gamma(float value, float absmax, float gamma) { bool negative = value < 0F; float absval = Abs(value); if (absval > absmax) return negative ? -absval : absval; float result = Pow(absval / absmax, gamma) * absmax; return negative ? -result : result; }
		public static bool Approximately(float a, float b) => Abs(b - a) < Max(0.000001f * Max(Abs(a), Abs(b)), Epsilon * 8);
		public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed) => SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, CW.Port.GameTime.deltaTime);
		public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime) => SmoothDamp(current, target, ref currentVelocity, smoothTime, Infinity, CW.Port.GameTime.deltaTime);
		public static float SmoothDamp(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed, float deltaTime)
		{
			smoothTime = Max(0.0001F, smoothTime);
			float omega = 2F / smoothTime;
			float x = omega * deltaTime;
			float exp = 1F / (1F + x + 0.48F * x * x + 0.235F * x * x * x);
			float change = current - target;
			float originalTo = target;
			float maxChange = maxSpeed * smoothTime;
			change = Clamp(change, -maxChange, maxChange);
			target = current - change;
			float temp = (currentVelocity + omega * change) * deltaTime;
			currentVelocity = (currentVelocity - omega * temp) * exp;
			float output = target + (change + temp) * exp;
			if (originalTo - current > 0.0F == output > originalTo) { output = originalTo; currentVelocity = (output - originalTo) / deltaTime; }
			return output;
		}
		public static float SmoothDampAngle(float current, float target, ref float currentVelocity, float smoothTime, float maxSpeed, float deltaTime) { target = current + DeltaAngle(current, target); return SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, deltaTime); }
		public static float SmoothDampAngle(float current, float target, ref float currentVelocity, float smoothTime) => SmoothDampAngle(current, target, ref currentVelocity, smoothTime, Infinity, CW.Port.GameTime.deltaTime);
		public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0.0f, length);
		public static float PingPong(float t, float length) { t = Repeat(t, length * 2F); return length - Abs(t - length); }
		public static float InverseLerp(float a, float b, float value) { if (a != b) return Clamp01((value - a) / (b - a)); return 0.0f; }
		public static float DeltaAngle(float current, float target) { float delta = Repeat(target - current, 360.0F); if (delta > 180.0F) delta -= 360.0F; return delta; }
		public static bool IsPowerOfTwo(int value) => (value & (value - 1)) == 0;
		public static int NextPowerOfTwo(int value) { value -= 1; value |= value >> 16; value |= value >> 8; value |= value >> 4; value |= value >> 2; value |= value >> 1; return value + 1; }
		public static int ClosestPowerOfTwo(int value) { int n = NextPowerOfTwo(value); int p = n >> 1; return value - p < n - value ? p : n; }
		// Unity's native PerlinNoise isn't published. This is Ken Perlin's improved noise (2D slice) mapped to [0,1].
		// KNOWN APPROXIMATION (used only for cosmetic flicker/dust/camera noise): values differ from Unity's.
		public static float PerlinNoise(float x, float y)
		{
			int X = (int)Math.Floor(x) & 255, Y = (int)Math.Floor(y) & 255;
			x -= (float)Math.Floor(x); y -= (float)Math.Floor(y);
			float u = x * x * x * (x * (x * 6 - 15) + 10), v = y * y * y * (y * (y * 6 - 15) + 10);
			int A = P[X] + Y, B = P[X + 1] + Y;
			float n = LerpUnclamped(LerpUnclamped(Grad(P[A], x, y), Grad(P[B], x - 1, y), u),
			                        LerpUnclamped(Grad(P[A + 1], x, y - 1), Grad(P[B + 1], x - 1, y - 1), u), v);
			return Clamp01((n + 1f) * 0.5f);
		}
		static float Grad(int h, float x, float y) { h &= 7; float a = h < 4 ? x : y, b = h < 4 ? y : x; return ((h & 1) == 0 ? a : -a) + ((h & 2) == 0 ? 2f * b : -2f * b) * 0.5f; }
		static readonly int[] P = BuildPerm();
		static int[] BuildPerm()
		{
			int[] p = { 151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180 };
			int[] r = new int[512]; for (int i = 0; i < 512; i++) r[i] = p[i & 255]; return r;
		}
		public static float LinearToGammaSpace(float value) => value <= 0.0031308f ? value * 12.92f : 1.055f * Pow(value, 1f / 2.4f) - 0.055f;
		public static float GammaToLinearSpace(float value) => value <= 0.04045f ? value / 12.92f : Pow((value + 0.055f) / 1.055f, 2.4f);
	}
}
// Unity value types, ported from UnityCsReference semantics (same epsilons, same Euler convention ZXY).



namespace CW.MathRef
{
	[Serializable]
	public struct Vector2 : IEquatable<Vector2>
	{
		public float x, y;
		public const float kEpsilon = 0.00001F;
		public Vector2(float x, float y) { this.x = x; this.y = y; }
		public float this[int index] { get => index switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() }; set { if (index == 0) x = value; else if (index == 1) y = value; else throw new IndexOutOfRangeException(); } }
		public void Set(float newX, float newY) { x = newX; y = newY; }
		public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { t = Mathf.Clamp01(t); return new Vector2(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t); }
		public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDistanceDelta) { Vector2 a = target - current; float m = a.magnitude; if (m <= maxDistanceDelta || m == 0f) return target; return current + a / m * maxDistanceDelta; }
		public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
		public void Scale(Vector2 scale) { x *= scale.x; y *= scale.y; }
		public void Normalize() { float mag = magnitude; if (mag > kEpsilon) this = this / mag; else this = zero; }
		public Vector2 normalized { get { Vector2 v = new Vector2(x, y); v.Normalize(); return v; } }
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1})", x, y);
		public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture));
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
		public override bool Equals(object other) => other is Vector2 v && Equals(v);
		public bool Equals(Vector2 other) => x == other.x && y == other.y;
		public static float Dot(Vector2 lhs, Vector2 rhs) => lhs.x * rhs.x + lhs.y * rhs.y;
		public float magnitude => (float)Math.Sqrt(x * x + y * y);
		public float sqrMagnitude => x * x + y * y;
		public static float Angle(Vector2 from, Vector2 to) => (float)Math.Acos(Mathf.Clamp(Dot(from.normalized, to.normalized), -1F, 1F)) * Mathf.Rad2Deg;
		public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
		public static Vector2 ClampMagnitude(Vector2 vector, float maxLength) { if (vector.sqrMagnitude > maxLength * maxLength) return vector.normalized * maxLength; return vector; }
		public static float SqrMagnitude(Vector2 a) => a.x * a.x + a.y * a.y;
		public float SqrMagnitude() => x * x + y * y;
		public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y));
		public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
		public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
		public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
		public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
		public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
		public static Vector2 operator *(float d, Vector2 a) => new Vector2(a.x * d, a.y * d);
		public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
		public static bool operator ==(Vector2 lhs, Vector2 rhs) => SqrMagnitude(lhs - rhs) < kEpsilon * kEpsilon;
		public static bool operator !=(Vector2 lhs, Vector2 rhs) => !(lhs == rhs);
		public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
		public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
		public static Vector2 zero => new Vector2(0F, 0F);
		public static Vector2 one => new Vector2(1F, 1F);
		public static Vector2 up => new Vector2(0F, 1F);
		public static Vector2 right => new Vector2(1F, 0F);
	}

	[Serializable]
	public struct Vector3 : IEquatable<Vector3>
	{
		public const float kEpsilon = 0.00001F;
		public float x, y, z;
		public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
		public Vector3(float x, float y) { this.x = x; this.y = y; z = 0F; }
		public float this[int index] { get => index switch { 0 => x, 1 => y, 2 => z, _ => throw new IndexOutOfRangeException() }; set { switch (index) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; default: throw new IndexOutOfRangeException(); } } }
		public void Set(float newX, float newY, float newZ) { x = newX; y = newY; z = newZ; }
		public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return new Vector3(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t); }
		public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta) { Vector3 a = target - current; float m = a.magnitude; if (m <= maxDistanceDelta || m == 0f) return target; return current + a / m * maxDistanceDelta; }
		public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime, float maxSpeed) => SmoothDamp(current, target, ref currentVelocity, smoothTime, maxSpeed, CW.Port.GameTime.deltaTime);
		public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime) => SmoothDamp(current, target, ref currentVelocity, smoothTime, Mathf.Infinity, CW.Port.GameTime.deltaTime);
		public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime, float maxSpeed, float deltaTime)
		{
			// Unity 4.x behaviour (per-component damping with clamped magnitude)
			smoothTime = Mathf.Max(0.0001F, smoothTime);
			float omega = 2F / smoothTime; float x_ = omega * deltaTime; float exp = 1F / (1F + x_ + 0.48F * x_ * x_ + 0.235F * x_ * x_ * x_);
			Vector3 change = current - target; Vector3 originalTo = target;
			float maxChange = maxSpeed * smoothTime; change = ClampMagnitude(change, maxChange); target = current - change;
			Vector3 temp = (currentVelocity + omega * change) * deltaTime;
			currentVelocity = (currentVelocity - omega * temp) * exp;
			Vector3 output = target + (change + temp) * exp;
			if (Dot(originalTo - current, output - originalTo) > 0) { output = originalTo; currentVelocity = (output - originalTo) / deltaTime; }
			return output;
		}
		public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
		public void Scale(Vector3 scale) { x *= scale.x; y *= scale.y; z *= scale.z; }
		public static Vector3 Cross(Vector3 lhs, Vector3 rhs) => new Vector3(lhs.y * rhs.z - lhs.z * rhs.y, lhs.z * rhs.x - lhs.x * rhs.z, lhs.x * rhs.y - lhs.y * rhs.x);
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
		public override bool Equals(object other) => other is Vector3 v && Equals(v);
		public bool Equals(Vector3 other) => x == other.x && y == other.y && z == other.z;
		public static Vector3 Reflect(Vector3 inDirection, Vector3 inNormal) => -2F * Dot(inNormal, inDirection) * inNormal + inDirection;
		public static Vector3 Normalize(Vector3 value) { float mag = Magnitude(value); if (mag > kEpsilon) return value / mag; return zero; }
		public void Normalize() { float mag = Magnitude(this); if (mag > kEpsilon) this = this / mag; else this = zero; }
		public Vector3 normalized => Normalize(this);
		public static float Dot(Vector3 lhs, Vector3 rhs) => lhs.x * rhs.x + lhs.y * rhs.y + lhs.z * rhs.z;
		public static Vector3 Project(Vector3 vector, Vector3 onNormal) { float sqrMag = Dot(onNormal, onNormal); if (sqrMag < Mathf.Epsilon) return zero; return onNormal * Dot(vector, onNormal) / sqrMag; }
		public static Vector3 Exclude(Vector3 excludeThis, Vector3 fromThat) => fromThat - Project(fromThat, excludeThis);
		public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => vector - Project(vector, planeNormal);
		public static float Angle(Vector3 from, Vector3 to) => (float)Math.Acos(Mathf.Clamp(Dot(from.normalized, to.normalized), -1F, 1F)) * Mathf.Rad2Deg;
		public static float Distance(Vector3 a, Vector3 b) { Vector3 v = new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); return (float)Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z); }
		public static Vector3 ClampMagnitude(Vector3 vector, float maxLength) { if (vector.sqrMagnitude > maxLength * maxLength) return vector.normalized * maxLength; return vector; }
		public static float Magnitude(Vector3 a) => (float)Math.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z);
		public float magnitude => (float)Math.Sqrt(x * x + y * y + z * z);
		public static float SqrMagnitude(Vector3 a) => a.x * a.x + a.y * a.y + a.z * a.z;
		public float sqrMagnitude => x * x + y * y + z * z;
		public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Min(a.z, b.z));
		public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y), Mathf.Max(a.z, b.z));
		public static Vector3 Slerp(Vector3 a, Vector3 b, float t)
		{
			t = Mathf.Clamp01(t);
			float ma = a.magnitude, mb = b.magnitude;
			if (ma < kEpsilon || mb < kEpsilon) return Lerp(a, b, t);
			Vector3 na = a / ma, nb = b / mb; float dot = Mathf.Clamp(Dot(na, nb), -1f, 1f);
			float theta = (float)Math.Acos(dot) * t; Vector3 rel = nb - na * dot; float rm = rel.magnitude;
			Vector3 dir = rm < kEpsilon ? na : na * (float)Math.Cos(theta) + rel / rm * (float)Math.Sin(theta);
			return dir * Mathf.Lerp(ma, mb, t);
		}
		public static Vector3 RotateTowards(Vector3 current, Vector3 target, float maxRadiansDelta, float maxMagnitudeDelta)
		{
			float cm = current.magnitude, tm = target.magnitude;
			if (cm > kEpsilon && tm > kEpsilon)
			{
				Vector3 cn = current / cm, tn = target / tm; float dot = Dot(cn, tn);
				if (dot > 1f - kEpsilon) return MoveTowards(current, target, maxMagnitudeDelta);
				float angle = (float)Math.Acos(Mathf.Clamp(dot, -1f, 1f)); Vector3 axis = Cross(cn, tn);
				if (axis.sqrMagnitude < kEpsilon) axis = Cross(cn, Math.Abs(cn.x) < 0.9f ? right : up);
				Quaternion q = Quaternion.AngleAxis(Mathf.Min(maxRadiansDelta, angle) * Mathf.Rad2Deg, axis.normalized);
				return q * cn * Mathf.MoveTowards(cm, tm, maxMagnitudeDelta);
			}
			return MoveTowards(current, target, maxMagnitudeDelta);
		}
		public static void OrthoNormalize(ref Vector3 normal, ref Vector3 tangent) { normal.Normalize(); tangent = Exclude(normal, tangent); tangent.Normalize(); }
		public static Vector3 zero => new Vector3(0F, 0F, 0F);
		public static Vector3 one => new Vector3(1F, 1F, 1F);
		public static Vector3 forward => new Vector3(0F, 0F, 1F);
		public static Vector3 back => new Vector3(0F, 0F, -1F);
		public static Vector3 up => new Vector3(0F, 1F, 0F);
		public static Vector3 down => new Vector3(0F, -1F, 0F);
		public static Vector3 left => new Vector3(-1F, 0F, 0F);
		public static Vector3 right => new Vector3(1F, 0F, 0F);
		public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
		public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
		public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
		public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
		public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
		public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
		public static bool operator ==(Vector3 lhs, Vector3 rhs) => SqrMagnitude(lhs - rhs) < kEpsilon * kEpsilon;
		public static bool operator !=(Vector3 lhs, Vector3 rhs) => !(lhs == rhs);
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1})", x, y, z);
		public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1}, {2})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture), z.ToString(format, CultureInfo.InvariantCulture));
	}

	[Serializable]
	public struct Vector4 : IEquatable<Vector4>
	{
		public const float kEpsilon = 0.00001F;
		public float x, y, z, w;
		public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
		public Vector4(float x, float y, float z) { this.x = x; this.y = y; this.z = z; w = 0F; }
		public Vector4(float x, float y) { this.x = x; this.y = y; z = 0F; w = 0F; }
		public float this[int index] { get => index switch { 0 => x, 1 => y, 2 => z, 3 => w, _ => throw new IndexOutOfRangeException() }; set { switch (index) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; case 3: w = value; break; default: throw new IndexOutOfRangeException(); } } }
		public void Set(float newX, float newY, float newZ, float newW) { x = newX; y = newY; z = newZ; w = newW; }
		public static Vector4 Lerp(Vector4 a, Vector4 b, float t) { t = Mathf.Clamp01(t); return new Vector4(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t); }
		public static Vector4 Scale(Vector4 a, Vector4 b) => new Vector4(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w);
		public static float Dot(Vector4 a, Vector4 b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
		public float magnitude => (float)Math.Sqrt(Dot(this, this));
		public float sqrMagnitude => Dot(this, this);
		public Vector4 normalized { get { float m = magnitude; return m > kEpsilon ? this / m : zero; } }
		public void Normalize() { this = normalized; }
		public static Vector4 zero => new Vector4(0F, 0F, 0F, 0F);
		public static Vector4 one => new Vector4(1F, 1F, 1F, 1F);
		public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
		public static Vector4 operator -(Vector4 a, Vector4 b) => new Vector4(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
		public static Vector4 operator -(Vector4 a) => new Vector4(-a.x, -a.y, -a.z, -a.w);
		public static Vector4 operator *(Vector4 a, float d) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
		public static Vector4 operator *(float d, Vector4 a) => new Vector4(a.x * d, a.y * d, a.z * d, a.w * d);
		public static Vector4 operator /(Vector4 a, float d) => new Vector4(a.x / d, a.y / d, a.z / d, a.w / d);
		public static bool operator ==(Vector4 lhs, Vector4 rhs) => (lhs - rhs).sqrMagnitude < kEpsilon * kEpsilon;
		public static bool operator !=(Vector4 lhs, Vector4 rhs) => !(lhs == rhs);
		public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0.0F);
		public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
		public static implicit operator Vector4(Vector2 v) => new Vector4(v.x, v.y, 0.0F, 0.0F);
		public static implicit operator Vector2(Vector4 v) => new Vector2(v.x, v.y);
		public override bool Equals(object other) => other is Vector4 v && Equals(v);
		public bool Equals(Vector4 o) => x == o.x && y == o.y && z == o.z && w == o.w;
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2) ^ (w.GetHashCode() >> 1);
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1}, {3:F1})", x, y, z, w);
	}

	[Serializable]
	public struct Quaternion : IEquatable<Quaternion>
	{
		public float x, y, z, w;
		public const float kEpsilon = 0.000001F;
		public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
		public float this[int index] { get => index switch { 0 => x, 1 => y, 2 => z, 3 => w, _ => throw new IndexOutOfRangeException() }; set { switch (index) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; case 3: w = value; break; default: throw new IndexOutOfRangeException(); } } }
		public void Set(float newX, float newY, float newZ, float newW) { x = newX; y = newY; z = newZ; w = newW; }
		public static Quaternion identity => new Quaternion(0F, 0F, 0F, 1F);
		public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => new Quaternion(
			lhs.w * rhs.x + lhs.x * rhs.w + lhs.y * rhs.z - lhs.z * rhs.y,
			lhs.w * rhs.y + lhs.y * rhs.w + lhs.z * rhs.x - lhs.x * rhs.z,
			lhs.w * rhs.z + lhs.z * rhs.w + lhs.x * rhs.y - lhs.y * rhs.x,
			lhs.w * rhs.w - lhs.x * rhs.x - lhs.y * rhs.y - lhs.z * rhs.z);
		public static Vector3 operator *(Quaternion rotation, Vector3 point)
		{
			float x = rotation.x * 2F, y = rotation.y * 2F, z = rotation.z * 2F;
			float xx = rotation.x * x, yy = rotation.y * y, zz = rotation.z * z, xy = rotation.x * y, xz = rotation.x * z, yz = rotation.y * z;
			float wx = rotation.w * x, wy = rotation.w * y, wz = rotation.w * z;
			Vector3 res;
			res.x = (1F - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z;
			res.y = (xy + wz) * point.x + (1F - (xx + zz)) * point.y + (yz - wx) * point.z;
			res.z = (xz - wy) * point.x + (yz + wx) * point.y + (1F - (xx + yy)) * point.z;
			return res;
		}
		static bool IsEqualUsingDot(float dot) => dot > 1.0f - kEpsilon;
		public static bool operator ==(Quaternion lhs, Quaternion rhs) => IsEqualUsingDot(Dot(lhs, rhs));
		public static bool operator !=(Quaternion lhs, Quaternion rhs) => !(lhs == rhs);
		public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
		public static float Angle(Quaternion a, Quaternion b) { float dot = Mathf.Min(Mathf.Abs(Dot(a, b)), 1.0F); return IsEqualUsingDot(dot) ? 0.0f : Mathf.Acos(dot) * 2.0F * Mathf.Rad2Deg; }
		public static Quaternion Normalize(Quaternion q) { float mag = Mathf.Sqrt(Dot(q, q)); if (mag < Mathf.Epsilon) return identity; return new Quaternion(q.x / mag, q.y / mag, q.z / mag, q.w / mag); }
		public void Normalize() { this = Normalize(this); }
		public Quaternion normalized => Normalize(this);
		public static Quaternion Inverse(Quaternion rotation) { float n = Dot(rotation, rotation); if (n <= 0) return identity; float inv = 1f / n; return new Quaternion(-rotation.x * inv, -rotation.y * inv, -rotation.z * inv, rotation.w * inv); }
		public static Quaternion AngleAxis(float angle, Vector3 axis)
		{
			float mag = axis.magnitude; if (mag < 0.000001f) return identity;
			Vector3 n = axis / mag; float half = angle * Mathf.Deg2Rad * 0.5f; float s = (float)Math.Sin(half);
			return new Quaternion(n.x * s, n.y * s, n.z * s, (float)Math.Cos(half));
		}
		public void ToAngleAxis(out float angle, out Vector3 axis)
		{
			Quaternion q = this; if (Math.Abs(q.w) > 1.0f) q = Normalize(q);
			angle = 2.0f * (float)Math.Acos(Mathf.Clamp(q.w, -1f, 1f)) * Mathf.Rad2Deg;
			float den = (float)Math.Sqrt(1.0 - q.w * q.w);
			axis = den > 0.0001f ? new Vector3(q.x / den, q.y / den, q.z / den) : new Vector3(1, 0, 0);
		}
		// Unity: rotation applied around z, then x, then y (intrinsic order Y * X * Z)
		public static Quaternion Euler(float x, float y, float z) => EulerRad(x * Mathf.Deg2Rad, y * Mathf.Deg2Rad, z * Mathf.Deg2Rad);
		public static Quaternion Euler(Vector3 euler) => Euler(euler.x, euler.y, euler.z);
		static Quaternion EulerRad(float x, float y, float z)
		{
			float cx = (float)Math.Cos(x * 0.5f), sx = (float)Math.Sin(x * 0.5f), cy = (float)Math.Cos(y * 0.5f), sy = (float)Math.Sin(y * 0.5f), cz = (float)Math.Cos(z * 0.5f), sz = (float)Math.Sin(z * 0.5f);
			Quaternion qx = new Quaternion(sx, 0, 0, cx), qy = new Quaternion(0, sy, 0, cy), qz = new Quaternion(0, 0, sz, cz);
			return qy * qx * qz;
		}
		public Vector3 eulerAngles
		{
			get
			{
				// inverse of Y*X*Z composition
				Quaternion q = this;
				float sinx = 2f * (q.w * q.x - q.y * q.z);
				float ex, ey, ez;
				if (sinx >= 0.99999f || sinx <= -0.99999f)
				{
					// gimbal lock (cos x ~ 0): R = Ry*Rx*Rz, take z = 0, y = atan2(-m20, m00)
					ex = Math.Sign(sinx) * (float)Math.PI / 2f;
					ey = (float)Math.Atan2(-2f * (q.x * q.z - q.w * q.y), 1f - 2f * (q.y * q.y + q.z * q.z));
					ez = 0f;
				}
				else
				{
					ex = (float)Math.Asin(sinx);
					ey = (float)Math.Atan2(2f * (q.x * q.z + q.w * q.y), 1f - 2f * (q.x * q.x + q.y * q.y));
					ez = (float)Math.Atan2(2f * (q.x * q.y + q.w * q.z), 1f - 2f * (q.x * q.x + q.z * q.z));
				}
				return new Vector3(MakePositive(ex * Mathf.Rad2Deg), MakePositive(ey * Mathf.Rad2Deg), MakePositive(ez * Mathf.Rad2Deg));
			}
			set { this = Euler(value); }
		}
		static float MakePositive(float deg) { float negativeFlip = -0.0001f, positiveFlip = 360.0f + negativeFlip; if (deg < negativeFlip) deg += 360.0f; else if (deg > positiveFlip) deg -= 360.0f; return deg; }
		public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection)
		{
			Vector3 f = fromDirection.normalized, t = toDirection.normalized; float d = Vector3.Dot(f, t);
			if (d >= 1f - 1e-6f) return identity;
			if (d <= -1f + 1e-6f) { Vector3 axis = Vector3.Cross(Vector3.right, f); if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(Vector3.up, f); return AngleAxis(180f, axis.normalized); }
			Vector3 c = Vector3.Cross(f, t); float s = (float)Math.Sqrt((1f + d) * 2f); float inv = 1f / s;
			return new Quaternion(c.x * inv, c.y * inv, c.z * inv, s * 0.5f);
		}
		public void SetFromToRotation(Vector3 fromDirection, Vector3 toDirection) { this = FromToRotation(fromDirection, toDirection); }
		public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
		public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
		{
			forward = forward.normalized; if (forward.sqrMagnitude < 1e-10f) return identity;
			Vector3 right = Vector3.Cross(upwards, forward);
			if (right.sqrMagnitude < 1e-10f) return FromToRotation(Vector3.forward, forward);
			right.Normalize(); Vector3 up = Vector3.Cross(forward, right);
			return FromBasis(right, up, forward);
		}
		public void SetLookRotation(Vector3 view) { this = LookRotation(view); }
		public void SetLookRotation(Vector3 view, Vector3 up) { this = LookRotation(view, up); }
		internal static Quaternion FromBasis(Vector3 r, Vector3 u, Vector3 f)
		{
			float m00 = r.x, m01 = u.x, m02 = f.x, m10 = r.y, m11 = u.y, m12 = f.y, m20 = r.z, m21 = u.z, m22 = f.z;
			float trace = m00 + m11 + m22; Quaternion q;
			if (trace > 0f) { float s = (float)Math.Sqrt(trace + 1f) * 2f; q = new Quaternion((m21 - m12) / s, (m02 - m20) / s, (m10 - m01) / s, 0.25f * s); }
			else if (m00 > m11 && m00 > m22) { float s = (float)Math.Sqrt(1f + m00 - m11 - m22) * 2f; q = new Quaternion(0.25f * s, (m01 + m10) / s, (m02 + m20) / s, (m21 - m12) / s); }
			else if (m11 > m22) { float s = (float)Math.Sqrt(1f + m11 - m00 - m22) * 2f; q = new Quaternion((m01 + m10) / s, 0.25f * s, (m12 + m21) / s, (m02 - m20) / s); }
			else { float s = (float)Math.Sqrt(1f + m22 - m00 - m11) * 2f; q = new Quaternion((m02 + m20) / s, (m12 + m21) / s, 0.25f * s, (m10 - m01) / s); }
			return Normalize(q);
		}
		public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
		public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
		{
			float dot = Dot(a, b); if (dot < 0f) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); dot = -dot; }
			if (dot > 0.9995f) return LerpUnclamped(a, b, t);
			float th = (float)Math.Acos(dot); float s = (float)Math.Sin(th);
			float wa = (float)Math.Sin((1 - t) * th) / s, wb = (float)Math.Sin(t * th) / s;
			return new Quaternion(a.x * wa + b.x * wb, a.y * wa + b.y * wb, a.z * wa + b.z * wb, a.w * wa + b.w * wb);
		}
		public static Quaternion Lerp(Quaternion a, Quaternion b, float t) => LerpUnclamped(a, b, Mathf.Clamp01(t));
		public static Quaternion LerpUnclamped(Quaternion a, Quaternion b, float t)
		{
			if (Dot(a, b) < 0f) b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
			return Normalize(new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t));
		}
		public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegreesDelta) { float angle = Angle(from, to); if (angle == 0.0f) return to; return SlerpUnclamped(from, to, Mathf.Min(1.0f, maxDegreesDelta / angle)); }
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2) ^ (w.GetHashCode() >> 1);
		public override bool Equals(object other) => other is Quaternion q && Equals(q);
		public bool Equals(Quaternion o) => x.Equals(o.x) && y.Equals(o.y) && z.Equals(o.z) && w.Equals(o.w);
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1}, {3:F1})", x, y, z, w);
	}

	[Serializable]
	public struct Color : IEquatable<Color>
	{
		public float r, g, b, a;
		public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }
		public Color(float r, float g, float b) { this.r = r; this.g = g; this.b = b; a = 1.0F; }
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "RGBA({0:F3}, {1:F3}, {2:F3}, {3:F3})", r, g, b, a);
		public override int GetHashCode() => ((Vector4)this).GetHashCode();
		public override bool Equals(object other) => other is Color c && Equals(c);
		public bool Equals(Color o) => r.Equals(o.r) && g.Equals(o.g) && b.Equals(o.b) && a.Equals(o.a);
		public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
		public static Color operator -(Color a, Color b) => new Color(a.r - b.r, a.g - b.g, a.b - b.b, a.a - b.a);
		public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
		public static Color operator *(Color a, float b) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
		public static Color operator *(float b, Color a) => new Color(a.r * b, a.g * b, a.b * b, a.a * b);
		public static Color operator /(Color a, float b) => new Color(a.r / b, a.g / b, a.b / b, a.a / b);
		public static bool operator ==(Color lhs, Color rhs) => (Vector4)lhs == (Vector4)rhs;
		public static bool operator !=(Color lhs, Color rhs) => !(lhs == rhs);
		public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
		public static Color red => new Color(1F, 0F, 0F, 1F);
		public static Color green => new Color(0F, 1F, 0F, 1F);
		public static Color blue => new Color(0F, 0F, 1F, 1F);
		public static Color white => new Color(1F, 1F, 1F, 1F);
		public static Color black => new Color(0F, 0F, 0F, 1F);
		public static Color yellow => new Color(1F, 0.92156863F, 0.015686275F, 1F);
		public static Color cyan => new Color(0F, 1F, 1F, 1F);
		public static Color magenta => new Color(1F, 0F, 1F, 1F);
		public static Color gray => new Color(.5F, .5F, .5F, 1F);
		public static Color grey => new Color(.5F, .5F, .5F, 1F);
		public static Color clear => new Color(0F, 0F, 0F, 0F);
		public float grayscale => 0.299F * r + 0.587F * g + 0.114F * b;
		public Color linear => new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), a);
		public Color gamma => new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), a);
		public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a);
		public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
		public float this[int index] { get => index switch { 0 => r, 1 => g, 2 => b, 3 => a, _ => throw new IndexOutOfRangeException() }; set { switch (index) { case 0: r = value; break; case 1: g = value; break; case 2: b = value; break; case 3: a = value; break; default: throw new IndexOutOfRangeException(); } } }
		internal Godot.Color ToGodot() => new Godot.Color(r, g, b, a);
	}

	[Serializable]
	public struct Color32
	{
		public byte r, g, b, a;
		public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
		public static implicit operator Color32(Color c) => new Color32((byte)Math.Round(Mathf.Clamp01(c.r) * 255f), (byte)Math.Round(Mathf.Clamp01(c.g) * 255f), (byte)Math.Round(Mathf.Clamp01(c.b) * 255f), (byte)Math.Round(Mathf.Clamp01(c.a) * 255f));
		public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
		public static Color32 Lerp(Color32 a, Color32 b, float t) { t = Mathf.Clamp01(t); return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t)); }
		public override string ToString() => string.Format("RGBA({0}, {1}, {2}, {3})", r, g, b, a);
	}

	[Serializable]
	public struct Rect : IEquatable<Rect>
	{
		float m_XMin, m_YMin, m_Width, m_Height;
		public Rect(float x, float y, float width, float height) { m_XMin = x; m_YMin = y; m_Width = width; m_Height = height; }
		public Rect(Vector2 position, Vector2 size) { m_XMin = position.x; m_YMin = position.y; m_Width = size.x; m_Height = size.y; }
		public Rect(Rect source) { m_XMin = source.m_XMin; m_YMin = source.m_YMin; m_Width = source.m_Width; m_Height = source.m_Height; }
		public static Rect MinMaxRect(float xmin, float ymin, float xmax, float ymax) => new Rect(xmin, ymin, xmax - xmin, ymax - ymin);
		public void Set(float x, float y, float width, float height) { m_XMin = x; m_YMin = y; m_Width = width; m_Height = height; }
		public float x { get => m_XMin; set => m_XMin = value; }
		public float y { get => m_YMin; set => m_YMin = value; }
		public Vector2 position { get => new Vector2(m_XMin, m_YMin); set { m_XMin = value.x; m_YMin = value.y; } }
		public Vector2 center { get => new Vector2(x + m_Width / 2f, y + m_Height / 2f); set { m_XMin = value.x - m_Width / 2f; m_YMin = value.y - m_Height / 2f; } }
		public Vector2 min { get => new Vector2(xMin, yMin); set { xMin = value.x; yMin = value.y; } }
		public Vector2 max { get => new Vector2(xMax, yMax); set { xMax = value.x; yMax = value.y; } }
		public float width { get => m_Width; set => m_Width = value; }
		public float height { get => m_Height; set => m_Height = value; }
		public Vector2 size { get => new Vector2(m_Width, m_Height); set { m_Width = value.x; m_Height = value.y; } }
		public float xMin { get => m_XMin; set { float oldxmax = xMax; m_XMin = value; m_Width = oldxmax - m_XMin; } }
		public float yMin { get => m_YMin; set { float oldymax = yMax; m_YMin = value; m_Height = oldymax - m_YMin; } }
		public float xMax { get => m_Width + m_XMin; set => m_Width = value - m_XMin; }
		public float yMax { get => m_Height + m_YMin; set => m_Height = value - m_YMin; }
		public float left => m_XMin;
		public float right => m_XMin + m_Width;
		public float top => m_YMin;
		public float bottom => m_YMin + m_Height;
		public bool Contains(Vector2 point) => point.x >= xMin && point.x < xMax && point.y >= yMin && point.y < yMax;
		public bool Contains(Vector3 point) => point.x >= xMin && point.x < xMax && point.y >= yMin && point.y < yMax;
		public bool Contains(Vector3 point, bool allowInverse)
		{
			if (!allowInverse) return Contains(point);
			bool xAxis = width < 0f && point.x <= xMin && point.x > xMax || width >= 0f && point.x >= xMin && point.x < xMax;
			bool yAxis = height < 0f && point.y <= yMin && point.y > yMax || height >= 0f && point.y >= yMin && point.y < yMax;
			return xAxis && yAxis;
		}
		static Rect OrderMinMax(Rect rect) { if (rect.xMin > rect.xMax) { float t = rect.xMin; rect.xMin = rect.xMax; rect.xMax = t; } if (rect.yMin > rect.yMax) { float t = rect.yMin; rect.yMin = rect.yMax; rect.yMax = t; } return rect; }
		public bool Overlaps(Rect other) => other.xMax > xMin && other.xMin < xMax && other.yMax > yMin && other.yMin < yMax;
		public bool Overlaps(Rect other, bool allowInverse) { Rect self = this; if (allowInverse) { self = OrderMinMax(self); other = OrderMinMax(other); } return self.Overlaps(other); }
		public static bool operator !=(Rect lhs, Rect rhs) => !(lhs == rhs);
		public static bool operator ==(Rect lhs, Rect rhs) => lhs.x == rhs.x && lhs.y == rhs.y && lhs.width == rhs.width && lhs.height == rhs.height;
		public override int GetHashCode() => x.GetHashCode() ^ (width.GetHashCode() << 2) ^ (y.GetHashCode() >> 2) ^ (height.GetHashCode() >> 1);
		public override bool Equals(object other) => other is Rect r && Equals(r);
		public bool Equals(Rect other) => x.Equals(other.x) && y.Equals(other.y) && width.Equals(other.width) && height.Equals(other.height);
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "(x:{0:F2}, y:{1:F2}, width:{2:F2}, height:{3:F2})", x, y, width, height);
	}

	public struct Bounds : IEquatable<Bounds>
	{
		Vector3 m_Center, m_Extents;
		public Bounds(Vector3 center, Vector3 size) { m_Center = center; m_Extents = size * 0.5F; }
		public Vector3 center { get => m_Center; set => m_Center = value; }
		public Vector3 size { get => m_Extents * 2.0F; set => m_Extents = value * 0.5F; }
		public Vector3 extents { get => m_Extents; set => m_Extents = value; }
		public Vector3 min { get => center - extents; set => SetMinMax(value, max); }
		public Vector3 max { get => center + extents; set => SetMinMax(min, value); }
		public void SetMinMax(Vector3 min, Vector3 max) { extents = (max - min) * 0.5F; center = min + extents; }
		public void Encapsulate(Vector3 point) => SetMinMax(Vector3.Min(min, point), Vector3.Max(max, point));
		public void Encapsulate(Bounds bounds) { Encapsulate(bounds.center - bounds.extents); Encapsulate(bounds.center + bounds.extents); }
		public void Expand(float amount) { amount *= .5f; extents += new Vector3(amount, amount, amount); }
		public void Expand(Vector3 amount) { extents += amount * .5f; }
		public bool Intersects(Bounds b) => min.x <= b.max.x && max.x >= b.min.x && min.y <= b.max.y && max.y >= b.min.y && min.z <= b.max.z && max.z >= b.min.z;
		public bool Contains(Vector3 p) => p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z;
		public float SqrDistance(Vector3 point) { Vector3 d = Vector3.Max(Vector3.zero, Vector3.Max(min - point, point - max)); return d.sqrMagnitude; }
		public Vector3 ClosestPoint(Vector3 point) => Vector3.Max(min, Vector3.Min(max, point));
		public bool IntersectRay(Ray ray) => IntersectRay(ray, out _);
		public bool IntersectRay(Ray ray, out float distance)
		{
			float tmin = 0f, tmax = float.MaxValue; Vector3 mn = min, mx = max;
			for (int i = 0; i < 3; i++)
			{
				float o = ray.origin[i], d = ray.direction[i];
				if (Math.Abs(d) < 1e-12f) { if (o < mn[i] || o > mx[i]) { distance = 0; return false; } }
				else { float t1 = (mn[i] - o) / d, t2 = (mx[i] - o) / d; if (t1 > t2) { float t = t1; t1 = t2; t2 = t; } tmin = Math.Max(tmin, t1); tmax = Math.Min(tmax, t2); if (tmin > tmax) { distance = 0; return false; } }
			}
			distance = tmin; return true;
		}
		public override int GetHashCode() => center.GetHashCode() ^ (extents.GetHashCode() << 2);
		public override bool Equals(object other) => other is Bounds b && Equals(b);
		public bool Equals(Bounds o) => center.Equals(o.center) && extents.Equals(o.extents);
		public static bool operator ==(Bounds lhs, Bounds rhs) => lhs.center == rhs.center && lhs.extents == rhs.extents;
		public static bool operator !=(Bounds lhs, Bounds rhs) => !(lhs == rhs);
		public override string ToString() => string.Format("Center: {0}, Extents: {1}", m_Center, m_Extents);
	}

	public struct Ray
	{
		Vector3 m_Origin, m_Direction;
		public Ray(Vector3 origin, Vector3 direction) { m_Origin = origin; m_Direction = direction.normalized; }
		public Vector3 origin { get => m_Origin; set => m_Origin = value; }
		public Vector3 direction { get => m_Direction; set => m_Direction = value.normalized; }
		public Vector3 GetPoint(float distance) => m_Origin + m_Direction * distance;
		public override string ToString() => string.Format("Origin: {0}, Dir: {1}", m_Origin, m_Direction);
	}

	public struct Plane
	{
		Vector3 m_Normal; float m_Distance;
		public Vector3 normal { get => m_Normal; set => m_Normal = value; }
		public float distance { get => m_Distance; set => m_Distance = value; }
		public Plane(Vector3 inNormal, Vector3 inPoint) { m_Normal = Vector3.Normalize(inNormal); m_Distance = -Vector3.Dot(m_Normal, inPoint); }
		public Plane(Vector3 inNormal, float d) { m_Normal = Vector3.Normalize(inNormal); m_Distance = d; }
		public Plane(Vector3 a, Vector3 b, Vector3 c) { m_Normal = Vector3.Normalize(Vector3.Cross(b - a, c - a)); m_Distance = -Vector3.Dot(m_Normal, a); }
		public void SetNormalAndPosition(Vector3 inNormal, Vector3 inPoint) { m_Normal = Vector3.Normalize(inNormal); m_Distance = -Vector3.Dot(inNormal, inPoint); }
		public float GetDistanceToPoint(Vector3 point) => Vector3.Dot(m_Normal, point) + m_Distance;
		public bool GetSide(Vector3 point) => Vector3.Dot(m_Normal, point) + m_Distance > 0.0F;
		public bool SameSide(Vector3 inPt0, Vector3 inPt1) { float d0 = GetDistanceToPoint(inPt0), d1 = GetDistanceToPoint(inPt1); return d0 > 0.0f && d1 > 0.0f || d0 <= 0.0f && d1 <= 0.0f; }
		public bool Raycast(Ray ray, out float enter)
		{
			float vdot = Vector3.Dot(ray.direction, m_Normal); float ndot = -Vector3.Dot(ray.origin, m_Normal) - m_Distance;
			if (Mathf.Approximately(vdot, 0.0f)) { enter = 0.0F; return false; }
			enter = ndot / vdot; return enter > 0.0F;
		}
	}
}


namespace CW.MathRef
{
	/// Unity Matrix4x4: mRC = row R, column C; column vectors (M * v).
	[Serializable]
	public struct Matrix4x4 : IEquatable<Matrix4x4>
	{
		public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;

		public float this[int row, int column] { get => this[row + column * 4]; set => this[row + column * 4] = value; }
		public float this[int index]
		{
			get => index switch { 0 => m00, 1 => m10, 2 => m20, 3 => m30, 4 => m01, 5 => m11, 6 => m21, 7 => m31, 8 => m02, 9 => m12, 10 => m22, 11 => m32, 12 => m03, 13 => m13, 14 => m23, 15 => m33, _ => throw new IndexOutOfRangeException() };
			set { switch (index) { case 0: m00 = value; break; case 1: m10 = value; break; case 2: m20 = value; break; case 3: m30 = value; break; case 4: m01 = value; break; case 5: m11 = value; break; case 6: m21 = value; break; case 7: m31 = value; break; case 8: m02 = value; break; case 9: m12 = value; break; case 10: m22 = value; break; case 11: m32 = value; break; case 12: m03 = value; break; case 13: m13 = value; break; case 14: m23 = value; break; case 15: m33 = value; break; default: throw new IndexOutOfRangeException(); } }
		}
		public static Matrix4x4 zero => new Matrix4x4();
		public static Matrix4x4 identity => new Matrix4x4 { m00 = 1, m11 = 1, m22 = 1, m33 = 1 };
		public Vector4 GetColumn(int i) => new Vector4(this[0, i], this[1, i], this[2, i], this[3, i]);
		public Vector4 GetRow(int i) => new Vector4(this[i, 0], this[i, 1], this[i, 2], this[i, 3]);
		public void SetColumn(int i, Vector4 v) { this[0, i] = v.x; this[1, i] = v.y; this[2, i] = v.z; this[3, i] = v.w; }
		public void SetRow(int i, Vector4 v) { this[i, 0] = v.x; this[i, 1] = v.y; this[i, 2] = v.z; this[i, 3] = v.w; }
		public static Matrix4x4 operator *(Matrix4x4 lhs, Matrix4x4 rhs)
		{
			Matrix4x4 r = new Matrix4x4();
			for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) r[i, j] = lhs[i, 0] * rhs[0, j] + lhs[i, 1] * rhs[1, j] + lhs[i, 2] * rhs[2, j] + lhs[i, 3] * rhs[3, j];
			return r;
		}
		public static Vector4 operator *(Matrix4x4 lhs, Vector4 v) => new Vector4(
			lhs.m00 * v.x + lhs.m01 * v.y + lhs.m02 * v.z + lhs.m03 * v.w, lhs.m10 * v.x + lhs.m11 * v.y + lhs.m12 * v.z + lhs.m13 * v.w,
			lhs.m20 * v.x + lhs.m21 * v.y + lhs.m22 * v.z + lhs.m23 * v.w, lhs.m30 * v.x + lhs.m31 * v.y + lhs.m32 * v.z + lhs.m33 * v.w);
		public Vector3 MultiplyPoint(Vector3 p)
		{
			Vector3 r; r.x = m00 * p.x + m01 * p.y + m02 * p.z + m03; r.y = m10 * p.x + m11 * p.y + m12 * p.z + m13; r.z = m20 * p.x + m21 * p.y + m22 * p.z + m23;
			float w = m30 * p.x + m31 * p.y + m32 * p.z + m33; w = 1F / w; r.x *= w; r.y *= w; r.z *= w; return r;
		}
		public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23);
		public Vector3 MultiplyVector(Vector3 v) => new Vector3(m00 * v.x + m01 * v.y + m02 * v.z, m10 * v.x + m11 * v.y + m12 * v.z, m20 * v.x + m21 * v.y + m22 * v.z);
		public static Matrix4x4 Scale(Vector3 v) => new Matrix4x4 { m00 = v.x, m11 = v.y, m22 = v.z, m33 = 1 };
		public static Matrix4x4 Translate(Vector3 v) { Matrix4x4 m = identity; m.m03 = v.x; m.m13 = v.y; m.m23 = v.z; return m; }
		public static Matrix4x4 Rotate(Quaternion q)
		{
			float x = q.x * 2F, y = q.y * 2F, z = q.z * 2F, xx = q.x * x, yy = q.y * y, zz = q.z * z, xy = q.x * y, xz = q.x * z, yz = q.y * z, wx = q.w * x, wy = q.w * y, wz = q.w * z;
			Matrix4x4 m;
			m.m00 = 1.0f - (yy + zz); m.m10 = xy + wz; m.m20 = xz - wy; m.m30 = 0.0F;
			m.m01 = xy - wz; m.m11 = 1.0f - (xx + zz); m.m21 = yz + wx; m.m31 = 0.0F;
			m.m02 = xz + wy; m.m12 = yz - wx; m.m22 = 1.0f - (xx + yy); m.m32 = 0.0F;
			m.m03 = 0.0F; m.m13 = 0.0F; m.m23 = 0.0F; m.m33 = 1.0F;
			return m;
		}
		public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => Translate(pos) * Rotate(q) * Scale(s);
		public void SetTRS(Vector3 pos, Quaternion q, Vector3 s) { this = TRS(pos, q, s); }
		public static Matrix4x4 Ortho(float left, float right, float bottom, float top, float zNear, float zFar)
		{
			Matrix4x4 m = identity; float dx = right - left, dy = top - bottom, dz = zFar - zNear;
			m.m00 = 2f / dx; m.m11 = 2f / dy; m.m22 = -2f / dz; m.m03 = -(right + left) / dx; m.m13 = -(top + bottom) / dy; m.m23 = -(zFar + zNear) / dz; return m;
		}
		public static Matrix4x4 Perspective(float fov, float aspect, float zNear, float zFar)
		{
			float cotangent = 1.0f / (float)Math.Tan(fov * Mathf.Deg2Rad / 2.0f); float deltaZ = zNear - zFar;
			Matrix4x4 m = zero; m.m00 = cotangent / aspect; m.m11 = cotangent; m.m22 = (zFar + zNear) / deltaZ; m.m23 = 2.0f * zNear * zFar / deltaZ; m.m32 = -1.0f; return m;
		}
		public Matrix4x4 transpose { get { Matrix4x4 t = new Matrix4x4(); for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) t[i, j] = this[j, i]; return t; } }
		public static Matrix4x4 Transpose(Matrix4x4 m) => m.transpose;
		public Matrix4x4 inverse => Inverse(this);
		public static Matrix4x4 Inverse(Matrix4x4 m)
		{
			double[] a = new double[16]; for (int i = 0; i < 16; i++) a[i] = m[i % 4, i / 4]; // row-major copy
			double[] inv = new double[16];
			inv[0] = a[5] * a[10] * a[15] - a[5] * a[11] * a[14] - a[9] * a[6] * a[15] + a[9] * a[7] * a[14] + a[13] * a[6] * a[11] - a[13] * a[7] * a[10];
			inv[4] = -a[4] * a[10] * a[15] + a[4] * a[11] * a[14] + a[8] * a[6] * a[15] - a[8] * a[7] * a[14] - a[12] * a[6] * a[11] + a[12] * a[7] * a[10];
			inv[8] = a[4] * a[9] * a[15] - a[4] * a[11] * a[13] - a[8] * a[5] * a[15] + a[8] * a[7] * a[13] + a[12] * a[5] * a[11] - a[12] * a[7] * a[9];
			inv[12] = -a[4] * a[9] * a[14] + a[4] * a[10] * a[13] + a[8] * a[5] * a[14] - a[8] * a[6] * a[13] - a[12] * a[5] * a[10] + a[12] * a[6] * a[9];
			inv[1] = -a[1] * a[10] * a[15] + a[1] * a[11] * a[14] + a[9] * a[2] * a[15] - a[9] * a[3] * a[14] - a[13] * a[2] * a[11] + a[13] * a[3] * a[10];
			inv[5] = a[0] * a[10] * a[15] - a[0] * a[11] * a[14] - a[8] * a[2] * a[15] + a[8] * a[3] * a[14] + a[12] * a[2] * a[11] - a[12] * a[3] * a[10];
			inv[9] = -a[0] * a[9] * a[15] + a[0] * a[11] * a[13] + a[8] * a[1] * a[15] - a[8] * a[3] * a[13] - a[12] * a[1] * a[11] + a[12] * a[3] * a[9];
			inv[13] = a[0] * a[9] * a[14] - a[0] * a[10] * a[13] - a[8] * a[1] * a[14] + a[8] * a[2] * a[13] + a[12] * a[1] * a[10] - a[12] * a[2] * a[9];
			inv[2] = a[1] * a[6] * a[15] - a[1] * a[7] * a[14] - a[5] * a[2] * a[15] + a[5] * a[3] * a[14] + a[13] * a[2] * a[7] - a[13] * a[3] * a[6];
			inv[6] = -a[0] * a[6] * a[15] + a[0] * a[7] * a[14] + a[4] * a[2] * a[15] - a[4] * a[3] * a[14] - a[12] * a[2] * a[7] + a[12] * a[3] * a[6];
			inv[10] = a[0] * a[5] * a[15] - a[0] * a[7] * a[13] - a[4] * a[1] * a[15] + a[4] * a[3] * a[13] + a[12] * a[1] * a[7] - a[12] * a[3] * a[5];
			inv[14] = -a[0] * a[5] * a[14] + a[0] * a[6] * a[13] + a[4] * a[1] * a[14] - a[4] * a[2] * a[13] - a[12] * a[1] * a[6] + a[12] * a[2] * a[5];
			inv[3] = -a[1] * a[6] * a[11] + a[1] * a[7] * a[10] + a[5] * a[2] * a[11] - a[5] * a[3] * a[10] - a[9] * a[2] * a[7] + a[9] * a[3] * a[6];
			inv[7] = a[0] * a[6] * a[11] - a[0] * a[7] * a[10] - a[4] * a[2] * a[11] + a[4] * a[3] * a[10] + a[8] * a[2] * a[7] - a[8] * a[3] * a[6];
			inv[11] = -a[0] * a[5] * a[11] + a[0] * a[7] * a[9] + a[4] * a[1] * a[11] - a[4] * a[3] * a[9] - a[8] * a[1] * a[7] + a[8] * a[3] * a[5];
			inv[15] = a[0] * a[5] * a[10] - a[0] * a[6] * a[9] - a[4] * a[1] * a[10] + a[4] * a[2] * a[9] + a[8] * a[1] * a[6] - a[8] * a[2] * a[5];
			double det = a[0] * inv[0] + a[1] * inv[4] + a[2] * inv[8] + a[3] * inv[12];
			if (det == 0) return zero;
			Matrix4x4 r = new Matrix4x4(); for (int i = 0; i < 16; i++) r[i % 4, i / 4] = (float)(inv[i] / det); return r;
		}
		public bool isIdentity => this == identity;
		public static bool operator ==(Matrix4x4 lhs, Matrix4x4 rhs) { for (int i = 0; i < 16; i++) if (lhs[i] != rhs[i]) return false; return true; }
		public static bool operator !=(Matrix4x4 lhs, Matrix4x4 rhs) => !(lhs == rhs);
		public override bool Equals(object o) => o is Matrix4x4 m && this == m;
		public bool Equals(Matrix4x4 m) => this == m;
		public override int GetHashCode() => GetColumn(0).GetHashCode() ^ (GetColumn(1).GetHashCode() << 2) ^ (GetColumn(2).GetHashCode() >> 2) ^ (GetColumn(3).GetHashCode() >> 1);
	}

	/// Unity's Random: xorshift128, seeded with the Mersenne-Twister style init (1812433253) Unity uses.
	public static class Random
	{
		static uint s0, s1, s2, s3;
		static Random() { InitState(Environment.TickCount); }
		public static void InitState(int seed) { s0 = (uint)seed; s1 = s0 * 1812433253u + 1u; s2 = s1 * 1812433253u + 1u; s3 = s2 * 1812433253u + 1u; }
		public static int seed { get => (int)s0; set => InitState(value); }
		static uint Next() { uint t = s0 ^ (s0 << 11); s0 = s1; s1 = s2; s2 = s3; s3 = s3 ^ (s3 >> 19) ^ t ^ (t >> 8); return s3; }
		static float Next01() => (Next() & 0x007FFFFF) / 8388607.0f;
		public static float value => Next01();
		public static float Range(float min, float max) { float t = Next01(); return t * min + (1.0f - t) * max; }
		public static int Range(int min, int max) { if (min == max) return min; uint r = Next(); if (max > min) return min + (int)(r % (uint)(max - min)); return min - (int)(r % (uint)(min - max)); }
		public static Vector3 insideUnitSphere { get { Vector3 v; do { v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)); } while (v.sqrMagnitude > 1f); return v; } }
		public static Vector3 onUnitSphere => insideUnitSphere.normalized;
		public static Vector2 insideUnitCircle { get { Vector2 v; do { v = new Vector2(Range(-1f, 1f), Range(-1f, 1f)); } while (v.sqrMagnitude > 1f); return v; } }
		public static Quaternion rotation => Quaternion.Normalize(new Quaternion(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)));
		public static Quaternion rotationUniform => rotation;
	}
}

// --- AnimationCurve / Keyframe (tag shim-checkpoint: UnityShim/Assets.cs) ---
namespace CW.MathRef
{
	using System.Linq;
	using WrapMode = CW.Port.WrapMode;
	public struct Keyframe
	{
		public float time, value, inTangent, outTangent;
		public int tangentMode;
		public Keyframe(float time, float value) { this.time = time; this.value = value; inTangent = 0; outTangent = 0; tangentMode = 0; }
		public Keyframe(float time, float value, float inTangent, float outTangent) { this.time = time; this.value = value; this.inTangent = inTangent; this.outTangent = outTangent; tangentMode = 0; }
	}

	[Serializable]
	public sealed class AnimationCurve
	{
		Keyframe[] m_Keys;
		public WrapMode preWrapMode { get; set; } = WrapMode.ClampForever;
		public WrapMode postWrapMode { get; set; } = WrapMode.ClampForever;
		public AnimationCurve(params Keyframe[] keys) { m_Keys = keys ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); }
		public AnimationCurve() { m_Keys = Array.Empty<Keyframe>(); }
		public Keyframe[] keys { get => (Keyframe[])m_Keys.Clone(); set { m_Keys = value ?? Array.Empty<Keyframe>(); Array.Sort(m_Keys, (a, b) => a.time.CompareTo(b.time)); } }
		public int length => m_Keys.Length;
		public Keyframe this[int index] => m_Keys[index];
		public int AddKey(float time, float value) => AddKey(new Keyframe(time, value));
		public int AddKey(Keyframe key) { var l = m_Keys.ToList(); if (l.Any(k => k.time == key.time)) return -1; l.Add(key); l.Sort((a, b) => a.time.CompareTo(b.time)); m_Keys = l.ToArray(); return Array.IndexOf(m_Keys, key); }
		public int MoveKey(int index, Keyframe key) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); return AddKey(key); }
		public void RemoveKey(int index) { var l = m_Keys.ToList(); l.RemoveAt(index); m_Keys = l.ToArray(); }
		public void SmoothTangents(int index, float weight) { }
		public float Evaluate(float time)
		{
			int n = m_Keys.Length;
			if (n == 0) return 0f;
			if (n == 1) return m_Keys[0].value;
			float t0 = m_Keys[0].time, t1 = m_Keys[n - 1].time, len = t1 - t0;
			if (time < t0) time = Wrap(time, t0, len, preWrapMode, true);
			else if (time > t1) time = Wrap(time, t0, len, postWrapMode, false);
			if (time <= t0) return m_Keys[0].value;
			if (time >= t1) return m_Keys[n - 1].value;
			int i = 0; while (i < n - 2 && time >= m_Keys[i + 1].time) i++;
			var a = m_Keys[i]; var b = m_Keys[i + 1];
			float dt = b.time - a.time;
			if (float.IsInfinity(a.outTangent) || float.IsInfinity(b.inTangent)) return a.value; // stepped
			float s = (time - a.time) / dt;
			float s2 = s * s, s3 = s2 * s;
			float h00 = 2 * s3 - 3 * s2 + 1, h10 = s3 - 2 * s2 + s, h01 = -2 * s3 + 3 * s2, h11 = s3 - s2;
			return h00 * a.value + h10 * dt * a.outTangent + h01 * b.value + h11 * dt * b.inTangent;
		}
		static float Wrap(float time, float t0, float len, WrapMode mode, bool pre)
		{
			if (len <= 0f) return t0;
			switch (mode)
			{
				case WrapMode.Loop: return t0 + Mathf.Repeat(time - t0, len);
				case WrapMode.PingPong: return t0 + Mathf.PingPong(time - t0, len);
				default: return pre ? t0 : t0 + len;
			}
		}
		public static AnimationCurve Linear(float timeStart, float valueStart, float timeEnd, float valueEnd) { float tan = (valueEnd - valueStart) / (timeEnd - timeStart); return new AnimationCurve(new Keyframe(timeStart, valueStart, 0, tan), new Keyframe(timeEnd, valueEnd, tan, 0)); }
		public static AnimationCurve EaseInOut(float timeStart, float valueStart, float timeEnd, float valueEnd) => new AnimationCurve(new Keyframe(timeStart, valueStart, 0, 0), new Keyframe(timeEnd, valueEnd, 0, 0));
	}
}
