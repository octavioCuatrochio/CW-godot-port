using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Unity ProjectSettings exported by _tools/export_project_settings.py (res://data/project_settings.json).
	internal static class ProjectSettingsData
	{
		public static string[] Layers = new string[32];
		public static string[] Tags = Array.Empty<string>();
		/// Unity m_LayerCollisionMatrix: bit j of row i set = layers i and j collide
		public static uint[] CollideMatrix = new uint[32];
		public static List<Dictionary<string, string>> InputAxes = new();
		static bool s_Loaded;
		public static void Load()
		{
			if (s_Loaded) return; s_Loaded = true;
			var txt = G.FileAccess.GetFileAsString("res://data/project_settings.json");
			var d = G.Json.ParseString(txt).AsGodotDictionary();
			var layers = d["layers"].AsGodotArray(); for (int i = 0; i < 32; i++) Layers[i] = (string)layers[i];
			Tags = d["tags"].AsGodotArray().Select(v => (string)v).ToArray();
			var t = d["time"].AsGodotDictionary(); CW.Port.GameTime.fixedDeltaTime = (float)t["fixedDeltaTime"]; CW.Port.GameTime.maximumDeltaTime = (float)t["maximumDeltaTime"];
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
		static G.PhysicsDirectSpaceState3D Space => World?.DirectSpaceState;

		// ------------------------------------------------------------ bodies
		internal static void Attach(Collider c)
		{
			s_Colliders.Add(c);
			Refresh(c);
		}
		internal static void Detach(Collider c)
		{
			s_Colliders.Remove(c);
			if (c.m_Body != null && G.GodotObject.IsInstanceValid(c.m_Body)) { s_ByBody.Remove(c.m_Body.GetInstanceId()); c.m_Body.QueueFree(); }
			c.m_Body = null; c.m_Shape = null;
		}
		static uint MaskFor(int layer) => ProjectSettingsData.CollideMatrix[Mathf.Clamp(layer, 0, 31)];
		internal static void Refresh(Collider c)
		{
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
					else c.m_Shape.Shape = new G.ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = true };
					break;
				}
				case TerrainCollider tc when tc.terrainData != null:
				{
					var td = tc.terrainData; int w = td.heightmapWidth, h = td.heightmapHeight; var sc = td.heightmapScale;
					var faces = new List<G.Vector3>();
					G.Vector3 P(int x, int z) => Transform.ToGodot(CW.Port.UnitySpace.Point(new Vector3(x * sc.x, td.m_Heights[z, x] * sc.y, z * sc.z)));   // Unity grid -> Godot space
					for (int z = 0; z < h - 1; z++) for (int x = 0; x < w - 1; x++) { faces.Add(P(x, z)); faces.Add(P(x + 1, z)); faces.Add(P(x, z + 1)); faces.Add(P(x + 1, z)); faces.Add(P(x + 1, z + 1)); faces.Add(P(x, z + 1)); }
					c.m_Shape.Shape = new G.ConcavePolygonShape3D { Data = faces.ToArray(), BackfaceCollision = true };
					break;
				}
			}
			c.m_Shape.Position = Transform.ToGodot(Vector3.Scale(center, s));
		}
		internal static void SyncTransform(Collider c)
		{
			if (c.m_Body == null || !G.GodotObject.IsInstanceValid(c.m_Body)) return;
			if (c.m_Body is G.RigidBody3D rbBody && !rbBody.Freeze) return;   // simulated bodies move the transform
			var t = c.transform;
			// TerrainCollider: Unity terrains ignore the GameObject's rotation/scale (position only)
			var basis = c is TerrainCollider ? G.Basis.Identity : new G.Basis(t.GodotRotation.Normalized());
			c.m_Body.GlobalTransform = new G.Transform3D(basis, t.GodotPosition);
		}
		/// called after Update/LateUpdate: keep bodies on their (possibly moved) GameObjects
		internal static void SyncAll()
		{
			foreach (var c in s_Colliders)
			{
				if (c is CharacterController) continue;
				if (c.gameObject.GetComponent<Rigidbody>() is Rigidbody rb && BodyOf(rb) != null && !BodyOf(rb).Freeze) continue;   // simulated: read back instead
				SyncTransform(c);
			}
			SyncRigidbodies();
			SyncJoints();
		}

		internal static Bounds Bounds(Collider c)
		{
			if (c.m_Shape?.Shape == null) return new Bounds(c.transform.position, Vector3.zero);
			var aabb = c.m_Shape.GlobalTransform * c.m_Shape.Shape.GetDebugMesh().GetAabb();
			var mn = Transform.FromGodot(aabb.Position); var mx = Transform.FromGodot(aabb.End);
			var b = new Bounds(mn, Vector3.zero); b.Encapsulate(mx); return b;
		}

		// ------------------------------------------------------------ queries (Unity space in/out)
		static RaycastHit ToHit(G.Collections.Dictionary r, Vector3 origin)
		{
			var h = new RaycastHit();
			h.m_Point = Transform.FromGodot((G.Vector3)r["position"]);
			h.m_Normal = Transform.FromGodot((G.Vector3)r["normal"]);
			h.m_Distance = Vector3.Distance(origin, h.m_Point);
			var obj = (G.GodotObject)r["collider"];
			s_ByBody.TryGetValue(obj?.GetInstanceId() ?? 0, out h.m_Collider);
			return h;
		}
		internal static bool Raycast(Vector3 origin, Vector3 dir, out RaycastHit hit, float distance, int mask)
		{
			hit = default;
			var space = Space; if (space == null) return false;
			Vector3 d = dir.normalized; if (d.sqrMagnitude < 1e-12f) return false;
			float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			var q = G.PhysicsRayQueryParameters3D.Create(Transform.ToGodot(origin), Transform.ToGodot(origin + d * dist), (uint)mask);
			q.CollideWithAreas = Physics.raycastsHitTriggers; q.HitBackFaces = false;
			var r = space.IntersectRay(q);
			if (r.Count == 0) return false;
			hit = ToHit(r, origin); return hit.m_Collider != null || true;
		}
		internal static RaycastHit[] RaycastAll(Vector3 origin, Vector3 dir, float distance, int mask)
		{
			var space = Space; var list = new List<RaycastHit>(); if (space == null) return list.ToArray();
			Vector3 d = dir.normalized; float dist = float.IsInfinity(distance) || distance > 1e5f ? 1e5f : distance;
			var exclude = new G.Collections.Array<G.Rid>();
			for (int i = 0; i < 64; i++)
			{
				var q = G.PhysicsRayQueryParameters3D.Create(Transform.ToGodot(origin), Transform.ToGodot(origin + d * dist), (uint)mask, exclude);
				q.CollideWithAreas = Physics.raycastsHitTriggers;
				var r = space.IntersectRay(q); if (r.Count == 0) break;
				list.Add(ToHit(r, origin)); exclude.Add((G.Rid)r["rid"]);
			}
			return list.ToArray();
		}
		internal static Collider[] OverlapSphere(Vector3 pos, float radius, int mask)
		{
			var space = Space; if (space == null) return Array.Empty<Collider>();
			var p = new G.PhysicsShapeQueryParameters3D { Shape = new G.SphereShape3D { Radius = radius }, Transform = new G.Transform3D(G.Basis.Identity, Transform.ToGodot(pos)), CollisionMask = (uint)mask, CollideWithAreas = true };
			return space.IntersectShape(p, 256).Select(r => s_ByBody.TryGetValue(((G.GodotObject)r["collider"]).GetInstanceId(), out var c) ? c : null).Where(c => c != null).Distinct().ToArray();
		}
		internal static bool CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 dir, out RaycastHit hit, float distance, int mask, bool overlapOnly = false)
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
		internal static void IgnoreCollision(Collider a, Collider b, bool ignore)
		{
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
			b.Freeze = rb.isKinematic || !rb.gameObject.activeInHierarchy;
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
			b.GlobalTransform = new G.Transform3D(new G.Basis(t.GodotRotation.Normalized()), t.GodotPosition);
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
				if (rb == null || rb.m_Destroyed || b == null || !G.GodotObject.IsInstanceValid(b)) { s_RigidBodies.Remove(rb); continue; }
				if (b.Freeze) continue;   // driven by the GameObject transform (SyncAll pushes it)
				var gt = b.GlobalTransform;
				var t = rb.transform;
				t.SetGodotPosition(gt.Origin); t.SetGodotRotation(gt.Basis.GetRotationQuaternion());   // Godot space, no conversion
			}
		}
		internal static void DropRigidbody(Rigidbody rb)
		{
			if (s_RigidBodies.TryGetValue(rb, out var b)) { if (G.GodotObject.IsInstanceValid(b)) b.QueueFree(); s_RigidBodies.Remove(rb); }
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
			if (cc.m_Body is not G.CharacterBody3D body || !G.GodotObject.IsInstanceValid(body)) { cc.transform.position += motion; return CollisionFlags.None; }
			Vector3 start = cc.transform.position;
			SyncTransform(cc);
			// PhysX CCT (Unity 4) only sweeps: it never pushes itself out of shapes it already overlaps. Godot's MoveAndCollide
			// always depenetrates, which made the host's client and server capsules of the same player (layers 28/30, not
			// ignored in the matrix) shove each other every tick. Other controllers overlapping at the start are excluded for
			// this move; ones it runs into during the move still block it.
			var overlapping = new List<G.PhysicsBody3D>();
			if (cc.m_Shape?.Shape != null && Space != null)
			{
				var q = new G.PhysicsShapeQueryParameters3D { Shape = cc.m_Shape.Shape, Transform = cc.m_Shape.GlobalTransform, CollisionMask = body.CollisionMask, CollideWithAreas = false };
				q.Exclude = new Godot.Collections.Array<G.Rid> { body.GetRid() };
				foreach (var r in Space.IntersectShape(q, 8))
					if (r["collider"].AsGodotObject() is G.CharacterBody3D other && other != body) { body.AddCollisionExceptionWith(other); overlapping.Add(other); }
			}
			try { return MoveControllerInner(cc, body, motion, start); }
			finally { foreach (var o in overlapping) if (G.GodotObject.IsInstanceValid(o)) body.RemoveCollisionExceptionWith(o); }
		}
		static CollisionFlags MoveControllerInner(CharacterController cc, G.CharacterBody3D body, Vector3 motion, Vector3 start)
		{
			CollisionFlags flags = CollisionFlags.None;
			var hits = new List<ControllerColliderHit>();
			Vector3 horizontal = new Vector3(motion.x, 0, motion.z);
			float up = Math.Max(0f, motion.y), down = Math.Min(0f, motion.y);
			float step = horizontal.sqrMagnitude > 0f ? cc.stepOffset : 0f;
			float slopeCos = Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad);
			// 1) up pass (jump + step offset)
			float upMove = up + step;
			if (upMove > 0f && Slide(cc, body, new Vector3(0, upMove, 0), hits, out var nUp)) { if (nUp.y < -0.1f) flags |= CollisionFlags.Above; }
			float actuallyUp = cc.transform.position.y - start.y;
			// 2) side pass
			if (horizontal.sqrMagnitude > 0f && Slide(cc, body, horizontal, hits, out var nSide))
			{
				flags |= CollisionFlags.Sides;
			}
			// 3) down pass (undo step + downward motion)
			float downMove = down - Math.Min(step, actuallyUp);
			if (downMove < 0f && Slide(cc, body, new Vector3(0, downMove, 0), hits, out var nDown))
			{
				if (nDown.y >= slopeCos || nDown.y > 0.05f) flags |= CollisionFlags.Below;
			}
			if ((flags & CollisionFlags.Below) == 0 && motion.y <= 0f)
			{
				// PhysX keeps a contact offset (skinWidth) and reports ground within it; a sweep shorter than Godot's safe
				// margin finds nothing, so probe the skin width below as well (also covers zero downward motion)
				// probe ground contact within skin width
				if (body.TestMove(body.GlobalTransform, new G.Vector3(0, -Math.Max(cc.skinWidth, 0.01f), 0))) flags |= CollisionFlags.Below;
			}
			cc.collisionFlags = flags;
			cc.velocity = CW.Port.GameTime.deltaTime > 0 ? (cc.transform.position - start) / CW.Port.GameTime.deltaTime : Vector3.zero;
			if (CW.CWBoot.DebugMode && s_MoveLog < 40 && cc.gameObject.name == "server_player" && (++s_MoveCalls % 25) == 0)
			{ s_MoveLog++; CW.Port.Log.Info($"[CCT] {cc.gameObject.name} motion={motion.x:F4},{motion.y:F4},{motion.z:F4} start={start} end={cc.transform.position} flags={flags} hits={hits.Count} [{string.Join("; ", hits.Take(4).Select(h => (h.collider == null ? "?" : h.collider.gameObject.name + "/L" + h.collider.gameObject.layer) + " n=" + h.normal))}]"); }
			foreach (var h in hits) UnityRuntime.SendMessage(cc.gameObject, "OnControllerColliderHit", h, false);
			return flags;
		}
		static bool Slide(CharacterController cc, G.CharacterBody3D body, Vector3 motion, List<ControllerColliderHit> hits, out Vector3 lastNormal)
		{
			lastNormal = Vector3.zero; bool hitAny = false;
			Vector3 remaining = motion;
			for (int i = 0; i < 4 && remaining.sqrMagnitude > 1e-10f; i++)
			{
				var col = body.MoveAndCollide(Transform.ToGodot(remaining), false, Math.Max(0.001f, cc.skinWidth * 0.1f));
				cc.transform.SetGodotPosition(body.GlobalPosition);
				if (col == null) break;
				hitAny = true;
				Vector3 n = Transform.FromGodot(col.GetNormal()); lastNormal = n;
				s_ByBody.TryGetValue(((G.GodotObject)col.GetCollider()).GetInstanceId(), out var other);
				hits.Add(new ControllerColliderHit { controller = cc, collider = other, point = Transform.FromGodot(col.GetPosition()), normal = n, moveDirection = motion.normalized, moveLength = motion.magnitude });
				Vector3 rem = Transform.FromGodot(col.GetRemainder());
				remaining = rem - n * Vector3.Dot(rem, n);
			}
			return hitAny;
		}
	}
}
