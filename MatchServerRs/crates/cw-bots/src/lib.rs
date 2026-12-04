//! The parts of `CW_Godot/src/Port/Bots` that need no game state (PLAN.md section 4.1, phase 12):
//! - [`settings`]: `BotSettings` (the `--cw-bot-*` switches) and `BotSkill` (the per-bot numbers).
//! - [`nav`]: `BotNav` (the run-time navmesh: bake on a worker thread, roam spots, jump links, paths, closest point).
//!
//! `BotManager` and `BotBrain` drive `ServerNetPlayer`s and read the mode objects: they live in `cw-game/src/bots`.
//!
//! RNG: the C# brains use `new System.Random(seed)` (the legacy subtractive generator, `cw_dotnet::Random`); the manager's
//! and BotSkill's `new Random()` are unseeded in the C# (.NET's xoshiro, seeded from the OS). Here those two are
//! `cw_dotnet::Random` seeded from `--cw-bot-seed N` when given (a reproducible bot match), else from the clock.
//! TODO(oracle): the Godot server needs the same switch for a seeded `bots_N` replay (PLAN.md phase 12 gate).
pub mod nav;
pub mod settings;

pub use nav::{BotNav, PathRequest};
pub use settings::{BotSettings, BotSkill};
