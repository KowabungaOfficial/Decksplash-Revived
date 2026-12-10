// DeckSplash Revival - the five extra maps. Pure C# (shared with the preview tool).
// Each map is built inside one of the game's own map scenes ("Base"), reusing that scene's
// lighting, sky, water, ambience, materials, props, boost pads and rail look.
// Team 1 (orange) starts at -x, team 2 (blue) at +x. The two halves are rotated 180 degrees (Splatoon style).
using System;
using System.Collections.Generic;

namespace DeckSplashRevival.MapGen
{
    public sealed class SlotDef
    {
        public string Material; public float Mpr;
        /// <summary>Optional DeckSplash Revival texture (res/tex_NAME.jpg + _n.png) painted onto a copy of Material.</summary>
        public string Tex;
        public float Metal = 0f, Smooth = 0.25f;
        public SlotDef(string material, float metresPerRepeat) { Material = material; Mpr = metresPerRepeat; }
        public SlotDef(string material, float metresPerRepeat, string tex, float smooth = 0.25f, float metal = 0f)
        { Material = material; Mpr = metresPerRepeat; Tex = tex; Smooth = smooth; Metal = metal; }
    }

    public sealed class MapDef
    {
        public string Name, Base, Blurb;
        public float FloorY, OffsetX, OffsetZ;
        public readonly Dictionary<string, SlotDef> Slots = new Dictionary<string, SlotDef>();
        public readonly Dictionary<string, string> Templates = new Dictionary<string, string>();   // prop name -> scene path
        public string[] Hide = new string[0];        // scene paths switched off ("=path" exact, otherwise prefix)
        public string[] Keep = new string[0];        // scene paths never switched off by the clear pass
        // clear pass (design space, relative to the map centre and floor): scene objects in this volume are switched off
        public float ClearX0 = -60, ClearZ0 = -45, ClearX1 = 60, ClearZ1 = 45, ClearY0 = -3, ClearY1 = 14, ClearRadius = 0;
        public float PlayX0 = -50, PlayZ0 = -35, PlayX1 = 50, PlayZ1 = 35;   // bot target area
        public string RailSlot = "rail", PostSlot = "post";
        public Action<Geo, MapDef> Build;
        Geo _geo;

        public Geo Geometry
        {
            get
            {
                if (_geo == null)
                {
                    Geo g = new Geo();
                    SetCentre(g);
                    Build(g, this);
                    _geo = g;
                }
                return _geo;
            }
        }

        public void SetHalf(Geo g, int side) { g.X = Xf.Make(side == 0 ? 0 : 180, OffsetX, FloorY, OffsetZ); }
        public void SetCentre(Geo g) { g.X = Xf.Make(0, OffsetX, FloorY, OffsetZ); }
        public string Team(int side) { return side == 0 ? "team1" : "team2"; }
    }

    public static class Designs
    {
        static List<MapDef> _all;
        public static List<MapDef> All { get { if (_all == null) _all = Create(); return _all; } }

        public static MapDef Find(string name)
        {
            if (name == null) return null;
            foreach (MapDef m in All) if (string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)) return m;
            return null;
        }

        static List<MapDef> Create()
        {
            return new List<MapDef> { Lagoon(), Sandcastle(), Courtyard(), Orrery(), Gearworks() };
        }

        // shorthand
        static V3 P(float x, float y, float z) { return new V3(x, y, z); }
        static V2 Q(float x, float z) { return new V2(x, z); }

        static List<V3> Sub(List<V3> pts, int start, int count) { return pts.GetRange(start, count); }

        /// <summary>Rounded-rectangle boardwalk around the arena with a transition (quarter-pipe or bank) down to the
        /// floor. The two short sides leave a gap of +-baseHalf for the team bases. Returns the floor edge.</summary>
        static void Perimeter(Geo g, MapDef m, float ox, float oz, float orad, float deckW, List<V2> prof, float baseHalf, float wallBottom,
                              string floorSlot, string rampSlot, string deckSlot, string wallSlot, string copingStyle,
                              out float fx, out float fz, out float frad)
        {
            float H = prof[prof.Count - 1].y, run = prof[prof.Count - 1].x;
            float ix = ox - deckW, iz = oz - deckW, irad = orad - deckW;
            fx = ix - run; fz = iz - run; frad = irad - run;
            float cx = ox - orad, cz = oz - orad;
            m.SetCentre(g);
            if (floorSlot != null) g.Prism(floorSlot, null, Geo.RoundRect(-fx, -fz, fx, fz, frad, 12), -0.5f, 0f);
            for (int s = 0; s < 2; s++)
            {
                float sg = s == 0 ? 1 : -1;
                g.Sweep(rampSlot, wallSlot, Q(0, sg * fz), s == 0 ? 0 : 180, 2 * cx, prof, 0, true, false, false, 6);
                g.Box(deckSlot, wallSlot, -cx, sg > 0 ? iz : -oz, cx, sg > 0 ? oz : -iz, wallBottom, H);
                if (copingStyle != null) g.Rail(new[] { P(-cx, H + 0.04f, sg * (iz + 0.05f)), P(cx, H + 0.04f, sg * (iz + 0.05f)) }, copingStyle, false);
                // short sides (x = +-), split around the base
                float sx = s == 0 ? -1 : 1;
                float yaw = s == 0 ? 270 : 90;
                if (baseHalf <= 0.01f)
                {
                    g.Sweep(rampSlot, wallSlot, Q(sx * fx, 0), yaw, 2 * cz, prof, 0, true, false, false, 6);
                    g.Box(deckSlot, wallSlot, s == 0 ? -ox : ix, -cz, s == 0 ? -ix : ox, cz, wallBottom, H);
                    if (copingStyle != null) g.Rail(new[] { P(sx * (ix + 0.05f), H + 0.04f, -cz), P(sx * (ix + 0.05f), H + 0.04f, cz) }, copingStyle, false);
                }
                else
                {
                    for (int k = 0; k < 2; k++)
                    {
                        float kz = k == 0 ? 1 : -1;
                        float mid = kz * (cz + baseHalf) / 2, w = cz - baseHalf;
                        g.Sweep(rampSlot, wallSlot, Q(sx * fx, mid), yaw, w, prof, 0, true, true, false, 3);
                        g.Box(deckSlot, wallSlot, s == 0 ? -ox : ix, k == 0 ? baseHalf : -cz, s == 0 ? -ix : ox, k == 0 ? cz : -baseHalf, wallBottom, H);
                        if (copingStyle != null) g.Rail(new[] { P(sx * (ix + 0.05f), H + 0.04f, kz * (baseHalf + 0.25f)), P(sx * (ix + 0.05f), H + 0.04f, kz * cz) }, copingStyle, false);
                    }
                }
            }
            V2[] cc = { Q(cx, cz), Q(cx, -cz), Q(-cx, -cz), Q(-cx, cz) };
            float[] a0 = { 0, 90, 180, 270 };
            List<V2> cornerProf = new List<V2>();
            foreach (V2 q in prof) cornerProf.Add(Q(frad + q.x, q.y));
            for (int c = 0; c < 4; c++)
            {
                g.Revolve(rampSlot, cc[c], cornerProf, a0[c], a0[c] + 90, 12, true, true);
                g.RingDeck(deckSlot, wallSlot, cc[c], irad, orad, a0[c], a0[c] + 90, 12, wallBottom, H, true, false, true);
                if (copingStyle != null) g.Rail(Geo.ArcPts(cc[c], irad + 0.05f, a0[c], a0[c] + 90, H + 0.04f, 12), copingStyle, false);
            }
        }

