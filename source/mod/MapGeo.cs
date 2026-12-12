// Decksplash Revived - custom map geometry kernel.
// Pure C# (no UnityEngine types) so the same code builds the maps in game and in the offline preview tool.
// Conventions: y is up, maps are laid out on x/z. Yaw is in degrees, clockwise seen from above (Unity style):
// yaw 0 faces +z, yaw 90 faces +x. Triangles are emitted so that Cross(b - a, c - a) points to the visible side.
using System;
using System.Collections.Generic;

namespace DeckSplashRevival.MapGen
{
    public struct V2
    {
        public float x, y;
        public V2(float x, float y) { this.x = x; this.y = y; }
        public static V2 operator +(V2 a, V2 b) { return new V2(a.x + b.x, a.y + b.y); }
        public static V2 operator -(V2 a, V2 b) { return new V2(a.x - b.x, a.y - b.y); }
        public static V2 operator *(V2 a, float s) { return new V2(a.x * s, a.y * s); }
        public static V2 operator *(float s, V2 a) { return new V2(a.x * s, a.y * s); }
        public float Len { get { return (float)Math.Sqrt(x * x + y * y); } }
        public V2 Norm { get { float l = Len; return l > 1e-8f ? new V2(x / l, y / l) : new V2(0, 1); } }
        public static float Cross(V2 a, V2 b) { return a.x * b.y - a.y * b.x; }
        public static float Dot(V2 a, V2 b) { return a.x * b.x + a.y * b.y; }
        public static V2 Dir(float yawDeg) { double r = yawDeg * Math.PI / 180.0; return new V2((float)Math.Sin(r), (float)Math.Cos(r)); }
        public override string ToString() { return "(" + x.ToString("0.##") + "," + y.ToString("0.##") + ")"; }
    }

    public struct V3
    {
        public float x, y, z;
        public V3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public V3(V2 p, float y) { x = p.x; this.y = y; z = p.y; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static V3 operator -(V3 a) { return new V3(-a.x, -a.y, -a.z); }
        public static V3 operator *(V3 a, float s) { return new V3(a.x * s, a.y * s, a.z * s); }
        public static V3 operator *(float s, V3 a) { return new V3(a.x * s, a.y * s, a.z * s); }
        public static V3 operator /(V3 a, float s) { return new V3(a.x / s, a.y / s, a.z / s); }
        public static float Dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public float Len { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public V3 Norm { get { float l = Len; return l > 1e-8f ? this / l : new V3(0, 1, 0); } }
        public V2 XZ { get { return new V2(x, z); } }
        public static readonly V3 Up = new V3(0, 1, 0);
        public static V3 Lerp(V3 a, V3 b, float t) { return a + (b - a) * t; }
        public override string ToString() { return "(" + x.ToString("0.##") + "," + y.ToString("0.##") + "," + z.ToString("0.##") + ")"; }
    }

    /// <summary>Rotation about y (yaw, degrees) followed by a translation on x/z and y.</summary>
    public struct Xf
    {
        public float Yaw, Tx, Ty, Tz;
        float _c, _s; bool _init;
        public static Xf Identity { get { return Make(0, 0, 0, 0); } }
        public static Xf Make(float yaw, float tx, float ty, float tz)
        {
            Xf f = new Xf(); f.Yaw = yaw; f.Tx = tx; f.Ty = ty; f.Tz = tz;
            double r = yaw * Math.PI / 180.0; f._c = (float)Math.Cos(r); f._s = (float)Math.Sin(r); f._init = true;
            // snap exact quarter turns so mirrored halves line up to the millimetre
            if (Math.Abs(f._c) < 1e-6f) f._c = 0; if (Math.Abs(f._s) < 1e-6f) f._s = 0;
            if (Math.Abs(Math.Abs(f._c) - 1) < 1e-6f) f._c = Math.Sign(f._c); if (Math.Abs(Math.Abs(f._s) - 1) < 1e-6f) f._s = Math.Sign(f._s);
            return f;
        }
        public V3 P(V3 p) { if (!_init) return p; return new V3(p.x * _c + p.z * _s + Tx, p.y + Ty, -p.x * _s + p.z * _c + Tz); }
        public V3 D(V3 d) { if (!_init) return d; return new V3(d.x * _c + d.z * _s, d.y, -d.x * _s + d.z * _c); }
    }

    /// <summary>Triangles for one material slot.</summary>
    /// <summary>1.9.22: a rotation (columns are where x, y and z go).</summary>
    public struct M3
    {
        public V3 X, Y, Z;
        public M3(V3 x, V3 y, V3 z) { X = x; Y = y; Z = z; }
        public V3 Mul(V3 v) { return X * v.x + Y * v.y + Z * v.z; }
        public static M3 Identity { get { return new M3(new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1)); } }
        public static M3 operator *(M3 a, M3 b) { return new M3(a.Mul(b.X), a.Mul(b.Y), a.Mul(b.Z)); }
        /// <summary>Yaw about y (V2.Dir convention: 0 = +z, 90 = +x), then pitch about the new x, then roll about z; degrees.</summary>
        public static M3 Euler(float yaw, float pitch = 0, float roll = 0)
        {
            double y = yaw * Math.PI / 180, p = pitch * Math.PI / 180, r = roll * Math.PI / 180;
            M3 Y = new M3(new V3((float)Math.Cos(y), 0, -(float)Math.Sin(y)), new V3(0, 1, 0), new V3((float)Math.Sin(y), 0, (float)Math.Cos(y)));
            M3 P = new M3(new V3(1, 0, 0), new V3(0, (float)Math.Cos(p), (float)Math.Sin(p)), new V3(0, -(float)Math.Sin(p), (float)Math.Cos(p)));
            M3 R = new M3(new V3((float)Math.Cos(r), (float)Math.Sin(r), 0), new V3(-(float)Math.Sin(r), (float)Math.Cos(r), 0), new V3(0, 0, 1));
            return Y * P * R;
        }
        /// <summary>Turns +y onto 'up' (shortest way), then yaws about it.</summary>
        public static M3 UpYaw(V3 up, float yaw)
        {
            V3 u = up.Norm;
            V3 f = Math.Abs(u.y) > 0.99f ? new V3(0, 0, 1) : V3.Cross(new V3(1, 0, 0), u).Norm;
            V3 x = V3.Cross(u, f).Norm; f = V3.Cross(x, u).Norm;
            return new M3(x, u, f) * Euler(yaw);
        }
    }

    public sealed class Batch
    {
        public readonly List<V3> P = new List<V3>();
        public readonly List<V3> N = new List<V3>();
        public readonly List<V2> UV = new List<V2>();
        public readonly List<int> T = new List<int>();
        public int Add(V3 p, V3 n, V2 uv) { P.Add(p); N.Add(n); UV.Add(uv); return P.Count - 1; }
        public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
        public int TriCount { get { return T.Count / 3; } }
    }

