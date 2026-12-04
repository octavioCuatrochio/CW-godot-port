//! The bake: Godot 4.7.2's `NavMeshGenerator3D::generator_bake_from_source_geometry_data`
//! (modules/navigation_3d/3d/nav_mesh_generator_3d.cpp). The `rcConfig` is derived from the `NavigationMesh`
//! settings here, in the same order and with the same casts; the Recast calls themselves run in `cpp/cw_recast.cpp`
//! (vendored Recast 1.6.0). The detail mesh is then converted to the "native" navigation mesh (deduplicated
//! vertices, triangle polygons, winding flipped).

use crate::math::{v3, Aabb, Vec3};
use crate::source_geometry::SourceGeometry;
use std::collections::HashMap;
use std::os::raw::{c_float, c_int, c_uchar, c_uint};

/// `NavigationMesh::SamplePartitionType` (scene/resources/navigation_mesh.h).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum SamplePartitionType {
    Watershed = 0,
    Monotone = 1,
    Layers = 2,
}

/// The `NavigationMesh` bake settings (scene/resources/navigation_mesh.h member defaults; `BotNav.Bake` overrides
/// some, see [`NavMeshSettings::bot_nav`]).
#[derive(Clone, Debug)]
pub struct NavMeshSettings {
    /// `NavigationDefaults3D::NAV_MESH_CELL_SIZE` (servers/navigation_3d/navigation_constants_3d.h).
    pub cell_size: f32,
    /// `NAV_MESH_CELL_HEIGHT`.
    pub cell_height: f32,
    pub border_size: f32,
    pub agent_height: f32,
    pub agent_radius: f32,
    pub agent_max_climb: f32,
    pub agent_max_slope: f32,
    pub region_min_size: f32,
    pub region_merge_size: f32,
    pub edge_max_length: f32,
    pub edge_max_error: f32,
    pub vertices_per_polygon: f32,
    pub detail_sample_distance: f32,
    pub detail_sample_max_error: f32,
    pub partition_type: SamplePartitionType,
    /// `NavigationMesh::collision_mask` (default 0xFFFFFFFF).
    pub collision_mask: u32,
    pub filter_low_hanging_obstacles: bool,
    pub filter_ledge_spans: bool,
    pub filter_walkable_low_height_spans: bool,
    /// `filter_baking_aabb` / `filter_baking_aabb_offset` (default: no volume = unused).
    pub filter_baking_aabb: Aabb,
    pub filter_baking_aabb_offset: Vec3,
}

impl Default for NavMeshSettings {
    /// scene/resources/navigation_mesh.h member initialisers.
    fn default() -> Self {
        NavMeshSettings {
            cell_size: 0.25,
            cell_height: 0.25,
            border_size: 0.0,
            agent_height: 1.5,
            agent_radius: 0.5,
            agent_max_climb: 0.25,
            agent_max_slope: 45.0,
            region_min_size: 2.0,
            region_merge_size: 20.0,
            edge_max_length: 0.0,
            edge_max_error: 1.3,
            vertices_per_polygon: 6.0,
            detail_sample_distance: 6.0,
            detail_sample_max_error: 1.0,
            partition_type: SamplePartitionType::Watershed,
            collision_mask: 0xFFFF_FFFF,
            filter_low_hanging_obstacles: false,
            filter_ledge_spans: false,
            filter_walkable_low_height_spans: false,
            filter_baking_aabb: Aabb::default(),
            filter_baking_aabb_offset: Vec3::ZERO,
        }
    }
}

impl NavMeshSettings {
    /// The `NavigationMesh` that `CW_Godot/src/Port/Bots/BotNav.cs` `Bake` builds, before `CellSize` is known.
    /// `capsule_height` / `capsule_radius` are `CVars.px_capsuleheight` / `px_capsuleradius`; `collision_mask` is
    /// `(uint)PhysicsUtility.physics_layers`. Then call [`NavMeshSettings::bot_nav_cell_size`] with the source
    /// geometry bounds.
    pub fn bot_nav(capsule_height: f32, capsule_radius: f32, collision_mask: u32) -> Self {
        NavMeshSettings {
            collision_mask,
            agent_height: capsule_height,
            agent_radius: capsule_radius + 0.1f32,
            agent_max_climb: 0.45,
            agent_max_slope: 46.0,
            cell_height: 0.1,
            region_min_size: 4.0,
            edge_max_error: 1.3,
            detail_sample_distance: 4.0,
            ..Default::default()
        }
    }

    /// BotNav.Bake: `span = Max(Size.X, Size.Z); cell = Clamp(span / 2500f, 0.2f, 0.5f); CellSize = cell;
    /// CellHeight = 0.1f`. Returns the cell size.
    pub fn bot_nav_cell_size(&mut self, bounds: &Aabb) -> f32 {
        let span = if bounds.size.x > bounds.size.z { bounds.size.x } else { bounds.size.z };
        let v = span / 2500.0f32;
        // Math.Clamp(float, float, float)
        let cell = if v < 0.2f32 {
            0.2f32
        } else if v > 0.5f32 {
            0.5f32
        } else {
            v
        };
        self.cell_size = cell;
        self.cell_height = 0.1f32;
        cell
    }
}

