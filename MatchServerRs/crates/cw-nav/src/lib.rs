//! cw-nav: the navmesh bake and path query the bots use (PLAN.md section 4.1, phase 12).
//!
//! - [`source_geometry`]: Godot's source-geometry parsing for static colliders (`StaticBody3D` shapes -> triangles).
//! - [`bake`]: `NavMeshGenerator3D` bake over vendored Recast 1.6.0 (the commit Godot 4.7.2 vendors).
//! - [`map`]: `NavMap3D` iteration build for one region + links, `NavMeshQueries3D` (closest point, A*, funnel).
//! - [`nav_grid`]: `BotNavGrid.cs` (closest point through a triangle grid).
//! - [`cache`]: baked meshes on disk, keyed by a hash of the bake's inputs.
//! - [`dump`]: polygon dump and hash for diffing against the oracle.
//!
//! Open points: see the crate report / PROGRESS (convex hull computer not ported; links' enter cost on owner change
//! is ported as written in Godot).

pub mod bake;
pub mod cache;
pub mod dump;
pub mod map;
pub mod math;
pub mod nav_grid;
pub mod source_geometry;

pub use bake::{bake_from_source_geometry_data, BakeError, NavMeshData, NavMeshSettings, SamplePartitionType};
pub use map::{LinkId, NavLink, NavMap, PathResult, PostProcessing};
pub use math::{v3, Aabb, Basis, Transform3D, Vec3};
pub use nav_grid::BotNavGrid;
pub use source_geometry::{
    parse_static_colliders, ColliderShape, Shape, SourceGeometry, StaticCollider,
};
