using CW.Port;
using CW.UI;
// UnityEngine compatibility layer for the decompiled Contract Wars code.
// Math types follow Unity's reference implementation (UnityCsReference) so game logic produces the same numbers.
// All of this runs in UNITY space (left-handed, +X right); conversion to Godot happens only in the scene bridge.
using System;

namespace CW.Port
{
	public static class Mathf
	{
		public const float PI = 3.14159274f;
		public const float Infinity = float.PositiveInfinity;
		public const float NegativeInfinity = float.NegativeInfinity;
		public const float Deg2Rad = PI * 2f / 360f;
		public const float Rad2Deg = 1f / Deg2Rad;
		public static readonly float Epsilon = float.Epsilon;

		public static float Sin(float f) => Godot.Mathf.Sin(f);
		public static float Cos(float f) => Godot.Mathf.Cos(f);
		public static float Tan(float f) => Godot.Mathf.Tan(f);
		public static float Asin(float f) => Godot.Mathf.Asin(f);
		public static float Acos(float f) => Godot.Mathf.Acos(f);
		public static float Atan(float f) => Godot.Mathf.Atan(f);
		public static float Atan2(float y, float x) => Godot.Mathf.Atan2(y, x);
		public static float Sqrt(float f) => Godot.Mathf.Sqrt(f);
		public static float Abs(float f) => Godot.Mathf.Abs(f);
		public static int Abs(int value) => Math.Abs(value);
		public static float Min(float a, float b) => a < b ? a : b;
		public static float Min(params float[] values) { if (values.Length == 0) return 0; float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i]; return m; }
		public static int Min(int a, int b) => a < b ? a : b;
		public static int Min(params int[] values) { if (values.Length == 0) return 0; int m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] < m) m = values[i]; return m; }
		public static float Max(float a, float b) => a > b ? a : b;
		public static float Max(params float[] values) { if (values.Length == 0) return 0; float m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i]; return m; }
		public static int Max(int a, int b) => a > b ? a : b;
		public static int Max(params int[] values) { if (values.Length == 0) return 0; int m = values[0]; for (int i = 1; i < values.Length; i++) if (values[i] > m) m = values[i]; return m; }
		public static float Pow(float f, float p) => Godot.Mathf.Pow(f, p);
		public static float Exp(float power) => Godot.Mathf.Exp(power);
		public static float Log(float f, float p) => (float)Math.Log(f, p);
		public static float Log(float f) => Godot.Mathf.Log(f);
		public static float Log10(float f) => MathF.Log10(f);   // Godot.Mathf has no Log10
		public static float Ceil(float f) => Godot.Mathf.Ceil(f);
		public static float Floor(float f) => Godot.Mathf.Floor(f);
		public static float Round(float f) => Godot.Mathf.Round(f);   // half to even, as Unity (Math.Round)
		public static int CeilToInt(float f) => Godot.Mathf.CeilToInt(f);
		public static int FloorToInt(float f) => Godot.Mathf.FloorToInt(f);
		public static int RoundToInt(float f) => Godot.Mathf.RoundToInt(f);
		public static float Sign(float f) => f >= 0f ? 1f : -1f;
		public static float Clamp(float value, float min, float max) => Godot.Mathf.Clamp(value, min, max);
		public static int Clamp(int value, int min, int max) => Godot.Mathf.Clamp(value, min, max);
		public static float Clamp01(float value) { if (value < 0f) return 0f; if (value > 1f) return 1f; return value; }
		public static float Lerp(float a, float b, float t) => Godot.Mathf.Lerp(a, b, Clamp01(t));   // Unity clamps t
		public static float LerpUnclamped(float a, float b, float t) => Godot.Mathf.Lerp(a, b, t);
		public static float LerpAngle(float a, float b, float t) { float delta = Repeat(b - a, 360); if (delta > 180) delta -= 360; return a + delta * Clamp01(t); }
		public static float MoveTowards(float current, float target, float maxDelta) => Godot.Mathf.MoveToward(current, target, maxDelta);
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
		public static float InverseLerp(float a, float b, float value) => a != b ? Clamp01(Godot.Mathf.InverseLerp(a, b, value)) : 0.0f;   // Unity clamps; a == b gives 0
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
