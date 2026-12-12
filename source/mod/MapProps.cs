// Decksplash Revived 1.9.22 - a kit of set-dressing props built from the map primitives (pure C#, shared with the preview
// tool). Each builder makes a Geo at the origin, standing on y = 0 and facing +z; Geo.Append places it (any turn, any size)
// with the materials named by the caller, so every map dresses the same shapes in its own textures.
using System;
using System.Collections.Generic;

namespace DeckSplashRevival.MapGen
{
    public static class Kit
    {
        static V3 P(float x, float y, float z) { return new V3(x, y, z); }
        /// <summary>1.9.25: props stand on their own and can be seen from below, so their blocks get undersides.</summary>
        static Geo NewProp() { return new Geo { Bottoms = true }; }
        static V2 Q(float x, float y) { return new V2(x, y); }

        /// <summary>Deterministic randomness so a map is the same every time it is built.</summary>
        public sealed class Rng
        {
            uint _s;
            public Rng(int seed) { _s = (uint)(seed * 2654435761u + 12345u); if (_s == 0) _s = 1; }
            public float F() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFF) / 16777216f; }
            public float R(float a, float b) { return a + (b - a) * F(); }
        }

        public static V3 Perp(V3 d)
        {
            V3 p = Math.Abs(d.y) > 0.9f ? new V3(1, 0, 0) : V3.Cross(V3.Up, d).Norm;
            return p;
        }
        static V3 Turn(V3 d, V3 axis, float deg)
        {
            double r = deg * Math.PI / 180; axis = axis.Norm;
            float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return d * c + V3.Cross(axis, d) * s + axis * (V3.Dot(axis, d) * (1 - c));
        }

        // ------------------------------------------------------------------ reef
        /// <summary>Staghorn coral: tapering branches that fork upward, rounded tips.</summary>
        public static Geo Staghorn(string slot, string tip, int seed, float size = 1f)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            int trunks = 3 + (int)(r.F() * 3);
            for (int i = 0; i < trunks; i++)
            {
                float a = 360f * i / trunks + r.R(-25, 25);
                V3 d = (new V3(V2.Dir(a), 0) * r.R(0.35f, 0.7f) + V3.Up).Norm;
                Branch(g, slot, tip, r, P(r.R(-0.1f, 0.1f), 0, r.R(-0.1f, 0.1f)) * size, d, 0.55f * size * r.R(0.8f, 1.2f), 0.11f * size, 3);
            }
            return g;
        }
        static void Branch(Geo g, string slot, string tip, Rng r, V3 p, V3 d, float len, float rad, int depth)
        {
            V3 e = p + d * len;
            float r1 = rad * 0.72f;
            g.Cylinder(slot, null, p, e, rad, r1, 7, false, r.R(0, 60));
            if (depth == 0) { g.Sphere(tip, e, r1 * 1.05f, 8, 5, false, false, 1.15f); return; }
            g.Sphere(slot, e, r1 * 1.02f, 7, 4);
            V3 ax = Perp(d);
            int kids = r.F() < 0.3f ? 3 : 2;
            for (int k = 0; k < kids; k++)
            {
                V3 spin = Turn(ax, d, 360f * k / kids + r.R(-40, 40));
                V3 nd = Turn(d, spin, r.R(22, 42));
                nd = (nd + V3.Up * 0.35f).Norm;
                Branch(g, slot, tip, r, e, nd, len * r.R(0.7f, 0.9f), r1, depth - 1);
            }
        }

        /// <summary>Brain coral: a squashed, lumpy dome.</summary>
        public static Geo BrainCoral(string slot, float rad, int seed)
        {
            Geo g = NewProp();
            g.Sphere(slot, P(0, -rad * 0.15f, 0), rad, 22, 12, false, false, 0.62f, rad * 0.05f, seed, -20f);
            return g;
        }

        /// <summary>Sea fan: a lacy lattice of thin branches spreading in one plane.</summary>
        public static Geo SeaFan(string slot, float h, int seed)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            FanBranch(g, slot, r, P(0, 0, 0), new V3(0, 1, 0), h * 0.3f, h * 0.035f, 5);
            return g;
        }
        static void FanBranch(Geo g, string slot, Rng r, V3 p, V3 d, float len, float rad, int depth)
        {
            V3 e = p + d * len + new V3(0, 0, r.R(-0.03f, 0.03f));
            g.Cylinder(slot, null, p, e, rad, rad * 0.8f, 5);
            g.Sphere(slot, e, rad * 0.85f, 5, 3);
            if (depth == 0) return;
            for (int k = -1; k <= 1; k += 2)
            {
                float ang = k * r.R(18, 34);
                double a = ang * Math.PI / 180;
                V3 nd = new V3(d.x * (float)Math.Cos(a) - d.y * (float)Math.Sin(a), d.x * (float)Math.Sin(a) + d.y * (float)Math.Cos(a), 0).Norm;
                FanBranch(g, slot, r, e, nd, len * r.R(0.72f, 0.86f), rad * 0.8f, depth - 1);
            }
        }

        /// <summary>Tube sponges: a cluster of hollow-looking upright tubes with dark mouths.</summary>
        public static Geo TubeSponges(string slot, string mouth, int seed, float h = 1f)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            int n = 4 + (int)(r.F() * 4);
            for (int i = 0; i < n; i++)
            {
                V2 c = V2.Dir(r.R(0, 360)) * r.R(0, 0.35f) * h;
                float hh = h * r.R(0.45f, 1.1f), rr = h * r.R(0.07f, 0.12f);
                V3 top = new V3(c, hh) + new V3(V2.Dir(r.R(0, 360)), 0) * hh * 0.12f;
                g.Cylinder(slot, null, new V3(c, -0.05f), top, rr * 0.8f, rr * 1.15f, 10, false, 0, false, false);
                g.Lathe(mouth, top, new List<V2> { Q(rr * 1.15f, 0), Q(rr * 0.9f, 0.005f), Q(0.0f, -0.08f) }, 10, false);
            }
            return g;
        }

        /// <summary>Giant clam, slightly open, with a pearl.</summary>
        public static Geo Clam(string shell, string inner, string pearl, float rad)
        {
            Geo g = NewProp();
            Geo lower = NewProp();
            lower.BothSides(shell, () => lower.Sphere(shell, P(0, 0, 0), rad, 20, 7, false, false, 0.38f, 0, 0, 0f));   // 1.9.25: the rim showed through
            lower.BothSides(inner, () => lower.Sphere(inner, P(0, 0.005f, 0), rad * 0.94f, 20, 7, true, false, 0.32f, 0, 0, 0f));
            g.Append(lower, P(0, rad * 0.38f, 0), M3.Euler(0, 180, 0), 1f, true);
            Geo upper = NewProp();
            upper.BothSides(shell, () => upper.Sphere(shell, P(0, 0, rad), rad, 20, 7, false, false, 0.38f, 0, 0, 0f));
            upper.BothSides(inner, () => upper.Sphere(inner, P(0, -0.005f, rad), rad * 0.94f, 20, 7, true, false, 0.32f, 0, 0, 0f));
            g.Append(upper, P(0, rad * 0.38f, -rad), M3.Euler(0, -62, 0), 1f, true);
            g.Sphere(pearl, P(0, rad * 0.42f, rad * 0.1f), rad * 0.17f, 14, 8);
            return g;
        }

        /// <summary>Starfish lying flat: five tapering arms with a raised middle.</summary>
        public static Geo Starfish(string slot, float rad, float seed = 0)
        {
            Geo g = NewProp();
            List<V2> o = new List<V2>();
            for (int i = 0; i < 10; i++)
            {
                float a = 36f * i + seed;
                bool tip = i % 2 == 0;
                o.Add(V2.Dir(a) * (tip ? rad : rad * 0.38f));
            }
            g.Extrude(slot, slot, o, P(0, 0.0f, 0), P(1, 0, 0), P(0, 0, 1), P(0, rad * 0.12f, 0));
            g.Sphere(slot, P(0, rad * 0.1f, 0), rad * 0.3f, 12, 6, false, false, 0.4f, 0, 0, 0f);
            return g;
        }

        // ------------------------------------------------------------------ beach furniture
        public static Geo Lifebuoy(string slot, float R = 0.42f, float r = 0.1f)
        {
            Geo g = NewProp();
            g.Torus(slot, P(0, 0, 0), R, r, 24, 10, 1f);
            return g;
        }

        /// <summary>Beach umbrella: striped canvas canopy (inside and out), pole and finial.</summary>
        public static Geo Umbrella(string canvas, string pole, float rad = 1.6f, float h = 2.5f, int ribs = 10)
        {
            Geo g = NewProp();
            g.Cylinder(pole, pole, P(0, -0.3f, 0), P(0, h + 0.15f, 0), 0.035f, 0.03f, 8);
            List<V2> prof = new List<V2>();
            for (int i = 0; i <= 6; i++)
            {
                float t = 1 - i / 6f;
                prof.Add(Q(rad * t, h - 0.55f * (1 - (1 - t) * (1 - t)) + 0.0f));
            }
            // prof is from rim (low) to tip (high): outward normals face up/out
            g.Lathe(canvas, P(0, 0, 0), prof, ribs, false, 2f);
            g.Lathe(canvas, P(0, -0.01f, 0), prof, ribs, true, 2f);
            g.Sphere(pole, P(0, h + 0.17f, 0), 0.05f, 8, 5);
            // valance flaps
            for (int i = 0; i < ribs; i++)
            {
                V2 a = V2.Dir(360f * i / ribs) * rad, b = V2.Dir(360f * (i + 1) / ribs) * rad;
                V2 m = (a + b) * 0.5f;
                float y = h - 0.55f;
                g.TwoSided(canvas, new List<V3> { new V3(a, y), new V3(b, y), new V3(m * 0.98f, y - 0.16f) }, new V3(m, 0).Norm);
            }
            return g;
        }

        /// <summary>Sun lounger: frame, slats and a cushion; the back rest is raised at -z.</summary>
        public static Geo Lounger(string frame, string slats, string cushion)
        {
            Geo g = NewProp();
            float L = 1.9f, W = 0.62f, y = 0.32f;
            foreach (float x in new[] { -W / 2, W / 2 })
            {
                g.Beam(frame, P(x, y, -L / 2), P(x, y, L / 2), 0.05f, 0.06f);
                g.Beam(frame, P(x, 0, L / 2 - 0.1f), P(x, y, L / 2 - 0.1f), 0.05f, 0.05f);
                g.Beam(frame, P(x, 0, -L / 2 + 0.25f), P(x, y, -L / 2 + 0.25f), 0.05f, 0.05f);
            }
            for (int i = 0; i < 8; i++)
            {
                float z = -L / 2 + 0.7f + i * 0.15f;
                g.Box(slats, slats, -W / 2, z, W / 2, z + 0.11f, y + 0.02f, y + 0.05f, false);
            }
            // cushion on the flat part, raised back rest
            g.Box(cushion, cushion, -W / 2 + 0.03f, -L / 2 + 0.66f, W / 2 - 0.03f, L / 2 - 0.02f, y + 0.05f, y + 0.12f, false);
            V3 b0 = P(0, y + 0.05f, -L / 2 + 0.66f), b1 = b0 + P(0, 0.55f, -0.5f);
            Geo back = NewProp();
            back.Box(cushion, cushion, -W / 2 + 0.03f, 0, W / 2 - 0.03f, 0.74f, 0, 0.07f, false);
            g.Append(back, b0, M3.Euler(180, -48, 0), 1f, true);
            return g;
        }

        /// <summary>Surfboard standing on its tail (u across the deck in 0..1 for the stripe texture, mpr = width).</summary>
        public static Geo Surfboard(string slot, float len = 2.3f, float w = 0.56f)
        {
            Geo g = NewProp();
            List<V2> o = new List<V2>();
            int n = 12;
            for (int i = 0; i <= n; i++)       // right rail, tail to nose
            {
                float t = i / (float)n;
                float half = w / 2 * (float)Math.Pow(Math.Sin(Math.PI * (0.12 + 0.88 * t)), 0.6) * (t > 0.85f ? (1 - t) / 0.15f * 0.5f + 0.5f : 1f);
                o.Add(Q(w / 2 + half, t * len));
            }
            for (int i = n; i >= 0; i--)
            {
                float t = i / (float)n;
                float half = w / 2 * (float)Math.Pow(Math.Sin(Math.PI * (0.12 + 0.88 * t)), 0.6) * (t > 0.85f ? (1 - t) / 0.15f * 0.5f + 0.5f : 1f);
                o.Add(Q(w / 2 - half, t * len));
            }
            o.RemoveAt(n + 1);
            g.Extrude(slot, slot, o, P(-w / 2, 0, -0.03f), P(1, 0, 0), P(0, 1, 0), P(0, 0, 0.06f));
            return g;
        }

        /// <summary>Tiki torch: bamboo pole, woven bowl and a glowing flame.</summary>
        public static Geo TikiTorch(string pole, string bowl, string flame, float h = 2.0f)
        {
            Geo g = NewProp();
            g.Cylinder(pole, pole, P(0, -0.3f, 0), P(0, h, 0), 0.05f, 0.045f, 8);
            for (int i = 1; i < 4; i++) g.Torus(pole, P(0, h * i / 4f, 0), 0.052f, 0.012f, 8, 4);
            g.Lathe(bowl, P(0, h - 0.05f, 0), new List<V2> { Q(0.05f, 0), Q(0.12f, 0.08f), Q(0.14f, 0.24f), Q(0.12f, 0.26f) }, 10);
            g.Lathe(flame, P(0, h + 0.2f, 0), new List<V2> { Q(0.09f, 0), Q(0.11f, 0.12f), Q(0.08f, 0.3f), Q(0.03f, 0.5f), Q(0.0f, 0.62f) }, 8, false, 1f);
            return g;
        }

        /// <summary>1.9.25: a bamboo pole for bunting to hang from: knuckled cane, a rope lashing where the line is tied
        /// (tie metres up) and a palm-fibre cap.</summary>
        public static Geo BambooPole(string cane, string rope, float tie, float r = 0.085f)
        {
            Geo g = NewProp();
            float h = tie + 0.45f;
            g.Cylinder(cane, cane, P(0, -0.3f, 0), P(0, h, 0), r, r * 0.85f, 10);
            for (float y = 0.55f; y < h - 0.1f; y += 0.62f) g.Torus(cane, P(0, y, 0), r * 1.02f, r * 0.2f, 10, 4);
            for (int i = 0; i < 4; i++) g.Torus(rope, P(0, tie - 0.12f + i * 0.07f, 0), r * 1.05f, 0.022f, 10, 4);
            g.Lathe(cane, P(0, h, 0), new List<V2> { Q(r * 0.85f, 0), Q(r * 1.25f, 0.05f), Q(r * 0.9f, 0.14f), Q(0.0f, 0.2f) }, 10);
            return g;
        }

        /// <summary>Lifeguard tower on stilts with a ramp, railings, a cabin and a pitched roof (faces +z).</summary>
        public static Geo LifeguardTower(string wood, string cabin, string roof, string trim)
        {
            Geo g = NewProp();
            float fy = 2.2f, hw = 1.5f, hd = 1.3f;
            foreach (float x in new[] { -hw + 0.15f, hw - 0.15f })
                foreach (float z in new[] { -hd + 0.15f, hd - 0.15f })
                {
                    g.Beam(wood, P(x * 1.15f, -0.5f, z * 1.15f), P(x, fy, z), 0.14f, 0.14f);
                }
            g.Beam(wood, P(-hw * 1.1f, 0.6f, hd - 0.1f), P(hw * 1.1f, 1.5f, hd - 0.1f), 0.07f, 0.07f);
            g.Beam(wood, P(-hw * 1.1f, 1.5f, hd - 0.1f), P(hw * 1.1f, 0.6f, hd - 0.1f), 0.07f, 0.07f);
            g.Box(wood, wood, -hw - 0.6f, -hd, hw, hd + 0.6f, fy, fy + 0.12f, false);
            // cabin
            g.Box(cabin, cabin, -hw + 0.1f, -hd + 0.1f, hw - 0.1f, -hd + 0.25f, fy + 0.12f, fy + 2.0f, false);
            g.Box(cabin, cabin, -hw + 0.1f, -hd + 0.1f, -hw + 0.25f, hd - 0.4f, fy + 0.12f, fy + 2.0f, false);
            g.Box(cabin, cabin, hw - 0.25f, -hd + 0.1f, hw - 0.1f, hd - 0.4f, fy + 0.12f, fy + 2.0f, false);
            g.Box(cabin, cabin, -hw + 0.1f, hd - 0.4f, hw - 0.1f, hd - 0.25f, fy + 0.12f, fy + 0.9f, false);
            foreach (float x in new[] { -hw + 0.1f, hw - 0.25f })
                g.Box(cabin, cabin, x, hd - 0.4f, x + 0.15f, hd - 0.25f, fy + 0.9f, fy + 2.0f, false);
            g.Box(trim, trim, -hw + 0.05f, hd - 0.45f, hw - 0.05f, hd - 0.2f, fy + 0.85f, fy + 0.95f, false);
            // roof
            float ry = fy + 2.0f, rh = 0.9f;
            V3 a = P(-hw - 0.35f, ry, -hd - 0.35f), b = P(hw + 0.35f, ry, -hd - 0.35f), c = P(hw + 0.35f, ry, hd + 0.35f), d = P(-hw - 0.35f, ry, hd + 0.35f);
            V3 r0 = P(-hw * 0.4f, ry + rh, 0), r1 = P(hw * 0.4f, ry + rh, 0);
            g.TwoSided(roof, new List<V3> { a, b, r1, r0 }, V3.Cross(b - a, r0 - a).Norm * -1);
            g.TwoSided(roof, new List<V3> { c, d, r0, r1 }, V3.Cross(d - c, r1 - c).Norm * -1);
            g.TwoSided(roof, new List<V3> { b, c, r1 }, V3.Cross(c - b, r1 - b).Norm * -1);
            g.TwoSided(roof, new List<V3> { d, a, r0 }, V3.Cross(a - d, r0 - d).Norm * -1);
            g.Box(trim, trim, -hw - 0.4f, -hd - 0.4f, hw + 0.4f, hd + 0.4f, ry - 0.06f, ry + 0.02f, false);
            // ramp down the side (-x) and railings
            V3 top = P(-hw - 0.6f, fy + 0.12f, hd + 0.3f), bot = P(-hw - 3.6f, -0.1f, hd + 0.3f);
            Geo ramp = NewProp();
            float rl = (top - bot).Len;
            for (int i = 0; i < 12; i++) ramp.Box(wood, wood, -0.45f, i * rl / 12, 0.45f, i * rl / 12 + rl / 12 - 0.03f, -0.06f, 0f, false);
            float pitch = (float)(Math.Atan2(top.y - bot.y, Math.Abs(top.x - bot.x)) * 180 / Math.PI);
            g.Append(ramp, bot, M3.Euler(90, -pitch, 0), 1f, true);
            foreach (float zz in new[] { hd + 0.3f - 0.45f, hd + 0.3f + 0.45f })
            {
                g.Beam(trim, P(bot.x, 0.9f, zz), P(top.x, fy + 1.0f, zz), 0.05f, 0.05f);
                // 1.9.25: the posts that hold the ramp's handrails up, standing on the ramp
                for (int i = 0; i <= 4; i++)
                {
                    float t = i / 4f, x = bot.x + (top.x - bot.x) * t;
                    float y0 = bot.y + (top.y - bot.y) * t - 0.02f, y1 = 0.9f + (fy + 0.1f) * t;
                    g.Beam(trim, P(x, y0, zz), P(x, y1, zz), 0.06f, 0.06f);
                }
            }
            foreach (float x in new[] { -hw - 0.6f, hw })
                g.Beam(trim, P(x, fy + 1.0f, -hd), P(x, fy + 1.0f, hd + 0.6f), 0.05f, 0.05f);
            // 1.9.25: and the deck's side rails' posts (the ramp's top posts hold the open end on the ramp side)
            foreach (float z in new[] { -hd, -0.1f, hd + 0.3f - 0.5f })
                g.Beam(trim, P(-hw - 0.6f, fy + 0.12f, z), P(-hw - 0.6f, fy + 1.03f, z), 0.06f, 0.06f);
            foreach (float z in new[] { -hd, 0.3f })
                g.Beam(trim, P(hw, fy + 0.12f, z), P(hw, fy + 1.03f, z), 0.06f, 0.06f);
            g.Beam(trim, P(-hw + 0.3f, fy + 1.0f, hd + 0.6f), P(hw, fy + 1.0f, hd + 0.6f), 0.05f, 0.05f);
            for (int i = 0; i <= 6; i++)
            {
                float x = -hw + 0.3f + i * (2 * hw - 0.3f) / 6f;
                g.Beam(trim, P(x, fy + 0.12f, hd + 0.6f), P(x, fy + 1.0f, hd + 0.6f), 0.04f, 0.04f);
            }
            return g;
        }


        // ------------------------------------------------------------------ sandcastle
        /// <summary>Toy bucket (open top, rolled rim, handle). upsideDown: a moulded sand turret shape is what it left.</summary>
        public static Geo Bucket(string slot, float h = 0.45f, float r = 0.22f)
        {
            Geo g = NewProp();
            var outside = new List<V2> { Q(r * 0.78f, 0), Q(r, h), Q(r * 1.06f, h + 0.01f), Q(r * 1.06f, h + 0.04f) };
            g.Lathe(slot, P(0, 0, 0), outside, 18);
            var inside = new List<V2> { Q(r * 0.72f, 0.02f), Q(r * 0.94f, h + 0.04f) };
            g.Lathe(slot, P(0, 0, 0), inside, 18, true);
            g.Lathe(slot, P(0, 0, 0), new List<V2> { Q(0, 0.02f), Q(r * 0.72f, 0.02f) }, 18, true);
            g.Lathe(slot, P(0, 0, 0), new List<V2> { Q(r * 0.78f, 0), Q(0, 0) }, 18);
            // 1.9.25: the top of the rim between its outside and inside (it was open)
            g.BothSides(slot, () => g.Lathe(slot, P(0, 0, 0), new List<V2> { Q(r * 0.94f, h + 0.04f), Q(r * 1.06f, h + 0.04f) }, 18));
            g.Torus(slot, P(0, h + 0.25f * r, 0), r * 0.95f, 0.008f, 16, 4, -1, -88, 88);
            return g;
        }

        /// <summary>Toy spade: a scoop blade and a T handle (lies along +z).</summary>
        public static Geo Spade(string blade, string handle, float len = 0.7f)
        {
            Geo g = NewProp();
            g.Cylinder(handle, handle, P(0, 0.03f, 0), P(0, 0.03f, len * 0.62f), 0.018f, 0.018f, 6);
            g.Cylinder(handle, handle, P(-0.07f, 0.03f, 0), P(0.07f, 0.03f, 0), 0.02f, 0.02f, 6);
            var o = new List<V2> { Q(-0.08f, 0), Q(0.08f, 0), Q(0.1f, 0.18f), Q(0.0f, 0.28f), Q(-0.1f, 0.18f) };
            g.Extrude(blade, blade, o, P(0, 0.02f, len * 0.6f), P(1, 0, 0), P(0, 0, 1), P(0, 0.02f, 0));
            return g;
        }

        /// <summary>Scallop shell lying on its back: a ribbed fan dome (u = the ribs).</summary>
        public static Geo Scallop(string slot, float r = 0.3f)
        {
            Geo g = NewProp();
            var prof = new List<V2>();
            for (int i = 0; i <= 6; i++) { float t = i / 6f; prof.Add(Q(r * (1 - t), r * 0.28f * (float)Math.Sin(t * Math.PI / 2))); }
            g.Lathe(slot, P(0, 0, -r * 0.45f), prof, 14, false, 1f, -65, 65);
            g.Box(slot, slot, -r * 0.22f, -r * 0.62f, r * 0.22f, -r * 0.42f, 0, r * 0.06f, false);
            return g;
        }

        /// <summary>Crab: domed shell, eight legs, two claws raised (faces +z).</summary>
        public static Geo Crab(string slot, float s = 1f)
        {
            Geo g = NewProp();
            g.Sphere(slot, P(0, 0.12f * s, 0), 0.22f * s, 14, 8, false, false, 0.45f);
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 4; k++)
                {
                    float z = (-0.12f + k * 0.07f) * s;
                    V3 a = P(side * 0.17f * s, 0.11f * s, z), b = P(side * 0.34f * s, 0.17f * s, z * 1.4f), c = P(side * 0.44f * s, 0f, z * 1.7f);
                    g.Cylinder(slot, null, a, b, 0.025f * s, 0.02f * s, 5);
                    g.Cylinder(slot, null, b, c, 0.02f * s, 0.01f * s, 5);
                }
            for (int side = -1; side <= 1; side += 2)
            {
                V3 a = P(side * 0.12f * s, 0.13f * s, 0.16f * s), b = P(side * 0.24f * s, 0.26f * s, 0.32f * s);
                g.Cylinder(slot, null, a, b, 0.03f * s, 0.035f * s, 6);
                g.Sphere(slot, b + P(0, 0.04f * s, 0.05f * s), 0.075f * s, 8, 5, false, false, 1.3f);
                g.Cylinder(slot, null, P(side * 0.06f * s, 0.18f * s, 0.15f * s), P(side * 0.07f * s, 0.27f * s, 0.17f * s), 0.012f * s, 0.012f * s, 4);
                g.Sphere(slot, P(side * 0.07f * s, 0.28f * s, 0.17f * s), 0.025f * s, 6, 4);
            }
            return g;
        }

        /// <summary>Beach ball (texture: uv 0..1 round and pole to pole).</summary>
        public static Geo BeachBall(string slot, float r = 0.35f)
        {
            Geo g = NewProp();
            g.Sphere(slot, P(0, r, 0), r, 24, 14, false, true);
            return g;
        }

        /// <summary>Sandcastle tower: a round keep with a corbelled crown of merlons, arrow slits, a cone roof and a flag.</summary>
        public static Geo CastleTower(string wall, string crown, string roof, string flag, string pole, float r = 2.2f, float h = 7f)
        {
            Geo g = NewProp();
            g.Cylinder(wall, null, P(0, -0.5f, 0), P(0, h, 0), r * 1.08f, r, 24);
            g.Cylinder(crown, crown, P(0, h, 0), P(0, h + 0.5f, 0), r, r * 1.15f, 24);
            int merl = 12;
            for (int i = 0; i < merl; i++)
            {
                float a0 = 360f * i / merl, a1 = a0 + 360f / merl * 0.55f;
                g.RingDeckLocal(crown, r * 0.95f, r * 1.15f, a0, a1, 3, h + 0.5f, h + 1.2f);
            }
            g.Lathe(roof, P(0, h + 0.5f, 0), new List<V2> { Q(r * 0.9f, 0), Q(r * 0.5f, r * 0.9f), Q(0, r * 1.9f) }, 20, false, -1f);
            g.Cylinder(pole, pole, P(0, h + 0.5f + r * 1.8f, 0), P(0, h + 0.5f + r * 1.9f + 1.4f, 0), 0.04f, 0.03f, 6);
            float fy = h + 0.5f + r * 1.9f + 1.35f;
            g.TwoSided(flag, new List<V3> { P(0, fy, 0), P(0, fy - 0.6f, 0), P(1.1f, fy - 0.38f, 0.12f) }, P(0, 0, 1));
            for (int k = 0; k < 4; k++)
            {
                V2 d = V2.Dir(45 + 90 * k);
                float y = h * 0.55f;
                V3 c = new V3(d * (r * 1.04f), y);
                V3 t = new V3(V2.Dir(135 + 90 * k), 0);
                g.Quad(roof, c - t * 0.12f + P(0, -0.45f, 0), c + t * 0.12f + P(0, -0.45f, 0), c + t * 0.12f + P(0, 0.45f, 0), c - t * 0.12f + P(0, 0.45f, 0), new V3(d, 0), false);
            }
            return g;
        }

        /// <summary>Windbreak: striped fabric panels between wooden poles (along +x, 'len' long).</summary>
        public static Geo Windbreak(string cloth, string pole, float len = 6f, float h = 1.4f, int panels = 4)
        {
            Geo g = NewProp();
            for (int i = 0; i <= panels; i++)
            {
                float x = len * i / panels;
                float z = (i % 2 == 0) ? 0 : 0.18f;
                g.Cylinder(pole, pole, P(x, -0.3f, z), P(x, h + 0.15f, z), 0.035f, 0.03f, 6);
                if (i == panels) break;
                float x1 = len * (i + 1) / panels, z1 = ((i + 1) % 2 == 0) ? 0 : 0.18f;
                g.TwoSided(cloth, new List<V3> { P(x, 0.05f, z), P(x1, 0.05f, z1), P(x1, h, z1), P(x, h, z) }, V3.Cross(P(x1 - x, 0, z1 - z), V3.Up).Norm * -1);
            }
            return g;
        }

        /// <summary>A bleached driftwood log with a stub branch.</summary>
        public static Geo Driftwood(string slot, float len = 3f, int seed = 0)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            V3 a = P(-len / 2, 0.12f, 0), m = P(0, 0.2f, r.R(-0.2f, 0.2f)), b = P(len / 2, 0.14f, r.R(-0.3f, 0.3f));
            g.Cylinder(slot, slot, a, m, 0.17f, 0.2f, 9);
            g.Cylinder(slot, slot, m, b, 0.2f, 0.12f, 9);
            g.Cylinder(slot, slot, m + P(0.3f, 0, 0), m + P(0.9f, 0.45f, 0.5f), 0.08f, 0.03f, 6);
            return g;
        }


        // ------------------------------------------------------------------ villa / courtyard
        /// <summary>Pool ladder: two bent steel tubes over the coping and three treads (faces +z = into the pool, top at y 0).</summary>
        public static Geo PoolLadder(string steel, float depth = 1.6f)
        {
            Geo g = NewProp();
            foreach (float x in new[] { -0.28f, 0.28f })
            {
                List<V3> pts = new List<V3>();
                for (int i = 0; i <= 8; i++)
                {
                    double a = Math.PI * i / 8;
                    pts.Add(P(x, 0.55f + 0.32f * (float)Math.Sin(a), -0.32f + 0.32f * (1 - (float)Math.Cos(a))));
                }
                pts.Insert(0, P(x, 0, -0.32f));
                pts.Add(P(x, 0.55f, 0.32f)); pts.Add(P(x, -depth, 0.32f));
                for (int i = 0; i + 1 < pts.Count; i++) g.Cylinder(steel, null, pts[i], pts[i + 1], 0.024f, 0.024f, 8);
            }
            for (int k = 1; k <= 3; k++) g.Box(steel, steel, -0.28f, 0.26f, 0.28f, 0.4f, -k * depth / 3.6f - 0.03f, -k * depth / 3.6f, false);
            return g;
        }

        /// <summary>Agave in a terracotta pot: a rosette of thick pointed leaves.</summary>
        public static Geo PottedAgave(string pot, string leaf, string soil, float s = 1f, int seed = 0)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            g.BothSides(pot, () => g.Lathe(pot, P(0, 0, 0), new List<V2> { Q(0.28f * s, 0), Q(0.4f * s, 0.55f * s), Q(0.45f * s, 0.6f * s), Q(0.45f * s, 0.68f * s), Q(0.4f * s, 0.68f * s) }, 16));   // 1.9.25: the inside above the soil
            g.Lathe(soil, P(0, 0.62f * s, 0), new List<V2> { Q(0.4f * s, 0), Q(0, 0) }, 16);
            int n = 16;
            for (int i = 0; i < n; i++)
            {
                float yaw = 360f * i / n + r.R(-8, 8) + (i % 2) * 11;
                float tilt = i % 2 == 0 ? r.R(25, 40) : r.R(45, 65);
                float len = s * r.R(0.6f, 0.9f) * (i % 2 == 0 ? 0.8f : 1f);
                V3 d = new V3(V2.Dir(yaw) * (float)Math.Sin(tilt * Math.PI / 180), (float)Math.Cos(tilt * Math.PI / 180));
                V3 side = new V3(V2.Dir(yaw + 90), 0) * (0.07f * s);
                V3 b = P(0, 0.64f * s, 0) + new V3(V2.Dir(yaw), 0) * 0.05f * s;
                V3 mid = b + d * len * 0.5f + P(0, 0.04f * s, 0), tip = b + d * len - P(0, len * 0.12f, 0);
                V3 nrm = V3.Cross(side, d).Norm;
                if (nrm.y < 0) nrm = -nrm;
                g.TwoSided(leaf, new List<V3> { b - side, b + side, mid + side * 0.8f, tip, mid - side * 0.8f }, nrm);
            }
            return g;
        }

        /// <summary>Italian cypress: a tall narrow evergreen flame on a short trunk.</summary>
        public static Geo Cypress(string foliage, string trunk, float h = 9f, int seed = 0)
        {
            Geo g = NewProp();
            g.Cylinder(trunk, null, P(0, -0.3f, 0), P(0, 1.2f, 0), 0.22f, 0.18f, 8);
            var prof = new List<V2>();
            float w = h * 0.12f;
            float[] rs = { 0.0f, 0.75f, 0.95f, 1.0f, 0.92f, 0.75f, 0.52f, 0.28f, 0.1f, 0f };
            for (int i = 0; i < rs.Length; i++) prof.Add(Q(w * rs[i], 0.8f + (h - 0.8f) * i / (rs.Length - 1)));
            g.Lathe(foliage, P(0, 0, 0), prof, 14, false, 4f);
            return g;
        }

        /// <summary>Square market parasol: a four-sided canvas canopy with a vented top and a valance.</summary>
        public static Geo MarketParasol(string canvas, string pole, float half = 1.5f, float h = 2.6f)
        {
            Geo g = NewProp();
            g.Cylinder(pole, pole, P(0, -0.3f, 0), P(0, h + 0.45f, 0), 0.04f, 0.035f, 8);
            V3 top = P(0, h + 0.35f, 0);
            V3[] c = { P(-half, h - 0.25f, -half), P(half, h - 0.25f, -half), P(half, h - 0.25f, half), P(-half, h - 0.25f, half) };
            for (int i = 0; i < 4; i++)
            {
                V3 a = c[i], b = c[(i + 1) % 4];
                V3 n = V3.Cross(b - a, top - a).Norm; if (n.y < 0) n = -n;
                g.TwoSided(canvas, new List<V3> { a, b, top }, n);
                V3 o = new V3(((a + b) * 0.5f).XZ, 0).Norm;
                g.TwoSided(canvas, new List<V3> { a, b, b - P(0, 0.18f, 0), a - P(0, 0.18f, 0) }, o);
            }
            g.BothSides(canvas, () => g.Lathe(canvas, top + P(0, 0.02f, 0), new List<V2> { Q(0.32f, 0), Q(0.0f, 0.16f) }, 8));   // 1.9.25: seen from below
            return g;
        }

        /// <summary>Arcade (loggia front): 'bays' round arches on square piers with a tiled lean-to roof. Runs along +x, faces +z.</summary>
        public static Geo Loggia(string wall, string roof, string floor, int bays = 4, float bay = 3.2f, float pier = 0.5f, float springY = 2.4f, float depth = 2.6f)
        {
            Geo g = NewProp();
            float L = bays * bay + pier, top = springY + (bay - pier) / 2 + 0.6f;
            for (int i = 0; i <= bays; i++)
            {
                float x = i * bay;
                g.Box(wall, wall, x, 0, x + pier, pier, -0.4f, springY, false);
                g.Box(wall, wall, x - 0.06f, -0.06f, x + pier + 0.06f, pier + 0.06f, springY - 0.15f, springY, false);
            }
            for (int i = 0; i < bays; i++)
            {
                float x0 = i * bay + pier, x1 = (i + 1) * bay, w = x1 - x0, rr = w / 2;
                var o = new List<V2> { Q(x0, springY), Q(x0, top), Q(x1, top), Q(x1, springY) };
                for (int k = 1; k < 12; k++) { double a = Math.PI * k / 12; o.Add(Q(x0 + rr + rr * (float)Math.Cos(a), springY + rr * (float)Math.Sin(a))); }
                g.Extrude(wall, wall, o, P(0, 0, 0), P(1, 0, 0), P(0, 1, 0), P(0, 0, pier));
            }
            // back wall and roof
            g.Box(wall, wall, 0, -depth, L, -depth + 0.4f, -0.4f, top + 0.4f, false);
            g.Box(floor, wall, 0, -depth, L, pier, -0.4f, 0.02f, false);
            V3 a0 = P(-0.4f, top + 0.9f, -depth - 0.2f), a1 = P(L + 0.4f, top + 0.9f, -depth - 0.2f), b1 = P(L + 0.4f, top - 0.05f, pier + 0.6f), b0 = P(-0.4f, top - 0.05f, pier + 0.6f);
            g.TwoSided(roof, new List<V3> { b0, b1, a1, a0 }, V3.Cross(b1 - b0, a0 - b0).Norm);
            g.Box(wall, wall, -0.1f, -depth, L + 0.1f, pier, top - 0.05f, top, false);
            return g;
        }

        /// <summary>Pergola: four posts, beams and rafters with flowering creeper clumps (x0..x1, z0..z1, on y 0).</summary>
        public static Geo Pergola(string post, string beam, string flowers, float x0, float z0, float x1, float z1, float h = 3.4f, int seed = 0)
        {
            Geo g = NewProp(); Rng r = new Rng(seed);
            foreach (float x in new[] { x0, x1 }) foreach (float z in new[] { z0, z1 }) g.Box(post, post, x - 0.18f, z - 0.18f, x + 0.18f, z + 0.18f, -0.3f, h, false);
            foreach (float z in new[] { z0, z1 }) g.Box(beam, beam, x0 - 0.5f, z - 0.12f, x1 + 0.5f, z + 0.12f, h, h + 0.3f, false);
            int nr = (int)((z1 - z0) / 0.9f);
            for (int i = 0; i <= nr; i++)
            {
                float z = z0 + (z1 - z0) * i / nr;
                g.Box(beam, beam, x0 - 0.7f, z - 0.06f, x1 + 0.7f, z + 0.06f, h + 0.3f, h + 0.52f, false);
            }
            foreach (float z in new[] { z0, z1 })
                for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / 5f)
                {
                    g.Sphere(flowers, P(x + r.R(-0.3f, 0.3f), h + 0.4f, z + r.R(-0.4f, 0.4f)), r.R(0.55f, 0.85f), 10, 7, false, false, 0.7f, 0.08f, (int)(x * 10 + z));
                    if (r.F() < 0.6f) g.Sphere(flowers, P(x + r.R(-0.4f, 0.4f), h - 0.35f, z + r.R(-0.2f, 0.2f)), r.R(0.3f, 0.5f), 8, 6, false, false, 1.4f, 0.06f, (int)(x * 7 + z));
                }
            foreach (float x in new[] { x0, x1 }) foreach (float z in new[] { z0, z1 })
                    g.Cylinder(flowers, null, P(x + 0.2f, 0, z + 0.2f), P(x + 0.15f, h, z + 0.1f), 0.28f, 0.2f, 7);
            return g;
        }


        // ------------------------------------------------------------------ observatory
        /// <summary>Armillary sphere on a turned pedestal: meridian, equator, ecliptic and colure rings round a small globe.</summary>
        public static Geo Armillary(string ring, string ball, string stand, float R = 0.8f)
        {
            Geo g = NewProp();
            float cy = 1.2f + R;
            g.Lathe(stand, P(0, 0, 0), new List<V2> { Q(0.45f, 0), Q(0.42f, 0.12f), Q(0.16f, 0.2f), Q(0.12f, 0.6f), Q(0.2f, 0.75f), Q(0.1f, 0.9f), Q(0.08f, cy - R + 0.02f) }, 16);
            Geo rings = NewProp();
            rings.Torus(ring, P(0, 0, 0), R, 0.035f, 40, 6);
            Geo meridian = NewProp(); meridian.Torus(ring, P(0, 0, 0), R * 1.08f, 0.04f, 40, 6);
            g.Append(meridian, P(0, cy, 0), M3.Euler(0, 90, 0), 1f, true);
            g.Append(rings, P(0, cy, 0), M3.Identity, 1f, true);
            g.Append(rings, P(0, cy, 0), M3.Euler(0, 0, 23.4f), 0.97f, true);
            g.Append(rings, P(0, cy, 0), M3.Euler(90, 90, 0), 0.94f, true);
            g.Append(rings, P(0, cy, 0), M3.Euler(0, 0, 66f), 0.62f, true);
            g.Append(rings, P(0, cy, 0), M3.Euler(0, 0, -66f), 0.62f, true);
            g.Cylinder(ring, ring, P(0, cy - R * 1.25f, 0) , P(0, cy + R * 1.25f, 0), 0.02f, 0.02f, 6);
            g.Sphere(ball, P(0, cy, 0), R * 0.28f, 16, 10, false, true);
            return g;
        }

        /// <summary>Brass refracting telescope on a wooden tripod, aimed up at 'elev' degrees toward +z.</summary>
        public static Geo Telescope(string brass, string wood, float elev = 38f)
        {
            Geo g = NewProp();
            V3 head = P(0, 1.35f, 0);
            for (int k = 0; k < 3; k++)
            {
                V2 d = V2.Dir(60 + 120 * k);
                g.Beam(wood, new V3(d * 0.75f, -0.05f), head, 0.06f, 0.06f);
            }
            Geo tube = NewProp();
            tube.BothSides(brass, () => tube.Lathe(brass, P(0, -0.7f, 0), new List<V2> { Q(0.05f, 0), Q(0.07f, 0.05f), Q(0.07f, 0.3f), Q(0.09f, 0.32f), Q(0.09f, 1.3f), Q(0.12f, 1.35f), Q(0.12f, 1.75f), Q(0.1f, 1.78f) }, 16));   // 1.9.25: the open end
            tube.Lathe(brass, P(0, -0.7f, 0), new List<V2> { Q(0.02f, -0.15f), Q(0.035f, 0.0f) }, 8);
            g.Append(tube, head + P(0, 0.12f, 0), M3.Euler(0, 90 - elev, 0), 1f, true);
            g.Sphere(brass, head + P(0, 0.06f, 0), 0.09f, 10, 6);
            return g;
        }

        /// <summary>Globe in a brass meridian ring on a wooden stand.</summary>
        public static Geo GlobeStand(string globe, string brass, string wood, float R = 0.45f)
        {
            Geo g = NewProp();
            float cy = 0.85f + R;
            for (int k = 0; k < 4; k++)
            {
                V2 d = V2.Dir(45 + 90 * k);
                g.Beam(wood, new V3(d * 0.5f, 0), new V3(d * 0.32f, 0.85f), 0.05f, 0.05f);
            }
            g.BothSides(wood, () => g.Lathe(wood, P(0, 0.82f, 0), new List<V2> { Q(R * 1.25f, 0), Q(R * 1.25f, 0.06f), Q(R * 1.1f, 0.06f) }, 24));   // 1.9.25: seen from below
            g.Sphere(globe, P(0, cy, 0), R, 28, 16, false, true);
            Geo mer = NewProp(); mer.Torus(brass, P(0, 0, 0), R * 1.07f, 0.02f, 36, 5);
            g.Append(mer, P(0, cy, 0), M3.Euler(0, 90, 23.4f), 1f, true);
            return g;
        }

        /// <summary>Brass lamp post with a glowing glass globe.</summary>
        public static Geo LampPost(string brass, string glass, float h = 2.8f)
        {
            Geo g = NewProp();
            g.Lathe(brass, P(0, 0, 0), new List<V2> { Q(0.22f, 0), Q(0.2f, 0.1f), Q(0.08f, 0.18f), Q(0.06f, 0.5f), Q(0.09f, 0.56f), Q(0.05f, 0.62f), Q(0.045f, h - 0.1f), Q(0.12f, h) }, 12);
            g.Sphere(glass, P(0, h + 0.2f, 0), 0.22f, 14, 9);
            g.Lathe(brass, P(0, h + 0.36f, 0), new List<V2> { Q(0.12f, 0), Q(0.05f, 0.1f), Q(0.0f, 0.2f) }, 10);
            return g;
        }


        // ------------------------------------------------------------------ clockwork
        /// <summary>Spur gear lying flat (axis y): toothed rim, spokes and a hub; 'thick' high, centred on y = 0.</summary>
        public static Geo GearWheel(string slot, string hub, float R, int teeth, float thick = 0.3f, int spokes = 6, float rim = 0.18f)
        {
            Geo g = NewProp();
            float td = Math.Min(0.35f * R * 6.2832f / teeth, R * 0.12f), rIn = R - td - R * rim;
            int n = teeth * 4;
            List<V2> outer = new List<V2>(), inner = new List<V2>();
            for (int i = 0; i < n; i++)
            {
                int ph = i % 4;
                float r = ph == 1 || ph == 2 ? R : R - td;
                float a = 360f * (i + (ph == 1 ? 0.15f : ph == 2 ? -0.15f : 0)) / n;
                outer.Add(V2.Dir(a) * r);
                inner.Add(V2.Dir(360f * i / n) * rIn);
            }
            float y0 = -thick / 2, y1 = thick / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                foreach (float y in new[] { y0, y1 })
                {
                    V3 nn = y > 0 ? V3.Up : -V3.Up;
                    if (y > 0) g.Quad(slot, new V3(inner[i], y), new V3(outer[i], y), new V3(outer[j], y), new V3(inner[j], y), nn, false);
                    else g.Quad(slot, new V3(inner[j], y), new V3(outer[j], y), new V3(outer[i], y), new V3(inner[i], y), nn, false);
                }
                V2 e = outer[j] - outer[i]; V2 on = new V2(e.y, -e.x).Norm; if (V2.Dot(on, outer[i]) < 0) on = on * -1f;
                g.Quad(slot, new V3(outer[i], y0), new V3(outer[j], y0), new V3(outer[j], y1), new V3(outer[i], y1), new V3(on, 0), false);
                V2 m = (inner[i] + inner[j]) * 0.5f;
                g.Quad(slot, new V3(inner[j], y0), new V3(inner[i], y0), new V3(inner[i], y1), new V3(inner[j], y1), new V3(m * -1f, 0).Norm, false);
            }
            float hr = Math.Max(0.12f, R * 0.16f);
            g.Cylinder(hub, hub, P(0, y0 - 0.06f, 0), P(0, y1 + 0.06f, 0), hr, hr, 20);
            for (int k = 0; k < spokes; k++)
            {
                V2 d = V2.Dir(360f * k / spokes + 15);
                g.Beam(slot, new V3(d * hr * 0.9f, 0), new V3(d * (rIn + 0.02f), 0), R * 0.07f + 0.05f, thick * 0.7f);
            }
            return g;
        }

        /// <summary>Clock pendulum: a long rod with a lens bob, hung from y = 0 down to -len.</summary>
        public static Geo Pendulum(string rod, string bob, float len = 9f, float bobR = 1.1f)
        {
            Geo g = NewProp();
            g.Beam(rod, P(-0.07f, 0, 0), P(-0.07f, -len, 0), 0.06f, 0.12f);
            g.Beam(rod, P(0.07f, 0, 0), P(0.07f, -len, 0), 0.06f, 0.12f);
            Geo lens = NewProp();
            lens.Lathe(bob, P(0, 0, 0), new List<V2> { Q(0, -0.22f), Q(bobR * 0.7f, -0.14f), Q(bobR, 0), Q(bobR * 0.7f, 0.14f), Q(0, 0.22f) }, 28);
            g.Append(lens, P(0, -len, 0), M3.Euler(0, 90, 0), 1f, true);
            return g;
        }

        /// <summary>A pipe run through the points with flanged joints and an optional hand-wheel valve at the middle.</summary>
        public static void PipeRun(Geo g, string pipe, string flange, IList<V3> pts, float r = 0.22f, bool valve = true)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                g.Cylinder(pipe, null, pts[i], pts[i + 1], r, r, 14);
                V3 d = (pts[i + 1] - pts[i]).Norm;
                foreach (V3 e in new[] { pts[i] + d * 0.12f, pts[i + 1] - d * 0.12f })
                    g.Cylinder(flange, flange, e - d * 0.05f, e + d * 0.05f, r * 1.35f, r * 1.35f, 14);
                if (i > 0) g.Sphere(pipe, pts[i], r * 1.02f, 14, 8);
            }
            if (valve && pts.Count >= 2)
            {
                V3 a = pts[0], b = pts[1], m = V3.Lerp(a, b, 0.5f), d = (b - a).Norm;
                V3 up = Math.Abs(d.y) > 0.9f ? new V3(1, 0, 0) : V3.Up;
                g.Cylinder(flange, flange, m, m + up * (r + 0.45f), 0.05f, 0.05f, 6);
                Geo wheel = NewProp(); wheel.Torus(flange, P(0, 0, 0), 0.32f, 0.035f, 20, 5);
                for (int k = 0; k < 4; k++) wheel.Beam(flange, P(0, 0, 0), new V3(V2.Dir(45 + 90 * k) * 0.31f, 0), 0.03f, 0.03f);
                g.Append(wheel, m + up * (r + 0.45f), M3.UpYaw(up, 0), 1f, true);
            }
        }

        /// <summary>A hanging chain of alternating links from a to b (sagging).</summary>
        public static void Chain(Geo g, string slot, V3 a, V3 b, float sag, float link = 0.22f)
        {
            float len = (b - a).Len;
            int n = Math.Max(2, (int)(len * 1.2f / link));
            V3 prev = a;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                V3 p = V3.Lerp(a, b, t) - new V3(0, sag * 4 * t * (1 - t), 0);
                V3 mid = V3.Lerp(prev, p, 0.5f), d = (p - prev).Norm;
                Geo l = NewProp(); l.Torus(slot, P(0, 0, 0), link * 0.32f, link * 0.08f, 10, 4);
                V3 pp = Kit.Perp(d), q = V3.Cross(d, pp).Norm;
                V3 axis = i % 2 == 0 ? pp : q;
                g.Append(l, mid, new M3(d, axis, V3.Cross(d, axis).Norm), 1f, true);
                prev = p;
            }
        }

        /// <summary>Flat clock hand (spade tip) lying on y = 0 pointing +z from the origin.</summary>
        public static Geo ClockHand(string slot, float len, float w)
        {
            Geo g = NewProp();
            var o = new List<V2> { Q(-w * 0.5f, -len * 0.18f), Q(w * 0.5f, -len * 0.18f), Q(w * 0.35f, len * 0.7f), Q(w * 1.2f, len * 0.8f), Q(0, len), Q(-w * 1.2f, len * 0.8f), Q(-w * 0.35f, len * 0.7f) };
            g.Extrude(slot, slot, o, P(0, 0, 0), P(1, 0, 0), P(0, 0, 1), P(0, 0.03f, 0));
            g.Cylinder(slot, slot, P(0, 0, 0), P(0, 0.06f, 0), w * 1.4f, w * 1.4f, 16);
            return g;
        }


        // ------------------------------------------------------------------ show / stadium
        /// <summary>A box truss between a and b: four chords and zig-zag diagonals ('w' square).</summary>
        public static void Truss(Geo g, string slot, V3 a, V3 b, float w = 0.6f, float chord = 0.05f)
        {
            V3 d = (b - a); float len = d.Len; V3 t = d * (1f / len);
            V3 p = Perp(t), q = V3.Cross(t, p).Norm;
            V3[] c = { p * (w / 2) + q * (w / 2), p * (-w / 2) + q * (w / 2), p * (-w / 2) + q * (-w / 2), p * (w / 2) + q * (-w / 2) };
            foreach (V3 o in c) g.Cylinder(slot, slot, a + o, b + o, chord, chord, 6);   // 1.9.25: capped (open tube ends showed through)
            int n = Math.Max(1, (int)(len / w));
            for (int i = 0; i < n; i++)
            {
                V3 s0 = a + t * (len * i / n), s1 = a + t * (len * (i + 1) / n);
                for (int k = 0; k < 4; k++)
                {
                    V3 o0 = c[k], o1 = c[(k + 1) % 4];
                    g.Cylinder(slot, null, s0 + (i % 2 == 0 ? o0 : o1), s1 + (i % 2 == 0 ? o1 : o0), chord * 0.6f, chord * 0.6f, 4);
                }
            }
        }

        /// <summary>Stage spotlight: a can on a yoke, lens glowing, aimed along local -y.</summary>
        public static Geo Spotlight(string body, string lens, float s = 1f)
        {
            Geo g = NewProp();
            g.Lathe(body, P(0, 0, 0), new List<V2> { Q(0.28f * s, -0.55f * s), Q(0.3f * s, -0.4f * s), Q(0.26f * s, 0.2f * s), Q(0.12f * s, 0.32f * s), Q(0, 0.34f * s) }, 14);
            g.Lathe(lens, P(0, -0.55f * s, 0), new List<V2> { Q(0.27f * s, 0), Q(0, -0.03f * s) }, 14, true);
            g.Box(body, body, -0.34f * s, -0.04f * s, -0.3f * s, 0.04f * s, -0.1f * s, 0.5f * s, false);
            g.Box(body, body, 0.3f * s, -0.04f * s, 0.34f * s, 0.04f * s, -0.1f * s, 0.5f * s, false);
            g.Box(body, body, -0.34f * s, -0.04f * s, 0.34f * s, 0.04f * s, 0.5f * s, 0.56f * s, false);
            return g;
        }

        /// <summary>Grandstand arc facing the centre: a raked bank of seats (crowd texture, rows along the arc), a back wall,
        /// side walls and a front parapet. Angles in V2.Dir degrees.</summary>
        public static void Grandstand(Geo g, string crowd, string wall, string trim, V2 c, float r0, float r1, float y0, float y1, float a0, float a1, int segs)
        {
            var slope = new List<V2> { Q(r0, y0 + 1.0f), Q(r1, y1) };
            g.Lathe(crowd, new V3(c, 0), slope, segs, true, -1f, a0, a1);
            g.Lathe(wall, new V3(c, 0), new List<V2> { Q(r0, y0 - 0.3f), Q(r0, y0 + 1.2f) }, segs, true, -1f, a0, a1);
            g.Lathe(trim, new V3(c, 0), new List<V2> { Q(r0 - 0.15f, y0 + 1.2f), Q(r0 + 0.25f, y0 + 1.25f) }, segs, true, -1f, a0, a1);
            g.Lathe(wall, new V3(c, 0), new List<V2> { Q(r1, y0 - 0.3f), Q(r1, y1 + 2.5f) }, segs, false, -1f, a0, a1);
            g.Lathe(wall, new V3(c, 0), new List<V2> { Q(r1, y1 + 2.5f), Q(r1 - 0.6f, y1 + 2.5f) }, segs, false, -1f, a0, a1);
            // 1.9.25: the back wall's inside above the top row (from the arena it showed its back)
            g.Lathe(wall, new V3(c, 0), new List<V2> { Q(r1 - 0.6f, y1 - 0.6f), Q(r1 - 0.6f, y1 + 2.5f) }, segs, true, -1f, a0, a1);
            foreach (float a in new[] { a0, a1 })
            {
                V2 d = V2.Dir(a);
                var o = new List<V2> { Q(r0, y0 - 0.3f), Q(r1, y0 - 0.3f), Q(r1, y1 + 2.5f), Q(r0, y0 + 1.2f) };
                List<V3> pts = new List<V3>();
                foreach (V2 q in o) pts.Add(new V3(c + d * q.x, q.y));
                V2 side = V2.Dir(a == a0 ? a - 90 : a + 90);
                g.TwoSided(wall, pts, new V3(side, 0));
            }
        }

        /// <summary>A string of pennants hanging between a and b (two-sided triangles in alternating materials).</summary>
        public static void Bunting(Geo g, string[] slots, V3 a, V3 b, float sag, int count, float size = 0.35f, string line = null)
        {
            List<V3> pts = new List<V3>();
            for (int i = 0; i <= count; i++)
            {
                float t = i / (float)count;
                pts.Add(V3.Lerp(a, b, t) - new V3(0, sag * 4 * t * (1 - t), 0));
            }
            V3 side = V3.Cross(b - a, V3.Up).Norm;
            for (int i = 0; i < count; i++)
            {
                V3 p0 = pts[i], p1 = pts[i + 1];
                V3 m = V3.Lerp(p0, p1, 0.5f);
                V3 q0 = V3.Lerp(p0, p1, 0.12f), q1 = V3.Lerp(p0, p1, 0.88f);
                g.TwoSided(slots[i % slots.Length], new List<V3> { q0, q1, m - new V3(0, size * 1.3f, 0) }, side);
                if (line != null) g.Cylinder(line, null, p0, p1, 0.012f, 0.012f, 4);
            }
        }
    }
}
