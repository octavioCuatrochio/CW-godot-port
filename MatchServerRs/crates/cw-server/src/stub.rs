//! Phase 2 gate helper: the ENet + SceneMultiplayer layer and `MsgWelcome` only (no game). The real client connects, logs
//! `OnConnectedToServer`, and must stay connected. Everything else it sends is decoded and logged.
use crate::config::Config;
use cw_enet::{EnetServer, NetEvent};
use cw_wire::Message;
use std::time::{Duration, Instant};

pub fn run(cfg: &Config) {
    let port: u16 = cfg.game.try_get_value("--port").parse().unwrap_or(27015);
    let max: usize = cfg.game.try_get_value("--maxPlayers").parse().unwrap_or(32);
    let mut srv = match EnetServer::bind(port, max) {
        Ok(s) => s,
        Err(e) => { println!("[net] port {port} unavailable ({e}): in-process server only"); return; }
    };
    srv.throttle_on_connect = Some((5000, 32, 0)); // GameNet.ConfigurePeer
    println!("[net] server listening on {port}");
    let start = Instant::now();
    let clock = || start.elapsed().as_secs_f64(); // TODO(oracle): GameNet.Clock epoch
    let mut last_stat = 0.0;
    loop {
        for ev in srv.poll() {
            match ev {
                NetEvent::Connected(id) => {
                    println!("[net] accepted client {id}");
                    srv.send(id, &Message::Welcome { clock: clock() }.encode(), true);
                }
                NetEvent::Message { from, data } => match Message::decode(&data) {
                    Ok(Message::Rpc { name, target, .. }) => println!("[net] rpc in {name} from {from} to {target}"),
                    Ok(m) => println!("[net] message from {from}: {:?}", std::mem::discriminant(&m)),
                    Err(e) => println!("[net] bad message from {from}: {e:?}"),
                },
                NetEvent::Disconnected(id) => println!("[net] connection {id} closed"),
            }
        }
        for l in srv.log.drain(..) { println!("{l}"); }
        let now = clock();
        if now - last_stat >= 5.0 { last_stat = now; println!("[net-stat] stub alive {:.0}s", now); }
        if let Some(n) = cfg.run_frames { if now >= n as f64 { break; } }
        std::thread::sleep(Duration::from_millis(1));
    }
}
