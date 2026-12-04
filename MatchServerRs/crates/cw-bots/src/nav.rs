//! `BotNav` (BotNav.cs): the level's walkable surface for the bots. A Recast navmesh baked at run time from the level's
//! static colliders (the layers a player capsule collides with), on a worker thread; until it is ready bots steer with
//! obstacle probes. Game positions are Godot-space vectors (no conversion), as in the C#.
//!
//! Differences forced by the engine (no Godot here): the map is `cw_nav::NavMap` (`NavigationServer3D` map + region +
//! links), synced by [`BotNav::sync`] once per server tick (Godot syncs its maps once per frame); `PathAsync` answers on
//! the next bot tick instead of on the C#'s worker thread (the C# answer arrives "on a later tick" too, by thread timing).
use cw_math::Vector3;
use cw_nav::{bake_from_source_geometry_data, Aabb, BotNavGrid, LinkId, NavLink, NavMap, NavMeshData, NavMeshSettings, SourceGeometry, StaticCollider, Vec3};
use indexmap::{IndexMap, IndexSet};
use std::sync::mpsc::{channel, Receiver};
use std::time::Instant;

/// `HopUp`, `HopDown`, `HopReach`
const HOP_UP: f32 = 1.05;
const HOP_DOWN: f32 = 3.2;
const HOP_REACH: f32 = 1.4;

fn v(p: Vector3) -> Vec3 { cw_nav::v3(p.x, p.y, p.z) }
fn u(p: Vec3) -> Vector3 { Vector3::new(p.x, p.y, p.z) }
/// `Math.Floor(x)` to int (the C# `(int)Math.Floor(float)`)
fn fl(x: f32) -> i32 { (x as f64).floor() as i32 }
/// Godot `Vector3.ToString()`: `(x, y, z)` with the shortest round-trip floats
fn gv(p: Vec3) -> String { format!("({}, {}, {})", cw_dotnet::fmt::f32_to_string(p.x), cw_dotnet::fmt::f32_to_string(p.y), cw_dotnet::fmt::f32_to_string(p.z)) }

/// `BotNav.PathRequest`: answered at the bot tick after the one that asked
#[derive(Clone, Debug, Default)]
pub struct PathRequest {
    pub result: Vec<Vector3>,
    found: bool,
    /// the bot tick it was asked on
    tick: u64,
}
impl PathRequest {
    /// `Done` (from the next bot tick on)
    pub fn done(&self, tick: u64) -> bool { tick > self.tick }
    pub fn found(&self) -> bool { self.found }
}

/// what the bake thread hands back: the mesh (baked or from the cache), and the work on it that needs no physics
struct BakeResult {
    settings: NavMeshSettings,
    mesh: Result<NavMeshData, cw_nav::BakeError>,
    started: Instant,
    /// "baked" / "from the cache" / "baked (cache write failed: ...)"
    source: String,
    grid: Option<BotNavGrid>,
    jumps: Option<JumpPlan>,
}

/// `BuildJumpLinks` up to the physics: every border-sample pair of two islands within hop reach, in the C#'s loop order.
/// The main thread then runs the patch check and the clearance linecasts over them in that order, which picks exactly
/// the links the whole loop on the main thread did.
struct JumpPlan {
    cands: Vec<JumpCand>,
    islands: usize,
    big: usize,
    ms: u128,
}
struct JumpCand { p: Vec3, q: Vec3, patch: (usize, usize, i32, i32), up: f32 }

/// the main-thread half of `BuildJumpLinks` in progress: the candidates' clearance linecasts run a few ms per bot tick
/// (all at once with the oracle clock), and the links are created together at the end (one full map sync, as before)
struct JumpBuild {
    plan: JumpPlan,
    at: usize,
    made: IndexSet<(usize, usize, i32, i32)>,
    keep: Vec<usize>,
    main: std::time::Duration,
    ticks: u32,
}

/// the main thread's linecast budget for the jump links per bot tick (outside the oracle clock)
const JUMP_BUDGET: std::time::Duration = std::time::Duration::from_millis(4);

