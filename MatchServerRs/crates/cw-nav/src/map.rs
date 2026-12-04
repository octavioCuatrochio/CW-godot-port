//! One navigation map with one region and the links `BotNav` adds: Godot 4.7.2's `NavMap3D` iteration build and
//! `NavMeshQueries3D` (closest point, polygon A*, corridor funnel).
//!
//! Sources (all under modules/navigation_3d/):
//! - nav_map_3d.cpp (`NavMap3D::set_cell_size`, `_update_merge_rasterizer_cell_dimensions`, `query_path`,
//!   `get_closest_point`), 3d/nav_map_builder_3d.cpp (`build_navmap_iteration`), 3d/nav_region_builder_3d.cpp
//!   (`NavRegionBuilder3D::build_iteration`), nav_utils_3d.h (`PointKey`, `EdgeKey`, `NavigationPoly`),
//!   3d/nav_mesh_queries_3d.cpp (`map_query_path`, `query_task_map_iteration_get_path`, `_query_task_*`,
//!   `map_iteration_get_closest_point_info`), servers/nav_heap.h (`Heap`),
//!   3d/godot_navigation_server_3d.cpp (`map_get_path`, `map_get_closest_point`).
//! - what is not ported: more than one region, `use_edge_connections` margin merging (a no-op for one region: it
//!   skips pairs owned by the same region), agents/obstacles, region include/exclude filters, path metadata
//!   (types/RIDs/owners), simplify_path and the max length/radius clipping (`map_get_path` never sets them),
//!   random points.
//!
//! The Godot map swaps iteration slots on `sync()`; here [`NavMap::sync`] rebuilds the iteration in place.

use crate::bake::NavMeshData;
use crate::math::{
    closest_point_to_segment, face_closest_point_to, v3, Aabb, Plane, Transform3D, Vec3,
};
use std::collections::HashMap;
use std::sync::Mutex;

/// `FLT_MAX`.
const FLT_MAX: f32 = f32::MAX;

/// `NavigationDefaults3D` (servers/navigation_3d/navigation_constants_3d.h).
const NAV_MESH_CELL_SIZE: f32 = 0.25;
const NAV_MESH_CELL_HEIGHT: f32 = 0.25;
const NAV_MESH_CELL_SIZE_MIN: f32 = 0.01;
const EDGE_CONNECTION_MARGIN: f32 = 0.25;
const LINK_CONNECTION_RADIUS: f32 = 1.0;
/// `NavigationDefaults3D::path_search_max_polygons`, the default of `NavigationPathQueryParameters3D`.
const PATH_SEARCH_MAX_POLYGONS: i32 = 4096;

/// Handle of a link added with [`NavMap::link_create`] (index in creation order, like `NavMap3D::links`).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct LinkId(pub usize);

/// `NavLink3D` state the map uses (nav_link_3d.h, nav_base_iteration_3d.h defaults: layers 1, enter 0, travel 1).
#[derive(Clone, Debug)]
pub struct NavLink {
    pub start_position: Vec3,
    pub end_position: Vec3,
    pub bidirectional: bool,
    pub enter_cost: f32,
    pub travel_cost: f32,
    pub enabled: bool,
    pub navigation_layers: u32,
}

impl Default for NavLink {
    fn default() -> Self {
        NavLink {
            start_position: Vec3::ZERO,
            end_position: Vec3::ZERO,
            bidirectional: true,
            enter_cost: 0.0,
            travel_cost: 1.0,
            enabled: true,
            navigation_layers: 1,
        }
    }
}

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Owner {
    Region,
    Link(usize),
}

/// `Nav3D::Polygon` (nav_utils_3d.h). `id` is the index inside the owner (links: 0).
#[derive(Clone, Debug)]
struct Polygon {
    id: u32,
    owner: Owner,
    vertices: Vec<Vec3>,
}

/// `Nav3D::Connection`; `poly` is the global polygon index (region polygons, then one per link).
#[derive(Clone, Copy, Debug)]
struct Connection {
    poly: usize,
    edge: i32,
    pathway_start: Vec3,
    pathway_end: Vec3,
}

/// `Nav3D::PointKey`: `int64_t x:21, y:22, z:21` packed into the union's `key`.
fn point_key(x: i32, y: i32, z: i32) -> u64 {
    ((x as i64 as u64) & 0x1F_FFFF) | (((y as i64 as u64) & 0x3F_FFFF) << 21) | (((z as i64 as u64) & 0x1F_FFFF) << 43)
}

/// `NavRegionBuilder3D::get_point_key`.
fn get_point_key(p: Vec3, cell: Vec3) -> u64 {
    let x = (p.x / cell.x).floor() as i32;
    let y = (p.y / cell.y).floor() as i32;
    let z = (p.z / cell.z).floor() as i32;
    point_key(x, y, z)
}

/// `Nav3D::EdgeKey(a, b)`: the smaller key first.
fn edge_key(a: u64, b: u64) -> (u64, u64) {
    if a > b { (b, a) } else { (a, b) }
}

/// `NavMap3D` settings (nav_map_3d.h defaults; see `NavigationServer3D::map_set_*`).
#[derive(Clone, Debug)]
pub struct NavMapSettings {
    pub up: Vec3,
    pub cell_size: f32,
    pub cell_height: f32,
    /// `merge_rasterizer_cell_scale`; `map_create` leaves nav_map_3d.h's member default 0.1.
    pub merge_rasterizer_cell_scale: f32,
    pub use_edge_connections: bool,
    pub edge_connection_margin: f32,
    pub link_connection_radius: f32,
}

/// Path result of the first-level query (`NavMeshPathQueryTask3D`).
#[derive(Clone, Debug, Default)]
pub struct PathResult {
    pub points: Vec<Vec3>,
    pub length: f32,
}

#[derive(Clone, Debug)]
struct NavigationPoly {
    poly: Option<usize>,
    traversable_poly_index: u32,
    back_navigation_poly_id: i32,
    back_navigation_edge: i32,
    back_navigation_edge_pathway_start: Vec3,
    back_navigation_edge_pathway_end: Vec3,
    entry: Vec3,
    traveled_distance: f32,
    distance_to_destination: f32,
}

const INVALID_INDEX: u32 = u32::MAX;

impl NavigationPoly {
    fn new() -> Self {
        NavigationPoly {
            poly: None,
            traversable_poly_index: INVALID_INDEX,
            back_navigation_poly_id: -1,
            back_navigation_edge: -1,
            back_navigation_edge_pathway_start: Vec3::ZERO,
            back_navigation_edge_pathway_end: Vec3::ZERO,
            entry: Vec3::ZERO,
            traveled_distance: 0.0,
            distance_to_destination: 0.0,
        }
    }
    /// `NavigationPoly::reset`.
    fn reset(&mut self) {
        self.poly = None;
        self.traversable_poly_index = INVALID_INDEX;
        self.back_navigation_poly_id = -1;
        self.back_navigation_edge = -1;
        self.traveled_distance = FLT_MAX;
        self.distance_to_destination = 0.0;
    }
    /// `NavigationPoly::total_travel_cost`.
    fn total_travel_cost(&self) -> f32 {
        self.traveled_distance + self.distance_to_destination
    }
}

