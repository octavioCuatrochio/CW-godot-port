using System;
using System.Collections.Generic;
using CW.Port;
using G = Godot;

namespace CW.Bots
{
	/// The level's walkable surface, for bot pathfinding: a Recast navmesh baked at run time from the level's own
	/// collision (the StaticBody3D colliders PhysicsBridge builds from the map's Unity colliders), restricted to the
	/// layers a player capsule collides with. Parsing runs on the main thread, the bake on a worker thread; until it is
	/// ready (or if a level gives no mesh) bots steer directly with obstacle probes.
	///
	/// Game-logic positions are Godot-space vectors (PhysicsBridge passes them to Godot unchanged), so no conversion.
	internal static class BotNav
	{
		static G.NavigationMesh s_Mesh;
		static G.Rid s_Map, s_Region;
		static bool s_Baking, s_Ready;
		static G.Node s_ForRoot;
		static string s_ForLevel;
		static float s_RequestedAt = -1f;
		static G.Aabb s_Bounds;
		static readonly List<Vector3> s_Spots = new();   // spread-out walkable points (roam targets)

		public static bool Ready => s_Ready && G.NavigationServer3D.MapGetIterationId(s_Map) > 0;
		public static IReadOnlyList<Vector3> Spots => s_Spots;

		/// called by BotManager every second while there are bots: (re)bakes when the level changed
		internal static void Ensure(string level)
		{
			var root = CW.Port.UnityRuntime.WorldRoot;
			if (root == null || s_Baking) return;
			if (s_ForLevel == level && s_ForRoot == root && s_Ready) return;
			// let the level's colliders settle first (the level loads over several frames)
			if (s_RequestedAt < 0f || s_ForLevel != level || s_ForRoot != root) { s_RequestedAt = GameTime.realtimeSinceStartup; s_ForLevel = level; s_ForRoot = root; s_Ready = false; return; }
			if (GameTime.realtimeSinceStartup - s_RequestedAt < 2f) return;
			Bake(root);
		}

