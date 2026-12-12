import sys, collections, math
d = sys.argv[1]; mi = sys.argv[2]; top = int(sys.argv[3]) if len(sys.argv) > 3 else 25
rows = []
for l in open(f"{d}/{mi}.back"):
    p = l.split()
    rows.append(dict(i=int(p[0]), slot=p[1], kind=int(p[2]), hits=int(p[3]), vps=int(p[4]), c=tuple(map(float, p[5:8])), n=tuple(map(float, p[8:11])), mind=float(p[11]), frm=tuple(map(float, p[12:15]))))
# union-find by slot + distance 1.2 m
par = list(range(len(rows)))
def f(x):
    while par[x] != x: par[x] = par[par[x]]; x = par[x]
    return x
grid = collections.defaultdict(list)
for k, r in enumerate(rows):
    key = (r["slot"], int(math.floor(r["c"][0] / 1.2)), int(math.floor(r["c"][1] / 1.2)), int(math.floor(r["c"][2] / 1.2)))
    grid[key].append(k)
for key, ks in grid.items():
    s, x, y, z = key
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                for k2 in grid.get((s, x + dx, y + dy, z + dz), []):
                    for k in ks:
                        if math.dist(rows[k]["c"], rows[k2]["c"]) < 1.2: par[f(k)] = f(k2)
cl = collections.defaultdict(list)
for k in range(len(rows)): cl[f(k)].append(rows[k])
out = []
for ks in cl.values():
    h = sum(r["hits"] for r in ks); vp = max(r["vps"] for r in ks)
    mn = [min(r["c"][a] for r in ks) for a in range(3)]; mx = [max(r["c"][a] for r in ks) for a in range(3)]
    nn = collections.Counter(tuple(round(v, 1) for v in r["n"]) for r in ks).most_common(1)[0][0]
    best = min(ks, key=lambda r: r["mind"])
    out.append((h, ks[0]["slot"], ks[0]["kind"], len(ks), vp, mn, mx, nn, best["mind"], best["frm"]))
out.sort(reverse=True)
tot = sum(o[0] for o in out)
print(f"map {mi}: {len(out)} clusters, {tot} back hits")
for o in out[:top]:
    h, s, kind, n, vp, mn, mx, nn, md, fr = o
    print(f"{h:6d} {s:12s} {'solid' if kind==1 else 'decor' if kind==0 else 'block'} tris {n:4d} x {mn[0]:7.1f}..{mx[0]:6.1f} y {mn[1]:5.1f}..{mx[1]:5.1f} z {mn[2]:6.1f}..{mx[2]:6.1f} n {nn} near {md:5.1f} from ({fr[0]:.1f},{fr[1]:.1f},{fr[2]:.1f})")
