using System;
using System.Numerics;

namespace CW.Port
{
	/// REWRITE.md "Baked clips": an AnimationClip's transform curves sampled once, at load, into frame-major rows, so a
	/// state's pose at any time is one cubic Hermite between two contiguous rows (System.Numerics.Vector, portable), with
	/// no key search and no per-curve call. A row holds each animated component's value, its slope after the row and its
	/// slope before it (x the row spacing): Unity's own segment formula, so a curve whose keys sit on the row grid (the
	/// shipped clips, but 1,061 curves) is reproduced exactly; linear rows needed 8x the rate for sharp end tangents.
	///
	/// - Components: every curve component (position x/y/z, rotation x/y/z/w, scale x/y/z) in clip curve order.
	/// - Constant components (the exact curve never moves) are kept as a value, the others are baked: row f holds each
	///   animated component's exact Unity value (AnimationCurve.Evaluate) and slopes (AnimationCurve.Slopes) at t = f / Rate. Rate starts at the clip's
	///   sample rate (keys sit on that grid in the shipped clips) and doubles while any component misses the tolerance.
	/// - Tolerance (user: within 1 % of Unity): between two rows the interpolated value is compared with the exact curve at 3
	///   points per interval; the error relative to the component's range over the clip must stay within Tolerance. The
	///   range has a floor (RangeFloor: 0.01 quaternion units for rotations, 0.01 m for position and scale), so a channel
	///   that barely moves is allowed 1e-4 (about 0.01 degree, 0.1 mm) instead of 1 % of its noise; with the first floor
	///   (1e-4 for all) 159 of 186 clips doubled their rate for errors of ~0.005 degree. MaxError: the worst after the bake.
	///
	/// Immutable once built (main thread, AnimationBatch.Defer / AnimationRig.Prepare); job threads only read it.
	internal sealed class ClipBake
	{
		internal const float Tolerance = 0.01f, RangeFloor = 0.01f;
		const int MaxMult = 8;
		static readonly int W = Vector<float>.Count;

		internal float Rate;          // rows per second
		internal int Frames;          // rows (>= 2)
		internal int Stride;          // floats per row (animated components, padded to the vector width)
		internal int Animated, Constants;
		internal float[] Rows;        // Frames * 3 * Stride: per row [values][out slopes * h][in slopes * h]
		internal float[] ConstVals;   // sample-buffer tail [Stride, Stride + Constants)
		internal int[] CurveBase;     // curve -> first entry in Slot
		internal int[] Slot;          // component -> index in a sample buffer (animated: < Stride, constant: >= Stride)
		internal float MaxError;      // worst relative error (vs the exact curve), after the bake
		internal int Mult;            // Rate / clip sample rate
		internal int BufferLength => Stride + Constants;

