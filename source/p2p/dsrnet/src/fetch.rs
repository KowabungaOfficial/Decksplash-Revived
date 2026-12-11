//! Fetch jobs (1.9.16): the game's update check and Update Now. An HTTPS GET into memory or into a file, and unpacking a
//! downloaded zip into a folder. They don't need the P2P node (dsr_net_start); each job runs on its own thread with its own
//! small runtime, using the same TLS setup as the match list (rustls with the Mozilla root certificates).
//!
//!   int dsr_fetch_start(const char* json)            job id (> 0), or -1 (the request couldn't be read)
//!       {"url": "...",
//!        "file": "path",       optional: save the body there (else it is kept, up to max_bytes, as text)
//!        "unzip": "folder",    optional, with "file": then unpack the zip into that folder
//!        "skip_music": ["Artist - Song.mp3", ...],
//!                              optional, with "unzip": songs the player already has. Files with these names in a
//!                              folder called Music inside the zip are neither downloaded nor unpacked: the zip's
//!                              directory is read from its end and only the other files are fetched (HTTP ranges;
//!                              a server that ignores ranges gets an ordinary full download)
//!        "accept": "...", "max_bytes": n}
//!   int dsr_fetch_status(int id, char* buf, int cap)  the job as UTF-8 JSON: its length; 0 = no such job;
//!                                                     -n = the buffer needs n bytes
//!       {"state": "running"|"done"|"failed", "received": n, "total": n (-1 = unknown), "status": 200,
//!        "body": "...", "files": n (unpacked), "skipped": n (songs left out), "error": "..."}
//!   void dsr_fetch_forget(int id)                     drop the job (a running one stops at its next step)
use std::collections::HashMap;
use std::fs::{self, File};
use std::io::{Read, Seek, SeekFrom, Write};
use std::path::{Component, Path, PathBuf};
use std::sync::atomic::{AtomicBool, AtomicI32, AtomicI64, Ordering};
use std::sync::{Arc, Mutex, OnceLock};
use std::time::Duration;

use serde_json::{json, Value};

#[derive(Default)]
pub struct Job {
    pub received: AtomicI64,
    pub total: AtomicI64,
    pub status: AtomicI32,
    pub files: AtomicI64,
    pub skipped: AtomicI64,
    pub cancel: AtomicBool,
    pub result: Mutex<Option<Result<String, String>>>,   // Ok(body text, "" for files) / Err(message)
}

impl Job {
    pub fn to_json(&self) -> Value {
        let r = self.result.lock().unwrap();
        let mut v = json!({
            "received": self.received.load(Ordering::SeqCst),
            "total": self.total.load(Ordering::SeqCst),
            "status": self.status.load(Ordering::SeqCst),
            "files": self.files.load(Ordering::SeqCst),
            "skipped": self.skipped.load(Ordering::SeqCst),
        });
        match &*r {
            None => { v["state"] = json!("running"); }
            Some(Ok(body)) => { v["state"] = json!("done"); v["body"] = json!(body); }
            Some(Err(e)) => { v["state"] = json!("failed"); v["error"] = json!(e); }
        }
        v
    }
}

#[derive(Clone, Debug, Default)]
pub struct Request {
    pub url: String,
    pub file: Option<PathBuf>,
    pub unzip: Option<PathBuf>,
    pub accept: Option<String>,
    pub max_bytes: u64,
    /// with unzip: songs (file names) the player already has; see "skip_music" above
    pub skip_music: Vec<String>,
    /// tests only: extra root certificates (PEM) for a local HTTPS server; the normal roots stay in use
    pub extra_root_pem: Option<String>,
}

