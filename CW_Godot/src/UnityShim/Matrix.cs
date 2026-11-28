using System;

namespace UnityEngine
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
