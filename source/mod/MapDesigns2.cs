// Decksplash Revived 1.9.21: the maps the developers left unfinished, finished.
//   The Strip - the developers' whitebox layout (level8) imported as it was (geometry, grinds, boosts, spawns, paint
//               mesh, out-of-bounds), dressed with real materials and set on the Punchbowl Plaza island.
//   Prism     - built from the "under construction" loading picture (see BuildPrism).
//   Trinity   - built from the "under construction" loading picture (see BuildTrinity).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DeckSplashRevival.MapGen
{
    public static partial class Designs
    {
        /// <summary>Reads a packed resource from res/ (the mod reads its embedded copy, the preview tool the file).</summary>
        public static Func<string, byte[]> Resource;

        // ===================================================================================
        // THE STRIP (Plaza island): the developers' long two-lane strip with raised walkways and glass-roofed end bowls.
        // ===================================================================================
        public const float StripScaleX = 0.94f;           // the whitebox reached +-67.5 m; the paint grid ends at +-64 m

        static MapDef Strip()
        {
            MapDef m = new MapDef { Name = "The Strip", Base = "Plaza", FloorY = 0f, Blurb = "Two long lanes, raised walkways and glass-roofed bowls at both ends" };
            // 1.9.22: a neon grid world - dark glossy panels with glowing grid lines, circuit decks, neon wall bands
            m.Slots["floor"] = SlotDef.Pbr("tr_floor", 8f).Glowing("ffffff", 1.6f);
            m.Slots["ramp"] = SlotDef.Pbr("tr_ramp", 6f).Glowing("ffffff", 1.6f);
            m.Slots["deck"] = SlotDef.Pbr("tr_deck", 8f).Glowing("ffffff", 1.0f);
            m.Slots["wall"] = SlotDef.Pbr("tr_wall", 4f).Glowing("ffffff", 2.0f);
            m.Slots["under"] = SlotDef.Pbr("tr_under", 4f).Glowing("ffffff", 1.2f);
            m.Slots["team1"] = SlotDef.Pbr("tr_team1", 4f).Glowing("ffffff", 1.8f);
            m.Slots["team2"] = SlotDef.Pbr("tr_team2", 4f).Glowing("ffffff", 1.8f);
            m.Slots["beam"] = SlotDef.Pbr("tr_beam", 1f).Glowing("ffffff", 1.6f);
            m.Slots["glass"] = SlotDef.GlassOf("38e8ff", 0.22f);
            m.Slots["sand"] = SlotDef.Pbr("tr_ground", 16f).Glowing("ffffff", 1.2f);
            m.Slots["ground"] = SlotDef.Pbr("tr_ground", 24f).Glowing("ffffff", 1.0f);
            m.Slots["rail"] = SlotDef.Pbr("tr_rail", 2f).Glowing("8ff6ff", 1.6f, true);
            m.Slots["coping"] = SlotDef.Pbr("tr_rail", 2f).Glowing("8ff6ff", 1.6f, true);
            m.Slots["post"] = SlotDef.Pbr("tr_under", 2f);
            m.Slots["city"] = SlotDef.Pbr("tr_city", 40f).Glowing("ffffff", 1.6f).Unshadowed();
            m.Slots["sky"] = SlotDef.Pbr("tr_sky", 1f).Sky(1f);
            m.Slots["trail1"] = SlotDef.Pbr("tr_rail", 1f).Tinted("#ff8a1f").Glowing("ff7a12", 2.6f, true).Unshadowed();
            m.Slots["trail2"] = SlotDef.Pbr("tr_rail", 1f).Tinted("#2fd0ff").Glowing("2fc8ff", 2.6f, true).Unshadowed();
            m.Slots["halo"] = SlotDef.Pbr("tr_rail", 1f).Glowing("8ff6ff", 3f, true).Unshadowed();
            m.Templates["boost"] = "Boosts/Square Boost";
            // the island, sea, trees and sky go: the strip floats in a dark grid world
            m.Hide = new[] { "Arena_Art", "Curbs", "Boosts", "quarterpipe", "OutOfBounds" };
            m.Keep = new[] { "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn" };
            m.ClearX0 = -70; m.ClearX1 = 70; m.ClearZ0 = -17; m.ClearZ1 = 17; m.ClearY0 = -12f; m.ClearY1 = 24;
            m.PlayX0 = -58; m.PlayX1 = 58; m.PlayZ0 = -10.5f; m.PlayZ1 = 10.5f;
            m.Ambient = new[] { 0.07f, 0.09f, 0.14f };
            m.SunColor = new[] { 0.55f, 0.75f, 1f };
            m.SunIntensity = 0.6f;
            m.NoFog = true;
            m.NoSkybox = true;
            m.DecorShadows = true;
            m.Build = BuildStrip;
            return m;
        }

        /// <summary>The mod's own copy (res/ files are embedded as DSR.name).</summary>
        static byte[] Embedded(string name)
        {
            using (Stream st = typeof(Designs).Assembly.GetManifestResourceStream("DSR." + name))
            {
                if (st == null) return null;
                byte[] b = new byte[st.Length];
                int read = 0;
                while (read < b.Length) { int n = st.Read(b, read, b.Length - read); if (n <= 0) break; read += n; }
                return b;
            }
        }

        sealed class Reader
        {
            readonly BinaryReader _r;
            public Reader(byte[] b) { _r = new BinaryReader(new MemoryStream(b)); }
            public int I() { return _r.ReadInt32(); }
            public float F() { return _r.ReadSingle(); }
            public V3 V() { float x = F(), y = F(), z = F(); return new V3(x, y, z); }
            public V2 U() { float x = F(), y = F(); return new V2(x, y); }
            public string S() { int n = I(); return Encoding.UTF8.GetString(_r.ReadBytes(n)); }
            public string Magic() { return Encoding.ASCII.GetString(_r.ReadBytes(4)); }
        }

        /// <summary>Height of the sand bank around the strip: just under the strip's base, falling away to the island.</summary>
        public static float StripSand(float x, float z)
        {
            float cx = 53.1f, rz = 11.6f;
            float dx = Math.Max(0f, Math.Abs(x) - cx) / StripScaleX;
            float d = (float)Math.Sqrt(dx * dx + z * z) - rz;
            if (Math.Abs(x) <= cx) d = Math.Abs(z) - rz;
            if (d < 0) d = 0;
            return Math.Max(-9f, -0.45f - 0.24f * d - 0.012f * d * d);
        }

        static void BuildStrip(Geo g, MapDef m)
        {
            byte[] data = Resource != null ? Resource("map_strip.bin") : Embedded("map_strip.bin");
            if (data == null) throw new InvalidOperationException("The Strip: map_strip.bin is missing");
            Reader r = new Reader(data);
            if (r.Magic() != "DSRM" || r.I() != 1) throw new InvalidOperationException("The Strip: bad map_strip.bin");
            m.SetCentre(g);

            // the developers' geometry: what you see (render-only) and what you hit (collision-only), as they built it
            int groups = r.I();
            for (int k = 0; k < groups; k++)
            {
                string slot = r.S();
                int tris = r.I();
                for (int t = 0; t < tris; t++)
                {
                    V3 a = r.V(), na = r.V(); V2 ua = r.U();
                    V3 b = r.V(), nb = r.V(); V2 ub = r.U();
                    V3 c = r.V(), nc = r.V(); V2 uc = r.U();
                    g.RawTri(slot, false, a, b, c, na, nb, nc, ua, ub, uc);
                    // 1.9.25: the whitebox is one-sided (its walkways had no undersides, its walls no backs): every face
                    // gets a back, so nothing in it can be seen through
                    g.RawTri(slot, false, a, c, b, na * -1, nc * -1, nb * -1, ua, uc, ub);
                }
            }
            int col = r.I();
            for (int t = 0; t < col; t++) { V3 a = r.V(), b = r.V(), c = r.V(); g.RawBlocker(a, b, c); }
            int paint = r.I();
            for (int t = 0; t < paint; t++) { V3 a = r.V(), b = r.V(), c = r.V(); g.RawPaint(a, b, c); }
            int rails = r.I();
            for (int k = 0; k < rails; k++)
            {
                string style = r.S();
                int n = r.I();
                List<V3> pts = new List<V3>();
                for (int i = 0; i < n; i++) pts.Add(r.V());
                g.Rail(pts, style, false);
            }
            int boosts = r.I();
            for (int k = 0; k < boosts; k++) { V3 p = r.V(), f = r.V(), u = r.V(); g.BoostOn(p, f, u); }
            int spawns = r.I();
            for (int k = 0; k < spawns; k++) { int team = r.I(); V3 p = r.V(); float yaw = r.F(); g.Spawn(team, p, yaw); }
            g.LandingZone(r.V());
            int kills = r.I();
            for (int k = 0; k < kills; k++) { V3 a = r.V(), b = r.V(); g.KillBox(a, b); }

            // plinths: the whitebox floated in the sky, so the middle walls and the end bowls stopped above the ground
            g.DecorMode = true;
            for (int side = -1; side <= 1; side += 2)
            {
                g.Wall("under", Q(-16.92f, side * 11.0f), Q(16.92f, side * 11.0f), 0.3f, -2.5f, 2.35f);
                for (int e = -1; e <= 1; e += 2)
                {
                    V2 prev = new V2(0, 0);
                    for (int i = 0; i <= 16; i++)
                    {
                        double a = Math.PI * i / 16;
                        V2 p = Q(e * 53.1f, 0) + new V2(e * (float)Math.Sin(a) * 11.2f * StripScaleX, (float)Math.Cos(a) * 11.2f);
                        if (i > 0) g.Wall("under", prev, p, 0.5f, -4f, 2.6f);
                        prev = p;
                    }
                }
            }
            // under the long side walls (their lower edge follows the lanes, so it rises off the ground in places)
            float[] px = { 17.95f, 22.5f, 26.5f, 37.5f, 47.5f, 56.5f, 61.5f }, py = { 4.27f, 4.5f, 2.5f, -0.5f, -0.5f, 2.5f, 2.5f };
            for (int e = -1; e <= 1; e += 2)
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i + 1 < px.Length; i++)
                    {
                        float xa = e * px[i] * StripScaleX, xb = e * px[i + 1] * StripScaleX, z = side * 10.93f;
                        if (py[i] <= -0.45f && py[i + 1] <= -0.45f) continue;
                        g.Poly("under", new[] { P(xa, -2.5f, z), P(xb, -2.5f, z), P(xb, py[i + 1], z), P(xa, py[i], z) }, new V3(0, 0, side), false, false);
                    }
            g.DecorMode = false;

            // the setting: a sand bank under the strip falling away to the island, palms along both sides
            const int NX = 74, NZ = 34;
            float x0 = -74f, x1 = 74f, z0 = -34f, z1 = 34f;
            V3[,] pos = new V3[NX + 1, NZ + 1]; V3[,] nrm = new V3[NX + 1, NZ + 1]; V2[,] uv = new V2[NX + 1, NZ + 1];
            for (int i = 0; i <= NX; i++)
                for (int j = 0; j <= NZ; j++)
                {
                    float x = x0 + (x1 - x0) * i / NX, z = z0 + (z1 - z0) * j / NZ;
                    pos[i, j] = new V3(x, StripSand(x, z), z);
                    float e = 0.5f;
                    float hx = StripSand(x + e, z) - StripSand(x - e, z), hz = StripSand(x, z + e) - StripSand(x, z - e);
                    nrm[i, j] = new V3(-hx, 2 * e, -hz).Norm;
                    uv[i, j] = new V2(x, z);
                }
            g.PaintOn = false;
            g.Grid("sand", pos, nrm, uv, false, true);
            g.PaintOn = true;
            DressStrip(g);

            // out of bounds around the strip (its walls and glass keep riders in; anything over them is out)
            List<V2> foot = new List<V2>();
            for (int i = 0; i <= 12; i++) foot.Add(Q(53.1f, 0) + new V2((float)Math.Sin(Math.PI * i / 12) * 10.4f, (float)Math.Cos(Math.PI * i / 12) * 11.6f));
            for (int i = 0; i <= 12; i++) foot.Add(Q(-53.1f, 0) + new V2(-(float)Math.Sin(Math.PI * i / 12) * 10.4f, -(float)Math.Cos(Math.PI * i / 12) * 11.6f));
            g.KillOutside(new List<List<V2>> { foot }, 1.2f, -10f, 30f);
        }

        /// <summary>1.9.22: the grid world around The Strip - a grid plain to the horizon under a night sky with a glowing
        /// horizon, a ring of data towers, light pylons along the lanes, neon trails racing across the plain, halo rings
        /// over the end bowls.</summary>
        static void DressStrip(Geo g)
        {
            g.DecorMode = true;
            g.Sphere("sky", P(0, -40, 0), 800, 64, 32, true, true);
            g.Prism("ground", null, Geo.Circle(Q(0, 0), 700, 64), -9.6f, -9.05f, false, false);
            Kit.Rng r = new Kit.Rng(91);
            for (int i = 0; i < 44; i++)
            {
                float a = 360f * i / 44 + r.R(-3, 3), d = r.R(320, 520);
                V2 c = V2.Dir(a) * d;
                float w = r.R(18, 40), dd = r.R(18, 40), h = r.R(30, 170) * (d / 440f);
                g.OBox("city", "city", c, w / 2, dd / 2, a, -9.2f, -9.2f + h, false);
                if (r.F() < 0.4f) g.OBox("city", "city", c, w / 3, dd / 3, a, -9.2f + h, -9.2f + h * 1.25f, false);
            }
            // light pylons along both sides of the lanes
            Geo pylon = new Geo();
            pylon.Box("under", "under", -0.35f, -0.35f, 0.35f, 0.35f, 0, 14, false);
            pylon.Box("halo", "halo", -0.5f, -0.5f, 0.5f, 0.5f, 14, 14.25f, false);
            pylon.Box("halo", "halo", -0.08f, 0.36f, 0.08f, 0.4f, 0.5f, 13.5f, false);
            for (int side = -1; side <= 1; side += 2)
                for (float x = -48f; x <= 48.1f; x += 16f)
                    g.Append(pylon, P(x, StripSand(x, side * 19f), side * 19f), M3.Euler(side > 0 ? 180 : 0), 1f, false);
            // neon trails racing across the plain (thin ribbons of light)
            for (int k = 0; k < 6; k++)
            {
                string slot = k % 2 == 0 ? "trail1" : "trail2";
                float z0 = (k % 2 == 0 ? 1 : -1) * r.R(45, 120), ph = r.R(0, 6.28f), amp = r.R(8, 25);
                V3 prev = new V3();
                for (int i = 0; i <= 60; i++)
                {
                    float x = -260 + 520f * i / 60;
                    float z = z0 + amp * (float)Math.Sin(x / 40f + ph) + (x > 0 && k > 3 ? (x / 3f) : 0);
                    V3 p = P(x, -9.05f, z);
                    if (i > 0) g.Quad(slot, prev, p, p + P(0, 1.3f, 0), prev + P(0, 1.3f, 0), V3.Cross(p - prev, V3.Up).Norm, false, false);
                    if (i > 0) g.Quad(slot, p, prev, prev + P(0, 1.3f, 0), p + P(0, 1.3f, 0), V3.Cross(prev - p, V3.Up).Norm, false, false);
                    prev = p;
                }
            }
            // halo rings over the end bowls
            foreach (float e in new[] { -1f, 1f })
            {
                Geo ring = new Geo(); ring.Torus("halo", P(0, 0, 0), 7.5f, 0.18f, 64, 8);
                g.Append(ring, P(e * 53.1f, 16, 0), M3.Euler(90, 0, e * 12), 1f, false);
                g.Append(ring, P(e * 53.1f, 16, 0), M3.Euler(0, 90, 0), 0.82f, false);
            }
            g.DecorMode = false;
        }

        // ---------------- shared by Prism and Trinity ----------------
        static float YawOf(V2 d) { return (float)(Math.Atan2(d.x, d.y) * 180.0 / Math.PI); }

        /// <summary>Angles (V2.Dir degrees) from a0 to a1 the short way round.</summary>
        static void ShortArc(float y1, float y2, out float a0, out float a1)
        {
            float d = ((y2 - y1) % 360f + 360f) % 360f;
            if (d > 180f) { a0 = y2; a1 = y2 + (360f - d); }
            else { a0 = y1; a1 = y1 + d; }
        }

        /// <summary>Banked boardwalk around a convex polygon of corner centres (counter-clockwise in x/z): the floor is
        /// the polygon grown by 'frad' (rounded corners), the transition 'prof' climbs to a deck 'deckW' wide whose outer
        /// wall drops to 'wallBottom'. Returns the outer outline (for the out-of-bounds) and the outward edge normals.</summary>
        static List<V2> PolyPerimeter(Geo g, IList<V2> cc, float frad, List<V2> prof, float deckW, float wallBottom,
                                      string floorSlot, string rampSlot, string deckSlot, string wallSlot, string copingStyle, out List<V2> normals)
        {
            int n = cc.Count;
            float H = prof[prof.Count - 1].y, run = prof[prof.Count - 1].x;
            float irad = frad + run, orad = irad + deckW;
            normals = new List<V2>();
            for (int i = 0; i < n; i++) { V2 e = cc[(i + 1) % n] - cc[i]; normals.Add(new V2(e.y, -e.x).Norm); }
            // floor
            List<V2> floor = new List<V2>(), outer = new List<V2>();
            for (int i = 0; i < n; i++)
            {
                float a0, a1;
                ShortArc(YawOf(normals[(i + n - 1) % n]), YawOf(normals[i]), out a0, out a1);
                bool fwd = Math.Abs(YawOf(normals[(i + n - 1) % n]) - a0) < 1e-3f || Math.Abs(YawOf(normals[(i + n - 1) % n]) + 360 - a0) < 1e-3f || Math.Abs(YawOf(normals[(i + n - 1) % n]) - 360 - a0) < 1e-3f;
                for (int k = 0; k <= 10; k++)
                {
                    float a = fwd ? a0 + (a1 - a0) * k / 10 : a1 - (a1 - a0) * k / 10;
                    floor.Add(cc[i] + V2.Dir(a) * frad);
                    outer.Add(cc[i] + V2.Dir(a) * orad);
                }
            }
            if (floorSlot != null) g.Prism(floorSlot, null, floor, -0.5f, 0f);
            List<V2> cornerProf = new List<V2>();
            foreach (V2 q in prof) cornerProf.Add(new V2(frad + q.x, q.y));
            for (int i = 0; i < n; i++)
            {
                V2 a = cc[i], b = cc[(i + 1) % n], nn = normals[i];
                float len = (b - a).Len;
                g.Sweep(rampSlot, wallSlot, (a + b) * 0.5f + nn * frad, YawOf(nn), len, prof, 0, true, false, false, Math.Max(2, (int)(len / 6)));
                g.Prism(deckSlot, wallSlot, new List<V2> { a + nn * irad, b + nn * irad, b + nn * orad, a + nn * orad }, wallBottom, H);
                if (copingStyle != null) g.Rail(new[] { new V3(a + nn * (irad + 0.05f), H + 0.04f), new V3(b + nn * (irad + 0.05f), H + 0.04f) }, copingStyle, false);
                float c0, c1;
                ShortArc(YawOf(normals[(i + n - 1) % n]), YawOf(nn), out c0, out c1);
                g.Revolve(rampSlot, a, cornerProf, c0, c1, 12, true, true);
                g.RingDeck(deckSlot, wallSlot, a, irad, orad, c0, c1, 12, wallBottom, H, true, false, true);
                if (copingStyle != null) g.Rail(Geo.ArcPts(a, irad + 0.05f, c0, c1, H + 0.04f, 12), copingStyle, false);
            }
            return outer;
        }

        // ===================================================================================
        // PRISM (Plaza island): the "under construction" picture's raised triangle. Green floor; the team bases in the
        // two corners on the back edge, each with a round pad ringed by a grind (the picture's red circles); dark wall
        // panels along the back; billboards behind black pillars along the two long sides; a round bowl deck with orange
        // walls in the far corner; a three-sided pyramid in the middle.
        // ===================================================================================
        static readonly V2[] PrismCorners = { new V2(-40, -22), new V2(40, -22), new V2(0, 34) };
        const float PrismFrad = 12f;

        static MapDef Prism()
        {
            MapDef m = new MapDef { Name = "Prism", Base = "Plaza", FloorY = 0f, Blurb = "A raised green triangle with team corners, a pyramid and a round bowl deck" };
            // 1.9.22: a space station deck adrift in a nebula - white composite plates, pearlescent ramps, hex grating,
            // navy hull with violet light strips, holographic billboards, amber energy walls
            m.Slots["floor"] = SlotDef.Pbr("ps_floor", 10f).Glowing("ffffff", 1.4f);
            m.Slots["ramp"] = SlotDef.Pbr("ps_ramp", 7f);
            m.Slots["deck"] = SlotDef.Pbr("ps_deck", 4f).Glowing("ffffff", 1.2f);
            m.Slots["wall"] = SlotDef.Pbr("ps_wall", 5f).Glowing("ffffff", 1.6f);
            m.Slots["panel"] = SlotDef.Pbr("ps_hull", 4f).Glowing("ffffff", 1.4f);
            m.Slots["pillar"] = SlotDef.Pbr("ps_pillar", 2f).Glowing("ffffff", 1.6f);
            m.Slots["team1"] = SlotDef.Pbr("ps_team1", 4f).Glowing("ffffff", 1.6f);
            m.Slots["team2"] = SlotDef.Pbr("ps_team2", 4f).Glowing("ffffff", 1.6f);
            m.Slots["board1"] = SlotDef.Pbr("ps_holo1", 16f).Glowing("ffffff", 2.2f);
            m.Slots["board2"] = SlotDef.Pbr("ps_holo2", 16f).Glowing("ffffff", 2.2f);
            m.Slots["orange"] = SlotDef.Pbr("ps_energy", 3f).Glowing("ffffff", 2.0f);
            m.Slots["bowl"] = SlotDef.Pbr("ps_bowl", 7f);
            m.Slots["rail"] = SlotDef.Pbr("ps_chrome", 2f);
            m.Slots["post"] = SlotDef.Pbr("ps_pillar", 2f);
            m.Slots["hull"] = SlotDef.Pbr("ps_hull", 8f).Glowing("ffffff", 1.4f);
            m.Slots["sky"] = SlotDef.Pbr("ps_nebula", 1f).Sky(1f);
            m.Slots["planet"] = SlotDef.Pbr("ps_planet", 1f).Sky(0.35f);
            m.Slots["rings"] = SlotDef.Pbr("ps_rings", 105f).Sky(0.45f);
            m.Slots["crystal"] = SlotDef.GlassOf("dfefff", 0.3f);
            m.Slots["edge"] = SlotDef.Pbr("ps_chrome", 1f).Glowing("e8d8ff", 2.4f, true).Unshadowed();
            m.Slots["red"] = SlotDef.Pbr("ps_chrome", 1f).Tinted("#ff3b5c").Glowing("ff3050", 2.6f, true).Unshadowed();
            m.Slots["green"] = SlotDef.Pbr("ps_chrome", 1f).Tinted("#3bff8a").Glowing("30ff80", 2.6f, true).Unshadowed();
            m.Slots["blue"] = SlotDef.Pbr("ps_chrome", 1f).Tinted("#3b8cff").Glowing("3080ff", 2.6f, true).Unshadowed();
            m.Slots["thrust"] = SlotDef.Pbr("ps_chrome", 1f).Tinted("#b08cff").Glowing("a070ff", 3.2f, true).Unshadowed();
            m.Templates["boost"] = "Boosts/Square Boost";
            // the island and sea go: the deck floats in space
            m.Hide = new[] { "Arena_Art", "Curbs", "Boosts", "quarterpipe", "OutOfBounds" };
            m.Keep = new[] { "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn" };
            m.ClearX0 = -64; m.ClearX1 = 64; m.ClearZ0 = -46; m.ClearZ1 = 60; m.ClearY0 = -12f; m.ClearY1 = 24;
            m.PlayX0 = -50; m.PlayX1 = 50; m.PlayZ0 = -32; m.PlayZ1 = 44;
            m.Ambient = new[] { 0.16f, 0.15f, 0.21f };
            m.SunColor = new[] { 1f, 0.97f, 0.94f };
            m.SunIntensity = 1.2f;
            m.NoFog = true;
            m.NoSkybox = true;
            m.DecorShadows = true;
            m.Build = BuildPrism;
            return m;
        }

        /// <summary>A pyramid with a flat top: hips at the corners, banks between (corners are the top's corner directions).</summary>
        static void Pyramid(Geo g, string top, string ramp, V2 c, float rTop, float rBase, float h, float rot, int sides)
        {
            List<V2> t = Geo.RegularPoly(c, rTop, sides, rot), b = Geo.RegularPoly(c, rBase, sides, rot);
            g.Prism(top, null, t, -0.5f, h);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                V2 mid = (t[i] + t[j]) * 0.5f - c;
                g.Quad(ramp, new V3(b[i], 0), new V3(b[j], 0), new V3(t[j], h), new V3(t[i], h), new V3(mid.x, (rBase - rTop) / Math.Max(h, 0.01f), mid.y).Norm, true);
            }
        }

        static void BuildPrism(Geo g, MapDef m)
        {
            const float H = 2.4f, RUN = 4f, DECK = 3.5f, WB = -10f;
            m.SetCentre(g);
            List<V2> prof = Geo.ProfBank(RUN, H, 1.6f, 5);
            List<V2> normals;
            List<V2> outer = PolyPerimeter(g, PrismCorners, PrismFrad, prof, DECK, WB, "floor", "ramp", "deck", "wall", "coping", out normals);
            V2 cA = PrismCorners[0], cB = PrismCorners[1], cC = PrismCorners[2];
            float rOut = PrismFrad + RUN + DECK;

            // ---- the middle: a three-sided pyramid with the landing zone on top, ledges around it
            V2 mid = Q(0, -4);
            Pyramid(g, "deck", "ramp", mid, 4.2f, 8.6f, 1.5f, 180f, 3);
            g.LandingZone(new V3(mid, 1.5f));
            List<V2> tri = Geo.RegularPoly(mid, 4.2f, 3, 180f);
            for (int i = 0; i < 3; i++) g.Rail(new[] { new V3(tri[i], 1.54f), new V3(tri[(i + 1) % 3], 1.54f) }, "coping", false);

            // ---- the far corner: round bowl deck (raised ring around a bowl), orange walls on its far half
            V2 bc = Q(0, 22.5f);
            const float RB = 6.2f, RD = 10.5f, BH = 1.7f;
            List<V2> qp = Geo.ProfQP(BH, 2.6f, 8);
            List<V2> bowlProf = new List<V2>();
            foreach (V2 q in qp) bowlProf.Add(Q(RB - qp[qp.Count - 1].x + q.x, q.y));
            g.Revolve("bowl", bc, bowlProf, 0, 360, 48, true, true);
            g.RingDeck("bowl", "wall", bc, RB, RD, 0, 360, 48, -0.5f, BH, true, false, false);
            List<V2> bank = Geo.ProfBank(3.2f, BH, 1.2f, 4);
            List<V2> outBank = new List<V2>();
            for (int i = bank.Count - 1; i >= 0; i--) outBank.Add(Q(RD + 3.2f - bank[i].x, bank[i].y));
            g.Revolve("ramp", bc, outBank, 0, 360, 48, true, false);
            g.Rail(Geo.ArcPts(bc, RB + 0.05f, 0, 360, BH + 0.04f, 48), "coping", false);
            for (int k = 0; k < 2; k++)
            {
                float a0 = k == 0 ? -82f : 18f, a1 = k == 0 ? -18f : 82f;
                g.RingDeck("orange", "orange", bc, RD - 0.6f, RD, a0, a1, 12, BH, BH + 1.6f, false, true, true);
            }

            // ---- the back edge: dark wall panels with gaps along the deck, a rail in front of them
            V2 nAB = normals[0];
            for (int k = 0; k < 5; k++)
            {
                float x0 = -34f + k * 14.5f, x1 = x0 + 10f;
                V2 a = Q(x0, cA.y) + nAB * (rOut - 0.6f), b = Q(x1, cA.y) + nAB * (rOut - 0.6f);
                g.Wall("panel", a, b, 0.5f, H, H + 3.2f, "pillar");
            }
            g.RailLine(P(-24, 0.55f, cA.y - PrismFrad + 3.2f), P(24, 0.55f, cA.y - PrismFrad + 3.2f), "rail", true, 0);

            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1 : 1;
                string team = m.Team(side);
                V2 corner = side == 0 ? cA : cB;
                V2 nSide = side == 0 ? normals[2] : normals[1];          // outward normal of the long side (C-A or B-C)
                V2 along = new V2(nSide.y, -nSide.x);                    // runs along that side
                if (V2.Dot(along, cC - corner) < 0) along = along * -1;   // from the team corner towards the far corner

                // team base: round pad ringed by a grind, spawns on it facing the middle
                g.Prism(team, "wall", Geo.Circle(corner, 5.2f, 32), -0.5f, 0.42f);
                g.Rail(Geo.ArcPts(corner, 5.25f, 0, 360, 0.46f, 32), "coping", false);
                V2 toMid = (mid - corner).Norm;
                float face = YawOf(toMid);
                for (int i = 0; i < 8; i++)
                {
                    V2 d = V2.Dir(face - 140f + i * 40f);
                    g.Spawn(side + 1, new V3(corner + d * 3.0f, 0.72f), face);
                }
                // 1.9.22: a beacon mast on the corner deck (was a palm)
                V3 mast = new V3(corner + (corner - mid).Norm * (rOut - 1.6f), H);
                g.Cylinder("pillar", "pillar", mast, mast + P(0, 7, 0), 0.25f, 0.16f, 10);
                g.DecorMode = true;
                g.Sphere(side == 0 ? "red" : "blue", mast + P(0, 7.3f, 0), 0.4f, 12, 8);
                g.DecorMode = false;

                // the long side: billboards on the deck (team colour), black pillars on the floor in front of them
                for (int k = 0; k < 2; k++)
                {
                    float t0 = 22f + k * 26f, t1 = t0 + 16f;
                    V2 a = corner + along * t0 + nSide * (rOut - 0.7f), b = corner + along * t1 + nSide * (rOut - 0.7f);
                    g.Wall(side == 0 ? "board1" : "board2", a, b, 0.35f, H, H + 3.6f, team);
                }
                for (int k = 0; k < 4; k++)
                {
                    V2 pc = corner + along * (26f + k * 10f) + nSide * (PrismFrad - 2.4f);
                    g.OBox("pillar", "pillar", pc, 0.45f, 0.45f, YawOf(along), -0.5f, 3.4f, false);
                }
                // floor rail along the long side, kicker and hump on the way to the middle
                V2 r0 = corner + along * 24f + nSide * (PrismFrad - 6.5f), r1 = corner + along * 46f + nSide * (PrismFrad - 6.5f);
                g.RailLine(new V3(r0, 0.55f), new V3(r1, 0.55f), "rail", true, 0);
                V2 kp = corner + toMid * 15f;
                g.Sweep("ramp", "wall", kp, face, 4.5f, Geo.ProfKicker(1.2f, 32), 0);
                V2 hp = corner + toMid * 26f + new V2(toMid.y, -toMid.x) * (sx * -7f);
                g.Sweep("ramp", "wall", hp, face, 5f, Geo.ProfHump(2.4f, 1.6f, 2.4f, 1.1f), 0, true, true, true);
                // a ledge between the base and the back wall
                V2 lc = Q(sx * 20f, cA.y - 3f);
                g.OBox("deck", "wall", lc, 4.5f, 0.6f, 90, -0.5f, 0.42f);
                g.RailLine(P(lc.x - 4.5f, 0.46f, lc.y + 0.6f), P(lc.x + 4.5f, 0.46f, lc.y + 0.6f), "ledge", false);
                // boosts: towards the middle, towards the bowl, along the back
                g.Boost(new V3(corner + toMid * 9f, 0.02f), face);
                V2 toBowl = (bc - corner).Norm;
                g.Boost(new V3(corner + toBowl * 30f, 0.02f), YawOf(toBowl));
                g.Boost(P(sx * 10f, 0.02f, cA.y - 6f), side == 0 ? 90 : 270);
            }
            m.SetCentre(g);
            g.Boost(P(0, 0.02f, 9f), 0);

            g.KillOutside(new List<List<V2>> { outer }, 0.8f, -14f, 30f);
            DressPrism(g, outer, mid, WB);
        }

        /// <summary>1.9.22: the station around Prism's deck - a hull keel under it with violet thrusters, docking trusses
        /// with beacons off the corners, a crystal prism with rainbow halos floating over the pyramid, a nebula sky and a
        /// ringed gas giant.</summary>
        static void DressPrism(Geo g, List<V2> outer, V2 mid, float wb)
        {
            g.DecorMode = true;
            g.Sphere("sky", P(0, 0, 0), 800, 64, 32, true, true);
            V3 pd = new V3(-0.62f, 0.12f, 0.78f).Norm;
            V3 pc = pd * 470;
            g.Sphere("planet", pc, 125, 64, 32, false, true);
            Geo ring = new Geo();
            ring.Lathe("rings", P(0, 0, 0), new List<V2> { Q(160, 0), Q(265, 0) }, 96, false, 1f);
            ring.Lathe("rings", P(0, -0.5f, 0), new List<V2> { Q(160, 0), Q(265, 0) }, 96, true, 1f);
            g.Append(ring, pc, M3.Euler(30, 0, 18), 1f, false);
            // keel: the deck's outline at the wall bottom tapers to a smaller triangle far below
            V2 cen = new V2(0, 0); foreach (V2 q in outer) cen = cen + q; cen = cen * (1f / outer.Count);
            int n = outer.Count;
            for (int i = 0; i < n; i++)
            {
                V2 a = outer[i], b = outer[(i + 1) % n];
                V2 a2 = cen + (a - cen) * 0.42f, b2 = cen + (b - cen) * 0.42f;
                V3 A = new V3(a, wb), B = new V3(b, wb), A2 = new V3(a2, wb - 16), B2 = new V3(b2, wb - 16);
                V2 o = ((a + b) * 0.5f - cen).Norm;
                g.Quad("hull", A, B, B2, A2, new V3(o.x, -0.6f, o.y).Norm, false, false);
            }
            List<V3> bottom = new List<V3>();
            for (int i = n - 1; i >= 0; i--) bottom.Add(new V3(cen + (outer[i] - cen) * 0.42f, wb - 16));
            g.Poly("hull", bottom, P(0, -1, 0), false, false);
            // thrusters under the three corners
            foreach (V2 c in PrismCorners)
            {
                V2 q = cen + (c - cen) * 0.55f;
                g.Lathe("panel", new V3(q, wb - 13), new List<V2> { Q(1.2f, 2), Q(2.2f, -1), Q(3.0f, -4.5f), Q(2.7f, -4.6f) }, 20);
                g.Lathe("thrust", new V3(q, wb - 13), new List<V2> { Q(2.6f, -4.4f), Q(1.4f, -2.5f), Q(0, -1.5f) }, 20, true);
                g.Lathe("thrust", new V3(q, wb - 17.6f), new List<V2> { Q(2.4f, 0), Q(1.2f, -5), Q(0, -11) }, 16);
            }
            // docking trusses off the corners with beacons
            foreach (V2 c in PrismCorners)
            {
                V2 d = (c - cen).Norm, s = new V2(d.y, -d.x);
                V3 b0 = new V3(c + d * 26, -4f);
                for (int k = 0; k < 4; k++)
                {
                    V3 p0 = new V3(c + d * (26 + k * 7) + s * 1.2f, -4), p1 = new V3(c + d * (26 + k * 7) - s * 1.2f, -4);
                    V3 q0 = p0 + new V3(d * 7, 0), q1 = p1 + new V3(d * 7, 0);
                    g.Beam("pillar", p0, q0, 0.3f, 0.3f); g.Beam("pillar", p1, q1, 0.3f, 0.3f);
                    g.Beam("pillar", p0 + P(0, 2.2f, 0), q0 + P(0, 2.2f, 0), 0.3f, 0.3f);
                    g.Beam("pillar", p0, q1, 0.18f, 0.18f); g.Beam("pillar", p0, p0 + P(0, 2.2f, 0), 0.2f, 0.2f);
                    g.Beam("pillar", p1, p0 + P(0, 2.2f, 0), 0.18f, 0.18f);
                }
                V3 tip = new V3(c + d * 54, -3f);
                g.Cylinder("hull", "hull", tip - new V3(d * 2, 0), tip + new V3(d * 2, 0), 2.6f, 2.6f, 16);
                g.Sphere(k2(c) ? "red" : "green", tip + P(0, 3.2f, 0), 0.5f, 10, 6);
            }
            // the crystal prism floating over the pyramid, with rainbow halos
            Geo prism = new Geo();
            List<V2> tri = Geo.RegularPoly(Q(0, 0), 3.4f, 3, 0);
            prism.Extrude("crystal", "crystal", tri, P(0, -4, 0), P(1, 0, 0), P(0, 0, 1), P(0, 8, 0));
            for (int i = 0; i < 3; i++)
            {
                V2 a = tri[i], b = tri[(i + 1) % 3];
                prism.Cylinder("edge", null, new V3(a, -4), new V3(b, -4), 0.07f, 0.07f, 6);
                prism.Cylinder("edge", null, new V3(a, 4), new V3(b, 4), 0.07f, 0.07f, 6);
                prism.Cylinder("edge", null, new V3(a, -4), new V3(a, 4), 0.07f, 0.07f, 6);
            }
            V3 pp = new V3(mid, 21);
            g.Append(prism, pp, M3.Euler(25, 0, 18), 1f, false);
            string[] hues = { "red", "green", "blue" };
            for (int k = 0; k < 3; k++)
            {
                Geo h = new Geo(); h.Torus(hues[k], P(0, 0, 0), 7.2f + k * 0.45f, 0.09f, 72, 6);
                g.Append(h, pp, M3.Euler(25, 75, 0), 1f, false);
            }
            g.DecorMode = false;
        }
        static bool k2(V2 c) { return c.x < 0; }

        // ===================================================================================
        // TRINITY (Beach): the "under construction" picture's round red arena with three raised bowl platforms, each
        // with a tall coloured wall on its outer side and a tongue ramp down to the floor: yellow (team 1), blue
        // (team 2) and green (neutral, at the back). A mound in the middle with a drum and a ringed grind on top;
        // wall-ride panels between the platforms; a light rim with a bank all round.
        // ===================================================================================
        static MapDef Trinity()
        {
            MapDef m = new MapDef { Name = "Trinity", Base = "Beach", FloorY = 0f, Blurb = "A round red arena with three bowl platforms and a drum in the middle" };
            // 1.9.22: a paint-sport game show - glossy stage floor with a splat-burst graphic, LED decks, vinyl ramps,
            // team billboards, grandstands full of fans, a lighting rig and scoreboards
            m.Slots["floor"] = SlotDef.Pbr("tn_floor", 70f).Glowing("ffffff", 1.2f).AtCentre();
            m.Slots["ramp"] = SlotDef.Pbr("tn_ramp", 6f);
            m.Slots["deck"] = SlotDef.Pbr("tn_led", 6f).Glowing("ffffff", 1.5f);
            m.Slots["wall"] = SlotDef.Pbr("tn_ribbon", 4f).Glowing("ffffff", 1.6f);
            m.Slots["pad"] = SlotDef.Pbr("tn_pad", 6f);
            m.Slots["team1"] = SlotDef.Pbr("tn_team1", 8f);
            m.Slots["team2"] = SlotDef.Pbr("tn_team2", 8f);
            m.Slots["green"] = SlotDef.Pbr("tn_green", 8f);
            m.Slots["panel1"] = SlotDef.Pbr("tn_board1", 6.4f).Glowing("ffffff", 1.8f);
            m.Slots["panel2"] = SlotDef.Pbr("tn_board2", 6.4f).Glowing("ffffff", 1.8f);
            m.Slots["post"] = SlotDef.Pbr("tn_truss", 2f);
            m.Slots["rail"] = SlotDef.Pbr("tn_rail", 2f);
            m.Slots["beachsand"] = new SlotDef("island", 4.11f);
            m.Slots["crowd"] = SlotDef.Pbr("tn_crowd", 14f);
            m.Slots["standwall"] = SlotDef.Pbr("tn_pad", 4f);
            m.Slots["trim"] = SlotDef.Pbr("tn_ribbon", 3f).Glowing("ffffff", 1.6f);
            m.Slots["truss"] = SlotDef.Pbr("tn_truss", 2f);
            m.Slots["screen"] = SlotDef.Pbr("tn_screen", 1f).Glowing("ffffff", 2f).Unshadowed();
            m.Slots["speaker"] = SlotDef.Pbr("tn_speaker", 1.5f);
            m.Slots["lens"] = SlotDef.Pbr("tn_rail", 1f).Tinted("#fff6d8").Glowing("fff1c8", 3f, true).Unshadowed();
            m.DecorShadows = true;
            m.Templates["palm"] = "art/dressing platform 0/palm_tree_stubby2";
            m.Templates["boost"] = "boost/Boost Chevron (2)";
            m.Hide = new[] { "art/arena", "art/dressing platform", "art/rope_rail_long", "art/sand_drifts", "art/Board_Tests", "art/rock_cluster",
                             "art/billboard", "art/Capsule", "art/palm_tree_stubby", "billboards & platforms", "boost", "grind prefabs", "OutOfBounds", "rails" };
            m.Whole = new[] { "art/palm_trees_tall", "art/rocks" };
            m.Keep = new[] { "art/island", "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "DynamicSoundGroupCreator", "Ambient_Sound" };
            m.ClearX0 = -49; m.ClearX1 = 49; m.ClearZ0 = -42; m.ClearZ1 = 42; m.ClearY0 = -0.9f; m.ClearY1 = 18;
            m.PlayX0 = -36; m.PlayX1 = 36; m.PlayZ0 = -36; m.PlayZ1 = 36;
            m.Build = BuildTrinity;
            return m;
        }

        public const float TrinityRim = 41.5f;

        static void BuildTrinity(Geo g, MapDef m)
        {
            const float RF = 33f, RUN = 4.5f, H = 3.0f, WB = -1.6f;
            m.SetCentre(g);
            V2 o = Q(0, 0);
            // ---- floor, bank and rim all round
            g.Prism("floor", null, Geo.Circle(o, RF, 96), -0.5f, 0f);
            List<V2> bank = Geo.ProfBank(RUN, H, 1.8f, 5);
            List<V2> ringProf = new List<V2>();
            foreach (V2 q in bank) ringProf.Add(Q(RF + q.x, q.y));
            g.Revolve("ramp", o, ringProf, 0, 360, 96, true, true);
            g.RingDeck("deck", "wall", o, RF + RUN, TrinityRim, 0, 360, 96, WB, H, true, false, true);
            g.Rail(Geo.ArcPts(o, RF + RUN + 0.05f, 0, 360, H + 0.04f, 96), "coping", false);

            // ---- the three platforms
            const float DP = 22f, RP = 8.5f, RB = 4.6f, HP = 2.2f;
            string[] wallSlot = { "green", "team2", "team1" };
            float[] ang = { 0f, 120f, 240f };
            List<V2> qp = Geo.ProfQP(HP, 2.4f, 8);
            for (int k = 0; k < 3; k++)
            {
                V2 dir = V2.Dir(ang[k]), c = dir * DP;
                // bowl in the middle of the platform
                List<V2> bowlProf = new List<V2>();
                foreach (V2 q in qp) bowlProf.Add(Q(RB - qp[qp.Count - 1].x + q.x, q.y));
                g.Revolve("pad", c, bowlProf, 0, 360, 40, true, true);
                g.RingDeck("pad", "wall", c, RB, RP, 0, 360, 40, -0.5f, HP, true, false, false);
                g.Rail(Geo.ArcPts(c, RB + 0.05f, 0, 360, HP + 0.04f, 40), "coping", false);
                // banks down to the floor all round, and a wide tongue towards the middle
                List<V2> pb = Geo.ProfBank(3.4f, HP, 1.2f, 4);
                List<V2> outB = new List<V2>();
                for (int i = pb.Count - 1; i >= 0; i--) outB.Add(Q(RP + 3.4f - pb[i].x, pb[i].y));
                g.Revolve("ramp", c, outB, 0, 360, 40, true, false);
                V2 toMid = dir * -1;
                g.Sweep("ramp", "wall", c + toMid * (RP + 5.5f), YawOf(dir), 5.5f, Geo.ProfBank(5.5f, HP, 1.4f, 5), 0, true, true, true, 2);   // 1.9.25: closed back (slivers at the round platform)
                // the tall coloured wall round the outer side
                g.RingDeck(wallSlot[k], wallSlot[k], c, RP - 0.7f, RP, ang[k] - 75f, ang[k] + 75f, 20, HP, HP + 2.6f, false, true, true);
            }

            // ---- the middle: a mound with a drum on top (ring grind on the drum, the landing zone above it)
            List<V2> mb = Geo.ProfBank(5.2f, 1.6f, 1.6f, 5);
            List<V2> mound = new List<V2>();
            for (int i = mb.Count - 1; i >= 0; i--) mound.Add(Q(4.8f + 5.2f - mb[i].x, mb[i].y));
            g.Revolve("ramp", o, mound, 0, 360, 48, true, false);
            g.RingDeck("pad", null, o, 3.0f, 4.8f, 0, 360, 48, 0, 1.6f, true, false, false);
            g.Prism("deck", "pad", Geo.Circle(o, 3.0f, 36), -0.5f, 2.5f);
            g.Rail(Geo.ArcPts(o, 3.05f, 0, 360, 2.54f, 36), "coping", false);
            g.LandingZone(P(0, 2.5f, 0));
            // floor grind rings around the middle, in four arcs (gaps to ride through)
            for (int k = 0; k < 4; k++)
            {
                float a0 = 45f + k * 90f - 32f;
                g.Rail(Geo.ArcPts(o, 12.6f, a0, a0 + 64f, 0.55f, 12), "rail", true, 0f);
            }

            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1 : 1;
                float baseAng = side == 0 ? 240f : 120f;
                V2 bdir = V2.Dir(baseAng), bc = bdir * DP;
                float face = YawOf(bdir * -1);
                // spawns on the team platform's deck, facing the middle
                for (int i = 0; i < 8; i++)
                {
                    V2 d = V2.Dir(face + 100f + i * 22.5f);
                    if (i >= 4) d = V2.Dir(face - 100f - (i - 4) * 22.5f);
                    g.Spawn(side + 1, new V3(bc + d * 6.6f, HP + 0.3f), face);
                }
                // wall-ride panels between the team platform and the green one (in a zig-zag, like the picture)
                string panel = side == 0 ? "panel1" : "panel2";
                for (int i = 0; i < 3; i++)
                {
                    float a = (side == 0 ? 300f : 60f) + sx * (i - 1) * 9f;
                    float r = 25.5f - (i % 2) * 5f;
                    V2 pc = V2.Dir(a) * r, t = V2.Dir(a + 90f + sx * (i % 2 == 0 ? 25f : -25f));
                    g.Wall(panel, pc - t * 3.2f, pc + t * 3.2f, 0.3f, -0.5f, 2.6f, "post");
                }
                // ledge and kicker in the front sector (between the two team platforms)
                V2 lc = Q(sx * 7.5f, -21f);
                g.OBox("deck", "wall", lc, 0.6f, 4.2f, 90f + sx * 30f, -0.5f, 0.42f);
                g.Sweep("ramp", "wall", Q(sx * 15f, -6f), YawOf(Q(-sx, 0.35f)), 4f, Geo.ProfKicker(1.1f, 30), 0);
                // boosts: off the tongue towards the middle and round the back
                // 1.9.22: on the platform's front deck, into the drop towards the middle (it was inside the middle mound)
                g.Boost(new V3(bc + bdir * -6.5f, HP + 0.02f), face);
                g.Boost(new V3(V2.Dir(side == 0 ? 315f : 45f) * 27f, 0.02f), side == 0 ? 45f : 315f);
            }
            g.Boost(P(0, 0.02f, -24f), 0);

            BeachSandFillShapes(g, m, H, new List<List<V2>> { Geo.Circle(o, TrinityRim, 96) });
            m.SetCentre(g);
            g.KillOutside(new List<List<V2>> { Geo.Circle(o, TrinityRim, 96) }, 1.4f, H - 2.0f, 16f);
            g.KillBox(P(-150, -60, -150), P(150, -6, 150));
            DressTrinity(g, H);
        }

        /// <summary>1.9.22: Trinity's show set - three grandstands of fans between the platforms, scoreboards on truss
        /// towers behind the platforms, a lighting ring with spotlights and banners over the arena, speaker stacks.</summary>
        static void DressTrinity(Geo g, float H)
        {
            V2 o = Q(0, 0);
            g.DecorMode = true;
            foreach (float a in new[] { 60f, 180f, 300f })
                Kit.Grandstand(g, "crowd", "standwall", "trim", o, 44.5f, 58f, H - 0.1f, H + 10f, a - 38, a + 38, 24);
            // three truss towers at the stands' ends carry the lighting ring
            float ringR = 27f, ringY = 19f;
            Geo spot = Kit.Spotlight("truss", "lens", 1.2f);
            foreach (float a in new[] { 60f, 180f, 300f })
            {
                foreach (float s in new[] { -42f, 42f })
                {
                    V2 b = V2.Dir(a + s) * 43.2f;
                    Kit.Truss(g, "truss", new V3(b, H - 0.2f), new V3(b, ringY + 1.5f), 0.9f, 0.06f);
                }
                V2 mid = V2.Dir(a) * 43.2f;
                Kit.Truss(g, "truss", new V3(V2.Dir(a - 42) * 43.2f, ringY + 1.5f), new V3(V2.Dir(a + 42) * 43.2f, ringY + 1.5f), 0.9f, 0.06f);
                Kit.Truss(g, "truss", new V3(mid * 0.82f, ringY + 1.5f), new V3(V2.Dir(a) * ringR, ringY + 0.5f), 0.9f, 0.06f);
            }
            for (int k = 0; k < 36; k++)
            {
                V2 p0 = V2.Dir(k * 10f) * ringR, p1 = V2.Dir((k + 1) * 10f) * ringR;
                Kit.Truss(g, "truss", new V3(p0, ringY), new V3(p1, ringY), 0.9f, 0.06f);
            }
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f + 15f;
                V2 p = V2.Dir(a) * ringR;
                V3 aim = (P(0, 0, 0) - new V3(p, ringY)).Norm;
                g.Append(spot, new V3(p, ringY - 0.9f), M3.UpYaw(aim * -1f, 0), 1f, false);
            }
            // banners hanging from the ring
            string[] ban = { "team1", "green", "team2" };
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f + 30f;
                V2 d = V2.Dir(a), t = V2.Dir(a + 90);
                V3 top = new V3(d * (ringR + 0.6f), ringY - 0.4f);
                g.TwoSided(ban[k % 3], new List<V3> { top - new V3(t, 0) * 1.6f, top + new V3(t, 0) * 1.6f, top + new V3(t, 0) * 1.6f - P(0, 6, 0), top - new V3(t, 0) * 1.6f - P(0, 6, 0) }, new V3(d, 0));
            }
            // scoreboards on truss towers behind the three platforms, facing the middle
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                V2 d = V2.Dir(a), t = V2.Dir(a + 90);
                V2 c = d * 47f;
                Kit.Truss(g, "truss", new V3(c - t * 5.5f, H - 0.2f), new V3(c - t * 5.5f, H + 16f), 0.9f, 0.06f);
                Kit.Truss(g, "truss", new V3(c + t * 5.5f, H - 0.2f), new V3(c + t * 5.5f, H + 16f), 0.9f, 0.06f);
                g.OBox("truss", "truss", c + d * 0.35f, 0.3f, 6.2f, a + 90, H + 8.2f, H + 15.4f, false);
                V3 bl = new V3(c - t * 5.8f - d * 0.1f, H + 8.5f), br = new V3(c + t * 5.8f - d * 0.1f, H + 8.5f);
                g.Picture("screen", bl, br - bl, P(0, 6.6f, 0), new V3(d * -1f, 0));
                g.OBox("speaker", "speaker", c - t * 8.5f, 1.1f, 1.1f, a, H - 0.1f, H + 5f, false);
                g.OBox("speaker", "speaker", c + t * 8.5f, 1.1f, 1.1f, a, H - 0.1f, H + 5f, false);
            }
            g.DecorMode = false;
        }

        /// <summary>The beach maps' sand fill (see BeachSandFill) round any footprint.</summary>
        static void BeachSandFillShapes(Geo g, MapDef m, float deckH, List<List<V2>> shapes)
        {
            m.SetCentre(g);
            List<float> yaws = new List<float>();
            for (int i = 0; i < 360; i++) yaws.Add(i);
            yaws.Add(360f);
            float[] ts = { -1f, 0f, 0.15f, 0.35f, 0.6f, 0.85f, 1f };
            int nu = yaws.Count, nv = ts.Length;
            V3[,] pos = new V3[nu, nv]; V3[,] nrm = new V3[nu, nv]; V2[,] uv = new V2[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                V2 d = V2.Dir(yaws[i]);
                float rIn = 0;
                foreach (List<V2> sh in shapes) rIn = Math.Max(rIn, RayHit(sh, d).Len);
                float rEnd, hEnd;
                RimAt(yaws[i], out rEnd, out hEnd);
                if (rEnd < rIn + 0.5f) rEnd = rIn + 0.5f;
                float yIn = deckH - 0.03f;
                for (int j = 0; j < nv; j++)
                {
                    float t = ts[j];
                    float r = t < 0 ? rIn - 0.8f : rIn + (rEnd - rIn) * t;
                    float sm = t <= 0 ? 0 : t * t * (3 - 2 * t);
                    V2 q = d * r;
                    pos[i, j] = new V3(q, yIn + (hEnd - yIn) * sm);
                    uv[i, j] = q;
                }
            }
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    V3 du = pos[Math.Min(i + 1, nu - 1), j] - pos[Math.Max(i - 1, 0), j];
                    V3 dv = pos[i, Math.Min(j + 1, nv - 1)] - pos[i, Math.Max(j - 1, 0)];
                    V3 n = V3.Cross(dv, du).Norm;
                    if (n.y < 0) n = -n;
                    nrm[i, j] = n;
                }
            bool was = g.PaintOn;
            g.PaintOn = false;
            g.Grid("beachsand", pos, nrm, uv, false, true);
            g.PaintOn = was;
        }
    }
}
