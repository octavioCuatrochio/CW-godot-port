using System;
using System.Collections.Generic;

namespace CW.Port.Px
{
	/// Which physics answers the game's character controller and scene queries.
	///   --cw-physics physx : the PhysX 2.8 port (this folder) always
	///   --cw-physics jolt  : Godot/Jolt only (PhysX off)
	///   --cw-physics auto  : (default) the split: PhysX while a session speaks the original RakNet protocol (original servers,
	///                        Options > Legacy servers, or --cw-transport raknet), Jolt for everything else (ENet, offline, menus)
	/// Also CW_PHYSICS=physx|jolt|auto; physx/jolt are test overrides and log a warning when they break the split.
	/// Every Physics.* query and CharacterController.Move follows it. Rigidbody dynamics, joints and ragdolls always stay on
	/// Jolt (the PhysX port has no dynamics; on a legacy client the server's entity states drive the networked bodies).
	internal static class PxEngine
	{
		enum Mode { Auto, PhysX, Jolt }
		static readonly Mode s_Mode = Parse();
		static Mode Parse()
		{
			string v = Environment.GetEnvironmentVariable("CW_PHYSICS");
			var args = Godot.OS.GetCmdlineUserArgs();
			int i = Array.IndexOf(args, "--cw-physics");
			if (i >= 0 && i + 1 < args.Length) v = args[i + 1];
			var m = v?.ToLowerInvariant() switch { "physx" => Mode.PhysX, "jolt" or "off" or "godot" => Mode.Jolt, _ => Mode.Auto };
			CW.Port.Log.Info($"[physics] engine mode: {m} (--cw-physics physx|jolt|auto)");
			return m;
		}
		static bool s_LastActive, s_Logged;
		/// The split: legacy session (original RakNet protocol, connected or hosting) = PhysX, anything else (ENet) = Jolt.
		/// Once a legacy session ends (PeerType back to Disconnected) Auto is back on Jolt, before the next Connect decides again.
		internal static bool LegacySession => CW.Net.GameNet.Raknet && CW.Net.GameNet.PeerType != CW.Net.NetPeerType.Disconnected;
		internal static bool Active
		{
			get
			{
				bool legacy = LegacySession;
				bool a = s_Mode == Mode.PhysX || (s_Mode == Mode.Auto && legacy);
				if (!s_Logged || a != s_LastActive)
				{
					s_Logged = true; s_LastActive = a;
					CW.Port.Log.Info($"[physics] character controller + scene queries: {(a ? "PhysX 2.8 port" : "Jolt")}");
					if (s_Mode != Mode.Auto && CW.Net.GameNet.PeerType != CW.Net.NetPeerType.Disconnected && a != legacy)
						CW.Port.Log.Warning($"[physics] --cw-physics {s_Mode} overrides the split ({(legacy ? "RakNet session -> PhysX" : "ENet session -> Jolt")}): movement will not match the server");
				}
				return a;
			}
		}
		internal static string ModeName => s_Mode.ToString();

		/// The server is the ground truth. The original server's player (`server_player`, buildplayer-server_add) has no
		/// CharacterController in its prefab, so BaseMoveController.Init adds one with radius 0.4 (height 1.74, step 0.35,
		/// slope 50, skin/minMove/centre at Unity's defaults 0.08/0/0), while the client's predicting player (`client_*`,
		/// layer 28 client_capsules) uses the buildplayer prefab's radius 0.3: the prediction then stops 0.1 m closer to every
		/// wall than the server and gets corrected. As a RakNet client on PhysX, the predicting controllers use the server's
		/// radius. CW_PX_CLIENT_CAPSULE=1 keeps the prefab's.
		static readonly bool s_KeepClientCapsule = Environment.GetEnvironmentVariable("CW_PX_CLIENT_CAPSULE") == "1";
		internal const float ServerPlayerRadius = 0.4f;   // BaseMoveController.Init
		internal static float ControllerRadius(CharacterController cc)
		{
			if (s_KeepClientCapsule || cc.gameObject.layer != 28 || !CW.Net.GameNet.Raknet || !CW.Net.GameNet.IsClient) return cc.radius;
			return ServerPlayerRadius;
		}
	}

	/// Scene queries against the PhysX geometry (Unity space inside, the port's space at the edges)
	internal static class PxQuery
	{
		static readonly List<PxShape> s_Buf = new();
		[ThreadStatic] static List<Tri> s_Tris;
		const float kInf = 1e5f;

