using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Unity ProjectSettings: res://data/project_settings.json (dev build: _tools/export_project_settings.py), else
	/// <converted root>/data/project_settings.json (made by the launcher's converter from the client's mainData, ClientExport).
	internal static class ProjectSettingsData
	{
		/// the settings json, shipped or converted; null while neither exists (first start, before the launcher converted)
		internal static string ReadText()
		{
			const string shipped = "res://data/project_settings.json";
			if (G.FileAccess.FileExists(shipped)) return G.FileAccess.GetFileAsString(shipped);
			string root = CW.Port.Bundles.ConvertedMarker.Root;
			string conv = root == null ? null : System.IO.Path.Combine(root, CW.Port.Bundles.ClientExport.SettingsPath);
			return conv != null && System.IO.File.Exists(conv) ? System.IO.File.ReadAllText(conv) : null;
		}
		/// loaded (Load found a settings file)
		internal static bool Loaded => s_Loaded;
		public static string[] Layers = new string[32];
		public static string[] Tags = Array.Empty<string>();
		/// Unity m_LayerCollisionMatrix: bit j of row i set = layers i and j collide
		public static uint[] CollideMatrix = new uint[32];
		public static List<Dictionary<string, string>> InputAxes = new();
		static bool s_Loaded;
		public static void Load()
		{
			if (s_Loaded) return;
			// none yet: Unity's defaults stay until the launcher has converted the client's data (CWBoot loads again on boot)
			var txt = ReadText();
			if (txt == null) { CW.Port.Log.Warning("[settings] no project_settings.json yet (the launcher makes it from the client's files)"); return; }
			s_Loaded = true;
			var d = G.Json.ParseString(txt).AsGodotDictionary();
			InputAxes.Clear();
			var layers = d["layers"].AsGodotArray(); for (int i = 0; i < 32; i++) Layers[i] = (string)layers[i];
			Tags = d["tags"].AsGodotArray().Select(v => (string)v).ToArray();
			var t = d["time"].AsGodotDictionary(); CW.Port.GameTime.fixedDeltaTime = CW.Dev.Oracle.Clock ? 1f / (float)CVars.g_tickrate : (float)t["fixedDeltaTime"];   // --cw-oracle-clock: the dedicated tick from frame 0, as MatchServerRs CW.Port.GameTime.maximumDeltaTime = (float)t["maximumDeltaTime"];
			var p = d["physics"].AsGodotDictionary(); var g = p["gravity"].AsGodotArray();
			Physics.gravity = new Vector3((float)g[0], (float)g[1], (float)g[2]);
			Physics.raycastsHitTriggers = (int)p["raycastsHitTriggers"] != 0;
			var m = p["layerCollisionMatrix"].AsGodotArray(); for (int i = 0; i < 32; i++) CollideMatrix[i] = (uint)(long)m[i];
			foreach (var a in d["input"].AsGodotArray()) InputAxes.Add(a.AsGodotDictionary().ToDictionary(kv => (string)kv.Key, kv => (string)kv.Value));
		}
	}

	internal static class PhysicsBridge
	{
		static readonly Dictionary<ulong, Collider> s_ByBody = new();
		static readonly HashSet<Collider> s_Colliders = new();
		static G.World3D World => UnityRuntime.WorldRoot?.GetWorld3D();
		// HOTSPOTS S10: the direct space state fetched once per frame (it was two engine calls and a wrapper lookup per
		// query); fetched again when the world root changes. Main thread (job threads get SpaceForJobs).
		static G.Node3D s_SpaceRoot; static G.PhysicsDirectSpaceState3D s_Space; static int s_SpaceFrame = -1;
		static G.PhysicsDirectSpaceState3D Space
		{
			get
			{
				var root = UnityRuntime.WorldRoot; int f = CW.Port.GameTime.frameCount;
				if (!ReferenceEquals(root, s_SpaceRoot) || f != s_SpaceFrame || s_Space == null || !G.GodotObject.IsInstanceValid(s_Space))
				{ s_SpaceRoot = root; s_SpaceFrame = f; s_Space = root?.GetWorld3D()?.DirectSpaceState; }
				return s_Space;
			}
		}
		// HOTSPOTS S10: result keys as Variants built once (a string key was converted on every read)
		static readonly G.Variant k_Position = "position", k_Normal = "normal", k_ColliderId = "collider_id", k_Point = "point";
		/// a reusable ray query per thread (PhysicsRayQueryParameters3D.Create made and freed a Godot object per ray). The
		/// fields Create set (from, to, mask, empty exclude) plus the two the callers set; the others keep their defaults.
		[ThreadStatic] static G.PhysicsRayQueryParameters3D t_Ray;
		static G.PhysicsRayQueryParameters3D RayQuery(G.Vector3 from, G.Vector3 to, uint mask, bool areas, bool backFaces)
		{
			var q = t_Ray ??= new G.PhysicsRayQueryParameters3D();
			q.From = from; q.To = to; q.CollisionMask = mask; q.CollideWithAreas = areas; q.HitBackFaces = backFaces;
			return q;
		}

		// ------------------------------------------------------------ bodies
		internal static void Attach(Collider c)
		{
			s_Colliders.Add(c);
			Refresh(c);
		}
		internal static void Detach(Collider c)
		{
			s_Colliders.Remove(c);
			CW.Port.Px.PxWorld.Remove(c); if (c is CharacterController dcc) CW.Port.Px.PxController.Forget(dcc);
			if (c.m_Body != null && G.GodotObject.IsInstanceValid(c.m_Body)) { s_ByBody.Remove(c.m_Body.GetInstanceId()); c.m_Body.QueueFree(); }
			c.m_Body = null; c.m_Shape = null;
		}
		static uint MaskFor(int layer) => ProjectSettingsData.CollideMatrix[Mathf.Clamp(layer, 0, 31)];
		internal static void Refresh(Collider c)
		{
			CW.Port.Px.PxWorld.Invalidate(c);
			if (!s_Colliders.Contains(c) || UnityRuntime.WorldRoot == null) return;
			// A Rigidbody owns its GameObject's shapes: one Godot RigidBody3D, one CollisionShape3D per collider.
			var owner = c is CharacterController ? null : c.gameObject.GetComponent<Rigidbody>();
			if (owner != null && EnsureBody(owner) is G.RigidBody3D rbBody)
			{
				if (c.m_Body != rbBody)
				{
					if (c.m_Body != null)
					{
						if (G.GodotObject.IsInstanceValid(c.m_Body)) { if (c.m_Shape != null && G.GodotObject.IsInstanceValid(c.m_Shape)) c.m_Shape.QueueFree(); c.m_Body.QueueFree(); }
						s_ByBody.Remove(c.m_Body.GetInstanceId());
					}
					c.m_Body = rbBody;
					c.m_Shape = new G.CollisionShape3D(); rbBody.AddChild(c.m_Shape);
					s_ByBody[rbBody.GetInstanceId()] = c;
				}
				ApplyRigidbody(owner);
				ApplyPhysicMaterial(c);
				c.m_Shape.Disabled = !(c.enabled && c.gameObject.activeInHierarchy);
				BuildShape(c);
				return;   // the body is driven by the simulation (SyncRigidbodies), not by SyncTransform
			}
			bool wantArea = c.isTrigger && !(c is CharacterController);
			bool kind = c.m_Body switch { null => false, G.Area3D => wantArea, G.CharacterBody3D => c is CharacterController, G.StaticBody3D => !wantArea && !(c is CharacterController), _ => false };
			if (!kind)
			{
				if (c.m_Body != null) { s_ByBody.Remove(c.m_Body.GetInstanceId()); c.m_Body.QueueFree(); }
				c.m_Body = c is CharacterController ? new G.CharacterBody3D() : wantArea ? new G.Area3D() : new G.StaticBody3D();
				c.m_Body.TopLevel = true;
				c.m_Body.Name = $"col_{c.gameObject.name}_{c.GetInstanceID()}";
				UnityRuntime.WorldRoot.AddChild(c.m_Body);
				c.m_Shape = new G.CollisionShape3D(); c.m_Body.AddChild(c.m_Shape);
				s_ByBody[c.m_Body.GetInstanceId()] = c;
				if (c.m_Body is G.Area3D area) { area.Monitoring = true; area.Monitorable = true; }
			}
			int layer = c.gameObject.layer;
			c.m_Body.CollisionLayer = 1u << layer;
			c.m_Body.CollisionMask = MaskFor(layer);
			ApplyPhysicMaterial(c);
			bool on = c.enabled && c.gameObject.activeInHierarchy;
			c.m_Shape.Disabled = !on;
			BuildShape(c);
			SyncTransform(c);
		}
		/// Unity PhysicMaterial -> Godot PhysicsMaterial on the body (Unity has static+dynamic friction, Godot one value: the
		/// dynamic friction is used; the combine modes are left to Godot, which has no per-material combine rule).
		static void ApplyPhysicMaterial(Collider c)
		{
			var pm = c.sharedMaterial;
			if (pm == null || c.m_Body == null || !G.GodotObject.IsInstanceValid(c.m_Body)) return;
			if (pm.m_Godot == null) pm.m_Godot = new G.PhysicsMaterial { Friction = pm.dynamicFriction, Bounce = pm.bounciness };
			if (c.m_Body is G.StaticBody3D sb) sb.PhysicsMaterialOverride = pm.m_Godot;
			else if (c.m_Body is G.RigidBody3D rb) rb.PhysicsMaterialOverride = pm.m_Godot;
		}
		static void BuildShape(Collider c)
		{
			Vector3 s = c.transform.lossyScale; Vector3 a = new Vector3(Math.Abs(s.x), Math.Abs(s.y), Math.Abs(s.z));
			Vector3 center = Vector3.zero;
			switch (c)
			{
				case BoxCollider b: c.m_Shape.Shape = new G.BoxShape3D { Size = new G.Vector3(b.size.x * a.x, b.size.y * a.y, b.size.z * a.z) }; center = b.center; break;
				case SphereCollider sp: c.m_Shape.Shape = new G.SphereShape3D { Radius = sp.radius * Math.Max(a.x, Math.Max(a.y, a.z)) }; center = sp.center; break;
				case CapsuleCollider cp:
				{
					// Unity capsule: height includes the hemispheres; radius scales with the max of the two non-axis scales
					float hs = cp.direction == 0 ? a.x : cp.direction == 2 ? a.z : a.y;
					float rs = cp.direction == 0 ? Math.Max(a.y, a.z) : cp.direction == 2 ? Math.Max(a.x, a.y) : Math.Max(a.x, a.z);
					float r = cp.radius * rs, h = Math.Max(cp.height * hs, 2f * r);
					c.m_Shape.Shape = new G.CapsuleShape3D { Radius = r, Height = h };
					c.m_Shape.Rotation = cp.direction == 0 ? new G.Vector3(0, 0, Mathf.PI / 2) : cp.direction == 2 ? new G.Vector3(Mathf.PI / 2, 0, 0) : G.Vector3.Zero;
					center = cp.center; break;
				}
				case CharacterController cc:
				{
					float r = cc.radius * Math.Max(a.x, a.z), h = Math.Max(cc.height * a.y, 2f * r);
					c.m_Shape.Shape = new G.CapsuleShape3D { Radius = r, Height = h };
					center = cc.center; break;
				}
				case MeshCollider mc when mc.sharedMesh != null:
				{
					var faces = new List<G.Vector3>();
					var v = mc.sharedMesh.m_Vertices;
					foreach (var tri in mc.sharedMesh.m_SubMeshes)
						for (int i = 0; i + 2 < tri.Length; i += 3)
						{
							// Unity winding is clockwise (left-handed); after the x mirror it becomes CCW in Godot -> keep order
							faces.Add(Transform.ToGodot(Vector3.Scale(v[tri[i]], s)));
							faces.Add(Transform.ToGodot(Vector3.Scale(v[tri[i + 1]], s)));
							faces.Add(Transform.ToGodot(Vector3.Scale(v[tri[i + 2]], s)));
						}
					if (mc.convex) c.m_Shape.Shape = new G.ConvexPolygonShape3D { Points = faces.ToArray() };
					else c.m_Shape.Shape = new G.ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = System.Environment.GetEnvironmentVariable("CW_NOBACKFACE") != "1" };   // experiment: CW_NOBACKFACE=1
					break;
				}
				case TerrainCollider tc when tc.terrainData != null:
				{
					var td = tc.terrainData; int w = td.heightmapWidth, h = td.heightmapHeight; var sc = td.heightmapScale;
					var faces = new List<G.Vector3>();
					G.Vector3 P(int x, int z) => Transform.ToGodot(CW.Port.UnitySpace.Point(new Vector3(x * sc.x, td.m_Heights[z, x] * sc.y, z * sc.z)));   // Unity grid -> Godot space
					// Winding: the x mirror of ToGodot flips handedness, so the grid order (x,z),(x+1,z),(x,z+1) made every triangle face DOWN in
					// Godot (a downward ray with HitBackFaces=false found nothing; verified on lighthouse: back faces hit at the exact heightmap
					// height, front faces none) and the terrain let players and hit-scan rays through. Top faces must point up.
					for (int z = 0; z < h - 1; z++) for (int x = 0; x < w - 1; x++) { faces.Add(P(x, z)); faces.Add(P(x, z + 1)); faces.Add(P(x + 1, z)); faces.Add(P(x + 1, z)); faces.Add(P(x, z + 1)); faces.Add(P(x + 1, z + 1)); }
					c.m_Shape.Shape = new G.ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = true };
					if (CW.CWBoot.DebugMode && faces.Count > 0)
					{
						var mn = faces[0]; var mx = faces[0];
						foreach (var q in faces) { mn = new G.Vector3(Math.Min(mn.X, q.X), Math.Min(mn.Y, q.Y), Math.Min(mn.Z, q.Z)); mx = new G.Vector3(Math.Max(mx.X, q.X), Math.Max(mx.Y, q.Y), Math.Max(mx.Z, q.Z)); }
						CW.Port.Log.Info($"[terrain-collider] {c.gameObject.name}: {faces.Count / 3} tris, local x {mn.X:F1}..{mx.X:F1} y {mn.Y:F1}..{mx.Y:F1} z {mn.Z:F1}..{mx.Z:F1}; body at {c.transform.GodotPosition} (Godot space; Unity x = -Godot x)");
					}
					break;
				}
			}
			c.m_Shape.Position = Transform.ToGodot(Vector3.Scale(center, s));
		}
		internal static void SyncTransform(Collider c)
		{
			if (c.m_Body == null || !G.GodotObject.IsInstanceValid(c.m_Body)) return;
			if (c.m_Body is G.RigidBody3D rbBody && !Frozen(rbBody)) return;   // simulated bodies move the transform
			var t = c.transform;
			// TerrainCollider: Unity terrains ignore the GameObject's rotation/scale (position only)
			var basis = c is TerrainCollider ? G.Basis.Identity : new G.Basis(t.GodotRotation.Normalized());
			var xf = new G.Transform3D(basis, t.GodotPosition);
			// perf: write only a changed pose (every write makes Godot move the body in the broadphase; static map colliders
			// were rewritten every frame). Anything else that moves the body node clears m_SyncedBody.
			if (SyncedValid(c) && c.m_SyncedXf == xf) return;
			c.m_Body.GlobalTransform = xf; c.m_SyncedBody = c.m_Body; c.m_SyncedXf = xf; c.m_SyncedStamp = BodyStamp(c.m_Body);
		}
		// perf: a frozen (kinematic) RigidBody3D only moves when written; the writers other than SyncTransform (Teleport, the
		// simulation while unfrozen, a Freeze change) bump the body's stamp, which voids the colliders' last-written pose
		static readonly Dictionary<G.RigidBody3D, int> s_BodyStamp = new();
		static int s_StampSeq;
		static int BodyStamp(G.CollisionObject3D b) => b is G.RigidBody3D rb && s_BodyStamp.TryGetValue(rb, out var s) ? s : 0;
		static void BumpBody(G.RigidBody3D b) { if (b != null) s_BodyStamp[b] = ++s_StampSeq; }
		static bool SyncedValid(Collider c) => c.m_SyncedBody == c.m_Body && c.m_Body != null && (c.m_Body is not G.RigidBody3D || c.m_SyncedStamp == BodyStamp(c.m_Body));
		/// called after Update/LateUpdate: keep bodies on their (possibly moved) GameObjects
		internal static void SyncAll()
		{
			// perf: only colliders whose Transform (or an ancestor) changed since the last sync, plus ones not synced yet
			int epoch = Transform.s_MovedEpoch;
			Transform.s_MovedEpoch++;
			foreach (var c in s_Colliders)
			{
				if (c is CharacterController) continue;
				if (c.transform.m_MovedEpoch != epoch && SyncedValid(c)) continue;
				if (c.gameObject.GetComponent<Rigidbody>() is Rigidbody rb && BodyOf(rb) is { } rbb && !Frozen(rbb)) continue;   // simulated: read back instead
				SyncTransform(c);
			}
			SyncRigidbodies();
			SyncJoints();
		}

		/// the shape's own AABB (perf: primitives analytically, equal to their debug mesh's AABB; other shapes from the debug
		/// mesh, which Godot rebuilds on every GetDebugMesh call)
		static G.Aabb LocalAabb(G.Shape3D sh)
		{
			switch (sh)
			{
				case G.BoxShape3D b: return new G.Aabb(-b.Size * 0.5f, b.Size);
				case G.SphereShape3D sp: return new G.Aabb(-G.Vector3.One * sp.Radius, G.Vector3.One * sp.Radius * 2f);
				case G.CapsuleShape3D cp: return new G.Aabb(new G.Vector3(-cp.Radius, -cp.Height * 0.5f, -cp.Radius), new G.Vector3(cp.Radius * 2f, cp.Height, cp.Radius * 2f));
				default: return sh.GetDebugMesh().GetAabb();
			}
		}
		internal static Bounds Bounds(Collider c)
		{
			if (c.m_Shape?.Shape == null) return new Bounds(c.transform.position, Vector3.zero);
			var aabb = c.m_Shape.GlobalTransform * LocalAabb(c.m_Shape.Shape);
			var mn = Transform.FromGodot(aabb.Position); var mx = Transform.FromGodot(aabb.End);
			var b = new Bounds(mn, Vector3.zero); b.Encapsulate(mx); return b;
		}

		// ------------------------------------------------------------ queries (Unity space in/out)
		static RaycastHit ToHit(G.Collections.Dictionary r, Vector3 origin)
		{
			var h = new RaycastHit();
			h.m_Point = Transform.FromGodot((G.Vector3)r[k_Position]);
			h.m_Normal = Transform.FromGodot((G.Vector3)r[k_Normal]);
			h.m_Distance = Vector3.Distance(origin, h.m_Point);
			s_ByBody.TryGetValue((ulong)(long)r[k_ColliderId], out h.m_Collider);   // HOTSPOTS S10: by id (no wrapper for the collider object)
			return h;
		}
		internal static bool Raycast(Vector3 origin, Vector3 dir, out RaycastHit hit, float distance, int mask)
		{
			if (CW.Port.Px.PxEngine.Active) return CW.Port.Px.PxQuery.Raycast(origin, dir, out hit, distance, mask);
			return RaycastJolt(origin, dir, out hit, distance, mask);
		}
		/// REWRITE.md (4 cores): Physics.Linecast for job threads, given the direct space state fetched on the main thread
		/// (SpaceForJobs). Same arithmetic and query as Linecast -> Raycast -> RaycastJolt, without the hit conversion (no
		/// port caches touched). Safe while the main thread waits in Jobs.Run: physics steps only on the main thread, and
		/// Jolt's narrow-phase queries may run concurrently. Null when the PhysX-style engine (PxEngine) answers queries.
		internal static G.PhysicsDirectSpaceState3D SpaceForJobs => CW.Port.Px.PxEngine.Active ? null : Space;
		internal static bool LinecastForJobs(G.PhysicsDirectSpaceState3D space, Vector3 start, Vector3 end, int mask)
		{
			Vector3 dir = end - start; float distance = dir.magnitude;
			Vector3 d = dir.normalized; if (d.sqrMagnitude < 1e-12f) return false;
			float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			var q = RayQuery(Transform.ToGodot(start), Transform.ToGodot(start + d * dist), (uint)mask, Physics.raycastsHitTriggers, false);
			using var r = space.IntersectRay(q);
			return r.Count > 0;
		}
		internal static bool RaycastJolt(Vector3 origin, Vector3 dir, out RaycastHit hit, float distance, int mask, bool hitBackFaces = false)
		{
			hit = default;
			var space = Space; if (space == null) return false;
			Vector3 d = dir.normalized; if (d.sqrMagnitude < 1e-12f) return false;
			float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			var q = RayQuery(Transform.ToGodot(origin), Transform.ToGodot(origin + d * dist), (uint)mask, Physics.raycastsHitTriggers, hitBackFaces);
			using var r = space.IntersectRay(q);
			if (r.Count == 0) return false;
			hit = ToHit(r, origin); return hit.m_Collider != null || true;
		}
		internal static RaycastHit[] RaycastAll(Vector3 origin, Vector3 dir, float distance, int mask)
		{
			if (CW.Port.Px.PxEngine.Active) return CW.Port.Px.PxQuery.RaycastAll(origin, dir, distance, mask);
			var space = Space; var list = new List<RaycastHit>(); if (space == null) return list.ToArray();
			Vector3 d = dir.normalized; float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			var exclude = new G.Collections.Array<G.Rid>();
			for (int i = 0; i < 64; i++)
			{
				using var q = G.PhysicsRayQueryParameters3D.Create(Transform.ToGodot(origin), Transform.ToGodot(origin + d * dist), (uint)mask, exclude);
				q.CollideWithAreas = Physics.raycastsHitTriggers;
				using var r = space.IntersectRay(q); if (r.Count == 0) break;
				list.Add(ToHit(r, origin)); exclude.Add((G.Rid)r["rid"]);
			}
			return list.ToArray();
		}
		internal static Collider[] OverlapSphere(Vector3 pos, float radius, int mask)
		{
			if (CW.Port.Px.PxEngine.Active) return CW.Port.Px.PxQuery.OverlapSphere(pos, radius, mask);
			var space = Space; if (space == null) return Array.Empty<Collider>();
			// perf (HOTSPOTS H06): called per player per movement tick. The query objects are reused per thread, results are
			// read by collider id (no wrapper object per hit) and disposed at once; same colliders in the same order as the
			// Select/Where/Distinct chain (first occurrence kept).
			var sh = t_OvShape ??= new G.SphereShape3D(); var p = t_OvParams ??= new G.PhysicsShapeQueryParameters3D { CollideWithAreas = true };
			sh.Radius = radius; p.Shape = sh; p.Transform = new G.Transform3D(G.Basis.Identity, Transform.ToGodot(pos)); p.CollisionMask = (uint)mask;
			var res = t_OvList ??= new List<Collider>(); res.Clear();
			var hits = space.IntersectShape(p, 256);
				for (int i = 0; i < hits.Count; i++)
				{
					using var d = hits[i];
					if (s_ByBody.TryGetValue((ulong)(long)d["collider_id"], out var c) && c != null && !res.Contains(c)) res.Add(c);
				}
			return res.Count == 0 ? Array.Empty<Collider>() : res.ToArray();
		}
		[ThreadStatic] static G.SphereShape3D t_OvShape;
		[ThreadStatic] static G.PhysicsShapeQueryParameters3D t_OvParams;
		[ThreadStatic] static List<Collider> t_OvList;
		internal static bool CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 dir, out RaycastHit hit, float distance, int mask, bool overlapOnly = false)
		{
			if (CW.Port.Px.PxEngine.Active)
			{
				if (overlapOnly) { hit = default; return CW.Port.Px.PxQuery.CheckCapsule(p1, p2, radius, mask); }
				return CW.Port.Px.PxQuery.CapsuleCast(p1, p2, radius, dir, out hit, distance, mask);
			}
			return CapsuleCastJolt(p1, p2, radius, dir, out hit, distance, mask, overlapOnly);
		}
		internal static bool CapsuleCastJolt(Vector3 p1, Vector3 p2, float radius, Vector3 dir, out RaycastHit hit, float distance, int mask, bool overlapOnly = false)
		{
			hit = default; var space = Space; if (space == null) return false;
			Vector3 mid = (p1 + p2) * 0.5f; float len = (p2 - p1).magnitude;
			G.Shape3D shape = len < 1e-5f ? new G.SphereShape3D { Radius = radius } : new G.CapsuleShape3D { Radius = radius, Height = len + 2 * radius };
			var basis = len < 1e-5f ? G.Basis.Identity : new G.Basis(Transform.ToGodot(Quaternion.FromToRotation(Vector3.up, (p2 - p1).normalized)));
			var p = new G.PhysicsShapeQueryParameters3D { Shape = shape, Transform = new G.Transform3D(basis, Transform.ToGodot(mid)), CollisionMask = (uint)mask, CollideWithAreas = Physics.raycastsHitTriggers };
			if (overlapOnly) return space.IntersectShape(p, 1).Count > 0;
			float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			p.Motion = Transform.ToGodot(dir.normalized * dist);
			var frac = space.CastMotion(p);
			if (frac[0] >= 1f) return false;
			p.Transform = new G.Transform3D(basis, Transform.ToGodot(mid + dir.normalized * dist * frac[1]));
			var info = space.GetRestInfo(p);
			hit.m_Distance = dist * frac[0];
			if (info.Count > 0) { hit.m_Point = Transform.FromGodot((G.Vector3)info["point"]); hit.m_Normal = Transform.FromGodot((G.Vector3)info["normal"]); s_ByBody.TryGetValue(G.GodotObject.InstanceFromId((ulong)(long)info["collider_id"])?.GetInstanceId() ?? 0, out hit.m_Collider); }
			return true;
		}
		internal static bool RaycastCollider(Collider c, Ray ray, out RaycastHit hit, float distance)
		{
			hit = default; if (c.m_Body == null) return false;
			var all = RaycastAll(ray.origin, ray.direction, distance, ~0);
			foreach (var h in all) if (h.m_Collider == c) { hit = h; return true; }
			return false;
		}
		static readonly HashSet<(Collider, Collider)> s_Ignored = new();
		/// every registered collider (the PhysX engine builds its own geometry from them)
		internal static IEnumerable<Collider> Colliders => s_Colliders;
		internal static bool IsIgnored(Collider a, Collider b) => s_Ignored.Count > 0 && (s_Ignored.Contains((a, b)) || s_Ignored.Contains((b, a)));
		internal static void IgnoreCollision(Collider a, Collider b, bool ignore)
		{
			if (a != null && b != null) { if (ignore) s_Ignored.Add((a, b)); else { s_Ignored.Remove((a, b)); s_Ignored.Remove((b, a)); } }
			if (a?.m_Body is G.PhysicsBody3D pa && b?.m_Body is G.PhysicsBody3D pb) { if (ignore) { pa.AddCollisionExceptionWith(pb); } else { pa.RemoveCollisionExceptionWith(pb); } }
		}
		internal static void IgnoreLayerCollision(int l1, int l2, bool ignore)
		{
			if (ignore) { ProjectSettingsData.CollideMatrix[l1] &= ~(1u << l2); ProjectSettingsData.CollideMatrix[l2] &= ~(1u << l1); }
			else { ProjectSettingsData.CollideMatrix[l1] |= 1u << l2; ProjectSettingsData.CollideMatrix[l2] |= 1u << l1; }
			foreach (var c in s_Colliders) if (c.gameObject.layer == l1 || c.gameObject.layer == l2) Refresh(c);
		}
		internal static bool GetIgnoreLayerCollision(int l1, int l2) => (ProjectSettingsData.CollideMatrix[l1] >> l2 & 1) == 0;
		// ------------------------------------------------------------ Rigidbody -> Godot RigidBody3D
		static readonly Dictionary<Rigidbody, G.RigidBody3D> s_RigidBodies = new();
		// perf: the Freeze flag as last written (line above in ApplyRigidbody is its only writer); no native getter per collider
		static readonly Dictionary<G.RigidBody3D, bool> s_Frozen = new();
		static bool Frozen(G.RigidBody3D b) => s_Frozen.TryGetValue(b, out var f) ? f : b.Freeze;
		internal static G.RigidBody3D BodyOf(Rigidbody rb) => rb != null && rb.m_Godot != null && G.GodotObject.IsInstanceValid(rb.m_Godot) ? rb.m_Godot : null;
		internal static G.RigidBody3D EnsureBody(Rigidbody rb)
		{
			var b = BodyOf(rb);
			if (b != null) return b;
			if (UnityRuntime.WorldRoot == null) return null;
			b = new G.RigidBody3D { TopLevel = true, Name = $"rb_{rb.gameObject.name}_{rb.GetInstanceID()}" };
			UnityRuntime.WorldRoot.AddChild(b);
			rb.m_Godot = b; s_RigidBodies[rb] = b;
			ApplyRigidbody(rb);
			Teleport(rb);
			return b;
		}
		/// Unity properties -> Godot body. drag/angularDrag are 1/s damping in Unity's PhysX 2.8 like Godot's linear/angular damp.
		internal static void ApplyRigidbody(Rigidbody rb)
		{
			var b = BodyOf(rb); if (b == null) return;
			b.Mass = Math.Max(1e-4f, rb.mass);
			b.LinearDamp = Math.Max(0f, rb.drag);
			b.AngularDamp = Math.Max(0f, rb.angularDrag);
			b.GravityScale = rb.useGravity ? 1f : 0f;
			b.CanSleep = true;
			b.ContinuousCd = rb.collisionDetectionMode != CollisionDetectionMode.Discrete;
			b.CenterOfMassMode = G.RigidBody3D.CenterOfMassModeEnum.Custom;
			b.CenterOfMass = Transform.ToGodot(rb.centerOfMass);
			// kinematic: frozen body moved by its transform (Unity's isKinematic)
			b.FreezeMode = G.RigidBody3D.FreezeModeEnum.Kinematic;
			b.Freeze = rb.isKinematic || !rb.gameObject.activeInHierarchy; s_Frozen[b] = b.Freeze; BumpBody(b);
			var c = rb.constraints;
			bool frzAll = rb.freezeRotation;
			b.AxisLockLinearX = (c & RigidbodyConstraints.FreezePositionX) != 0;
			b.AxisLockLinearY = (c & RigidbodyConstraints.FreezePositionY) != 0;
			b.AxisLockLinearZ = (c & RigidbodyConstraints.FreezePositionZ) != 0;
			b.AxisLockAngularX = frzAll || (c & RigidbodyConstraints.FreezeRotationX) != 0;
			b.AxisLockAngularY = frzAll || (c & RigidbodyConstraints.FreezeRotationY) != 0;
			b.AxisLockAngularZ = frzAll || (c & RigidbodyConstraints.FreezeRotationZ) != 0;
			int layer = rb.gameObject.layer;
			b.CollisionLayer = 1u << layer;
			b.CollisionMask = MaskFor(layer);
		}
		internal static void Teleport(Rigidbody rb)
		{
			var b = BodyOf(rb); if (b == null) return;
			var t = rb.transform;
			b.GlobalTransform = new G.Transform3D(new G.Basis(t.GodotRotation.Normalized()), t.GodotPosition); BumpBody(b);
		}
		internal static Vector3 GetVelocity(Rigidbody rb) { var b = BodyOf(rb); return b != null ? Transform.FromGodot(b.LinearVelocity) : Vector3.zero; }
		internal static void SetVelocity(Rigidbody rb, Vector3 v) { var b = BodyOf(rb); if (b != null) b.LinearVelocity = Transform.ToGodot(v); }
		/// Angular velocity and torque are axial vectors: the mirror reverses them (S w S-conjugate = -S w). The game's
		/// convention (Unity's, carried by Vector3.Cross/Quaternion.AngleAxis, REWRITE 4.1b-2) is the negated Godot value.
		internal static Vector3 GetAngularVelocity(Rigidbody rb) { var b = BodyOf(rb); return b != null ? -Transform.FromGodot(b.AngularVelocity) : Vector3.zero; }
		internal static void SetAngularVelocity(Rigidbody rb, Vector3 v) { var b = BodyOf(rb); if (b != null) b.AngularVelocity = -Transform.ToGodot(v); }
		internal static void Sleep(Rigidbody rb, bool sleep) { var b = BodyOf(rb); if (b != null) b.Sleeping = sleep; }
		internal static bool IsSleeping(Rigidbody rb) { var b = BodyOf(rb); return b != null && b.Sleeping; }
		internal static void AddForce(Rigidbody rb, Vector3 f, ForceMode mode)
		{
			var b = BodyOf(rb);
			if (b == null) return;
			var g = Transform.ToGodot(f);
			switch (mode)
			{
				case ForceMode.Impulse: b.ApplyCentralImpulse(g); break;
				case ForceMode.VelocityChange: b.LinearVelocity += g; break;
				case ForceMode.Acceleration: b.ApplyCentralForce(g * Math.Max(1e-4f, b.Mass)); break;   // acceleration = force / mass
				default: b.ApplyCentralForce(g); break;                                               // Force: per physics tick
			}
		}
		internal static void AddForceAt(Rigidbody rb, Vector3 f, Vector3 worldPos, ForceMode mode)
		{
			var b = BodyOf(rb);
			if (b == null) { AddForce(rb, f, mode); return; }
			var g = Transform.ToGodot(f); var p = Transform.ToGodot(worldPos);
			if (mode == ForceMode.Impulse) b.ApplyImpulse(g, p - b.GlobalPosition);
			else b.ApplyForce(g * (mode == ForceMode.Acceleration ? Math.Max(1e-4f, b.Mass) : 1f), p - b.GlobalPosition);
		}
		internal static void AddTorque(Rigidbody rb, Vector3 t, ForceMode mode)
		{
			var b = BodyOf(rb);
			if (b == null) return;
			var g = -Transform.ToGodot(t);   // axial (see GetAngularVelocity)
			if (mode == ForceMode.Impulse || mode == ForceMode.VelocityChange) b.ApplyTorqueImpulse(g);
			else b.ApplyTorque(g);
		}
		/// simulated bodies write their transform back (kinematic/frozen ones are pushed like static bodies)
		internal static void SyncRigidbodies()
		{
			foreach (var kv in s_RigidBodies.ToArray())
			{
				var rb = kv.Key; var b = kv.Value;
				if (rb == null || rb.m_Destroyed || b == null || !G.GodotObject.IsInstanceValid(b)) { s_RigidBodies.Remove(rb); if (b != null) { s_Frozen.Remove(b); s_BodyStamp.Remove(b); } continue; }
				if (Frozen(b)) continue;   // driven by the GameObject transform (SyncAll pushes it)
				BumpBody(b);   // simulated: moves by itself
				var gt = b.GlobalTransform;
				var t = rb.transform;
				t.SetGodotPosition(gt.Origin); t.SetGodotRotation(gt.Basis.GetRotationQuaternion());   // Godot space, no conversion
			}
		}
		internal static void DropRigidbody(Rigidbody rb)
		{
			if (s_RigidBodies.TryGetValue(rb, out var b)) { if (b != null) { s_Frozen.Remove(b); s_BodyStamp.Remove(b); } if (G.GodotObject.IsInstanceValid(b)) b.QueueFree(); s_RigidBodies.Remove(rb); }
			rb.m_Godot = null;
		}

		// ------------------------------------------------------------ joints (Unity Joint -> Godot Joint3D)
		static readonly HashSet<Joint> s_Joints = new();
		internal static void AttachJoint(Joint j) { s_Joints.Add(j); }
		internal static void DetachJoint(Joint j) { s_Joints.Remove(j); if (j.m_Joint != null && G.GodotObject.IsInstanceValid(j.m_Joint)) j.m_Joint.QueueFree(); j.m_Joint = null; }
		/// Unity joints: `anchor` is in this joint's local space, `axis` its rotation axis. Created once both rigid bodies exist
		/// (ragdoll joints are set up after the bones' bodies). CharacterJoint -> ConeTwistJoint3D with the tighter swing limit
		/// as the cone and [low,high] twist as the twist span; HingeJoint -> HingeJoint3D limits; FixedJoint -> fully locked
		/// ConeTwistJoint3D; SpringJoint has no Godot equivalent and is left unconstrained (documented).
		internal static void SyncJoints()
		{
			foreach (var j in s_Joints)
			{
				if (j == null || j.m_Destroyed) continue;
				if (j.m_Joint != null && G.GodotObject.IsInstanceValid(j.m_Joint)) continue;
				var self = j.gameObject.GetComponent<Rigidbody>();
				var other = j.connectedBody;
				if (self == null || UnityRuntime.WorldRoot == null) continue;
				var bSelf = EnsureBody(self);
				if (bSelf == null) continue;
				G.RigidBody3D bOther = other != null ? EnsureBody(other) : null;
				if (other != null && bOther == null) continue;
				var t = j.transform;
				Vector3 worldAnchor = t.TransformPoint(j.anchor);
				var xf = new G.Transform3D(new G.Basis(Transform.ToGodot(t.rotation).Normalized()), Transform.ToGodot(worldAnchor));
				G.Joint3D node;
				switch (j)
				{
					case CharacterJoint cj:
					{
						float swing = Math.Max(0f, Math.Min(cj.swing1Limit, cj.swing2Limit));
						var ct = new G.ConeTwistJoint3D { SwingSpan = swing, TwistSpan = Math.Max(0f, cj.highTwistLimit - cj.lowTwistLimit) };
						node = ct;
						break;
					}
					case HingeJoint hj:
						var h = new G.HingeJoint3D();
						h.SetParam(G.HingeJoint3D.Param.LimitUpper, -hj.minLimit * Mathf.Deg2Rad);   // the mirror reverses the sense about the (mirrored) axis: [min,max] -> [-max,-min]
						h.SetParam(G.HingeJoint3D.Param.LimitLower, -hj.maxLimit * Mathf.Deg2Rad);
						h.SetFlag(G.HingeJoint3D.Flag.UseLimit, hj.useLimits);
						h.SetParam(G.HingeJoint3D.Param.MotorTargetVelocity, -hj.motorTargetVelocity * Mathf.Deg2Rad);
						h.SetParam(G.HingeJoint3D.Param.MotorMaxImpulse, hj.motorForce * CW.Port.GameTime.fixedDeltaTime);
						h.SetFlag(G.HingeJoint3D.Flag.EnableMotor, hj.useMotor);
						node = h;
						break;
					case FixedJoint _:
						node = new G.ConeTwistJoint3D { SwingSpan = 0f, TwistSpan = 0f };
						break;
					default:
						continue;   // SpringJoint: no Godot spring joint in 3D
				}
				node.Name = "joint_" + j.gameObject.name;
				node.GlobalTransform = xf;
				node.NodeA = bOther != null ? bOther.GetPath() : new G.NodePath();
				node.NodeB = bSelf.GetPath();
				node.ExcludeNodesFromCollision = !j.enableCollision;
				UnityRuntime.WorldRoot.AddChild(node);
				j.m_Joint = node;
			}
		}

		// ------------------------------------------------------------ CharacterController (PhysX CCT style: up / side / down passes)
		static int s_MoveLog, s_MoveCalls;
		internal static CollisionFlags MoveController(CharacterController cc, Vector3 motion)
		{
			if (CW.Port.Px.PxEngine.Active)
			{
				// PhysX 2.8 NxCharacter port (Port/Physics/PhysX, HISTORY.md (PHYSX)); the Godot body only follows for Jolt-side queries
				var f = CW.Port.Px.PxController.Move(cc, motion);
				if (cc.m_Body != null && G.GodotObject.IsInstanceValid(cc.m_Body)) SyncTransform(cc);
				return f;
			}
			if (cc.m_Body is not G.CharacterBody3D body || !G.GodotObject.IsInstanceValid(body)) { cc.transform.position += motion; return CollisionFlags.None; }
			Vector3 start = cc.transform.position;
			SyncTransform(cc);
			// PhysX CCT (Unity 4) only sweeps: it never pushes itself out of shapes it already overlaps. Godot's MoveAndCollide
			// always depenetrates, which made the host's client and server capsules of the same player (layers 28/30, not
			// ignored in the matrix) shove each other every tick. Other controllers overlapping at the start are excluded for
			// this move; ones it runs into during the move still block it.
			// HOTSPOTS S09: the lists, exclude arrays and the overlap query are reused (a move started from inside a move's
			// OnControllerColliderHit gets its own); overlapping controllers are found by collider id, results disposed.
			bool outer = s_MoveDepth++ == 0;
			var overlapping = outer ? s_Overlapping : new List<G.PhysicsBody3D>();
			overlapping.Clear();
			var rid = body.GetRid();
			s_SweepExclude = outer ? s_SweepExcludeOuter : new G.Collections.Array<G.Rid>();
			s_SweepExclude.Clear(); s_SweepExclude.Add(rid);
			var space = Space; var shape = cc.m_Shape?.Shape;
			if (shape != null && space != null)
			{
				var q = outer ? (s_OverlapQ ??= new G.PhysicsShapeQueryParameters3D { CollideWithAreas = false }) : new G.PhysicsShapeQueryParameters3D { CollideWithAreas = false };
				var ex = outer ? s_OverlapExclude : new G.Collections.Array<G.Rid>();
				ex.Clear(); ex.Add(rid);
				q.Shape = shape; q.Transform = cc.m_Shape.GlobalTransform; q.CollisionMask = body.CollisionMask; q.Exclude = ex;
				var found = space.IntersectShape(q, 8);
				for (int i = 0; i < found.Count; i++)
				{
					using var r = found[i];
					if (s_ByBody.TryGetValue((ulong)(long)r[k_ColliderId], out var oc) && oc is CharacterController occ && occ.m_Body is G.CharacterBody3D other && other != body && G.GodotObject.IsInstanceValid(other))
					{ body.AddCollisionExceptionWith(other); overlapping.Add(other); s_SweepExclude.Add(other.GetRid()); }
				}
			}
			var sq = s_SweepQ ??= new G.PhysicsShapeQueryParameters3D { CollideWithAreas = false, Margin = 0f };   // the sweeps' exclude list, set once per move
			var sr = s_SweepR ??= new G.PhysicsShapeQueryParameters3D { CollideWithAreas = false, Margin = 0.01f };
			sq.Exclude = s_SweepExclude; sr.Exclude = s_SweepExclude;
			try { return MoveControllerInner(cc, body, motion, start); }
			finally
			{
				foreach (var o in overlapping) if (G.GodotObject.IsInstanceValid(o)) body.RemoveCollisionExceptionWith(o);
				overlapping.Clear();
				if (--s_MoveDepth > 0) { sq.Exclude = s_SweepExcludeOuter; sr.Exclude = s_SweepExcludeOuter; s_SweepExclude = s_SweepExcludeOuter; }   // back to the outer move's list
			}
		}
		static int s_MoveDepth;
		static readonly List<G.PhysicsBody3D> s_Overlapping = new();
		static readonly G.Collections.Array<G.Rid> s_SweepExcludeOuter = new(), s_OverlapExclude = new();
		static G.PhysicsShapeQueryParameters3D s_OverlapQ;
		static readonly Stack<List<ControllerColliderHit>> s_HitLists = new();
		// ---- Unity's CharacterController.Move is PhysX 2.8's NxController::move. Ported from CWClient.exe (Ghidra: _reference/unity_player_decomp/cct/NOTES.md):
		// Controller::move FUN_00851d80 -> SweepTest::moveCharacter FUN_00851330 (up / side / down passes) -> SweepTest::doSweepTest FUN_00850c90 (the slide loop).
		static G.Collections.Array<G.Rid> s_SweepExclude = new();
		static G.PhysicsShapeQueryParameters3D s_SweepQ, s_SweepR;

		static CollisionFlags MoveControllerInner(CharacterController cc, G.CharacterBody3D body, Vector3 motion, Vector3 start)
		{
			var hits = s_HitLists.Count > 0 ? s_HitLists.Pop() : new List<ControllerColliderHit>();   // HOTSPOTS S09: pooled
			try { return MoveControllerInnerHits(cc, body, motion, start, hits); }
			finally { hits.Clear(); s_HitLists.Push(hits); }
		}
		static CollisionFlags MoveControllerInnerHits(CharacterController cc, G.CharacterBody3D body, Vector3 motion, Vector3 start, List<ControllerColliderHit> hits)
		{
			// Controller::move: moveCharacter; ending on a non-walkable slope makes it restore the position and re-run in "constrained climbing" mode
			bool nonWalkable = MoveCharacter(cc, body, motion, false, hits, out var flags);
			if (nonWalkable)
			{
				body.GlobalPosition = Transform.ToGodot(start); cc.transform.SetGodotPosition(body.GlobalPosition); hits.Clear();
				MoveCharacter(cc, body, motion, true, hits, out flags);
			}
			cc.collisionFlags = flags;
			cc.velocity = CW.Port.GameTime.deltaTime > 0 ? (cc.transform.position - start) / CW.Port.GameTime.deltaTime : Vector3.zero;
			if (CW.CWBoot.DebugMode && s_MoveLog < 60 && (cc.gameObject.name == "server_player" || cc.gameObject.name.StartsWith("client_")) && (++s_MoveCalls % 25) == 0)
			{ s_MoveLog++; CW.Port.Log.Info($"[CCT] {cc.gameObject.name} unityLayer={cc.gameObject.layer} bodyLayer=0x{body.CollisionLayer:x} bodyMask=0x{body.CollisionMask:x} (terrain layer11 in mask: {(body.CollisionMask & 2048u) != 0}) motion={motion.x:F4},{motion.y:F4},{motion.z:F4} start={start} end={cc.transform.position} flags={flags} hits={hits.Count} [{string.Join("; ", hits.Take(4).Select(h => (h.collider == null ? "?" : h.collider.gameObject.name + "/L" + h.collider.gameObject.layer) + " n=" + h.normal))}]"); }
			foreach (var h in hits) UnityRuntime.SendMessage(cc.gameObject, "OnControllerColliderHit", h, false);
			return flags;
		}

		/// SweepTest::moveCharacter. Returns true when the DOWN pass ended on a non-walkable slope (the caller re-runs constrained).
		static bool MoveCharacter(CharacterController cc, G.CharacterBody3D body, Vector3 motion, bool constrained, List<ControllerColliderHit> hits, out CollisionFlags flags)
		{
			flags = CollisionFlags.None;
			float dp = motion.y;
			// the step offset is dropped when moving up or in constrained mode; it is added to the up pass only when there is a side move
			float step = (dp > 0f || constrained) ? 0f : cc.stepOffset;
			var side = new Vector3(motion.x, 0f, motion.z);
			float up = Math.Max(dp, 0f), down = Math.Min(dp, 0f);
			if (side.sqrMagnitude > 0f && step > 0f) up += step;
			float minDist = cc.minMoveDistance, offset = Math.Max(0.001f, cc.skinWidth);
			float slopeCos = Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad);
			float y0 = cc.transform.position.y;
			int sideIters = 10;
			// pass 0: UP (one iteration; skipped in constrained mode)
			if (!constrained && up > 0f)
			{
				bool upSwept = DoSweep(cc, body, new Vector3(0f, up, 0f), 1, minDist, offset, false, false, false, hits, out int upHits, out _);
				if (upHits != 0)
				{
					flags |= CollisionFlags.Above;
					float moved = cc.transform.position.y - y0;
					if (upSwept && step > moved) step = moved;   // the step is only what was really climbed
					sideIters = 2;
				}
			}
			// pass 1: SIDE
			if (side.sqrMagnitude > 0f)
			{
				DoSweep(cc, body, side, sideIters, minDist, offset, false, constrained, false, hits, out int sideHits, out _);
				if (sideHits != 0) flags |= CollisionFlags.Sides;
			}
			// pass 2: DOWN (undoes the step, plus the downward motion); 8 more iterations once its first sweep hits
			float downMove = down - (side.sqrMagnitude > 0f ? step : 0f);
			bool onNonWalkable = false;
			if (downMove < 0f)
			{
				DoSweep(cc, body, new Vector3(0f, downMove, 0f), 1, minDist, offset, true, constrained, false, hits, out int downHits, out var nDown);
				if (downHits != 0)
				{
					flags |= CollisionFlags.Below;
					if (!constrained && side.sqrMagnitude > 0f && nDown.y > 0.05f && nDown.y < slopeCos) onNonWalkable = true;
				}
			}
			return onNonWalkable;
		}

		/// SweepTest::doSweepTest: sweep the capsule along the displacement; on a hit stop contactOffset short of the surface and slide along the tangent
		/// with the remaining length. Returns true when a sweep was made.
		internal static bool s_SweepLog;   // TEMP-CMDLOG
		static bool DoSweep(CharacterController cc, G.CharacterBody3D body, Vector3 disp, int maxIter, float minDist, float offset, bool extraOnFirstHit, bool constrained, bool normalize,
			List<ControllerColliderHit> hits, out int collisions, out Vector3 lastNormal)
		{
			collisions = 0; lastNormal = Vector3.zero;
			if (disp.sqrMagnitude <= 0f) return false;
			Vector3 pos = cc.transform.position, target = pos + disp;
			bool swept = false; int iters = maxIter;
			while (iters > 0)
			{
				Vector3 dir = target - pos; float length = dir.magnitude;
				int itersAtStart = iters; iters--;
				if (length < minDist || length <= 0f) break;                // stays where it is
				dir /= length;
				if (Vector3.Dot(disp, dir) <= 0f) break;                      // never slide back against the original displacement
				swept = true;
				bool __hit = SweepCapsule(cc, body, dir, length + offset, out float t, out Vector3 n, out ulong otherId, out Vector3 point);
				if (s_SweepLog) CW.Port.Log.Info($"[sweep] pos {pos.x:R} {pos.y:R} {pos.z:R} dir {dir.x:R} {dir.y:R} {dir.z:R} len {length + offset:R} hit {__hit} t {(__hit ? t : -1f):R} n {(__hit ? n.x : 0f):R} {(__hit ? n.y : 0f):R} {(__hit ? n.z : 0f):R} c {constrained} off {offset:R}");   // TEMP-CMDLOG
				if (!__hit)
				{
					SetControllerPosition(cc, body, target);                  // free: the whole displacement
					break;
				}
				if (t > offset) { pos += dir * (t - offset); SetControllerPosition(cc, body, pos); }   // stops contactOffset short; never pushes out
				s_ByBody.TryGetValue(otherId, out var oc);
				hits.Add(new ControllerColliderHit { controller = cc, collider = oc, point = point, normal = n, moveDirection = disp.normalized, moveLength = disp.magnitude });
				if (extraOnFirstHit && collisions == 0) iters = itersAtStart + 8;
				collisions++; lastNormal = n;
				if (constrained) { n.y = 0f; if (n.sqrMagnitude > 0f) n = n.normalized; }
				float dn = Vector3.Dot(dir, n);
				Vector3 sl = dir - n * (2f * dn);                             // K = 2.0 (0xb709ac)
				if (sl.sqrMagnitude > 0f) sl = sl.normalized;
				sl -= n * Vector3.Dot(sl, n);                                 // the tangent of dir
				if (normalize && sl.sqrMagnitude > 0f) sl = sl.normalized;
				float remaining = (target - pos).magnitude;                   // from the new position to the old target (contains the offset back-off)
				target = pos + sl * remaining;
			}
			return swept;
		}

		static void SetControllerPosition(CharacterController cc, G.CharacterBody3D body, Vector3 p)
		{
			body.GlobalPosition = Transform.ToGodot(p);
			cc.transform.SetGodotPosition(body.GlobalPosition);
		}

		/// the capsule swept along dir for dist (a pure shape cast: unlike MoveAndCollide it never depenetrates, like the original). t = distance to the first contact.
		static bool SweepCapsule(CharacterController cc, G.CharacterBody3D body, Vector3 dir, float dist, out float t, out Vector3 normal, out ulong colliderId, out Vector3 point)
		{
			t = dist; normal = Vector3.zero; colliderId = 0; point = Vector3.zero;
			var space = Space; var shape = cc.m_Shape?.Shape; if (space == null || shape == null) return false;
			var xf = cc.m_Shape.GlobalTransform;
			var q = s_SweepQ;   // reused: the controller sweeps several times per tick per player (exclude list set by MoveController)
			q.Shape = shape; q.Transform = xf; q.Motion = Transform.ToGodot(dir * dist); q.CollisionMask = body.CollisionMask;
			var frac = space.CastMotion(q);
			if (frac.Length < 2 || frac[0] >= 1f) return false;
			t = dist * frac[0];
			var at = new G.Transform3D(xf.Basis, xf.Origin + Transform.ToGodot(dir * (dist * frac[1])));
			var r = s_SweepR;
			r.Shape = shape; r.Transform = at; r.Motion = G.Vector3.Zero; r.CollisionMask = body.CollisionMask;
			using var info = space.GetRestInfo(r);
			if (info.Count > 0)
			{
				var gp = (G.Vector3)info[k_Point];
				normal = Transform.FromGodot((G.Vector3)info[k_Normal]); point = Transform.FromGodot(gp);
				colliderId = (ulong)(long)info[k_ColliderId];   // HOTSPOTS S09: the id (InstanceFromId made a wrapper per contact)
			}
			else normal = -dir;
			return true;
		}
	}
}