    public sealed class RailDef { public List<V3> Pts = new List<V3>(); public string Style = "rail"; public bool Posts = true; public float PostBase = float.NaN; public float PostEvery = 3.2f; }
    public sealed class PropDef
    {
        public string Template; public V3 Pos; public float Yaw; public float Scale = 1f;
        /// <summary>1.9.21: tilted so the template's up axis follows Up (boosts on slopes); Yaw still turns it.</summary>
        public bool Tilted; public V3 Up = new V3(0, 1, 0);
    }
    public sealed class SpawnDef { public int Team; public V3 Pos; public float Yaw; }
    public sealed class BoxDef { public V3 Min, Max; public BoxDef(V3 a, V3 b) { Min = new V3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)); Max = new V3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z)); } }

    /// <summary>Everything a custom map needs: meshes by material slot, paint surfaces, rails, props, spawns, kill zones.</summary>
    public sealed class Geo
    {
        public readonly Dictionary<string, Batch> Solid = new Dictionary<string, Batch>();   // rendered + collision
        public readonly Dictionary<string, Batch> Decor = new Dictionary<string, Batch>();   // rendered only
        public readonly Batch Blockers = new Batch();                                         // collision only (invisible)
        public readonly Batch Paint = new Batch();                                            // paintable surfaces
        public readonly List<RailDef> Rails = new List<RailDef>();
        public readonly List<PropDef> Props = new List<PropDef>();
        public readonly List<PropDef> Boosts = new List<PropDef>();
        public readonly List<SpawnDef> Spawns = new List<SpawnDef>();
        public readonly List<BoxDef> Kill = new List<BoxDef>();
        public readonly List<V3> BotPoints = new List<V3>();
        public bool HasLanding;
        public V3 Landing;                                                                    // landing-zone objective (world)
        public Xf X = Xf.Identity;
        public bool PaintOn = true;
        public bool DecorMode;      // route geometry to render-only batches (flat floor art, trims)
        public bool Bottoms;        // 1.9.25: every block gets an underside too (free-standing props, seen from below)

        Batch Get(string slot, bool solid)
        {
            Dictionary<string, Batch> d = solid && !DecorMode ? Solid : Decor;
            Batch b;
            if (!d.TryGetValue(slot, out b)) { b = new Batch(); d[slot] = b; }
            return b;
        }

        // ---------------- low level ----------------
        static V2 BoxUV(V3 p, V3 n)
        {
            float ax = Math.Abs(n.x), ay = Math.Abs(n.y), az = Math.Abs(n.z);
            if (ay >= ax && ay >= az) return new V2(p.x, p.z);
            if (ax >= az) return new V2(n.x > 0 ? -p.z : p.z, p.y);
            return new V2(n.z > 0 ? p.x : -p.x, p.y);
        }

        /// <summary>Emit a triangle in world space with the given visible-side normal (auto-winds).</summary>
        void TriW(Batch b, V3 a, V3 c, V3 d, V3 na, V3 nc, V3 nd, V2 ua, V2 uc, V2 ud, V3 face)
        {
            V3 cr = V3.Cross(c - a, d - a);
            if (cr.Len < 1e-7f) return;
            int ia = b.Add(a, na, ua), ic = b.Add(c, nc, uc), id = b.Add(d, nd, ud);
            if (V3.Dot(cr, face) >= 0) b.Tri(ia, ic, id); else b.Tri(ia, id, ic);
        }

        void PaintTri(V3 a, V3 c, V3 d, V3 na, V3 nc, V3 nd, V3 face)
        {
            if (!PaintOn || DecorMode) return;
            TriW(Paint, a, c, d, na, nc, nd, new V2(0, 0), new V2(0, 0), new V2(0, 0), face);
        }

        /// <summary>Planar polygon (any simple polygon, local coords) facing 'outward'.</summary>
        public void Poly(string slot, IList<V3> ptsLocal, V3 outwardLocal, bool paint, bool solid = true, float uvScale = 1f)
        {
            int n = ptsLocal.Count;
            if (n < 3) return;
            V3[] w = new V3[n];
            for (int i = 0; i < n; i++) w[i] = X.P(ptsLocal[i]);
            V3 face = X.D(outwardLocal).Norm;
            // 2D basis on the plane for triangulation
            V3 ax = Math.Abs(face.y) > 0.9f ? new V3(1, 0, 0) : V3.Cross(V3.Up, face).Norm;
            V3 ay = V3.Cross(face, ax).Norm;
            V2[] p2 = new V2[n];
            for (int i = 0; i < n; i++) p2[i] = new V2(V3.Dot(w[i], ax), V3.Dot(w[i], ay));
            List<int> tris = Triangulate(p2);
            Batch b = solid ? Get(slot, true) : Get(slot, false);
            for (int t = 0; t < tris.Count; t += 3)
            {
                V3 a = w[tris[t]], c = w[tris[t + 1]], d = w[tris[t + 2]];
                TriW(b, a, c, d, face, face, face, BoxUV(a, face) * uvScale, BoxUV(c, face) * uvScale, BoxUV(d, face) * uvScale, face);
                if (paint) PaintTri(a, c, d, face, face, face, face);
            }
        }

        public void Quad(string slot, V3 a, V3 b, V3 c, V3 d, V3 outward, bool paint, bool solid = true)
        {
            Poly(slot, new[] { a, b, c, d }, outward, paint, solid);
        }

        /// <summary>Smooth surface from a grid of points (local coords) with per-vertex normals and explicit uvs.</summary>
        public void Grid(string slot, V3[,] pos, V3[,] nrm, V2[,] uv, bool paint, bool solid = true)
        {
            int nu = pos.GetLength(0), nv = pos.GetLength(1);
            Batch b = Get(slot, solid);
            V3[,] wp = new V3[nu, nv]; V3[,] wn = new V3[nu, nv];
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { wp[i, j] = X.P(pos[i, j]); wn[i, j] = X.D(nrm[i, j]).Norm; }
            for (int i = 0; i < nu - 1; i++)
                for (int j = 0; j < nv - 1; j++)
                {
                    V3 p00 = wp[i, j], p10 = wp[i + 1, j], p11 = wp[i + 1, j + 1], p01 = wp[i, j + 1];
                    V3 n00 = wn[i, j], n10 = wn[i + 1, j], n11 = wn[i + 1, j + 1], n01 = wn[i, j + 1];
                    V3 face = (n00 + n10 + n11 + n01).Norm;
                    TriW(b, p00, p10, p11, n00, n10, n11, uv[i, j], uv[i + 1, j], uv[i + 1, j + 1], face);
                    TriW(b, p00, p11, p01, n00, n11, n01, uv[i, j], uv[i + 1, j + 1], uv[i, j + 1], face);
                    if (paint)
                    {
                        PaintTri(p00, p10, p11, n00, n10, n11, face);
                        PaintTri(p00, p11, p01, n00, n11, n01, face);
                    }
                }
        }

        // ---------------- polygon triangulation (ear clipping) ----------------
        public static float Area(IList<V2> p)
        {
            float a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += p[j].x * p[i].y - p[i].x * p[j].y;
            return a * 0.5f;
        }

        static bool InTri(V2 p, V2 a, V2 b, V2 c)
        {
            float d1 = V2.Cross(b - a, p - a), d2 = V2.Cross(c - b, p - b), d3 = V2.Cross(a - c, p - c);
            bool neg = d1 < -1e-6f || d2 < -1e-6f || d3 < -1e-6f, pos = d1 > 1e-6f || d2 > 1e-6f || d3 > 1e-6f;
            return !(neg && pos);
        }

        public static List<int> Triangulate(IList<V2> p)
        {
            List<int> res = new List<int>();
            int n = p.Count;
            if (n < 3) return res;
            List<int> idx = new List<int>();
            bool ccw = Area(p) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int k = 0; k < idx.Count; k++)
                {
                    int i0 = idx[(k + idx.Count - 1) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                    V2 a = p[i0], b = p[i1], c = p[i2];
                    float cr = V2.Cross(b - a, c - b);
                    if (cr <= 1e-7f) continue;   // reflex or degenerate
                    bool inside = false;
                    for (int m = 0; m < idx.Count && !inside; m++)
                    {
                        int q = idx[m];
                        if (q == i0 || q == i1 || q == i2) continue;
                        if (InTri(p[q], a, b, c)) inside = true;
                    }
                    if (inside) continue;
                    res.Add(i0); res.Add(i1); res.Add(i2);
                    idx.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // degenerate leftovers: drop a collinear vertex
                    bool removed = false;
                    for (int k = 0; k < idx.Count && !removed; k++)
                    {
                        int i0 = idx[(k + idx.Count - 1) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                        if (Math.Abs(V2.Cross(p[i1] - p[i0], p[i2] - p[i1])) <= 1e-5f) { idx.RemoveAt(k); removed = true; }
                    }
                    if (!removed) break;
                }
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[1]); res.Add(idx[2]); }
            return res;
        }

        // ---------------- shapes (all coordinates local to X) ----------------
        public static List<V2> Rect(float x0, float z0, float x1, float z1)
        {
            return new List<V2> { new V2(x0, z0), new V2(x1, z0), new V2(x1, z1), new V2(x0, z1) };
        }

        public static List<V2> RoundRect(float x0, float z0, float x1, float z1, float r, int segs = 6)
        {
            List<V2> pts = new List<V2>();
            r = Math.Min(r, Math.Min((x1 - x0) / 2, (z1 - z0) / 2));
            V2[] centers = { new V2(x1 - r, z0 + r), new V2(x1 - r, z1 - r), new V2(x0 + r, z1 - r), new V2(x0 + r, z0 + r) };
            float[] start = { 180, 90, 0, 270 };   // yaw convention: dir = (sin, cos)
            for (int c = 0; c < 4; c++)
                for (int i = 0; i <= segs; i++)
                {
                    float a = start[c] - 90f * i / segs;
                    pts.Add(centers[c] + V2.Dir(a) * r);
                }
            return pts;
        }

        public static List<V2> Circle(V2 c, float r, int segs, float a0 = 0, float a1 = 360)
        {
            List<V2> pts = new List<V2>();
            bool full = Math.Abs(a1 - a0) >= 359.9f;
            int n = full ? segs : segs + 1;
            for (int i = 0; i < n; i++) pts.Add(c + V2.Dir(a0 + (a1 - a0) * i / segs) * r);
            return pts;
        }

        public static List<V2> RegularPoly(V2 c, float r, int sides, float rot = 0)
        {
            return Circle(c, r, sides, rot, rot + 360);
        }

        public static List<V2> Offset(IList<V2> poly, float d)
        {
            // miter offset of a simple polygon (positive = grow)
            List<V2> res = new List<V2>();
            bool ccw = Area(poly) > 0;
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                V2 prev = poly[(i + n - 1) % n], cur = poly[i], next = poly[(i + 1) % n];
                V2 e1 = (cur - prev).Norm, e2 = (next - cur).Norm;
                V2 n1 = ccw ? new V2(e1.y, -e1.x) : new V2(-e1.y, e1.x);
                V2 n2 = ccw ? new V2(e2.y, -e2.x) : new V2(-e2.y, e2.x);
                V2 m = (n1 + n2).Norm;
                float cos = V2.Dot(m, n1);
                if (cos < 0.25f) cos = 0.25f;
                res.Add(cur + m * (d / cos));
            }
            return res;
        }

        /// <summary>Vertical extrusion: flat top at y1 (paintable), walls down to y0.</summary>
        public void Prism(string top, string side, IList<V2> polyIn, float y0, float y1, bool paintTop = true, bool walls = true, bool bottom = false)
        {
            List<V2> poly = new List<V2>();
            foreach (V2 p in polyIn) if (poly.Count == 0 || (p - poly[poly.Count - 1]).Len > 1e-3f) poly.Add(p);
            while (poly.Count > 2 && (poly[0] - poly[poly.Count - 1]).Len <= 1e-3f) poly.RemoveAt(poly.Count - 1);
            int n = poly.Count;
            if (n < 3) return;
            List<V3> topPts = new List<V3>();
            for (int i = 0; i < n; i++) topPts.Add(new V3(poly[i], y1));
            if (top != null) Poly(top, topPts, V3.Up, paintTop);
            if (bottom && top != null)
            {
                List<V3> bot = new List<V3>();
                for (int i = 0; i < n; i++) bot.Add(new V3(poly[i], y0));
                Poly(top, bot, new V3(0, -1, 0), false);
            }
            else if ((Bottoms || y0 > 0.2f) && (top ?? side) != null && y1 - y0 > 1e-3f)
            {
                // 1.9.25: a block off the ground (or a prop's) is seen from below too: give it an underside (render only)
                List<V3> bot = new List<V3>();
                for (int i = 0; i < n; i++) bot.Add(new V3(poly[i], y0));
                Poly(top ?? side, bot, new V3(0, -1, 0), false, false);
            }
            if (!walls || side == null || y1 - y0 < 1e-3f) return;
            bool ccw = Area(poly) > 0;
            float run = 0;
            Batch b = Get(side, true);
            for (int i = 0; i < n; i++)
            {
                V2 a = poly[i], c = poly[(i + 1) % n];
                V2 e = c - a; float len = e.Len;
                if (len < 1e-4f) continue;
                V2 o = ccw ? new V2(e.y, -e.x).Norm : new V2(-e.y, e.x).Norm;
                V3 face = X.D(new V3(o.x, 0, o.y));
                V3 p0 = X.P(new V3(a, y0)), p1 = X.P(new V3(c, y0)), p2 = X.P(new V3(c, y1)), p3 = X.P(new V3(a, y1));
                V2 u0 = new V2(run, y0), u1 = new V2(run + len, y0), u2 = new V2(run + len, y1), u3 = new V2(run, y1);
                TriW(b, p0, p1, p2, face, face, face, u0, u1, u2, face);
                TriW(b, p0, p2, p3, face, face, face, u0, u2, u3, face);
                run += len;
            }
        }

        public void Box(string top, string side, float x0, float z0, float x1, float z1, float y0, float y1, bool paintTop = true)
        {
            Prism(top, side, Rect(x0, z0, x1, z1), y0, y1, paintTop);
        }

        /// <summary>Oriented box: centre c, half sizes along its own right (hx) and forward (hz) axes, yaw.</summary>
        public void OBox(string top, string side, V2 c, float hx, float hz, float yaw, float y0, float y1, bool paintTop = true)
        {
            V2 f = V2.Dir(yaw), r = V2.Dir(yaw + 90);
            List<V2> p = new List<V2> { c - r * hx - f * hz, c + r * hx - f * hz, c + r * hx + f * hz, c - r * hx + f * hz };
            Prism(top, side, p, y0, y1, paintTop);
        }

        /// <summary>Wall segment from a to b (centre line), thickness t.</summary>
        public void Wall(string slot, V2 a, V2 b, float t, float y0, float y1, string top = null, bool paintTop = false)
        {
            V2 d = b - a; float len = d.Len;
            if (len < 1e-3f) return;
            float yaw = (float)(Math.Atan2(d.x, d.y) * 180.0 / Math.PI);
            OBox(top ?? slot, slot, (a + b) * 0.5f, t / 2, len / 2, yaw, y0, y1, paintTop);
        }

        // ---------------- profiles (s along the run, h height) ----------------
        public static List<V2> ProfLine(float len, float h0, float h1) { return new List<V2> { new V2(0, h0), new V2(len, h1) }; }

        /// <summary>Concave transition rising from flat: radius r from angle 0 to 'deg'.</summary>
        public static List<V2> ProfArc(float r, float deg, int segs, float h0 = 0)
        {
            List<V2> p = new List<V2>();
            for (int i = 0; i <= segs; i++)
            {
                double a = deg * Math.PI / 180.0 * i / segs;
                p.Add(new V2((float)(r * Math.Sin(a)), h0 + (float)(r * (1 - Math.Cos(a)))));
            }
            return p;
        }

        /// <summary>Quarter pipe of height h with transition radius r (r &gt;= h: the lip stays below vertical).</summary>
        public static List<V2> ProfQP(float h, float r, int segs = 12)
        {
            double maxA = Math.Acos(Math.Max(-1.0, Math.Min(1.0, 1.0 - h / r)));
            return ProfArc(r, (float)(maxA * 180.0 / Math.PI), segs);
        }

        /// <summary>Launch ramp: height h, curved so its end is 'deg' steep.</summary>
        public static List<V2> ProfKicker(float h, float deg, int segs = 8)
        {
            double a = deg * Math.PI / 180.0;
            float r = (float)(h / (1 - Math.Cos(a)));
            return ProfArc(r, deg, segs);
        }

        /// <summary>Straight bank of run 'len' and height h with rounded toe (radius tr).</summary>
        public static List<V2> ProfBank(float len, float h, float tr = 1.5f, int segs = 4)
        {
            // toe fillet of radius tr, then a straight line that ends exactly at (len, h)
            double ang = Math.Atan2(h, len);
            for (int it = 0; it < 30; it++)
            {
                double xe = tr * Math.Sin(ang), ye = tr * (1 - Math.Cos(ang));
                if (xe >= len || ye >= h) { ang = Math.Atan2(h, len); tr *= 0.5f; continue; }
                ang = Math.Atan2(h - ye, len - xe);
            }
            List<V2> p = new List<V2>();
            for (int i = 0; i <= segs; i++)
            {
                double a = ang * i / segs;
                p.Add(new V2((float)(tr * Math.Sin(a)), (float)(tr * (1 - Math.Cos(a)))));
            }
            p.Add(new V2(len, h));
            return p;
        }

        /// <summary>Flat-topped bump: bank up, flat, bank down (all along +s).</summary>
        public static List<V2> ProfHump(float up, float flat, float down, float h, float tr = 1.2f)
        {
            List<V2> p = ProfBank(up, h, tr);
            List<V2> d = ProfBank(down, h, tr);
            float end = up + flat + down;
            for (int i = d.Count - 1; i >= 0; i--)
            {
                V2 q = new V2(end - d[i].x, d[i].y);
                if ((q - p[p.Count - 1]).Len > 1e-3f) p.Add(q);
            }
            return p;
        }

        /// <summary>Sweep a profile across a width. origin = centre of the low edge, yaw = uphill direction.</summary>
        public void Sweep(string surf, string side, V2 origin, float yaw, float width, IList<V2> prof, float baseY,
                          bool paint = true, bool sides = true, bool back = true, int lateralSegs = 1, float uvRun = 0)
        {
            V2 f = V2.Dir(yaw), r = V2.Dir(yaw + 90);
            int n = prof.Count, m = Math.Max(1, lateralSegs);
            V3[,] pos = new V3[m + 1, n]; V3[,] nrm = new V3[m + 1, n]; V2[,] uv = new V2[m + 1, n];
            float[] arc = new float[n];
            for (int j = 1; j < n; j++) arc[j] = arc[j - 1] + (prof[j] - prof[j - 1]).Len;
            for (int j = 0; j < n; j++)
            {
                V2 t;
                if (j == 0) t = prof[1] - prof[0];
                else if (j == n - 1) t = prof[n - 1] - prof[n - 2];
                else t = (prof[j + 1] - prof[j - 1]);
                t = t.Norm;
                V2 n2 = new V2(-t.y, t.x);              // (ds, dh) rotated: points "up/back"
                if (n2.y < 0 || (Math.Abs(n2.y) < 1e-4f && n2.x > 0)) n2 = new V2(-n2.x, -n2.y);
                V3 nw = new V3(f.x * n2.x, n2.y, f.y * n2.x).Norm;
                for (int i = 0; i <= m; i++)
                {
                    float lat = -width / 2 + width * i / m;
                    V2 xz = origin + f * prof[j].x + r * lat;
                    pos[i, j] = new V3(xz, baseY + prof[j].y);
                    nrm[i, j] = nw;
                    uv[i, j] = new V2(lat + uvRun, arc[j]);
                }
            }
            Grid(surf, pos, nrm, uv, paint);
            if (side == null) return;
            float minH = 0;
            for (int j = 0; j < n; j++) minH = Math.Min(minH, prof[j].y);
            if (sides)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    List<V3> pts = new List<V3>();
                    for (int j = 0; j < n; j++) { V2 xz = origin + f * prof[j].x + r * (s * width / 2); pts.Add(new V3(xz, baseY + prof[j].y)); }
                    for (int j = n - 1; j >= 0; j--) { V2 xz = origin + f * prof[j].x + r * (s * width / 2); pts.Add(new V3(xz, baseY + minH)); }
                    // drop duplicate points where the profile touches the base
                    List<V3> clean = new List<V3>();
                    foreach (V3 q in pts) if (clean.Count == 0 || (q - clean[clean.Count - 1]).Len > 1e-4f) clean.Add(q);
                    if (clean.Count > 2 && (clean[0] - clean[clean.Count - 1]).Len < 1e-4f) clean.RemoveAt(clean.Count - 1);
                    if (clean.Count >= 3) Poly(side, clean, new V3(r.x * s, 0, r.y * s), false);
                }
            }
            if (back)
            {
                V2 e = prof[n - 1];
                if (e.y - minH > 1e-3f)
                {
                    V2 a = origin + f * e.x - r * (width / 2), b = origin + f * e.x + r * (width / 2);
                    Quad(side, new V3(a, baseY + minH), new V3(b, baseY + minH), new V3(b, baseY + e.y), new V3(a, baseY + e.y), new V3(f.x, 0, f.y), false);
                }
            }
        }

        /// <summary>Surface of revolution: profile points are (radius, y). Normal points to the open side (up).</summary>
        public void Revolve(string surf, V2 c, IList<V2> prof, float a0, float a1, int segs, bool paint = true, bool concave = true)
        {
            int n = prof.Count;
            V3[,] pos = new V3[segs + 1, n]; V3[,] nrm = new V3[segs + 1, n]; V2[,] uv = new V2[segs + 1, n];
            float[] arc = new float[n];
            for (int j = 1; j < n; j++) arc[j] = arc[j - 1] + (prof[j] - prof[j - 1]).Len;
            float rMean = 0; foreach (V2 q in prof) rMean += q.x; rMean /= n;
            for (int j = 0; j < n; j++)
            {
                V2 t = j == 0 ? prof[1] - prof[0] : j == n - 1 ? prof[n - 1] - prof[n - 2] : prof[j + 1] - prof[j - 1];
                t = t.Norm;
                V2 n2 = new V2(-t.y, t.x);              // (dr, dy)
                if (n2.y < 0 || (Math.Abs(n2.y) < 1e-4f && ((concave && n2.x > 0) || (!concave && n2.x < 0)))) n2 = new V2(-n2.x, -n2.y);
                for (int i = 0; i <= segs; i++)
                {
                    float a = a0 + (a1 - a0) * i / segs;
                    V2 d = V2.Dir(a);
                    pos[i, j] = new V3(c + d * prof[j].x, prof[j].y);
                    nrm[i, j] = new V3(d.x * n2.x, n2.y, d.y * n2.x).Norm;
                    uv[i, j] = new V2((float)((a - a0) * Math.PI / 180.0 * rMean), arc[j]);
                }
            }
            Grid(surf, pos, nrm, uv, paint);
        }

        /// <summary>Flat annulus sector (top surface) between radii, plus optional inner/outer walls down to y0.</summary>
        public void RingDeck(string top, string side, V2 c, float rIn, float rOut, float a0, float a1, int segs, float y0, float y1, bool paintTop = true, bool innerWall = true, bool outerWall = true)
        {
            bool full = Math.Abs(a1 - a0) >= 359.9f;
            List<V2> outer = Circle(c, rOut, segs, a0, a1), inner = Circle(c, rIn, segs, a0, a1);
            if (top != null)
            {
                // quads per segment (avoid concave triangulation of the full ring)
                int cnt = full ? segs : segs;
                for (int i = 0; i < cnt; i++)
                {
                    int i1 = (i + 1) % outer.Count;
                    if (!full && i + 1 >= outer.Count) break;
                    Quad(top, new V3(inner[i], y1), new V3(outer[i], y1), new V3(outer[i1], y1), new V3(inner[i1], y1), V3.Up, paintTop);
                }
            }
            if (side == null) return;
            int count = full ? segs : segs;
            for (int i = 0; i < count; i++)
            {
                int i1 = (i + 1) % outer.Count;
                if (!full && i + 1 >= outer.Count) break;
                if (outerWall)
                {
                    V2 mid = (outer[i] + outer[i1]) * 0.5f - c;
                    Quad(side, new V3(outer[i], y0), new V3(outer[i1], y0), new V3(outer[i1], y1), new V3(outer[i], y1), new V3(mid.x, 0, mid.y).Norm, false);
                }
                if (innerWall && rIn > 0.01f)
                {
                    V2 mid = c - (inner[i] + inner[i1]) * 0.5f;
                    Quad(side, new V3(inner[i], y0), new V3(inner[i1], y0), new V3(inner[i1], y1), new V3(inner[i], y1), new V3(mid.x, 0, mid.y).Norm, false);
                }
            }
            if (!full)
            {
                // end caps
                foreach (float a in new[] { a0, a1 })
                {
                    V2 d = V2.Dir(a), pi = c + d * rIn, po = c + d * rOut;
                    V2 tdir = V2.Dir(a == a0 ? a0 - 90 : a1 + 90);
                    Quad(side, new V3(pi, y0), new V3(po, y0), new V3(po, y1), new V3(pi, y1), new V3(tdir.x, 0, tdir.y), false);
                }
            }
        }

        // ---------------- 1.9: solids in any orientation (furniture, crayons, planets) ----------------

        /// <summary>Outline in the plane (o, u, v) extruded along d: faces at o and o + d ('face' slot), rim ('side' slot).</summary>
        public void Extrude(string face, string side, IList<V2> outline, V3 o, V3 u, V3 v, V3 d, bool paint = false)
        {
            int n = outline.Count;
            if (n < 3) return;
            V3 dn = d.Norm;
            List<V3> front = new List<V3>(), back = new List<V3>();
            V3 cen = new V3(0, 0, 0);
            foreach (V2 q in outline) { V3 p = o + u * q.x + v * q.y; front.Add(p); back.Add(p + d); cen = cen + p; }
            cen = cen / n;
            if (face != null) { Poly(face, front, -dn, paint); Poly(face, back, dn, paint); }
            if (side == null) return;
            // 1.9.25: which way is out comes from the outline's winding, so hollow outlines (arches) face the right way
            bool ccw = Area(outline) > 0;
            for (int i = 0; i < n; i++)
            {
                V3 a = front[i], b = front[(i + 1) % n];
                V3 e = b - a;
                if (e.Len < 1e-4f) continue;
                V2 e2 = outline[(i + 1) % n] - outline[i];
                V2 o2 = ccw ? new V2(e2.y, -e2.x) : new V2(-e2.y, e2.x);
                V3 outw = (u * o2.x + v * o2.y).Norm;
                Quad(side, a, b, b + d, a + d, outw, false);
            }
        }

        /// <summary>Cylinder (or cone when r1 differs) from centre a to centre b. Smooth sides with uvs in metres.</summary>
        public void Cylinder(string side, string cap, V3 a, V3 b, float r0, float r1, int sides, bool paint = false, float rot = 0, bool capA = true, bool capB = true)
        {
            V3 ax = b - a; float len = ax.Len;
            if (len < 1e-4f) return;
            V3 t = ax / len;
            V3 p = Math.Abs(t.y) > 0.9f ? new V3(1, 0, 0) : V3.Cross(V3.Up, t).Norm;
            V3 q = V3.Cross(t, p).Norm;
            V3[,] pos = new V3[sides + 1, 2]; V3[,] nrm = new V3[sides + 1, 2]; V2[,] uv = new V2[sides + 1, 2];
            float slope = (r0 - r1) / len;      // cone: normals tilt toward the narrow end
            float rm = (r0 + r1) * 0.5f;
            for (int i = 0; i <= sides; i++)
            {
                double ang = (rot + 360.0 * i / sides) * Math.PI / 180.0;
                V3 rad = p * (float)Math.Cos(ang) + q * (float)Math.Sin(ang);
                V3 nn = (rad + t * slope).Norm;
                pos[i, 0] = a + rad * r0; pos[i, 1] = b + rad * r1;
                nrm[i, 0] = nn; nrm[i, 1] = nn;
                float uu = (float)(2 * Math.PI * rm * i / sides);
                uv[i, 0] = new V2(uu, 0); uv[i, 1] = new V2(uu, len);
            }
            Grid(side, pos, nrm, uv, paint);
            if (cap == null) return;
            for (int e = 0; e < 2; e++)
            {
                float r = e == 0 ? r0 : r1;
                if (r < 1e-3f || (e == 0 && !capA) || (e == 1 && !capB)) continue;
                V3 c = e == 0 ? a : b;
                List<V3> ring = new List<V3>();
                for (int i = 0; i < sides; i++)
                {
                    double ang = (rot + 360.0 * i / sides) * Math.PI / 180.0;
                    ring.Add(c + (p * (float)Math.Cos(ang) + q * (float)Math.Sin(ang)) * r);
                }
                Poly(cap, ring, e == 0 ? -t : t, paint && t.y * (e == 0 ? -1 : 1) > 0.7f);
            }
        }

        /// <summary>Square-ish beam between two points (furniture legs, easel struts): width w across, thickness h.</summary>
        /// <summary>1.9.22: a surface of revolution about the local y axis through c. prof = (radius, height) from bottom
        /// to top; normals face away from the axis (towards it when inward). uLen: texture length once round (default: the
        /// circumference at the widest radius).</summary>
        public void Lathe(string slot, V3 c, IList<V2> prof, int segs, bool inward = false, float uLen = -1f, float a0 = 0, float a1 = 360)
        {
            int nv = prof.Count, nu = segs + 1;
            if (nv < 2) return;
            float rMax = 0; foreach (V2 q in prof) rMax = Math.Max(rMax, q.x);
            if (uLen <= 0) uLen = (float)(2 * Math.PI * rMax * (a1 - a0) / 360.0);
            float[] vAcc = new float[nv];
            for (int j = 1; j < nv; j++) vAcc[j] = vAcc[j - 1] + (prof[j] - prof[j - 1]).Len;
            V3[,] pos = new V3[nu, nv]; V3[,] nrm = new V3[nu, nv]; V2[,] uv = new V2[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                double ang = (a0 + (a1 - a0) * i / segs) * Math.PI / 180.0;
                V3 rad = new V3((float)Math.Sin(ang), 0, (float)Math.Cos(ang));
                for (int j = 0; j < nv; j++)
                {
                    V2 t = prof[Math.Min(j + 1, nv - 1)] - prof[Math.Max(j - 1, 0)];
                    V2 n2 = new V2(t.y, -t.x);
                    float l = n2.Len; n2 = l > 1e-6f ? n2 * (1f / l) : new V2(1, 0);
                    V3 n = rad * n2.x + new V3(0, n2.y, 0);
                    pos[i, j] = c + rad * prof[j].x + new V3(0, prof[j].y, 0);
                    nrm[i, j] = inward ? -n : n;
                    uv[i, j] = new V2(uLen * i / segs, vAcc[j]);
                }
            }
            Grid(slot, pos, nrm, uv, false);
        }

        /// <summary>1.9.22: a ring around the local y axis (lifebuoys, armillary rings, tyres). uLen: texture length once round.</summary>
        public void Torus(string slot, V3 c, float R, float r, int segU, int segV, float uLen = -1f, float a0 = 0, float a1 = 360)
        {
            if (uLen <= 0) uLen = (float)(2 * Math.PI * R * (a1 - a0) / 360.0);
            V3[,] pos = new V3[segU + 1, segV + 1]; V3[,] nrm = new V3[segU + 1, segV + 1]; V2[,] uv = new V2[segU + 1, segV + 1];
            for (int i = 0; i <= segU; i++)
            {
                double a = (a0 + (a1 - a0) * i / segU) * Math.PI / 180.0;
                V3 rad = new V3((float)Math.Sin(a), 0, (float)Math.Cos(a));
                for (int j = 0; j <= segV; j++)
                {
                    double b = 2 * Math.PI * j / segV;
                    V3 n = rad * (float)Math.Cos(b) + new V3(0, (float)Math.Sin(b), 0);
                    pos[i, j] = c + rad * R + n * r;
                    nrm[i, j] = n;
                    uv[i, j] = new V2(uLen * i / segU, (float)(r * b));
                }
            }
            Grid(slot, pos, nrm, uv, false);
        }

        /// <summary>1.9.22: a flat shape seen from both sides (flags, leaves, fins).</summary>
        public void TwoSided(string slot, IList<V3> pts, V3 normal)
        {
            // 1.9.25: the back is the front's own triangles turned over (a bent outline triangulated twice could differ,
            // and a sliver of the front's back showed through)
            Batch b = Get(slot, true);
            int t0 = b.T.Count;
            Poly(slot, pts, normal, false);
            V3 face = X.D(normal).Norm * -1;
            for (int t = t0, t1 = b.T.Count; t < t1; t += 3)
            {
                int[] j = new int[3];
                for (int k = 0; k < 3; k++) { int i = b.T[t + k]; j[k] = b.Add(b.P[i], b.N[i] * -1, BoxUV(b.P[i], face)); }
                b.Tri(j[0], j[2], j[1]);
            }
        }

        /// <summary>1.9.25: gives the surfaces 'build' adds to 'slot' a back side too (thin shells seen from both sides:
        /// dishes, lamp shades, shells).</summary>
        public void BothSides(string slot, Action build)
        {
            Batch b = Get(slot, true);
            int t0 = b.T.Count;
            build();
            for (int t = t0, t1 = b.T.Count; t < t1; t += 3)
            {
                int[] j = new int[3];
                for (int k = 0; k < 3; k++) { int i = b.T[t + k]; j[k] = b.Add(b.P[i], b.N[i] * -1, b.UV[i]); }
                b.Tri(j[0], j[2], j[1]);
            }
        }

        /// <summary>1.9.22: a ring sector block around the local origin (merlons, crowns), outer/inner walls, top and ends.</summary>
        public void RingDeckLocal(string slot, float rIn, float rOut, float a0, float a1, int segs, float y0, float y1)
        {
            RingDeck(slot, slot, new V2(0, 0), rIn, rOut, a0, a1, segs, y0, y1, false, true, true);
        }

        public void Beam(string slot, V3 a, V3 b, float w, float h)
        {
            V3 t = (b - a).Norm;
            V3 p = Math.Abs(t.y) > 0.9f ? new V3(1, 0, 0) : V3.Cross(V3.Up, t).Norm;
            V3 q = V3.Cross(t, p).Norm;
            List<V2> sq = new List<V2> { new V2(-w / 2, -h / 2), new V2(w / 2, -h / 2), new V2(w / 2, h / 2), new V2(-w / 2, h / 2) };
            Extrude(slot, slot, sq, a, p, q, b - a);
        }

        /// <summary>UV sphere (or ellipsoid via squash). uv01: equirectangular 0..1 uvs (for a picture map); otherwise metres.
        /// inward: seen from inside (sky dome). bump: random radial bumps (rocks, crumpled paper).</summary>
        public void Sphere(string slot, V3 c, float r, int segU, int segV, bool inward = false, bool uv01 = false, float squash = 1f,
                           float bump = 0f, int seed = 0, float lat0 = -90f, bool paint = false)
        {
            V3[,] pos = new V3[segU + 1, segV + 1]; V3[,] nrm = new V3[segU + 1, segV + 1]; V2[,] uv = new V2[segU + 1, segV + 1];
            Random rng = new Random(seed);
            float[] bumpTab = new float[(segU + 1) * (segV + 1)];
            for (int k = 0; k < bumpTab.Length; k++) bumpTab[k] = (float)(rng.NextDouble() * 2 - 1);
            for (int i = 0; i <= segU; i++)
                for (int j = 0; j <= segV; j++)
                {
                    double lon = 2 * Math.PI * i / segU;
                    double lat = (lat0 + (90.0 - lat0) * j / segV) * Math.PI / 180.0;
                    V3 dir = new V3((float)(Math.Cos(lat) * Math.Sin(lon)), (float)Math.Sin(lat), (float)(Math.Cos(lat) * Math.Cos(lon)));
                    float rr = r;
                    if (bump > 0)
                    {
                        int ii = i == segU ? 0 : i;                       // seam and poles stay closed
                        bool pole = j == 0 && lat0 <= -89.9f || j == segV;
                        rr += pole ? 0 : bump * bumpTab[ii * (segV + 1) + j];
                    }
                    pos[i, j] = c + new V3(dir.x * rr, dir.y * rr * squash, dir.z * rr);
                    V3 n = new V3(dir.x, dir.y / Math.Max(0.05f, squash), dir.z).Norm;
                    nrm[i, j] = inward ? -n : n;
                    uv[i, j] = uv01 ? new V2(inward ? 1f - (float)i / segU : (float)i / segU, (float)((lat * 180.0 / Math.PI + 90.0) / 180.0))
                                    : new V2((float)(r * lon), (float)(r * lat));
                }
            Grid(slot, pos, nrm, uv, paint);
        }

        /// <summary>A picture: one quad with 0..1 uvs (give its slot Mpr = 1). 'facing' = the side it is seen from.</summary>
        public void Picture(string slot, V3 corner, V3 right, V3 up, V3 facing)
        {
            V3[,] pos = { { corner, corner + up }, { corner + right, corner + right + up } };
            V3 n = facing.Norm;
            V3[,] nrm = { { n, n }, { n, n } };
            V2[,] uv = { { new V2(0, 0), new V2(0, 1) }, { new V2(1, 0), new V2(1, 1) } };
            Grid(slot, pos, nrm, uv, false);
        }

        // ---------------- gameplay data ----------------
        public RailDef Rail(IList<V3> ptsLocal, string style = "rail", bool posts = true, float postBase = float.NaN)
        {
            RailDef r = new RailDef { Style = style, Posts = posts };
            foreach (V3 p in ptsLocal) r.Pts.Add(X.P(p));
            r.PostBase = float.IsNaN(postBase) ? float.NaN : postBase + X.Ty;
            Rails.Add(r);
            return r;
        }

        public RailDef RailLine(V3 a, V3 b, string style = "rail", bool posts = true, float postBase = float.NaN)
        {
            return Rail(new[] { a, b }, style, posts, postBase);
        }

        public static List<V3> ArcPts(V2 c, float r, float a0, float a1, float y, int segs)
        {
            List<V3> p = new List<V3>();
            for (int i = 0; i <= segs; i++) p.Add(new V3(c + V2.Dir(a0 + (a1 - a0) * i / segs) * r, y));
            return p;
        }

        public void Prop(string template, V3 p, float yaw = 0, float scale = 1)
        {
            Props.Add(new PropDef { Template = template, Pos = X.P(p), Yaw = yaw + X.Yaw, Scale = scale });
        }

        public void Boost(V3 p, float yaw)
        {
            Boosts.Add(new PropDef { Template = "boost", Pos = X.P(p), Yaw = yaw + X.Yaw });
        }

        /// <summary>1.9.21: a boost lying on a slope (world coordinates): 'fwd' is the way it points, 'up' the surface normal.</summary>
        public void BoostOn(V3 p, V3 fwd, V3 up)
        {
            V3 f = X.D(fwd), u = X.D(up).Norm;
            float yaw = (float)(Math.Atan2(f.x, f.z) * 180.0 / Math.PI);
            Boosts.Add(new PropDef { Template = "boost", Pos = X.P(p), Yaw = yaw, Tilted = true, Up = u });
        }

        // ---------------- 1.9.21: imported geometry (world coordinates, winding kept as given) ----------------
        public void RawTri(string slot, bool solid, V3 a, V3 b, V3 c, V3 na, V3 nb, V3 nc, V2 ua, V2 ub, V2 uc)
        {
            Batch bt = Get(slot, solid);
            int ia = bt.Add(X.P(a), X.D(na).Norm, ua), ib = bt.Add(X.P(b), X.D(nb).Norm, ub), ic = bt.Add(X.P(c), X.D(nc).Norm, uc);
            bt.Tri(ia, ib, ic);
        }

        /// <summary>1.9.22: copies another Geo's surfaces in, turned by 'rot', scaled and moved to 'pos' (local coords,
        /// then this Geo's own placement). solid: rendered and collided; otherwise render only. Paint goes along if 'paint'.</summary>
        public void Append(Geo src, V3 pos, M3 rot, float scale = 1f, bool solid = false, bool paint = false)
        {
            foreach (var group in new[] { src.Solid, src.Decor })
                foreach (KeyValuePair<string, Batch> kv in group)
                {
                    Batch from = kv.Value;
                    Batch to = Get(kv.Key, solid);
                    for (int t = 0; t < from.T.Count; t += 3)
                    {
                        int[] ids = new int[3];
                        for (int k = 0; k < 3; k++)
                        {
                            int i = from.T[t + k];
                            V3 p = X.P(pos + rot.Mul(from.P[i] * scale)), n = X.D(rot.Mul(from.N[i])).Norm;
                            ids[k] = to.Add(p, n, from.UV[i] * scale);
                        }
                        to.Tri(ids[0], ids[1], ids[2]);
                    }
                }
            if (paint)
                for (int t = 0; t < src.Paint.T.Count; t += 3)
                    RawPaint(pos + rot.Mul(src.Paint.P[src.Paint.T[t]] * scale), pos + rot.Mul(src.Paint.P[src.Paint.T[t + 1]] * scale), pos + rot.Mul(src.Paint.P[src.Paint.T[t + 2]] * scale));
        }

        public void RawBlocker(V3 a, V3 b, V3 c)
        {
            V3 n = V3.Cross(b - a, c - a).Norm;
            int ia = Blockers.Add(X.P(a), n, new V2(0, 0)), ib = Blockers.Add(X.P(b), n, new V2(0, 0)), ic = Blockers.Add(X.P(c), n, new V2(0, 0));
            Blockers.Tri(ia, ib, ic);
        }

        public void RawPaint(V3 a, V3 b, V3 c)
        {
            V3 n = V3.Cross(b - a, c - a).Norm;
            int ia = Paint.Add(X.P(a), n, new V2(0, 0)), ib = Paint.Add(X.P(b), n, new V2(0, 0)), ic = Paint.Add(X.P(c), n, new V2(0, 0));
            Paint.Tri(ia, ib, ic);
        }

        public void Spawn(int team, V3 p, float yaw)
        {
            Spawns.Add(new SpawnDef { Team = team, Pos = X.P(p), Yaw = yaw + X.Yaw });
        }

        public void KillBox(V3 a, V3 b) { Kill.Add(new BoxDef(X.P(a), X.P(b))); }

        /// <summary>Out-of-bounds boxes covering everything outside the given footprint shapes (each must be
        /// "row convex": any line of constant z crosses it once). Built in bands of constant z.</summary>
        public void KillOutside(IList<List<V2>> shapes, float margin, float y0, float y1, float band = 2f, float far = 150f)
        {
            float zmin = float.MaxValue, zmax = float.MinValue;
            foreach (List<V2> sh in shapes) foreach (V2 p in sh) { zmin = Math.Min(zmin, p.y); zmax = Math.Max(zmax, p.y); }
            float zs = zmin - margin, ze = zmax + margin;
            KillBox(new V3(-far, y0, -far), new V3(far, y1, zs));
            KillBox(new V3(-far, y0, ze), new V3(far, y1, far));
            for (float z = zs; z < ze - 1e-3f; z += band)
            {
                float z0 = z, z1 = Math.Min(ze, z + band);
                float xl = float.MaxValue, xr = float.MinValue;
                foreach (List<V2> sh in shapes)
                {
                    int n = sh.Count;
                    for (int i = 0; i < n; i++)
                    {
                        V2 a = sh[i], b = sh[(i + 1) % n];
                        float lo = z0 - margin, hi = z1 + margin;
                        if ((a.y < lo && b.y < lo) || (a.y > hi && b.y > hi)) continue;
                        // clip the edge to the band
                        V2 c = a, d = b;
                        if (Math.Abs(b.y - a.y) > 1e-6f)
                        {
                            float t0 = (lo - a.y) / (b.y - a.y), t1 = (hi - a.y) / (b.y - a.y);
                            float tmin = Math.Max(0, Math.Min(t0, t1)), tmax = Math.Min(1, Math.Max(t0, t1));
                            if (tmin > tmax) continue;
                            c = a + (b - a) * tmin; d = a + (b - a) * tmax;
                        }
                        xl = Math.Min(xl, Math.Min(c.x, d.x)); xr = Math.Max(xr, Math.Max(c.x, d.x));
                    }
                }
                if (xl > xr) KillBox(new V3(-far, y0, z0), new V3(far, y1, z1));
                else
                {
                    KillBox(new V3(-far, y0, z0), new V3(xl - margin, y1, z1));
                    KillBox(new V3(xr + margin, y0, z0), new V3(far, y1, z1));
                }
            }
        }

        public void BotPoint(V3 p) { BotPoints.Add(X.P(p)); }

        /// <summary>Where the mid-match landing-zone objective appears (a point ~1 m above the surface).</summary>
        public void LandingZone(V3 surface) { HasLanding = true; Landing = X.P(new V3(surface.x, surface.y + 0.95f, surface.z)); }

        // ---------------- summary ----------------
        public int VertexCount
        {
            get
            {
                int n = 0;
                foreach (Batch b in Solid.Values) n += b.P.Count;
                foreach (Batch b in Decor.Values) n += b.P.Count;
                return n;
            }
        }
    }

    /// <summary>Paint-coverage silhouette in the same style as the game's own minimap pictures (512 px, 4 px per metre, centred).</summary>
    public static class Minimap
    {
        public const int Size = 512;
        public const float PxPerM = 4f;

        /// <summary>Anything not reachable from the picture's border is inside the arena: fill it.</summary>
        static void FillHoles(bool[] mask, int S)
        {
            bool[] outside = new bool[S * S];
            Stack<int> st = new Stack<int>();
            for (int i = 0; i < S; i++)
            {
                foreach (int k in new[] { i, (S - 1) * S + i, i * S, i * S + S - 1 })
                    if (!mask[k] && !outside[k]) { outside[k] = true; st.Push(k); }
            }
            while (st.Count > 0)
            {
                int k = st.Pop(), x = k % S, y = k / S;
                if (x > 0 && !mask[k - 1] && !outside[k - 1]) { outside[k - 1] = true; st.Push(k - 1); }
                if (x < S - 1 && !mask[k + 1] && !outside[k + 1]) { outside[k + 1] = true; st.Push(k + 1); }
                if (y > 0 && !mask[k - S] && !outside[k - S]) { outside[k - S] = true; st.Push(k - S); }
                if (y < S - 1 && !mask[k + S] && !outside[k + S]) { outside[k + S] = true; st.Push(k + S); }
            }
            for (int k = 0; k < S * S; k++) if (!outside[k]) mask[k] = true;
        }

        /// <summary>RGBA bytes, row 0 = most negative z (Unity texture order).</summary>
        public static byte[] Render(Batch paint, float growMetres = 1.0f)
        {
            int S = Size;
            bool[] mask = new bool[S * S];
            List<V3> P = paint.P; List<int> T = paint.T;
            for (int t = 0; t < T.Count; t += 3)
            {
                V3 a = P[T[t]], b = P[T[t + 1]], c = P[T[t + 2]];
                float ax = (a.x + 64) * PxPerM, ay = (a.z + 64) * PxPerM, bx = (b.x + 64) * PxPerM, by = (b.z + 64) * PxPerM, cx = (c.x + 64) * PxPerM, cy = (c.z + 64) * PxPerM;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(S - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(S - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
                float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
                if (Math.Abs(area) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w0 = (bx - px) * (cy - py) - (by - py) * (cx - px);
                        float w1 = (cx - px) * (ay - py) - (cy - py) * (ax - px);
                        float w2 = (ax - px) * (by - py) - (ay - py) * (bx - px);
                        if ((w0 >= 0 && w1 >= 0 && w2 >= 0) || (w0 <= 0 && w1 <= 0 && w2 <= 0)) mask[y * S + x] = true;
                    }
            }
            FillHoles(mask, S);
            // distance (in px) to the outside, two-pass chamfer
            float[] d = new float[S * S];
            const float INF = 1e9f;
            for (int i = 0; i < S * S; i++) d[i] = mask[i] ? INF : 0;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int i = y * S + x; if (d[i] == 0) continue;
                    float v = d[i];
                    if (x > 0) v = Math.Min(v, d[i - 1] + 1);
                    if (y > 0) v = Math.Min(v, d[i - S] + 1);
                    if (x > 0 && y > 0) v = Math.Min(v, d[i - S - 1] + 1.414f);
                    if (x < S - 1 && y > 0) v = Math.Min(v, d[i - S + 1] + 1.414f);
                    if (x == 0 || y == 0 || x == S - 1 || y == S - 1) v = Math.Min(v, 1);
                    d[i] = v;
                }
            for (int y = S - 1; y >= 0; y--)
                for (int x = S - 1; x >= 0; x--)
                {
                    int i = y * S + x; if (d[i] == 0) continue;
                    float v = d[i];
                    if (x < S - 1) v = Math.Min(v, d[i + 1] + 1);
                    if (y < S - 1) v = Math.Min(v, d[i + S] + 1);
                    if (x < S - 1 && y < S - 1) v = Math.Min(v, d[i + S + 1] + 1.414f);
                    if (x > 0 && y < S - 1) v = Math.Min(v, d[i + S - 1] + 1.414f);
                    d[i] = v;
                }
            // grow outward a little (the game's pictures include rims): outside distance
            float grow = growMetres * PxPerM;
            float[] od = new float[S * S];
            for (int i = 0; i < S * S; i++) od[i] = mask[i] ? 0 : INF;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int i = y * S + x; if (od[i] == 0) continue;
                    float v = od[i];
                    if (x > 0) v = Math.Min(v, od[i - 1] + 1);
                    if (y > 0) v = Math.Min(v, od[i - S] + 1);
                    if (x > 0 && y > 0) v = Math.Min(v, od[i - S - 1] + 1.414f);
                    if (x < S - 1 && y > 0) v = Math.Min(v, od[i - S + 1] + 1.414f);
                    od[i] = v;
                }
            for (int y = S - 1; y >= 0; y--)
                for (int x = S - 1; x >= 0; x--)
                {
                    int i = y * S + x; if (od[i] == 0) continue;
                    float v = od[i];
                    if (x < S - 1) v = Math.Min(v, od[i + 1] + 1);
                    if (y < S - 1) v = Math.Min(v, od[i + S] + 1);
                    if (x < S - 1 && y < S - 1) v = Math.Min(v, od[i + S + 1] + 1.414f);
                    if (x > 0 && y < S - 1) v = Math.Min(v, od[i + S - 1] + 1.414f);
                    od[i] = v;
                }
            byte[] rgba = new byte[S * S * 4];
            for (int i = 0; i < S * S; i++)
            {
                // signed distance: positive inside the grown shape
                float sd = mask[i] ? d[i] + grow : grow - od[i];
                float r = 0, g = 0, b = 0, a = 0;
                if (sd > 0)
                {
                    a = 204;
                    if (sd < 1) a = 204 * sd;
                    if (sd < 3.5f) { r = 0; g = 4; b = 0; }
                    else if (sd < 4.5f) { r = 0; g = 25; b = 41; }
                    else
                    {
                        r = 0; g = 71; b = 120;
                        float hl = 1 - Math.Abs(sd - 10.5f) / 3.5f;      // soft highlight band like the originals
                        if (hl > 0) { r += 99 * hl; g += (142 - 71) * hl; b += (173 - 120) * hl; }
                    }
                }
                rgba[i * 4] = (byte)r; rgba[i * 4 + 1] = (byte)g; rgba[i * 4 + 2] = (byte)b; rgba[i * 4 + 3] = (byte)Math.Max(0, Math.Min(255, a));
            }
            return rgba;
        }
    }
}
