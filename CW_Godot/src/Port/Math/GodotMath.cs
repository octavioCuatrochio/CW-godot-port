using G = Godot;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// The UnityEngine math types (Vector2/3/4, Quaternion, Matrix4x4, Mathf) compute with Godot's math (REWRITE 4.1).
	/// These are plain component copies in the SAME space (no axis mirroring: game math stays in Unity space; the
	/// mirror into Godot's scene space happens only in the bridges, Transform.ToGodot etc.).
	/// Unity's Matrix4x4 (mRC, column vectors) and Godot's Projection (columns X..W) are both column-major.
	/// Verified against the Unity-reference implementation by `--cw-selftest` case "math" (Port/Math/MathRef.cs).
	internal static class GM
	{
		public static G.Vector2 V(Vector2 v) => new(v.x, v.y);
		public static Vector2 U(G.Vector2 v) => new(v.X, v.Y);
		public static G.Vector3 V(Vector3 v) => new(v.x, v.y, v.z);
		public static Vector3 U(G.Vector3 v) => new(v.X, v.Y, v.Z);
		public static G.Vector4 V(Vector4 v) => new(v.x, v.y, v.z, v.w);
		public static Vector4 U(G.Vector4 v) => new(v.X, v.Y, v.Z, v.W);
		public static G.Quaternion Q(Quaternion q) => new(q.x, q.y, q.z, q.w);
		public static Quaternion U(G.Quaternion q) => new(q.X, q.Y, q.Z, q.W);
		public static G.Projection P(in Matrix4x4 m) => new(
			new G.Vector4(m.m00, m.m10, m.m20, m.m30), new G.Vector4(m.m01, m.m11, m.m21, m.m31),
			new G.Vector4(m.m02, m.m12, m.m22, m.m32), new G.Vector4(m.m03, m.m13, m.m23, m.m33));
		public static Matrix4x4 U(in G.Projection p) => new Matrix4x4
		{
			m00 = p.X.X, m10 = p.X.Y, m20 = p.X.Z, m30 = p.X.W, m01 = p.Y.X, m11 = p.Y.Y, m21 = p.Y.Z, m31 = p.Y.W,
			m02 = p.Z.X, m12 = p.Z.Y, m22 = p.Z.Z, m32 = p.Z.W, m03 = p.W.X, m13 = p.W.Y, m23 = p.W.Z, m33 = p.W.W,
		};
		/// Unity basis columns (right, up, forward) -> rotation. Godot's Basis->Quaternion conversion; the columns are
		/// Unity's axes as they are (Unity space), so +Z forward is kept.
		public static Quaternion FromColumns(Vector3 r, Vector3 u, Vector3 f) => U(new G.Basis(V(r), V(u), V(f)).GetRotationQuaternion());
	}
}
