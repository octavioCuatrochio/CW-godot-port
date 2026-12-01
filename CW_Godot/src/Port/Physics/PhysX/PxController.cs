using System;
using System.Collections.Generic;

namespace CW.Port.Px
{
	/// Unity 4 CharacterController on PhysX 2.8 NxCharacter, ported from CWClient.exe (HISTORY.md (PHYSX) section 3):
	/// CharacterController::Move FUN_004c9860 -> Controller::move FUN_00851d80 -> SweepTest::moveCharacter FUN_00851330 ->
	/// SweepTest::doSweepTest FUN_00850c90 -> sweep dispatch FUN_0084fed0. Works in Unity space with a double position that
	/// persists between moves (re-synced only when something else moved the Transform), like the original.
	internal sealed class PxController
	{
		const int Up = 1;                   // desc.upDirection = NX_Y
		const int MaxIter = 10;             // SweepTest ctor FUN_008501c0
		const float VolumeGrowth = 1.5f;    // SweepTest ctor
		// touched geometry kinds, in gSweepMap column order
		const int GUserCapsule = 1, GMesh = 2, GBox = 3, GSphere = 4, GCapsule = 5;

		struct Geom { public int kind; public D3 off; public Collider col; public int triStart, triCount; public V3 a, b; public float r; public PxShape shape; }
		struct Contact { public D3 worldPos; public V3 normal; public float distance; public int kind; public Collider col; }

		static readonly Dictionary<CharacterController, PxController> s_All = new();
		readonly CharacterController m_Cc;
		D3 m_Pos; bool m_Valid; Vector3 m_Written; bool m_HasWritten;

		// per-move parameters (Controller::move copies them into the SweepTest)
		float m_Radius, m_Height, m_SlopeLimit, m_StepOffset, m_ContactOffset; bool m_HandleSlope; uint m_Groups;
		// SweepTest state
		bool m_HitNonWalkable, m_Constrained, m_ShapeHit, m_Callbacks, m_NormalizeSlide;
		V3 m_ContactNormal; float m_ContactHeight; int m_Pass;
		readonly int[] m_CachedTri = new int[3];
		// touched geometry cache (updateTouchedGeoms FUN_008508b0)
		bool m_CacheValid, m_RefreshDynamic; D3 m_CacheMin, m_CacheMax, m_Offset;
		readonly List<Geom> m_Geoms = new(); readonly List<Tri> m_Tris = new();
		readonly List<PxShape> m_ShapeBuf = new();
		readonly List<(D3 p0, D3 p1, float r, Collider col)> m_Users = new();
		readonly List<ControllerColliderHit> m_Hits = new();

		PxController(CharacterController cc) { m_Cc = cc; }

		internal static void Forget(CharacterController cc) => s_All.Remove(cc);

