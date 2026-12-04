using System;
using System.IO;
using System.Linq;
using CW.Port;
using CW.UI;
using System.Text;

namespace CW.Dev
{
	/// MatchServerRs oracle hooks (MatchServerRs/PLAN.md 3.1). Dev switches, default off: nothing here changes behaviour when
	/// no switch is given (the flags are read once; every hook is one boolean test).
	///   --cw-oracle-clock          virtual clock: every frame is exactly 50 ms; GameNet.Clock and GameTime.realtimeSinceStartup
	///                              are derived from the frame counter, PaceFrame does not wait. Run with `--fixed-fps 20` so
	///                              Godot's own frame delta is exactly 1/20 too.
	///   --cw-oracle-utc <secs>     with --cw-oracle-clock: HtmlLayer.serverUtc = secs + whole virtual seconds
	///   --cw-oracle-dump <dir>     writes <dir>/wire.jsonl: every GameNet packet sent and received (frame, game time, peer,
	///                              direction, reliability, bytes as hex)
	///                              calls.jsonl: callback order inside windows of N frames (--cw-oracle-calls <N>, default 40) opened by
	///                              a client join (accepted client), SpawnFromServer and RoundStartFromServer; one line per call:
	///                              {frame,tick,cls,id,go,phase,m}; phase FixedUpdate/Start/Update/LateUpdate/coroutine/invoke/rpc-out/rpc-in
	///                              state.jsonl: per fixed tick (server): MoveState, PlayerInfo, AmmoState, HitBody capsules, match state
	///                              http.jsonl: every backend request (method, url, body base64) and response (status, headers, data base64)
	///   --cw-oracle-replay <file>  answer backend requests from a recorded http.jsonl (WebArchive.ToServer), no network, inline
	///                              world.json: the level after loading (format 1: MatchServerRs/crates/cw-data/src/worlddump.rs), see World()
	/// TODO(oracle): per-frame gating of the incoming packets
	/// by a harness (input replay).
	internal static class Oracle
	{
		/// seconds per frame in the virtual clock (CVars.s_tfr = 20)
		internal const double FrameSeconds = 0.05;
		internal static readonly bool Clock;
		static readonly StreamWriter s_Wire;
		static readonly object s_Lock = new();
		internal static bool Dumping => s_Wire != null;
		static readonly StreamWriter s_Calls, s_State, s_Http;
		static readonly int s_CallFrames = 40;
		static int s_CallsUntil = -1, s_Tick;
		/// true while a calls window is open (one boolean test per callback when off)
		internal static bool CallsOn;
		internal static bool StateOn => s_State != null;
		internal static bool HttpOn => s_Http != null;
		static readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Queue<System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>>> s_Replay = new();
		internal static bool Replaying { get; private set; }