/// `NavPolyTravelCostGreaterThan::operator()`.
fn cost_greater_than(a: &NavigationPoly, b: &NavigationPoly) -> bool {
    let f_cost_a = a.total_travel_cost();
    let h_cost_a = a.distance_to_destination;
    let f_cost_b = b.total_travel_cost();
    let h_cost_b = b.distance_to_destination;
    if f_cost_a != f_cost_b { f_cost_a > f_cost_b } else { h_cost_a > h_cost_b }
}

/// servers/nav_heap.h `Heap<NavigationPoly *, NavPolyTravelCostGreaterThan, NavPolyHeapIndexer>`: the elements are
/// indices into the corridor array; the indexer writes `traversable_poly_index`.
#[derive(Default)]
struct Heap {
    buffer: Vec<usize>,
}

impl Heap {
    fn is_empty(&self) -> bool {
        self.buffer.is_empty()
    }
    fn push(&mut self, c: &mut [NavigationPoly], e: usize) {
        self.buffer.push(e);
        let n = self.buffer.len() as u32 - 1;
        c[e].traversable_poly_index = n;
        self.shift_up(c, n);
    }
    fn pop(&mut self, c: &mut [NavigationPoly]) -> usize {
        let value = self.buffer[0];
        c[value].traversable_poly_index = INVALID_INDEX;
        if self.buffer.len() > 1 {
            let last = self.buffer[self.buffer.len() - 1];
            self.buffer[0] = last;
            c[last].traversable_poly_index = 0;
            self.buffer.pop();
            self.shift_down(c, 0);
        } else {
            self.buffer.pop();
        }
        value
    }
    /// `Heap::shift`.
    fn shift(&mut self, c: &mut [NavigationPoly], index: u32) {
        if !self.shift_up(c, index) {
            self.shift_down(c, index);
        }
    }
    fn clear(&mut self, c: &mut [NavigationPoly]) {
        for &v in &self.buffer {
            c[v].traversable_poly_index = INVALID_INDEX;
        }
        self.buffer.clear();
    }
    fn shift_up(&mut self, c: &mut [NavigationPoly], p_index: u32) -> bool {
        let value = self.buffer[p_index as usize];
        let mut current_index = p_index;
        let mut parent_index = current_index.wrapping_sub(1) / 2;
        while current_index > 0 && cost_greater_than(&c[self.buffer[parent_index as usize]], &c[value]) {
            self.buffer[current_index as usize] = self.buffer[parent_index as usize];
            c[self.buffer[current_index as usize]].traversable_poly_index = current_index;
            current_index = parent_index;
            parent_index = current_index.wrapping_sub(1) / 2;
        }
        if current_index != p_index {
            self.buffer[current_index as usize] = value;
            c[value].traversable_poly_index = current_index;
            true
        } else {
            false
        }
    }
    fn shift_down(&mut self, c: &mut [NavigationPoly], p_index: u32) -> bool {
        let value = self.buffer[p_index as usize];
        let mut current_index = p_index;
        let mut child_index = 2 * current_index + 1;
        while (child_index as usize) < self.buffer.len() {
            if (child_index as usize) + 1 < self.buffer.len()
                && cost_greater_than(&c[self.buffer[child_index as usize]], &c[self.buffer[child_index as usize + 1]])
            {
                child_index += 1;
            }
            if cost_greater_than(&c[self.buffer[child_index as usize]], &c[value]) {
                break;
            }
            self.buffer[current_index as usize] = self.buffer[child_index as usize];
            c[self.buffer[current_index as usize]].traversable_poly_index = current_index;
            current_index = child_index;
            child_index = 2 * current_index + 1;
        }
        if current_index != p_index {
            self.buffer[current_index as usize] = value;
            c[value].traversable_poly_index = current_index;
            true
        } else {
            false
        }
    }
}

/// `NavMeshQueries3D::PathQuerySlot` (traversable_polys heap + path_corridor).
struct QuerySlot {
    traversable_polys: Heap,
    path_corridor: Vec<NavigationPoly>,
}

/// The built iteration (`NavMapIteration3D`).
#[derive(Default)]
struct Iteration {
    /// region polygons first (ids 0..), then one polygon per link.
    polygons: Vec<Polygon>,
    region_polygon_count: usize,
    region_bounds: Aabb,
    /// `NavRegionIteration3D::internal_connections`, per region polygon.
    internal_connections: Vec<Vec<Connection>>,
    /// `navbases_polygons_external_connections[region]`, per region polygon.
    external_region: Vec<Vec<Connection>>,
    /// `navbases_polygons_external_connections[link][0]`, per link.
    external_link: Vec<Vec<Connection>>,
    map_up: Vec3,
    // iteration copies of the owners' state
    link_state: Vec<NavLink>,
}

/// One navigation map with a single region (identity transform, layers 1, enter cost 0, travel cost 1) and links.
pub struct NavMap {
    settings: NavMapSettings,
    merge_rasterizer_cell_size: Vec3,
    region: Option<NavMeshData>,
    links: Vec<NavLink>,
    dirty: bool,
    /// only links' `enabled` changed: the connections stay, the iteration's link snapshot is refreshed
    links_dirty: bool,
    /// box culling in the link connection build (off only in the test that checks it against the full scan)
    cull_links: bool,
    iteration_id: u32,
    iteration: Iteration,
    slots: Mutex<Vec<QuerySlot>>,
}

impl NavMap {
    /// `NavigationServer3D::map_create` + defaults of `NavMap3D` (nav_map_3d.h).
    pub fn new() -> Self {
        let settings = NavMapSettings {
            up: v3(0.0, 1.0, 0.0),
            cell_size: NAV_MESH_CELL_SIZE,
            cell_height: NAV_MESH_CELL_HEIGHT,
            merge_rasterizer_cell_scale: 0.1,
            use_edge_connections: true,
            edge_connection_margin: EDGE_CONNECTION_MARGIN,
            link_connection_radius: LINK_CONNECTION_RADIUS,
        };
        NavMap {
            // `Vector3 merge_rasterizer_cell_size = Vector3(cell_size, cell_height, cell_size)`
            merge_rasterizer_cell_size: v3(settings.cell_size, settings.cell_height, settings.cell_size),
            settings,
            region: None,
            links: Vec::new(),
            dirty: true,
            links_dirty: false,
            cull_links: std::env::var("CW_NAV_NOCULL").is_err(), // TEMP-CMDLOG
            iteration_id: 0,
            iteration: Iteration::default(),
            slots: Mutex::new(Vec::new()),
        }
    }

    pub fn settings(&self) -> &NavMapSettings {
        &self.settings
    }

    fn update_merge_rasterizer_cell_dimensions(&mut self) {
        let s = &self.settings;
        self.merge_rasterizer_cell_size = v3(
            s.cell_size * s.merge_rasterizer_cell_scale,
            s.cell_height * s.merge_rasterizer_cell_scale,
            s.cell_size * s.merge_rasterizer_cell_scale,
        );
    }