/// `BotNav` (statics)
#[derive(Default)]
pub struct BotNav {
    mesh: Option<NavMeshData>,
    dbg_tick: u64, // TEMP-CMDLOG
    map: Option<NavMap>,
    grid: Option<BotNavGrid>,
    baking: bool,
    ready: bool,
    for_level: Option<String>,
    requested_at: f32,
    requested: bool,
    bounds: Option<Aabb>,
    spots: Vec<Vector3>,
    links: Vec<LinkId>,
    link_ends: Vec<(Vec3, Vec3)>,
    link_off: IndexSet<usize>,
    pending: Option<Receiver<BakeResult>>,
    jump_build: Option<JumpBuild>,
    check_left: i32,
    check_max: f32,
    check_worst: String,
    check_godot_none: i32,
    /// the debug trail (`CW_BOT_NAVDUMP`): (bot, t, x, y, z, mode)
    pub trail: Vec<(String, f32, f32, f32, f32, String)>,
    /// stats read by the manager's cost line
    pub path_count: i64,
    pub closest_count: i64,
    /// `--cw-oracle-dump <dir>`: each bake writes `<dir>/navmesh_<level>.txt` (cw_nav::dump, as the Godot server's Oracle.NavMesh)
    pub dump_dir: Option<String>,
    /// `--cw-oracle-clock`: the bake's answer is waited for in the tick that started it (as the Godot server's oracle
    /// mode bakes synchronously), so the frame the navmesh appears on doesn't depend on thread timing
    pub sync_bake: bool,
    /// `--cw-nav-cache <dir>`: baked meshes are kept there and reused (cw_nav::cache); None = always bake
    pub cache_dir: Option<std::path::PathBuf>,
}

impl BotNav {
    /// `Ready`: baked with polygons, and the map has synced once (`MapGetIterationId > 0`)
    pub fn ready(&self) -> bool { self.ready && self.map.as_ref().map(|m| m.is_ready()).unwrap_or(false) }
    pub fn spots(&self) -> &[Vector3] { &self.spots }

    /// Godot's per-frame map sync
    pub fn sync(&mut self) { if let Some(m) = self.map.as_mut() { m.sync(); } }

    /// `Ensure(level)`: called every second while there are bots; (re)bakes when the level changed. `colliders` is the
    /// level's static bodies in tree order, `real_now` is `GameTime.realtimeSinceStartup`. Returns the log lines.
    pub fn ensure(&mut self, level: &str, real_now: f32, colliders: impl FnOnce() -> Vec<StaticCollider>, mask: u32, capsule_height: f32, capsule_radius: f32) -> Vec<String> {
        if self.baking { return Vec::new(); }
        if self.for_level.as_deref() == Some(level) && self.ready { return Vec::new(); }
        // let the level's colliders settle first (the level loads over several frames)
        if !self.requested || self.for_level.as_deref() != Some(level) {
            self.requested = true;
            self.requested_at = real_now;
            self.for_level = Some(level.to_string());
            self.ready = false;
            return Vec::new();
        }
        if real_now - self.requested_at < 2.0 { return Vec::new(); }
        self.bake(real_now, colliders(), mask, capsule_height, capsule_radius)
    }