		static void Bake(G.Node root)
		{
			s_Baking = true; s_Ready = false; s_Spots.Clear();
			var t0 = G.Time.GetTicksMsec();
			var mesh = new G.NavigationMesh
			{
				GeometryParsedGeometryType = G.NavigationMesh.ParsedGeometryType.StaticColliders,
				GeometrySourceGeometryMode = G.NavigationMesh.SourceGeometryMode.RootNodeChildren,
				GeometryCollisionMask = (uint)PhysicsUtility.physics_layers,
				AgentHeight = CVars.px_capsuleheight,
				AgentRadius = CVars.px_capsuleradius + 0.1f,
				AgentMaxClimb = 0.45f,
				AgentMaxSlope = 46f,
				CellHeight = 0.1f,
				RegionMinSize = 4f,
				EdgeMaxError = 1.3f,
				DetailSampleDistance = 4f,
			};
			var src = new G.NavigationMeshSourceGeometryData3D();
			try { G.NavigationServer3D.ParseSourceGeometryData(mesh, src, root); }
			catch (Exception e) { Log.Warning("[bots] navmesh parse failed: " + e.Message); s_Baking = false; return; }
			if (!src.HasData()) { Log.Warning("[bots] navmesh: the level has no static collision to bake"); s_Baking = false; s_RequestedAt = GameTime.realtimeSinceStartup + 10f; return; }
			CW.Dev.Oracle.NavSource(s_ForLevel, src.GetVertices());
			s_Bounds = src.GetBounds();
			// Recast bakes one tile: keep the grid <= ~2500 cells a side on big outdoor maps
			float span = Math.Max(s_Bounds.Size.X, s_Bounds.Size.Z);
			float cell = Math.Clamp(span / 2500f, 0.2f, 0.5f);
			mesh.CellSize = cell;
			mesh.CellHeight = 0.1f;
			// ignore geometry far below/above the playable range (skyboxes, kill floors)
			Log.Info($"[bots] navmesh: parsed {src.GetVertices().Length / 3} verts in {G.Time.GetTicksMsec() - t0} ms, bounds {s_Bounds.Position}..{s_Bounds.End}, cell {cell:F2}");
			var started = G.Time.GetTicksMsec();
			Action baked = () =>
			{
				// the callback runs on the main thread (deferred)
				s_Mesh = mesh;
				if (!s_Map.IsValid)
				{
					s_Map = G.NavigationServer3D.MapCreate();
					s_Region = G.NavigationServer3D.RegionCreate();
					G.NavigationServer3D.RegionSetMap(s_Region, s_Map);
					// the oracle (virtual clock): the region's and the map's iterations are built in the map sync itself, not
					// on worker threads, so which iteration a path query sees doesn't depend on wall time (MatchServerRs builds
					// them in the sync too)
					if (CW.Dev.Oracle.Clock)
					{
						G.NavigationServer3D.MapSetUseAsyncIterations(s_Map, false);
						G.NavigationServer3D.RegionSetUseAsyncIterations(s_Region, false);
					}
				}
				G.NavigationServer3D.MapSetCellSize(s_Map, mesh.CellSize);
				G.NavigationServer3D.MapSetCellHeight(s_Map, mesh.CellHeight);
				G.NavigationServer3D.MapSetUseEdgeConnections(s_Map, false);
				G.NavigationServer3D.RegionSetNavigationMesh(s_Region, mesh);
				G.NavigationServer3D.MapSetActive(s_Map, true);
				s_Grid = BotNavGrid.Build(mesh); s_CheckLeft = 100; s_CheckMax = 0f; s_CheckGodotNone = 0;
				s_Baking = false; s_Ready = mesh.GetPolygonCount() > 0;
				Log.Info($"[bots] navmesh baked: {mesh.GetPolygonCount()} polygons, {mesh.GetVertices().Length} vertices in {G.Time.GetTicksMsec() - started} ms");
				CW.Dev.Oracle.NavMesh(s_ForLevel, mesh);
				if (s_Ready) { BuildSpots(); BuildJumpLinks(); }
			};
			// --cw-oracle-clock: bake on this thread and run the callback now, so the frame the mesh appears on is fixed
			if (CW.Dev.Oracle.Clock) { G.NavigationServer3D.BakeFromSourceGeometryData(mesh, src); baked(); }
			else G.NavigationServer3D.BakeFromSourceGeometryDataAsync(mesh, src, G.Callable.From(baked));
		}

		/// a spread of walkable points over the whole mesh (polygon centres, thinned to ~8 m apart): roam targets
		static void BuildSpots()
		{
			s_Spots.Clear();
			var verts = s_Mesh.GetVertices();
			var grid = new HashSet<(int, int, int)>();
			int n = s_Mesh.GetPolygonCount();
			for (int i = 0; i < n; i++)
			{
				var poly = s_Mesh.GetPolygon(i);
				if (poly.Length < 3) continue;
				G.Vector3 c = G.Vector3.Zero; foreach (int k in poly) c += verts[k]; c /= poly.Length;
				// polygon area: skip slivers (ledges, tops of props)
				float area = 0f; for (int k = 1; k + 1 < poly.Length; k++) area += (verts[poly[k]] - verts[poly[0]]).Cross(verts[poly[k + 1]] - verts[poly[0]]).Length() * 0.5f;
				if (area < 2f) continue;
				var key = ((int)Math.Floor(c.X / 8f), (int)Math.Floor(c.Y / 4f), (int)Math.Floor(c.Z / 8f));
				if (grid.Add(key)) s_Spots.Add(new Vector3(c.X, c.Y, c.Z));
			}
			Log.Info($"[bots] navmesh: {s_Spots.Count} roam spots");
		}

