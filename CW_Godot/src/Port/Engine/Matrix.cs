using CW.Port;
using CW.UI;
using System;

namespace CW.Port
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
		public static Matrix4x4 operator *(Matrix4x4 lhs, Matrix4x4 rhs) => CW.Port.GM.U(CW.Port.GM.P(lhs) * CW.Port.GM.P(rhs));
		public static Vector4 operator *(Matrix4x4 lhs, Vector4 v) => CW.Port.GM.U(CW.Port.GM.P(lhs) * CW.Port.GM.V(v));
		public Vector3 MultiplyPoint(Vector3 p) { var h = CW.Port.GM.P(this) * new Godot.Vector4(p.x, p.y, p.z, 1f); float w = 1F / h.W; return new Vector3(h.X * w, h.Y * w, h.Z * w); }
		public Vector3 MultiplyPoint3x4(Vector3 p) { var h = CW.Port.GM.P(this) * new Godot.Vector4(p.x, p.y, p.z, 1f); return new Vector3(h.X, h.Y, h.Z); }
		public Vector3 MultiplyVector(Vector3 v) { var h = CW.Port.GM.P(this) * new Godot.Vector4(v.x, v.y, v.z, 0f); return new Vector3(h.X, h.Y, h.Z); }
		public static Matrix4x4 Scale(Vector3 v) => new Matrix4x4 { m00 = v.x, m11 = v.y, m22 = v.z, m33 = 1 };
		public static Matrix4x4 Translate(Vector3 v) { Matrix4x4 m = identity; m.m03 = v.x; m.m13 = v.y; m.m23 = v.z; return m; }
		/// rotation matrix of q (Godot's Basis from a quaternion; q normalised as Unity's matrix of a unit quaternion)
		public static Matrix4x4 Rotate(Quaternion q) => CW.Port.GM.U(new Godot.Projection(new Godot.Transform3D(new Godot.Basis(CW.Port.GM.Q(q)), Godot.Vector3.Zero)));
		public static Matrix4x4 TRS(Vector3 pos, Quaternion q, Vector3 s) => CW.Port.GM.U(new Godot.Projection(new Godot.Transform3D(new Godot.Basis(CW.Port.GM.Q(q)) * Godot.Basis.FromScale(CW.Port.GM.V(s)), CW.Port.GM.V(pos))));   // T * R * S
		public void SetTRS(Vector3 pos, Quaternion q, Vector3 s) { this = TRS(pos, q, s); }
		public static Matrix4x4 Ortho(float left, float right, float bottom, float top, float zNear, float zFar) => CW.Port.GM.U(Godot.Projection.CreateOrthogonal(left, right, bottom, top, zNear, zFar));
		/// OpenGL-style projection (depth -1..1, m32 = -1): Godot's CreatePerspective (vertical fov in degrees)
		public static Matrix4x4 Perspective(float fov, float aspect, float zNear, float zFar) => CW.Port.GM.U(Godot.Projection.CreatePerspective(fov, aspect, zNear, zFar, false));
		public Matrix4x4 transpose { get { var p = CW.Port.GM.P(this); return CW.Port.GM.U(new Godot.Projection(new Godot.Vector4(p.X.X, p.Y.X, p.Z.X, p.W.X), new Godot.Vector4(p.X.Y, p.Y.Y, p.Z.Y, p.W.Y), new Godot.Vector4(p.X.Z, p.Y.Z, p.Z.Z, p.W.Z), new Godot.Vector4(p.X.W, p.Y.W, p.Z.W, p.W.W))); } }
		public static Matrix4x4 Transpose(Matrix4x4 m) => m.transpose;
		public Matrix4x4 inverse => Inverse(this);
		/// Godot's Projection inverse; a singular matrix gives Unity's zero matrix
		public static Matrix4x4 Inverse(Matrix4x4 m) { var p = CW.Port.GM.P(m); return p.Determinant() == 0f ? zero : CW.Port.GM.U(p.Inverse()); }
		public bool isIdentity => this == identity;
		// perf: field by field in index order (same comparisons as the indexer loop, no switch per element)
		public static bool operator ==(Matrix4x4 lhs, Matrix4x4 rhs) =>
			lhs.m00 == rhs.m00 && lhs.m10 == rhs.m10 && lhs.m20 == rhs.m20 && lhs.m30 == rhs.m30 &&
			lhs.m01 == rhs.m01 && lhs.m11 == rhs.m11 && lhs.m21 == rhs.m21 && lhs.m31 == rhs.m31 &&
			lhs.m02 == rhs.m02 && lhs.m12 == rhs.m12 && lhs.m22 == rhs.m22 && lhs.m32 == rhs.m32 &&
			lhs.m03 == rhs.m03 && lhs.m13 == rhs.m13 && lhs.m23 == rhs.m23 && lhs.m33 == rhs.m33;
		public static bool operator !=(Matrix4x4 lhs, Matrix4x4 rhs) => !(lhs == rhs);
		public override bool Equals(object o) => o is Matrix4x4 m && this == m;
		public bool Equals(Matrix4x4 m) => this == m;
		public override int GetHashCode() => GetColumn(0).GetHashCode() ^ (GetColumn(1).GetHashCode() << 2) ^ (GetColumn(2).GetHashCode() >> 2) ^ (GetColumn(3).GetHashCode() >> 1);
	}

	/// Unity's Random: xorshift128, seeded with the Mersenne-Twister style init (1812433253) Unity uses.
	public static class Random
	{
		static uint s0, s1, s2, s3;
		static Random() { InitState(CW.Dev.Oracle.Clock ? 0 : Environment.TickCount); }   // --cw-oracle-clock: as MatchServerRs (UnityRandom::new(0))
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