    fn bake(&mut self, real_now: f32, colliders: Vec<StaticCollider>, mask: u32, capsule_height: f32, capsule_radius: f32) -> Vec<String> {
        let mut log = Vec::new();
        self.baking = true; self.ready = false; self.spots.clear(); self.jump_build = None;
        let t0 = Instant::now();
        let mut settings = NavMeshSettings::bot_nav(capsule_height, capsule_radius, mask);
        let src: SourceGeometry = cw_nav::parse_static_colliders(&colliders, mask, None);
        if !src.has_data() {
            log.push("[bots] navmesh: the level has no static collision to bake".to_string());
            self.baking = false;
            self.requested_at = real_now + 10.0;
            return log;
        }
        if let (Some(dir), Some(level)) = (self.dump_dir.as_ref(), self.for_level.as_ref()) {
            // navsrc_<level>.f32: the parsed vertices (as the Godot server's Oracle.NavSource)
            let bytes: Vec<u8> = src.vertices.iter().flat_map(|f| f.to_le_bytes()).collect();
            let _ = std::fs::write(std::path::Path::new(dir).join(format!("navsrc_{level}.f32")), bytes);
            // TEMP-CMDLOG navsrcmap_<level>.txt: per shape, the first vertex, vertex count, shape kind, body and owner transforms
            let mut txt = String::new(); let mut at = 0usize;
            for (bi, body) in colliders.iter().enumerate() {
                if body.collision_layer & mask == 0 { continue; }
                for cs in &body.shapes {
                    if cs.disabled { continue; }
                    let one = cw_nav::parse_static_colliders(&[StaticCollider { global_transform: body.global_transform, collision_layer: body.collision_layer, shapes: vec![cs.clone()] }], mask, None);
                    let n = one.vertices.len() / 3;
                    let kind = match &cs.shape { cw_nav::Shape::Box{..} => "box", cw_nav::Shape::Sphere{..} => "sphere", cw_nav::Shape::Capsule{..} => "capsule", cw_nav::Shape::ConcaveFaces(_) => "concave", cw_nav::Shape::ConvexHullFaces(_) => "convex", cw_nav::Shape::HeightMap{..} => "heightmap" };
                    txt += &format!("{at} {n} {kind} body{bi} {:?} owner {:?}\n", body.global_transform, cs.owner_transform);
                    at += n;
                }
            }
            let _ = std::fs::write(std::path::Path::new(dir).join(format!("navsrcmap_{level}.txt")), txt);
        }
        let bounds = src.get_bounds();
        // Recast bakes one tile: keep the grid <= ~2500 cells a side on big outdoor maps
        let cell = settings.bot_nav_cell_size(&bounds);
        let end = cw_nav::v3(bounds.position.x + bounds.size.x, bounds.position.y + bounds.size.y, bounds.position.z + bounds.size.z);
        log.push(format!("[bots] navmesh: parsed {} verts in {} ms, bounds {}..{}, cell {}", src.vertices.len() / 3, t0.elapsed().as_millis(),
            gv(bounds.position), gv(end), cw_dotnet::fmt::f32_custom_fixed(cell, 2)));
        self.bounds = Some(bounds);
        let (tx, rx) = channel();
        let started = Instant::now();
        let cache_dir = self.cache_dir.clone();
        std::thread::Builder::new().name("CW Bot Nav Bake".into()).spawn(move || {
            let key = cache_dir.as_ref().map(|_| cw_nav::cache::CacheKey::new(&settings, &src));
            let cached = match (&cache_dir, &key) { (Some(d), Some(k)) => cw_nav::cache::load(d, k), _ => None };
            let (mesh, source) = match cached {
                Some(m) => (Ok(m), format!("from the cache ({})", key.unwrap().file_name())),
                None => {
                    let r = bake_from_source_geometry_data(&settings, &src);
                    let mut source = "baked".to_string();
                    if let (Some(d), Some(k), Ok(m)) = (&cache_dir, &key, &r) {
                        match cw_nav::cache::store(d, k, m) {
                            Ok(()) => source = format!("baked, cached as {}", k.path(d).display()),
                            Err(e) => source = format!("baked (cache write {}: {e})", k.path(d).display()),
                        }
                    }
                    (r, source)
                }
            };
            let (grid, jumps) = match &mesh {
                Ok(m) if !m.polygons.is_empty() => (BotNavGrid::build(m, 4.0), Some(jump_plan(m))),
                _ => (None, None),
            };
            let _ = tx.send(BakeResult { settings, mesh, started, source, grid, jumps });
        }).expect("bake thread");
        self.pending = Some(rx);
        log
    }

