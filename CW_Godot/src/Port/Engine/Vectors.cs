using CW.Port;
using CW.UI;
// Unity value types, ported from UnityCsReference semantics (same epsilons, same Euler convention ZXY).
using System;
using System.Globalization;

namespace CW.Port
{
	[Serializable]
	public struct Vector2 : IEquatable<Vector2>
	{
		public float x, y;
		public const float kEpsilon = 0.00001F;
		public Vector2(float x, float y) { this.x = x; this.y = y; }
		public float this[int index] { get => index switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() }; set { if (index == 0) x = value; else if (index == 1) y = value; else throw new IndexOutOfRangeException(); } }
		public void Set(float newX, float newY) { x = newX; y = newY; }
		public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => CW.Port.GM.U(CW.Port.GM.V(a).Lerp(CW.Port.GM.V(b), Mathf.Clamp01(t)));   // Unity clamps t, Godot does not
		public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDistanceDelta) => CW.Port.GM.U(CW.Port.GM.V(current).MoveToward(CW.Port.GM.V(target), maxDistanceDelta));
		public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
		public void Scale(Vector2 scale) { x *= scale.x; y *= scale.y; }
		public void Normalize() { float mag = magnitude; if (mag > kEpsilon) this = this / mag; else this = zero; }
		public Vector2 normalized { get { Vector2 v = new Vector2(x, y); v.Normalize(); return v; } }
		public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1})", x, y);
		public string ToString(string format) => string.Format(CultureInfo.InvariantCulture, "({0}, {1})", x.ToString(format, CultureInfo.InvariantCulture), y.ToString(format, CultureInfo.InvariantCulture));
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2);
		public override bool Equals(object other) => other is Vector2 v && Equals(v);
		public bool Equals(Vector2 other) => x == other.x && y == other.y;
		public static float Dot(Vector2 lhs, Vector2 rhs) => CW.Port.GM.V(lhs).Dot(CW.Port.GM.V(rhs));
		public float magnitude => CW.Port.GM.V(this).Length();
		public float sqrMagnitude => CW.Port.GM.V(this).LengthSquared();
		public static float Angle(Vector2 from, Vector2 to) => (float)Math.Acos(Mathf.Clamp(Dot(from.normalized, to.normalized), -1F, 1F)) * Mathf.Rad2Deg;
		public static float Distance(Vector2 a, Vector2 b) => CW.Port.GM.V(a).DistanceTo(CW.Port.GM.V(b));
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
		public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => CW.Port.GM.U(CW.Port.GM.V(a).Lerp(CW.Port.GM.V(b), Mathf.Clamp01(t)));   // Unity clamps t, Godot does not
		public static Vector3 MoveTowards(Vector3 current, Vector3 target, float maxDistanceDelta) => CW.Port.GM.U(CW.Port.GM.V(current).MoveToward(CW.Port.GM.V(target), maxDistanceDelta));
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
		public static Vector3 Scale(Vector3 a, Vector3 b) => CW.Port.GM.U(CW.Port.GM.V(a) * CW.Port.GM.V(b));
		public void Scale(Vector3 scale) { x *= scale.x; y *= scale.y; z *= scale.z; }
		/// Unity's cross product for the game code, which runs in Godot space (mirrored, REWRITE 4.1b-2): the mirror
		/// reverses a cross product's sign, so the Unity result for mirrored inputs is rhs x lhs. CrossRaw: the geometric
		/// product (shim internals that build bases, and the Unity-space particle simulation).
		public static Vector3 Cross(Vector3 lhs, Vector3 rhs) => CrossRaw(rhs, lhs);
		internal static Vector3 CrossRaw(Vector3 lhs, Vector3 rhs) => CW.Port.GM.U(CW.Port.GM.V(lhs).Cross(CW.Port.GM.V(rhs)));
		public override int GetHashCode() => x.GetHashCode() ^ (y.GetHashCode() << 2) ^ (z.GetHashCode() >> 2);
		public override bool Equals(object other) => other is Vector3 v && Equals(v);
		public bool Equals(Vector3 other) => x == other.x && y == other.y && z == other.z;
		public static Vector3 Reflect(Vector3 inDirection, Vector3 inNormal)
		{
			// Unity Reflect = Godot Bounce (Godot Reflect mirrors across the plane). Godot requires a unit normal; Unity accepts any
			// (its formula: -2 * Dot(n, d) * n + d), so non-unit normals take Unity's formula
			var n = CW.Port.GM.V(inNormal);
			if (n.IsNormalized()) return CW.Port.GM.U(CW.Port.GM.V(inDirection).Bounce(n));
			float k = -2f * Dot(inNormal, inDirection);
			return new Vector3(k * inNormal.x + inDirection.x, k * inNormal.y + inDirection.y, k * inNormal.z + inDirection.z);
		}
		public static Vector3 Normalize(Vector3 value) { var g = CW.Port.GM.V(value); return g.Length() > kEpsilon ? CW.Port.GM.U(g.Normalized()) : zero; }   // Unity: zero below kEpsilon
		public void Normalize() { this = Normalize(this); }
		public Vector3 normalized => Normalize(this);
		public static float Dot(Vector3 lhs, Vector3 rhs) => CW.Port.GM.V(lhs).Dot(CW.Port.GM.V(rhs));
		public static Vector3 Project(Vector3 vector, Vector3 onNormal) { float sqrMag = Dot(onNormal, onNormal); if (sqrMag < Mathf.Epsilon) return zero; return onNormal * Dot(vector, onNormal) / sqrMag; }
		public static Vector3 Exclude(Vector3 excludeThis, Vector3 fromThat) => fromThat - Project(fromThat, excludeThis);
		public static Vector3 ProjectOnPlane(Vector3 vector, Vector3 planeNormal) => vector - Project(vector, planeNormal);
		public static float Angle(Vector3 from, Vector3 to) => (float)Math.Acos(Mathf.Clamp(Dot(from.normalized, to.normalized), -1F, 1F)) * Mathf.Rad2Deg;
		public static float Distance(Vector3 a, Vector3 b) => CW.Port.GM.V(a).DistanceTo(CW.Port.GM.V(b));
		public static Vector3 ClampMagnitude(Vector3 vector, float maxLength) { if (vector.sqrMagnitude > maxLength * maxLength) return vector.normalized * maxLength; return vector; }
		public static float Magnitude(Vector3 a) => CW.Port.GM.V(a).Length();
		public float magnitude => CW.Port.GM.V(this).Length();
		public static float SqrMagnitude(Vector3 a) => CW.Port.GM.V(a).LengthSquared();
		public float sqrMagnitude => CW.Port.GM.V(this).LengthSquared();
		public static Vector3 Min(Vector3 a, Vector3 b) => CW.Port.GM.U(CW.Port.GM.V(a).Min(CW.Port.GM.V(b)));
		public static Vector3 Max(Vector3 a, Vector3 b) => CW.Port.GM.U(CW.Port.GM.V(a).Max(CW.Port.GM.V(b)));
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
				float angle = (float)Math.Acos(Mathf.Clamp(dot, -1f, 1f)); Vector3 axis = CrossRaw(cn, tn);
				if (axis.sqrMagnitude < kEpsilon) axis = CrossRaw(cn, Math.Abs(cn.x) < 0.9f ? right : up);
				Quaternion q = Quaternion.AngleAxisRaw(Mathf.Min(maxRadiansDelta, angle) * Mathf.Rad2Deg, axis.normalized);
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
		public static Vector4 Lerp(Vector4 a, Vector4 b, float t) => CW.Port.GM.U(CW.Port.GM.V(a).Lerp(CW.Port.GM.V(b), Mathf.Clamp01(t)));
		public static Vector4 Scale(Vector4 a, Vector4 b) => new Vector4(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w);
		public static float Dot(Vector4 a, Vector4 b) => CW.Port.GM.V(a).Dot(CW.Port.GM.V(b));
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
		public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => CW.Port.GM.U(CW.Port.GM.Q(lhs) * CW.Port.GM.Q(rhs));
		/// Unity rotates with the rotation matrix of q (exact for unit quaternions, which Godot's q * v requires)
		public static Vector3 operator *(Quaternion rotation, Vector3 point)
		{
			var g = CW.Port.GM.Q(rotation);
			if (g.IsNormalized()) return CW.Port.GM.U(g * CW.Port.GM.V(point));   // Godot rotates by unit quaternions only
			float x = rotation.x * 2F, y = rotation.y * 2F, z = rotation.z * 2F;   // Unity: the matrix formula on any length
			float xx = rotation.x * x, yy = rotation.y * y, zz = rotation.z * z, xy = rotation.x * y, xz = rotation.x * z, yz = rotation.y * z;
			float wx = rotation.w * x, wy = rotation.w * y, wz = rotation.w * z;
			return new Vector3((1F - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z, (xy + wz) * point.x + (1F - (xx + zz)) * point.y + (yz - wx) * point.z, (xz - wy) * point.x + (yz + wx) * point.y + (1F - (xx + yy)) * point.z);
		}
		static bool IsEqualUsingDot(float dot) => dot > 1.0f - kEpsilon;
		public static bool operator ==(Quaternion lhs, Quaternion rhs) => IsEqualUsingDot(Dot(lhs, rhs));
		public static bool operator !=(Quaternion lhs, Quaternion rhs) => !(lhs == rhs);
		public static float Dot(Quaternion a, Quaternion b) => CW.Port.GM.Q(a).Dot(CW.Port.GM.Q(b));
		public static float Angle(Quaternion a, Quaternion b) { float dot = Mathf.Min(Mathf.Abs(Dot(a, b)), 1.0F); return IsEqualUsingDot(dot) ? 0.0f : Mathf.Acos(dot) * 2.0F * Mathf.Rad2Deg; }
		public static Quaternion Normalize(Quaternion q) { var g = CW.Port.GM.Q(q); return g.Length() < Mathf.Epsilon ? identity : CW.Port.GM.U(g.Normalized()); }
		public void Normalize() { this = Normalize(this); }
		public Quaternion normalized => Normalize(this);
		public static Quaternion Inverse(Quaternion rotation) { float n = Dot(rotation, rotation); if (n <= 0) return identity; float inv = 1f / n; return new Quaternion(-rotation.x * inv, -rotation.y * inv, -rotation.z * inv, rotation.w * inv); }
		/// Unity's AngleAxis for the game code in Godot space: the mirror reverses the sense of rotation, so the angle
		/// changes sign (axis as given: already a Godot-space vector). AngleAxisRaw: the geometric rotation.
		public static Quaternion AngleAxis(float angle, Vector3 axis) => AngleAxisRaw(-angle, axis);
		internal static Quaternion AngleAxisRaw(float angle, Vector3 axis)
		{
			var g = CW.Port.GM.V(axis); if (g.Length() < 0.000001f) return identity;
			return CW.Port.GM.U(new Godot.Quaternion(g.Normalized(), angle * Mathf.Deg2Rad));
		}
		public void ToAngleAxis(out float angle, out Vector3 axis)
		{
			Quaternion q = this; if (Math.Abs(q.w) > 1.0f) q = Normalize(q);
			angle = 2.0f * (float)Math.Acos(Mathf.Clamp(q.w, -1f, 1f)) * Mathf.Rad2Deg;
			float den = (float)Math.Sqrt(1.0 - q.w * q.w);
			axis = den > 0.0001f ? new Vector3(q.x / den, q.y / den, q.z / den) : new Vector3(1, 0, 0);
			axis = -axis;   // AngleAxis(angle, axis) must give this rotation back (it negates the angle)
		}
		/// Unity Euler angles (the game keeps them in Unity's convention: network values, clamps, mouse look) to a rotation
		/// in Godot space: the mirror S Euler(x,y,z) S = Euler(x,-y,-z). EulerGui: Unity's own convention, no mirror (2D
		/// GUI matrices, which are not in the 3D world).
		public static Quaternion Euler(float x, float y, float z) => EulerRad(x * Mathf.Deg2Rad, -y * Mathf.Deg2Rad, -z * Mathf.Deg2Rad);
		internal static Quaternion EulerGui(float x, float y, float z) => EulerRad(x * Mathf.Deg2Rad, y * Mathf.Deg2Rad, z * Mathf.Deg2Rad);
		public static Quaternion Euler(Vector3 euler) => Euler(euler.x, euler.y, euler.z);
		/// Unity applies z, then x, then y (R = Ry * Rx * Rz): Godot's YXZ Euler order
		static Quaternion EulerRad(float x, float y, float z) => CW.Port.GM.U(Godot.Quaternion.FromEuler(new Godot.Vector3(x, y, z)));
		public Vector3 eulerAngles
		{
			get
			{
				// inverse of the Y*X*Z composition: Godot's YXZ Euler decomposition (radians)
				var e = new Godot.Basis(CW.Port.GM.Q(Normalize(this))).GetEuler(Godot.EulerOrder.Yxz);
				float ex = e.X, ey = -e.Y, ez = -e.Z;   // Unity angles of the mirrored rotation (see Euler)
				return new Vector3(MakePositive(ex * Mathf.Rad2Deg), MakePositive(ey * Mathf.Rad2Deg), MakePositive(ez * Mathf.Rad2Deg));
			}
			set { this = Euler(value); }
		}
		static float MakePositive(float deg) { float negativeFlip = -0.0001f, positiveFlip = 360.0f + negativeFlip; if (deg < negativeFlip) deg += 360.0f; else if (deg > positiveFlip) deg -= 360.0f; return deg; }
		public static Quaternion FromToRotation(Vector3 fromDirection, Vector3 toDirection)
		{
			Vector3 f = fromDirection.normalized, t = toDirection.normalized; float d = Vector3.Dot(f, t);
			if (d >= 1f - 1e-6f) return identity;
			if (d <= -1f + 1e-6f) { Vector3 axis = Vector3.CrossRaw(Vector3.right, f); if (axis.sqrMagnitude < 1e-6f) axis = Vector3.CrossRaw(Vector3.up, f); return AngleAxisRaw(180f, axis.normalized); }
			return CW.Port.GM.U(new Godot.Quaternion(CW.Port.GM.V(f), CW.Port.GM.V(t)));   // Godot's shortest arc
		}
		public void SetFromToRotation(Vector3 fromDirection, Vector3 toDirection) { this = FromToRotation(fromDirection, toDirection); }
		public static Quaternion LookRotation(Vector3 forward) => LookRotation(forward, Vector3.up);
		public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
		{
			forward = forward.normalized; if (forward.sqrMagnitude < 1e-10f) return identity;
			Vector3 right = Vector3.CrossRaw(upwards, forward);
			if (right.sqrMagnitude < 1e-10f) return FromToRotation(Vector3.forward, forward);
			right.Normalize(); Vector3 up = Vector3.CrossRaw(forward, right);
			return FromBasis(right, up, forward);
		}
		public void SetLookRotation(Vector3 view) { this = LookRotation(view); }
		public void SetLookRotation(Vector3 view, Vector3 up) { this = LookRotation(view, up); }
		internal static Quaternion FromBasis(Vector3 r, Vector3 u, Vector3 f) => CW.Port.GM.FromColumns(r, u, f);
		public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => SlerpUnclamped(a, b, Mathf.Clamp01(t));
		/// Godot's slerp for unit quaternions (it rejects others); Unity's formula, which accepts any length (e.g. the
		/// additive animation delta), otherwise
		public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float t)
		{
			var ga = CW.Port.GM.Q(a); var gb = CW.Port.GM.Q(b);
			if (ga.IsNormalized() && gb.IsNormalized()) return CW.Port.GM.U(ga.Slerp(gb, t));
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