        static void Spawns8(Geo g, int side, float x0, float x1, float zHalf, float y)
        {
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                    g.Spawn(side + 1, P(j == 0 ? x0 : x1, y + 0.3f, -zHalf + i * (2 * zHalf / 3)), 90);
        }

        static void Funbox(Geo g, string top, string ramp, string wall, float cx, float cz, float sx, float sz, float h, float run, bool rail)
        {
            g.Box(top, wall, cx - sx / 2, cz - sz / 2, cx + sx / 2, cz + sz / 2, -0.5f, h);
            List<V2> b = Geo.ProfBank(run, h, Math.Min(1.5f, run * 0.45f), 4);
            g.Sweep(ramp, wall, Q(cx - sx / 2 - run, cz), 90, sz, b, 0, true, true, false);
            g.Sweep(ramp, wall, Q(cx + sx / 2 + run, cz), 270, sz, b, 0, true, true, false);
            g.Sweep(ramp, wall, Q(cx, cz + sz / 2 + run), 180, sx, b, 0, true, true, false);
            g.Sweep(ramp, wall, Q(cx, cz - sz / 2 - run), 0, sx, b, 0, true, true, false);
            if (rail) g.RailLine(P(cx, h + 0.45f, cz - sz / 2 + 0.8f), P(cx, h + 0.45f, cz + sz / 2 - 0.8f), "rail", true, h);
        }

        static void Planter(Geo g, MapDef m, V2 c, float r, float h, string prop, float yaw, bool square = false)
        {
            if (square) g.Prism("dirt", "planter", Geo.Rect(c.x - r, c.y - r, c.x + r, c.y + r), -0.5f, h, false);
            else g.Prism("dirt", "planter", Geo.Circle(c, r, 20), -0.5f, h, false);
            if (prop != null) g.Prop(prop, new V3(c, h), yaw);
        }

        static List<V2> Stadium(float halfW, float halfLen, float r, int segs)
        {
            // pill shape along z: straight sides x = +-halfW between z = +-halfLen, round ends of radius halfW
            List<V2> p = new List<V2>();
            for (int i = 0; i <= segs; i++) p.Add(Q(0, halfLen) + V2.Dir(90 - 180f * i / segs) * r);
            for (int i = 0; i <= segs; i++) p.Add(Q(0, -halfLen) + V2.Dir(270 - 180f * i / segs) * r);
            return p;
        }

