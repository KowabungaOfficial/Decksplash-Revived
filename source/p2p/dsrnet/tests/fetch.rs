//! Fetch jobs (1.9.16): downloads over HTTP and HTTPS from a local server, redirects, cut-off and missing files, the
//! certificate check, and unzipping (good, unsafe and damaged zips).
use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, AtomicU64, Ordering};
use std::sync::Arc;
use std::time::{Duration, Instant};

use dsr_net::fetch::{self, Request};
use tokio::io::{AsyncReadExt, AsyncWriteExt};
use tokio::net::TcpListener;

fn big() -> Vec<u8> { (0..2_500_000u32).map(|i| (i.wrapping_mul(2654435761) >> 13) as u8).collect() }

fn data(name: &str) -> PathBuf { PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("tests/data").join(name) }

fn tmp(name: &str) -> PathBuf {
    let d = std::env::temp_dir().join(format!("dsr-fetch-test-{}-{}", std::process::id(), name));
    let _ = std::fs::remove_dir_all(&d);
    std::fs::create_dir_all(&d).unwrap();
    d
}

/// Bytes of song-zip bodies the test server has sent (to check what a partial download saved).
static SENT: AtomicU64 = AtomicU64::new(0);

/// "Range: bytes=a-b" / "bytes=-n" from a request, as (first, last) for a body of `len` bytes.
fn range_of(req: &str, len: u64) -> Option<(u64, u64)> {
    let line = req.lines().find(|l| l.to_lowercase().starts_with("range:"))?;
    let v = line.splitn(2, ':').nth(1)?.trim().strip_prefix("bytes=")?;
    let (a, b) = v.split_once('-')?;
    if a.is_empty() { return None; }   // like GitHub's file servers: no "last n bytes" ranges
    let a: u64 = a.parse().ok()?;
    let b: u64 = if b.is_empty() { len - 1 } else { b.parse::<u64>().ok()?.min(len - 1) };
    if a > b { None } else { Some((a, b)) }
}

async fn respond<S: tokio::io::AsyncRead + tokio::io::AsyncWrite + Unpin>(mut s: S, other_port: u16) {
    let mut req = Vec::new();
    let mut b = [0u8; 1024];
    while !req.windows(4).any(|w| w == b"\r\n\r\n") {
        match s.read(&mut b).await { Ok(0) | Err(_) => return, Ok(n) => req.extend_from_slice(&b[..n]) }
    }
    let line = String::from_utf8_lossy(&req).lines().next().unwrap_or("").to_string();
    let path = line.split(' ').nth(1).unwrap_or("/").to_string();
    let ua_ok = String::from_utf8_lossy(&req).to_lowercase().contains("user-agent: decksplashrevived");
    let send = |status: &str, body: &[u8], extra: &str| {
        let mut r = format!("HTTP/1.1 {status}\r\nContent-Length: {}\r\nConnection: close\r\n{extra}\r\n", body.len()).into_bytes();
        r.extend_from_slice(body);
        r
    };
    let out = match path.as_str() {
        "/json" => send("200 OK", format!("{{\"tag_name\":\"v1.9.17\",\"ua\":{ua_ok}}}").as_bytes(), "Content-Type: application/json\r\n"),
        "/big" => send("200 OK", &big(), ""),
        "/redir" => send("302 Found", b"", "Location: /big\r\n"),
        "/tohttp" => send("302 Found", b"", &format!("Location: http://127.0.0.1:{other_port}/big\r\n")),
        "/zip" => send("200 OK", &std::fs::read(data("ok.zip")).unwrap(), ""),
        "/songs-redir" => send("302 Found", b"", "Location: /songs\r\n"),
        "/songs" | "/songs-norange" => {
            let z = std::fs::read(data("songs.zip")).unwrap();
            let text = String::from_utf8_lossy(&req).to_string();
            if path == "/songs" && text.to_lowercase().contains("range: bytes=-") {
                let _ = s.write_all(&send("501 Unsupported client range", b"", "")).await;
                let _ = s.shutdown().await;
                return;
            }
            match range_of(&text, z.len() as u64).filter(|_| path == "/songs") {
                Some((a, b)) => {
                    SENT.fetch_add(b - a + 1, Ordering::SeqCst);
                    send("206 Partial Content", &z[a as usize..=b as usize], &format!("Content-Range: bytes {a}-{b}/{}\r\nAccept-Ranges: bytes\r\n", z.len()))
                }
                None => { SENT.fetch_add(z.len() as u64, Ordering::SeqCst); send("200 OK", &z, "") }
            }
        }
        "/short" => {
            let mut r = b"HTTP/1.1 200 OK\r\nContent-Length: 1000\r\nConnection: close\r\n\r\n".to_vec();
            r.extend_from_slice(&[7u8; 500]);
            r
        }
        _ => send("404 Not Found", b"no such file", ""),
    };
    let _ = s.write_all(&out).await;
    let _ = s.shutdown().await;
}