		// ------------------------------------------------------------------ jump links
		// Recast can't model jumping, so a curb, a low wall or a fence a player hops over (step 0.35 m + jump 0.8 m)
		// splits the mesh into islands. Join the islands with navigation links where an edge of one is within a hop of an
		// edge of another and nothing blocks the body in between; bots jump when a path climbs.
		static readonly List<G.Rid> s_Links = new();
		static readonly HashSet<int> s_LinkOff = new();
		const float HopUp = 1.05f, HopDown = 3.2f, HopReach = 1.4f;

		static void BuildJumpLinks()
		{
			foreach (var l in s_Links) G.NavigationServer3D.FreeRid(l);
			s_Links.Clear(); s_LinkEnds.Clear(); s_LinkOff.Clear();
			var t0 = G.Time.GetTicksMsec();
			var verts = s_Mesh.GetVertices();
			int n = s_Mesh.GetPolygonCount();
			// islands: union polygons that share an edge
			var parent = new int[n];
			for (int i = 0; i < n; i++) parent[i] = i;
			int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
			var edgeOwner = new Dictionary<(int, int), int>();
			var edgeCount = new Dictionary<(int, int), int>();
			for (int i = 0; i < n; i++)
			{
				var poly = s_Mesh.GetPolygon(i);
				for (int k = 0; k < poly.Length; k++)
				{
					int a = poly[k], b = poly[(k + 1) % poly.Length];
					var key = a < b ? (a, b) : (b, a);
					if (edgeOwner.TryGetValue(key, out int other)) { parent[Find(i)] = Find(other); edgeCount[key]++; }
					else { edgeOwner[key] = i; edgeCount[key] = 1; }
				}
			}
			var islandSize = new Dictionary<int, int>();
			for (int i = 0; i < n; i++) { int r = Find(i); islandSize[r] = islandSize.GetValueOrDefault(r) + 1; }
			// border samples (every ~0.7 m along each edge used by one polygon), in a 1.5 m grid
			var grid = new Dictionary<(int, int), List<(G.Vector3 p, int island)>>();
			foreach (var kv in edgeCount)
			{
				if (kv.Value != 1) continue;
				int isl = Find(edgeOwner[kv.Key]);
				G.Vector3 a = verts[kv.Key.Item1], b = verts[kv.Key.Item2];
				int steps = Math.Max(1, (int)((a - b).Length() / 0.7f));
				for (int k = 0; k <= steps; k++)
				{
					var q = a.Lerp(b, k / (float)steps);
					var cell = ((int)Math.Floor(q.X / 1.5f), (int)Math.Floor(q.Z / 1.5f));
					if (!grid.TryGetValue(cell, out var list)) grid[cell] = list = new();
					list.Add((q, isl));
				}
			}
			// one link per island pair per ~3 m patch
			var made = new HashSet<(int, int, int, int)>();
			int links = 0;
			foreach (var kv in grid)
			{
				foreach (var (p, ia) in kv.Value)
				{
					for (int dx = -1; dx <= 1; dx++)
						for (int dz = -1; dz <= 1; dz++)
						{
							if (!grid.TryGetValue((kv.Key.Item1 + dx, kv.Key.Item2 + dz), out var near)) continue;
							foreach (var (q, ib) in near)
							{
								if (ia == ib) continue;
								float h = new G.Vector2(q.X - p.X, q.Z - p.Z).Length();
								float up = q.Y - p.Y;   // from p to q
								if (h > HopReach || up > HopUp || up < -HopDown) continue;
								var patch = (Math.Min(ia, ib), Math.Max(ia, ib), (int)Math.Floor(p.X / 3f), (int)Math.Floor(p.Z / 3f));
								if (made.Contains(patch)) continue;
								if (!HopClear(p, q)) continue;
								made.Add(patch);
								var link = G.NavigationServer3D.LinkCreate();
								G.NavigationServer3D.LinkSetMap(link, s_Map);
								G.NavigationServer3D.LinkSetStartPosition(link, p);
								G.NavigationServer3D.LinkSetEndPosition(link, q);
								// a drop deeper than a hop is one way
								G.NavigationServer3D.LinkSetBidirectional(link, up > -HopUp);
								G.NavigationServer3D.LinkSetEnterCost(link, 2f);
								G.NavigationServer3D.LinkSetEnabled(link, true);
								s_Links.Add(link); s_LinkEnds.Add((p, q));
								links++;
							}
						}
				}
			}
			int big = 0; foreach (var v in islandSize.Values) if (v >= 20) big++;
			Log.Info($"[bots] navmesh: {islandSize.Count} islands ({big} with 20+ polygons), {links} jump links in {G.Time.GetTicksMsec() - t0} ms");
		}

