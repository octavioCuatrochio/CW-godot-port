//! Phase 6 (PLAN.md): the physics the client predicts with. Jolt at the commit Godot 4.7.2 vendors, plus the parts of
//! Godot's `modules/jolt_physics` that answer queries (see `build.rs` for flags), and a line-by-line port of
//! `CW_Godot/src/Port/Physics/PhysicsBridge.cs` (the Jolt path; `Port/Physics/PhysX/` is not ported).
pub mod bridge;
pub mod ffi;
pub mod world;

pub use bridge::*;
pub use world::*;
