//! `--cw-perf` (Phase 13): per-window frame work time (the `World::frame` call, without the pacing sleep), frames over
//! 50 ms, the process RSS and the player counts, one `[perf]` line per window. The soak script reads these lines.
use std::time::Duration;

pub struct Perf {
    every: f64,
    window_start: f64,
    frames: u64,
    sum_us: u128,
    max_us: u128,
    /// the thread CPU time of the slowest frame (a wall-clock spike with little CPU = the thread was not running)
    max_cpu_us: u128,
    /// the slowest frame's sections
    max_sections: String,
    over_50: u64,
    total_over_50: u64,
    windows: u64,
}

impl Perf {
    pub fn new(every: f64, now: f64) -> Self { Self { every, window_start: now, frames: 0, sum_us: 0, max_us: 0, max_cpu_us: 0, max_sections: String::new(), over_50: 0, total_over_50: 0, windows: 0 } }

    /// one frame's work; the window's line when it closes
    pub fn frame(&mut self, work: Duration, cpu_ns: u64, sections: impl FnOnce() -> String, now: f64, players: impl FnOnce() -> (usize, usize)) -> Option<String> {
        let us = work.as_micros();
        self.frames += 1; self.sum_us += us; if us > self.max_us { self.max_us = us; self.max_cpu_us = cpu_ns as u128 / 1000; self.max_sections = sections(); }
        if us > 50_000 { self.over_50 += 1; self.total_over_50 += 1; }
        if now - self.window_start < self.every { return None; }
        self.windows += 1;
        let (humans, bots) = players();
        let avg = self.sum_us as f64 / self.frames.max(1) as f64 / 1000.0;
        let fps = self.frames as f64 / (now - self.window_start);
        let line = format!("[perf] t {:.0} s: {} frames ({:.1}/s), work avg {:.3} ms max {:.3} ms (cpu {:.3} ms), over 50 ms {} (total {}), rss {} KiB, players {} + {} bots; slowest: {}",
            now, self.frames, fps, avg, self.max_us as f64 / 1000.0, self.max_cpu_us as f64 / 1000.0, self.over_50, self.total_over_50, rss_kib().map(|v| v.to_string()).unwrap_or("?".into()), humans, bots, self.max_sections);
        self.window_start = now; self.frames = 0; self.sum_us = 0; self.max_us = 0; self.max_cpu_us = 0; self.max_sections.clear(); self.over_50 = 0;
        Some(line)
    }
}

/// the resident set size (`VmRSS` of `/proc/self/status`, Linux and Android)
pub fn rss_kib() -> Option<u64> {
    let s = std::fs::read_to_string("/proc/self/status").ok()?;
    let l = s.lines().find(|l| l.starts_with("VmRSS:"))?;
    l.split_whitespace().nth(1)?.parse().ok()
}

/// this thread's CPU time in ns (`/proc/thread-self/schedstat`, first field); 0 where unreadable
pub fn thread_cpu_ns() -> u64 {
    std::fs::read_to_string("/proc/thread-self/schedstat").ok().and_then(|s| s.split_whitespace().next()?.parse().ok()).unwrap_or(0)
}

/// (humans, bots) in the game
pub fn players<T: cw_net::Transport, B: cw_game::world::BackendApi>(w: &cw_game::world::World<T, B>) -> (usize, usize) {
    let Some(g) = w.game.as_ref() else { return (0, 0) };
    let all = g.server_net_players.iter().chain(g.load_net_players.iter());
    let bots = all.clone().filter(|&&k| w.players[k].is_bot).count();
    (all.count() - bots, bots)
}