		/// a bot got stuck here: jump links starting or ending within 2.5 m are not really passable (a hop the geometry
		/// doesn't allow after all); turn them off for every bot
		internal static int DisableLinksNear(Vector3 p)
		{
			int n = 0;
			var g = V(p);
			for (int i = 0; i < s_Links.Count; i++)
			{
				var (a, b) = s_LinkEnds[i];
				if ((a - g).Length() < 2.5f || (b - g).Length() < 2.5f)
				{
					if (s_LinkOff.Add(i)) { G.NavigationServer3D.LinkSetEnabled(s_Links[i], false); n++; }
				}
			}
			return n;
		}

		/// debug (CW_BOT_NAVDUMP=<file.json>): the mesh, the jump links and the bots' trails, for _tools/plot_botnav.py
		internal static readonly List<(string bot, float t, float x, float y, float z, string mode)> Trail = new();
		static readonly List<(G.Vector3 a, G.Vector3 b)> s_LinkEnds = new();
		internal static void Dump()
		{
			string path = System.Environment.GetEnvironmentVariable("CW_BOT_NAVDUMP");
			if (string.IsNullOrEmpty(path) || s_Mesh == null) return;
			var sb = new System.Text.StringBuilder();
			var inv = System.Globalization.CultureInfo.InvariantCulture;
			sb.Append("{\"verts\":[");
			var v = s_Mesh.GetVertices();
			for (int i = 0; i < v.Length; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(inv, "[{0:F2},{1:F2},{2:F2}]", v[i].X, v[i].Y, v[i].Z));
			sb.Append("],\"polys\":[");
			for (int i = 0; i < s_Mesh.GetPolygonCount(); i++) sb.Append(i > 0 ? "," : "").Append("[").Append(string.Join(",", s_Mesh.GetPolygon(i))).Append("]");
			sb.Append("],\"links\":[");
			for (int i = 0; i < s_LinkEnds.Count; i++) sb.Append(i > 0 ? "," : "").Append(string.Format(inv, "[{0:F2},{1:F2},{2:F2},{3:F2},{4:F2},{5:F2}]", s_LinkEnds[i].a.X, s_LinkEnds[i].a.Y, s_LinkEnds[i].a.Z, s_LinkEnds[i].b.X, s_LinkEnds[i].b.Y, s_LinkEnds[i].b.Z));
			sb.Append("],\"trail\":[");
			for (int i = 0; i < Trail.Count; i++) { var t = Trail[i]; sb.Append(i > 0 ? "," : "").Append(string.Format(inv, "[\"{0}\",{1:F1},{2:F2},{3:F2},{4:F2},\"{5}\"]", t.bot, t.t, t.x, t.y, t.z, t.mode)); }
			sb.Append("]}");
			System.IO.File.WriteAllText(path, sb.ToString());
		}

