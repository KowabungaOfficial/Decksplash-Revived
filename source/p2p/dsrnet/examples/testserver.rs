//! A stand-in for the public services the game uses, on 127.0.0.1, for the game-side tests (tests/world):
//! a Nostr relay (the match list) and an iroh relay (connections through routers). Prints their two URLs and runs
//! until it's killed.
//!   cargo run --release --example testserver
#[path = "support/minirelay.rs"]
mod minirelay;

#[tokio::main]
async fn main() {
    let nostr = tokio::net::TcpListener::bind("127.0.0.1:0").await.unwrap();
    let nostr_port = nostr.local_addr().unwrap().port();
    let _store = minirelay::spawn(nostr).await;
    let (_relay, url) = minirelay::iroh_relay().await;
    println!("ws://127.0.0.1:{}", nostr_port);
    println!("{}", url);
    use std::io::Write;
    let _ = std::io::stdout().flush();
    loop { tokio::time::sleep(std::time::Duration::from_secs(3600)).await; }
}
