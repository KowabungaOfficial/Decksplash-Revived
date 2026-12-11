//! getfile <url> [--accept A] [--file F] [--unzip D] [--skip "Artist - Song.mp3"]... [--max N] [--root extra-roots.pem]
//! One download through the library, as the game's updater does it; prints the job's final JSON (without a long body).
fn main() {
    let a: Vec<String> = std::env::args().collect();
    let mut req = dsr_net::fetch::Request { url: a[1].clone(), max_bytes: 1 << 20, ..Default::default() };
    let mut i = 2;
    while i + 1 < a.len() {
        let v = a[i + 1].clone();
        match a[i].as_str() {
            "--accept" => req.accept = Some(v),
            "--file" => req.file = Some(v.into()),
            "--unzip" => req.unzip = Some(v.into()),
            "--max" => req.max_bytes = v.parse().unwrap(),
            "--skip" => req.skip_music.push(v),
            "--root" => req.extra_root_pem = Some(std::fs::read_to_string(v).unwrap()),
            "--body" => {}
            _ => panic!("unknown {}", a[i]),
        }
        i += 2;
    }
    let body_to = a.iter().position(|x| x == "--body").map(|p| a[p + 1].clone());
    let (_, job) = dsr_net::fetch::start(req);
    let t = std::time::Instant::now();
    loop {
        std::thread::sleep(std::time::Duration::from_millis(200));
        let mut v = job.to_json();
        if v["state"] != "running" {
            if let (Some(p), Some(b)) = (&body_to, v["body"].as_str()) { std::fs::write(p, b).unwrap(); }
            if let Some(b) = v["body"].as_str() { if b.len() > 200 { v["body"] = serde_json::json!(format!("({} chars)", b.len())); } }
            println!("{} after {:.1} s", v, t.elapsed().as_secs_f32());
            break;
        }
    }
}
