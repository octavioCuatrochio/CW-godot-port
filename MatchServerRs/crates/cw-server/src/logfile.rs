//! Log files: one per day, `<dir>/<prefix>-YYYY-MM-DD.log`, every line stamped with the local date and time
//! (`2026-12-05 14:03:22.123 ...`). Files older than `keep_days` days are deleted when a new day's file opens.
//! The same module is in MasterServerRs/src/logfile.rs: keep them in step.
use std::fs::{self, File, OpenOptions};
use std::io::Write;
use std::path::PathBuf;
use std::time::{SystemTime, UNIX_EPOCH};

pub struct LogFile {
    dir: PathBuf,
    prefix: String,
    keep_days: u32,
    day: String,
    file: Option<File>,
}

/// local time now: (`YYYY-MM-DD`, `HH:MM:SS.mmm`, UTC offset in seconds)
pub fn local_now() -> (String, String, i64) {
    let now = SystemTime::now().duration_since(UNIX_EPOCH).unwrap_or_default();
    let tm = local_tm(now.as_secs() as i64);
    (
        format!("{:04}-{:02}-{:02}", tm.tm_year + 1900, tm.tm_mon + 1, tm.tm_mday),
        format!("{:02}:{:02}:{:02}.{:03}", tm.tm_hour, tm.tm_min, tm.tm_sec, now.subsec_millis()),
        tm.tm_gmtoff as i64,
    )
}

fn local_tm(secs: i64) -> libc::tm {
    let t = secs as libc::time_t;
    let mut tm: libc::tm = unsafe { std::mem::zeroed() };
    unsafe { libc::localtime_r(&t, &mut tm) };
    tm
}

impl LogFile {
    /// Creates `dir` if needed; the first file opens with the first line.
    pub fn new(dir: PathBuf, prefix: &str, keep_days: u32) -> std::io::Result<LogFile> {
        fs::create_dir_all(&dir)?;
        Ok(LogFile { dir, prefix: prefix.to_string(), keep_days, day: String::new(), file: None })
    }

    /// One line (no trailing newline needed). Write errors are dropped: logging never stops the server.
    pub fn line(&mut self, text: &str) {
        let (day, time, off) = local_now();
        // a new day opens a new file (a file that failed to open is tried again the next day, not on every line)
        if day != self.day {
            self.day = day.clone();
            let path = self.dir.join(format!("{}-{}.log", self.prefix, day));
            self.file = OpenOptions::new().create(true).append(true).open(&path).ok();
            let sign = if off < 0 { '-' } else { '+' };
            let header = format!("{day} {time} --- log opened (pid {}, local time = UTC{sign}{:02}:{:02})\n",
                std::process::id(), off.abs() / 3600, off.abs() % 3600 / 60);
            if let Some(f) = self.file.as_mut() { let _ = f.write_all(header.as_bytes()); }
            self.prune();
        }
        if let Some(f) = self.file.as_mut() {
            let mut s = String::with_capacity(text.len() + 25);
            s.push_str(&day); s.push(' '); s.push_str(&time); s.push(' ');
            s.push_str(text.trim_end_matches(['\n', '\r']));
            s.push('\n');
            let _ = f.write_all(s.as_bytes());
        }
    }

    /// deletes this prefix's files dated more than `keep_days` days ago (0 = keep everything)
    fn prune(&self) {
        if self.keep_days == 0 { return; }
        let secs = SystemTime::now().duration_since(UNIX_EPOCH).unwrap_or_default().as_secs() as i64;
        let tm = local_tm(secs - self.keep_days as i64 * 86400);
        let cutoff = format!("{:04}-{:02}-{:02}", tm.tm_year + 1900, tm.tm_mon + 1, tm.tm_mday);
        let Ok(rd) = fs::read_dir(&self.dir) else { return };
        let head = format!("{}-", self.prefix);
        for e in rd.flatten() {
            let name = e.file_name().to_string_lossy().into_owned();
            let Some(date) = name.strip_prefix(&head).and_then(|r| r.strip_suffix(".log")) else { continue };
            // only `<prefix>-YYYY-MM-DD.log` (another prefix that starts the same, e.g. match-27015 vs match-2701, has more)
            if date.len() == 10 && date.as_bytes()[4] == b'-' && date.as_bytes()[7] == b'-' && date < cutoff.as_str() {
                let _ = fs::remove_file(e.path());
            }
        }
    }
}