    /// the bake's deferred callback (main thread): the map, the grid, the spots and the jump links. `linecast(a, b, mask)`
    /// is `Physics.Linecast`; `mask` is `PhysicsUtility.physics_layers`.
    pub fn poll(&mut self, linecast: &dyn Fn(Vector3, Vector3, i32) -> bool, mask: i32) -> Vec<String> {
        let mut log = Vec::new();
        if self.jump_build.is_some() { if let Some(l) = self.continue_jump_links(linecast, mask) { log.push(l); } }
        let Some(rx) = self.pending.as_ref() else { return log };
        let got = if self.sync_bake { rx.recv().ok() } else { rx.try_recv().ok() };
        let Some(BakeResult { settings, mesh: r, started, source, grid, jumps }) = got else { return log };
        self.pending = None;
        // a failed bake leaves the NavigationMesh empty (Godot returns before set_data)
        let mesh = r.unwrap_or_default();
        if let (Some(dir), Some(level)) = (self.dump_dir.as_ref(), self.for_level.as_ref()) {
            let path = std::path::Path::new(dir).join(format!("navmesh_{level}.txt"));
            if let Err(e) = std::fs::create_dir_all(dir).and_then(|_| std::fs::write(&path, cw_nav::dump::dump(&mesh))) {
                log.push(format!("[cw] warning: navmesh dump {}: {e}", path.display()));
            }
        }
        let map = self.map.get_or_insert_with(NavMap::new);
        map.set_cell_size(settings.cell_size);
        map.set_cell_height(settings.cell_height);
        map.set_use_edge_connections(false);
        map.region_set_navigation_mesh(mesh.clone());
        self.grid = grid;
        self.check_left = 100; self.check_max = 0.0; self.check_godot_none = 0;
        self.baking = false;
        self.ready = !mesh.polygons.is_empty();
        log.push(format!("[bots] navmesh baked: {} polygons, {} vertices in {} ms", mesh.polygons.len(), mesh.vertices.len(), started.elapsed().as_millis()));
        if source != "baked" { log.push(format!("[bots] navmesh: {source}")); }
        self.mesh = Some(mesh);
        if self.ready {
            log.push(self.build_spots());
            if let Some(plan) = jumps {
                self.map.as_mut().unwrap().links_clear();
                self.links.clear(); self.link_ends.clear(); self.link_off.clear();
                self.jump_build = Some(JumpBuild { plan, at: 0, made: IndexSet::new(), keep: Vec::new(), main: Default::default(), ticks: 0 });
                if let Some(l) = self.continue_jump_links(linecast, mask) { log.push(l); }
            }
        }
        log
    }

    /// `BuildSpots`: polygon centres of polygons of 2 m2 or more, thinned to one per 8 x 4 x 8 m cell
    fn build_spots(&mut self) -> String {
        self.spots.clear();
        let mesh = self.mesh.as_ref().unwrap();
        let verts = &mesh.vertices;
        let mut grid: IndexSet<(i32, i32, i32)> = IndexSet::new();
        for poly in &mesh.polygons {
            if poly.len() < 3 { continue; }
            let mut c = Vec3::ZERO;
            for &k in poly { c = c + verts[k as usize]; }
            c = c / poly.len() as f32;
            let mut area = 0.0f32;
            let p0 = verts[poly[0] as usize];
            for k in 1..poly.len() - 1 { area += (verts[poly[k] as usize] - p0).cross(verts[poly[k + 1] as usize] - p0).length() * 0.5; }
            if area < 2.0 { continue; }
            let key = (fl(c.x / 8.0), fl(c.y / 4.0), fl(c.z / 8.0));
            if grid.insert(key) { self.spots.push(u(c)); }
        }
        format!("[bots] navmesh: {} roam spots", self.spots.len())
    }

    /// `BuildJumpLinks`, main-thread half: the links of the bake thread's candidates whose hop is clear ([`jump_plan`]),
    /// one link per island pair per ~3 m patch. Runs for [`JUMP_BUDGET`] per call; returns the log line once done.
    fn continue_jump_links(&mut self, linecast: &dyn Fn(Vector3, Vector3, i32) -> bool, mask: i32) -> Option<String> {
        let t0 = Instant::now();
        let jb = self.jump_build.as_mut()?;
        jb.ticks += 1;
        while jb.at < jb.plan.cands.len() {
            let c = &jb.plan.cands[jb.at];
            jb.at += 1;
            if jb.made.contains(&c.patch) { continue; }
            if !hop_clear(c.p, c.q, linecast, mask) { continue; }
            jb.made.insert(c.patch);
            jb.keep.push(jb.at - 1);
            if !self.sync_bake && (jb.at & 15) == 0 && t0.elapsed() >= JUMP_BUDGET { break; }
        }
        jb.main += t0.elapsed();
        if jb.at < jb.plan.cands.len() { return None; }
        let jb = self.jump_build.take().unwrap();
        let map = self.map.as_mut().unwrap();
        for &i in &jb.keep {
            let c = &jb.plan.cands[i];
            // a drop deeper than a hop is one way
            let id = map.link_create(NavLink { start_position: c.p, end_position: c.q, bidirectional: c.up > -HOP_UP, enter_cost: 2.0, enabled: true, ..Default::default() });
            self.links.push(id); self.link_ends.push((c.p, c.q));
        }
        Some(format!("[bots] navmesh: {} islands ({} with 20+ polygons), {} jump links in {} ms over {} tick(s) (+{} ms on the bake thread, {} candidates)",
            jb.plan.islands, jb.plan.big, jb.keep.len(), jb.main.as_millis(), jb.ticks, jb.plan.ms, jb.plan.cands.len()))
    }