		static void SegmentBounds(V3 o, V3 d, float dist, float pad, out V3 mn, out V3 mx)
		{
			V3 e = o + d * dist;
			mn = new V3(Math.Min(o.x, e.x) - pad, Math.Min(o.y, e.y) - pad, Math.Min(o.z, e.z) - pad);
			mx = new V3(Math.Max(o.x, e.x) + pad, Math.Max(o.y, e.y) + pad, Math.Max(o.z, e.z) + pad);
		}

		// ------------------------------------------------------------ raycasts
		/// closest hit of a ray on one shape; mesh/terrain triangles are one-sided (front faces only), and an origin inside a
		/// primitive is not a hit (Unity's Physics.Raycast)
		static bool RayShape(PxShape s, V3 o, V3 d, float dist, out float t, out V3 n)
		{
			t = dist; n = default;
			switch (s.kind)
			{
				case PxShape.Sphere:
				{
					if ((o - s.a).SqrMagnitude <= s.r * s.r) return false;
					if (!PxMath.RaySphere(o, d, dist, s.a, s.r, out t) || t > dist) return false;
					n = (o + d * t - s.a).Normalized(); return true;
				}
				case PxShape.Capsule:
				{
					if (PxMath.DistPointSegmentSq(s.a, s.b, o, out _) <= s.r * s.r) return false;
					Span<float> ts = stackalloc float[2];
					int c = PxMath.RayCapsule(o, d, s.a, s.b, s.r, ts);
					float best = float.MaxValue;
					for (int i = 0; i < c; i++) if (ts[i] >= 0f && ts[i] < best) best = ts[i];
					if (best > dist) return false;
					t = best; V3 p = o + d * t;
					PxMath.DistPointSegmentSq(s.a, s.b, p, out float pt);
					n = (p - (s.a + (s.b - s.a) * pt)).Normalized(); return true;
				}
				case PxShape.Box:
				{
					V3 rel = o - s.boxCenter;
					V3 lo = new(V3.Dot(rel, s.boxX), V3.Dot(rel, s.boxY), V3.Dot(rel, s.boxZ));
					V3 ld = new(V3.Dot(d, s.boxX), V3.Dot(d, s.boxY), V3.Dot(d, s.boxZ));
					if (Math.Abs(lo.x) <= s.boxExt.x && Math.Abs(lo.y) <= s.boxExt.y && Math.Abs(lo.z) <= s.boxExt.z) return false;
					float tmin = 0f, tmax = dist; int axis = -1; float sign = 0f;
					for (int i = 0; i < 3; i++)
					{
						float oi = lo[i], di = ld[i], ex = s.boxExt[i];
						if (Math.Abs(di) < 1e-12f) { if (oi < -ex || oi > ex) return false; continue; }
						float t1 = (-ex - oi) / di, t2 = (ex - oi) / di; float sg = -1f;
						if (t1 > t2) { (t1, t2) = (t2, t1); sg = 1f; }
						if (t1 > tmin) { tmin = t1; axis = i; sign = sg; }
						if (t2 < tmax) tmax = t2;
						if (tmin > tmax) return false;
					}
					if (axis < 0) return false;
					t = tmin;
					V3 ax = axis == 0 ? s.boxX : axis == 1 ? s.boxY : s.boxZ;
					n = ax * sign; return true;
				}
				case PxShape.Mesh:
				{
					float best = dist; bool hit = false; V3 bn = default;
					SegmentBounds(o, d, dist, 0f, out var mn, out var mx);
					s.bvh.Query(mn, mx, i => { if (RayTri(s.tris[i], o, d, best, out float tt, out V3 nn)) { best = tt; bn = nn; hit = true; } });
					t = best; n = bn; return hit;
				}
				case PxShape.Terrain: return RayTerrain(s, o, d, dist, out t, out n);
			}
			return false;
		}

		static bool RayTri(in Tri tr, V3 o, V3 d, float maxT, out float t, out V3 n)
		{
			t = 0f; n = default;
			V3 e1 = tr.p1 - tr.p0, e2 = tr.p2 - tr.p0;
			V3 pv = V3.Cross(d, e2);
			float det = V3.Dot(e1, pv);
			if (det < 1e-6f) return false;   // back face or parallel
			V3 tv = o - tr.p0;
			float u = V3.Dot(tv, pv); if (u < 0f || u > det) return false;
			V3 qv = V3.Cross(tv, e1);
			float v = V3.Dot(d, qv); if (v < 0f || u + v > det) return false;
			t = V3.Dot(e2, qv) / det;
			if (t < 0f || t >= maxT) return false;
			n = V3.Cross(e1, e2).Normalized();
			// Unity winding: the front face's numeric normal is (p1-p0)x(p2-p0) seen from the ray side; Moller's det > 0 means the
			// ray meets the side the normal points away from, so the reported normal faces the ray
			if (V3.Dot(n, d) > 0f) n = -n;
			return true;
		}