        // ===================================================================================
        // 1. CORAL LAGOON (Beach): sunken mosaic arena ringed by a quarter-pipe and a boardwalk,
        //    a volcano in the middle, funboxes, kickers, ledges and lane rails.
        // ===================================================================================
        static MapDef BeachCommon(string name, string blurb)
        {
            MapDef m = new MapDef { Name = name, Base = "Beach", FloorY = 0f, Blurb = blurb };
            m.Slots["floor"] = new SlotDef("floor_tile_small", 5.94f);
            m.Slots["deck"] = new SlotDef("WoodPlatform", 3.6f, "planks", 0.2f);
            m.Slots["wall"] = new SlotDef("sandy_bricks", 5.6f);
            m.Slots["ramp"] = new SlotDef("Ramp_mat", 4.7f);
            m.Slots["green"] = new SlotDef("turtle 1", 1.5f);
            m.Slots["purple"] = new SlotDef("seahorse 1", 1.5f);
            m.Slots["dark"] = new SlotDef("anchor", 1.5f);
            m.Slots["team1"] = new SlotDef("fish", 1.5f);
            m.Slots["team2"] = new SlotDef("octopus 1", 1.5f);
            m.Slots["planter"] = new SlotDef("round_platform_blocks", 2.4f, "stone_blocks", 0.15f);
            m.Slots["dirt"] = new SlotDef("dirt", 2.95f);
            m.Slots["ledge"] = new SlotDef("concrete", 4f, "park_concrete");
            m.Slots["sand"] = new SlotDef("Sand_drift", 2f);
            m.Slots["rail"] = new SlotDef("rail_painted_metal", 2f);
            m.Slots["post"] = new SlotDef("rail_painted_metal", 2f);
            m.Templates["palm"] = "art/dressing platform 0/palm_tree_stubby2";
            m.Templates["palm2"] = "art/palm_tree_stubby2";
            m.Templates["boost"] = "boost/Boost Chevron (2)";
            m.Hide = new[] { "art/arena", "art/dressing platform", "art/rope_rail_long", "art/sand_drifts", "art/Board_Tests", "art/rock_cluster",
                             "art/billboard", "art/Capsule", "art/palm_tree_stubby", "billboards & platforms", "boost", "grind prefabs", "OutOfBounds", "rails" };
            m.Keep = new[] { "art/island", "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "DynamicSoundGroupCreator", "Ambient_Sound" };
            m.ClearX0 = -49; m.ClearX1 = 49; m.ClearZ0 = -40; m.ClearZ1 = 40; m.ClearY0 = -0.9f; m.ClearY1 = 18;
            m.PlayX0 = -46; m.PlayX1 = 46; m.PlayZ0 = -36; m.PlayZ1 = 36;
            return m;
        }

        static MapDef Lagoon()
        {
            MapDef m = BeachCommon("Coral Lagoon", "A sunken mosaic bowl ringed by a quarter-pipe boardwalk, with a volcano in the middle");
            m.Build = BuildLagoon;
            return m;
        }

        static void BuildLagoon(Geo g, MapDef m)
        {
            const float H = 3.0f;
            float fx, fz, frad;
            Perimeter(g, m, 39, 38.5f, 21, 4, Geo.ProfQP(H, 3.4f, 12), 8, -1.6f, "floor", "ramp", "deck", "wall", "coping", out fx, out fz, out frad);

            // centre: the volcano with a turtle-mosaic top and coping on two sides
            m.SetCentre(g);
            List<V2> bank = Geo.ProfBank(5.3f, 2.2f, 2.0f, 6);
            List<V2> vol = new List<V2>();
            foreach (V2 q in bank) vol.Add(Q(9.5f - q.x, q.y));
            g.Revolve("ramp", Q(0, 0), vol, 0, 360, 48, true, false);
            g.Prism("green", "ramp", Geo.Circle(Q(0, 0), 4.2f, 48), 0, 2.2f);
            List<V3> ring = Geo.ArcPts(Q(0, 0), 4.28f, 0, 360, 2.24f, 48);
            g.Rail(Sub(ring, 2, 9), "coping", false);
            g.Rail(Sub(ring, 26, 9), "coping", false);
            g.DecorMode = true;
            g.RingDeck("purple", null, Q(0, 0), 9.9f, 11.2f, 0, 360, 48, 0, 0.012f, true, false, false);
            g.DecorMode = false;
            g.LandingZone(P(0, 2.2f, 0));

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base: raised team-mosaic deck in the lagoon notch, wide drop-in bank
                g.Box(team, "wall", -48, -8, -35, 8, -1.6f, H);
                g.Sweep("ramp", "wall", Q(-27.5f, 0), 270, 16, Geo.ProfBank(7.5f, H, 2.4f, 6), 0, true, true, false, 4);
                Spawns8(g, side, -45.5f, -41.5f, 6, H);
                g.Prop("palm", P(-37, H, 13), 30);
                g.Prop("palm", P(-37, H, -13), 200);

                // funbox with a flat rail on top
                Funbox(g, "green", "ramp", "wall", -18, 0, 4, 7, 1.0f, 3, true);
                // kickers aimed at the middle
                g.Sweep("ramp", "wall", Q(-24, 19), 108, 4.5f, Geo.ProfKicker(1.4f, 32), 0);
                g.Sweep("ramp", "wall", Q(-24, -19), 72, 4.5f, Geo.ProfKicker(1.4f, 32), 0);
                // manual-pad ledges with grind edges
                g.Box("ledge", "ledge", -17, 24, -5, 25.4f, -0.5f, 0.5f);
                g.RailLine(P(-17, 0.53f, 24.0f), P(-5, 0.53f, 24.0f), "ledge", false);
                g.Box("ledge", "ledge", -17, -25.4f, -5, -24, -0.5f, 0.5f);
                g.RailLine(P(-17, 0.53f, -24.0f), P(-5, 0.53f, -24.0f), "ledge", false);
                // palm planters
                Planter(g, m, Q(-27, 13), 2.0f, 0.8f, "palm2", 40);
                Planter(g, m, Q(-27, -13), 2.0f, 0.8f, "palm2", 220);
                Planter(g, m, Q(-9, 17), 1.8f, 0.8f, "palm2", 130);
                Planter(g, m, Q(-9, -17), 1.8f, 0.8f, "palm2", 310);
                // lane rails
                g.RailLine(P(-24, 0.55f, 28.4f), P(-8, 0.55f, 28.4f), "rail", true, 0);
                g.RailLine(P(-24, 0.55f, -28.4f), P(-8, 0.55f, -28.4f), "rail", true, 0);
                // boosts
                g.Boost(P(-25.5f, 0.02f, 0), 90);
                g.Boost(P(-3, 0.02f, 27.5f), 90);
                g.Boost(P(-3, 0.02f, -27.5f), 90);
                // dark anchor mosaic "doormats" under the kickers' run-ups
                g.DecorMode = true;
                g.Prism("dark", null, Geo.Rect(-30, 17, -26, 21), 0, 0.012f);
                g.Prism("dark", null, Geo.Rect(-30, -21, -26, -17), 0, 0.012f);
                g.DecorMode = false;
            }
            BeachKill(g, m, 3.0f);
        }

        static void BeachKill(Geo g, MapDef m, float deckH)
        {
            m.SetCentre(g);
            List<List<V2>> shapes = new List<List<V2>> { Geo.RoundRect(-39, -38.5f, 39, 38.5f, 21), Geo.Rect(-48, -8, 48, 8) };
            g.KillOutside(shapes, 1.4f, deckH - 2.0f, 16f);
            g.KillBox(P(-150, -60, -150), P(150, -6, 150));
        }

        // ===================================================================================
        // 2. SANDCASTLE (Beach): a three-tier sandcastle ringed by a moat bowl, banked edges,
        //    turrets, kickers that clear the moat and a tower to fight over.
        // ===================================================================================
        static MapDef Sandcastle()
        {
            MapDef m = BeachCommon("Sandcastle", "A three-tier sandcastle ringed by a moat, with turrets, banks and gap kickers");
            m.Build = BuildSandcastle;
            return m;
        }