		/// a player's body fits along the hop: chest- and head-height rays from the lower point's side clear, and the
		/// landing has head room
		static bool HopClear(G.Vector3 p, G.Vector3 q)
		{
			Vector3 a = U(p), b = U(q);
			float top = Math.Max(a.y, b.y);
			Vector3 a1 = new Vector3(a.x, top + 0.9f, a.z), b1 = new Vector3(b.x, top + 0.9f, b.z);
			Vector3 a2 = new Vector3(a.x, top + 1.5f, a.z), b2 = new Vector3(b.x, top + 1.5f, b.z);
			int mask = PhysicsUtility.physics_layers;
			if (Physics.Linecast(a1, b1, mask) || Physics.Linecast(b1, a1, mask)) return false;
			if (Physics.Linecast(a2, b2, mask) || Physics.Linecast(b2, a2, mask)) return false;
			// standing room at both ends
			if (Physics.Linecast(a + Vector3.up * 0.2f, a + Vector3.up * 1.7f, mask) || Physics.Linecast(b + Vector3.up * 0.2f, b + Vector3.up * 1.7f, mask)) return false;
			return true;
		}

		internal static void Reset()
		{
			s_Gen++; s_Ready = false; s_Grid = null; s_ForLevel = null; s_ForRoot = null; s_RequestedAt = -1f; s_Spots.Clear();
			if (s_Map.IsValid) G.NavigationServer3D.MapSetActive(s_Map, false);
		}

