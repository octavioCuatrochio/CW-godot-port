//! Converted game data for the match server (PLAN.md Phase 5): the part of the Godot port's loading that the server uses.
//!
//! Ported from `CW_Godot/src/Port/`:
//! * `Loading/UnityLoader*.cs`, `Loading/Levels.cs` -> [`root`] (converted root, `guid_index.json`, `converted://` paths),
//!   [`scene`] (scene JSON -> game objects, components, hierarchy, `_add` additive scenes), [`jv`] (the scalar readers),
//! * `Space/UnitySpace.cs` -> [`space`] (the x-mirror applied once, at load),
//! * `Physics/PhysicsBridge.cs` (`BuildShape`, `SyncTransform`, `ProjectSettingsData`) -> [`shapes`], [`settings`],
//! * the scene objects the server game code looks up -> [`objects`],
//! * `world.json` (PLAN.md 3.1) -> [`worlddump`].
//!
//! Float maths follow the C# operation order in f32 (Godot `Basis`/`Transform3D` products in [`xform`]); no FMA.
pub mod jv;
pub mod mesh;
pub mod objects;
pub mod root;
pub mod scene;
pub mod settings;
pub mod shapes;
pub mod space;
pub mod terrain;
pub mod worlddump;
pub mod xform;

pub use root::{ConvertedRoot, GuidIndex};
pub use scene::{Behaviour, Collider, ColliderKind, GameObject, PhysicMaterial, World};
pub use settings::ProjectSettings;