impl Request {
    pub fn from_json(v: &Value) -> Option<Request> {
        let url = v.get("url")?.as_str()?.to_string();
        if !(url.starts_with("https://") || url.starts_with("http://")) { return None; }
        let s = |k: &str| v.get(k).and_then(|x| x.as_str()).filter(|x| !x.is_empty()).map(String::from);
        Some(Request {
            url,
            file: s("file").map(PathBuf::from),
            unzip: s("unzip").map(PathBuf::from),
            accept: s("accept"),
            max_bytes: v.get("max_bytes").and_then(|x| x.as_u64()).unwrap_or(1 << 20),
            skip_music: v.get("skip_music").and_then(|x| x.as_array())
                .map(|a| a.iter().filter_map(|x| x.as_str()).filter(|x| !x.is_empty()).map(String::from).collect())
                .unwrap_or_default(),
            extra_root_pem: None,
        })
    }
}

static JOBS: Mutex<Option<HashMap<i32, Arc<Job>>>> = Mutex::new(None);
static NEXT: AtomicI32 = AtomicI32::new(1);

pub fn start(req: Request) -> (i32, Arc<Job>) {
    let id = NEXT.fetch_add(1, Ordering::SeqCst);
    let job = Arc::new(Job::default());
    job.total.store(-1, Ordering::SeqCst);
    JOBS.lock().unwrap().get_or_insert_with(HashMap::new).insert(id, job.clone());
    let j = job.clone();
    let spawned = std::thread::Builder::new().name(format!("dsr-fetch-{id}")).spawn(move || {
        let r = match tokio::runtime::Builder::new_current_thread().enable_all().build() {
            Ok(rt) => rt.block_on(run(&j, &req)),
            Err(e) => Err(e.to_string()),
        };
        *j.result.lock().unwrap() = Some(r);
    });
    if let Err(e) = spawned { *job.result.lock().unwrap() = Some(Err(e.to_string())); }
    (id, job)
}

pub fn get(id: i32) -> Option<Arc<Job>> { JOBS.lock().unwrap().as_ref().and_then(|m| m.get(&id).cloned()) }

pub fn forget(id: i32) {
    if let Some(j) = JOBS.lock().unwrap().as_mut().and_then(|m| m.remove(&id)) { j.cancel.store(true, Ordering::SeqCst); }
}

fn tls(extra: Option<&str>) -> Result<rustls::ClientConfig, String> {
    let mut roots = rustls::RootCertStore { roots: webpki_roots::TLS_SERVER_ROOTS.to_vec() };
    if let Some(pem) = extra {
        for c in rustls_pemfile_certs(pem)? { roots.add(c).map_err(|e| e.to_string())?; }
    }
    rustls::ClientConfig::builder_with_provider(Arc::new(rustls::crypto::ring::default_provider()))
        .with_safe_default_protocol_versions().map_err(|e| e.to_string())?
        .with_root_certificates(roots)
        .with_no_client_auth()
        .pipe(Ok)
}

trait Pipe: Sized { fn pipe<T>(self, f: impl FnOnce(Self) -> T) -> T { f(self) } }
impl<T> Pipe for T {}

/// The certificates in a PEM text (tests only).
fn rustls_pemfile_certs(pem: &str) -> Result<Vec<rustls::pki_types::CertificateDer<'static>>, String> {
    use rustls::pki_types::pem::PemObject;
    rustls::pki_types::CertificateDer::pem_slice_iter(pem.as_bytes()).collect::<Result<Vec<_>, _>>().map_err(|e| format!("{e:?}"))
}

fn client(req: &Request) -> Result<reqwest::Client, String> {
    static UA: OnceLock<String> = OnceLock::new();
    let ua = UA.get_or_init(|| format!("DecksplashRevived dsr_net/{}", env!("CARGO_PKG_VERSION")));
    reqwest::Client::builder()
        .tls_backend_preconfigured(tls(req.extra_root_pem.as_deref())?)
        .user_agent(ua.as_str())
        .connect_timeout(Duration::from_secs(20))
        .read_timeout(Duration::from_secs(60))
        .redirect(redirects(req.url.starts_with("https://")))
        .build()
        .map_err(|e| e.to_string())
}

