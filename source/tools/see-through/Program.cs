// Exports every custom map's triangles (render + collision) and the places a player rides, for the see-through check.
using System; using System.IO; using System.Collections.Generic; using DeckSplashRevival.MapGen;
static class Program
{
    static int Main(string[] args)
    {
        string here = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../"));
        string res = Path.GetFullPath(Path.Combine(here, "../../res")), outDir = args.Length > 0 ? args[0] : Path.Combine(here, "out");
        Directory.CreateDirectory(outDir);
        Designs.Resource = n => { string f = Path.Combine(res, n); return File.Exists(f) ? File.ReadAllBytes(f) : null; };
        int mi = 0;
        foreach (MapDef m in Designs.All)
        {
            Geo g = m.Geometry;
            var slots = new List<string>();
            using (var w = new BinaryWriter(File.Create(Path.Combine(outDir, mi + ".tri"))))
            {
                var all = new List<(string, Batch, int)>();
                foreach (var kv in g.Solid) all.Add((kv.Key, kv.Value, 1));
                foreach (var kv in g.Decor) all.Add((kv.Key, kv.Value, 0));
                all.Add(("_blocker", g.Blockers, 2));
                int n = 0; foreach (var a in all) n += a.Item2.T.Count / 3;
                w.Write(n);
                foreach (var a in all)
                {
                    int sid = slots.IndexOf(a.Item1); if (sid < 0) { slots.Add(a.Item1); sid = slots.Count - 1; }
                    Batch b = a.Item2;
                    for (int t = 0; t < b.T.Count; t += 3)
                    {
                        for (int k = 0; k < 3; k++) { V3 p = b.P[b.T[t + k]]; w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                        w.Write(sid); w.Write(a.Item3);
                    }
                }
            }
            using (var w = new StreamWriter(Path.Combine(outDir, mi + ".view")))
            {
                Batch p = g.Paint;
                for (int t = 0; t < p.T.Count; t += 3)
                {
                    V3 a = p.P[p.T[t]], b = p.P[p.T[t + 1]], c = p.P[p.T[t + 2]];
                    float area = V3.Cross(b - a, c - a).Len * 0.5f;
                    w.WriteLine("P {0} {1} {2} {3} {4} {5} {6} {7} {8} {9}", a.x, a.y, a.z, b.x, b.y, b.z, c.x, c.y, c.z, area);
                }
                foreach (SpawnDef s in g.Spawns) w.WriteLine("S {0} {1} {2}", s.Pos.x, s.Pos.y, s.Pos.z);
                foreach (V3 q in g.BotPoints) w.WriteLine("B {0} {1} {2}", q.x, q.y, q.z);
                foreach (RailDef r in g.Rails) foreach (V3 q in r.Pts) w.WriteLine("R {0} {1} {2}", q.x, q.y, q.z);
            }
            File.WriteAllLines(Path.Combine(outDir, mi + ".slots"), slots);
            Console.WriteLine(mi + " " + m.Name + " base=" + m.Base + " floor=" + m.FloorY + " off=" + m.OffsetX + "," + m.OffsetZ + " tris=" + (new FileInfo(Path.Combine(outDir, mi + ".tri")).Length - 4) / 44 + " clear=" + m.ClearX0 + ".." + m.ClearX1 + "," + m.ClearZ0 + ".." + m.ClearZ1);
            mi++;
        }
        return 0;
    }
}