    /// `DisableLinksNear(p)`: links starting or ending within 2.5 m are turned off for every bot
    pub fn disable_links_near(&mut self, p: Vector3) -> i32 {
        let mut n = 0;
        let g = v(p);
        for i in 0..self.links.len() {
            let (a, b) = self.link_ends[i];
            if (a - g).length() < 2.5 || (b - g).length() < 2.5 {
                if self.link_off.insert(i) { if let Some(m) = self.map.as_mut() { m.link_set_enabled(self.links[i], false); } n += 1; }
            }
        }
        n
    }

    /// `PathAsync(from, to)`
    pub fn path_async(&mut self, from: Vector3, to: Vector3, tick: u64) -> PathRequest {
        let mut r = PathRequest { tick, ..Default::default() };
        if !self.ready() { r.tick = 0; return r; }
        let mut out = Vec::new();
        self.dbg_tick = tick; // TEMP-CMDLOG
        r.found = self.path(from, to, &mut out);
        r.result = out;
        r
    }

    /// `Path(from, to, path)`: empty if none
    pub fn path(&mut self, from: Vector3, to: Vector3, path: &mut Vec<Vector3>) -> bool {
        path.clear();
        self.path_count += 1;
        let Some(map) = self.map.as_ref() else { return false };
        if !self.ready { return false; }
        let p = map.map_get_path(v(from), v(to), true);
        if cw_dotnet::dbg::cmdlog() { use cw_dotnet::fmt::f32_to_string as f; println!("[path] {} from {} {} {} to {} {} {} -> {}", self.dbg_tick, f(from.x), f(from.y), f(from.z), f(to.x), f(to.y), f(to.z), p.len()); } // TEMP-CMDLOG
        if p.is_empty() { return false; }
        path.extend(p.into_iter().map(u));
        true
    }

    /// `Closest(p)`: through the grid; the first 100 answers are compared with the map's own (logged once)
    pub fn closest(&mut self, p: Vector3, log: &mut Vec<String>) -> Vector3 {
        if !self.ready() { return p; }
        self.closest_count += 1;
        let map = self.map.as_ref().unwrap();
        let g = match self.grid.as_ref() { Some(gr) => gr.closest(v(p)), None => map.map_get_closest_point(v(p)) };
        if let Some(grid) = self.grid.as_ref() {
            if self.check_left > 0 {
                let e = map.map_get_closest_point(v(p));
                let vp = v(p);
                let diff = if e == Vec3::ZERO { 0.0 } else { ((g - vp).length() - (e - vp).length()).abs() };
                if e == Vec3::ZERO { self.check_godot_none += 1; }
                if diff > self.check_max {
                    self.check_max = diff;
                    self.check_worst = format!("p {} grid {} (d {}) godot {} (d {})", gv(vp), gv(g), cw_dotnet::fmt::f32_custom_fixed((g - vp).length(), 2),
                        gv(e), cw_dotnet::fmt::f32_custom_fixed((e - vp).length(), 2));
                }
                self.check_left -= 1;
                if self.check_left == 0 {
                    log.push(format!("[bots] navmesh closest-point grid vs Godot: 100 queries, max distance difference {} m ({} triangles), Godot had no answer for {}; worst {}",
                        cw_dotnet::fmt::f32_to_string(self.check_max), grid.triangles(), self.check_godot_none, self.check_worst));
                }
            }
        }
        u(g)
    }

    /// `OnMesh(p, tolerance)`
    pub fn on_mesh(&self, p: Vector3, tolerance: f32) -> bool {
        if !self.ready() { return true; }
        let c = self.map.as_ref().unwrap().map_get_closest_point(v(p));
        (c - v(p)).length() < tolerance
    }

    /// `PathLength(path, start)`
    pub fn path_length(path: &[Vector3], start: Vector3) -> f32 {
        let mut len = 0.0; let mut prev = start;
        for &q in path { len += (q - prev).magnitude(); prev = q; }
        len
    }
}