/// Up to 8 redirects (GitHub sends downloads on to its file servers); a secure request may only be sent on to https.
fn redirects(secure: bool) -> reqwest::redirect::Policy {
    reqwest::redirect::Policy::custom(move |attempt| {
        if attempt.previous().len() >= 8 { attempt.error("too many redirects") }
        else if secure && attempt.url().scheme() != "https" { attempt.error("redirected away from https") }
        else { attempt.follow() }
    })
}

async fn run(job: &Job, req: &Request) -> Result<String, String> {
    let c = client(req)?;
    if let (Some(path), Some(dir)) = (&req.file, &req.unzip) {
        if !req.skip_music.is_empty() {
            if let Some(n) = ranged(job, req, &c, path, dir).await? { job.files.store(n as i64, Ordering::SeqCst); return Ok(String::new()); }
            job.received.store(0, Ordering::SeqCst);
        }
    }
    let mut rb = c.get(&req.url);
    if let Some(a) = &req.accept { rb = rb.header("Accept", a.as_str()); }
    let mut resp = rb.send().await.map_err(|e| describe(&e))?;
    let status = resp.status().as_u16();
    job.status.store(status as i32, Ordering::SeqCst);
    if let Some(n) = resp.content_length() { job.total.store(n as i64, Ordering::SeqCst); }
    if !(200..300).contains(&status) {
        let mut text = String::new();
        if let Ok(b) = resp.text().await { text = b.chars().take(300).collect(); }
        return Err(format!("HTTP {status} {}", text.trim()));
    }
    match &req.file {
        None => {
            let mut body = Vec::new();
            while let Some(chunk) = resp.chunk().await.map_err(|e| describe(&e))? {
                if job.cancel.load(Ordering::SeqCst) { return Err("cancelled".into()); }
                body.extend_from_slice(&chunk);
                job.received.store(body.len() as i64, Ordering::SeqCst);
                if body.len() as u64 > req.max_bytes { return Err(format!("more than {} bytes", req.max_bytes)); }
            }
            Ok(String::from_utf8_lossy(&body).into_owned())
        }
        Some(path) => {
            if let Some(dir) = path.parent() { fs::create_dir_all(dir).map_err(|e| format!("{}: {e}", dir.display()))?; }
            let part = path.with_extension("part");
            let written: Result<i64, String> = async {
                let mut f = File::create(&part).map_err(|e| format!("{}: {e}", part.display()))?;
                let mut got: i64 = 0;
                while let Some(chunk) = resp.chunk().await.map_err(|e| describe(&e))? {
                    if job.cancel.load(Ordering::SeqCst) { return Err("cancelled".to_string()); }
                    f.write_all(&chunk).map_err(|e| format!("{}: {e}", part.display()))?;
                    got += chunk.len() as i64;
                    job.received.store(got, Ordering::SeqCst);
                }
                f.flush().map_err(|e| e.to_string())?;
                let total = job.total.load(Ordering::SeqCst);
                if total >= 0 && total != got { return Err(format!("download cut short ({got} of {total} bytes)")); }
                Ok(got)
            }.await;
            if let Err(e) = written { let _ = fs::remove_file(&part); return Err(e); }
            if path.exists() { fs::remove_file(path).map_err(|e| format!("{}: {e}", path.display()))?; }
            fs::rename(&part, path).map_err(|e| format!("{}: {e}", path.display()))?;
            if let Some(dir) = &req.unzip {
                let skip = music_skipper(&req.skip_music);
                let (n, skipped) = unzip_with(path, dir, &job.cancel, &skip)?;
                job.files.store(n as i64, Ordering::SeqCst);
                job.skipped.store(skipped as i64, Ordering::SeqCst);
            }
            Ok(String::new())
        }
    }
}

fn describe(e: &reqwest::Error) -> String {
    let mut s = e.to_string();
    let mut src = std::error::Error::source(e);
    while let Some(x) = src { s.push_str(": "); s.push_str(&x.to_string()); src = x.source(); }
    s
}