		static G.Vector3 V(Vector3 v) => new G.Vector3(v.x, v.y, v.z);
		static Vector3 U(G.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

		// ---- paths off the main thread (4 cores): a path query took up to ~15 ms and the bots ran ~25 a second, which
		// stalled the server tick in bursts. Bots queue requests here; one worker thread answers them through Godot's
		// NavigationServer3D (thread-safe queries) and the bot picks the result up on a later tick (BotBrain.PathDirection).
		internal sealed class PathRequest
		{
			internal Vector3 from, to;
			internal readonly List<Vector3> result = new();
			internal int gen;
			internal long queuedAt;
			volatile int m_State;   // 0 queued, 1 found, 2 none
			/// --cw-oracle-clock: answered at once, but only Done from the next bot tick (as MatchServerRs does), so the tick
			/// a bot sees its path on doesn't depend on the worker thread's timing
			internal long readyTick = long.MinValue;
			internal bool Done => m_State != 0 && BotTick >= readyTick;
			internal bool Found => m_State == 1;
			internal void Finish(bool found) => m_State = found ? 1 : 2;
		}
		static readonly System.Collections.Concurrent.BlockingCollection<PathRequest> s_PathQueue = new();
		static System.Threading.Thread s_PathThread;
		/// BotManager.Tick count (PathRequest.readyTick)
		internal static long BotTick;
		static volatile int s_Gen;   // bumped when the map goes away: answers for the old map are dropped
		internal static PathRequest PathAsync(Vector3 from, Vector3 to)
		{
			var r = new PathRequest { from = from, to = to, gen = s_Gen, queuedAt = System.Diagnostics.Stopwatch.GetTimestamp() };
			if (!Ready) { r.Finish(false); return r; }
			if (CW.Dev.Oracle.Clock) { r.readyTick = BotTick + 1; r.Finish(Path(from, to, r.result)); return r; }
			if (s_PathThread == null)
			{
				s_PathThread = new System.Threading.Thread(PathWorker) { IsBackground = true, Name = "CW Bot Nav" };
				s_PathThread.Start();
			}
			s_PathQueue.Add(r);
			return r;
		}
		static void PathWorker()
		{
			foreach (var r in s_PathQueue.GetConsumingEnumerable())
			{
				bool ok = false;
				long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
				try { ok = r.gen == s_Gen && PathImpl(r.from, r.to, r.result); }
				catch (Exception e) { Log.Warning("[bots] path query: " + e.Message); }
				long t1 = System.Diagnostics.Stopwatch.GetTimestamp();
				// stats (read and reset by BotManager's cost line; approximate across threads)
				PathTicks += t1 - t0; PathCount++; if (t1 - t0 > PathMax) PathMax = t1 - t0;
				if (t1 - r.queuedAt > PathWaitMax) PathWaitMax = t1 - r.queuedAt;
				r.Finish(ok && r.gen == s_Gen);
			}
		}

		/// a path over the mesh from the feet position `from` to `to` (both near the ground); empty if none
		internal static long PathTicks, PathMax, PathCount, PathWaitMax;
		internal static bool Path(Vector3 from, Vector3 to, List<Vector3> path)
		{
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			try { return PathImpl(from, to, path); }
			finally { long d = System.Diagnostics.Stopwatch.GetTimestamp() - t0; PathTicks += d; PathCount++; if (d > PathMax) PathMax = d; }
		}
		static bool PathImpl(Vector3 from, Vector3 to, List<Vector3> path)
		{
			path.Clear();
			var map = s_Map;
			if (!s_Ready || !map.IsValid) return false;
			var p = G.NavigationServer3D.MapGetPath(map, V(from), V(to), true);
			if (CW.Dev.Oracle.Clock && System.Environment.GetEnvironmentVariable("CW_ORACLE_CMDLOG") == "1") Log.Info($"[path] {BotTick} from {from.x:R} {from.y:R} {from.z:R} to {to.x:R} {to.y:R} {to.z:R} -> {(p == null ? -1 : p.Length)}");   // TEMP-CMDLOG
			if (p == null || p.Length == 0) return false;
			foreach (var q in p) path.Add(U(q));
			// a path that ends far from the goal means the goal is off the mesh (a ledge, a roof): still usable to get close
			return true;
		}

		internal static long ClosestTicks, ClosestMax, ClosestCount;
		static BotNavGrid s_Grid;   // closest-point queries (BotNavGrid); built with the mesh
		static int s_CheckLeft; static float s_CheckMax; static string s_CheckWorst; static int s_CheckGodotNone;
		internal static Vector3 Closest(Vector3 p)
		{
			if (!Ready) return p;
			long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
			var grid = s_Grid;
			var g = grid != null ? grid.Closest(V(p)) : G.NavigationServer3D.MapGetClosestPoint(s_Map, V(p));
			long d = System.Diagnostics.Stopwatch.GetTimestamp() - t0; ClosestTicks += d; ClosestCount++; if (d > ClosestMax) ClosestMax = d;
			// the first queries on each map are checked against Godot's own answer (same distance to p), logged once
			if (grid != null && s_CheckLeft > 0)
			{
				var e = G.NavigationServer3D.MapGetClosestPoint(s_Map, V(p));
				// Godot answers Vector3.Zero when it has no answer (seen while the map re-syncs, e.g. after link changes)
				float diff = e == G.Vector3.Zero ? 0f : Math.Abs((g - V(p)).Length() - (e - V(p)).Length());
				if (e == G.Vector3.Zero) s_CheckGodotNone++;
				if (diff > s_CheckMax) { s_CheckMax = diff; s_CheckWorst = $"p {V(p)} grid {g} (d {(g - V(p)).Length():F2}) godot {e} (d {(e - V(p)).Length():F2})"; }
				if (--s_CheckLeft == 0) Log.Info($"[bots] navmesh closest-point grid vs Godot: 100 queries, max distance difference {s_CheckMax:G3} m ({grid.Triangles} triangles), Godot had no answer for {s_CheckGodotNone}; worst {s_CheckWorst}");
			}
			return U(g);
		}

		internal static bool OnMesh(Vector3 p, float tolerance = 0.6f)
		{
			if (!Ready) return true;
			var c = G.NavigationServer3D.MapGetClosestPoint(s_Map, V(p));
			return (c - V(p)).Length() < tolerance;
		}

		internal static float PathLength(List<Vector3> path, Vector3 start)
		{
			float len = 0f; Vector3 prev = start;
			foreach (var q in path) { len += (q - prev).magnitude; prev = q; }
			return len;
		}
	}
}
