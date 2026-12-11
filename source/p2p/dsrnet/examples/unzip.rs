//! unzip <file.zip> <folder>: the library's own unpacking (to compare with other zip tools).
fn main() {
    let a: Vec<String> = std::env::args().collect();
    let n = dsr_net::fetch::unzip(std::path::Path::new(&a[1]), std::path::Path::new(&a[2]), &std::sync::atomic::AtomicBool::new(false)).expect("unzip");
    println!("{n} files");
}
