// Geometry checks for the custom maps (run: mapprev --validate)
using System;
using System.Collections.Generic;
using System.Linq;
using DeckSplashRevival.MapGen;

static class Validate
{
    static List<V3[]> SolidTris(Geo g)
    {
        var list = new List<V3[]>();
        foreach (Batch b in g.Solid.Values)
            for (int t = 0; t < b.T.Count; t += 3) list.Add(new[] { b.P[b.T[t]], b.P[b.T[t + 1]], b.P[b.T[t + 2]] });
        Batch k = g.Blockers;    // collision-only surfaces (imported maps keep their own colliders)
        for (int t = 0; t < k.T.Count; t += 3) list.Add(new[] { k.P[k.T[t]], k.P[k.T[t + 1]], k.P[k.T[t + 2]] });
        return list;
    }

    // highest surface below p (vertical ray down); NaN if none within 'range'
    static float GroundBelow(List<V3[]> tris, V3 p, float range)
    {
        float best = float.NaN;
        foreach (var t in tris)
        {
            V3 a = t[0], b = t[1], c = t[2];
            float minx = Math.Min(a.x, Math.Min(b.x, c.x)), maxx = Math.Max(a.x, Math.Max(b.x, c.x));
            float minz = Math.Min(a.z, Math.Min(b.z, c.z)), maxz = Math.Max(a.z, Math.Max(b.z, c.z));
            if (p.x < minx || p.x > maxx || p.z < minz || p.z > maxz) continue;
            // barycentric in xz
            float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
            if (Math.Abs(d) < 1e-9f) continue;
            float l1 = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
            float l2 = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
            float l3 = 1 - l1 - l2;
            if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
            float y = l1 * a.y + l2 * b.y + l3 * c.y;
            if (y <= p.y + 0.01f && p.y - y <= range && (float.IsNaN(best) || y > best)) best = y;
        }
        return best;
    }

    static bool InKill(Geo g, V3 p)
    {
        foreach (BoxDef k in g.Kill)
            if (p.x > k.Min.x && p.x < k.Max.x && p.y > k.Min.y && p.y < k.Max.y && p.z > k.Min.z && p.z < k.Max.z) return true;
        return false;
    }

    public static int Run()
    {
        int problems = 0;
        foreach (MapDef m in Designs.All)
        {
            Geo g = m.Geometry;
            var tris = SolidTris(g);
            var issues = new List<string>();
            foreach (SpawnDef s in g.Spawns)
            {
                float y = GroundBelow(tris, s.Pos, 2f);
                if (float.IsNaN(y)) issues.Add("spawn without ground below " + s.Pos);
                if (InKill(g, s.Pos + new V3(0, 0.5f, 0))) issues.Add("spawn inside out-of-bounds " + s.Pos);
            }
            int spawn1 = g.Spawns.Count(s => s.Team == 1), spawn2 = g.Spawns.Count(s => s.Team == 2);
            if (spawn1 != 8 || spawn2 != 8) issues.Add("spawn count " + spawn1 + "/" + spawn2);
            if (g.HasLanding)
            {
                V3 p = g.Landing;
                float y = GroundBelow(tris, p, 1.2f);
                if (float.IsNaN(y)) issues.Add("landing zone without ground below " + p);
                else if (Math.Abs(p.y - 0.95f - y) > 0.05f) issues.Add("landing zone " + (p.y - 0.95f - y).ToString("0.00") + " m off the surface");
            }
            else issues.Add("no landing zone");
            // rideable surfaces must not be out of bounds
            int badPaint = 0;
            for (int t = 0; t < g.Paint.T.Count; t += 3)
            {
                V3 a = g.Paint.P[g.Paint.T[t]], b = g.Paint.P[g.Paint.T[t + 1]], c = g.Paint.P[g.Paint.T[t + 2]];
                V3 cen = (a + b + c) / 3f + new V3(0, 0.4f, 0);
                if (InKill(g, cen)) badPaint++;
            }
            if (badPaint > 0) issues.Add(badPaint + " paintable triangles inside out-of-bounds");
            int badRails = 0;
            foreach (RailDef r in g.Rails) foreach (V3 p in r.Pts) if (InKill(g, p + new V3(0, 0.3f, 0))) badRails++;
            if (badRails > 0) issues.Add(badRails + " rail points inside out-of-bounds");
            foreach (PropDef p in g.Props.Concat(g.Boosts))
            {
                float y = GroundBelow(tris, p.Pos + new V3(0, 0.05f, 0), 0.6f);
                if (float.IsNaN(y)) issues.Add(p.Template + " floating or buried at " + p.Pos);
                bool scenery = g.Props.Contains(p) && (p.Pos.x < m.PlayX0 + m.OffsetX - 2 || p.Pos.x > m.PlayX1 + m.OffsetX + 2 || p.Pos.z < m.PlayZ0 + m.OffsetZ - 2 || p.Pos.z > m.PlayZ1 + m.OffsetZ + 2);
                if (!scenery && InKill(g, p.Pos + new V3(0, 0.3f, 0))) issues.Add(p.Template + " inside out-of-bounds at " + p.Pos);
            }
            // paint grid covers +-64 m around the world origin
            float ext = 0;
            foreach (V3 p in g.Paint.P) ext = Math.Max(ext, Math.Max(Math.Abs(p.x), Math.Abs(p.z)));
            if (ext > 63.5f) issues.Add("paint surface reaches " + ext.ToString("0.0") + " m (grid is +-64)");
            int paintVerts = g.Paint.T.Count;
            if (paintVerts > 65000) issues.Add("paint mesh has " + paintVerts + " vertices (max 65k)");
            Console.WriteLine((issues.Count == 0 ? "OK   " : "FAIL ") + m.Name + $"  (paint verts {paintVerts}, max extent {ext:0.0} m, kill boxes {g.Kill.Count}, landing {(g.HasLanding ? g.Landing.ToString() : "-")})");
            foreach (string s in issues.Take(12)) Console.WriteLine("       " + s);
            problems += issues.Count;
        }
        return problems == 0 ? 0 : 2;
    }
}
