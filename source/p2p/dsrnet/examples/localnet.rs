//! The whole network on this PC, end to end through the C-level API the game uses (commands in, events out):
//! a Nostr relay (plus one that can't be reached), an iroh relay, and three players' nodes.
//!   * relay only: no direct paths at all on any node, as for two players behind carrier-grade NAT whose networks
//!     block UDP: the match list, invite codes, a tunnel to the host's match server through the relay, a standby
//!     server reached by its node id and relay alone, taking the match off the list, invite-only matches;
//!   * direct: the same PC's nodes find a direct path (what hole punching gives through real routers);
//!   * no match-list relay reachable: the search still ends, with a reason in the log.
//!   cargo run --release --example localnet
#[path = "support/minirelay.rs"]
mod minirelay;

use std::time::{Duration, Instant};

use dsr_net::node::{Cmd, Config, Events};
use serde_json::{json, Value};
use tokio::io::{AsyncReadExt, AsyncWriteExt};
use tokio::sync::mpsc::UnboundedSender;

static mut FAILS: u32 = 0;

fn check(what: &str, ok: bool) {
    println!("{} {}", if ok { "PASS" } else { "FAIL" }, what);
    if !ok { unsafe { FAILS += 1; } }
}

struct P { name: &'static str, ev: Events, tx: UnboundedSender<Cmd>, seen: Vec<Value>, id: String }

impl P {
    fn start(name: &'static str, cfg: Config) -> P {
        let ev = Events::default();
        let (tx, _thread) = dsr_net::start_node(cfg, ev.clone()).expect("node starts");
        let mut p = P { name, ev, tx, seen: Vec::new(), id: String::new() };
        let s = p.wait(|e| e["ev"] == "started", 5).expect("started");
        p.id = s["peer"].as_str().unwrap().to_string();
        p
    }
    fn cmd(&self, v: Value) { self.tx.send(dsr_net::node::parse_cmd(&v).expect("command")).unwrap(); }
    fn drain(&mut self) {
        while let Some(s) = self.ev.pop() {
            let v: Value = serde_json::from_str(&s).unwrap();
            if v["ev"] == "log" { println!("   [{}] {}", self.name, v["msg"].as_str().unwrap_or("")); }
            self.seen.push(v);
        }
    }
    /// Waits for (and consumes) the first event that matches.
    fn wait(&mut self, f: impl Fn(&Value) -> bool, secs: u64) -> Option<Value> {
        let end = Instant::now() + Duration::from_secs(secs);
        loop {
            self.drain();
            if let Some(i) = self.seen.iter().position(|e| f(e)) { return Some(self.seen.remove(i)); }
            if Instant::now() > end { return None; }
            std::thread::sleep(Duration::from_millis(30));
        }
    }
    fn all(&mut self, f: impl Fn(&Value) -> bool) -> Vec<Value> { self.drain(); self.seen.iter().filter(|e| f(e)).cloned().collect() }
}

fn config(nostr: &[String], relay: &str, force_relay: bool, seed: u64) -> Config {
    Config {
        port: 0, version: "test-2".into(), relays: vec![relay.to_string()], list_relays: nostr.to_vec(), lookup: false,
        force_relay, portmap: false, allow_private: true, listen_ip: if force_relay { None } else { Some("127.0.0.1".parse().unwrap()) }, seed,
    }
}

/// A TCP echo server: the stand-in for a match server.
async fn echo_server() -> u16 {
    let l = tokio::net::TcpListener::bind("127.0.0.1:0").await.unwrap();
    let port = l.local_addr().unwrap().port();
    tokio::spawn(async move {
        while let Ok((mut s, _)) = l.accept().await {
            tokio::spawn(async move { let (mut r, mut w) = s.split(); let _ = tokio::io::copy(&mut r, &mut w).await; });
        }
    });
    port
}

async fn echo_through(port: u16, n: usize) -> bool {
    let Ok(mut s) = tokio::net::TcpStream::connect(("127.0.0.1", port)).await else { return false };
    let data: Vec<u8> = (0..n).map(|i| (i * 7 % 251) as u8).collect();
    if s.write_all(&data).await.is_err() { return false; }
    let mut back = vec![0u8; n];
    match tokio::time::timeout(Duration::from_secs(20), s.read_exact(&mut back)).await { Ok(Ok(_)) => back == data, _ => false }
}

fn main() {
    let rt = tokio::runtime::Runtime::new().unwrap();
    let (nostr_url, relay_url, _relay, store) = rt.block_on(async {
        let l = tokio::net::TcpListener::bind("127.0.0.1:0").await.unwrap();
        let url = format!("ws://127.0.0.1:{}", l.local_addr().unwrap().port());
        let store = minirelay::spawn(l).await;
        let (relay, rurl) = minirelay::iroh_relay().await;
        (url, rurl, relay, store)
    });
    let game = rt.block_on(echo_server());
    let standby = rt.block_on(echo_server());
    // one good match-list relay and one that isn't there: one is enough
    let lists = vec![nostr_url.clone(), "ws://127.0.0.1:9".to_string()];

    println!("== relay only (both players behind CGNAT, no direct paths at all)");
    let mut h = P::start("host", config(&lists, &relay_url, true, 11));
    let mut j = P::start("join", config(&lists, &relay_url, true, 12));
    let mut s = P::start("standby", config(&lists, &relay_url, true, 13));
    check("the nodes connect to the match list", h.wait(|e| e["ev"] == "bootstrapped", 15).is_some() && j.wait(|e| e["ev"] == "bootstrapped", 15).is_some());
    check("the nodes get a relay address (they can be reached through routers)", h.wait(|e| e["ev"] == "relay_listen", 20).map(|e| e["addr"].as_str().unwrap_or("").starts_with("http://127.0.0.1")).unwrap_or(false));
    let s_relay = s.wait(|e| e["ev"] == "relay_listen", 20).and_then(|e| e["addr"].as_str().map(String::from));
    check("an unreachable match-list relay is reported, not fatal", h.wait(|e| e["ev"] == "log" && e["msg"].as_str().unwrap_or("").contains("127.0.0.1:9"), 20).is_some());

    h.cmd(json!({"cmd":"host","public":true,"invite":"K7Q2M9","game_port":game,"info":{"name":"Hosty","map":"Plaza","players":1,"max":8,"open":true,"mode":"P2P","version":"test-2"}}));
    check("the host's match is announced (a relay took it)", h.wait(|e| e["ev"] == "announced", 15).is_some());

    j.cmd(json!({"cmd":"search","id":"s1"}));
    let m = j.wait(|e| e["ev"] == "match" && e["search"] == "s1", 15);
    check("the joiner finds the match in the world list", m.as_ref().map(|m| m["peer"] == h.id.as_str() && m["info"]["name"] == "Hosty" && m["info"]["players"] == 1).unwrap_or(false));
    let addrs = m.as_ref().map(|m| m["addrs"].clone()).unwrap_or(json!([]));
    check("the match lists the host's relay", addrs.as_array().map(|a| a.iter().any(|x| x == relay_url.as_str() || x.as_str().unwrap_or("").starts_with(&relay_url))).unwrap_or(false));
    check("the search ends", j.wait(|e| e["ev"] == "search_done" && e["search"] == "s1", 15).map(|e| e["hosts"] == 1).unwrap_or(false));

    j.cmd(json!({"cmd":"find_invite","id":"i1","secret":"k7q2m9"}));
    let f = j.wait(|e| e["ev"] == "invite_found" && e["search"] == "i1", 15);
    check("the invite code finds the host (any letter case)", f.map(|f| f["peer"] == h.id.as_str()).unwrap_or(false));
    check("...and the lookup ends", j.wait(|e| e["ev"] == "invite_done" && e["search"] == "i1", 15).is_some());
    j.cmd(json!({"cmd":"find_invite","id":"i2","secret":"WRONG1"}));
    let d = j.wait(|e| e["ev"] == "invite_done" && e["search"] == "i2", 20);
    check("a wrong invite code finds nothing", d.map(|d| d["hosts"] == 0).unwrap_or(false) && j.all(|e| e["ev"] == "invite_found" && e["search"] == "i2").is_empty());

    j.cmd(json!({"cmd":"join","id":"t1","peer":h.id,"addrs":addrs,"target":0}));
    let t = j.wait(|e| (e["ev"] == "tunnel" || e["ev"] == "error") && e["id"] == "t1", 40);
    let port = t.as_ref().and_then(|t| t["port"].as_u64()).unwrap_or(0) as u16;
    check(&format!("a tunnel to the host's match server opens through the relay ({})", t.as_ref().map(|t| t.to_string()).unwrap_or("nothing".into())), port > 0 && t.as_ref().map(|t| t["direct"] == false).unwrap_or(false));
    check("20 KB go there and back through it", port > 0 && rt.block_on(echo_through(port, 20000)));
    check("a second connection through the same tunnel works too", port > 0 && rt.block_on(echo_through(port, 3000)));
    let tin = h.wait(|e| e["ev"] == "tunnel_in", 10);
    check("the host's side knows which player is behind the local connection", tin.map(|t| t["peer"] == j.id.as_str() && t["local_port"].as_u64().unwrap_or(0) > 0).unwrap_or(false));

    // host migration: a player's standby server, reached by node id and relay only (what the game's endpoints carry)
    s.cmd(json!({"cmd":"standby","port":standby}));
    let reach = s_relay.unwrap_or_default();
    j.cmd(json!({"cmd":"join","id":"t2","peer":s.id,"addrs":[reach],"target":1}));
    let t2 = j.wait(|e| (e["ev"] == "tunnel" || e["ev"] == "error") && e["id"] == "t2", 40);
    let p2 = t2.as_ref().and_then(|t| t["port"].as_u64()).unwrap_or(0) as u16;
    check("a player's standby server is reached by its node id and relay", p2 > 0 && rt.block_on(echo_through(p2, 5000)));
    j.cmd(json!({"cmd":"join","id":"t3","peer":s.id,"addrs":[reach],"target":0}));
    let t3 = j.wait(|e| (e["ev"] == "tunnel" || e["ev"] == "error") && e["id"] == "t3", 40);
    let p3 = t3.as_ref().and_then(|t| t["port"].as_u64()).unwrap_or(0) as u16;
    check("a player who isn't hosting has no match server to reach", p3 > 0 && !rt.block_on(echo_through(p3, 10)));

    // the host stops: off the list
    h.cmd(json!({"cmd":"unhost"}));
    std::thread::sleep(Duration::from_millis(800));
    j.cmd(json!({"cmd":"search","id":"s2"}));
    j.wait(|e| e["ev"] == "search_done" && e["search"] == "s2", 15);
    check("a match whose host stopped is gone from the list", j.all(|e| e["ev"] == "match" && e["search"] == "s2").is_empty());

    // invite-only: not on the list, found by its code
    h.cmd(json!({"cmd":"host","public":false,"invite":"ABCDEF","game_port":game,"info":{"name":"Secret","players":1,"max":8,"open":true,"mode":"P2P","version":"test-2"}}));
    h.wait(|e| e["ev"] == "announced", 10);
    std::thread::sleep(Duration::from_millis(500));
    j.cmd(json!({"cmd":"search","id":"s3"}));
    j.wait(|e| e["ev"] == "search_done" && e["search"] == "s3", 15);
    check("an invite-only match isn't on the world list", j.all(|e| e["ev"] == "match" && e["search"] == "s3").is_empty());
    j.cmd(json!({"cmd":"find_invite","id":"i3","secret":"abcdef"}));
    check("...but its invite code finds it", j.wait(|e| e["ev"] == "invite_found" && e["search"] == "i3", 15).map(|f| f["info"]["name"] == "Secret").unwrap_or(false));
    // the match list updates with the match (players joining)
    h.cmd(json!({"cmd":"info","info":{"name":"Secret","players":2,"max":8,"open":true,"mode":"P2P","version":"test-2"}}));
    std::thread::sleep(Duration::from_millis(3500));
    j.cmd(json!({"cmd":"find_invite","id":"i4","secret":"ABCDEF"}));
    check("changes to the match (players) reach the list within seconds", j.wait(|e| e["ev"] == "invite_found" && e["search"] == "i4", 15).map(|f| f["info"]["players"] == 2).unwrap_or(false));
    let forged = { let s = store.lock().unwrap(); s.events.len() };
    check("the relay holds one event per host (replaced, not piled up)", forged <= 3);
    j.cmd(json!({"cmd":"close_tunnel","id":"t1"}));
    std::thread::sleep(Duration::from_millis(500));
    check("a closed tunnel's port stops answering", !rt.block_on(echo_through(port, 10)));

    println!("== direct (what hole punching gives through real routers)");
    let mut h2 = P::start("host2", config(&lists, &relay_url, false, 21));
    let mut j2 = P::start("join2", config(&lists, &relay_url, false, 22));
    h2.wait(|e| e["ev"] == "relay_listen", 20);
    h2.cmd(json!({"cmd":"host","public":true,"invite":"","game_port":game,"info":{"name":"Direct","players":1,"max":8,"open":true,"mode":"P2P","version":"test-2"}}));
    h2.wait(|e| e["ev"] == "announced", 15);
    j2.cmd(json!({"cmd":"search","id":"d1"}));
    let m2 = j2.wait(|e| e["ev"] == "match" && e["search"] == "d1" && e["info"]["name"] == "Direct", 15);
    let a2 = m2.map(|m| m["addrs"].clone()).unwrap_or(json!([]));
    check("the match carries the host's direct addresses too", a2.as_array().map(|a| a.iter().any(|x| x.as_str().unwrap_or("").starts_with("127.0.0.1:"))).unwrap_or(false));
    j2.cmd(json!({"cmd":"join","id":"d2","peer":h2.id,"addrs":a2,"target":0}));
    let td = j2.wait(|e| (e["ev"] == "tunnel" || e["ev"] == "error") && e["id"] == "d2", 40);
    let pd = td.as_ref().and_then(|t| t["port"].as_u64()).unwrap_or(0) as u16;
    check("a tunnel opens", pd > 0 && rt.block_on(echo_through(pd, 20000)));
    let direct = td.map(|t| t["direct"] == true).unwrap_or(false) || j2.wait(|e| e["ev"] == "holepunch" && e["ok"] == true, 15).is_some();
    check("the connection goes direct (not through the relay)", direct);

    println!("== no match-list relay reachable");
    let mut lone = P::start("lone", config(&["ws://127.0.0.1:9".to_string()], &relay_url, true, 31));
    lone.cmd(json!({"cmd":"search","id":"n1"}));
    let nd = lone.wait(|e| e["ev"] == "search_done" && e["search"] == "n1", 25);
    check("the search still ends (nothing found) instead of hanging", nd.map(|d| d["hosts"] == 0).unwrap_or(false));
    check("the log says why", !lone.all(|e| e["ev"] == "log" && e["msg"].as_str().unwrap_or("").contains("unreachable")).is_empty());

    for p in [&h, &j, &s, &h2, &j2, &lone] { let _ = p.tx.send(Cmd::Stop); }
    std::thread::sleep(Duration::from_millis(1500));
    let fails = unsafe { FAILS };
    println!("{}", if fails == 0 { "ALL PASS".to_string() } else { format!("{} FAILED", fails) });
    std::process::exit(if fails == 0 { 0 } else { 1 });
}