/// `NavigationMesh::set_data` payload: the native navigation mesh.
#[derive(Clone, Debug, Default, PartialEq)]
pub struct NavMeshData {
    pub vertices: Vec<Vec3>,
    pub polygons: Vec<Vec<i32>>,
}

#[derive(Debug)]
pub enum BakeError {
    /// `source_geometry_vertices.size() < 3 || source_geometry_indices.size() < 3`: Godot returns, mesh unchanged.
    NoGeometry,
    /// the "Baking interrupted" crash prevention check (`width * height > 30000000`).
    TooBig { width: i32, height: i32 },
    /// a Recast call failed (`ERR_FAIL_COND`); the number is the step in `cw_recast_bake`.
    Recast(i32),
}

#[repr(C)]
struct CwRecastConfig {
    cs: c_float,
    ch: c_float,
    border_size: c_int,
    walkable_slope_angle: c_float,
    walkable_height: c_int,
    walkable_climb: c_int,
    walkable_radius: c_int,
    max_edge_len: c_int,
    max_simplification_error: c_float,
    min_region_area: c_int,
    merge_region_area: c_int,
    max_verts_per_poly: c_int,
    detail_sample_dist: c_float,
    detail_sample_max_error: c_float,
    bmin: [c_float; 3],
    bmax: [c_float; 3],
    partition: c_int,
    filter_low_hanging_obstacles: c_int,
    filter_ledge_spans: c_int,
    filter_walkable_low_height_spans: c_int,
}

#[repr(C)]
struct CwRecastResult {
    verts: *mut c_float,
    nverts: c_int,
    meshes: *mut c_uint,
    nmeshes: c_int,
    tris: *mut c_uchar,
    ntris: c_int,
    width: c_int,
    height: c_int,
}

unsafe extern "C" {
    fn cw_recast_bake(
        c: *const CwRecastConfig,
        verts: *const c_float,
        nverts: c_int,
        tris: *const c_int,
        ntris: c_int,
        obs: *const std::ffi::c_void,
        nobs: c_int,
        out: *mut CwRecastResult,
    ) -> c_int;
    fn cw_recast_free(r: *mut CwRecastResult);
}

/// `rcCalcGridSize` (Recast.cpp): `width = (int)((bmax[0] - bmin[0]) / cs + 0.5f)` etc.
fn rc_calc_grid_size(bmin: &[f32; 3], bmax: &[f32; 3], cs: f32) -> (i32, i32) {
    ((((bmax[0] - bmin[0]) / cs) + 0.5f32) as i32, (((bmax[2] - bmin[2]) / cs) + 0.5f32) as i32)
}