    /// `NavMap3D::set_cell_size`.
    pub fn set_cell_size(&mut self, cell_size: f32) {
        if self.settings.cell_size == cell_size {
            return;
        }
        // MAX(a, b) = a > b ? a : b
        self.settings.cell_size = if cell_size > NAV_MESH_CELL_SIZE_MIN { cell_size } else { NAV_MESH_CELL_SIZE_MIN };
        self.update_merge_rasterizer_cell_dimensions();
        self.dirty = true;
    }

    /// `NavMap3D::set_cell_height`.
    pub fn set_cell_height(&mut self, cell_height: f32) {
        if self.settings.cell_height == cell_height {
            return;
        }
        self.settings.cell_height = if cell_height > NAV_MESH_CELL_SIZE_MIN { cell_height } else { NAV_MESH_CELL_SIZE_MIN };
        self.update_merge_rasterizer_cell_dimensions();
        self.dirty = true;
    }

    /// `NavMap3D::set_use_edge_connections`.
    pub fn set_use_edge_connections(&mut self, enabled: bool) {
        if self.settings.use_edge_connections != enabled {
            self.settings.use_edge_connections = enabled;
            self.dirty = true;
        }
    }

    /// `NavRegion3D::set_navigation_mesh`: the one region's mesh.
    pub fn region_set_navigation_mesh(&mut self, mesh: NavMeshData) {
        self.region = Some(mesh);
        self.dirty = true;
    }

    /// `NavigationServer3D::link_create` + `link_set_map`.
    pub fn link_create(&mut self, link: NavLink) -> LinkId {
        self.links.push(link);
        self.dirty = true;
        LinkId(self.links.len() - 1)
    }

    /// `link_set_enabled`. Takes effect on the next [`NavMap::sync`], like the link iteration snapshot. A link's
    /// connections don't depend on `enabled` (queries read it from the snapshot), so this only refreshes the snapshot
    /// instead of rebuilding the iteration: same query answers, no O(links x polygons) rebuild per change.
    pub fn link_set_enabled(&mut self, id: LinkId, enabled: bool) {
        if self.links[id.0].enabled != enabled {
            self.links[id.0].enabled = enabled;
            self.links_dirty = true;
        }
    }

    /// Remove every link (`FreeRid` on each link, as `BotNav.BuildJumpLinks` does first).
    pub fn links_clear(&mut self) {
        if !self.links.is_empty() {
            self.links.clear();
            self.dirty = true;
        }
    }

    /// `NavMap3D::get_iteration_id` > 0: queries answer only once an iteration was synced.
    pub fn is_ready(&self) -> bool {
        self.iteration_id > 0
    }

    /// `NavMap3D::sync`: rebuild the iteration if anything changed (`_build_iteration` + `_sync_iteration`).
    pub fn sync(&mut self) {
        if !self.dirty {
            if self.links_dirty {
                self.links_dirty = false;
                self.iteration.link_state.clone_from(&self.links);
                self.iteration_id = self.iteration_id % u32::MAX + 1;
                self.slots.lock().unwrap().clear();
            }
            return;
        }
        self.dirty = false;
        self.links_dirty = false;
        let mut it = Iteration { map_up: self.settings.up, ..Default::default() };
        self.build_region_iteration(&mut it);
        self.build_navlink_connections(&mut it);
        self.iteration = it;
        self.iteration_id = self.iteration_id % u32::MAX + 1;
        self.slots.lock().unwrap().clear(); // slot arrays are sized per iteration (`_build_update_map_iteration`)
    }

    /// `NavRegionBuilder3D::_build_step_process_navmesh_data` + `_build_step_find_edge_connection_pairs` +
    /// `_build_step_merge_edge_connection_pairs`; the map builder's pair steps add nothing for a single region
    /// (see module doc).
    fn build_region_iteration(&self, it: &mut Iteration) {
        let region_transform = Transform3D::IDENTITY;
        let Some(data) = &self.region else { return };
        if data.vertices.is_empty() || data.polygons.is_empty() {
            return;
        }
        let vertex_count = data.vertices.len() as i32;
        let mut polygons: Vec<Polygon> = (0..data.polygons.len())
            .map(|_| Polygon { id: u32::MAX, owner: Owner::Region, vertices: Vec::new() })
            .collect();
        let mut bounds = Aabb::default();
        let mut first_vertex = true;
        for (i, polygon) in polygons.iter_mut().enumerate() {
            polygon.id = i as u32;
            let indices = &data.polygons[i];
            if indices.len() < 3 {
                continue;
            }
            let mut polygon_valid = true;
            polygon.vertices = vec![Vec3::ZERO; indices.len()];
            for (j, &vertex_index) in indices.iter().enumerate() {
                if vertex_index < 0 || vertex_index >= vertex_count {
                    polygon_valid = false;
                    break;
                }
                let point_position = region_transform.xform(data.vertices[vertex_index as usize]);
                polygon.vertices[j] = point_position;
                if first_vertex {
                    first_vertex = false;
                    bounds.position = point_position;
                } else {
                    bounds.expand_to(point_position);
                }
            }
            if !polygon_valid {
                polygon.vertices.clear();
                break; // ERR_FAIL_COND_MSG: "Corrupted navigation mesh set on region."
            }
        }

        // _build_step_find_edge_connection_pairs: HashMap<EdgeKey, EdgeConnectionPair> iterates in insertion order.
        struct Pair {
            connections: [Connection; 2],
            size: i32,
        }
        let cell = self.merge_rasterizer_cell_size;
        let mut pair_index: HashMap<(u64, u64), usize> = HashMap::new();
        let mut pairs: Vec<Pair> = Vec::new();
        let blank = Connection { poly: 0, edge: -1, pathway_start: Vec3::ZERO, pathway_end: Vec3::ZERO };
        for (pi, poly) in polygons.iter().enumerate() {
            let n = poly.vertices.len();
            for p in 0..n {
                let next_point = (p + 1) % n;
                let ek = edge_key(get_point_key(poly.vertices[p], cell), get_point_key(poly.vertices[next_point], cell));
                let idx = *pair_index.entry(ek).or_insert_with(|| {
                    pairs.push(Pair { connections: [blank; 2], size: 0 });
                    pairs.len() - 1
                });
                let pair = &mut pairs[idx];
                if pair.size < 2 {
                    pair.connections[pair.size as usize] = Connection {
                        poly: pi,
                        edge: p as i32,
                        pathway_start: poly.vertices[p],
                        pathway_end: poly.vertices[next_point],
                    };
                    pair.size += 1;
                }
                // else: "The edge is already connected with another edge, skip."
            }
        }

        // _build_step_merge_edge_connection_pairs
        let mut internal: Vec<Vec<Connection>> = vec![Vec::new(); polygons.len()];
        for pair in &pairs {
            if pair.size == 2 {
                let c1 = pair.connections[0];
                let c2 = pair.connections[1];
                internal[c1.poly].push(c2);
                internal[c2.poly].push(c1);
            }
        }

        it.region_polygon_count = polygons.len();
        it.region_bounds = bounds;
        it.external_region = vec![Vec::new(); polygons.len()];
        it.internal_connections = internal;
        it.polygons = polygons;
    }