/// `BuildJumpLinks`, bake-thread half: the mesh's islands (polygons joined by shared edges), border samples every ~0.7 m
/// along each edge used by one polygon in a 1.5 m grid, and every sample pair of two islands within a hop (up 1.05 m,
/// down 3.2 m, 1.4 m across), in the C#'s loop order
fn jump_plan(mesh: &NavMeshData) -> JumpPlan {
    let t0 = Instant::now();
    let verts = &mesh.vertices;
    let n = mesh.polygons.len();
    let mut parent: Vec<usize> = (0..n).collect();
    fn find(parent: &mut [usize], mut x: usize) -> usize { while parent[x] != x { parent[x] = parent[parent[x]]; x = parent[x]; } x }
    let mut edge_owner: IndexMap<(i32, i32), usize> = IndexMap::new();
    let mut edge_count: IndexMap<(i32, i32), i32> = IndexMap::new();
    for (i, poly) in mesh.polygons.iter().enumerate() {
        for k in 0..poly.len() {
            let (a, b) = (poly[k], poly[(k + 1) % poly.len()]);
            let key = if a < b { (a, b) } else { (b, a) };
            if let Some(&other) = edge_owner.get(&key) {
                let (ri, ro) = (find(&mut parent, i), find(&mut parent, other));
                parent[ri] = ro;
                *edge_count.get_mut(&key).unwrap() += 1;
            } else { edge_owner.insert(key, i); edge_count.insert(key, 1); }
        }
    }
    let mut island_size: IndexMap<usize, i32> = IndexMap::new();
    for i in 0..n { let r = find(&mut parent, i); *island_size.entry(r).or_insert(0) += 1; }
    let mut grid: IndexMap<(i32, i32), Vec<(Vec3, usize)>> = IndexMap::new();
    for (key, &cnt) in &edge_count {
        if cnt != 1 { continue; }
        let isl = find(&mut parent, edge_owner[key]);
        let (a, b) = (verts[key.0 as usize], verts[key.1 as usize]);
        let steps = 1.max(((a - b).length() / 0.7) as i32);
        for k in 0..=steps {
            let q = a.lerp(b, k as f32 / steps as f32);
            let cell = (fl(q.x / 1.5), fl(q.z / 1.5));
            grid.entry(cell).or_default().push((q, isl));
        }
    }
    let mut cands = Vec::new();
    for (cell, list) in &grid {
        for &(p, ia) in list {
            for dx in -1..=1 {
                for dz in -1..=1 {
                    let Some(near) = grid.get(&(cell.0 + dx, cell.1 + dz)) else { continue };
                    for &(q, ib) in near {
                        if ia == ib { continue; }
                        let h = ((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z)).sqrt();
                        let up = q.y - p.y;
                        if h > HOP_REACH || up > HOP_UP || up < -HOP_DOWN { continue; }
                        cands.push(JumpCand { p, q, patch: (ia.min(ib), ia.max(ib), fl(p.x / 3.0), fl(p.z / 3.0)), up });
                    }
                }
            }
        }
    }
    let big = island_size.values().filter(|&&v| v >= 20).count();
    JumpPlan { cands, islands: island_size.len(), big, ms: t0.elapsed().as_millis() }
}

/// `HopClear(p, q)`: chest- and head-height rays both ways clear, and standing room at both ends
fn hop_clear(p: Vec3, q: Vec3, linecast: &dyn Fn(Vector3, Vector3, i32) -> bool, mask: i32) -> bool {
    let (a, b) = (u(p), u(q));
    let top = a.y.max(b.y);
    let a1 = Vector3::new(a.x, top + 0.9, a.z); let b1 = Vector3::new(b.x, top + 0.9, b.z);
    let a2 = Vector3::new(a.x, top + 1.5, a.z); let b2 = Vector3::new(b.x, top + 1.5, b.z);
    if linecast(a1, b1, mask) || linecast(b1, a1, mask) { return false; }
    if linecast(a2, b2, mask) || linecast(b2, a2, mask) { return false; }
    if linecast(a + Vector3::UP * 0.2, a + Vector3::UP * 1.7, mask) || linecast(b + Vector3::UP * 0.2, b + Vector3::UP * 1.7, mask) { return false; }
    true
}