		static Oracle()
		{
			string[] a = CW.Port.CmdLine.UserArgs;
			Clock = Array.IndexOf(a, "--cw-oracle-clock") >= 0;
			int i = Array.IndexOf(a, "--cw-oracle-dump");
			if (i >= 0 && i + 1 < a.Length)
			{
				Directory.CreateDirectory(a[i + 1]);
				s_WorldDir = a[i + 1];
				s_Wire = new StreamWriter(Path.Combine(a[i + 1], "wire.jsonl"), false, new UTF8Encoding(false)) { AutoFlush = true };
				s_Calls = new StreamWriter(Path.Combine(a[i + 1], "calls.jsonl"), false, new UTF8Encoding(false)) { AutoFlush = true };
				s_State = new StreamWriter(Path.Combine(a[i + 1], "state.jsonl"), false, new UTF8Encoding(false)) { AutoFlush = true };
				s_Http = new StreamWriter(Path.Combine(a[i + 1], "http.jsonl"), false, new UTF8Encoding(false)) { AutoFlush = true };
			}
			int c = Array.IndexOf(a, "--cw-oracle-calls");
			if (c >= 0 && c + 1 < a.Length && int.TryParse(a[c + 1], out int n)) s_CallFrames = n;
			int r = Array.IndexOf(a, "--cw-oracle-replay");
			if (r >= 0 && r + 1 < a.Length) LoadReplay(a[r + 1]);
			int u = Array.IndexOf(a, "--cw-oracle-utc");
			UtcBase = u >= 0 && u + 1 < a.Length && int.TryParse(a[u + 1], out int ub) ? ub : (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		}

		/// `--cw-oracle-utc <unix seconds>` (default: now): with the virtual clock, `HtmlLayer.serverUtc` is this plus the whole
		/// virtual seconds (`GameTime.TicksUsec() / 1e6`), so respawn timers and the like count frames, as on MatchServerRs
		internal static int UtcBase { get; private set; }
		internal static int VirtualUtc => UtcBase + (int)(CW.Port.GameTime.TicksUsec() / 1000000UL);

		/// virtual seconds since start: frames * 50 ms
		internal static double VirtualSeconds => CW.Port.GameTime.frameCount * FrameSeconds;

		/// dir: "in" (received by GameNet.Handle) or "out" (handed to the transport)
		internal static void Wire(string dir, int peer, bool reliable, byte[] data)
		{
			if (s_Wire == null || data == null) return;
			var sb = new StringBuilder(64 + data.Length * 2);
			sb.Append("{\"frame\":").Append(CW.Port.GameTime.frameCount).Append(",\"t\":").Append(CW.Port.GameTime.time.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
			  .Append(",\"dir\":\"").Append(dir).Append("\",\"peer\":").Append(peer).Append(",\"reliable\":").Append(reliable ? "true" : "false").Append(",\"hex\":\"");
			foreach (byte b in data) sb.Append(b.ToString("x2"));
			sb.Append("\"}");
			lock (s_Lock) s_Wire.WriteLine(sb.ToString());
		}

		// ---------------------------------------------------------------- calls.jsonl
		static string F(float v) => float.IsFinite(v) ? v.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : "null";
		static int Frame => CW.Port.GameTime.frameCount;
		/// open a calls window of N frames (join, spawn, round start)
		internal static void Window(string why)
		{
			if (s_Calls == null) return;
			s_CallsUntil = Frame + s_CallFrames; CallsOn = true;
			lock (s_Lock) s_Calls.WriteLine("{\"window\":\"" + why + "\",\"frame\":" + Frame + "}");
		}
		/// called at the start of every frame (UnityRuntime.FrameBegin)
		internal static void FrameTick() { if (CallsOn && Frame > s_CallsUntil) CallsOn = false; }
		internal static void Call(string phase, MonoBehaviour mb, string method = null)
		{
			if (!CallsOn || s_Calls == null) return;
			string go = mb != null && mb.gameObject != null ? mb.gameObject.name : "";
			Line(phase, mb?.GetType().Name ?? "", mb != null ? mb.GetInstanceID() : 0, go, method);
		}
		internal static void Rpc(string dir, string name, int view)
		{
			if (s_Calls == null) return;
			if (name == "SpawnFromServer" || name == "RoundStartFromServer") Window(name);
			if (CallsOn) Line("rpc-" + dir, "", view, "", name);
		}
		internal static void ClientJoined(int peer) { if (s_Calls != null) Window("join " + peer); }
		static void Line(string phase, string cls, int id, string go, string m)
		{
			var sb = new StringBuilder(96);
			sb.Append("{\"frame\":").Append(Frame).Append(",\"tick\":").Append(s_Tick).Append(",\"cls\":\"").Append(cls).Append("\",\"id\":").Append(id)
			  .Append(",\"go\":").Append(System.Text.Json.JsonSerializer.Serialize(go)).Append(",\"phase\":\"").Append(phase).Append("\"");
			if (m != null) sb.Append(",\"m\":\"").Append(m).Append('"');
			sb.Append('}');
			lock (s_Lock) s_Calls.WriteLine(sb.ToString());
		}

		// ---------------------------------------------------------------- state.jsonl
		static System.Reflection.FieldInfo[] s_Caps;
		static void V(StringBuilder sb, Vector3 v) => sb.Append('[').Append(F(v.x)).Append(',').Append(F(v.y)).Append(',').Append(F(v.z)).Append(']');
		/// after every fixed step (server only; a client has no ServerGame players)
		internal static void State()
		{
			if (s_State == null) return;
			s_Tick++;
			if (!s_WorldDone) return;   // the match exists only after the level load (Peer is looked up lazily by the game)
			var game = Peer.ServerGame;
			if (game == null) return;
			var sb = new StringBuilder(512);
			sb.Append("{\"tick\":").Append(s_Tick).Append(",\"frame\":").Append(Frame).Append(",\"fixedTime\":").Append(F(CW.Port.GameTime.fixedTime))
			  .Append(",\"match\":\"").Append(game.MatchState).Append("\",\"players\":[");
			bool first = true;
			foreach (var p in game.ServerNetPlayers)
			{
				if (p == null) continue;
				if (!first) sb.Append(','); first = false;
				var pi = p.playerInfo;
				sb.Append("{\"playerID\":").Append((int)pi.playerID).Append(",\"userID\":").Append((int)pi.userID)
				  .Append(",\"type\":\"").Append(pi.playerType).Append("\",\"class\":\"").Append(pi.playerClass).Append("\",\"health\":").Append(F(pi.Health))
				  .Append(",\"armor\":").Append(F(pi.armor)).Append(",\"kills\":").Append(pi.killCount).Append(",\"deaths\":").Append(pi.deathCount)
				  .Append(",\"points\":").Append(pi.points).Append(",\"buffs\":").Append((int)pi.buffs).Append(",\"dead\":").Append(pi.dead ? "true" : "false")
				  .Append(",\"ping\":").Append(pi.ping).Append(",\"loading\":").Append(pi.loading);
				var ms = p.Controller?.state;
				if (ms != null)
				{
					sb.Append(",\"move\":{\"pos\":"); V(sb, ms.pos); sb.Append(",\"euler\":"); V(sb, ms.euler); sb.Append(",\"vel\":"); V(sb, ms.velocity);
					sb.Append(",\"sprint\":").Append(ms.isSprint ? 1 : 0).Append(",\"walk\":").Append(ms.isWalk ? 1 : 0).Append(",\"seat\":").Append(ms.isSeat ? 1 : 0)
					  .Append(",\"grounded\":").Append(ms.isGrounded ? 1 : 0).Append(",\"fly\":").Append(ms.isFly ? 1 : 0).Append(",\"jump\":\"").Append(ms.jumpState).Append("\"}");
				}
				var am = p.Ammo?.state;
				if (am != null)
					sb.Append(",\"ammo\":{\"equiped\":\"").Append(am.equiped).Append("\",\"pri\":[").Append(am.primaryIndex).Append(',').Append(am.primaryState.bagSize).Append(',').Append(am.primaryState.clips).Append(',').Append(am.primaryState.needReload ? 1 : 0)
					  .Append("],\"sec\":[").Append(am.secondaryIndex).Append(',').Append(am.secondaryState.bagSize).Append(',').Append(am.secondaryState.clips).Append(',').Append(am.secondaryState.needReload ? 1 : 0)
					  .Append("],\"grenades\":").Append(am.grenadeCount).Append(",\"aim\":").Append(am.isAim ? 1 : 0).Append('}');
				var po = p.IsPlayerObject ? p.PlayerObject : null;
				var hb = po != null ? po.GetComponent<HitBody>() : null;
				if (hb != null)
				{
					s_Caps ??= typeof(HitBody).GetFields().Where(f => f.FieldType == typeof(CapsuleCollider)).ToArray();
					sb.Append(",\"hit\":{");
					bool f1 = true;
					foreach (var f in s_Caps)
					{
						var cc = (CapsuleCollider)f.GetValue(hb);
						if (cc == null) continue;
						if (!f1) sb.Append(','); f1 = false;
						sb.Append('"').Append(f.Name).Append("\":["); V(sb, cc.transform.position); sb.Append(','); V(sb, cc.transform.rotation.eulerAngles); sb.Append(']');
					}
					sb.Append('}');
				}
				foreach (var bb in CW.Bots.BotManager.Bots)
				{
					if (bb.Player != p) continue;
					var v = bb.OracleView();
					sb.Append(",\"bot\":{\"mode\":\"").Append(v.mode).Append("\",\"target\":").Append(v.target).Append(",\"goal\":");
					if (v.hasGoal) V(sb, v.goal); else sb.Append("null");
					sb.Append(",\"path\":[").Append(v.path).Append(',').Append(v.pathIdx).Append("],\"lastPos\":"); V(sb, v.lastPos);
					sb.Append(",\"contacts\":[");
					bool firstC = true;
					foreach (var c in bb.OracleContacts())
					{
						if (!firstC) sb.Append(','); firstC = false;
						sb.Append('[').Append(c.pid).Append(','); V(sb, c.lastPos); sb.Append(',').Append(F(c.lastInfo)).Append(',').Append(F(c.lastSeen)).Append(',').Append(F(c.searched)).Append(']');
					}
					sb.Append("]}");
					break;
				}
				sb.Append('}');
			}
			sb.Append("]}");
			lock (s_Lock) s_State.WriteLine(sb.ToString());
		}

		// ---------------------------------------------------------------- http.jsonl / replay
		static string Hdrs(System.Collections.Generic.List<string[]> h) => System.Text.Json.JsonSerializer.Serialize(h ?? new());
		/// one backend exchange (WebArchive.ToServer): url as the game built it, body/response as base64
		internal static void Http(string method, string url, byte[] body, int status, string message, System.Collections.Generic.List<string[]> headers, byte[] data)
		{
			if (s_Http == null) return;
			string line = "{\"frame\":" + Frame + ",\"method\":" + System.Text.Json.JsonSerializer.Serialize(method) + ",\"url\":" + System.Text.Json.JsonSerializer.Serialize(url)
				+ ",\"body\":\"" + Convert.ToBase64String(body ?? Array.Empty<byte>()) + "\",\"status\":" + status + ",\"message\":" + System.Text.Json.JsonSerializer.Serialize(message ?? "")
				+ ",\"headers\":" + Hdrs(headers) + ",\"data\":\"" + Convert.ToBase64String(data ?? Array.Empty<byte>()) + "\"}";
			lock (s_Lock) s_Http.WriteLine(line);
		}
		static string Key(string method, string url, byte[] body) => method + " " + url + " " + Convert.ToBase64String(body ?? Array.Empty<byte>());
		static void LoadReplay(string file)
		{
			Replaying = true;
			foreach (var l in File.ReadLines(file))
			{
				if (l.Length == 0) continue;
				var d = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>>(l);
				string k = d["method"].GetString() + " " + d["url"].GetString() + " " + d["body"].GetString();
				if (!s_Replay.TryGetValue(k, out var q)) s_Replay[k] = q = new();
				q.Enqueue(d);
			}
		}
		/// the recorded answer for this request (the last recording of a key repeats); null: not recorded (a 404 is returned)
		internal static bool TryReplay(string method, string url, byte[] body, out int status, out string message, out System.Collections.Generic.List<string[]> headers, out byte[] data)
		{
			status = 404; message = "Not Found"; headers = new(); data = Array.Empty<byte>();
			if (!s_Replay.TryGetValue(Key(method, url, body), out var q)) { CW.Port.Log.Warning("[oracle] replay: no recording for " + method + " " + url); return false; }
			var d = q.Count > 1 ? q.Dequeue() : q.Peek();
			status = d["status"].GetInt32(); message = d["message"].GetString();
			headers = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.List<string[]>>(d["headers"].GetRawText());
			data = Convert.FromBase64String(d["data"].GetString());
			return true;
		}

		// ---------------------------------------------------------------- world.json (format 1, MatchServerRs/crates/cw-data/src/worlddump.rs)
		static string J(string v) => System.Text.Json.JsonSerializer.Serialize(v ?? "");
		static string V3(Vector3 v) => "[" + F(v.x) + "," + F(v.y) + "," + F(v.z) + "]";
		static string GV3(Godot.Vector3 v) => "[" + F(v.X) + "," + F(v.Y) + "," + F(v.Z) + "]";
		static string GoPath(Transform t) { var l = new System.Collections.Generic.List<string>(); for (; t != null; t = t.parent) l.Add(t.gameObject.name); l.Reverse(); return string.Join("/", l); }
		static string Hash(Godot.Transform3D xf, Godot.Vector3[] faces)
		{
			ulong h = 14695981039346656037UL;
			foreach (var q in faces)
			{
				var w = xf * q;
				foreach (float f in new[] { w.X, w.Y, w.Z }) foreach (byte b in BitConverter.GetBytes(f)) { h ^= b; h *= 1099511628211UL; }
			}
			return h.ToString("x16");
		}
		/// once, on the dedicated server right after the level is loaded (Loader "loaded all content")
		internal static void World(string map)
		{
			if (s_WorldDir == null) return;
			s_WorldDone = true;
			var gos = CW.Port.Object.FindObjectsOfTypeAll(typeof(GameObject));
			var goIdx = new System.Collections.Generic.Dictionary<object, int>(System.Collections.Generic.ReferenceEqualityComparer.Instance);
			for (int i = 0; i < gos.Length; i++) goIdx[gos[i]] = i;
			int G(Component c) => goIdx.TryGetValue(c.gameObject, out int k) ? k : -1;
			string Ref(Component c) => "\"go\":" + G(c) + ",\"name\":" + J(c.gameObject.name) + ",\"path\":" + J(GoPath(c.transform)) + ",\"active\":" + (c.gameObject.activeInHierarchy ? "true" : "false");
			var sb = new StringBuilder(1 << 20);
			sb.Append("{\"format\":1,\"map\":").Append(J(map)).Append(",\"scenes\":[],\"layers\":[");
			sb.Append(string.Join(",", ProjectSettingsData.Layers.Select(J))).Append("],\"tags\":[").Append(string.Join(",", ProjectSettingsData.Tags.Select(J)))
			  .Append("],\"collision_matrix\":[").Append(string.Join(",", ProjectSettingsData.CollideMatrix)).Append("],\"fixed_delta_time\":").Append(F(GameTime.fixedDeltaTime))
			  .Append(",\"maximum_delta_time\":").Append(F(GameTime.maximumDeltaTime)).Append(",\"gravity\":").Append(V3(Physics.gravity)).Append(",\"raycasts_hit_triggers\":true,\"colliders\":[");
			var cols = PhysicsBridge.Colliders.Where(c => c != null && c.m_Body != null && Godot.GodotObject.IsInstanceValid(c.m_Body)).OrderBy(c => G(c)).ThenBy(c => c.GetInstanceID()).ToList();
			var trig = new System.Collections.Generic.List<int>();
			for (int ci = 0; ci < cols.Count; ci++)
			{
				var c = cols[ci]; var go = c.gameObject; var rb = go.GetComponent<Rigidbody>();
				if (ci > 0) sb.Append(',');
				string kind = c switch { BoxCollider => "box", SphereCollider => "sphere", CapsuleCollider => "capsule", MeshCollider => "mesh", TerrainCollider => "terrain", CharacterController => "character_controller", _ => "box" };
				var m = c.sharedMaterial;
				sb.Append("{\"i\":").Append(ci).Append(",\"go\":").Append(G(c)).Append(",\"name\":").Append(J(go.name)).Append(",\"path\":").Append(J(GoPath(c.transform)))
				  .Append(",\"scene\":\"\",\"layer\":").Append(go.layer).Append(",\"tag\":").Append(J(go.tag)).Append(",\"active\":").Append(go.activeInHierarchy ? "true" : "false")
				  .Append(",\"enabled\":").Append(c.enabled ? "true" : "false").Append(",\"trigger\":").Append(c.isTrigger ? "true" : "false").Append(",\"kind\":\"").Append(kind).Append("\",\"material\":");
				if (m == null) sb.Append("null");
				else sb.Append("{\"name\":").Append(J(m.name)).Append(",\"dynamic_friction\":").Append(F(m.dynamicFriction)).Append(",\"static_friction\":").Append(F(m.staticFriction))
				  .Append(",\"bounciness\":").Append(F(m.bounciness)).Append(",\"friction_combine\":").Append((int)m.frictionCombine).Append(",\"bounce_combine\":").Append((int)m.bounceCombine).Append('}');
				sb.Append(",\"rigidbody\":");
				if (rb == null) sb.Append("null"); else sb.Append("{\"mass\":").Append(F(rb.mass)).Append(",\"use_gravity\":").Append(rb.useGravity ? "true" : "false").Append(",\"is_kinematic\":").Append(rb.isKinematic ? "true" : "false").Append('}');
				var xf = c.m_Body.GlobalTransform; var bs = xf.Basis;
				sb.Append(",\"body_pos\":").Append(GV3(xf.Origin)).Append(",\"body_basis\":[").Append(string.Join(",", new[] { bs.Row0, bs.Row1, bs.Row2 }.SelectMany(r => new[] { F(r.X), F(r.Y), F(r.Z) })))
				  .Append("],\"lossy_scale\":").Append(V3(c.transform.lossyScale)).Append(",\"shape\":");
				var sh = c.m_Shape?.Shape;
				if (sh == null) sb.Append("null");
				else
				{
					sb.Append("{\"offset\":").Append(GV3(c.m_Shape.Position));
					switch (sh)
					{
						case Godot.BoxShape3D b: sb.Append(",\"size\":").Append(GV3(b.Size)); break;
						case Godot.SphereShape3D sp: sb.Append(",\"radius\":").Append(F(sp.Radius)); break;
						case Godot.CapsuleShape3D cp:
							sb.Append(",\"radius\":").Append(F(cp.Radius)).Append(",\"height\":").Append(F(cp.Height));
							if (c is CapsuleCollider) sb.Append(",\"rotation\":").Append(GV3(c.m_Shape.Rotation));
							break;
						case Godot.ConvexPolygonShape3D cv: sb.Append(",\"convex\":true,\"tri_count\":").Append(cv.Points.Length / 3).Append(",\"hash\":\"").Append(Hash(xf, cv.Points)).Append('"'); break;
						case Godot.ConcavePolygonShape3D cc:
							sb.Append(c is TerrainCollider ? "" : ",\"convex\":false").Append(",\"tri_count\":").Append(cc.Data.Length / 3).Append(",\"hash\":\"").Append(Hash(xf, cc.Data)).Append('"').Append(",\"lhash\":\"").Append(Hash(Godot.Transform3D.Identity, cc.Data)).Append('"').Append(",\"f0\":[").Append(string.Join(",", cc.Data.Take(3).Select(v => GV3(v)))).Append(']');   // TEMP-CMDLOG lhash
							if (c is TerrainCollider tc) sb.Append(",\"width\":").Append(tc.terrainData.heightmapWidth).Append(",\"height\":").Append(tc.terrainData.heightmapHeight).Append(",\"scale\":").Append(V3(tc.terrainData.heightmapScale));
							break;
					}
					sb.Append('}');
				}
				sb.Append('}');
				if (c.isTrigger) trig.Add(ci);
			}
			sb.Append("],\"spawn_points\":[");
			sb.Append(string.Join(",", CW.Port.Object.FindObjectsOfTypeAll(typeof(SpawnPoint)).Cast<SpawnPoint>().Select(p => "{" + Ref(p) + ",\"pos\":" + V3(p.transform.position) + ",\"euler\":" + V3(p.transform.eulerAngles)
				+ ",\"is_bear\":" + (p.isBear ? "true" : "false") + ",\"is_team\":" + (p.isTeam ? "true" : "false") + ",\"is_death_match\":" + (p.isDeathMatch ? "true" : "false") + ",\"is_team_elimination\":" + (p.isTeamEllimination ? "true" : "false") + "}")));
			sb.Append("],\"tactical_points\":[");
			sb.Append(string.Join(",", CW.Port.Object.FindObjectsOfTypeAll(typeof(TacticalPoint)).Cast<TacticalPoint>().Select(p => "{" + Ref(p) + ",\"pos\":" + V3(p.transform.position) + ",\"players_needed\":" + p.playersNeeded
				+ ",\"seconds_for_next_point_add\":" + F(p.secondsForNextPointAdd) + ",\"number_of_point\":" + p.NumberOfPoint + ",\"point_name\":" + (int)p.pointName + ",\"spawn_at_base\":" + (p.SpawnAtBase ? "true" : "false")
				+ ",\"point_state\":" + (int)p.pointState + ",\"spawn_points\":[" + string.Join(",", p.spawnPoints.Select(sp => sp == null ? -1 : G(sp))) + "]}")));
			sb.Append("],\"placements\":[");
			sb.Append(string.Join(",", CW.Port.Object.FindObjectsOfTypeAll(typeof(Placement)).Cast<Placement>().Select(p => "{" + Ref(p) + ",\"pos\":" + V3(p.transform.position) + ",\"point_type\":" + (int)p.PointType + "}")));
			sb.Append("],\"markers\":{");
			string Marker<T>(string n) where T : Component => "\"" + n + "\":[" + string.Join(",", CW.Port.Object.FindObjectsOfTypeAll(typeof(T)).Cast<T>().Select(p => "{" + Ref(p) + ",\"pos\":" + V3(p.transform.position) + "}")) + "]";
			sb.Append(string.Join(",", Marker<UpperLeftPoint>("UpperLeftPoint"), Marker<LowerRightPoint>("LowerRightPoint"), Marker<LevelSettings>("LevelSettings"), Marker<Restricted>("Restricted"), Marker<TrainingTrigger>("TrainingTrigger")));
			sb.Append("},\"triggers\":[").Append(string.Join(",", trig)).Append("]}");
			File.WriteAllText(System.IO.Path.Combine(s_WorldDir, "world.json"), sb.ToString(), new UTF8Encoding(false));
			CW.Port.Log.Info($"[oracle] world.json written: {cols.Count} colliders");
		}
		static string s_WorldDir; static bool s_WorldDone;

		/// navsrc_<map>.f32: the parsed source geometry's vertices (x, y, z little-endian f32), to find where a navmesh diff starts
		internal static void NavSource(string map, float[] verts)
		{
			if (s_WorldDir == null || verts == null) return;
			var b = new byte[verts.Length * 4];
			Buffer.BlockCopy(verts, 0, b, 0, b.Length);
			File.WriteAllBytes(System.IO.Path.Combine(s_WorldDir, "navsrc_" + map + ".f32"), b);
		}

		/// navmesh_<map>.txt: the baked bot navmesh (BotNav), format "navmesh v1" of MatchServerRs/crates/cw-nav/src/dump.rs
		/// (vertices with their f32 bits, polygons in mesh order, FNV-1a 64 hash over the same bytes)
		internal static void NavMesh(string map, Godot.NavigationMesh mesh)
		{
			if (s_WorldDir == null || mesh == null) return;
			const ulong Prime = 1099511628211UL;
			ulong h = 14695981039346656037UL;
			void Fnv(ReadOnlySpan<byte> b) { foreach (byte x in b) { h ^= x; h *= Prime; } }
			void I(int v) => Fnv(BitConverter.GetBytes(v));
			void Fl(float v) => Fnv(BitConverter.GetBytes(v));
			var inv = System.Globalization.CultureInfo.InvariantCulture;
			var sb = new StringBuilder();
			var verts = mesh.GetVertices();
			sb.Append("navmesh v1\n").Append("vertices ").Append(verts.Length).Append('\n');
			I(verts.Length);
			for (int i = 0; i < verts.Length; i++)
			{
				var v = verts[i];
				Fl(v.X); Fl(v.Y); Fl(v.Z);
				sb.Append("v ").Append(i).Append(' ')
				  .Append(BitConverter.SingleToUInt32Bits(v.X).ToString("x8")).Append(' ')
				  .Append(BitConverter.SingleToUInt32Bits(v.Y).ToString("x8")).Append(' ')
				  .Append(BitConverter.SingleToUInt32Bits(v.Z).ToString("x8")).Append(' ')
				  .Append(v.X.ToString("R", inv)).Append(' ').Append(v.Y.ToString("R", inv)).Append(' ').Append(v.Z.ToString("R", inv)).Append('\n');
			}
			int n = mesh.GetPolygonCount();
			sb.Append("polygons ").Append(n).Append('\n');
			I(n);
			for (int i = 0; i < n; i++)
			{
				var p = mesh.GetPolygon(i);
				I(p.Length);
				sb.Append("p ").Append(i);
				foreach (int k in p) { I(k); sb.Append(' ').Append(k); }
				sb.Append('\n');
			}
			sb.Append("hash ").Append(h.ToString("x16")).Append('\n');
			File.WriteAllText(System.IO.Path.Combine(s_WorldDir, "navmesh_" + map + ".txt"), sb.ToString(), new UTF8Encoding(false));
		}
	}
}
