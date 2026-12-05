//! `--cw-log-dir DIR`: everything the server prints (stdout and stderr, from every crate) also goes to
//! `DIR/match-<port>-YYYY-MM-DD.log`, each line stamped with the local date and time. The terminal output stays
//! byte for byte what it was (scripts read it): fds 1 and 2 are pipes read by two threads that copy each chunk to the
//! original fd at once and each complete line to the file.
use crate::logfile::LogFile;
use std::io::Write;
use std::os::fd::RawFd;
use std::sync::Mutex;
use std::thread::JoinHandle;

static FILE: Mutex<Option<LogFile>> = Mutex::new(None);

pub struct Capture {
    /// (the fd that was redirected, a copy of what it was)
    saved: Vec<(RawFd, RawFd)>,
    readers: Vec<JoinHandle<()>>,
}

fn file_line(line: &str) {
    if let Some(f) = FILE.lock().unwrap_or_else(|e| e.into_inner()).as_mut() { f.line(line); }
}

/// Starts the capture. On error nothing is redirected and the server logs to the terminal only.
pub fn start(file: LogFile) -> std::io::Result<Capture> {
    *FILE.lock().unwrap_or_else(|e| e.into_inner()) = Some(file);
    // the release build aborts on panic: the message goes straight to the file too, before the pipe can be lost
    let default_hook = std::panic::take_hook();
    std::panic::set_hook(Box::new(move |info| {
        file_line(&format!("PANIC {info}"));
        default_hook(info);
    }));
    let mut c = Capture { saved: vec![], readers: vec![] };
    for fd in [1, 2] {
        let _ = std::io::stdout().flush();
        let mut p = [0 as RawFd; 2];
        if unsafe { libc::pipe(p.as_mut_ptr()) } != 0 { return Err(std::io::Error::last_os_error()); }
        let orig = unsafe { libc::dup(fd) };
        if orig < 0 || unsafe { libc::dup2(p[1], fd) } < 0 {
            let e = std::io::Error::last_os_error();
            unsafe { libc::close(p[0]); libc::close(p[1]); if orig >= 0 { libc::close(orig); } }
            return Err(e);
        }
        unsafe { libc::close(p[1]); }
        c.saved.push((fd, orig));
        let read = p[0];
        let h = std::thread::Builder::new().name(format!("log fd{fd}")).spawn(move || copy(read, orig))?;
        c.readers.push(h);
    }
    Ok(c)
}

/// the reader: every chunk to `out` as it came, every complete line to the file
fn copy(read: RawFd, out: RawFd) {
    let mut buf = [0u8; 16 * 1024];
    let mut line: Vec<u8> = Vec::with_capacity(512);
    loop {
        let n = unsafe { libc::read(read, buf.as_mut_ptr().cast(), buf.len()) };
        if n < 0 && std::io::Error::last_os_error().kind() == std::io::ErrorKind::Interrupted { continue; }
        if n <= 0 { break; }
        let chunk = &buf[..n as usize];
        let mut off = 0;
        while off < chunk.len() {
            let w = unsafe { libc::write(out, chunk[off..].as_ptr().cast(), chunk.len() - off) };
            if w <= 0 { break; }   // the terminal is gone: the file still gets the lines
            off += w as usize;
        }
        for &b in chunk {
            if b == b'\n' { file_line(&String::from_utf8_lossy(&line)); line.clear(); } else { line.push(b); }
        }
    }
    if !line.is_empty() { file_line(&String::from_utf8_lossy(&line)); }
    unsafe { libc::close(read); }
}

impl Capture {
    /// Puts fds 1 and 2 back (the pipes close, the readers write what is left and end). Call before `process::exit`.
    pub fn finish(self) {
        let _ = std::io::stdout().flush();
        let _ = std::io::stderr().flush();
        for &(fd, orig) in &self.saved { unsafe { libc::dup2(orig, fd); } }
        for h in self.readers { let _ = h.join(); }
        for &(_, orig) in &self.saved { unsafe { libc::close(orig); } }
    }
}
