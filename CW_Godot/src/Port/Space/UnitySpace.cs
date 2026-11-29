using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// REWRITE 4.1b-2: the game runs in GODOT space (right-handed; a Unity point (x,y,z) is (-x,y,z) here). Values
	/// that come from the original Unity data (scenes, prefabs, clips, serialized fields, terrain), and values handed to
	/// the Unity-compiled shaders (which see Unity space, _tools/arb2gd.py), cross the x-mirror S = diag(-1,1,1) here.
	/// S is its own inverse, so each function converts both ways.
	///   point / direction / position offset : (x,y,z)   -> (-x, y, z)
	///   rotation (quaternion)              : (x,y,z,w) -> (x, -y, -z, w)   (S R S)
	///   Euler angles (Unity Z-X-Y order)   : (x,y,z)   -> (x, -y, -z)
	///   rotation axis with an angle        : axis -> S axis, angle -> -angle
	///   scale / size / extents             : unchanged
	internal static class UnitySpace
	{
		/// cameras, shadow cameras and the audio listener look along Unity's +Z; a Godot Camera3D/AudioListener3D looks along -Z:
		/// their basis is the Transform's rotation times this half turn about Y
		internal static readonly Godot.Basis LookFlip = new(Godot.Vector3.Up, Godot.Mathf.Pi);
		public static Vector3 Point(Vector3 v) => new Vector3(-v.x, v.y, v.z);
		public static Quaternion Rotation(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
		public static Vector3 Euler(Vector3 e) => new Vector3(e.x, -e.y, -e.z);
		public static Vector4 Point4(Vector4 v) => new Vector4(-v.x, v.y, v.z, v.w);
		// ------------------------------------------------------------ shader edge
		/// The generated shaders run in Unity space (_tools/arb2gd.py). Game-set parameters that are world-space
		/// directions/points or world matrices cross the mirror here (the game code sets them in Godot space); all others
		/// (screen-space, colours, scalars, sizes) pass unchanged. From the 86 SetVector/SetMatrix sites of the game:
		static readonly System.Collections.Generic.HashSet<string> s_WorldVectors = new() { "_YVec0", "_YVec1", "_WorldLightDir", "_CameraWS" };   // _SnowMapStart: a box min corner, computed in Unity space by WinterScript
		internal static Vector4 ShaderVector(string name, Vector4 v) => s_WorldVectors.Contains(name) ? Point4(v) : v;
		internal static Matrix4x4 ShaderMatrix(string name, Matrix4x4 m)
		{
			switch (name)
			{
				case "_GFogCamToWorld": m.m00 = -m.m00; m.m01 = -m.m01; m.m02 = -m.m02; m.m03 = -m.m03; return m;   // Unity camera space -> Godot world: S M (row x flips)
				case "_FrustumCornersWS": m.m00 = -m.m00; m.m10 = -m.m10; m.m20 = -m.m20; m.m30 = -m.m30; return m;   // rows are world rays: x flips
				default: return m;
			}
		}
		public static Matrix4x4 Matrix(Matrix4x4 m)
		{
			// S M S: negate the entries whose row or column (but not both) is x
			m.m01 = -m.m01; m.m02 = -m.m02; m.m03 = -m.m03; m.m10 = -m.m10; m.m20 = -m.m20; m.m30 = -m.m30;
			return m;
		}
	}
}