		/// the heightfield cells along the ray (2D DDA over the x/z grid), triangles in PhysX order
		static bool RayTerrain(PxShape s, V3 o, V3 d, float dist, out float t, out V3 n)
		{
			t = dist; n = default;
			float sx = s.rowScale, sz = s.colScale;
			// clip to the terrain bounds
			float t0 = 0f, t1 = dist;
			for (int i = 0; i < 3; i++)
			{
				float lo = s.min[i] - 1e-3f, hi = s.max[i] + 1e-3f, oi = o[i], di = d[i];
				if (Math.Abs(di) < 1e-12f) { if (oi < lo || oi > hi) return false; continue; }
				float a = (lo - oi) / di, b = (hi - oi) / di; if (a > b) (a, b) = (b, a);
				t0 = Math.Max(t0, a); t1 = Math.Min(t1, b); if (t0 > t1) return false;
			}
			V3 p = o + d * t0;
			int x = (int)Math.Floor((p.x - s.origin.x) / sx), z = (int)Math.Floor((p.z - s.origin.z) / sz);
			int stepX = d.x > 0 ? 1 : -1, stepZ = d.z > 0 ? 1 : -1;
			float tMaxX = Math.Abs(d.x) < 1e-12f ? float.MaxValue : (s.origin.x + (x + (stepX > 0 ? 1 : 0)) * sx - o.x) / d.x;
			float tMaxZ = Math.Abs(d.z) < 1e-12f ? float.MaxValue : (s.origin.z + (z + (stepZ > 0 ? 1 : 0)) * sz - o.z) / d.z;
			float tDX = Math.Abs(d.x) < 1e-12f ? float.MaxValue : sx / Math.Abs(d.x), tDZ = Math.Abs(d.z) < 1e-12f ? float.MaxValue : sz / Math.Abs(d.z);
			for (int guard = 0; guard < 100000; guard++)
			{
				if (x >= 0 && z >= 0 && x <= s.rows - 2 && z <= s.cols - 2)
				{
					int v = x * s.cols + z; bool hit = false;
					for (int k = 0; k < 2; k++)
						if (RayTri(s.TerrainTri(v, k == 0), o, d, t, out float tt, out V3 nn)) { t = tt; n = nn; hit = true; }
					if (hit) return true;
				}
				float next = Math.Min(tMaxX, tMaxZ);
				if (next > t1) break;
				if (tMaxX < tMaxZ) { x += stepX; tMaxX += tDX; } else { z += stepZ; tMaxZ += tDZ; }
			}
			return false;
		}

		static RaycastHit MakeHit(PxShape s, V3 o, V3 d, float t, V3 n)
			=> new() { m_Point = PxWorld.Port(o + d * t), m_Normal = PxWorld.Port(n), m_Distance = t, m_Collider = s.col };

		internal static bool Raycast(Vector3 origin, Vector3 dir, out RaycastHit hit, float distance, int mask)
		{
			hit = default;
			Vector3 dn = dir.normalized; if (dn.sqrMagnitude < 1e-12f) return false;
			float dist = float.IsInfinity(distance) || distance > kInf ? kInf : distance;
			V3 o = PxWorld.U(origin), d = PxWorld.U(dn);
			SegmentBounds(o, d, dist, 0f, out var mn, out var mx);
			s_Buf.Clear(); PxWorld.ShapesIn(mn, mx, (uint)mask, Physics.raycastsHitTriggers, true, null, s_Buf);
			float best = dist; PxShape bs = null; V3 bn = default;
			foreach (var s in s_Buf) if (RayShape(s, o, d, best, out float t, out V3 n) && t <= best) { best = t; bs = s; bn = n; }
			if (bs == null) return false;
			hit = MakeHit(bs, o, d, best, bn); return true;
		}

