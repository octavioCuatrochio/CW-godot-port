using System;
using System.Collections.Generic;

namespace CW.Port.Px
{
	/// One collider as PhysX sees it, in UNITY space (the port's x mirror undone: x negated, exact). Built lazily from the
	/// port's Collider and rebuilt when its Transform moves or the collider changes (PhysicsBridge.Refresh -> Invalidate).
	internal sealed class PxShape
	{
		public const int Sphere = 1, Box = 2, Capsule = 3, Mesh = 6, Terrain = 7;
		public Collider col;
		public int kind;
		public bool dynamic;
		public long version = -1;
		public bool dirty = true;
		public V3 min, max;
		// sphere / capsule (a == b for a sphere)
		public V3 a, b; public float r;
		// box
		public V3[] corners; public V3 boxCenter, boxX, boxY, boxZ, boxExt;
		public List<Tri> boxTris;
		// mesh
		public Tri[] tris; public Bvh bvh;
		// terrain (PhysX heightfield: rows = x resolution, columns = z resolution, tessFlag = 1 on every sample)
		public short[] samples; public int rows, cols; public float rowScale, colScale, hScale; public V3 origin;

		public V3 TerrainVertex(int idx)
		{
			int x = idx / cols, z = idx % cols;
			return new V3(origin.x + x * rowScale, origin.y + samples[idx] * hScale, origin.z + z * colScale);
		}
		/// FUN_00a8c370 with tessFlag = 1: first (v+C, v, v+C+1), second (v+1, v+C+1, v)
		public Tri TerrainTri(int cell, bool first)
		{
			int v = cell, C = cols;
			return first ? new Tri(TerrainVertex(v + C), TerrainVertex(v), TerrainVertex(v + C + 1))
			             : new Tri(TerrainVertex(v + 1), TerrainVertex(v + C + 1), TerrainVertex(v));
		}
		/// heightfield triangles whose bounds overlap [mn, mx], in PhysX order (row = x, then column = z, first then second)
		public void TerrainTrianglesIn(V3 mn, V3 mx, Action<Tri> add)
		{
			if (rows < 2 || cols < 2) return;
			int x0 = Math.Max(0, (int)Math.Floor((mn.x - origin.x) / rowScale)), x1 = Math.Min(rows - 2, (int)Math.Floor((mx.x - origin.x) / rowScale));
			int z0 = Math.Max(0, (int)Math.Floor((mn.z - origin.z) / colScale)), z1 = Math.Min(cols - 2, (int)Math.Floor((mx.z - origin.z) / colScale));
			for (int x = x0; x <= x1; x++)
				for (int z = z0; z <= z1; z++)
				{
					int v = x * cols + z;
					for (int k = 0; k < 2; k++)
					{
						var t = TerrainTri(v, k == 0);
						float lo = Math.Min(t.p0.y, Math.Min(t.p1.y, t.p2.y)), hi = Math.Max(t.p0.y, Math.Max(t.p1.y, t.p2.y));
						if (hi < mn.y || lo > mx.y) continue;
						add(t);
					}
				}
		}
	}