/// `NavMeshGenerator3D::generator_bake_from_source_geometry_data`. Projected obstructions (NavigationObstacle3D)
/// aren't used by BotNav and aren't ported.
pub fn bake_from_source_geometry_data(s: &NavMeshSettings, geo: &SourceGeometry) -> Result<NavMeshData, BakeError> {
    let verts = &geo.vertices;
    let tris = &geo.indices;
    if verts.len() < 3 || tris.len() < 3 {
        return Err(BakeError::NoGeometry);
    }
    let nverts = (verts.len() / 3) as i32;
    let ntris = (tris.len() / 3) as i32;

    // rcCalcBounds (Recast.cpp)
    let mut bmin = [verts[0], verts[1], verts[2]];
    let mut bmax = bmin;
    for i in 1..nverts as usize {
        for k in 0..3 {
            let v = verts[i * 3 + k];
            if v < bmin[k] {
                bmin[k] = v;
            }
            if v > bmax[k] {
                bmax[k] = v;
            }
        }
    }

    let cs = s.cell_size;
    let ch = s.cell_height;
    let mut border_size = 0i32;
    if s.border_size > 0.0 {
        border_size = (s.border_size / cs).ceil() as i32;
    }
    // MAX(a, b) = ((a) > (b) ? (a) : (b))
    let dsd = s.cell_size * s.detail_sample_distance;
    let detail_sample_dist = if dsd > 0.1f32 { dsd } else { 0.1f32 };
    let mut cfg = CwRecastConfig {
        cs,
        ch,
        border_size,
        walkable_slope_angle: s.agent_max_slope,
        walkable_height: (s.agent_height / ch).ceil() as i32,
        walkable_climb: (s.agent_max_climb / ch).floor() as i32,
        walkable_radius: (s.agent_radius / cs).ceil() as i32,
        max_edge_len: (s.edge_max_length / s.cell_size) as i32,
        max_simplification_error: s.edge_max_error,
        min_region_area: (s.region_min_size * s.region_min_size) as i32,
        merge_region_area: (s.region_merge_size * s.region_merge_size) as i32,
        max_verts_per_poly: s.vertices_per_polygon as i32,
        detail_sample_dist,
        detail_sample_max_error: s.cell_height * s.detail_sample_max_error,
        bmin,
        bmax,
        partition: s.partition_type as i32,
        filter_low_hanging_obstacles: s.filter_low_hanging_obstacles as i32,
        filter_ledge_spans: s.filter_ledge_spans as i32,
        filter_walkable_low_height_spans: s.filter_walkable_low_height_spans as i32,
    };

    // AABB baking_aabb = get_filter_baking_aabb(); if (baking_aabb.has_volume()) ...
    let ba = s.filter_baking_aabb;
    if ba.size.x > 0.0 && ba.size.y > 0.0 && ba.size.z > 0.0 {
        let off = s.filter_baking_aabb_offset;
        cfg.bmin[0] = ba.position.x + off.x;
        cfg.bmin[1] = ba.position.y + off.y;
        cfg.bmin[2] = ba.position.z + off.z;
        cfg.bmax[0] = cfg.bmin[0] + ba.size.x;
        cfg.bmax[1] = cfg.bmin[1] + ba.size.y;
        cfg.bmax[2] = cfg.bmin[2] + ba.size.z;
    }

    let (width, height) = rc_calc_grid_size(&cfg.bmin, &cfg.bmax, cfg.cs);
    // "navigation/baking/use_crash_prevention_checks" (default true)
    if (width as i64) * (height as i64) > 30_000_000 {
        return Err(BakeError::TooBig { width, height });
    }

    let mut out = CwRecastResult {
        verts: std::ptr::null_mut(),
        nverts: 0,
        meshes: std::ptr::null_mut(),
        nmeshes: 0,
        tris: std::ptr::null_mut(),
        ntris: 0,
        width: 0,
        height: 0,
    };
    // SAFETY: the pointers are valid for the given counts for the duration of the call; `out` is freed below.
    let rc = unsafe {
        cw_recast_bake(&cfg, verts.as_ptr(), nverts, tris.as_ptr(), ntris, std::ptr::null(), 0, &mut out)
    };
    if rc != 0 {
        unsafe { cw_recast_free(&mut out) };
        return Err(BakeError::Recast(rc));
    }

    // SAFETY: filled by cw_recast_bake with these lengths.
    let dverts = unsafe { std::slice::from_raw_parts(out.verts, out.nverts as usize * 3) };
    let dmeshes = unsafe { std::slice::from_raw_parts(out.meshes, out.nmeshes as usize * 4) };
    let dtris = unsafe { std::slice::from_raw_parts(out.tris, out.ntris as usize * 4) };

    let data = convert_detail_mesh(dverts, dmeshes, dtris);
    unsafe { cw_recast_free(&mut out) };
    Ok(data)
}

/// "Converting to native navigation mesh" step of `generator_bake_from_source_geometry_data`: vertices are
/// deduplicated by exact value in first-seen order (`HashMap<Vector3, int>`), every detail triangle becomes a
/// polygon with Recast's winding reversed (indices 0, 2, 1).
fn convert_detail_mesh(dverts: &[f32], dmeshes: &[u32], dtris: &[u8]) -> NavMeshData {
    let nverts = dverts.len() / 3;
    let nmeshes = dmeshes.len() / 4;
    let mut nav_vertices: Vec<Vec3> = Vec::new();
    let mut nav_polygons: Vec<Vec<i32>> = Vec::new();
    let mut map: HashMap<[u32; 3], i32> = HashMap::new();
    let mut recast_index_to_native_index: Vec<i32> = vec![0; nverts];

    for i in 0..nverts {
        let v = &dverts[i * 3..i * 3 + 3];
        let vertex = v3(v[0], v[1], v[2]);
        // Vector3 == compares floats, so -0.0 == 0.0: key them the same.
        let key = [(v[0] + 0.0).to_bits(), (v[1] + 0.0).to_bits(), (v[2] + 0.0).to_bits()];
        match map.get(&key) {
            None => {
                let new_index = map.len() as i32;
                recast_index_to_native_index[i] = new_index;
                map.insert(key, new_index);
                nav_vertices.push(vertex);
            }
            Some(&existing) => recast_index_to_native_index[i] = existing,
        }
    }

    for i in 0..nmeshes {
        let m = &dmeshes[i * 4..i * 4 + 4];
        let bverts = m[0];
        let btris = m[2] as usize;
        let ntris = m[3] as usize;
        let tris = &dtris[btris * 4..];
        for j in 0..ntris {
            // Polygon order in recast is opposite than godot's
            let index1 = (bverts + tris[j * 4] as u32) as usize;
            let index2 = (bverts + tris[j * 4 + 2] as u32) as usize;
            let index3 = (bverts + tris[j * 4 + 1] as u32) as usize;
            nav_polygons.push(vec![
                recast_index_to_native_index[index1],
                recast_index_to_native_index[index2],
                recast_index_to_native_index[index3],
            ]);
        }
    }
    NavMeshData { vertices: nav_vertices, polygons: nav_polygons }
}
