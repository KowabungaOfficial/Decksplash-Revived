//! A small Nostr relay for the tests (NIP-01 EVENT / REQ / CLOSE, replaceable events, NIP-09 deletes of "a"
//! coordinates, NIP-40 expiration). Plain WebSockets on 127.0.0.1; the real ones use TLS on port 443.
#![allow(dead_code)]

use std::collections::HashMap;
use std::sync::{Arc, Mutex};

use futures::{SinkExt, StreamExt};
use serde_json::{json, Value};
use tokio::net::TcpListener;
use tokio::sync::mpsc;
use tokio_tungstenite::tungstenite::Message;

#[derive(Default)]
pub struct Store {
    pub events: Vec<Value>,
    subs: HashMap<(u64, String), (Vec<Value>, mpsc::UnboundedSender<String>)>,
    next_conn: u64,
    pub accepted: usize,
    pub refuse_all: bool,
}

pub type Shared = Arc<Mutex<Store>>;

fn now() -> u64 { std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs() }

fn expired(ev: &Value) -> bool {
    dsr_net::nostr::tag(ev, "expiration").and_then(|x| x.parse::<u64>().ok()).map(|x| x < now()).unwrap_or(false)
}

fn matches(f: &Value, ev: &Value) -> bool {
    if let Some(kinds) = f.get("kinds").and_then(Value::as_array) { if !kinds.iter().any(|k| k.as_u64() == ev.get("kind").and_then(Value::as_u64)) { return false; } }
    if let Some(ts) = f.get("#t").and_then(Value::as_array) { if !ts.iter().any(|t| t.as_str().map(|t| dsr_net::nostr::has_tag(ev, "t", t)).unwrap_or(false)) { return false; } }
    if let Some(since) = f.get("since").and_then(Value::as_u64) { if ev.get("created_at").and_then(Value::as_u64).unwrap_or(0) < since { return false; } }
    true
}

fn coordinate(ev: &Value) -> Option<String> {
    let kind = ev.get("kind")?.as_u64()?;
    if !(30000..40000).contains(&kind) { return None; }
    Some(format!("{}:{}:{}", kind, ev.get("pubkey")?.as_str()?, dsr_net::nostr::tag(ev, "d").unwrap_or("")))
}

/// Stores an event; the answer for the client ("OK" message).
fn accept(store: &Shared, ev: Value) -> Value {
    let id = ev.get("id").cloned().unwrap_or(json!(""));
    if !dsr_net::nostr::verify(&ev) { return json!(["OK", id, false, "invalid: bad signature"]); }
    let mut s = store.lock().unwrap();
    if s.refuse_all { return json!(["OK", id, false, "blocked: test relay refuses everything"]); }
    if ev.get("kind").and_then(Value::as_u64) == Some(5) {
        let pk = ev.get("pubkey").and_then(Value::as_str).unwrap_or("").to_string();
        let gone: Vec<String> = ev["tags"].as_array().cloned().unwrap_or_default().iter()
            .filter_map(|t| { let a = t.as_array()?; if a.first()?.as_str()? == "a" { a.get(1)?.as_str().map(String::from) } else { None } }).collect();
        s.events.retain(|e| !(e.get("pubkey").and_then(Value::as_str) == Some(pk.as_str()) && coordinate(e).map(|c| gone.contains(&c)).unwrap_or(false)));
        return json!(["OK", id, true, ""]);
    }
    if let Some(c) = coordinate(&ev) {
        let created = ev["created_at"].as_u64().unwrap_or(0);
        if s.events.iter().any(|e| coordinate(e).as_deref() == Some(c.as_str()) && e["created_at"].as_u64().unwrap_or(0) > created) {
            return json!(["OK", id, false, "replaced: have newer event"]);
        }
        s.events.retain(|e| coordinate(e).as_deref() != Some(c.as_str()));
    }
    s.events.push(ev.clone());
    s.accepted += 1;
    for ((_, sub), (filters, tx)) in s.subs.iter() {
        if filters.iter().any(|f| matches(f, &ev)) { let _ = tx.send(json!(["EVENT", sub, ev]).to_string()); }
    }
    json!(["OK", id, true, ""])
}

pub async fn spawn(listener: TcpListener) -> Shared {
    let store: Shared = Arc::new(Mutex::new(Store::default()));
    let st = store.clone();
    tokio::spawn(async move {
        while let Ok((tcp, _)) = listener.accept().await {
            let store = st.clone();
            tokio::spawn(async move {
                let Ok(ws) = tokio_tungstenite::accept_async(tcp).await else { return };
                let conn = { let mut s = store.lock().unwrap(); s.next_conn += 1; s.next_conn };
                let (mut w, mut r) = ws.split();
                let (tx, mut rx) = mpsc::unbounded_channel::<String>();
                loop {
                    tokio::select! {
                        m = rx.recv() => { if let Some(t) = m { if w.send(Message::Text(t.into())).await.is_err() { break; } } }
                        m = r.next() => match m {
                            Some(Ok(Message::Text(t))) => {
                                let Ok(v) = serde_json::from_str::<Value>(t.as_str()) else { continue };
                                let a = v.as_array().cloned().unwrap_or_default();
                                match a.first().and_then(Value::as_str).unwrap_or("") {
                                    "EVENT" if a.len() >= 2 => { let ok = accept(&store, a[1].clone()); let _ = tx.send(ok.to_string()); }
                                    "REQ" if a.len() >= 3 => {
                                        let sub = a[1].as_str().unwrap_or("").to_string();
                                        let filters: Vec<Value> = a[2..].to_vec();
                                        let mut s = store.lock().unwrap();
                                        let limit = filters.iter().filter_map(|f| f.get("limit").and_then(Value::as_u64)).max().unwrap_or(500) as usize;
                                        let found: Vec<Value> = s.events.iter().filter(|e| !expired(e) && filters.iter().any(|f| matches(f, e))).take(limit).cloned().collect();
                                        for e in found { let _ = tx.send(json!(["EVENT", sub, e]).to_string()); }
                                        let _ = tx.send(json!(["EOSE", sub]).to_string());
                                        s.subs.insert((conn, sub), (filters, tx.clone()));
                                    }
                                    "CLOSE" if a.len() >= 2 => { store.lock().unwrap().subs.remove(&(conn, a[1].as_str().unwrap_or("").to_string())); }
                                    _ => { let _ = tx.send(json!(["NOTICE", "unknown message"]).to_string()); }
                                }
                            }
                            Some(Ok(Message::Ping(p))) => { let _ = w.send(Message::Pong(p)).await; }
                            Some(Ok(Message::Close(_))) | None | Some(Err(_)) => break,
                            _ => {}
                        }
                    }
                }
                store.lock().unwrap().subs.retain(|(c, _), _| *c != conn);
            });
        }
    });
    store
}

/// An iroh relay server on 127.0.0.1 (plain HTTP); returns it (it stops when dropped) and its URL.
pub async fn iroh_relay() -> (iroh_relay::server::Server, String) {
    use iroh_relay::server::{RelayConfig, Server, ServerConfig};
    let listener = std::net::TcpListener::bind("127.0.0.1:0").unwrap();
    let port = listener.local_addr().unwrap().port();
    let url = format!("http://127.0.0.1:{}", port);
    let mut relay = RelayConfig::from_http_listener(listener).unwrap();
    relay.relay_urls = Some(iroh_relay::server::RelayUrls::new([url.parse().unwrap()]).unwrap());
    let mut config = ServerConfig::default();
    config.relay = Some(relay);
    let server = Server::spawn(config).await.expect("relay server");
    (server, url)
}
