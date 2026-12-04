//! Third-person rig, clip sampling and hit capsules (PLAN.md section 4.1, phase 9). See each module for the C# it ports.
//!
//! * [`curve`], [`clip`]: `AnimationCurve` (Unity Hermite), `AnimationClip` from the converted clip JSON, `ClipBake`.
//! * [`rig`]: Transform hierarchy with the world cache of `Transform.UpdateCache` and its setters.
//! * [`anim`]: the legacy `Animation` component: play / cross-fade, state update, the `AnimationRig` blend and write-back.
//! * [`third`]: `AnimationsThird` (what the server drives from the player's state).
//! * [`capsule`], [`hitbody`]: `PhysicsUtility.CapsuleCastAll`, `Utility.DistancePointLine`, `HitBody` + `ArrayUtility.Interpolate`.
//! * [`player`]: the `server_player` prefab loaded through `cw-data` and the live [`player::PlayerObject`].
pub mod anim;
pub mod capsule;
pub mod clip;
pub mod curve;
pub mod hitbody;
pub mod player;
pub mod rig;
pub mod third;