		internal static ClipBake Build(AnimationClip clip)
		{
			var curves = clip.m_Curves;
			float len = Math.Max(clip.length, 0f);
			float baseRate = clip.frameRate > 0f ? clip.frameRate : 30f;
			// components in clip order
			int n = 0; var curveBase = new int[curves.Count];
			for (int ci = 0; ci < curves.Count; ci++) { curveBase[ci] = n; n += Comps(curves[ci]); }
			var curveOf = new int[n]; var compOf = new int[n];
			for (int ci = 0, k = 0; ci < curves.Count; ci++) for (int j = 0; j < Comps(curves[ci]); j++, k++) { curveOf[k] = ci; compOf[k] = j; }
			AnimationCurve Curve(int k) { var c = curves[curveOf[k]].c; int j = compOf[k]; return j < c.Length ? c[j] : null; }
			float Exact(int k, float t) { var c = Curve(k); return c != null ? c.Evaluate(t) : 0f; }

			for (int mult = 1; ; mult *= 2)
			{
				float rate = baseRate * mult;
				int frames = Math.Max(2, (int)Math.Ceiling(len * rate - 1e-3f) + 1);
				// exact values on the grid and at the check points; constant = no movement at all
				var grid = new float[n][]; var gout = new float[n][]; var gin = new float[n][]; var animated = new bool[n]; var range = new float[n];
				float h = 1f / rate;
				for (int k = 0; k < n; k++)
				{
					var g = grid[k] = new float[frames]; var go = gout[k] = new float[frames]; var gi = gin[k] = new float[frames];
					var cv = Curve(k);
					if (cv != null) for (int f = 0; f < frames; f++) { cv.Slopes(f / rate, out float si, out float so, h * 1e-3f); gi[f] = si * h; go[f] = so * h; }
					float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
					for (int f = 0; f < frames; f++) { float v = g[f] = Exact(k, f / rate); lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
					for (int f = 0; f + 1 < frames; f++)
						for (int q = 1; q <= 3; q++) { float v = Exact(k, (f + q * 0.25f) / rate); lo = Math.Min(lo, v); hi = Math.Max(hi, v); }
					range[k] = hi - lo;
					animated[k] = hi != lo;
				}
				// tolerance check of the Hermite rows
				float worst = 0f;
				for (int k = 0; k < n; k++)
				{
					if (!animated[k]) continue;
					float scale = 1f / Math.Max(range[k], RangeFloor);
					var g = grid[k]; var go = gout[k]; var gi = gin[k];
					for (int f = 0; f + 1 < frames; f++)
						for (int q = 1; q <= 3; q++)
						{
							float a = q * 0.25f;
							Basis(a, out float h00, out float h10, out float h01, out float h11);
							float v = h00 * g[f] + h10 * go[f] + h01 * g[f + 1] + h11 * gi[f + 1];
							float e = Math.Abs(v - Exact(k, (f + a) / rate)) * scale;
							if (e > worst) worst = e;
						}
				}
				if (worst > Tolerance && mult < MaxMult) continue;
				// layout
				var b = new ClipBake { Rate = rate, Frames = frames, Mult = mult, MaxError = worst, CurveBase = curveBase, Slot = new int[n] };
				for (int k = 0; k < n; k++) if (animated[k]) b.Animated++; else b.Constants++;
				b.Stride = Math.Max(W, (b.Animated + W - 1) / W * W);
				b.Rows = new float[frames * 3 * b.Stride]; b.ConstVals = new float[b.Constants];
				int ai = 0, ki = 0;
				for (int k = 0; k < n; k++)
				{
					if (animated[k])
					{
						for (int f = 0; f < frames; f++)
						{
							int r = f * 3 * b.Stride + ai;
							b.Rows[r] = grid[k][f]; b.Rows[r + b.Stride] = gout[k][f]; b.Rows[r + 2 * b.Stride] = gin[k][f];
						}
						b.Slot[k] = ai++;
					}
					else { b.ConstVals[ki] = grid[k][0]; b.Slot[k] = b.Stride + ki++; }
				}
				Stats(b);
				return b;
			}
		}
		static int Comps(AnimationClip.TransformCurve tc) => tc.kind == 1 ? 4 : 3;
		/// Unity's Hermite basis (AnimationCurve.Evaluate's float steps)
		static void Basis(float s, out float h00, out float h10, out float h01, out float h11)
		{
			float s2 = s * s, s3 = s2 * s;
			h00 = 2 * s3 - 3 * s2 + 1; h10 = s3 - 2 * s2 + s; h01 = -2 * s3 + 3 * s2; h11 = s3 - s2;
		}

		/// a sample buffer for this clip: constants in place (the animated block is written by Sample)
		internal float[] NewBuffer()
		{
			var buf = new float[BufferLength];
			Array.Copy(ConstVals, 0, buf, Stride, Constants);
			return buf;
		}

		/// the clip at time t (already wrapped to [0, length] by the state) into buf's animated block
		internal void Sample(float t, float[] buf)
		{
			if (Animated == 0) return;
			float x = t * Rate;
			int i = x <= 0f ? 0 : (int)x;
			if (i > Frames - 2) i = Frames - 2;
			float a = x - i; if (a < 0f) a = 0f; else if (a > 1f) a = 1f;
			Basis(a, out float h00, out float h10, out float h01, out float h11);
			int st = Stride, r0 = i * 3 * st, r1 = r0 + 3 * st;
			var rows = Rows;
			var w00 = new Vector<float>(h00); var w10 = new Vector<float>(h10); var w01 = new Vector<float>(h01); var w11 = new Vector<float>(h11);
			for (int j = 0; j < st; j += W)
			{
				var v = w00 * new Vector<float>(rows, r0 + j) + w10 * new Vector<float>(rows, r0 + st + j)
					+ w01 * new Vector<float>(rows, r1 + j) + w11 * new Vector<float>(rows, r1 + 2 * st + j);
				v.CopyTo(buf, j);
			}
		}

		// ---- --cw-debug summary of everything baked so far
		static readonly object s_Lock = new();
		internal static long BakedClips, BakedComponents, BakedConstant, BakedBytes, Raised;
		internal static float WorstError;
		static void Stats(ClipBake b)
		{
			lock (s_Lock)
			{
				BakedClips++; BakedComponents += b.Animated + b.Constants; BakedConstant += b.Constants;
				BakedBytes += (long)b.Rows.Length * 4 + b.ConstVals.Length * 4 + b.Slot.Length * 4;
				if (b.Mult > 1) Raised++;
				if (b.MaxError > WorstError) WorstError = b.MaxError;
			}
		}
		internal static string Report()
			=> BakedClips == 0 ? null : $"[anim-bake] {BakedClips} clips, {BakedComponents} components ({BakedConstant} constant), {BakedBytes / 1024} KiB, {Raised} clips above the base rate, worst error {WorstError * 100:F3} % of range";
	}
}