/// A plain HTTP server and an HTTPS one (self-signed for 127.0.0.1); returns their ports and the certificate.
fn servers() -> (u16, u16, String) {
    let (tx, rx) = std::sync::mpsc::channel();
    std::thread::spawn(move || {
        let rt = tokio::runtime::Builder::new_multi_thread().worker_threads(2).enable_all().build().unwrap();
        rt.block_on(async move {
            let http = TcpListener::bind("127.0.0.1:0").await.unwrap();
            let https = TcpListener::bind("127.0.0.1:0").await.unwrap();
            let (hp, sp) = (http.local_addr().unwrap().port(), https.local_addr().unwrap().port());
            let ck = rcgen::generate_simple_self_signed(vec!["127.0.0.1".into(), "localhost".into()]).unwrap();
            let pem = ck.cert.pem();
            let cert = ck.cert.der().clone();
            let key = rustls::pki_types::PrivateKeyDer::Pkcs8(ck.signing_key.serialize_der().into());
            let cfg = rustls::ServerConfig::builder_with_provider(Arc::new(rustls::crypto::ring::default_provider()))
                .with_safe_default_protocol_versions().unwrap()
                .with_no_client_auth().with_single_cert(vec![cert], key).unwrap();
            let acceptor = tokio_rustls::TlsAcceptor::from(Arc::new(cfg));
            tx.send((hp, sp, pem)).unwrap();
            tokio::spawn(async move {
                loop { if let Ok((s, _)) = http.accept().await { tokio::spawn(respond(s, hp)); } }
            });
            loop {
                if let Ok((s, _)) = https.accept().await {
                    let a = acceptor.clone();
                    tokio::spawn(async move { if let Ok(t) = a.accept(s).await { respond(t, hp).await; } });
                }
            }
        });
    });
    rx.recv().unwrap()
}

fn wait(job: &fetch::Job) -> serde_json::Value {
    let t0 = Instant::now();
    loop {
        let v = job.to_json();
        if v["state"] != "running" { return v; }
        assert!(t0.elapsed() < Duration::from_secs(60), "job took too long");
        std::thread::sleep(Duration::from_millis(20));
    }
}

fn get(url: String, f: impl FnOnce(&mut Request)) -> serde_json::Value {
    let mut r = Request { url, max_bytes: 1 << 20, ..Default::default() };
    f(&mut r);
    let (_, job) = fetch::start(r);
    wait(&job)
}