		// ------------------------------------------------------------ the kinematic proxy actor ('CCTS', 0.8 r / 0.8 h)
		// Controller::move FUN_00851d80 ends with kineActor->moveGlobalPosition((float)pos) (vtable slot 0x38 =
		// NpActor::moveGlobalPosition FUN_00a490e0): a kinematic target, applied when the scene simulates. Scene queries
		// (raycasts, overlaps) see the proxy where the last physics step left it.
		V3 m_ProxyPose; bool m_ProxyValid; V3 m_ProxyTarget; bool m_ProxyPending;
		static readonly List<PxController> s_PendingProxy = new();
		/// where scene queries see this controller (Unity space), or false when it has not moved through PhysX yet
		internal static bool ProxyCenter(CharacterController cc, out V3 c)
		{
			if (s_All.TryGetValue(cc, out var pc) && pc.m_ProxyValid && pc.m_HasWritten && cc.transform.position == pc.m_Written) { c = pc.m_ProxyPose; return true; }
			c = default; return false;
		}
		/// the physics step (UnityRuntime, after FixedUpdate): kinematic targets take effect
		internal static void Simulate()
		{
			if (s_PendingProxy.Count == 0) return;
			foreach (var pc in s_PendingProxy)
			{
				if (!pc.m_ProxyPending) continue;
				pc.m_ProxyPose = pc.m_ProxyTarget; pc.m_ProxyPending = false;
				PxWorld.Invalidate(pc.m_Cc);
			}
			s_PendingProxy.Clear();
		}
		static int s_Dumps;
		/// --cw-debug: every PhysX controller's touched geometry (at most 6 dumps per run)
		internal static void DumpGeometry(string why)
		{
			if (!CW.CWBoot.DebugMode || s_Dumps >= 6) return;
			s_Dumps++;
			foreach (var kv in s_All)
			{
				var pc = kv.Value; if (kv.Key == null || kv.Key.m_Destroyed) continue;
				CW.Port.Log.Info($"[px-geoms] {why}: {kv.Key.gameObject.name} pos={pc.m_Pos} contactN={pc.m_ContactNormal} geoms={pc.m_Geoms.Count}");
				foreach (var g in pc.m_Geoms)
				{
					var go = g.col?.gameObject; string path = go?.name ?? "?"; for (var t = go?.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
					string extra = g.shape?.kind == PxShape.Box ? " corners=" + string.Join(" ", g.shape.corners) : g.shape != null ? $" bounds={g.shape.min}..{g.shape.max}" : "";
					CW.Port.Log.Info($"[px-geoms]   kind={g.kind} {path} {g.col?.GetType().Name} layer={go?.layer} rb={(g.col?.attachedRigidbody != null ? "yes" : "no")} tris={g.triCount}{extra}");
				}
				// colliders near the controller that PhysX is NOT using (inactive / disabled / trigger / layer filtered)
				V3 p = pc.m_Pos.ToV3(); V3 r = new(2.5f, 2.5f, 2.5f);
				foreach (var c in PhysicsBridge.Colliders)
				{
					if (c == null || c.m_Destroyed || c is CharacterController || c.gameObject == null) continue;
					bool live = PxWorld.Live(c), inMask = (pc.m_Groups >> (c.gameObject.layer & 31) & 1) != 0;
					if (live && inMask && !c.isTrigger) continue;
					var sh = PxWorld.Get(c); if (sh == null || !PxWorld.Overlaps(sh, p - r, p + r)) continue;
					var go = c.gameObject; string path = go.name; for (var t = go.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
					CW.Port.Log.Info($"[px-geoms]   UNUSED {path} {c.GetType().Name} layer={go.layer} active={go.activeInHierarchy} enabled={c.enabled} trigger={c.isTrigger} inMask={inMask} bounds={sh.min}..{sh.max}");
				}
			}
		}
		internal static string Debug(CharacterController cc)
			=> s_All.TryGetValue(cc, out var pc) ? $"pos={pc.m_Pos} groups=0x{pc.m_Groups:x} cache={pc.m_CacheMin}..{pc.m_CacheMax} geoms={pc.m_Geoms.Count} tris={pc.m_Tris.Count} users={pc.m_Users.Count}" : "none";

		/// the controller's current position (Unity space), for other controllers' obstacle lists
		static bool TryPosition(CharacterController cc, out D3 p)
		{
			if (s_All.TryGetValue(cc, out var pc) && pc.m_Valid && pc.m_HasWritten && cc.transform.position == pc.m_Written) { p = pc.m_Pos; return true; }
			p = D3.From(PxWorld.U(cc.transform.TransformPoint(cc.center)));
			return true;
		}

		// ------------------------------------------------------------ CharacterController::Move FUN_004c9860
		internal static CollisionFlags Move(CharacterController cc, Vector3 motion)
		{
			if (!s_All.TryGetValue(cc, out var pc)) s_All[cc] = pc = new PxController(cc);
			return pc.MoveImpl(motion);
		}

		CollisionFlags MoveImpl(Vector3 motion)
		{
			var cc = m_Cc; var t = cc.transform;
			PxWorld.ControllerSize(cc, out m_Radius, out m_Height);
			// CharacterController::Create FUN_004c9b60: slopeLimit = max(0, cos(slope/360 * 2 * pi)) in float steps, CRT cos
			float slope = (float)Math.Cos((float)((float)(cc.slopeLimit / 360.0) * 2f) * 3.1415927f);
			m_SlopeLimit = Math.Max(0f, slope);
			m_HandleSlope = m_SlopeLimit != 0f;
			m_StepOffset = cc.stepOffset; m_ContactOffset = cc.skinWidth;
			m_Groups = ProjectSettingsData.CollideMatrix[Math.Clamp(cc.gameObject.layer, 0, 31)];
			// the PhysX controller keeps its own (double) position; only a Transform moved by someone else re-syncs it
			if (!m_Valid || !m_HasWritten || t.position != m_Written)
			{
				m_Pos = D3.From(PxWorld.U(t.TransformPoint(cc.center)));
				m_Valid = true; m_CacheValid = false;
				m_ProxyValid = false; m_ProxyPending = false;   // teleported: the proxy is placed at once (setGlobalPosition)
			}
			V3 old = m_Pos.ToV3();
			m_Hits.Clear();
			var flags = ControllerMove(PxWorld.U(motion), cc.minMoveDistance);
			// SetPositionWithLocalOffset(newPos, m_Center)
			Vector3 newPort = PxWorld.Port(m_Pos);
			Vector3 centerOffset = t.TransformPoint(cc.center) - t.position;
			t.position = newPort - centerOffset;
			m_Written = t.position; m_HasWritten = true;
			V3 np = m_Pos.ToV3();
			if (!m_ProxyValid) { m_ProxyPose = old; m_ProxyValid = true; }   // created (or re-synced) at the old position at once
			if (np.x != m_ProxyPose.x || np.y != m_ProxyPose.y || np.z != m_ProxyPose.z)
			{ m_ProxyTarget = np; if (!m_ProxyPending) { m_ProxyPending = true; s_PendingProxy.Add(this); } }
			cc.collisionFlags = flags;
			float dt = CW.Port.GameTime.deltaTime;
			cc.velocity = dt > 0f ? (newPort - PxWorld.Port(old)) / dt : Vector3.zero;
			if (CW.CWBoot.DebugMode && s_Log < 80 && (++s_LogCalls % 25) == 0)
			{ s_Log++; CW.Port.Log.Info($"[px] {cc.gameObject.name} r={m_Radius} motion={PxWorld.U(motion)} pos={m_Pos} flags={flags} geoms={m_Geoms.Count} tris={m_Tris.Count} hits={m_Hits.Count}"); }
			foreach (var h in m_Hits) UnityRuntime.SendMessage(cc.gameObject, "OnControllerColliderHit", h, false);
			return flags;
		}
		static int s_Log, s_LogCalls;
		/// per-iteration sweep trace (self-test / CW_PX_TRACE=1)
		internal static bool Trace = Environment.GetEnvironmentVariable("CW_PX_TRACE") == "1";
		static void T(string s) { if (Trace) CW.Port.Log.Info("[px-trace] " + s); }

		// ------------------------------------------------------------ Controller::move FUN_00851d80
		CollisionFlags ControllerMove(V3 disp, float minDist)
		{
			m_RefreshDynamic = true;   // +0xc6
			// other controllers as user capsules (interaction USE_FILTER: kept when their layer is in our active groups)
			m_Users.Clear();
			foreach (var c in PhysicsBridge.Colliders)
			{
				if (c is not CharacterController other || other == m_Cc || !PxWorld.Live(other)) continue;
				if ((m_Groups & (1u << (other.gameObject.layer & 31))) == 0) continue;
				TryPosition(other, out var p);
				PxWorld.ControllerSize(other, out float r, out float h);
				D3 p0 = p, p1 = p; p0.y += h * 0.5f; p1.y -= h * 0.5f;
				m_Users.Add((p0, p1, r, other));
				T($"  user {other.gameObject.name} p0={p0} p1={p1} r={r}");
			}
			m_Constrained = false;
			D3 save = m_Pos;
			T($"move disp={disp} pos={m_Pos}");
			bool done = MoveCharacter(disp, minDist, out var flags);
			if (m_HitNonWalkable)
			{
				T("  non-walkable -> constrained re-run");
				m_Pos = save;
				m_Constrained = true;
				done = MoveCharacter(disp, minDist, out flags);
				m_Constrained = false;
			}
			return flags;
		}

		// ------------------------------------------------------------ SweepTest::moveCharacter FUN_00851330
		bool MoveCharacter(V3 direction, float minDist, out CollisionFlags flagsOut)
		{
			flagsOut = CollisionFlags.None;
			m_HitNonWalkable = false;
			CollisionFlags flags = 0;
			double originalHeight = m_Pos[Up];
			float step = m_StepOffset;
			if (direction[Up] > 0f || m_Constrained) step = 0f;
			V3 upV = V3.Zero, downV = V3.Zero;
			if (0f > direction[Up]) downV[Up] = direction[Up]; else upV[Up] = direction[Up];
			V3 side = direction; side[Up] = 0f;
			bool sideNonZero = side.x != 0f || side.y != 0f || side.z != 0f;
			V3 probe = V3.Zero;
			bool canStep = false;
			if (sideNonZero && step > 0f)
			{
				upV[Up] = upV[Up] + step;
				// capsule volume: probe = normalize(side) * radius
				float l = MathF.Sqrt(side.x * side.x + side.z * side.z + side.y * side.y);
				V3 ns = l == 0f ? side : side * (1f / l);
				probe = ns * m_Radius;
			}
			// initial volume query: temporal box over max(up, side, down)
			V3 ext = new(Math.Max(Math.Max(upV.x, side.x), downV.x), Math.Max(Math.Max(upV.y, side.y), downV.y), Math.Max(Math.Max(upV.z, side.z), downV.z));
			TemporalBox(m_Pos, ext, out var qmn, out var qmx); UpdateTouchedGeoms(qmn, qmx);

			// ---- UP
			m_Pass = 0;
			m_Callbacks = !m_Constrained;
			if (!m_Constrained)
			{
				if (DoSweep(upV, 1, out int nb, minDist, false) && nb != 0)
				{
					flags = CollisionFlags.Above;
					double delta = m_Pos[Up] - originalHeight;
					if ((double)step > delta) step = (float)delta;
				}
			}
			// ---- SIDE
			m_Callbacks = !m_Constrained;
			m_Pass = 1;
			D3 p0 = m_Pos;
			m_ShapeHit = false;
			if (DoSweep(side, MaxIter, out int nbSide, minDist, false) && nbSide != 0)
			{
				flags |= CollisionFlags.Sides;
				if (m_HandleSlope && m_ShapeHit && !(0f < direction[Up]))
				{
					V3 n = m_ContactNormal;
					if (!(n[Up] < -1e-6f) && m_SlopeLimit > n[Up] && (n.z + n.x) * 0f + n.y != 0f)
					{
						m_Pos[Up] = p0[Up];
						m_HitNonWalkable = true;
					}
				}
			}
			bool probeNonZero = probe.x != 0f || probe.y != 0f || probe.z != 0f;
			if (probeNonZero && !m_HitNonWalkable)
			{
				bool cb = m_Callbacks; m_Callbacks = false;
				D3 p1 = m_Pos;
				if (DoSweep(probe, 1, out int nbP, minDist, false) && nbP == 0)
				{
					V3 dv = V3.Zero; dv[Up] = 0f - step;
					if (DoSweep(dv, 1, out int nbD, minDist, false))
					{
						if (nbD == 0) canStep = true;
						else if (!(m_ContactNormal[Up] < m_SlopeLimit)) canStep = true;
					}
				}
				m_Pos = p1;
				m_Callbacks = cb;
			}
			// ---- DOWN
			m_Pass = 2;
			D3 p2 = m_Pos;
			if (sideNonZero) downV[Up] = downV[Up] - step;
			m_ShapeHit = false;
			if (DoSweep(downV, 1, out int nbDown, minDist, true) && nbDown != 0)
			{
				flags |= CollisionFlags.Below;
				if (m_HandleSlope && m_ShapeHit && !(0f < direction[Up]) && !canStep)
				{
					V3 n = m_ContactNormal;
					if (!(n[Up] < -1e-6f) && m_SlopeLimit > n[Up] && (n.z + n.x) * 0f + n.y != 0f)
					{
						m_HitNonWalkable = true;
						if (!m_Constrained) return false;   // flags not written; Controller::move re-runs constrained
						m_Pos[Up] = p2[Up];
					}
				}
			}
			if (m_HandleSlope && m_ShapeHit && !(0f < direction[Up]))
			{
				V3 n = m_ContactNormal;
				if (!(n[Up] < 0f) && m_SlopeLimit > n[Up] && !canStep)
				{
					m_HitNonWalkable = true;
					if (!m_Constrained) return false;
					m_NormalizeSlide = true;
					double gained = m_Pos[Up] > originalHeight ? m_Pos[Up] - originalHeight : 0.0;
					double X = (double)Math.Abs(direction[Up]) + gained;
					double md = (double)minDist <= X ? minDist : X * (1.0 / MaxIter);
					V3 v = V3.Zero; v[Up] = -(float)X;
					DoSweep(v, MaxIter, out _, (float)md, false);
					m_NormalizeSlide = false;
				}
			}
			T($"  done flags={flags} canStep={canStep} pos={m_Pos} nonWalkable={m_HitNonWalkable} constrained={m_Constrained}");
			flagsOut = flags;
			return true;
		}

		// ------------------------------------------------------------ SweepTest::doSweepTest FUN_00850c90
		bool DoSweep(V3 direction, int maxIter, out int nbCollisions, float minDist, bool extraIterations)
		{
			nbCollisions = 0;
			if (direction.x == 0f && direction.y == 0f && direction.z == 0f) return false;
			m_ShapeHit = false;
			D3 cur = m_Pos;
			D3 target = cur + direction;
			bool moved = false;
			int nb = 0;
			int remaining = maxIter;
			while (remaining != 0)
			{
				int before = remaining;
				remaining--;
				V3 dir = target - cur;
				TemporalBox(cur, dir, out var qmn, out var qmx); UpdateTouchedGeoms(qmn, qmx);
				float len = MathF.Sqrt(dir.y * dir.y + dir.z * dir.z + dir.x * dir.x);
				if (len < minDist) break;
				float inv = 1f / len;
				dir = new V3(dir.x * inv, dir.y * inv, dir.z * inv);
				if (direction.y * dir.y + direction.z * dir.z + dir.x * direction.x <= 0f) break;
				float dist = m_ContactOffset + len;
				moved = true;
				if (!Collide(cur, dir, dist, out var C)) { T($"  pass{m_Pass} iter dir={dir} len={len} free -> {target}"); cur = target; break; }
				T($"  pass{m_Pass} iter dir={dir} len={len} hit kind={C.kind} {C.col?.gameObject.name} d={C.distance} n={C.normal} cur={cur}");
				if (C.kind != GUserCapsule)
				{
					m_ShapeHit = true;
					m_ContactNormal = C.normal;
					if (m_Callbacks) ReportHit(C, direction, dir, len);
				}
				// +8 iterations after the first hit of the DOWN pass, only against user obstacles (other controllers): 00850f69..f76
				if (extraIterations && nb == 0 && C.kind == GUserCapsule) remaining = before + 8;
				nb++;
				m_ContactHeight = (float)C.worldPos[Up];
				if (C.distance > m_ContactOffset)
				{
					float f = C.distance - m_ContactOffset;
					cur = new D3(cur.x + (double)(dir.x * f), cur.y + (double)(dir.y * f), cur.z + (double)(dir.z * f));
				}
				V3 n = C.normal;
				if (m_Constrained)
				{
					n[Up] = 0f;
					float l = MathF.Sqrt(n.z * n.z + n.y * n.y + n.x * n.x);
					if (l != 0f) { float il = 1f / l; n = new V3(il * n.x, n.y * il, n.z * il); }
				}
				float dn = n.y * dir.y + n.z * dir.z + n.x * dir.x;
				V3 refl = new(dir.x - n.x * 2f * dn, dir.y - n.y * 2f * dn, dir.z - n.z * 2f * dn);
				float rl = MathF.Sqrt(refl.z * refl.z + refl.y * refl.y + refl.x * refl.x);
				if (rl != 0f) { float il = 1f / rl; refl = new V3(refl.x * il, refl.y * il, refl.z * il); }
				float rn = refl.z * n.z + refl.y * n.y + refl.x * n.x;
				V3 tan = new(refl.x - rn * n.x, refl.y - n.y * rn, refl.z - n.z * rn);
				if (m_NormalizeSlide)
				{
					float tl = MathF.Sqrt(tan.x * tan.x + tan.y * tan.y + tan.z * tan.z);
					if (tl != 0f) { float il = 1f / tl; tan = new V3(tan.x * il, tan.y * il, il * tan.z); }
				}
				double dx = target.x - cur.x, dy = target.y - cur.y, dz = target.z - cur.z;
				float rem = (float)Math.Sqrt(dz * dz + dy * dy + dx * dx);
				target = new D3((double)(tan.x * rem) + cur.x, (double)(tan.y * rem) + cur.y, (double)(tan.z * rem) + cur.z);
			}
			nbCollisions = nb;
			m_Pos = cur;
			return moved;
		}

		void ReportHit(in Contact C, V3 direction, V3 dir, float len)
		{
			m_Hits.Add(new ControllerColliderHit
			{
				controller = m_Cc, collider = C.col,
				point = PxWorld.Port(C.worldPos), normal = PxWorld.Port(C.normal),
				moveDirection = PxWorld.Port(dir), moveLength = len,
			});
		}

		/// SweptCapsule::computeTemporalBox: the capsule's bounds at center and at center + dir, fattened by the contact offset
		void TemporalBox(D3 center, V3 dir, out D3 mn, out D3 mx)
		{
			double ex = m_Radius + m_ContactOffset, ey = m_Height * 0.5 + m_Radius + m_ContactOffset;
			mn = new D3(Math.Min(center.x, center.x + dir.x) - ex, Math.Min(center.y, center.y + dir.y) - ey, Math.Min(center.z, center.z + dir.z) - ex);
			mx = new D3(Math.Max(center.x, center.x + dir.x) + ex, Math.Max(center.y, center.y + dir.y) + ey, Math.Max(center.z, center.z + dir.z) + ex);
		}

		// ------------------------------------------------------------ updateTouchedGeoms FUN_008508b0 / findTouchedGeometry FUN_008549b0
		void UpdateTouchedGeoms(D3 qmn, D3 qmx)
		{
			bool outside = !m_CacheValid || qmn.x < m_CacheMin.x || qmn.y < m_CacheMin.y || qmn.z < m_CacheMin.z
				|| m_CacheMax.x < qmx.x || m_CacheMax.y < qmx.y || m_CacheMax.z < qmx.z;
			if (outside)
			{
				D3 c = new((qmx.x + qmn.x) * 0.5, (qmx.y + qmn.y) * 0.5, (qmx.z + qmn.z) * 0.5);
				float ex = (float)(qmx.x - qmn.x) * 0.5f * VolumeGrowth, ey = (float)(qmx.y - qmn.y) * 0.5f * VolumeGrowth, ez = (float)(qmx.z - qmn.z) * 0.5f * VolumeGrowth;
				m_CacheMin = new D3(c.x - ex, c.y - ey, c.z - ez); m_CacheMax = new D3(c.x + ex, c.y + ey, c.z + ez);
				m_CacheValid = true;
				Regather();
			}
			else if (m_RefreshDynamic) Regather();
			m_RefreshDynamic = false;
		}

		void Regather()
		{
			m_Geoms.Clear(); m_Tris.Clear();
			m_Offset = new D3((m_CacheMax.x + m_CacheMin.x) * 0.5, (m_CacheMax.y + m_CacheMin.y) * 0.5, (m_CacheMax.z + m_CacheMin.z) * 0.5);
			V3 mn = m_CacheMin.ToV3(), mx = m_CacheMax.ToV3();
			m_ShapeBuf.Clear();
			PxWorld.ShapesIn(mn, mx, m_Groups, false, false, m_Cc, m_ShapeBuf);
			V3 off = m_Offset.ToV3();
			foreach (var s in m_ShapeBuf)
			{
				var g = new Geom { off = m_Offset, col = s.col, shape = s };
				switch (s.kind)
				{
					case PxShape.Mesh: case PxShape.Terrain:
					{
						g.kind = GMesh; g.triStart = m_Tris.Count;
						var o = m_Offset;
						PxWorld.TrianglesIn(s, mn, mx, tr => m_Tris.Add(new Tri(Rel(tr.p0, o), Rel(tr.p1, o), Rel(tr.p2, o))));
						g.triCount = m_Tris.Count - g.triStart;
						if (g.triCount == 0) continue;
						break;
					}
					case PxShape.Box:
					{
						g.kind = GBox; g.triStart = m_Tris.Count;
						foreach (var tr in s.boxTris) m_Tris.Add(new Tri(Rel(tr.p0, m_Offset), Rel(tr.p1, m_Offset), Rel(tr.p2, m_Offset)));
						g.triCount = 12;
						break;
					}
					case PxShape.Sphere: g.kind = GSphere; g.a = Rel(s.a, m_Offset); g.r = s.r; break;
					case PxShape.Capsule: g.kind = GCapsule; g.a = Rel(s.a, m_Offset); g.b = Rel(s.b, m_Offset); g.r = s.r; break;
					default: continue;
				}
				m_Geoms.Add(g);
			}
			foreach (var u in m_Users)
			{
				double lx = Math.Min(u.p0.x, u.p1.x) - u.r, hx = Math.Max(u.p0.x, u.p1.x) + u.r;
				double ly = Math.Min(u.p0.y, u.p1.y) - u.r, hy = Math.Max(u.p0.y, u.p1.y) + u.r;
				double lz = Math.Min(u.p0.z, u.p1.z) - u.r, hz = Math.Max(u.p0.z, u.p1.z) + u.r;
				if (hx < m_CacheMin.x || lx > m_CacheMax.x || hy < m_CacheMin.y || ly > m_CacheMax.y || hz < m_CacheMin.z || lz > m_CacheMax.z) continue;
				m_Geoms.Add(new Geom { kind = GUserCapsule, off = m_Offset, col = u.col, a = u.p0 - m_Offset, b = u.p1 - m_Offset, r = u.r });
			}
		}
		static V3 Rel(V3 p, D3 o) => new((float)(p.x - o.x), (float)(p.y - o.y), (float)(p.z - o.z));

		// ------------------------------------------------------------ sweep dispatch FUN_0084fed0 (capsule row of gSweepMap)
		bool Collide(D3 center, V3 dir, float dist, out Contact best)
		{
			best = default; best.distance = dist;
			bool found = false;
			V3 e = V3.Zero; e[Up] = m_Height * 0.5f;
			foreach (var g in m_Geoms)
			{
				V3 c = center - g.off;
				float d; V3 ip, n;
				switch (g.kind)
				{
					case GMesh:
					{
						int cached = m_CachedTri[m_Pass]; if (cached >= g.triCount) cached = 0;
						if (!PxSweeps.SweepCapsuleTriangles(Up, m_Tris, g.triStart, g.triCount, c, m_Radius, m_Height, dir, best.distance, cached, out ip, out n, out d, out int idx)) continue;
						if (!(d < best.distance)) continue;
						m_CachedTri[m_Pass] = idx;
						break;
					}
					case GBox:
					{
						if (!PxSweeps.SweepSegmentExtruded(m_Tris, g.triStart, g.triCount, c, e, m_Radius, dir, best.distance, out ip, out n, out d, out _)) continue;
						if (!(d < best.distance)) continue;
						if (d == 0f) { ip = V3.Zero; n = V3.Zero; }
						break;
					}
					case GSphere:
					{
						if (!PxSweeps.SweepSphereCapsule(g.a, g.r, c + e, c - e, m_Radius, -dir, best.distance, out d, out ip, out n)) continue;
						if (!(d < best.distance)) continue;
						if (d == 0f) { ip = V3.Zero; n = V3.Zero; }
						break;
					}
					case GCapsule: case GUserCapsule:
					{
						if (!PxSweeps.SweepCapsuleCapsule(c + e, c - e, m_Radius, g.a, g.b, g.r, dir, best.distance, out d, out ip, out n)) continue;
						if (!(d < best.distance)) continue;
						if (d == 0f) { ip = V3.Zero; n = V3.Zero; }
						break;
					}
					default: continue;
				}
				best.distance = d; best.normal = n; best.kind = g.kind; best.col = g.col;
				best.worldPos = (n.x == 0f && n.y == 0f && n.z == 0f && d == 0f && g.kind != GMesh) ? default : g.off + ip;
				found = true;
			}
			return found;
		}
	}
}