// ---------------- zip ----------------
// Stored and deflated entries (what zip tools and GitHub produce); each file's CRC-32 is checked, and no entry may
// land outside the folder.

fn rd16(b: &[u8], at: usize) -> u16 { u16::from_le_bytes([b[at], b[at + 1]]) }
fn rd32(b: &[u8], at: usize) -> u32 { u32::from_le_bytes([b[at], b[at + 1], b[at + 2], b[at + 3]]) }

pub fn crc32(data: &[u8]) -> u32 {
    static TABLE: OnceLock<[u32; 256]> = OnceLock::new();
    let t = TABLE.get_or_init(|| {
        let mut t = [0u32; 256];
        for i in 0..256u32 {
            let mut c = i;
            for _ in 0..8 { c = if c & 1 != 0 { 0xEDB8_8320 ^ (c >> 1) } else { c >> 1 }; }
            t[i as usize] = c;
        }
        t
    });
    let mut c = 0xFFFF_FFFFu32;
    for &b in data { c = t[((c ^ b as u32) & 0xFF) as usize] ^ (c >> 8); }
    c ^ 0xFFFF_FFFF
}

/// A safe relative path for a zip entry name, or None (absolute, "..", drive letters).
pub fn safe_path(name: &str) -> Option<PathBuf> {
    let name = name.replace('\\', "/");
    if name.starts_with('/') || name.contains(':') { return None; }
    let mut out = PathBuf::new();
    for c in Path::new(&name).components() {
        match c {
            Component::Normal(p) => out.push(p),
            Component::CurDir => {}
            _ => return None,
        }
    }
    if out.as_os_str().is_empty() { None } else { Some(out) }
}

/// One file in a zip's central directory.
#[derive(Clone, Debug)]
pub struct Entry { pub name: String, pub flags: u16, pub method: u16, pub crc: u32, pub csize: u64, pub size: u64, pub local: u64 }

/// The end-of-central-directory record in the last bytes of a zip: (entries, directory size, directory offset).
fn eocd(tail: &[u8]) -> Result<(usize, u64, u64), String> {
    if tail.len() < 22 { return Err("not a zip file".into()); }
    let at = (0..=tail.len() - 22).rev().find(|&i| rd32(tail, i) == 0x0605_4b50).ok_or("not a zip file")?;
    let count = rd16(tail, at + 10) as usize;
    let cd_size = rd32(tail, at + 12) as u64;
    let cd_off = rd32(tail, at + 16) as u64;
    if cd_off == 0xFFFF_FFFF || count == 0xFFFF { return Err("zip64 files aren't supported".into()); }
    Ok((count, cd_size, cd_off))
}

fn entries(cd: &[u8], count: usize) -> Result<Vec<Entry>, String> {
    let mut out = Vec::with_capacity(count);
    let mut at = 0usize;
    for _ in 0..count {
        if at + 46 > cd.len() || rd32(cd, at) != 0x0201_4b50 { return Err("damaged zip directory".into()); }
        let flags = rd16(cd, at + 8);
        let nlen = rd16(cd, at + 28) as usize;
        let xlen = rd16(cd, at + 30) as usize;
        let clen = rd16(cd, at + 32) as usize;
        if at + 46 + nlen > cd.len() { return Err("damaged zip directory".into()); }
        let raw = &cd[at + 46..at + 46 + nlen];
        let name = if flags & 0x800 != 0 { String::from_utf8_lossy(raw).into_owned() } else { raw.iter().map(|&b| b as char).collect() };
        out.push(Entry { name, flags, method: rd16(cd, at + 10), crc: rd32(cd, at + 16), csize: rd32(cd, at + 20) as u64,
                         size: rd32(cd, at + 24) as u64, local: rd32(cd, at + 42) as u64 });
        at += 46 + nlen + xlen + clen;
    }
    Ok(out)
}