        static void BuildSandcastle(Geo g, MapDef m)
        {
            const float H = 2.6f;
            float fx, fz, frad;
            Perimeter(g, m, 39, 38.5f, 21, 3.5f, Geo.ProfBank(5.5f, H, 2.0f, 5), 8, -1.6f, null, "sand", "deck", "wall", null, out fx, out fz, out frad);
            m.SetCentre(g);
            // plaza floor with a hole for the moat: built as a ring + corner fillers
            List<V2> plaza = Geo.RoundRect(-fx, -fz, fx, fz, frad, 12);
            // floor ring outside the moat (r >= 19.5): split the rounded rect into 4 quadrant polygons around the circle
            for (int q = 0; q < 4; q++)
            {
                float a0 = q * 90, a1 = a0 + 90;
                List<V2> poly = new List<V2>();
                // arc of the moat edge from a1 back to a0
                for (int i = 0; i <= 12; i++) poly.Add(V2.Dir(a1 - 90f * i / 12) * 19.5f);
                // then the outer boundary points that lie in this quadrant, walking from angle a0 to a1
                List<V2> outer = new List<V2>();
                foreach (V2 p in plaza)
                {
                    double ang = Math.Atan2(p.x, p.y) * 180 / Math.PI; if (ang < 0) ang += 360;
                    if (ang >= a0 - 1e-3 && ang <= a1 + 1e-3) outer.Add(p);
                }
                outer.Sort((u, v) => { double au = Math.Atan2(u.x, u.y) * 180 / Math.PI; if (au < 0) au += 360; double av = Math.Atan2(v.x, v.y) * 180 / Math.PI; if (av < 0) av += 360; if (q == 0) { if (au > 270) au -= 360; if (av > 270) av -= 360; } return au.CompareTo(av); });
                V2 ra = V2.Dir(a0), rb = V2.Dir(a1);
                poly.Add(RayHit(plaza, ra));
                foreach (V2 p in outer) poly.Add(p);
                poly.Add(RayHit(plaza, rb));
                g.Prism("floor", null, poly, -0.5f, 0);
            }
            // moat: outer wall down, flat bottom, inner wall up to the first tier
            List<V2> outerWall = Geo.ProfQP(1.8f, 2.8f, 8);
            List<V2> ow = new List<V2>();
            float owRun = outerWall[outerWall.Count - 1].x;
            foreach (V2 q in outerWall) ow.Add(Q(19.5f - owRun + q.x, -1.8f + q.y));
            g.Revolve("ramp", Q(0, 0), ow, 0, 360, 48, true, true);
            g.RingDeck("dark", null, Q(0, 0), 14.6f, 19.5f - owRun + 0.01f, 0, 360, 48, -2.3f, -1.8f, true, false, false);
            List<V2> innerWall = Geo.ProfQP(3.2f, 3.4f, 10);
            List<V2> iw = new List<V2>();
            foreach (V2 q in innerWall) iw.Add(Q(14.6f - q.x, -1.8f + q.y));
            g.Revolve("ramp", Q(0, 0), iw, 0, 360, 48, true, false);
            float t1r = 14.6f - innerWall[innerWall.Count - 1].x;     // ~11.2
            // tier 1 ring (y 1.4) with coping on its outer lip
            g.RingDeck("floor", "wall", Q(0, 0), 7.2f, t1r, 0, 360, 48, -1.8f, 1.4f, true, false, false);
            List<V3> lip = Geo.ArcPts(Q(0, 0), t1r + 0.05f, 0, 360, 1.44f, 48);
            for (int k = 0; k < 4; k++) g.Rail(Sub(lip, k * 12 + 2, 9), "coping", false);
            // tier 2 (y 3.0) with diagonal banks and brick walls
            g.Prism("purple", "wall", Geo.Circle(Q(0, 0), 7.2f, 48), 1.4f, 3.0f);
            foreach (float a in new[] { 45f, 135f, 225f, 315f })
            {
                V2 d = V2.Dir(a);
                g.Sweep("ramp", "wall", d * 10.2f, a + 180, 4, Geo.ProfBank(3.0f, 1.6f, 1.2f, 4), 1.4f, true, true, false);
            }
            foreach (float a in new[] { 0f, 90f, 180f, 270f }) g.Rail(Geo.ArcPts(Q(0, 0), 7.25f, a - 26, a + 26, 3.04f, 6), "coping", false);
            // tower top (y 4.6) with a palm and coping
            g.Prism("green", "wall", Geo.Circle(Q(0, 0), 3.2f, 32), 3.0f, 4.6f);
            g.LandingZone(P(0, 4.6f, 0));
            g.Rail(Geo.ArcPts(Q(0, 0), 3.27f, -50, 50, 4.64f, 9), "coping", false);
            g.Rail(Geo.ArcPts(Q(0, 0), 3.27f, 130, 230, 4.64f, 9), "coping", false);

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base on the notch with a drop-in bank
                g.Box(team, "wall", -48, -8, -35.5f, 8, -1.6f, H);
                g.Sweep("sand", "wall", Q(-29.2f, 0), 270, 16, Geo.ProfBank(6.3f, H, 2.2f, 5), 0, true, true, false, 4);
                Spawns8(g, side, -46, -42, 6, H);
                // bank up to the tower from tier 2
                g.Sweep("ramp", "wall", Q(-6.2f, 0), 90, 3, Geo.ProfBank(3.0f, 1.6f, 1.2f, 4), 3.0f, true, true, false);
                // turrets with coping rings
                foreach (V2 c in new[] { Q(-25, 21), Q(-25, -21) })
                {
                    g.Prism("dark", "wall", Geo.Circle(c, 2.4f, 24), -0.5f, 1.1f);
                    g.Rail(Geo.ArcPts(c, 2.46f, 0, 360, 1.14f, 24), "coping", false);
                }
                // gap kickers that clear the moat onto tier 1
                g.Boost(P(-29.5f, 0.02f, 9), 90);
                g.Boost(P(-29.5f, 0.02f, -9), 90);
                g.Sweep("ramp", "wall", Q(-26.5f, 9), 98, 4.5f, Geo.ProfKicker(1.5f, 30), 0);
                g.Sweep("ramp", "wall", Q(-26.5f, -9), 82, 4.5f, Geo.ProfKicker(1.5f, 30), 0);
                // castle-wall ledges along the lanes
                g.Box("planter", "wall", -18, 26.5f, -6, 27.7f, -0.5f, 0.6f);
                g.RailLine(P(-18, 0.63f, 26.5f), P(-6, 0.63f, 26.5f), "ledge", false);
                g.Box("planter", "wall", -18, -27.7f, -6, -26.5f, -0.5f, 0.6f);
                g.RailLine(P(-18, 0.63f, -26.5f), P(-6, 0.63f, -26.5f), "ledge", false);
                // palms on the boardwalk corners
                g.Prop("palm", P(-37.2f, H, 12.5f), 70);
                g.Prop("palm", P(-37.2f, H, -12.5f), 250);
                Planter(g, m, Q(-31, 21), 1.6f, 0.7f, "palm2", 15);
                Planter(g, m, Q(-31, -21), 1.6f, 0.7f, "palm2", 195);
                g.Boost(P(-24, 0.02f, 0), 90);
            }
            BeachKill(g, m, H);
        }

        static V2 RayHit(List<V2> poly, V2 dir)
        {
            // first intersection of a ray from the origin with a polygon boundary
            float best = float.MaxValue;
            for (int i = 0; i < poly.Count; i++)
            {
                V2 a = poly[i], b = poly[(i + 1) % poly.Count];
                V2 e = b - a;
                float den = V2.Cross(dir, e);
                if (Math.Abs(den) < 1e-7f) continue;
                float t = V2.Cross(a, e) / den, u = V2.Cross(a, dir) / den;
                if (t > 0 && u >= -1e-5f && u <= 1 + 1e-5f) best = Math.Min(best, t);
            }
            return dir * best;
        }

        // ===================================================================================
        // 3. POOL COURTYARD (Plaza): team-coloured yellow vs blue courtyards split by a deep empty pool.
        // ===================================================================================
        static MapDef Courtyard()
        {
            MapDef m = new MapDef { Name = "Pool Courtyard", Base = "Plaza", FloorY = 0f, Blurb = "Yellow and blue courtyards split by a deep empty pool" };
            m.Slots["floor"] = new SlotDef("big_tiles_AT", 5.0f);
            m.Slots["deck"] = new SlotDef("concrete", 6f, "park_concrete");
            m.Slots["wall"] = new SlotDef("round_platform_blocks", 3f, "stone_blocks", 0.15f);
            m.Slots["ramp"] = new SlotDef("Ramp_mat_tiling", 6f);
            m.Slots["pool"] = new SlotDef("concrete", 3f, "pool_tiles", 0.55f);
            m.Slots["green"] = new SlotDef("hex_boost", 3.4f);
            m.Slots["team1"] = new SlotDef("wood_paint_yellow", 3.4f);
            m.Slots["team2"] = new SlotDef("wood_paint_blue 1", 3.4f);
            m.Slots["planter"] = new SlotDef("round_platform_blocks", 2.4f, "stone_blocks", 0.15f);
            m.Slots["dirt"] = new SlotDef("Sand_drift", 2f);
            m.Slots["ledge"] = new SlotDef("concrete", 4f, "park_concrete");
            m.Slots["rail"] = new SlotDef("grind_paint", 3.8f);
            m.Slots["post"] = new SlotDef("rail_AT", 2.4f);
            m.Templates["palm"] = "Arena_Art/Trees/palm_tree_stubby2";
            m.Templates["boost"] = "Boosts/Square Boost";
            m.Hide = new[] { "Arena_Art/arena_floor", "Arena_Art/curb", "Curbs", "Arena_Art/Grinds", "Arena_Art/billboards", "Boosts", "quarterpipe", "Arena_Art/sand_drifts", "OutOfBounds" };
            m.Keep = new[] { "Arena_Art/island", "Arena_Art/sea", "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn" };
            m.ClearX0 = -54; m.ClearX1 = 54; m.ClearZ0 = -40; m.ClearZ1 = 40; m.ClearY0 = -2.2f; m.ClearY1 = 18;
            m.PlayX0 = -50; m.PlayX1 = 50; m.PlayZ0 = -36; m.PlayZ1 = 36;
            m.Build = BuildCourtyard;
            return m;
        }

        static void BuildCourtyard(Geo g, MapDef m)
        {
            const float H = 2.4f;
            float fx, fz, frad;
            Perimeter(g, m, 52, 38, 10, 3, Geo.ProfQP(H, 2.8f, 10), 12, -3.5f, null, "ramp", "deck", "wall", "coping", out fx, out fz, out frad);
            m.SetCentre(g);
            // the pool: 16 m wide, 56 m long, 2.4 m deep
            const float PW = 8f, PL = 20f, PD = 2.4f;
            List<V2> qp = Geo.ProfQP(PD, 2.8f, 10);
            float prun = qp[qp.Count - 1].x, pb = PW - prun;
            g.Sweep("ramp", "wall", Q(-pb, 0), 270, 2 * PL, qp, -PD, true, false, false, 8);
            g.Sweep("ramp", "wall", Q(pb, 0), 90, 2 * PL, qp, -PD, true, false, false, 8);
            List<V2> endProf = new List<V2>();
            foreach (V2 q in qp) endProf.Add(Q(pb + q.x, -PD + q.y));
            g.Revolve("ramp", Q(0, PL), endProf, -90, 90, 20, true, true);
            g.Revolve("ramp", Q(0, -PL), endProf, 90, 270, 20, true, true);
            g.Prism("pool", null, Stadium(pb, PL, pb, 20), -PD - 0.5f, -PD);
            g.LandingZone(P(0, -PD, 0));
            g.RailLine(P(-PW - 0.05f, 0.04f, -PL), P(-PW - 0.05f, 0.04f, PL), "coping", false);
            g.RailLine(P(PW + 0.05f, 0.04f, PL), P(PW + 0.05f, 0.04f, -PL), "coping", false);
            g.Rail(Geo.ArcPts(Q(0, PL), PW + 0.05f, -88, 88, 0.04f, 20), "coping", false);
            g.Rail(Geo.ArcPts(Q(0, -PL), PW + 0.05f, 92, 268, 0.04f, 20), "coping", false);
            // floor around the pool (pieces; parts hidden under the perimeter transitions are fine)
            g.Prism("floor", null, Geo.Rect(-fx - 0.5f, -fz - 0.5f, -PW, fz + 0.5f), -0.5f, 0);
            g.Prism("floor", null, Geo.Rect(PW, -fz - 0.5f, fx + 0.5f, fz + 0.5f), -0.5f, 0);
            for (int e = 0; e < 2; e++)
            {
                float sg = e == 0 ? 1 : -1;
                List<V2> piece = new List<V2> { Q(-PW, sg * PL), Q(-PW, sg * (fz + 0.5f)), Q(PW, sg * (fz + 0.5f)), Q(PW, sg * PL) };
                for (int i = 1; i < 20; i++) piece.Add(Q(0, sg * PL) + V2.Dir(e == 0 ? 90 - 180f * i / 20 : 90 + 180f * i / 20) * PW);
                g.Prism("floor", null, piece, -0.5f, 0);
            }
            // green hex-mosaic bands across the middle lanes
            g.DecorMode = true;
            g.Prism("green", null, Geo.Rect(-PW, 29.5f, PW, 31.0f), 0, 0.012f);
            g.Prism("green", null, Geo.Rect(-PW, -31.0f, PW, -29.5f), 0, 0.012f);
            g.DecorMode = false;

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base: team-colour deck with a wide drop-in
                g.Box(team, "wall", -52, -12, -42, 12, -3.5f, H);
                g.Sweep("ramp", "wall", Q(-35, 0), 270, 24, Geo.ProfBank(7, H, 2.2f, 6), 0, true, true, false, 6);
                Spawns8(g, side, -50, -46, 9, H);
                g.Prop("palm", P(-50.5f, H, 16), 20);
                g.Prop("palm", P(-50.5f, H, -16), 200);
                // team-colour mosaic courtyard in front of the base
                g.DecorMode = true;
                g.Prism(team, null, Geo.Rect(-35, -12, -29, 12), 0, 0.012f);
                g.DecorMode = false;
                // manual pad straight down the middle, rails on both edges
                g.Box("ledge", "ledge", -27, -1.5f, -16, 1.5f, -0.5f, 0.42f);
                g.RailLine(P(-27, 0.45f, 1.5f), P(-16, 0.45f, 1.5f), "ledge", false);
                g.RailLine(P(-16, 0.45f, -1.5f), P(-27, 0.45f, -1.5f), "ledge", false);
                // pyramids in the corners
                Funbox(g, team, "ramp", "wall", -35, 24, 3, 3, 1.3f, 3.2f, false);
                Funbox(g, team, "ramp", "wall", -35, -24, 3, 3, 1.3f, 3.2f, false);
                // kickers toward the pool
                g.Sweep("ramp", "wall", Q(-24, 13), 95, 4.5f, Geo.ProfKicker(1.3f, 30), 0);
                g.Sweep("ramp", "wall", Q(-24, -13), 85, 4.5f, Geo.ProfKicker(1.3f, 30), 0);
                // square planters with palms
                Planter(g, m, Q(-22, 23), 1.6f, 0.9f, "palm", 10, true);
                Planter(g, m, Q(-22, -23), 1.6f, 0.9f, "palm", 190, true);
                Planter(g, m, Q(-37, 8.5f), 1.4f, 0.9f, null, 0, true);
                Planter(g, m, Q(-37, -8.5f), 1.4f, 0.9f, null, 0, true);
                // rails along the pool
                g.RailLine(P(-11.5f, 0.55f, -15), P(-11.5f, 0.55f, 15), "rail", true, 0);
                // lane rails along the walls
                g.RailLine(P(-30, 0.55f, 28.8f), P(-14, 0.55f, 28.8f), "rail", true, 0);
                g.RailLine(P(-30, 0.55f, -28.8f), P(-14, 0.55f, -28.8f), "rail", true, 0);
                // boosts
                g.Boost(P(-32, 0.02f, 0), 90);
                g.Boost(P(-12, 0.02f, 26), 90);
                g.Boost(P(-12, 0.02f, -26), 90);
            }
            m.SetCentre(g);
            g.KillOutside(new List<List<V2>> { Geo.RoundRect(-52, -38, 52, 38, 10) }, 1.5f, -3.6f, 14f);
            g.KillBox(P(-150, -60, -150), P(150, -8, 150));
        }

        // ===================================================================================
        // 4. ORRERY (Observatory): a round track under the turning planets, a deep sun bowl (in the
        //    old sun dome's colours) in the middle, Mars vs Earth spawn balconies, orbit rails and kickers.
        // ===================================================================================
        static MapDef Orrery()
        {
            MapDef m = new MapDef { Name = "Orrery", Base = "Observatory", FloorY = 17.03f, Blurb = "A round track under the turning planets with a deep sun bowl" };
            m.Slots["floor"] = new SlotDef("Long_ramp_ground", 6f, "observatory_panels", 0.45f, 0.15f);
            m.Slots["ramp"] = new SlotDef("spawn_platform_mat", 2.3f);
            m.Slots["deck"] = new SlotDef("brass_mat", 3f);
            m.Slots["wall"] = new SlotDef("brass_mat", 3f);
            m.Slots["bowl"] = new SlotDef("gapFloor_mat", 12f);
            m.Slots["sun"] = new SlotDef("PlatformSun_mat", 4.9f);       // the original sun dome's glow, red at the bottom
            m.Slots["trim"] = new SlotDef("velvet_mat", 6f);
            m.Slots["team1"] = new SlotDef("Mars_mat", 6f);
            m.Slots["team2"] = new SlotDef("Earth_mat", 6f);
            m.Slots["vent"] = new SlotDef("Ground_vent", 2.4f);
            m.Slots["rail"] = new SlotDef("GrindRail_mat", 2.5f);
            m.Slots["post"] = new SlotDef("GrindPole_mat", 3.4f);
            m.Templates["boost"] = "Boosts/Straight_Boost_Observatory";
            m.Hide = new[] { "Observatory_geo/Arena_ground_observatory/sections", "Observatory_geo/Arena_ground_observatory/Arena_ground_observatory_Midd",
                             "Observatory_geo/Arena_ground_observatory/Arena_ground_Frame", "=Observatory_geo/Arena_Central_platform_observatory/Central_Platform",
                             "Observatory_geo/Arena_Central_platform_observatory/Central_Platfrom", "Observatory_geo/Long_Ramp", "Observatory_geo/ground_vent",
                             "Observatory_geo/observatory_spawn_area", "Observatory_geo/Ground_pipe", "Boosts", "Observatory_geo/Planets/Jupiter",
                             "Observatory_geo/Arena_Central_platform_observatory/Central_Platform (1)" };
            m.Keep = new[] { "Observatory_geo/OuterCasing", "Observatory_geo/Planets", "Observatory_geo/outer_grinds", "Observatory_geo/OuterRim_Grills",
                             "Observatory_geo/Arena_ground_observatory/outerRim",
                             "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "Reflection Probe", "New Shit/OuterCasing", "_CurvyGlobal_" };
            m.ClearRadius = 30.5f; m.ClearY0 = -3.5f; m.ClearY1 = 2.6f;
            m.PlayX0 = -29; m.PlayX1 = 29; m.PlayZ0 = -29; m.PlayZ1 = 29;
            m.Build = BuildOrrery;
            return m;
        }

        static void BuildOrrery(Geo g, MapDef m)
        {
            const float H = 2.02f;
            m.SetCentre(g);
            // floor ring between the bowl and the outer bank
            g.RingDeck("floor", null, Q(0, 0), 12f, 25.6f, 0, 360, 64, -0.5f, 0, true, false, false);
            // outer bank up to the observatory rim
            List<V2> ob = Geo.ProfBank(4.4f, H, 2.0f, 5);
            List<V2> obr = new List<V2>();
            foreach (V2 q in ob) obr.Add(Q(25.6f + q.x, q.y));
            g.Revolve("ramp", Q(0, 0), obr, 0, 360, 64, true, true);
            g.RingDeck("deck", "wall", Q(0, 0), 30f, 31.0f, 0, 360, 64, -1.5f, H, true, false, true);
            // sun bowl
            List<V2> qp = Geo.ProfQP(2.6f, 3.2f, 10);
            float run = qp[qp.Count - 1].x;
            List<V2> bowl = new List<V2>();
            foreach (V2 q in qp) bowl.Add(Q(12 - run + q.x, -2.6f + q.y));
            g.Revolve("sun", Q(0, 0), bowl, 0, 360, 64, true, true);
            g.Prism("bowl", null, Geo.Circle(Q(0, 0), 12 - run + 0.01f, 64), -3.1f, -2.6f);
            g.LandingZone(P(0, -2.6f, 0));
            List<V3> lip = Geo.ArcPts(Q(0, 0), 12.05f, 0, 360, 0.04f, 48);
            for (int k = 0; k < 4; k++) g.Rail(Sub(lip, k * 12 + 2, 9), "coping", false);
            // velvet zodiac ring on the floor
            g.DecorMode = true;
            g.RingDeck("trim", null, Q(0, 0), 12.6f, 13.6f, 0, 360, 48, 0, 0.012f, true, false, false);
            g.RingDeck("trim", null, Q(0, 0), 24.6f, 25.4f, 0, 360, 64, 0, 0.012f, true, false, false);
            g.DecorMode = false;

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // balcony base (Mars / Earth) with a drop-in toward the sun bowl
                g.Box(team, "wall", -31.5f, -6, -22, 6, -1.5f, H);
                g.Sweep("ramp", "wall", Q(-16.5f, 0), 270, 12, Geo.ProfBank(5.5f, H, 2.0f, 5), 0, true, true, false, 4);
                Spawns8(g, side, -29.5f, -25.5f, 4.5f, H);
                g.Boost(P(-15.2f, 0.02f, 0), 90);
                // orbit kickers on the track, launching along the ring toward the other half
                foreach (float a in new[] { 212f, 328f })
                {
                    V2 c = V2.Dir(a) * 19.5f;
                    g.Sweep("ramp", "wall", c, a < 270 ? a - 90 : a + 90, 4, Geo.ProfKicker(1.3f, 30), 0);
                }
                // orbit rails along the track
                g.Rail(Geo.ArcPts(Q(0, 0), 17.2f, 226, 250, 0.55f, 5), "rail", true, 0);
                g.Rail(Geo.ArcPts(Q(0, 0), 17.2f, 290, 314, 0.55f, 5), "rail", true, 0);
                // brass hubs on the track: small round boxes with coping
                foreach (float a in new[] { 240f, 300f })
                {
                    V2 c = V2.Dir(a) * 22f;
                    g.Prism("vent", "wall", Geo.Circle(c, 1.5f, 20), -0.5f, 0.6f);
                    g.Rail(Geo.ArcPts(c, 1.55f, 0, 360, 0.63f, 20), "coping", false);
                }
                g.Boost(P(0, 0.02f, 19.5f), side == 0 ? 270 : 270);
            }
            m.SetCentre(g);
            g.KillOutside(new List<List<V2>> { Geo.Circle(Q(0, 0), 33f, 48) }, 0f, -1f, 9f);
            g.KillBox(P(-150, -60, -150), P(150, -7, 150));
        }

        // ===================================================================================
        // 5. GEARWORKS (Quadrant): inside the clock - an octagonal gear pit, raised corner
        //    terraces, brass quarter-pipes and long lanes with boost strips.
        // ===================================================================================
        static MapDef Gearworks()
        {
            MapDef m = new MapDef { Name = "Gearworks", Base = "Quadrant", FloorY = 5.0f, OffsetX = -4.1f, OffsetZ = -12.4f,
                                    Blurb = "Inside the clock: an octagonal gear pit, raised terraces and brass quarter-pipes" };
            m.Slots["floor"] = new SlotDef("brass walls", 5f, "gear_plates", 0.4f, 0.35f);
            m.Slots["floor2"] = new SlotDef("Arena_ground_mat_Middle 1", 3.85f);
            m.Slots["ramp"] = new SlotDef("Arena_ground_mat_Middle 1", 3.85f);
            m.Slots["deck"] = new SlotDef("brass walls", 6f);
            m.Slots["wall"] = new SlotDef("brass walls", 6f);
            m.Slots["pit"] = new SlotDef("gapFloor_mat", 8f);
            m.Slots["vent"] = new SlotDef("Ground_vent", 2.4f);
            m.Slots["team1"] = new SlotDef("Mars_mat", 6f);
            m.Slots["team2"] = new SlotDef("Earth_mat", 6f);
            m.Slots["rail"] = new SlotDef("GrindRail_mat", 1.6f);
            m.Slots["post"] = new SlotDef("GrindPole_mat", 3.7f);
            m.Templates["boost"] = "boost strips/boost strips/boost strip (15)";
            m.Templates["lamp"] = "Art Geometry/outside lamps/lamp (2)";
            m.Hide = new[] { "Art Geometry/l_shape", "grinds", "boost strips", "Art Geometry/ground vents", "wallcolliders", "OutOfBounds", "level_lshape_paintmesh", "quarterpipe",
                             "=EventSystem", "=UICamera" };     // leftovers in this scene (an extra input system, camera and audio listener)
            m.Keep = new[] { "Art Geometry/OuterCasing", "Roof", "Lighting", "Point Lights", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "_CurvyGlobal_", "Art Geometry/Planets" };
            m.ClearRadius = 52f; m.ClearY0 = -0.4f; m.ClearY1 = 10f;
            m.PlayX0 = -46; m.PlayX1 = 46; m.PlayZ0 = -38; m.PlayZ1 = 38;
            m.Build = BuildGearworks;
            return m;
        }

        static void BuildGearworks(Geo g, MapDef m)
        {
            const float H = 2.6f;
            float fx, fz, frad;
            Perimeter(g, m, 44, 40, 16, 3, Geo.ProfQP(H, 3.0f, 12), 8, -0.6f, null, "ramp", "deck", "wall", "coping", out fx, out fz, out frad);
            m.SetCentre(g);
            // floor around the octagonal pit: a big octagon-free floor made of 4 quadrant polygons
            List<V2> floorOutline = Geo.RoundRect(-fx, -fz, fx, fz, frad, 12);
            List<V2> pitLip = Geo.RegularPoly(Q(0, 0), 12.4f, 8, 22.5f);
            for (int q = 0; q < 4; q++)
            {
                float a0 = q * 90, a1 = a0 + 90;
                // pit edge from a0 to a1 (octagon vertices at 22.5 + 45k), then the outer outline back from a1 to a0
                List<V2> ring = new List<V2>();
                ring.Add(RayHit(pitLip, V2.Dir(a0)));
                ring.Add(pitLip[(q * 2) % 8]);
                ring.Add(pitLip[(q * 2 + 1) % 8]);
                ring.Add(RayHit(pitLip, V2.Dir(a1)));
                // walk the outer outline from a1 back to a0
                ring.Add(RayHit(floorOutline, V2.Dir(a1)));
                List<V2> outer = new List<V2>();
                foreach (V2 p in floorOutline)
                {
                    double ang = Math.Atan2(p.x, p.y) * 180 / Math.PI; if (ang < 0) ang += 360;
                    if (q == 0 && ang > 270) ang -= 360;
                    if (ang > a0 + 1e-3 && ang < a1 - 1e-3) outer.Add(p);
                }
                outer.Sort((u, v) => { double au = Math.Atan2(u.x, u.y) * 180 / Math.PI; if (au < 0) au += 360; if (q == 0 && au > 270) au -= 360; double av = Math.Atan2(v.x, v.y) * 180 / Math.PI; if (av < 0) av += 360; if (q == 0 && av > 270) av -= 360; return av.CompareTo(au); });
                ring.AddRange(outer);
                ring.Add(RayHit(floorOutline, V2.Dir(a0)));
                g.Prism("floor", null, ring, -0.6f, 0);
            }
            // pit: faceted transition (8 sides), grate floor, central hub
            List<V2> qp = Geo.ProfQP(2.4f, 2.8f, 10);
            float run = qp[qp.Count - 1].x;
            List<V2> pit = new List<V2>();
            foreach (V2 q in qp) pit.Add(Q(12.4f - run + q.x, -2.4f + q.y));
            g.Revolve("ramp", Q(0, 0), pit, 22.5f, 382.5f, 8, true, true);
            g.Prism("pit", null, Geo.RegularPoly(Q(0, 0), 12.4f - run + 0.02f, 8, 22.5f), -2.9f, -2.4f);
            // central gear hub: a low mound you can roll over, vent on top (the landing zone)
            List<V2> hb = Geo.ProfBank(2.4f, 0.8f, 1.2f, 5);
            List<V2> hub = new List<V2>();
            foreach (V2 q in hb) hub.Add(Q(4.6f - q.x, -2.4f + q.y));
            g.Revolve("ramp", Q(0, 0), hub, 0, 360, 32, true, false);
            g.Prism("vent", "wall", Geo.Circle(Q(0, 0), 2.2f, 32), -2.9f, -1.6f);
            g.LandingZone(P(0, -1.6f, 0));
            for (int k = 0; k < 8; k++)
            {
                if (k == 1 || k == 5) continue;    // leave the lip open where the base lines arrive
                V2 a = pitLip[k], b = pitLip[(k + 1) % 8];
                V2 o = ((a + b) * 0.5f).Norm * 0.05f;
                g.RailLine(new V3(a + o, 0.04f), new V3(b + o, 0.04f), "coping", false);
            }
            // clock face: a brass rim around the pit and hour markers on the floor
            g.DecorMode = true;
            g.RingDeck("deck", null, Q(0, 0), 12.7f, 13.3f, 0, 360, 48, 0, 0.012f, false, false, false);
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f;
                bool major = k % 3 == 0;
                g.OBox("deck", null, V2.Dir(a) * (major ? 15.4f : 14.9f), major ? 0.45f : 0.25f, major ? 1.5f : 1.0f, a, 0, 0.012f, false);
            }
            g.DecorMode = false;

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base deck and drop-in
                g.Box(team, "wall", -50, -8, -41, 8, -0.6f, H);
                g.Sweep("ramp", "wall", Q(-34.2f, 0), 270, 16, Geo.ProfBank(6.8f, H, 2.2f, 5), 0, true, true, false, 4);
                Spawns8(g, side, -48, -44, 6, H);
                // raised terraces in the corners of the team half, banked toward the middle lanes
                foreach (int k in new[] { 1, -1 })
                {
                    float cz = k * 19;
                    g.Box("floor2", "wall", -30, cz - 5, -18, cz + 5, -0.5f, 1.6f);
                    g.Sweep("ramp", "wall", Q(-14.4f, cz), 270, 10, Geo.ProfBank(3.6f, 1.6f, 1.4f, 4), 0, true, true, false);
                    g.Sweep("ramp", "wall", Q(-24, cz - k * 8.6f), k > 0 ? 0 : 180, 12, Geo.ProfBank(3.6f, 1.6f, 1.4f, 4), 0, true, true, false);
                    g.RailLine(P(-30, 1.64f, cz + k * 5.05f), P(-18, 1.64f, cz + k * 5.05f), "coping", false);
                    g.RailLine(P(-27, 2.1f, cz), P(-20, 2.1f, cz), "rail", true, 1.6f);
                    g.Prop("lamp", P(-29, 1.6f, cz + k * 3.8f), 0);
                }
                // kickers at the lane ends, aimed across the pit
                g.Sweep("ramp", "wall", Q(-21, 4.8f), 112, 4, Geo.ProfKicker(1.3f, 30), 0);
                g.Sweep("ramp", "wall", Q(-21, -4.8f), 68, 4, Geo.ProfKicker(1.3f, 30), 0);
                // long lane rails along the outer quarter-pipes
                g.RailLine(P(-26, 0.55f, 30.5f), P(-6, 0.55f, 30.5f), "rail", true, 0);
                g.RailLine(P(-26, 0.55f, -30.5f), P(-6, 0.55f, -30.5f), "rail", true, 0);
                // boost strips (rows of three) on the base line and the lanes
                for (int i = -1; i <= 1; i++)
                {
                    g.Boost(P(-31.5f, 0.02f, i * 2.2f), 0);
                    g.Boost(P(-10, 0.02f, 28 + i * 2.2f), 0);
                    g.Boost(P(-10, 0.02f, -28 + i * 2.2f), 0);
                }
                // vents as floor art, a panel lane from the base to the pit
                g.DecorMode = true;
                g.Prism("floor2", null, Geo.Rect(-34f, -1.3f, -17.2f, 1.3f), 0, 0.012f, false);
                g.Prism("vent", null, Geo.Circle(Q(-36, 21), 1.8f, 20), 0, 0.012f);
                g.Prism("vent", null, Geo.Circle(Q(-36, -21), 1.8f, 20), 0, 0.012f);
                g.DecorMode = false;
            }
            m.SetCentre(g);
            g.KillOutside(new List<List<V2>> { Geo.RoundRect(-44, -40, 44, 40, 16), Geo.Rect(-50, -8, 50, 8) }, 1.2f, -1.0f, 12f);
            g.KillBox(P(-150, -60, -150), P(150, -6, 150));
        }
    }
}