		internal static RaycastHit[] RaycastAll(Vector3 origin, Vector3 dir, float distance, int mask)
		{
			Vector3 dn = dir.normalized; if (dn.sqrMagnitude < 1e-12f) return Array.Empty<RaycastHit>();
			float dist = float.IsInfinity(distance) || distance > kInf ? kInf : distance;
			V3 o = PxWorld.U(origin), d = PxWorld.U(dn);
			SegmentBounds(o, d, dist, 0f, out var mn, out var mx);
			s_Buf.Clear(); PxWorld.ShapesIn(mn, mx, (uint)mask, Physics.raycastsHitTriggers, true, null, s_Buf);
			var list = new List<RaycastHit>();
			foreach (var s in s_Buf) if (RayShape(s, o, d, dist, out float t, out V3 n)) list.Add(MakeHit(s, o, d, t, n));
			return list.ToArray();
		}

		// ------------------------------------------------------------ sphere / capsule casts (the controller's sweep kernels)
		internal static bool CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 dir, out RaycastHit hit, float distance, int mask)
		{
			hit = default;
			Vector3 dn = dir.normalized; if (dn.sqrMagnitude < 1e-12f) return false;
			float dist = float.IsInfinity(distance) || distance > kInf ? kInf : distance;
			V3 a = PxWorld.U(p1), b = PxWorld.U(p2), d = PxWorld.U(dn);
			V3 center = (a + b) * 0.5f, e = (b - a) * 0.5f;
			D3 off = D3.From(center);
			SegmentBounds(center, d, dist, radius + e.Magnitude, out var mn, out var mx);
			s_Buf.Clear(); PxWorld.ShapesIn(mn, mx, (uint)mask, Physics.raycastsHitTriggers, true, null, s_Buf);
			var tris = s_Tris ??= new List<Tri>();
			float best = dist; PxShape bs = null; V3 bp = default, bn = default;
			V3 zero = V3.Zero; bool sphere = e.x == 0f && e.y == 0f && e.z == 0f;
			foreach (var s in s_Buf)
			{
				float dd; V3 ip, nn; bool ok;
				switch (s.kind)
				{
					case PxShape.Mesh: case PxShape.Terrain: case PxShape.Box:
					{
						tris.Clear();
						if (s.kind == PxShape.Box) foreach (var tr in s.boxTris) tris.Add(tr.Offset(center));
						else PxWorld.TrianglesIn(s, mn, mx, tr => tris.Add(tr.Offset(center)));
						ok = sphere ? PxSweeps.SweepSphereTriangles(tris, 0, tris.Count, zero, radius, d, best, 0, out ip, out nn, out dd, out _)
						            : PxSweeps.SweepSegmentExtruded(tris, 0, tris.Count, zero, e, radius, d, best, out ip, out nn, out dd, out _);
						break;
					}
					case PxShape.Sphere: case PxShape.Capsule:
						ok = PxSweeps.SweepCapsuleCapsule(-e, e, radius, s.a - center, s.b - center, s.r, d, best, out dd, out ip, out nn);
						break;
					default: continue;
				}
				// Unity: colliders overlapping the cast at its start are not reported
				if (!ok || !(dd > 0f) || dd > best) continue;
				best = dd; bs = s; bp = ip; bn = nn;
			}
			if (bs == null) return false;
			hit = new RaycastHit { m_Point = PxWorld.Port(off + bp), m_Normal = PxWorld.Port(bn), m_Distance = best, m_Collider = bs.col };
			return true;
		}