/// Which zip entries are songs the player already has: a file in a folder named Music whose name is in the list.
pub fn music_skipper(names: &[String]) -> impl Fn(&str) -> bool {
    let set: std::collections::HashSet<String> = names.iter().map(|n| n.to_lowercase()).collect();
    move |entry: &str| {
        let e = entry.replace('\\', "/");
        let mut parts = e.rsplitn(3, '/');
        let (file, dir) = (parts.next().unwrap_or(""), parts.next());
        !set.is_empty() && dir.map_or(false, |d| d.eq_ignore_ascii_case("music")) && set.contains(&file.to_lowercase())
    }
}

pub fn unzip(zip: &Path, dest: &Path, cancel: &AtomicBool) -> Result<usize, String> {
    unzip_with(zip, dest, cancel, &|_: &str| false).map(|(n, _)| n)
}

/// Unpacks the zip, leaving out the entries `skip` picks: (files written, files left out).
pub fn unzip_with(zip: &Path, dest: &Path, cancel: &AtomicBool, skip: &dyn Fn(&str) -> bool) -> Result<(usize, usize), String> {
    let mut f = File::open(zip).map_err(|e| format!("{}: {e}", zip.display()))?;
    let len = f.seek(SeekFrom::End(0)).map_err(|e| e.to_string())?;
    // end of central directory: in the last 64 KB + 22 bytes
    let tail_len = len.min(65_557) as usize;
    let mut tail = vec![0u8; tail_len];
    f.seek(SeekFrom::Start(len - tail_len as u64)).map_err(|e| e.to_string())?;
    f.read_exact(&mut tail).map_err(|e| e.to_string())?;
    let (count, cd_size, cd_off) = eocd(&tail)?;
    if cd_off + cd_size > len { return Err("damaged zip directory".into()); }
    let mut cd = vec![0u8; cd_size as usize];
    f.seek(SeekFrom::Start(cd_off)).map_err(|e| e.to_string())?;
    f.read_exact(&mut cd).map_err(|e| e.to_string())?;
    fs::create_dir_all(dest).map_err(|e| format!("{}: {e}", dest.display()))?;
    let (mut files, mut skipped) = (0usize, 0usize);
    for en in entries(&cd, count)? {
        if cancel.load(Ordering::SeqCst) { return Err("cancelled".into()); }
        let name = &en.name;
        if en.flags & 1 != 0 { return Err(format!("{name}: encrypted entries aren't supported")); }
        let rel = safe_path(name).ok_or_else(|| format!("unsafe path in zip: {name}"))?;
        let out = dest.join(&rel);
        if name.ends_with('/') || name.ends_with('\\') { fs::create_dir_all(&out).map_err(|e| e.to_string())?; continue; }
        if skip(name) { skipped += 1; continue; }
        // local header: its name and extra field lengths can differ from the directory's
        let mut lh = [0u8; 30];
        f.seek(SeekFrom::Start(en.local)).map_err(|e| e.to_string())?;
        f.read_exact(&mut lh).map_err(|e| e.to_string())?;
        if rd32(&lh, 0) != 0x0403_4b50 { return Err(format!("{name}: damaged zip entry")); }
        let data_at = en.local + 30 + rd16(&lh, 26) as u64 + rd16(&lh, 28) as u64;
        let mut comp = vec![0u8; en.csize as usize];
        f.seek(SeekFrom::Start(data_at)).map_err(|e| e.to_string())?;
        f.read_exact(&mut comp).map_err(|e| format!("{name}: {e}"))?;
        let data = match en.method {
            0 => comp,
            8 => miniz_oxide::inflate::decompress_to_vec_with_limit(&comp, (en.size as usize).max(1)).map_err(|e| format!("{name}: {e:?}"))?,
            m => return Err(format!("{name}: compression method {m} isn't supported")),
        };
        if data.len() as u64 != en.size || crc32(&data) != en.crc { return Err(format!("{name}: damaged (size or checksum)")); }
        if let Some(dir) = out.parent() { fs::create_dir_all(dir).map_err(|e| format!("{}: {e}", dir.display()))?; }
        fs::write(&out, &data).map_err(|e| format!("{}: {e}", out.display()))?;
        files += 1;
    }
    Ok((files, skipped))
}