	/// static AABB tree over a mesh's world triangles
	internal sealed class Bvh
	{
		struct Node { public V3 min, max; public int left, right, start, count; }
		readonly List<Node> m_Nodes = new();
		readonly int[] m_Order;
		readonly Tri[] m_Tris;
		public Bvh(Tri[] tris)
		{
			m_Tris = tris; m_Order = new int[tris.Length];
			for (int i = 0; i < tris.Length; i++) m_Order[i] = i;
			if (tris.Length > 0) Build(0, tris.Length);
		}
		static void Bounds(in Tri t, out V3 mn, out V3 mx)
		{
			mn = new V3(Math.Min(t.p0.x, Math.Min(t.p1.x, t.p2.x)), Math.Min(t.p0.y, Math.Min(t.p1.y, t.p2.y)), Math.Min(t.p0.z, Math.Min(t.p1.z, t.p2.z)));
			mx = new V3(Math.Max(t.p0.x, Math.Max(t.p1.x, t.p2.x)), Math.Max(t.p0.y, Math.Max(t.p1.y, t.p2.y)), Math.Max(t.p0.z, Math.Max(t.p1.z, t.p2.z)));
		}
		int Build(int start, int count)
		{
			V3 mn = new(float.MaxValue, float.MaxValue, float.MaxValue), mx = new(float.MinValue, float.MinValue, float.MinValue);
			for (int i = start; i < start + count; i++)
			{
				Bounds(m_Tris[m_Order[i]], out var a, out var b);
				mn = new V3(Math.Min(mn.x, a.x), Math.Min(mn.y, a.y), Math.Min(mn.z, a.z)); mx = new V3(Math.Max(mx.x, b.x), Math.Max(mx.y, b.y), Math.Max(mx.z, b.z));
			}
			int idx = m_Nodes.Count;
			m_Nodes.Add(new Node { min = mn, max = mx, left = -1, right = -1, start = start, count = count });
			if (count <= 4) return idx;
			V3 ext = mx - mn; int axis = ext.x > ext.y ? (ext.x > ext.z ? 0 : 2) : (ext.y > ext.z ? 1 : 2);
			Array.Sort(m_Order, start, count, Comparer<int>.Create((p, q) =>
			{
				var tp = m_Tris[p]; var tq = m_Tris[q];
				return (tp.p0[axis] + tp.p1[axis] + tp.p2[axis]).CompareTo(tq.p0[axis] + tq.p1[axis] + tq.p2[axis]);
			}));
			int half = count / 2;
			int l = Build(start, half), r = Build(start + half, count - half);
			var n = m_Nodes[idx]; n.left = l; n.right = r; m_Nodes[idx] = n;
			return idx;
		}
		public void Query(V3 mn, V3 mx, Action<int> visit)
		{
			if (m_Nodes.Count == 0) return;
			var stack = new Stack<int>(); stack.Push(0);
			while (stack.Count > 0)
			{
				var n = m_Nodes[stack.Pop()];
				if (n.max.x < mn.x || n.min.x > mx.x || n.max.y < mn.y || n.min.y > mx.y || n.max.z < mn.z || n.min.z > mx.z) continue;
				if (n.left < 0)
				{
					for (int i = n.start; i < n.start + n.count; i++)
					{
						Bounds(m_Tris[m_Order[i]], out var a, out var b);
						if (b.x < mn.x || a.x > mx.x || b.y < mn.y || a.y > mx.y || b.z < mn.z || a.z > mx.z) continue;
						visit(m_Order[i]);
					}
					continue;
				}
				stack.Push(n.right); stack.Push(n.left);
			}
		}
	}

	internal static class PxWorld
	{
		static readonly Dictionary<Collider, PxShape> s_Shapes = new();
		internal static V3 U(Vector3 p) => new(-p.x, p.y, p.z);
		internal static Vector3 Port(V3 p) => new(-p.x, p.y, p.z);
		internal static Vector3 Port(D3 p) => new((float)-p.x, (float)p.y, (float)p.z);

		internal static void Invalidate(Collider c) { if (c != null && s_Shapes.TryGetValue(c, out var s)) s.dirty = true; }
		internal static void Remove(Collider c) { if (c != null) s_Shapes.Remove(c); }

		/// a collider PhysX would collide with: enabled, active, not destroyed
		internal static bool Live(Collider c) => c != null && !c.m_Destroyed && c.enabled && c.gameObject != null && c.gameObject.activeInHierarchy;

		/// Unity CharacterController capsule (FUN_004c9450): radius and PhysX (cylinder) height from the lossy scale
		internal static void ControllerSize(CharacterController cc, out float radius, out float height)
		{
			var s = cc.transform.lossyScale;
			float hh = Math.Max(1e-5f, Math.Abs(cc.height * s.y));
			float r = PxEngine.ControllerRadius(cc) * Math.Max(Math.Abs(s.z), Math.Abs(s.x));
			height = Math.Max(1e-5f, hh - (r + r));
			radius = Math.Max(1e-5f, r);
		}

		internal static PxShape Get(Collider c)
		{
			if (!s_Shapes.TryGetValue(c, out var s)) s_Shapes[c] = s = new PxShape { col = c };
			long ver = c.transform.WorldVersion;
			if (s.dirty || s.version != ver) { s.version = ver; s.dirty = false; if (!Build(s)) s.kind = 0; }
			return s.kind == 0 ? null : s;
		}