    /// `NavMapBuilder3D::_build_step_navlink_connections`.
    fn build_navlink_connections(&self, it: &mut Iteration) {
        it.link_state = self.links.clone();
        it.external_link = vec![Vec::new(); self.links.len()];
        let link_connection_radius = self.settings.link_connection_radius;
        let link_connection_radius_sqr = link_connection_radius * link_connection_radius;
        let region_count = it.region_polygon_count;
        let has_region = region_count > 0;
        let region_bounds = it.region_bounds.grow(link_connection_radius);
        // Candidate polygons per XZ cell: each polygon is listed (in index order) in every cell its box, grown by the
        // connection radius plus a slack far above f32 rounding, touches. A polygon missing from a point's cell is
        // farther than the radius, so it can't beat the starting best below: the picks equal the full scan's.
        const SLACK: f32 = 0.01;
        let reach = link_connection_radius + SLACK;
        let cell = (link_connection_radius * 2.0).max(2.0);
        let ckey = |x: f32, z: f32| ((x / cell).floor() as i32, (z / cell).floor() as i32);
        let mut grid: HashMap<(i32, i32), Vec<u32>> = HashMap::new();
        if self.cull_links {
            for (pi, p) in it.polygons[..region_count].iter().enumerate() {
                if p.vertices.is_empty() {
                    continue;
                }
                let (mut lx, mut lz, mut hx, mut hz) = (f32::MAX, f32::MAX, f32::MIN, f32::MIN);
                for q in &p.vertices {
                    lx = lx.min(q.x); lz = lz.min(q.z); hx = hx.max(q.x); hz = hz.max(q.z);
                }
                let (c0, c1) = (ckey(lx - reach, lz - reach), ckey(hx + reach, hz + reach));
                for cx in c0.0..=c1.0 {
                    for cz in c0.1..=c1.1 {
                        grid.entry((cx, cz)).or_default().push(pi as u32);
                    }
                }
            }
        }
        let all: Vec<u32> = if self.cull_links { Vec::new() } else { (0..region_count as u32).collect() };
        let candidates = |p: Vec3| -> &[u32] {
            if !self.cull_links {
                return &all;
            }
            grid.get(&ckey(p.x, p.z)).map(|v| v.as_slice()).unwrap_or(&[])
        };
        // `closest_*` searches keep the first polygon (lowest index) of equal distance, as the full scan does
        let closest = |polygons: &[Polygon], cands: &[u32], target: Vec3| {
            let mut best_poly: Option<usize> = None;
            let mut best_sqr = link_connection_radius_sqr;
            let mut best_point = Vec3::ZERO;
            for &pi in cands {
                let pi = pi as usize;
                let polyon = &polygons[pi];
                for point_id in 2..polyon.vertices.len() {
                    let (a, b, c) = (polyon.vertices[0], polyon.vertices[point_id - 1], polyon.vertices[point_id]);
                    let point = face_closest_point_to(a, b, c, target);
                    let sqr_dist = point.distance_squared_to(target);
                    if sqr_dist < best_sqr {
                        best_sqr = sqr_dist;
                        best_point = point;
                        best_poly = Some(pi);
                    }
                }
            }
            (best_poly, best_point)
        };

        for (link_index, link) in self.links.iter().enumerate() {
            let link_poly_index = it.polygons.len();
            it.polygons.push(Polygon { id: 0, owner: Owner::Link(link_index), vertices: Vec::new() });

            let link_start_pos = link.start_position;
            let link_end_pos = link.end_position;

            let (mut closest_start_polygon, mut closest_start_point) = (None, Vec3::ZERO);
            let (mut closest_end_polygon, mut closest_end_point) = (None, Vec3::ZERO);
            if has_region && (region_bounds.has_point(link_start_pos) || region_bounds.has_point(link_end_pos)) {
                // the C++ tracks start and end in one loop; they are independent minimums
                (closest_start_polygon, closest_start_point) = closest(&it.polygons, candidates(link_start_pos), link_start_pos);
                (closest_end_polygon, closest_end_point) = closest(&it.polygons, candidates(link_end_pos), link_end_pos);
            }

            // If we have both a start and end point, then create a synthetic polygon to route through.
            if let (Some(sp), Some(ep)) = (closest_start_polygon, closest_end_polygon) {
                let verts = vec![closest_start_point, closest_start_point, closest_end_point, closest_end_point];
                it.polygons[link_poly_index].vertices = verts.clone();

                // Setup connections to go forward in the link.
                it.external_region[sp].push(Connection {
                    poly: link_poly_index,
                    edge: -1,
                    pathway_start: verts[0],
                    pathway_end: verts[1],
                });
                it.external_link[link_index].push(Connection {
                    poly: ep,
                    edge: -1,
                    pathway_start: verts[2],
                    pathway_end: verts[3],
                });

                // If the link is bi-directional, create connections from the end to the start.
                if link.bidirectional {
                    it.external_region[ep].push(Connection {
                        poly: link_poly_index,
                        edge: -1,
                        pathway_start: verts[2],
                        pathway_end: verts[3],
                    });
                    it.external_link[link_index].push(Connection {
                        poly: sp,
                        edge: -1,
                        pathway_start: verts[0],
                        pathway_end: verts[1],
                    });
                }
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // queries

    /// `NavigationServer3D::map_get_closest_point` (NavMap3D::get_closest_point ->
    /// `NavMeshQueries3D::map_iteration_get_closest_point`): `Vector3()` while the map has no iteration.
    pub fn map_get_closest_point(&self, point: Vec3) -> Vec3 {
        if self.iteration_id == 0 {
            return Vec3::ZERO;
        }
        self.map_iteration_get_closest_point_info(point).0
    }

    /// `NavigationServer3D::map_get_closest_point_normal`.
    pub fn map_get_closest_point_normal(&self, point: Vec3) -> Vec3 {
        if self.iteration_id == 0 {
            return Vec3::ZERO;
        }
        self.map_iteration_get_closest_point_info(point).1
    }

    /// `NavMeshQueries3D::map_iteration_get_closest_point_info` (point, normal) over the region polygons.
    fn map_iteration_get_closest_point_info(&self, p_point: Vec3) -> (Vec3, Vec3) {
        let it = &self.iteration;
        let mut result_point = Vec3::ZERO;
        let mut result_normal = Vec3::ZERO;
        let mut closest_point_distance_squared = FLT_MAX;

        for polygon in &it.polygons[..it.region_polygon_count] {
            let pv = &polygon.vertices;
            let plane_normal = (pv[1] - pv[0]).cross(pv[2] - pv[0]);
            let mut closest_on_polygon = Vec3::ZERO;
            let mut closest = FLT_MAX;
            let mut inside = true;
            let mut previous = pv[pv.len() - 1];
            for point_id in 0..pv.len() {
                let edge = pv[point_id] - previous;
                let to_point = p_point - previous;
                let edge_to_point_pormal = edge.cross(to_point);
                let clockwise = edge_to_point_pormal.dot(plane_normal) > 0.0;
                // If we are not clockwise, the point will never be inside the polygon and so the closest point will be on an edge.
                if !clockwise {
                    inside = false;
                    let point_projected_on_edge = edge.dot(to_point);
                    let edge_square = edge.length_squared();

                    if point_projected_on_edge > edge_square {
                        let distance = pv[point_id].distance_squared_to(p_point);
                        if distance < closest {
                            closest_on_polygon = pv[point_id];
                            closest = distance;
                        }
                    } else if point_projected_on_edge < 0.0 {
                        let distance = previous.distance_squared_to(p_point);
                        if distance < closest {
                            closest_on_polygon = previous;
                            closest = distance;
                        }
                    } else {
                        // If we project on this edge, this will be the closest point.
                        let percent = point_projected_on_edge / edge_square;
                        closest_on_polygon = previous + percent * edge;
                        break;
                    }
                }
                previous = pv[point_id];
            }

            if inside {
                let plane_normalized = plane_normal.normalized();
                let distance = plane_normalized.dot(p_point - pv[0]);
                let distance_squared = distance * distance;
                if distance_squared < closest_point_distance_squared {
                    closest_point_distance_squared = distance_squared;
                    result_point = p_point - plane_normalized * distance;
                    result_normal = plane_normalized;
                    if distance.abs() < 0.00001f32 {
                        break; // Math::is_zero_approx
                    }
                }
            } else {
                let distance = closest_on_polygon.distance_squared_to(p_point);
                if distance < closest_point_distance_squared {
                    closest_point_distance_squared = distance;
                    result_point = closest_on_polygon;
                    result_normal = plane_normal.normalized();
                }
            }
        }
        (result_point, result_normal)
    }

    /// `NavigationServer3D::map_get_path(map, origin, destination, optimize, navigation_layers = 1)`:
    /// A* with corridor funnel (`optimize`) or edge-centered post-processing; empty if the map has no path.
    pub fn map_get_path(&self, origin: Vec3, destination: Vec3, optimize: bool) -> Vec<Vec3> {
        self.map_get_path_layers(origin, destination, optimize, 1)
    }

    pub fn map_get_path_layers(&self, origin: Vec3, destination: Vec3, optimize: bool, navigation_layers: u32) -> Vec<Vec3> {
        let mode = if optimize { PostProcessing::CorridorFunnel } else { PostProcessing::EdgeCentered };
        self.query_path(origin, destination, navigation_layers, mode).points
    }

    /// `NavMap3D::query_path` + `NavMeshQueries3D::query_task_map_iteration_get_path` with the default query
    /// parameters (`path_search_max_polygons` 4096, nothing else limited).
    pub fn query_path(&self, start: Vec3, target: Vec3, navigation_layers: u32, mode: PostProcessing) -> PathResult {
        let mut result = PathResult::default();
        if self.iteration_id == 0 {
            return result;
        }
        let it = &self.iteration;
        let mut slot = match self.slots.lock().unwrap().pop() {
            Some(s) => s,
            None => QuerySlot {
                traversable_polys: Heap::default(),
                path_corridor: vec![NavigationPoly::new(); it.polygons.len()],
            },
        };
        let mut task = Task {
            start_position: start,
            target_position: target,
            navigation_layers,
            map_up: it.map_up,
            begin_position: Vec3::ZERO,
            end_position: Vec3::ZERO,
            begin_polygon: None,
            end_polygon: None,
            least_cost_id: 0,
            path_points: Vec::new(),
            path_length: 0.0,
            path_search_max_polygons: PATH_SEARCH_MAX_POLYGONS,
            path_search_max_distance: 0.0,
        };
        self.query_task_map_iteration_get_path(&mut task, &mut slot, mode);
        self.slots.lock().unwrap().push(slot);
        result.points = task.path_points;
        result.length = task.path_length;
        result
    }

    fn owner_enabled(&self, o: Owner) -> bool {
        match o {
            Owner::Region => true,
            Owner::Link(i) => self.iteration.link_state[i].enabled,
        }
    }
    fn owner_layers(&self, o: Owner) -> u32 {
        match o {
            Owner::Region => 1,
            Owner::Link(i) => self.iteration.link_state[i].navigation_layers,
        }
    }
    fn owner_travel_cost(&self, o: Owner) -> f32 {
        match o {
            Owner::Region => 1.0,
            Owner::Link(i) => self.iteration.link_state[i].travel_cost,
        }
    }
    fn owner_enter_cost(&self, o: Owner) -> f32 {
        match o {
            Owner::Region => 0.0,
            Owner::Link(i) => self.iteration.link_state[i].enter_cost,
        }
    }

    /// `_query_task_is_connection_owner_usable` (no region include/exclude filters).
    fn owner_usable(&self, task: &Task, o: Owner) -> bool {
        if !self.owner_enabled(o) {
            return false;
        }
        if task.navigation_layers & self.owner_layers(o) == 0 {
            return false;
        }
        true
    }

    /// `query_task_map_iteration_get_path`.
    fn query_task_map_iteration_get_path(&self, task: &mut Task, slot: &mut QuerySlot, mode: PostProcessing) {
        task.path_points.clear();

        self.query_task_find_start_end_positions(task);

        // Check for trivial cases.
        let (Some(begin), Some(end)) = (task.begin_polygon, task.end_polygon) else {
            return;
        };
        if begin == end {
            task.path_points.clear();
            task.path_points.push(task.begin_position);
            task.path_points.push(task.end_position);
            self.process_path_result_limits(task);
            return;
        }

        let finished = self.query_task_build_path_corridor(task, slot);
        if finished {
            self.process_path_result_limits(task);
            return;
        }

        // Post-Process path.
        match mode {
            PostProcessing::CorridorFunnel => self.post_process_corridorfunnel(task, slot),
            PostProcessing::EdgeCentered => self.post_process_edgecentered(task, slot),
            PostProcessing::None => self.post_process_nopostprocessing(task, slot),
        }

        task.path_points.reverse();

        self.process_path_result_limits(task);
    }

    /// `_query_task_find_start_end_positions`.
    fn query_task_find_start_end_positions(&self, task: &mut Task) {
        let it = &self.iteration;
        let mut begin_d = FLT_MAX;
        let mut end_d = FLT_MAX;
        if !self.owner_usable(task, Owner::Region) {
            return;
        }
        for pi in 0..it.region_polygon_count {
            let p = &it.polygons[pi];
            // Only consider the polygon if it in a region with compatible layers.
            if task.navigation_layers & self.owner_layers(p.owner) == 0 {
                continue;
            }
            for point_id in 2..p.vertices.len() {
                let (a, b, c) = (p.vertices[0], p.vertices[point_id - 1], p.vertices[point_id]);
                let mut point = face_closest_point_to(a, b, c, task.start_position);
                let mut distance_to_point = point.distance_to(task.start_position);
                if distance_to_point < begin_d {
                    begin_d = distance_to_point;
                    task.begin_polygon = Some(pi);
                    task.begin_position = point;
                }
                point = face_closest_point_to(a, b, c, task.target_position);
                distance_to_point = point.distance_to(task.target_position);
                if distance_to_point < end_d {
                    end_d = distance_to_point;
                    task.end_polygon = Some(pi);
                    task.end_position = point;
                }
            }
        }
    }

    /// `_query_task_search_polygon_connections`.
    #[allow(clippy::too_many_arguments)]
    fn search_polygon_connections(
        &self,
        task: &Task,
        slot: &mut QuerySlot,
        connection: &Connection,
        least_cost_id: usize,
        least_poly_owner: Owner,
        least_entry: Vec3,
        least_traveled: f32,
        poly_enter_cost: f32,
        end_point: Vec3,
    ) {
        let it = &self.iteration;
        let connection_owner = it.polygons[connection.poly].owner;
        if !self.owner_usable(task, connection_owner) {
            return;
        }
        let poly_travel_cost = self.owner_travel_cost(least_poly_owner);

        let new_entry = closest_point_to_segment(least_entry, connection.pathway_start, connection.pathway_end);
        let new_traveled_distance = least_entry.distance_to(new_entry) * poly_travel_cost + poly_enter_cost + least_traveled;

        // Check if the neighbor polygon has already been processed.
        let nid = connection.poly;
        if new_traveled_distance < slot.path_corridor[nid].traveled_distance {
            // Add the polygon to the heap of polygons to traverse next.
            let owner_travel_cost = self.owner_travel_cost(connection_owner);
            let n = &mut slot.path_corridor[nid];
            n.back_navigation_poly_id = least_cost_id as i32;
            n.back_navigation_edge = connection.edge;
            n.back_navigation_edge_pathway_start = connection.pathway_start;
            n.back_navigation_edge_pathway_end = connection.pathway_end;
            n.traveled_distance = new_traveled_distance;
            n.distance_to_destination = new_entry.distance_to(end_point) * owner_travel_cost;
            n.entry = new_entry;

            let idx = n.traversable_poly_index;
            if idx != INVALID_INDEX {
                slot.traversable_polys.shift(&mut slot.path_corridor, idx);
            } else {
                n.poly = Some(connection.poly);
                slot.traversable_polys.push(&mut slot.path_corridor, nid);
            }
        }
    }

    /// `_query_task_build_path_corridor`. Returns true when the task is finished (status QUERY_FINISHED).
    fn query_task_build_path_corridor(&self, task: &mut Task, slot: &mut QuerySlot) -> bool {
        let it = &self.iteration;
        let p_target_position = task.target_position;
        let begin_poly = task.begin_polygon.unwrap();
        let mut end_poly = task.end_polygon.unwrap();
        let begin_point = task.begin_position;
        let mut end_point = task.end_position;

        // Heap of polygons to travel next.
        slot.traversable_polys.clear(&mut slot.path_corridor);
        for polygon in slot.path_corridor.iter_mut() {
            polygon.reset();
        }

        // Initialize the matching navigation polygon.
        {
            let b = &mut slot.path_corridor[begin_poly];
            b.poly = Some(begin_poly);
            b.entry = begin_point;
            b.back_navigation_edge_pathway_start = begin_point;
            b.back_navigation_edge_pathway_end = begin_point;
            b.traveled_distance = 0.0;
        }

        // This is an implementation of the A* algorithm.
        let mut least_cost_id = begin_poly;
        let mut found_route = false;

        let mut reachable_end: Option<usize> = None;
        let mut distance_to_reachable_end = FLT_MAX;
        let mut is_reachable = true;
        let mut poly_enter_cost = 0.0f32;

        // True if we reached the max polygon search count or distance from the begin position.
        let mut path_search_max_reached = false;

        let path_search_max_distance_sqr = task.path_search_max_distance * task.path_search_max_distance;
        let has_path_search_max_distance = path_search_max_distance_sqr > 0.0;

        let mut processed_polygon_count = 0;
        let has_path_search_max_polygons = task.path_search_max_polygons > 0;

        let has_path_search_max = task.path_search_max_polygons > 0 || path_search_max_distance_sqr > 0.0;

        loop {
            // `const NavigationPoly &least_cost_poly = navigation_polys[least_cost_id];`
            let least_cost_poly_poly = slot.path_corridor[least_cost_id].poly.unwrap();
            let least_entry = slot.path_corridor[least_cost_id].entry;
            let least_traveled = slot.path_corridor[least_cost_id].traveled_distance;
            let least_poly = &it.polygons[least_cost_poly_poly];
            let least_cost_navbase = least_poly.owner;

            processed_polygon_count += 1;

            let navbase_local_polygon_id = least_poly.id as usize;
            // region: internal connections (the vector is empty for links)
            if least_cost_navbase == Owner::Region && !it.internal_connections.is_empty() {
                for connection in &it.internal_connections[navbase_local_polygon_id] {
                    self.search_polygon_connections(
                        task, slot, connection, least_cost_id, least_cost_navbase, least_entry, least_traveled,
                        poly_enter_cost, end_point,
                    );
                }
            }

            // Search region external navmesh polygon connections, aka connections to other regions created by outline edge merge or links.
            let external: &[Connection] = match least_cost_navbase {
                Owner::Region => &it.external_region[navbase_local_polygon_id],
                Owner::Link(l) => &it.external_link[l],
            };
            for connection in external {
                self.search_polygon_connections(
                    task, slot, connection, least_cost_id, least_cost_navbase, least_entry, least_traveled,
                    poly_enter_cost, end_point,
                );
            }

            if has_path_search_max && !path_search_max_reached {
                if has_path_search_max_polygons && processed_polygon_count >= task.path_search_max_polygons {
                    path_search_max_reached = true;
                    slot.traversable_polys.clear(&mut slot.path_corridor);
                } else if has_path_search_max_distance
                    && begin_point.distance_squared_to(least_entry) > path_search_max_distance_sqr
                {
                    path_search_max_reached = true;
                    slot.traversable_polys.clear(&mut slot.path_corridor);
                }
            }

            poly_enter_cost = 0.0;
            // When the heap of traversable polygons is empty at this point it means the end polygon is
            // unreachable.
            if slot.traversable_polys.is_empty() {
                // Thus use the further reachable polygon
                if !is_reachable {
                    break; // ERR_BREAK_MSG: "It's not expect to not find the most reachable polygons"
                }
                is_reachable = false;
                let Some(re) = reachable_end else {
                    // The path is not found and there is not a way out.
                    break;
                };

                // Set as end point the furthest reachable point.
                end_poly = re;
                let mut end_d = FLT_MAX;

                let ev = &it.polygons[end_poly].vertices;
                for point_id in 2..ev.len() {
                    let spoint = face_closest_point_to(ev[0], ev[point_id - 1], ev[point_id], p_target_position);
                    let dpoint = spoint.distance_squared_to(p_target_position);
                    if dpoint < end_d {
                        end_point = spoint;
                        end_d = dpoint;
                    }
                }

                // Search all faces of start polygon as well.
                let mut closest_point_on_start_poly = false;

                let bv = &it.polygons[begin_poly].vertices;
                for point_id in 2..bv.len() {
                    let spoint = face_closest_point_to(bv[0], bv[point_id - 1], bv[point_id], p_target_position);
                    let dpoint = spoint.distance_squared_to(p_target_position);
                    if dpoint < end_d {
                        end_point = spoint;
                        end_d = dpoint;
                        closest_point_on_start_poly = true;
                    }
                }

                if closest_point_on_start_poly {
                    // No point to run PostProcessing when start and end convex polygon is the same.
                    task.path_points.clear();
                    task.path_points.push(begin_point);
                    task.path_points.push(end_point);
                    return true;
                }

                for nav_poly in slot.path_corridor.iter_mut() {
                    nav_poly.poly = None;
                    nav_poly.traveled_distance = FLT_MAX;
                }
                slot.path_corridor[begin_poly].poly = Some(begin_poly);
                slot.path_corridor[begin_poly].traveled_distance = 0.0;
                least_cost_id = begin_poly;
                reachable_end = None;
            } else {
                // Pop the polygon with the lowest travel cost from the heap of traversable polygons.
                let popped = slot.traversable_polys.pop(&mut slot.path_corridor);
                let popped_poly = slot.path_corridor[popped].poly.unwrap();
                let prev_least_cost_owner = least_cost_navbase;
                least_cost_id = popped_poly;

                // Store the farthest reachable end polygon in case our goal is not reachable.
                if is_reachable {
                    let distance = slot.path_corridor[least_cost_id].entry.distance_squared_to(p_target_position);
                    if distance_to_reachable_end > distance {
                        distance_to_reachable_end = distance;
                        reachable_end = slot.path_corridor[least_cost_id].poly;
                    }
                }

                // Check if we reached the end
                if slot.path_corridor[least_cost_id].poly == Some(end_poly) {
                    found_route = true;
                    break;
                }

                if it.polygons[slot.path_corridor[least_cost_id].poly.unwrap()].owner != prev_least_cost_owner {
                    poly_enter_cost = self.owner_enter_cost(prev_least_cost_owner);
                }
            }
        }

        // We did not find a route but we have both a start polygon and an end polygon at this point.
        // Usually this happens because there was not a single external or internal connected edge, e.g. our start polygon is an isolated, single convex polygon.
        if !found_route {
            let mut end_d = FLT_MAX;
            // Search all faces of the start polygon for the closest point to our target position.
            let bv = &it.polygons[begin_poly].vertices;
            for point_id in 2..bv.len() {
                let spoint = face_closest_point_to(bv[0], bv[point_id - 1], bv[point_id], p_target_position);
                let dpoint = spoint.distance_squared_to(p_target_position);
                if dpoint < end_d {
                    end_point = spoint;
                    end_d = dpoint;
                }
            }
            task.path_points.clear();
            task.path_points.push(begin_point);
            task.path_points.push(end_point);
            true
        } else {
            task.end_position = end_point;
            task.end_polygon = Some(end_poly);
            task.begin_position = begin_point;
            task.begin_polygon = Some(begin_poly);
            task.least_cost_id = least_cost_id;
            false
        }
    }

    /// `_query_task_process_path_result_limits` for the unrestricted case (`path_return_max_length` and
    /// `path_return_max_radius` are 0 in `map_get_path`): the path length only.
    fn process_path_result_limits(&self, task: &mut Task) {
        if task.path_points.len() < 2 {
            return;
        }
        // _calculate_path_length
        let mut path_length = 0.0f32;
        for i in 0..task.path_points.len() - 1 {
            let edge_length = task.path_points[i].distance_to(task.path_points[i + 1]);
            path_length += edge_length;
        }
        task.path_length = path_length;
    }

    /// `_query_task_post_process_corridorfunnel`.
    fn post_process_corridorfunnel(&self, task: &mut Task, slot: &mut QuerySlot) {
        let end_point = task.end_position;
        let begin_point = task.begin_position;
        let least_cost_id = task.least_cost_id;
        let p_map_up = task.map_up;
        let nav = &slot.path_corridor;

        // THREE_POINTS_CROSS_PRODUCT(a, b, c) = (c - a).cross(b - a)
        let tpcp = |a: Vec3, b: Vec3, c: Vec3| (c - a).cross(b - a);

        // Set the apex poly/point to the end point
        let mut apex_poly = least_cost_id;

        let back_edge_closest_point = closest_point_to_segment(
            end_point,
            nav[apex_poly].back_navigation_edge_pathway_start,
            nav[apex_poly].back_navigation_edge_pathway_end,
        );
        if end_point.is_equal_approx(back_edge_closest_point) {
            // The end point is basically on top of the last crossed edge, funneling around the corners would at best do nothing.
            // At worst it would add an unwanted path point before the last point due to precision issues so skip to the next polygon.
            if nav[apex_poly].back_navigation_poly_id != -1 {
                apex_poly = nav[apex_poly].back_navigation_poly_id as usize;
            }
        }

        let mut apex_point = end_point;

        let mut left_poly = apex_poly;
        let mut left_portal = apex_point;
        let mut right_poly = apex_poly;
        let mut right_portal = apex_point;

        let mut p: Option<usize> = Some(apex_poly);

        task.path_points.push(end_point);

        while let Some(pi) = p {
            // Set left and right points of the pathway between polygons.
            let mut left = nav[pi].back_navigation_edge_pathway_start;
            let mut right = nav[pi].back_navigation_edge_pathway_end;
            if tpcp(apex_point, left, right).dot(p_map_up) < 0.0 {
                std::mem::swap(&mut left, &mut right);
            }

            let mut skip = false;
            let mut pi = pi;
            if tpcp(apex_point, left_portal, left).dot(p_map_up) >= 0.0 {
                // process
                if left_portal == apex_point || tpcp(apex_point, left, right_portal).dot(p_map_up) > 0.0 {
                    left_poly = pi;
                    left_portal = left;
                } else {
                    clip_path(task, nav, apex_poly, right_portal, right_poly);

                    apex_point = right_portal;
                    pi = right_poly;
                    left_poly = pi;
                    apex_poly = pi;
                    left_portal = apex_point;
                    right_portal = apex_point;

                    task.path_points.push(apex_point);
                    skip = true;
                }
            }

            if !skip && tpcp(apex_point, right_portal, right).dot(p_map_up) <= 0.0 {
                // process
                if right_portal == apex_point || tpcp(apex_point, right, left_portal).dot(p_map_up) < 0.0 {
                    right_poly = pi;
                    right_portal = right;
                } else {
                    clip_path(task, nav, apex_poly, left_portal, left_poly);

                    apex_point = left_portal;
                    pi = left_poly;
                    right_poly = pi;
                    apex_poly = pi;
                    right_portal = apex_point;
                    left_portal = apex_point;

                    task.path_points.push(apex_point);
                }
            }

            // Go to the previous polygon.
            if nav[pi].back_navigation_poly_id != -1 {
                p = Some(nav[pi].back_navigation_poly_id as usize);
            } else {
                // The end
                p = None;
            }
        }

        // If the last point is not the begin point, add it to the list.
        if task.path_points[task.path_points.len() - 1] != begin_point {
            task.path_points.push(begin_point);
        }
    }

    /// `_query_task_post_process_edgecentered`.
    fn post_process_edgecentered(&self, task: &mut Task, slot: &mut QuerySlot) {
        let it = &self.iteration;
        let nav = &slot.path_corridor;
        task.path_points.push(task.end_position);

        // Add mid points
        let mut np_id = task.least_cost_id as i32;
        while np_id != -1 && nav[np_id as usize].back_navigation_poly_id != -1 {
            let n = &nav[np_id as usize];
            let poly = &it.polygons[n.poly.unwrap()];
            if n.back_navigation_edge != -1 {
                let prev = n.back_navigation_edge as usize;
                let prev_n = (n.back_navigation_edge as usize + 1) % poly.vertices.len();
                let point = (poly.vertices[prev] + poly.vertices[prev_n]) * 0.5;
                task.path_points.push(point);
            } else {
                task.path_points.push(n.entry);
            }
            np_id = n.back_navigation_poly_id;
        }
        task.path_points.push(task.begin_position);
    }

    /// `_query_task_post_process_nopostprocessing`.
    fn post_process_nopostprocessing(&self, task: &mut Task, slot: &mut QuerySlot) {
        let nav = &slot.path_corridor;
        task.path_points.push(task.end_position);
        let mut np_id = task.least_cost_id as i32;
        while np_id != -1 && nav[np_id as usize].back_navigation_poly_id != -1 {
            task.path_points.push(nav[np_id as usize].entry);
            np_id = nav[np_id as usize].back_navigation_poly_id;
        }
        task.path_points.push(task.begin_position);
    }
}

impl Default for NavMap {
    fn default() -> Self {
        Self::new()
    }
}

/// `PathPostProcessing` (servers/navigation_3d/navigation_constants_3d.h).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum PostProcessing {
    CorridorFunnel,
    EdgeCentered,
    None,
}

/// `NavMeshQueries3D::NavMeshPathQueryTask3D` (the fields these queries use).
struct Task {
    start_position: Vec3,
    target_position: Vec3,
    navigation_layers: u32,
    map_up: Vec3,
    begin_position: Vec3,
    end_position: Vec3,
    begin_polygon: Option<usize>,
    end_polygon: Option<usize>,
    least_cost_id: usize,
    path_points: Vec<Vec3>,
    path_length: f32,
    path_search_max_polygons: i32,
    path_search_max_distance: f32,
}

/// `_query_task_clip_path`.
fn clip_path(task: &mut Task, nav: &[NavigationPoly], from_poly: usize, to_point: Vec3, to_poly: usize) {
    let from = task.path_points[task.path_points.len() - 1];
    let map_up = task.map_up;

    if from.is_equal_approx(to_point) {
        return;
    }

    let mut cut_plane = Plane::default();
    cut_plane.normal = (from - to_point).cross(map_up);
    if cut_plane.normal == Vec3::ZERO {
        return;
    }
    cut_plane.normal.normalize();
    cut_plane.d = cut_plane.normal.dot(from);

    let mut from_poly = from_poly;
    while from_poly != to_poly {
        let pathway_start = nav[from_poly].back_navigation_edge_pathway_start;
        let pathway_end = nav[from_poly].back_navigation_edge_pathway_end;

        if nav[from_poly].back_navigation_poly_id == -1 {
            return; // ERR_FAIL_COND
        }
        from_poly = nav[from_poly].back_navigation_poly_id as usize;

        if !pathway_start.is_equal_approx(pathway_end) {
            if let Some(inters) = cut_plane.intersects_segment(pathway_start, pathway_end) {
                if !inters.is_equal_approx(to_point)
                    && !inters.is_equal_approx(task.path_points[task.path_points.len() - 1])
                {
                    task.path_points.push(inters);
                }
            }
        }
    }
}

#[cfg(test)]
mod link_sync_tests {
    use super::*;

    /// a bumpy 40 x 40 grid of quads (1 m cells) and 200 links between scattered points, some off the mesh
    fn world() -> (NavMeshData, Vec<NavLink>) {
        let n = 40usize;
        let h = |x: usize, z: usize| ((x * 7 + z * 13) % 5) as f32 * 0.05 + if x >= 20 { 1.5 } else { 0.0 };
        let mut vertices = Vec::new();
        for z in 0..=n { for x in 0..=n { vertices.push(v3(x as f32, h(x, z), z as f32)); } }
        let mut polygons = Vec::new();
        for z in 0..n { for x in 0..n {
            let i = |x: usize, z: usize| (z * (n + 1) + x) as i32;
            polygons.push(vec![i(x, z), i(x, z + 1), i(x + 1, z + 1), i(x + 1, z)]);
        } }
        let mut seed = 12345u32;
        let mut r = || { seed = seed.wrapping_mul(1103515245).wrapping_add(12345); ((seed >> 8) % 4300) as f32 / 100.0 - 1.5 };
        let mut pt = || { let (x, z) = (r(), r()); v3(x, if x >= 20.0 { 1.7 } else { 0.25 }, z) };
        let links = (0..200).map(|k| NavLink {
            start_position: pt(),
            end_position: pt(),
            bidirectional: k % 3 != 0,
            ..Default::default()
        }).collect();
        (NavMeshData { vertices, polygons }, links)
    }

    fn map(cull: bool) -> (NavMap, Vec<LinkId>) {
        let (mesh, links) = world();
        let mut m = NavMap::new();
        m.cull_links = cull;
        m.set_use_edge_connections(false);
        m.region_set_navigation_mesh(mesh);
        let ids = links.into_iter().map(|l| m.link_create(l)).collect();
        m.sync();
        (m, ids)
    }

    fn snapshot(m: &NavMap) -> String {
        let it = &m.iteration;
        format!("{:?}\n{:?}\n{:?}", it.polygons, it.external_region, it.external_link)
    }

    fn paths(m: &NavMap) -> Vec<Vec<Vec3>> {
        let mut out = Vec::new();
        for a in 0..8 { for b in 0..8 {
            let p = v3(a as f32 * 5.0 + 0.5, 1.0, b as f32 * 5.0 + 0.5);
            let q = v3(39.5 - b as f32 * 4.0, 1.0, 39.5 - a as f32 * 3.0);
            out.push(m.map_get_path(p, q, true));
        } }
        out
    }

    #[test]
    fn culled_link_build_matches_full_scan() {
        let (a, _) = map(true);
        let (b, _) = map(false);
        assert!(a.iteration.external_link.iter().filter(|c| !c.is_empty()).count() > 50);
        assert_eq!(snapshot(&a), snapshot(&b));
    }

    #[test]
    fn link_enable_fast_path_matches_rebuild() {
        let (mut a, ids) = map(true);
        let (mut b, _) = map(true);
        let before = a.iteration_id;
        for (k, &id) in ids.iter().enumerate() {
            if k % 2 == 0 { a.link_set_enabled(id, false); b.link_set_enabled(id, false); }
        }
        a.sync();
        b.dirty = true; // the old behaviour: full rebuild
        b.sync();
        assert!(a.iteration_id > before);
        assert_eq!(snapshot(&a), snapshot(&b));
        assert_eq!(format!("{:?}", a.iteration.link_state), format!("{:?}", b.iteration.link_state));
        assert_eq!(paths(&a), paths(&b));
        // and back on
        for &id in &ids { a.link_set_enabled(id, true); }
        a.sync();
        let (c, _) = map(true);
        assert_eq!(paths(&a), paths(&c));
    }
}