#[test]
fn fetch_jobs() {
    let (hp, sp, pem) = servers();
    let http = |p: &str| format!("http://127.0.0.1:{hp}{p}");
    let https = |p: &str| format!("https://127.0.0.1:{sp}{p}");

    // a small JSON answer, with the library's own User-Agent (GitHub's API wants one)
    let v = get(http("/json"), |_| {});
    assert_eq!(v["state"], "done", "{v}");
    assert_eq!(v["status"], 200);
    assert!(v["body"].as_str().unwrap().contains("\"tag_name\":\"v1.9.17\""), "{v}");
    assert!(v["body"].as_str().unwrap().contains("\"ua\":true"), "{v}");
    println!("PASS small answer kept as text, with a User-Agent");

    // to a file, through a redirect, the whole of it
    let dir = tmp("file");
    let file = dir.join("dl/big.bin");
    let v = get(http("/redir"), |r| r.file = Some(file.clone()));
    assert_eq!(v["state"], "done", "{v}");
    assert_eq!(std::fs::read(&file).unwrap(), big());
    assert_eq!(v["received"], 2_500_000);
    assert_eq!(v["total"], 2_500_000);
    assert!(!file.with_extension("part").exists());
    println!("PASS 2.5 MB download through a redirect into a file (folders made, byte for byte)");

    // too big for memory, cut short, missing
    let v = get(http("/big"), |r| r.max_bytes = 1000);
    assert_eq!(v["state"], "failed"); assert!(v["error"].as_str().unwrap().contains("more than 1000"), "{v}");
    let short = dir.join("short.bin");
    let v = get(http("/short"), |r| r.file = Some(short.clone()));
    assert_eq!(v["state"], "failed", "{v}");
    assert!(!short.exists() && !short.with_extension("part").exists(), "a cut-off download leaves nothing behind");
    let v = get(http("/nothing"), |_| {});
    assert_eq!(v["state"], "failed"); assert_eq!(v["status"], 404);
    assert!(v["error"].as_str().unwrap().starts_with("HTTP 404"), "{v}");
    println!("PASS too big for memory, cut off (nothing left behind) and 404 all fail");

    // HTTPS: refused without trusting the test certificate (the check is on), fine with it
    let v = get(https("/json"), |_| {});
    assert_eq!(v["state"], "failed", "{v}");
    println!("   (untrusted certificate: {})", v["error"]);
    let v = get(https("/json"), |r| r.extra_root_pem = Some(pem.clone()));
    assert_eq!(v["state"], "done", "{v}");
    println!("PASS https: an unknown certificate is refused, a trusted one works");

    // https may not be redirected to plain http
    let v = get(https("/tohttp"), |r| r.extra_root_pem = Some(pem.clone()));
    assert_eq!(v["state"], "failed", "{v}");
    assert!(v["error"].as_str().unwrap().contains("away from https"), "{v}");
    println!("PASS an https download can't be redirected to http");

    // download and unzip in one job
    let out = tmp("unzip");
    let v = get(https("/zip"), |r| { r.extra_root_pem = Some(pem.clone()); r.file = Some(out.join("update.zip")); r.unzip = Some(out.join("x")); });
    assert_eq!(v["state"], "done", "{v}");
    assert_eq!(v["files"], 3);
    let bat = std::fs::read(out.join("x/Decksplash Revived/Install Decksplash Revived.bat")).unwrap();
    assert_eq!(bat, b"@echo off\r\necho hi\r\n".repeat(50));
    assert_eq!(std::fs::read_to_string(out.join("x/Decksplash Revived/files/Music/Melodic In Fusion - Lost & Found.txt")).unwrap(), "stored entry \u{e9}");
    assert_eq!(std::fs::read(out.join("x/Decksplash Revived/files/big.bin")).unwrap(), (0..300000u32).map(|i| ((i * 7 + 3) % 251) as u8).collect::<Vec<_>>());
    println!("PASS download + unzip: deflated, stored, folders and a non-ASCII name, byte for byte");

    // songs the player already has: only the rest of the zip is downloaded (HTTP ranges, through a redirect as on GitHub)
    let reference = tmp("songs-ref");
    assert_eq!(fetch::unzip(&data("songs.zip"), &reference, &AtomicBool::new(false)).unwrap(), 1507);
    let zip_len = std::fs::metadata(data("songs.zip")).unwrap().len();
    let songs_ab = 300_000 + 200_000u64;
    let out = tmp("songs");
    SENT.store(0, Ordering::SeqCst);
    let v = get(https("/songs-redir"), |r| {
        r.extra_root_pem = Some(pem.clone()); r.file = Some(out.join("u.zip")); r.unzip = Some(out.join("x"));
        r.skip_music = vec!["A - One.mp3".into(), "b - two.MP3".into(), "Not In The Zip.mp3".into()];
    });
    assert_eq!(v["state"], "done", "{v}");
    assert_eq!((v["files"].as_i64(), v["skipped"].as_i64()), (Some(1505), Some(2)), "{v}");
    let sent = SENT.load(Ordering::SeqCst);
    // (the first byte is asked for first, for the zip's size)
    assert!(sent < zip_len - songs_ab + 1000 && v["total"].as_u64().unwrap() + 1 == sent && v["received"].as_u64().unwrap() + 1 == sent, "sent {sent} of {zip_len}: {v}");
    let m = |root: &PathBuf, f: &str| root.join("Decksplash Revived/files/Music").join(f);
    assert!(!m(&out.join("x"), "A - One.mp3").exists() && !m(&out.join("x"), "B - Two.mp3").exists());
    for f in ["C - Three.mp3", "D - Four.mp3", "Music credits.txt"] { assert_eq!(std::fs::read(m(&out.join("x"), f)).unwrap(), std::fs::read(m(&reference, f)).unwrap(), "{f}"); }
    let mut checked = 0;
    for e in walk(&reference) {
        let rel = e.strip_prefix(&reference).unwrap();
        let name = rel.to_string_lossy();
        if name.ends_with("A - One.mp3") || name.ends_with("B - Two.mp3") { continue; }
        assert_eq!(std::fs::read(out.join("x").join(rel)).unwrap(), std::fs::read(&e).unwrap(), "{name}");
        checked += 1;
    }
    assert_eq!(checked, 1505);
    assert!(!out.join("u.part").exists());
    println!("PASS songs the player has aren't downloaded: {sent} of {zip_len} bytes fetched (through a redirect, the zip directory \
              bigger than the first piece), the other 1505 files byte for byte, names matched ignoring case");

    // a server that ignores ranges: the whole zip comes, and the songs still aren't unpacked
    let out = tmp("songs-full");
    SENT.store(0, Ordering::SeqCst);
    let v = get(https("/songs-norange"), |r| {
        r.extra_root_pem = Some(pem.clone()); r.file = Some(out.join("u.zip")); r.unzip = Some(out.join("x"));
        r.skip_music = vec!["A - One.mp3".into(), "D - Four.mp3".into()];
    });
    assert_eq!(v["state"], "done", "{v}");
    assert_eq!((v["files"].as_i64(), v["skipped"].as_i64()), (Some(1505), Some(2)), "{v}");
    assert!(SENT.load(Ordering::SeqCst) >= zip_len, "the full zip after the ranged request was answered in full");
    assert!(!m(&out.join("x"), "D - Four.mp3").exists() && m(&out.join("x"), "B - Two.mp3").exists());
    println!("PASS a server without ranges: an ordinary full download, the player's songs still left out");

    // no songs to skip: the ordinary download
    let out = tmp("songs-none");
    let v = get(https("/songs"), |r| { r.extra_root_pem = Some(pem.clone()); r.file = Some(out.join("u.zip")); r.unzip = Some(out.join("x")); });
    assert_eq!((v["state"].as_str(), v["files"].as_i64(), v["skipped"].as_i64()), (Some("done"), Some(1507), Some(0)), "{v}");
    println!("PASS with no songs to skip, everything is downloaded and unpacked");

    // the C interface: start, status as JSON, forget
    let req = std::ffi::CString::new(format!("{{\"url\":\"{}\"}}", http("/json"))).unwrap();
    let id = unsafe { dsr_net::dsr_fetch_start(req.as_ptr()) };
    assert!(id > 0);
    let t0 = Instant::now();
    let text = loop {
        let mut buf = vec![0u8; 16];
        let n = unsafe { dsr_net::dsr_fetch_status(id, buf.as_mut_ptr(), buf.len() as i32) };
        assert!(n < 0, "a 16-byte buffer is too small: it says how much it needs");
        let mut buf = vec![0u8; (-n) as usize];
        let n = unsafe { dsr_net::dsr_fetch_status(id, buf.as_mut_ptr(), buf.len() as i32) };
        let s = String::from_utf8(buf[..n as usize].to_vec()).unwrap();
        if !s.contains("\"running\"") { break s; }
        assert!(t0.elapsed() < Duration::from_secs(30));
        std::thread::sleep(Duration::from_millis(20));
    };
    assert!(text.contains("\"done\"") && text.contains("v1.9.17"), "{text}");
    dsr_net::dsr_fetch_forget(id);
    assert_eq!(unsafe { dsr_net::dsr_fetch_status(id, std::ptr::null_mut(), 0) }, 0);
    let bad = std::ffi::CString::new("{\"url\":\"ftp://x\"}").unwrap();
    assert_eq!(unsafe { dsr_net::dsr_fetch_start(bad.as_ptr()) }, -1);
    println!("PASS C interface: start, status (asks for a bigger buffer), forget; only http(s) addresses");
}

