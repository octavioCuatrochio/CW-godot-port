//! Bit-exact Unity/port maths (PLAN.md 2.2). A line-by-line port of
//! `CW_Godot/src/Port/Engine/{Mathf,Vectors}.cs` on top of GodotSharp's `Vector3` / `Quaternion` / `Basis`
//! float code (godot 4.7.2 `modules/mono/glue/GodotSharp/GodotSharp/Core`). No glam/nalgebra, no `mul_add`.
pub mod godot;
pub mod mathf;
pub mod random;
pub mod vectors;

pub use vectors::{Quaternion, Vector2, Vector3, Vector4};