		static bool Build(PxShape s)
		{
			var c = s.col; var t = c.transform;
			s.dynamic = c.attachedRigidbody != null;
			switch (c)
			{
				case CharacterController cc:
				{
					// what scene queries see of a controller is NxCharacter's kinematic proxy actor, not the swept capsule:
					// CapsuleController creates it (0084d68b) and resizes it (setRadius 0084d2e9, setHeight 0084d339) at
					// 0.8 x radius and 0.8 x height, tagged 'CCTS' (other controllers skip it and use user capsules instead)
					ControllerSize(cc, out float r, out float h);
					r *= 0.8f; h *= 0.8f;
					if (!PxController.ProxyCenter(cc, out V3 ctr)) ctr = U(t.TransformPoint(cc.center));
					s.kind = PxShape.Capsule; s.r = r;
					s.a = ctr; s.a.y -= h * 0.5f; s.b = ctr; s.b.y += h * 0.5f;
					break;
				}
				case SphereCollider sp:
				{
					var sc = t.lossyScale;
					s.kind = PxShape.Sphere; s.r = sp.radius * Math.Max(Math.Abs(sc.x), Math.Max(Math.Abs(sc.y), Math.Abs(sc.z)));
					s.a = s.b = U(t.TransformPoint(sp.center));
					break;
				}
				case CapsuleCollider cp:
				{
					var sc = t.lossyScale; var a = new Vector3(Math.Abs(sc.x), Math.Abs(sc.y), Math.Abs(sc.z));
					float hs = cp.direction == 0 ? a.x : cp.direction == 2 ? a.z : a.y;
					float rs = cp.direction == 0 ? Math.Max(a.y, a.z) : cp.direction == 2 ? Math.Max(a.x, a.y) : Math.Max(a.x, a.z);
					float r = cp.radius * rs, half = Math.Max(0f, cp.height * hs * 0.5f - r);
					Vector3 axis = cp.direction == 0 ? Vector3.right : cp.direction == 2 ? Vector3.forward : Vector3.up;
					// the axis in world space (rotation only): the port's own convention, mirrored like any direction
					Vector3 w = (t.rotation * axis).normalized;   // Unity: the shape pose is the Transform's rotation (no inherited skew)
					Vector3 ctr = t.TransformPoint(cp.center);
					s.kind = PxShape.Capsule; s.r = r; s.a = U(ctr - w * half); s.b = U(ctr + w * half);
					break;
				}
				case BoxCollider bx:
				{
					s.kind = PxShape.Box;
					s.corners ??= new V3[8];
					// Unity's NxBox: centre = TransformPoint(center), orientation = transform.rotation, extents = size/2 * |lossyScale|
					// (a skew inherited from rotated, non-uniformly scaled parents is not represented, unlike TransformPoint)
					var sc = t.lossyScale;
					Vector3 h = new(Math.Abs(bx.size.x * sc.x) * 0.5f, Math.Abs(bx.size.y * sc.y) * 0.5f, Math.Abs(bx.size.z * sc.z) * 0.5f);
					Vector3 bc = t.TransformPoint(bx.center); var rot = t.rotation;
					Vector3 ax = rot * Vector3.right, ay = rot * Vector3.up, az = rot * Vector3.forward;
					for (int i = 0; i < 8; i++)
						s.corners[i] = U(bc + ax * ((i & 1) != 0 ? h.x : -h.x) + ay * ((i & 2) != 0 ? h.y : -h.y) + az * ((i & 4) != 0 ? h.z : -h.z));
					s.boxCenter = U(bc);
					V3 ex = s.corners[1] - s.corners[0], ey = s.corners[2] - s.corners[0], ez = s.corners[4] - s.corners[0];
					s.boxExt = new V3(ex.Magnitude * 0.5f, ey.Magnitude * 0.5f, ez.Magnitude * 0.5f);
					s.boxX = ex.Normalized(); s.boxY = ey.Normalized(); s.boxZ = ez.Normalized();
					s.boxTris ??= new List<Tri>(12); s.boxTris.Clear();
					PxSweeps.BoxTriangles(s.corners, s.boxCenter, s.boxTris);
					break;
				}
				case MeshCollider mc:
				{
					var m = mc.sharedMesh; if (m == null || m.m_Vertices.Length == 0) return false;
					var sc = t.lossyScale; bool flip = sc.x * sc.y * sc.z < 0f;
					var world = new V3[m.m_Vertices.Length];
					// Unity bakes the Transform's full world scale (Transform::GetWorldScale, skew included) into the cooked mesh and
					// poses it with position + rotation: together that is the full localToWorld matrix (unlike primitives, which
					// can only take |lossyScale|)
					for (int i = 0; i < world.Length; i++) world[i] = U(t.TransformPoint(m.m_Vertices[i]));
					var list = new List<Tri>();
					foreach (var idx in m.m_SubMeshes)
						for (int i = 0; i + 2 < idx.Length; i += 3)
						{
							// the port's mesh indices are the glb's: AssetRipper reverses Unity's winding when it mirrors x for glTF (front
							// faces CCW in Godot space). Back in Unity space Unity's own order is (i, i+2, i+1); with it the numeric normal
							// (p1-p0)x(p2-p0) is the front face PhysX keeps. Found live: the old order culled the true top of
							// old_sawmill's sarai_sm_lod platform and stood the player on its underside, 0.226 m below the server.
							var tri = new Tri(world[idx[i]], world[idx[i + 2]], world[idx[i + 1]]);
							list.Add(flip ? tri.Flipped() : tri);
						}
					s.kind = PxShape.Mesh; s.tris = list.ToArray(); s.bvh = new Bvh(s.tris);
					break;
				}
				case TerrainCollider tc:
				{
					var td = tc.terrainData; if (td?.m_Heights == null) return false;
					int w = td.heightmapWidth, hgt = td.heightmapHeight;
					if (s.samples == null || s.samples.Length != w * hgt)
					{
						s.samples = new short[w * hgt];
						for (int x = 0; x < w; x++) for (int z = 0; z < hgt; z++) s.samples[x * hgt + z] = (short)Math.Round(td.m_Heights[z, x] * 32766.0);
					}
					s.kind = PxShape.Terrain; s.rows = w; s.cols = hgt;
					s.rowScale = td.heightmapScale.x; s.colScale = td.heightmapScale.z; s.hScale = td.heightmapScale.y / 32766f;   // FUN_005782c0
					s.origin = U(t.position);
					break;
				}
				default: return false;
			}
			ComputeBounds(s);
			return true;
		}