fn walk(d: &std::path::Path) -> Vec<PathBuf> {
    let mut out = Vec::new();
    for e in std::fs::read_dir(d).unwrap() {
        let p = e.unwrap().path();
        if p.is_dir() { out.extend(walk(&p)); } else { out.push(p); }
    }
    out
}

#[test]
fn zip_checks() {
    assert_eq!(fetch::content_range("bytes 1000-1999/109297328"), Some((1000, 1999, 109297328)));
    assert_eq!(fetch::content_range("bytes 5-4/10"), None);
    assert_eq!(fetch::content_range("bytes 0-10/10"), None);
    assert_eq!(fetch::content_range("bytes */10"), None);
    let skip = fetch::music_skipper(&["Melodic In Fusion - Lost & Found.mp3".to_string()]);
    assert!(skip("Decksplash Revived/files/Music/Melodic In Fusion - Lost & Found.mp3"));
    assert!(skip("Music/melodic in fusion - lost & found.MP3") && skip("x\\music\\Melodic In Fusion - Lost & Found.mp3"));
    assert!(!skip("Decksplash Revived/files/Musics/Melodic In Fusion - Lost & Found.mp3"));
    assert!(!skip("Melodic In Fusion - Lost & Found.mp3") && !skip("Decksplash Revived/files/Music/Other.mp3"));
    assert!(!fetch::music_skipper(&[])("Music/x.mp3"));
    println!("PASS Content-Range answers read; songs matched only by name in a Music folder");
    let no = AtomicBool::new(false);
    assert_eq!(fetch::crc32(b"123456789"), 0xCBF4_3926);
    for bad in ["../x", "/abs/x", "C:/x", "a/../../b", "..", "\\\\server\\x"] { assert!(fetch::safe_path(bad).is_none(), "{bad}"); }
    assert_eq!(fetch::safe_path("a/b/c.txt").unwrap(), PathBuf::from("a/b/c.txt"));
    assert_eq!(fetch::safe_path("a\\b.txt").unwrap(), PathBuf::from("a/b.txt"));
    let d = tmp("evil");
    let e = fetch::unzip(&data("evil.zip"), &d.join("x"), &no).unwrap_err();
    assert!(e.contains("unsafe path"), "{e}");
    assert!(!d.join("evil.txt").exists());
    let e = fetch::unzip(&data("badcrc.zip"), &d.join("y"), &no).unwrap_err();
    assert!(e.contains("damaged"), "{e}");
    let e = fetch::unzip(&data("../fetch.rs"), &d.join("z"), &no).unwrap_err();
    assert!(e.contains("not a zip"), "{e}");
    println!("PASS zip: CRC-32, unsafe paths refused (nothing written outside), damaged data and non-zips refused");
}
