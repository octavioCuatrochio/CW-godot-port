//! The oracle's debug trace switches, read once (they are checked on every player tick, path query and bot ray;
//! `std::env::var` takes the environment lock and allocates on each call).
use std::sync::OnceLock;

/// `CW_ORACLE_CMDLOG=1`: the `[cmd]`/`[keys]`/`[path]`/`[ground]`/`[clear]`/`[hear]` trace lines
pub fn cmdlog() -> bool {
    static V: OnceLock<bool> = OnceLock::new();
    *V.get_or_init(|| std::env::var("CW_ORACLE_CMDLOG").as_deref() == Ok("1"))
}

/// `CW_ORACLE_SWEEPPID=<player id>`: the `[sweep]` lines of that player's controller moves
pub fn sweep_pid() -> Option<i32> {
    static V: OnceLock<Option<i32>> = OnceLock::new();
    *V.get_or_init(|| std::env::var("CW_ORACLE_SWEEPPID").ok().and_then(|v| v.trim().parse().ok()))
}