		static void ComputeBounds(PxShape s)
		{
			V3 mn = new(float.MaxValue, float.MaxValue, float.MaxValue), mx = new(float.MinValue, float.MinValue, float.MinValue);
			void Add(V3 p) { mn = new V3(Math.Min(mn.x, p.x), Math.Min(mn.y, p.y), Math.Min(mn.z, p.z)); mx = new V3(Math.Max(mx.x, p.x), Math.Max(mx.y, p.y), Math.Max(mx.z, p.z)); }
			switch (s.kind)
			{
				case PxShape.Sphere: case PxShape.Capsule:
					var rr = new V3(s.r, s.r, s.r); Add(s.a - rr); Add(s.a + rr); Add(s.b - rr); Add(s.b + rr); break;
				case PxShape.Box: foreach (var p in s.corners) Add(p); break;
				case PxShape.Mesh: foreach (var t in s.tris) { Add(t.p0); Add(t.p1); Add(t.p2); } break;
				case PxShape.Terrain:
					short lo = short.MaxValue, hi = short.MinValue; foreach (var v in s.samples) { if (v < lo) lo = v; if (v > hi) hi = v; }
					Add(new V3(s.origin.x, s.origin.y + lo * s.hScale, s.origin.z));
					Add(new V3(s.origin.x + (s.rows - 1) * s.rowScale, s.origin.y + hi * s.hScale, s.origin.z + (s.cols - 1) * s.colScale));
					break;
			}
			if (mn.x > mx.x) { mn = mx = V3.Zero; }
			s.min = mn; s.max = mx;
		}

		internal static bool Overlaps(PxShape s, V3 mn, V3 mx)
			=> !(s.max.x < mn.x || s.min.x > mx.x || s.max.y < mn.y || s.min.y > mx.y || s.max.z < mn.z || s.min.z > mx.z);

		/// triangles of a mesh / terrain shape overlapping [mn, mx]
		internal static void TrianglesIn(PxShape s, V3 mn, V3 mx, Action<Tri> add)
		{
			if (s.kind == PxShape.Mesh) s.bvh.Query(mn, mx, i => add(s.tris[i]));
			else if (s.kind == PxShape.Terrain) s.TerrainTrianglesIn(mn, mx, add);
		}

		/// layer-filtered, live shapes (statics first, then dynamics: the order findTouchedGeometry queries them)
		internal static void ShapesIn(V3 mn, V3 mx, uint groups, bool withTriggers, bool withControllers, Collider ignoreFor, List<PxShape> outList)
		{
			for (int pass = 0; pass < 2; pass++)
				foreach (var c in PhysicsBridge.Colliders)
				{
					if (!Live(c)) continue;
					bool isCct = c is CharacterController;
					if (isCct && !withControllers) continue;
					if (c.isTrigger && !isCct && !withTriggers) continue;
					int layer = c.gameObject.layer;
					if ((groups & (1u << (layer & 31))) == 0) continue;
					if (ignoreFor != null && (c == ignoreFor || PhysicsBridge.IsIgnored(ignoreFor, c))) continue;
					var s = Get(c); if (s == null) continue;
					if ((pass == 1) != s.dynamic) continue;
					if (!Overlaps(s, mn, mx)) continue;
					outList.Add(s);
				}
		}
	}
}