// ---------------- downloading only part of a zip ----------------

/// "bytes 1000-1999/109297328" -> (1000, 1999, 109297328)
pub fn content_range(v: &str) -> Option<(u64, u64, u64)> {
    let r = v.trim().strip_prefix("bytes ")?;
    let (span, total) = r.split_once('/')?;
    let (a, b) = span.split_once('-')?;
    let (a, b, t) = (a.trim().parse().ok()?, b.trim().parse().ok()?, total.trim().parse().ok()?);
    if a > b || b >= t { return None; }
    Some((a, b, t))
}

/// The parts of the zip to fetch: for each entry that isn't skipped, from its local header to the next entry (or the
/// directory), with touching parts joined. Entries are laid out one after another, so this is exactly their bytes.
pub fn needed_spans(list: &[Entry], cd_off: u64, skip: &dyn Fn(&str) -> bool) -> Result<(Vec<(u64, u64)>, usize), String> {
    let mut order: Vec<&Entry> = list.iter().collect();
    order.sort_by_key(|e| e.local);
    let mut spans: Vec<(u64, u64)> = Vec::new();
    let mut skipped = 0usize;
    for (i, e) in order.iter().enumerate() {
        let end = order.get(i + 1).map_or(cd_off, |n| n.local);
        if end < e.local || end > cd_off { return Err("damaged zip directory".into()); }
        let is_dir = e.name.ends_with('/') || e.name.ends_with('\\');
        if !is_dir && skip(&e.name) { skipped += 1; continue; }
        match spans.last_mut() {
            Some(last) if last.1 == e.local => last.1 = end,
            _ => spans.push((e.local, end)),
        }
    }
    Ok((spans.into_iter().filter(|s| s.1 > s.0).collect(), skipped))
}

async fn get_range(c: &reqwest::Client, req: &Request, range: String) -> Result<reqwest::Response, String> {
    let mut rb = c.get(&req.url).header("Range", range);
    if let Some(a) = &req.accept { rb = rb.header("Accept", a.as_str()); }
    rb.send().await.map_err(|e| describe(&e))
}

