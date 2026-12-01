using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port.Px
{
	/// `--cw-selftest` case "physx": the PhysX 2.8 port on its own geometry (a test area far from the level) and against
	/// Jolt on the loaded level. Drives PxController / PxQuery directly, whatever --cw-physics says.
	internal static class PxSelfTest
	{
		static readonly Vector3 Base = new(5000f, 200f, 5000f);

		static GameObject Box(string name, Vector3 pos, Vector3 size, Quaternion rot, List<GameObject> made)
		{
			var go = new GameObject(name); made.Add(go);
			go.transform.position = pos; go.transform.rotation = rot;
			go.layer = 18;   // physics
			var b = go.AddComponent<BoxCollider>(); b.size = size;
			return go;
		}
		static CharacterController Player(Vector3 feet, List<GameObject> made)
		{
			var go = new GameObject("px_player"); made.Add(go);
			go.layer = 30;   // server_capsules: mask terrain | triggers | physics | physics_move (the game's matrix)
			go.transform.position = feet;
			var cc = go.AddComponent<CharacterController>();
			cc.radius = 0.4f; cc.height = 2f; cc.center = new Vector3(0, 1, 0); cc.skinWidth = 0.08f; cc.stepOffset = 0.3f; cc.slopeLimit = 45f;
			return cc;
		}
		/// gravity-only moves until it rests (or n frames)
		static CollisionFlags Settle(CharacterController cc, int n = 60)
		{
			CollisionFlags f = 0;
			for (int i = 0; i < n; i++) f = PxController.Move(cc, new Vector3(0, -0.2f, 0));
			return f;
		}
		static CollisionFlags Walk(CharacterController cc, Vector3 step, int n)
		{
			CollisionFlags f = 0;
			for (int i = 0; i < n; i++) f = PxController.Move(cc, step + new Vector3(0, -0.15f, 0));
			return f;
		}

		internal static void Run(Action<bool, string, string> report)
		{
			// CW_PX_PROBE=x,y,z,r (Unity space): list the PhysX shapes near a point (what a controller there would touch)
			var probe = Environment.GetEnvironmentVariable("CW_PX_PROBE");
			if (!string.IsNullOrEmpty(probe))
			{
				var v = probe.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
				V3 c = new(v[0], v[1], v[2]), r = new(v[3], v[3], v[3]);
				var buf = new List<PxShape>();
				PxWorld.ShapesIn(c - r, c + r, 0xffffffffu, true, true, null, buf);
				foreach (var s in buf)
				{
					var go = s.col.gameObject; string path = go.name; for (var t = go.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
					CW.Port.Log.Info($"[px-probe] {path} corners={(s.corners == null ? "" : string.Join(" ", s.corners.Select(q => q.ToString())))} {s.col.GetType().Name} layer={go.layer}({LayerMask.LayerToName(go.layer)}) kind={s.kind} trigger={s.col.isTrigger} rb={(s.col.attachedRigidbody != null ? (s.col.attachedRigidbody.isKinematic ? "kinematic" : "dynamic") : "none")} bounds={s.min}..{s.max} inPlayerMask={(ProjectSettingsData.CollideMatrix[30] >> go.layer & 1) != 0}");
				}
			}
			// CW_PX_REPLAY=x,y,z,mx,my,mz,frames (Unity space, capsule centre): the game's player controller (radius 0.3, height
			// 1.74, step 0.35, slope 50, skin 0.08) moved with that motion per frame, traced
			var replay = Environment.GetEnvironmentVariable("CW_PX_REPLAY");
			if (!string.IsNullOrEmpty(replay))
			{
				var v = replay.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
				var go = new GameObject("px_replay"); go.layer = 28;
				go.transform.position = PxWorld.Port(new V3(v[0], v[1], v[2]));
				var cc = go.AddComponent<CharacterController>();
				cc.radius = 0.3f; cc.height = 1.74f; cc.center = Vector3.zero; cc.skinWidth = 0.08f; cc.stepOffset = 0.35f; cc.slopeLimit = 50f;
				PxController.Trace = true;
				for (int i = 0; i < (int)v[6]; i++) { var f = PxController.Move(cc, PxWorld.Port(new V3(v[3], v[4], v[5]))); CW.Port.Log.Info($"[px-replay] {i} pos={PxWorld.U(go.transform.position)} flags={f}"); }
				PxController.Trace = false;
				Object.Destroy(go);
			}
			Kernels(report);
			SceneRays(report);   // before the test objects exist (their Jolt bodies are placed at the next physics sync)
			SceneCapsules(report);
			var made = new List<GameObject>();
			try { Controller(report, made); }
			finally { foreach (var g in made) Object.Destroy(g); PxController.Trace = false; }
		}

		static void Kernels(Action<bool, string, string> report)
		{
			// a unit sphere dropped 5 m onto a flat triangle (front face up): distance 5 - 1, normal up
			var tris = new List<Tri> { new(new V3(-10, 0, -10), new V3(-10, 0, 30), new V3(30, 0, -10)) };
			if (V3.Dot(tris[0].DenormalizedNormal(), new V3(0, 1, 0)) < 0) tris[0] = tris[0].Flipped();
			bool ok = PxSweeps.SweepSphereTriangles(tris, 0, 1, new V3(1, 5, 1), 1f, new V3(0, -1, 0), 10f, -1, out var hit, out var n, out float d, out _);
			report(ok && Math.Abs(d - 4f) < 1e-4f && n.y > 0.9999f && Math.Abs(hit.y) < 1e-4f, "physx sweep sphere/triangle (face)", $"hit={ok} d={d} n={n} p={hit}");
			// edge region: the sphere passes beside the triangle's edge x=-10 at distance 0.5 -> touches the edge
			ok = PxSweeps.SweepSphereTriangles(tris, 0, 1, new V3(-10.5f, 5, 0), 1f, new V3(0, -1, 0), 10f, -1, out hit, out n, out d, out _);
			float expect = 5f - MathF.Sqrt(1f - 0.25f);
			report(ok && Math.Abs(d - expect) < 1e-3f, "physx sweep sphere/triangle (edge)", $"hit={ok} d={d} expected {expect} n={n}");
			// capsule (vertical) moving sideways into a wall triangle
			var wall = new List<Tri> { new(new V3(2, -5, -5), new V3(2, 5, -5), new V3(2, -5, 5)) };
			if (V3.Dot(wall[0].DenormalizedNormal(), new V3(-1, 0, 0)) < 0) wall[0] = wall[0].Flipped();
			ok = PxSweeps.SweepCapsuleTriangles(1, wall, 0, 1, V3.Zero, 0.5f, 1f, new V3(1, 0, 0), 10f, 0, out hit, out n, out d, out _);
			report(ok && Math.Abs(d - 1.5f) < 1e-4f && n.x < -0.9999f, "physx sweep capsule/triangle (side)", $"hit={ok} d={d} n={n}");
			// ray / capsule
			Span<float> ts = stackalloc float[2];
			int c = PxMath.RayCapsule(new V3(-5, 0, 0), new V3(1, 0, 0), new V3(0, -1, 0), new V3(0, 1, 0), 0.5f, ts);
			report(c == 2 && Math.Abs(Math.Min(ts[0], ts[1]) - 4.5f) < 1e-4f, "physx ray/capsule", $"n={c} t={ts[0]},{ts[1]}");
			// capsule / capsule head-on
			ok = PxSweeps.SweepCapsuleCapsule(new V3(0, -1, 0), new V3(0, 1, 0), 0.5f, new V3(3, -1, 0), new V3(3, 1, 0), 0.5f, new V3(1, 0, 0), 10f, out d, out _, out n);
			report(ok && Math.Abs(d - 2f) < 1e-4f && n.x < -0.999f, "physx sweep capsule/capsule", $"hit={ok} d={d} n={n}");
			// parallel capsules with a vertical offset (the controller after its step-offset lift): still a horizontal contact
			ok = PxSweeps.SweepCapsuleCapsule(new V3(0, 0.9f, 0), new V3(0, -0.3f, 0), 0.4f, new V3(0, 0.6f, 0.9f), new V3(0, -0.6f, 0.9f), 0.4f, new V3(0, 0, 1), 0.48f, out d, out _, out n);
			report(ok && Math.Abs(d - 0.1f) < 1e-4f && Math.Abs(n.y) < 1e-4f, "physx sweep capsule/capsule (offset)", $"hit={ok} d={d} n={n}");
			// sphere / capsule
			ok = PxSweeps.SweepSphereCapsule(new V3(-3, 0, 0), 0.5f, new V3(0, -1, 0), new V3(0, 1, 0), 0.5f, new V3(1, 0, 0), 10f, out d, out _, out n);
			report(ok && Math.Abs(d - 2f) < 1e-4f, "physx sweep sphere/capsule", $"hit={ok} d={d} n={n}");
		}

		static void Controller(Action<bool, string, string> report, List<GameObject> made)
		{
			// ground: top face at Base.y
			Box("px_ground", Base + new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), Quaternion.identity, made);
			var cc = Player(Base + new Vector3(0, 0.5f, 0), made);
			var f = Settle(cc);
			float y = cc.transform.position.y - Base.y;
			report((f & CollisionFlags.Below) != 0 && Math.Abs(y - cc.skinWidth) < 2e-3f, "physx controller rests on a box",
				$"feet {y:F5} above the ground (skin {cc.skinWidth}), flags {f}");

			// a wall at +x (Unity space +x = port -x: walk in port -x)
			Box("px_wall", Base + new Vector3(-5f, 1.5f, 0), new Vector3(1, 3, 10), Quaternion.identity, made);
			cc.transform.position = Base + new Vector3(-2f, 0.08f, 0); Settle(cc, 5);
			f = Walk(cc, new Vector3(-0.1f, 0, 0), 60);
			float gap = (-4.5f) - (cc.transform.position.x - Base.x);   // wall face at port x = -4.5
			report((f & CollisionFlags.Sides) != 0 && Math.Abs(-gap - (cc.radius + cc.skinWidth)) < 5e-3f, "physx controller stops at a wall",
				$"centre {(-gap):F4} from the wall face (radius+skin {cc.radius + cc.skinWidth}), flags {f}");

			// a 0.2 m step (under stepOffset 0.3): climbed; a 0.5 m step: blocks
			Box("px_step_low", Base + new Vector3(0, 0.1f, 6f), new Vector3(4, 0.2f, 2), Quaternion.identity, made);
			cc.transform.position = Base + new Vector3(0, 0.08f, 3f); Settle(cc, 5);
			float yLow = 0f;
			for (int i = 0; i < 30; i++) { Walk(cc, new Vector3(0, 0, 0.1f), 1); if (cc.transform.position.z - Base.z < 7f) yLow = Math.Max(yLow, cc.transform.position.y - Base.y); }
			report(Math.Abs(yLow - 0.28f) < 2e-3f && cc.transform.position.z - Base.z > 5f, "physx controller climbs a 0.2 m step",
				$"feet on the step {yLow:F4} (0.2 + skin), z now {cc.transform.position.z - Base.z:F3}");
			Box("px_step_high", Base + new Vector3(10f, 0.25f, 6f), new Vector3(4, 0.5f, 2), Quaternion.identity, made);
			cc.transform.position = Base + new Vector3(10f, 0.08f, 3f); Settle(cc, 5);
			Walk(cc, new Vector3(0, 0, 0.1f), 40);
			float zHigh = cc.transform.position.z - Base.z;
			report(zHigh < 5f - 0.4f + 0.01f && cc.transform.position.y - Base.y < 0.1f, "physx controller blocked by a 0.5 m step",
				$"stopped at z {zHigh:F4} (face at 5.0), feet y {cc.transform.position.y - Base.y:F4}");

			// ramps: 30 degrees walkable, 60 degrees not (slopeLimit 45)
			foreach (var (deg, walkable) in new[] { (30f, true), (60f, false) })
			{
				float x0 = deg < 45 ? -15f : -25f;
				var ramp = Box("px_ramp" + deg, Base + new Vector3(x0, 0, 15f), new Vector3(4, 0.2f, 20), Quaternion.Euler(-deg, 0, 0), made);
				// the end nearer the player must be the low one (the mirror makes the Euler sense easy to get wrong)
				if (ramp.transform.TransformPoint(new Vector3(0, 0.1f, -10f)).y > Base.y) { ramp.transform.rotation = Quaternion.Euler(deg, 0, 0); PhysicsBridge.Refresh(ramp.GetComponent<BoxCollider>()); }
				cc.transform.position = Base + new Vector3(x0, 0.08f, 10f); Settle(cc, 5);
				Walk(cc, new Vector3(0, 0, 0.1f), 120);
				float climbed = cc.transform.position.y - Base.y;
				report(walkable ? climbed > 1.5f : climbed < 1.0f, $"physx controller on a {deg} degree ramp ({(walkable ? "walkable" : "too steep")})",
					$"feet rose {climbed:F3} m, z {cc.transform.position.z - Base.z:F3}");
			}

			// another controller in the way (capsule/capsule)
			var other = Player(Base + new Vector3(20f, 0.08f, 6f), made);
			Settle(other, 5);
			other.gameObject.layer = 18;   // players do not collide with each other in this game (28/30 not in their mask); a controller on 'physics' does
			cc.transform.position = Base + new Vector3(20f, 0.08f, 2f); Settle(cc, 5);
			Walk(cc, new Vector3(0, 0, 0.1f), 60);
			float sep = other.transform.position.z - cc.transform.position.z;
			report(Math.Abs(sep - (cc.radius + other.radius + cc.skinWidth)) < 0.02f, "physx controller stops at another controller",
				$"centre distance {sep:F4} (radii+skin {cc.radius + other.radius + cc.skinWidth})");

			// scene queries see the controller's kinematic proxy (0.8 x radius, 0.8 x height), not the swept capsule; a ray
			// down from the bottom of the controller's bounds (BaseMoveController.RayCastGroundCheck) starts outside it
			{
				var oc = other.transform.TransformPoint(other.center);
				var side = oc + new Vector3(-2f, 0f, 0f);
				bool hs = PxQuery.Raycast(side, new Vector3(1f, 0f, 0f), out var prh, 5f, 1 << 18);
				var bb = other.bounds; var org = bb.center - new Vector3(0f, bb.extents.y, 0f);
				bool selfHit = PxQuery.Raycast(org, new Vector3(0f, -1f, 0f), out var gh, 100f, 1 << 18) && gh.collider == other;
				report(hs && prh.collider == other && Math.Abs(prh.distance - (2f - 0.8f * other.radius)) < 1e-3f && !selfHit,
					"physx scene queries see the controller proxy (0.8 r, 0.8 h)",
					$"side ray distance {(hs ? prh.distance : -1f):F4} (expected {2f - 0.8f * other.radius:F4}), ground ray hits own controller={selfHit}, bounds extents {bb.extents}");
			}

			// terrain: a heightfield with a 1 m bump; the controller rests on the heightfield surface
			var tgo = new GameObject("px_terrain"); made.Add(tgo);
			tgo.transform.position = Base + new Vector3(40f, 0, 0); tgo.layer = 11;
			var td = new TerrainData { heightmapWidth = 33, heightmapHeight = 33, heightmapScale = new Vector3(1f, 10f, 1f) };
			td.m_Heights = new float[33, 33];
			for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) td.m_Heights[z, x] = (float)(Math.Round(0.1 * Math.Exp(-((x - 16) * (x - 16) + (z - 16) * (z - 16)) / 30.0) * 32766) / 32766);
			var tc = tgo.AddComponent<TerrainCollider>(); tc.terrainData = td; PhysicsBridge.Refresh(tc);
			cc.transform.position = Base + new Vector3(40f - 16f, 3f, 16f); Settle(cc, 60);
			float expectY = td.m_Heights[16, 16] * 10f;
			float feet = cc.transform.position.y - Base.y;
			report(Math.Abs(feet - expectY) < 0.12f + cc.skinWidth, "physx controller on a terrain heightfield",
				$"feet {feet:F4}, surface under the centre {expectY:F4} (radius on a curved top)");
			bool rh = PxQuery.Raycast(Base + new Vector3(40f - 16f, 20f, 16f), Vector3.down, out var hit, 100f, 1 << 11);
			report(rh && hit.collider == tc && Math.Abs(hit.point.y - Base.y - expectY) < 1e-3f, "physx raycast on a heightfield",
				$"hit={rh} collider={hit.collider?.gameObject.name} y={hit.point.y - Base.y:F5} expected {expectY:F5}");
		}

		/// the loaded level: random vertical rays, PhysX vs Jolt (same colliders, same layers)
		static void SceneRays(Action<bool, string, string> report)
		{
			int mask = (int)ProjectSettingsData.CollideMatrix[30];   // what a player's controller collides with
			var cols = PhysicsBridge.Colliders.Where(c => PxWorld.Live(c) && !(c is CharacterController) && !c.isTrigger && !c.gameObject.name.StartsWith("px_") && (mask & (1 << c.gameObject.layer)) != 0).ToList();
			if (cols.Count == 0) { report(true, "physx vs jolt scene raycasts", "no level colliders"); return; }
			var b = cols[0].bounds;
			foreach (var c in cols) b.Encapsulate(c.bounds);
			var rng = new System.Random(7);
			int both = 0, agree = 0, onlyPx = 0, onlyJolt = 0, n = 400, terr = 0, terrAgree = 0; float worst = 0f, terrWorst = 0f; string worstAt = "";
			for (int i = 0; i < n; i++)
			{
				var o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble()), b.max.y + 5f, Mathf.Lerp(b.min.z, b.max.z, (float)rng.NextDouble()));
				bool p = PxQuery.Raycast(o, Vector3.down, out var hp, 1000f, mask);
				bool j;
				RaycastHit hj;
				j = JoltRay(o, Vector3.down, out hj, 1000f, mask);   // Jolt directly (PhysicsBridge routes to PhysX when it is active)
				if (p && j && hp.collider is TerrainCollider && hj.collider is TerrainCollider)
				{
					// the port's Jolt terrain splits each cell along the other diagonal; PhysX uses the heightfield's (tessFlag 1)
					terr++; float td = Math.Abs(hp.distance - hj.distance); if (td < 0.01f) terrAgree++; terrWorst = Math.Max(terrWorst, td);
				}
				else if (p && j)
				{
					both++;
					float dd = Math.Abs(hp.distance - hj.distance);
					if (dd < 0.01f) agree++;
					if (dd > worst) { worst = dd; worstAt = $"{o} px {hp.collider?.gameObject.name}@{hp.distance:F3} jolt {hj.collider?.gameObject.name}@{hj.distance:F3}"; }
				}
				else if (p) onlyPx++; else if (j) onlyJolt++;
			}
			bool okRays = (both == 0 || agree >= both - Math.Max(1, (int)(both * 0.03))) && onlyPx + onlyJolt <= n * 0.03;   // one-sided (PhysX) vs two-sided (the Jolt reference) may differ on a back face
			report(okRays, "physx vs jolt scene raycasts", $"{n} rays: non-terrain both {both} (agree <1 cm {agree}), only PhysX {onlyPx}, only Jolt {onlyJolt}; worst {worst:F3} at {worstAt}; terrain {terr} (agree {terrAgree}, worst {terrWorst:F3}: Jolt's cells use the other diagonal)");
		}

		/// Physics.CheckCapsule on PhysX vs Jolt: player-sized capsules placed around the ground under random points, so about
		/// half of them touch it. A disagreement only counts when it survives a 2 cm radius margin (contact at the boundary).
		static void SceneCapsules(Action<bool, string, string> report)
		{
			int mask = (int)ProjectSettingsData.CollideMatrix[30];
			var cols = PhysicsBridge.Colliders.Where(c => PxWorld.Live(c) && !(c is CharacterController) && !c.isTrigger && !c.gameObject.name.StartsWith("px_") && (mask & (1 << c.gameObject.layer)) != 0).ToList();
			if (cols.Count == 0) { report(true, "physx vs jolt CheckCapsule", "no level colliders"); return; }
			var b = cols[0].bounds;
			foreach (var c in cols) b.Encapsulate(c.bounds);
			var rng = new System.Random(11);
			const float r = 0.4f, half = 0.47f, margin = 0.02f;
			int n = 0, hits = 0, agree = 0, onlyPx = 0, onlyJolt = 0; string firstBad = "";
			for (int i = 0; i < 400; i++)
			{
				var o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, (float)rng.NextDouble()), b.max.y + 5f, Mathf.Lerp(b.min.z, b.max.z, (float)rng.NextDouble()));
				if (!JoltRay(o, Vector3.down, out var g, 1000f, mask)) continue;
				var c0 = g.point + Vector3.up * (half + r + Mathf.Lerp(-0.3f, 0.3f, (float)rng.NextDouble()));
				Vector3 p1 = c0 - Vector3.up * half, p2 = c0 + Vector3.up * half;
				n++;
				bool p = PxQuery.CheckCapsule(p1, p2, r, mask);
				bool j = PhysicsBridge.CapsuleCastJolt(p1, p2, r, Vector3.up, out _, 0f, mask, overlapOnly: true);
				if (p) hits++;
				if (p == j) { agree++; continue; }
				if (p && !PhysicsBridge.CapsuleCastJolt(p1, p2, r + margin, Vector3.up, out _, 0f, mask, overlapOnly: true)) onlyPx++;
				else if (j && !PxQuery.CheckCapsule(p1, p2, r + margin, mask)) onlyJolt++;
				else { agree++; continue; }
				if (firstBad == "") firstBad = $" first at {c0} (px {p}, jolt {j})";
			}
			bool ok = n > 0 && onlyPx + onlyJolt <= Math.Max(1, (int)(n * 0.03));   // Jolt's terrain cells use the other diagonal
			report(ok, "physx vs jolt CheckCapsule", $"{n} capsules ({hits} touching on PhysX): agree {agree}, only PhysX {onlyPx}, only Jolt {onlyJolt}{firstBad}");
		}

		/// two-sided: the port's Jolt meshes keep the glb winding, which is reversed against Unity's (PhysX uses Unity's; verified
		/// against the live server on old_sawmill), so a one-sided Jolt ray passes through mesh tops PhysX (and the server) stand on
		static bool JoltRay(Vector3 o, Vector3 d, out RaycastHit h, float dist, int mask) => PhysicsBridge.RaycastJolt(o, d, out h, dist, mask, true);
	}
}