		// ------------------------------------------------------------ overlaps
		/// Physics.CheckCapsule: does the capsule (segment p1-p2, radius) touch anything in the mask
		internal static bool CheckCapsule(Vector3 p1, Vector3 p2, float radius, int mask)
		{
			V3 a = PxWorld.U(p1), b = PxWorld.U(p2);
			V3 r3 = new(radius, radius, radius);
			V3 mn = new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)), mx = new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
			mn = mn - r3; mx = mx + r3;
			s_Buf.Clear(); PxWorld.ShapesIn(mn, mx, (uint)mask, Physics.raycastsHitTriggers, true, null, s_Buf);
			float r2 = radius * radius;
			foreach (var s in s_Buf)
			{
				bool hit = false;
				switch (s.kind)
				{
					case PxShape.Sphere: case PxShape.Capsule:
					{
						PxMath.ClosestSegmentSegment(a, b, s.a, s.b, out var pa, out var pb);
						hit = (pa - pb).SqrMagnitude <= (radius + s.r) * (radius + s.r); break;
					}
					case PxShape.Box:
						hit = SegmentBoxDistSq(a, b, s) <= r2; break;
					case PxShape.Mesh: case PxShape.Terrain:
						PxWorld.TrianglesIn(s, mn, mx, tr => { if (!hit && SegmentTriangleDistSq(a, b, tr) <= r2) hit = true; });
						break;
				}
				if (hit) return true;
			}
			return false;
		}
		static float PointBoxDistSq(V3 p, PxShape s)
		{
			V3 rel = p - s.boxCenter;
			float lx = Math.Clamp(V3.Dot(rel, s.boxX), -s.boxExt.x, s.boxExt.x), ly = Math.Clamp(V3.Dot(rel, s.boxY), -s.boxExt.y, s.boxExt.y), lz = Math.Clamp(V3.Dot(rel, s.boxZ), -s.boxExt.z, s.boxExt.z);
			return (s.boxCenter + s.boxX * lx + s.boxY * ly + s.boxZ * lz - p).SqrMagnitude;
		}
		/// the distance from a point on the segment to a convex box is convex in t: ternary search
		static float SegmentBoxDistSq(V3 a, V3 b, PxShape s)
		{
			V3 d = b - a; float lo = 0f, hi = 1f;
			for (int i = 0; i < 40; i++)
			{
				float m1 = lo + (hi - lo) / 3f, m2 = hi - (hi - lo) / 3f;
				if (PointBoxDistSq(a + d * m1, s) <= PointBoxDistSq(a + d * m2, s)) hi = m2; else lo = m1;
			}
			return Math.Min(PointBoxDistSq(a + d * ((lo + hi) * 0.5f), s), Math.Min(PointBoxDistSq(a, s), PointBoxDistSq(b, s)));
		}
		static float SegmentTriangleDistSq(V3 a, V3 b, Tri t)
		{
			// crossing the triangle: distance 0
			V3 e1 = t.p1 - t.p0, e2 = t.p2 - t.p0, d = b - a, pv = V3.Cross(d, e2);
			float det = V3.Dot(e1, pv);
			if (Math.Abs(det) > 1e-12f)
			{
				float inv = 1f / det; V3 tv = a - t.p0;
				float u = V3.Dot(tv, pv) * inv; V3 qv = V3.Cross(tv, e1);
				float v = V3.Dot(d, qv) * inv, w = V3.Dot(e2, qv) * inv;
				if (u >= 0f && v >= 0f && u + v <= 1f && w >= 0f && w <= 1f) return 0f;
			}
			float best = (PxMath.ClosestPointOnTriangle(a, t.p0, t.p1, t.p2) - a).SqrMagnitude;
			best = Math.Min(best, (PxMath.ClosestPointOnTriangle(b, t.p0, t.p1, t.p2) - b).SqrMagnitude);
			for (int i = 0; i < 3; i++)
			{
				PxMath.ClosestSegmentSegment(a, b, t[i], t[(i + 1) % 3], out var pa, out var pb);
				best = Math.Min(best, (pa - pb).SqrMagnitude);
			}
			return best;
		}

		internal static Collider[] OverlapSphere(Vector3 position, float radius, int mask)
		{
			V3 p = PxWorld.U(position);
			V3 r3 = new(radius, radius, radius);
			s_Buf.Clear(); PxWorld.ShapesIn(p - r3, p + r3, (uint)mask, true, true, null, s_Buf);
			var outList = new List<Collider>();
			float r2 = radius * radius;
			foreach (var s in s_Buf)
			{
				bool hit = false;
				switch (s.kind)
				{
					case PxShape.Sphere: case PxShape.Capsule:
						hit = PxMath.DistPointSegmentSq(s.a, s.b, p, out _) <= (radius + s.r) * (radius + s.r); break;
					case PxShape.Box:
					{
						V3 rel = p - s.boxCenter;
						float lx = Math.Clamp(V3.Dot(rel, s.boxX), -s.boxExt.x, s.boxExt.x), ly = Math.Clamp(V3.Dot(rel, s.boxY), -s.boxExt.y, s.boxExt.y), lz = Math.Clamp(V3.Dot(rel, s.boxZ), -s.boxExt.z, s.boxExt.z);
						V3 q = s.boxCenter + s.boxX * lx + s.boxY * ly + s.boxZ * lz;
						hit = (q - p).SqrMagnitude <= r2; break;
					}
					case PxShape.Mesh: case PxShape.Terrain:
						PxWorld.TrianglesIn(s, p - r3, p + r3, tr => { if (!hit && (PxMath.ClosestPointOnTriangle(p, tr.p0, tr.p1, tr.p2) - p).SqrMagnitude <= r2) hit = true; });
						break;
				}
				if (hit && !outList.Contains(s.col)) outList.Add(s.col);
			}
			return outList.ToArray();
		}
	}
}