/// Downloads only what isn't skipped into a file the zip's full size (the left-out parts stay empty), then unpacks it.
/// Ok(None): the server doesn't do ranges, so the caller downloads the whole zip.
async fn ranged(job: &Job, req: &Request, c: &reqwest::Client, path: &Path, dir: &Path) -> Result<Option<usize>, String> {
    // the zip's size from its first byte (GitHub's file servers don't take "the last n bytes" ranges), then its end.
    // Anything but a proper partial answer: the caller downloads the whole zip (and reports any real error then).
    let first = get_range(c, req, "bytes=0-0".into()).await?;
    let status = first.status().as_u16();
    job.status.store(status as i32, Ordering::SeqCst);
    let size = first.headers().get("content-range").and_then(|v| v.to_str().ok()).and_then(content_range);
    drop(first);
    let total = match (status, size) { (206, Some((0, 0, t))) => t, _ => return Ok(None) };
    let start = total.saturating_sub(131_072);
    let resp = get_range(c, req, format!("bytes={}-{}", start, total - 1)).await?;
    let got = resp.headers().get("content-range").and_then(|v| v.to_str().ok()).and_then(content_range);
    if resp.status().as_u16() != 206 || got != Some((start, total - 1, total)) { return Ok(None); }
    let tail = resp.bytes().await.map_err(|e| describe(&e))?.to_vec();
    if start + tail.len() as u64 != total { return Err("download cut short (zip directory)".into()); }
    let (count, cd_size, cd_off) = eocd(&tail)?;
    if cd_off + cd_size > total { return Err("damaged zip directory".into()); }
    // the region from the directory to the end; fetch the front of the directory if the tail didn't reach it
    let mut region = tail;
    let mut region_at = start;
    if cd_off < start {
        let r = get_range(c, req, format!("bytes={}-{}", cd_off, start - 1)).await?;
        let got = r.headers().get("content-range").and_then(|v| v.to_str().ok()).and_then(content_range);
        if r.status().as_u16() != 206 || got.map(|g| (g.0, g.1)) != Some((cd_off, start - 1)) { return Err("the server sent the wrong part of the zip".into()); }
        let mut front = r.bytes().await.map_err(|e| describe(&e))?.to_vec();
        if front.len() as u64 != start - cd_off { return Err("download cut short (zip directory)".into()); }
        front.extend_from_slice(&region);
        region = front;
        region_at = cd_off;
    }
    let cd = &region[(cd_off - region_at) as usize..(cd_off - region_at + cd_size) as usize];
    let list = entries(cd, count)?;
    let skip = music_skipper(&req.skip_music);
    let (spans, skipped) = needed_spans(&list, cd_off, &skip)?;
    let want: u64 = spans.iter().map(|s| s.1 - s.0).sum::<u64>() + region.len() as u64;
    job.total.store(want as i64, Ordering::SeqCst);
    job.received.store(region.len() as i64, Ordering::SeqCst);
    job.skipped.store(skipped as i64, Ordering::SeqCst);
    if let Some(d) = path.parent() { fs::create_dir_all(d).map_err(|e| format!("{}: {e}", d.display()))?; }
    let part = path.with_extension("part");
    let written: Result<(), String> = async {
        let mut f = File::create(&part).map_err(|e| format!("{}: {e}", part.display()))?;
        f.set_len(total).map_err(|e| format!("{}: {e}", part.display()))?;
        f.seek(SeekFrom::Start(region_at)).map_err(|e| e.to_string())?;
        f.write_all(&region).map_err(|e| format!("{}: {e}", part.display()))?;
        let mut got = region.len() as i64;
        for (a, b) in &spans {
            let mut r = get_range(c, req, format!("bytes={}-{}", a, b - 1)).await?;
            let cr = r.headers().get("content-range").and_then(|v| v.to_str().ok()).and_then(content_range);
            if r.status().as_u16() != 206 || cr.map(|g| (g.0, g.1, g.2)) != Some((*a, b - 1, total)) { return Err("the server sent the wrong part of the zip".to_string()); }
            f.seek(SeekFrom::Start(*a)).map_err(|e| e.to_string())?;
            let mut n = 0u64;
            while let Some(chunk) = r.chunk().await.map_err(|e| describe(&e))? {
                if job.cancel.load(Ordering::SeqCst) { return Err("cancelled".to_string()); }
                if n + chunk.len() as u64 > b - a { return Err("the server sent too much".to_string()); }
                f.write_all(&chunk).map_err(|e| format!("{}: {e}", part.display()))?;
                n += chunk.len() as u64;
                got += chunk.len() as i64;
                job.received.store(got, Ordering::SeqCst);
            }
            if n != b - a { return Err(format!("download cut short ({n} of {} bytes)", b - a)); }
        }
        f.flush().map_err(|e| e.to_string())?;
        Ok(())
    }.await;
    if let Err(e) = written { let _ = fs::remove_file(&part); return Err(e); }
    if path.exists() { fs::remove_file(path).map_err(|e| format!("{}: {e}", path.display()))?; }
    fs::rename(&part, path).map_err(|e| format!("{}: {e}", path.display()))?;
    let (n, left) = unzip_with(path, dir, &job.cancel, &skip)?;
    job.skipped.store(left as i64, Ordering::SeqCst);
    Ok(Some(n))
}
