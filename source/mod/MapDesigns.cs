// Decksplash Revived - the five extra maps. Pure C# (shared with the preview tool).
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
        /// <summary>Optional Decksplash Revived texture (res/tex_NAME.jpg + _n.png) painted onto a copy of Material.</summary>
        public string Tex;
        public float Metal = 0f, Smooth = 0.25f;
        public SlotDef(string material, float metresPerRepeat) { Material = material; Mpr = metresPerRepeat; }
        public SlotDef(string material, float metresPerRepeat, string tex, float smooth = 0.25f, float metal = 0f)
        { Material = material; Mpr = metresPerRepeat; Tex = tex; Smooth = smooth; Metal = metal; }

        // 1.9
        /// <summary>Colour multiplied over the texture (one grey texture serves many colours).</summary>
        public float[] Tint;
        /// <summary>Casts no shadows (room walls and ceiling, so the floor still gets the sun).</summary>
        public bool NoShadow;
        /// <summary>Plain Standard-shader material instead of a copy of the scene's (sky objects).</summary>
        public bool Plain;
        /// <summary>Plain only: the texture also glows (1 = fully self-lit, like stars; 0.2 = a faint night side).</summary>
        public float Glow;
        public SlotDef Tinted(float r, float g, float b) { Tint = new[] { r, g, b }; return this; }
        public SlotDef Tinted(string hex)
        {
            hex = hex.TrimStart('#');
            return Tinted(Convert.ToInt32(hex.Substring(0, 2), 16) / 255f, Convert.ToInt32(hex.Substring(2, 2), 16) / 255f, Convert.ToInt32(hex.Substring(4, 2), 16) / 255f);
        }
        public SlotDef Unshadowed() { NoShadow = true; return this; }
        /// <summary>1.9.21: see-through glass (Standard shader, transparent mode): Tint is its colour, the value its opacity.</summary>
        public float Glass;
        public static SlotDef GlassOf(string hex, float opacity) { SlotDef s = new SlotDef("glass", 4f).Tinted(hex); s.Glass = opacity; s.NoShadow = true; return s; }

        // ---------------- 1.9.22: materials of our own (Standard shader, PBR texture sets) ----------------
        /// <summary>A texture set in Decksplash_Data/DSR/maps: NAME_a.jpg (albedo), NAME_n.jpg (normal, x in R, y in G),
        /// NAME_m.jpg (R metallic, G ambient occlusion, B smoothness), NAME_e.jpg (glow, optional).</summary>
        public string Set;
        public float Bump = 1f, Occlusion = 1f, GlowStrength;
        public float[] GlowColor;          // multiplies the glow texture (or the albedo when there is no glow texture)
        public bool GlowFromAlbedo;
        /// <summary>A material of the mod's own: the Standard shader with the texture set 'set', 'mpr' metres per repeat.</summary>
        public static SlotDef Pbr(string set, float mpr, float smooth = 1f, float bump = 1f)
        { SlotDef s = new SlotDef("", mpr); s.Set = set; s.Smooth = smooth; s.Bump = bump; return s; }
        public SlotDef Glowing(string hex, float strength, bool fromAlbedo = false)
        {
            hex = hex.TrimStart('#');
            GlowColor = new[] { Convert.ToInt32(hex.Substring(0, 2), 16) / 255f, Convert.ToInt32(hex.Substring(2, 2), 16) / 255f, Convert.ToInt32(hex.Substring(4, 2), 16) / 255f };
            GlowStrength = strength; GlowFromAlbedo = fromAlbedo; return this;
        }
        public SlotDef Sky(float glow) { Plain = true; Glow = glow; return this; }
        /// <summary>1.9.22: floor UVs measured from the map centre instead of the scene origin (a texture drawn around its corner).</summary>
        public bool Centred;
        public SlotDef AtCentre() { Centred = true; return this; }
    }

    public sealed class MapDef
    {
        public string Name, Base, Blurb;
        public float FloorY, OffsetX, OffsetZ;
        public readonly Dictionary<string, SlotDef> Slots = new Dictionary<string, SlotDef>();
        public readonly Dictionary<string, string> Templates = new Dictionary<string, string>();   // prop name -> scene path
        public string[] Hide = new string[0];        // scene paths switched off ("=path" exact, otherwise prefix)
        public string[] Keep = new string[0];        // scene paths never switched off by the clear pass
        public string[] Whole = new string[0];       // containers whose children go as a whole: a tree cut by the clear pass loses its leaves too
        // clear pass (design space, relative to the map centre and floor): scene objects in this volume are switched off
        public float ClearX0 = -60, ClearZ0 = -45, ClearX1 = 60, ClearZ1 = 45, ClearY0 = -3, ClearY1 = 14, ClearRadius = 0;
        public float PlayX0 = -50, PlayZ0 = -35, PlayX1 = 50, PlayZ1 = 35;   // bot target area
        public string RailSlot = "rail", PostSlot = "post";
        public Action<Geo, MapDef> Build;
        // 1.9: lighting overrides (null / negative = keep the base scene's)
        public float[] Ambient;                 // flat ambient colour
        public float[] SunColor;
        public float SunIntensity = -1f;
        public bool NoFog;
        public bool NoSkybox;                   // a sky of our own (the star dome): no scene sky in reflections
        public bool DecorShadows;               // 1.9.21: render-only batches cast shadows too (imported buildings)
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
                    // 1.9.22: textures drawn around their tile corner (dials, sunbursts) are centred on the map centre
                    foreach (KeyValuePair<string, SlotDef> kv in Slots)
                    {
                        if (kv.Value == null || !kv.Value.Centred) continue;
                        foreach (var group in new[] { g.Solid, g.Decor })
                        {
                            Batch b;
                            if (!group.TryGetValue(kv.Key, out b)) continue;
                            for (int i = 0; i < b.UV.Count; i++) b.UV[i] = b.UV[i] - new V2(OffsetX, OffsetZ);
                        }
                    }
                    _geo = g;
                }
                return _geo;
            }
        }

        public void SetHalf(Geo g, int side) { g.X = Xf.Make(side == 0 ? 0 : 180, OffsetX, FloorY, OffsetZ); }
        public void SetCentre(Geo g) { g.X = Xf.Make(0, OffsetX, FloorY, OffsetZ); }
        public string Team(int side) { return side == 0 ? "team1" : "team2"; }
    }

    public static partial class Designs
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
            return new List<MapDef> { Lagoon(), Sandcastle(), Courtyard(), Orrery(), Gearworks(), Bedroom(), Moon(), Strip(), Prism(), Trinity() };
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
            m.Slots["beachsand"] = new SlotDef("island", 4.11f);       // the island's own sand, same tiling
            m.Slots["rail"] = new SlotDef("rail_painted_metal", 2f);
            m.Slots["post"] = new SlotDef("rail_painted_metal", 2f);
            m.Templates["palm"] = "art/dressing platform 0/palm_tree_stubby2";
            m.Templates["palm2"] = "art/palm_tree_stubby2";
            m.Templates["boost"] = "boost/Boost Chevron (2)";
            m.Hide = new[] { "art/arena", "art/dressing platform", "art/rope_rail_long", "art/sand_drifts", "art/Board_Tests", "art/rock_cluster",
                             "art/billboard", "art/Capsule", "art/palm_tree_stubby", "billboards & platforms", "boost", "grind prefabs", "OutOfBounds", "rails" };
            m.Whole = new[] { "art/palm_trees_tall", "art/rocks" };
            m.Keep = new[] { "art/island", "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "DynamicSoundGroupCreator", "Ambient_Sound" };
            m.ClearX0 = -49; m.ClearX1 = 49; m.ClearZ0 = -40; m.ClearZ1 = 40; m.ClearY0 = -0.9f; m.ClearY1 = 18;
            m.PlayX0 = -46; m.PlayX1 = 46; m.PlayZ0 = -36; m.PlayZ1 = 36;
            return m;
        }

        static MapDef Lagoon()
        {
            MapDef m = BeachCommon("Coral Lagoon", "A sunken mosaic bowl ringed by a quarter-pipe boardwalk, with a volcano in the middle");
            m.Build = BuildLagoon;
            // 1.9.22: materials of its own - sea-glass mosaic, bleached teak, reef limestone, seafoam terrazzo
            m.Slots["floor"] = SlotDef.Pbr("lag_mosaic", 7f, 0.9f);
            m.Slots["deck"] = SlotDef.Pbr("lag_teak", 4.5f);
            m.Slots["wall"] = SlotDef.Pbr("lag_reef", 6f, 1f, 1.2f);
            m.Slots["ramp"] = SlotDef.Pbr("lag_terrazzo", 6f);
            m.Slots["green"] = SlotDef.Pbr("lag_ring", 3f);
            m.Slots["purple"] = SlotDef.Pbr("lag_deep", 2.5f);
            m.Slots["dark"] = SlotDef.Pbr("lag_deep", 2.5f);
            m.Slots["team1"] = SlotDef.Pbr("lag_team1", 3.5f);
            m.Slots["team2"] = SlotDef.Pbr("lag_team2", 3.5f);
            m.Slots["planter"] = SlotDef.Pbr("lag_azulejo", 1.4f);
            m.Slots["dirt"] = SlotDef.Pbr("lag_soil", 2f);
            m.Slots["ledge"] = SlotDef.Pbr("lag_ledge", 3f);
            m.Slots["rail"] = SlotDef.Pbr("lag_rail", 2f);
            m.Slots["post"] = SlotDef.Pbr("lag_rail", 2f);
            // set dressing
            m.Slots["coral"] = SlotDef.Pbr("lag_coral", 0.8f);
            m.Slots["coral_p"] = SlotDef.Pbr("lag_coral_purple", 0.8f);
            m.Slots["coral_g"] = SlotDef.Pbr("lag_coral_gold", 0.8f);
            m.Slots["shell"] = SlotDef.Pbr("lag_shell", 0.5f);
            m.Slots["nacre"] = SlotDef.Pbr("lag_rail", 1f, 1.1f).Tinted("f3e6f4");
            m.Slots["pearl"] = SlotDef.Pbr("lag_rail", 1f, 1.3f).Tinted("fffaf2");
            m.Slots["starfish"] = SlotDef.Pbr("lag_starfish", 0.5f);
            m.Slots["buoy"] = SlotDef.Pbr("lag_buoy", 1f);
            m.Slots["canvas"] = SlotDef.Pbr("lag_canvas", 2f);
            m.Slots["canvas2"] = SlotDef.Pbr("lag_canvas2", 2f);
            m.Slots["bamboo"] = SlotDef.Pbr("lag_bamboo", 1f);
            m.Slots["flame"] = SlotDef.Pbr("lag_flame", 0.7f).Glowing("ffffff", 2.4f);
            m.Slots["surf"] = SlotDef.Pbr("lag_surf", 0.56f);
            m.Slots["surf2"] = SlotDef.Pbr("lag_surf2", 0.56f);
            m.Slots["hut"] = SlotDef.Pbr("lag_hut", 2.4f);
            m.DecorShadows = true;
            return m;
        }

        /// <summary>1.9.22: Coral Lagoon's beach club - corals in the planters, a lifeguard tower behind each base,
        /// umbrellas, loungers, surfboards and tiki torches around the boardwalk, bunting across the bases.</summary>
        static void DressLagoon(Geo g, MapDef m, float H)
        {
            Geo stag = Kit.Staghorn("coral", "coral_g", 3, 1.3f), stag2 = Kit.Staghorn("coral_p", "coral", 8, 1.1f);
            Geo brain = Kit.BrainCoral("coral_g", 0.7f, 5), fan = Kit.SeaFan("coral_p", 1.5f, 2), tubes = Kit.TubeSponges("coral", "purple", 4, 1.0f);
            Geo clam = Kit.Clam("shell", "nacre", "pearl", 0.75f), star = Kit.Starfish("starfish", 0.32f);
            Geo umb = Kit.Umbrella("canvas", "rail", 1.6f, 2.5f), umb2 = Kit.Umbrella("canvas2", "rail", 1.6f, 2.5f);
            Geo lounger = Kit.Lounger("rail", "deck", "canvas2"), lounger2 = Kit.Lounger("rail", "deck", "canvas");
            Geo board = Kit.Surfboard("surf"), board2 = Kit.Surfboard("surf2");
            Geo torch = Kit.TikiTorch("bamboo", "bamboo", "flame", 2.1f), buoy = Kit.Lifebuoy("buoy");
            Geo tower = Kit.LifeguardTower("deck", "hut", "canvas", "rail");
            Geo pole = Kit.BambooPole("bamboo", "deck", 4.6f);
            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                // reef gardens in the two planters nearest the middle (the palms stay in the outer pair)
                foreach (float z in new[] { 17f, -17f })
                {
                    float y = 0.8f;
                    g.Append(z > 0 ? stag : stag2, P(-9.4f, y, z + 0.3f), M3.Euler(side * 37 + z), 1f, true);
                    g.Append(brain, P(-8.5f, y, z - 0.6f), M3.Euler(z * 3), 0.85f, true);
                    g.Append(fan, P(-9.9f, y, z - 0.9f), M3.Euler(60 + z * 2), 0.9f, true);
                    g.Append(tubes, P(-8.4f, y, z + 0.9f), M3.Euler(z), 0.8f, true);
                    // a giant clam and starfish on the mosaic beside it (flat: boards roll over them)
                    g.Append(clam, P(-12.2f, 0, z * 1.13f), M3.Euler(90 + z * 2), 1f, true);
                    g.Append(star, P(-5.6f, 0.005f, z * 0.92f), M3.Euler(z * 5), 1f, false);
                }
                // lifeguard tower on the sand behind the base, looking down the arena
                g.Append(tower, P(-53.5f, H - 0.15f, 0), M3.Euler(90), 1f, false);
                g.Append(buoy, P(-51.75f, H + 2.85f, 1.9f), M3.Euler(90, 90), 1f, false);
                // bunting across the base entrance, palm to palm
                Kit.Bunting(g, new[] { "canvas", "buoy", "canvas2", "starfish", "team1", "team2" }, P(-36.8f, H + 4.6f, 12.6f), P(-36.8f, H + 4.6f, -12.6f), 0.9f, 20, 0.32f, "bamboo");
                // 1.9.25: a bamboo pole at each end of it, so it hangs from something (render only, like the torches)
                foreach (float z in new[] { 12.6f, -12.6f }) g.Append(pole, P(-36.8f, H, z), M3.Euler(z * 7), 1f, false);
                // beach club on the sand beyond the long sides
                foreach (float sz in new[] { 1f, -1f })
                {
                    float z = sz * 41.6f;
                    g.Append(side == 0 ? umb : umb2, P(-11, H - 0.1f, z), M3.Euler(sz * 15), 1f, false);
                    g.Append(lounger, P(-12.2f, H - 0.08f, z + sz * 0.3f), M3.Euler(sz > 0 ? 200 : -20), 1f, false);
                    g.Append(lounger2, P(-9.8f, H - 0.08f, z + sz * 0.2f), M3.Euler(sz > 0 ? 165 : 15), 1f, false);
                    g.Append(board, P(-4.2f, H - 0.35f, z + sz * 0.4f), M3.Euler(sz * 10, 0, 8), 1f, false);
                    g.Append(board2, P(-3.4f, H - 0.35f, z + sz * 0.5f), M3.Euler(sz * -8, 0, -6), 1f, false);
                    g.Append(board, P(-2.6f, H - 0.35f, z + sz * 0.3f), M3.Euler(sz * 4, 0, 4), 0.95f, false);
                    g.Append(buoy, P(-6.2f, H + 0.04f, z), M3.Euler(0, 90, 0), 1f, false);
                }
            }
            // tiki torches all around the outside of the boardwalk
            m.SetCentre(g);
            List<V2> rim = Geo.RoundRect(-39.9f, -39.4f, 39.9f, 39.4f, 21.9f, 10);
            float acc = 0, step = 9.5f;
            for (int i = 0; i < rim.Count; i++)
            {
                V2 a = rim[i], b = rim[(i + 1) % rim.Count];
                float len = (b - a).Len;
                while (acc < len)
                {
                    V2 q = a + (b - a) * (acc / len);
                    if (Math.Abs(q.y) > 9.5f || Math.Abs(q.x) < 30) g.Append(torch, new V3(q, H - 0.05f), M3.Identity, 1f, false);
                    acc += step;
                }
                acc -= len;
            }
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
                Planter(g, m, Q(-9, 17), 1.8f, 0.8f, null, 130);      // 1.9.22: a reef garden (DressLagoon)
                Planter(g, m, Q(-9, -17), 1.8f, 0.8f, null, 310);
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
            BeachSandFill(g, m, H);
            BeachKill(g, m, 3.0f);
            DressLagoon(g, m, H);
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
            // 1.9.22: packed and wet sand, moulded sand bricks, a pebble courtyard, driftwood boardwalk, towel bases
            m.Slots["floor"] = SlotDef.Pbr("sc_packed", 8f);
            m.Slots["deck"] = SlotDef.Pbr("sc_drift", 4.5f);
            m.Slots["wall"] = SlotDef.Pbr("sc_brick", 5f, 1f, 1.3f);
            m.Slots["ramp"] = SlotDef.Pbr("sc_wet", 7f);
            m.Slots["sand"] = SlotDef.Pbr("sc_dune", 8f);
            m.Slots["green"] = SlotDef.Pbr("sc_shells", 3f);
            m.Slots["purple"] = SlotDef.Pbr("sc_pebble", 6f);
            m.Slots["dark"] = SlotDef.Pbr("sc_seabed", 4f);
            m.Slots["turret"] = SlotDef.Pbr("sc_brick_dark", 3f, 1f, 1.3f);
            m.Slots["team1"] = SlotDef.Pbr("sc_team1", 8f);
            m.Slots["team2"] = SlotDef.Pbr("sc_team2", 8f);
            m.Slots["planter"] = SlotDef.Pbr("sc_brick", 3f, 1f, 1.3f);
            m.Slots["dirt"] = SlotDef.Pbr("sc_dune", 2f);
            m.Slots["ledge"] = SlotDef.Pbr("sc_brick", 3f);
            m.Slots["rail"] = SlotDef.Pbr("sc_rail", 2f);
            m.Slots["post"] = SlotDef.Pbr("sc_rail", 2f);
            m.Slots["water"] = SlotDef.GlassOf("2a9cc2", 0.6f);
            m.Slots["red"] = SlotDef.Pbr("sc_red", 1f); m.Slots["yellow"] = SlotDef.Pbr("sc_yellow", 1f);
            m.Slots["blue"] = SlotDef.Pbr("sc_blue", 1f); m.Slots["toygreen"] = SlotDef.Pbr("sc_green", 1f);
            m.Slots["ball"] = SlotDef.Pbr("sc_ball", 1f);
            m.Slots["scallop"] = SlotDef.Pbr("sc_scallop", 1f);
            m.Slots["log"] = SlotDef.Pbr("sc_log", 1.5f);
            m.Slots["crab"] = SlotDef.Pbr("sc_crab", 0.5f);
            m.Slots["windbreak"] = SlotDef.Pbr("sc_windbreak", 1.5f);
            m.Slots["flag"] = SlotDef.Pbr("sc_flag", 1f);
            m.DecorShadows = true;
            return m;
        }

        /// <summary>1.9.22: Sandcastle's dressing - corner keeps with drip-sand roofs and flags, a gatehouse behind each base,
        /// moat water, toys, shells, crabs, driftwood and windbreaks on the beach.</summary>
        static void DressSandcastle(Geo g, MapDef m, float H)
        {
            m.SetCentre(g);
            // moat water: a sheet of glass just over the moat floor (between the two moat walls)
            g.DecorMode = true;
            g.RingDeck("water", null, Q(0, 0), 14.2f, 17.4f, 0, 360, 64, -1.72f, -1.72f, false, false, false);
            g.DecorMode = false;
            Geo keep = Kit.CastleTower("wall", "turret", "ramp", "flag", "log", 2.6f, 7f);
            Geo gate = Kit.CastleTower("wall", "turret", "ramp", "flag", "log", 1.7f, 4.2f);
            foreach (V2 c in new[] { Q(36.5f, 36), Q(-36.5f, 36), Q(36.5f, -36), Q(-36.5f, -36) })
                g.Append(keep, new V3(c, H - 0.2f), M3.Euler((float)(Math.Atan2(c.x, c.y) * 180 / Math.PI)), 1f, false);
            Geo bucketR = Kit.Bucket("red"), bucketY = Kit.Bucket("yellow"), bucketB = Kit.Bucket("blue");
            Geo spadeG = Kit.Spade("toygreen", "yellow"), spadeR = Kit.Spade("red", "blue");
            Geo ball = Kit.BeachBall("ball"), scal = Kit.Scallop("scallop"), crab = Kit.Crab("crab"), log = Kit.Driftwood("log", 3.2f, 3);
            Geo wind = Kit.Windbreak("windbreak", "log", 6f);
            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                // gatehouse: two towers and a crenellated wall behind the base (also a backstop)
                g.Append(gate, P(-50.2f, H - 0.2f, 10.2f), M3.Euler(270), 1f, true);
                g.Append(gate, P(-50.2f, H - 0.2f, -10.2f), M3.Euler(270), 1f, true);
                g.Box("turret", "wall", -50.4f, -8.6f, -48.6f, 8.6f, H - 0.5f, H + 1.6f, false);
                for (int k = 0; k < 7; k++)
                {
                    float z = -8.2f + k * 16.4f / 6f;
                    g.Box("turret", "turret", -50.4f, z - 0.55f, -48.6f, z + 0.55f, H + 1.6f, H + 2.3f, false);
                }
                Kit.Bunting(g, new[] { "flag", "yellow", "blue", "toygreen" }, P(-50.2f, H + 6.6f, 10.2f), P(-50.2f, H + 6.6f, -10.2f), 1.4f, 16, 0.4f, "log");
                // toys and shells on the plaza (flat things only: boards roll over them)
                g.Append(scal, P(-21.5f, 0.0f, 13.5f), M3.Euler(40), 1.3f, false);
                g.Append(scal, P(-12, 0.0f, -22.5f), M3.Euler(200), 1.1f, false);
                g.Append(crab, P(-25.5f, 1.12f, 21.3f), M3.Euler(110), 1.2f, false);
                g.Append(spadeG, P(-14.5f, 0.0f, 29.5f), M3.Euler(80), 1f, false);
                // the beach beyond the long sides: buckets, a ball, a windbreak, driftwood
                foreach (float sz in new[] { 1f, -1f })
                {
                    float z = sz * 41.2f;
                    g.Append(wind, P(-16, H - 0.1f, z + sz * 1.2f), M3.Euler(sz > 0 ? 0 : 180), 1f, false);
                    g.Append(bucketR, P(-8.5f, H - 0.05f, z), M3.Identity, 1.6f, false);
                    g.Append(bucketY, P(-7.3f, H - 0.05f, z + sz * 0.6f), M3.Euler(0, 0, 100), 1.6f, false);
                    g.Append(bucketB, P(-6.6f, H - 0.05f, z - sz * 0.5f), M3.Identity, 1.3f, false);
                    g.Append(spadeR, P(-5.2f, H - 0.02f, z), M3.Euler(sz * 70), 1.6f, false);
                    g.Append(ball, P(-2.5f, H - 0.08f, z + sz * 0.4f), M3.Euler(sz * 33, 20, 0), 1.5f, false);
                    g.Append(log, P(-25.5f, H - 0.12f, z + sz * 1.3f), M3.Euler(sz * 12), 1f, false);
                    g.Append(crab, P(-21.5f, H - 0.05f, z), M3.Euler(sz * 160), 1f, false);
                    g.Append(scal, P(-11.5f, H - 0.02f, z - sz * 0.8f), M3.Euler(sz * 50), 1.2f, false);
                }
            }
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
                g.Sweep("ramp", "wall", d * 10.2f, a + 180, 4, Geo.ProfBank(3.0f, 1.6f, 1.2f, 4), 1.4f, true, true, true);   // 1.9.25: closed back (gaps at the round wall)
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
                g.Sweep("ramp", "wall", Q(-6.2f, 0), 90, 3, Geo.ProfBank(3.0f, 1.6f, 1.2f, 4), 3.0f, true, true, true);
                // turrets with coping rings
                foreach (V2 c in new[] { Q(-25, 21), Q(-25, -21) })
                {
                    g.Prism("turret", "wall", Geo.Circle(c, 2.4f, 24), -0.5f, 1.1f);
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
            BeachSandFill(g, m, H);
            BeachKill(g, m, H);
            DressSandcastle(g, m, H);
        }

        // The island has a hole where the game's own arena was. Sand fills the gap between the boardwalk and the
        // island's edge: from just under the deck out to under the island, level with the island's sand.
        // Per yaw (every degree): distance from the centre where the fill ends and its height there (just under the
        // island's surface), baked from the Beach scene's island mesh (tools: rimbake.py).
        const string BeachRimData = "47.00,2.92;46.75,2.89;46.75,2.93;46.55,2.94;46.35,2.94;46.15,2.93;45.45,2.91;44.30,2.92;43.15,2.92;42.30,2.96;41.85,2.95;42.00,2.95;42.15,2.96;42.30,2.96;42.45,2.95;42.65,2.97;42.85,2.98;43.10,2.96;43.30,2.96;43.55,2.98;43.80,2.98;44.10,2.98;44.40,2.98;44.70,2.98;44.80,2.98;45.15,2.98;45.25,2.97;45.60,3.00;45.75,3.00;45.90,2.96;46.05,2.92;46.20,2.93;46.40,2.95;46.65,2.97;46.75,2.99;46.80,2.99;47.10,3.00;47.05,2.95;47.05,2.94;47.20,2.96;47.40,3.01;47.45,3.00;47.45,2.93;47.30,2.92;47.50,3.00;47.40,2.97;47.50,2.99;47.55,3.01;47.45,2.93;47.45,3.01;47.40,3.01;47.35,3.01;47.35,3.02;47.05,2.94;47.10,3.02;46.95,3.00;46.85,3.01;46.65,2.98;46.40,2.92;46.35,2.93;46.25,2.92;46.10,2.91;45.75,2.93;45.60,2.99;45.50,2.99;45.15,2.96;45.05,2.99;44.70,2.96;44.40,2.92;44.35,3.00;44.10,2.99;43.80,3.00;43.85,3.00;44.10,3.01;44.40,2.96;45.15,2.93;47.25,2.98;49.20,2.94;50.30,2.97;51.80,3.01;52.55,2.99;53.45,3.01;54.00,2.97;54.65,3.00;55.00,2.94;55.45,3.00;55.85,3.01;56.05,2.98;56.25,2.98;56.50,2.99;56.50,3.00;56.25,2.96;56.25,3.00;56.05,2.97;55.85,3.00;55.45,2.96;55.25,3.01;54.65,2.94;54.25,2.98;53.65,3.00;52.75,2.95;51.90,3.00;51.10,2.95;49.60,3.00;48.25,3.00;46.10,2.95;44.70,2.96;44.35,3.00;43.85,2.91;43.80,2.99;44.10,2.99;44.35,2.98;44.40,2.91;44.70,2.94;45.05,3.00;45.40,3.02;45.50,3.03;45.60,2.93;46.00,2.93;46.15,2.99;46.35,2.98;46.50,3.00;46.70,3.01;46.65,2.92;46.85,2.98;46.95,2.99;47.10,3.04;47.25,2.95;47.35,2.97;47.35,2.98;47.40,3.00;47.60,3.00;47.50,2.93;47.55,2.94;47.65,3.01;47.75,3.03;47.65,3.01;47.65,3.00;47.50,3.00;47.60,3.00;47.40,2.96;47.35,2.98;47.35,3.01;47.25,2.94;47.10,2.95;47.10,3.00;46.85,2.92;46.95,3.01;46.70,3.01;46.50,3.00;46.35,2.99;46.15,3.00;46.05,3.00;45.90,3.00;45.50,2.99;45.40,3.00;45.05,2.98;44.70,2.94;44.70,3.00;44.35,3.00;44.10,3.00;43.80,3.00;43.55,2.97;43.35,3.00;43.10,2.99;42.90,2.97;42.70,2.94;42.55,2.94;42.40,2.93;42.50,2.99;42.50,2.93;43.25,2.96;44.40,3.00;45.05,2.90;46.20,2.90;46.60,2.92;46.60,2.89;46.80,2.91;47.00,2.93;47.00,2.89;47.25,2.95;47.00,2.90;47.00,2.95;46.55,2.93;46.10,2.95;45.40,2.92;45.20,3.04;44.80,2.96;44.15,2.99;42.50,2.95;42.35,2.98;42.25,2.95;42.40,2.95;42.55,2.97;42.70,2.96;42.90,2.97;43.10,2.99;43.35,2.99;43.55,2.97;43.80,2.99;44.10,3.01;44.35,2.98;44.70,2.98;45.00,2.99;45.05,2.97;45.40,3.02;45.50,2.94;45.90,3.02;46.05,2.99;46.15,2.99;46.35,2.98;46.50,3.01;46.50,2.93;46.65,2.91;46.85,2.97;47.10,2.97;47.10,2.99;47.25,3.00;47.35,2.97;47.35,2.97;47.40,2.97;47.45,2.93;47.50,2.97;47.55,2.93;47.50,2.94;47.40,2.93;47.50,2.92;47.55,2.96;47.50,2.98;47.45,2.93;47.40,2.97;47.35,2.95;47.35,2.98;47.25,2.97;47.10,3.01;46.95,2.97;46.85,2.99;46.65,2.97;46.50,2.95;46.20,2.91;46.25,2.94;46.10,2.94;45.75,2.97;45.60,2.98;45.50,2.98;45.15,2.98;44.80,2.91;44.70,2.97;44.40,2.97;44.10,2.95;43.85,2.92;43.80,2.97;43.85,2.97;44.10,2.93;44.70,2.93;46.10,3.00;48.25,2.99;49.60,2.95;51.10,2.96;51.80,2.91;52.55,2.92;53.45,2.92;54.25,2.97;54.65,2.95;55.00,2.91;55.45,2.97;55.85,2.97;56.05,3.00;56.25,3.01;56.25,2.95;56.25,2.97;56.25,2.98;56.00,2.93;55.80,2.94;55.60,2.95;55.25,2.92;55.00,2.96;54.35,2.93;54.00,2.95;53.35,2.91;52.55,2.97;51.65,2.93;50.30,2.92;49.20,2.94;47.25,2.97;45.15,3.00;44.25,2.93;43.85,2.93;43.60,2.95;43.75,2.94;43.80,3.00;44.10,3.02;44.40,3.02;44.70,3.05;44.80,2.94;45.15,3.04;45.25,2.94;45.60,3.03;45.75,3.02;45.90,3.01;46.05,2.96;46.20,2.98;46.40,3.03;46.65,3.05;46.75,2.92;46.80,2.94;47.10,3.08;47.05,3.01;47.05,2.98;47.20,3.01;47.05,2.91;47.20,2.95;47.15,2.93;47.20,2.91;47.30,3.00;47.40,3.01;47.50,3.01;47.30,2.95;47.45,3.00;47.20,2.93;47.05,2.91;47.20,2.99;47.05,3.01;47.05,3.01;46.75,2.92;46.80,2.98;46.75,2.97;46.65,3.02;46.40,3.00;46.20,3.00;46.05,2.94;45.90,2.93;45.75,2.98;45.60,3.02;45.25,2.99;45.15,3.03;44.80,3.00;44.45,2.94;44.40,3.02;44.10,3.01;43.80,2.99;43.55,2.99;43.30,3.01;43.10,2.94;42.85,2.96;42.65,2.96;42.45,2.99;42.30,2.95;42.15,2.94;42.00,2.98;41.85,2.97;42.30,2.98;43.90,2.98;44.55,2.91;45.20,2.90;45.90,2.92;46.35,2.92;46.55,2.90;47.00,2.95;47.00,2.93";
        static float[] _rimR, _rimH;

        static void RimAt(float yaw, out float r, out float h)
        {
            if (_rimR == null)
            {
                string[] parts = BeachRimData.Split(';');
                _rimR = new float[parts.Length]; _rimH = new float[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    string[] rh = parts[i].Split(',');
                    _rimR[i] = float.Parse(rh[0], System.Globalization.CultureInfo.InvariantCulture);
                    _rimH[i] = float.Parse(rh[1], System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            int n = _rimR.Length;
            float a = ((yaw % 360f) + 360f) % 360f;
            int i0 = (int)Math.Floor(a) % n, i1 = (i0 + 1) % n;
            float t = a - (float)Math.Floor(a);
            r = _rimR[i0] + (_rimR[i1] - _rimR[i0]) * t;
            h = _rimH[i0] + (_rimH[i1] - _rimH[i0]) * t;
        }

        static void BeachSandFill(Geo g, MapDef m, float deckH)
        {
            m.SetCentre(g);
            List<V2> deck = Geo.RoundRect(-39, -38.5f, 39, 38.5f, 21, 12), bases = Geo.Rect(-48, -8, 48, 8);
            // every degree, plus the corners of the footprint so the fill follows them exactly
            List<float> yaws = new List<float>();
            for (int i = 0; i < 360; i++) yaws.Add(i);
            foreach (V2 c in new[] { Q(48, 8), Q(48, -8), Q(-48, 8), Q(-48, -8), Q(39, 8), Q(39, -8), Q(-39, 8), Q(-39, -8) })
            {
                float y = (float)(Math.Atan2(c.x, c.y) * 180 / Math.PI);
                yaws.Add((y + 360f) % 360f);
            }
            yaws.Sort();
            yaws.Add(yaws[0] + 360f);
            float[] ts = { -1f, 0f, 0.15f, 0.35f, 0.6f, 0.85f, 1f };   // -1: a ring tucked under the deck
            int nu = yaws.Count, nv = ts.Length;
            V3[,] pos = new V3[nu, nv]; V3[,] nrm = new V3[nu, nv]; V2[,] uv = new V2[nu, nv];
            for (int i = 0; i < nu; i++)
            {
                V2 d = V2.Dir(yaws[i]);
                float rIn = Math.Max(RayHit(deck, d).Len, RayHit(bases, d).Len);
                float rEnd, hEnd;
                RimAt(yaws[i], out rEnd, out hEnd);
                if (rEnd < rIn + 0.5f) rEnd = rIn + 0.5f;
                float yIn = deckH - 0.03f;
                for (int j = 0; j < nv; j++)
                {
                    float t = ts[j];
                    float r = t < 0 ? rIn - 0.8f : rIn + (rEnd - rIn) * t;
                    float s = t <= 0 ? 0 : t * t * (3 - 2 * t);
                    float y = yIn + (hEnd - yIn) * s;
                    V2 q = d * r;
                    pos[i, j] = new V3(q, y);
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
            // 1.9.22: a Mediterranean villa pool - travertine, terracotta, white stucco, polished plaster, aqua pool mosaic
            m.Slots["floor"] = SlotDef.Pbr("pc_travertine", 6f);
            m.Slots["deck"] = SlotDef.Pbr("pc_terracotta", 3f);
            m.Slots["wall"] = SlotDef.Pbr("pc_stucco", 5f);
            m.Slots["ramp"] = SlotDef.Pbr("pc_plaster", 6f);
            m.Slots["poolwall"] = SlotDef.Pbr("pc_pooltile", 3f);
            m.Slots["pool"] = SlotDef.Pbr("pc_poolfloor", 6f);
            m.Slots["green"] = SlotDef.Pbr("pc_zellige", 2.5f);
            m.Slots["team1"] = SlotDef.Pbr("pc_team1", 1.8f);
            m.Slots["team2"] = SlotDef.Pbr("pc_team2", 1.8f);
            m.Slots["planter"] = SlotDef.Pbr("pc_ochre", 3f);
            m.Slots["dirt"] = SlotDef.Pbr("pc_gravel", 2f);
            m.Slots["ledge"] = SlotDef.Pbr("pc_marble", 3f);
            m.Slots["rail"] = SlotDef.Pbr("pc_steel", 2f);
            m.Slots["post"] = SlotDef.Pbr("pc_steel", 2f);
            m.Slots["pot"] = SlotDef.Pbr("pc_pot", 1f);
            m.Slots["agave"] = SlotDef.Pbr("pc_agave", 1f);
            m.Slots["cypress"] = SlotDef.Pbr("pc_cypress", 2f);
            m.Slots["bougain"] = SlotDef.Pbr("pc_bougain", 1.5f);
            m.Slots["roof"] = SlotDef.Pbr("pc_rooftile", 1.5f);
            m.Slots["cushion"] = SlotDef.Pbr("pc_cushion", 1f);
            m.Slots["canvas"] = SlotDef.Pbr("pc_canvas", 1f);
            m.Slots["beam"] = SlotDef.Pbr("pc_beam", 2f);
            m.DecorShadows = true;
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
            g.Sweep("poolwall", "wall", Q(-pb, 0), 270, 2 * PL, qp, -PD, true, false, false, 8);
            g.Sweep("poolwall", "wall", Q(pb, 0), 90, 2 * PL, qp, -PD, true, false, false, 8);
            List<V2> endProf = new List<V2>();
            foreach (V2 q in qp) endProf.Add(Q(pb + q.x, -PD + q.y));
            g.Revolve("poolwall", Q(0, PL), endProf, -90, 90, 20, true, true);
            g.Revolve("poolwall", Q(0, -PL), endProf, 90, 270, 20, true, true);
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
                Planter(g, m, Q(-37, 8.5f), 1.4f, 0.9f, null, 0, true);      // 1.9.22: agaves (DressCourtyard)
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
            DressCourtyard(g, m, H);
        }

        /// <summary>1.9.22: Pool Courtyard's villa - an arcaded loggia and a bougainvillea pergola at each base, cypress rows
        /// beyond the long sides, pool ladders, potted agaves, parasols and loungers.</summary>
        static void DressCourtyard(Geo g, MapDef m, float H)
        {
            Geo loggia = Kit.Loggia("wall", "roof", "deck", 8, 3.3f, 0.55f, 2.6f, 2.8f);
            Geo ladder = Kit.PoolLadder("rail");
            Geo agave = Kit.PottedAgave("pot", "agave", "dirt", 1.2f, 3), agaveS = Kit.PottedAgave("pot", "agave", "dirt", 0.9f, 7);
            Geo cyp = Kit.Cypress("cypress", "beam", 9.5f), cypS = Kit.Cypress("cypress", "beam", 7.5f, 2);
            Geo parasol = Kit.MarketParasol("canvas", "beam"), lounger = Kit.Lounger("rail", "beam", "cushion");
            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                // the loggia behind the base, facing the arena
                g.Append(loggia, P(-54.2f, H - 0.02f, 13.4f), M3.Euler(90), 1f, true);
                // pergola over the spawn deck (overhead: render only)
                g.Append(Kit.Pergola("wall", "beam", "bougain", -51.4f, -11.4f, -43.4f, 11.4f, 3.6f, side), P(0, H, 0), M3.Identity, 1f, false);
                // agaves in the square planters by the base, a big pot either side of the drop-in
                g.Append(agave, P(-37, 0.9f - 0.62f * 1.2f + 0.02f, 8.5f), M3.Euler(20), 1f, true);
                g.Append(agave, P(-37, 0.9f - 0.62f * 1.2f + 0.02f, -8.5f), M3.Euler(200), 1f, true);
                g.Append(agaveS, P(-51.2f, H, 12.9f), M3.Euler(50), 1f, true);
                g.Append(agaveS, P(-51.2f, H, -12.9f), M3.Euler(150), 1f, true);
                // pool ladders (render only: they hang over the pool walls)
                g.Append(ladder, P(-8.05f, 0.02f, 13), M3.Euler(90), 1f, false);
                g.Append(ladder, P(-8.05f, 0.02f, -13), M3.Euler(90), 1f, false);
                // cypress rows and sun terraces beyond the long sides
                foreach (float sz in new[] { 1f, -1f })
                {
                    for (int k = 0; k < 5; k++)
                    {
                        float x = -46 + k * 9f;
                        g.Append(k % 2 == 0 ? cyp : cypS, P(x, H - 0.2f, sz * 41.5f), M3.Euler(k * 37), 1f, false);
                    }
                    g.Append(parasol, P(-12.5f, H - 0.05f, sz * 40.6f), M3.Euler(10), 1f, false);
                    g.Append(lounger, P(-13.8f, H - 0.05f, sz * 40.4f), M3.Euler(sz > 0 ? 180 : 0), 1f, false);
                    g.Append(lounger, P(-11.2f, H - 0.05f, sz * 40.4f), M3.Euler(sz > 0 ? 180 : 0), 1f, false);
                    g.Append(agave, P(-7.5f, H - 0.05f, sz * 40.2f), M3.Euler(sz * 30), 1f, false);
                }
            }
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
            // 1.9.22: an antique brass orrery - star-chart enamel, walnut parquet, brass, a hammered-gold sun bowl
            m.Slots["floor"] = SlotDef.Pbr("or_starmap", 14f, 0.7f).Glowing("ffffff", 0.9f);
            m.Slots["ramp"] = SlotDef.Pbr("or_walnut", 5f);
            m.Slots["deck"] = SlotDef.Pbr("or_guilloche", 2f);
            m.Slots["wall"] = SlotDef.Pbr("or_brass", 3f);
            m.Slots["bowl"] = SlotDef.Pbr("or_sunburst", 17.6f).Glowing("ffffff", 0.9f).AtCentre();
            m.Slots["sun"] = SlotDef.Pbr("or_sun", 4f).Glowing("ffffff", 0.7f);
            m.Slots["trim"] = SlotDef.Pbr("or_velvet", 3f);
            m.Slots["team1"] = SlotDef.Pbr("or_team1", 5f);
            m.Slots["team2"] = SlotDef.Pbr("or_team2", 5f);
            m.Slots["vent"] = SlotDef.Pbr("or_guilloche", 1.5f);
            m.Slots["rail"] = SlotDef.Pbr("or_brass", 2.5f);
            m.Slots["post"] = SlotDef.Pbr("or_bronze", 2f);
            m.Slots["bronze"] = SlotDef.Pbr("or_bronze", 2f);
            m.Slots["globe"] = SlotDef.Pbr("or_globe", 1f);
            m.Slots["lamp"] = SlotDef.Pbr("or_glow", 1f).Glowing("ffd9a0", 3f, true);
            m.Slots["sunball"] = SlotDef.Pbr("or_sun", 3f).Glowing("ffb04a", 2.6f, true);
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
            DressOrrery(g, m, H);
        }

        /// <summary>1.9.22: the orrery's sun hangs over the bowl inside an armillary cage; armillary spheres, telescopes and
        /// globes on the balconies; brass lamps around the rim.</summary>
        static void DressOrrery(Geo g, MapDef m, float H)
        {
            m.SetCentre(g);
            g.DecorMode = true;
            g.Sphere("sunball", P(0, 9.5f, 0), 1.8f, 32, 20, false, false, 1f);
            Geo cage = new Geo(); cage.Torus("rail", P(0, 0, 0), 3.6f, 0.07f, 64, 8);
            g.Append(cage, P(0, 9.5f, 0), M3.Identity, 0.85f, false);
            g.Append(cage, P(0, 9.5f, 0), M3.Euler(0, 90, 0), 0.82f, false);
            g.Append(cage, P(0, 9.5f, 0), M3.Euler(90, 90, 0), 0.79f, false);
            g.Append(cage, P(0, 9.5f, 0), M3.Euler(0, 0, 23.4f), 0.92f, false);
            g.Cylinder("rail", "rail", P(0, 9.5f + 3.4f, 0), P(0, 40, 0), 0.09f, 0.09f, 8);
            g.DecorMode = false;
            Geo arm = Kit.Armillary("rail", "globe", "bronze", 0.55f), scope = Kit.Telescope("rail", "ramp"), globe = Kit.GlobeStand("globe", "rail", "ramp", 0.4f);
            Geo lamp = Kit.LampPost("rail", "lamp", 2.6f);
            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                g.Append(scope, P(-31.0f, H, 5.3f), M3.Euler(135), 1f, true);
                g.Append(arm, P(-31.0f, H, -5.3f), M3.Euler(20), 1f, true);
                g.Append(globe, P(-22.6f, H, 5.5f), M3.Euler(70), 1f, true);
                g.Append(globe, P(-22.6f, H, -5.5f), M3.Euler(250), 1f, true);
            }
            m.SetCentre(g);
            for (int k = 0; k < 16; k++)
            {
                float a = 360f * k / 16 + 11.25f;
                if (Math.Abs(Math.Sin(a * Math.PI / 180)) > 0.97) continue;   // keep the balconies' fronts open
                g.Append(lamp, new V3(V2.Dir(a) * 30.75f, H), M3.Identity, 1f, false);
            }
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
            // 1.9.22: clockwork - riveted tread plate, heat-blued steel transitions, riveted brass, a white enamel dial pit
            m.Slots["floor"] = SlotDef.Pbr("gw_tread", 5f);
            m.Slots["floor2"] = SlotDef.Pbr("gw_fret", 4f).Glowing("ffffff", 1f);
            m.Slots["ramp"] = SlotDef.Pbr("gw_blued", 7f);
            m.Slots["deck"] = SlotDef.Pbr("gw_brass", 4f);
            m.Slots["wall"] = SlotDef.Pbr("gw_brass", 4f);
            m.Slots["pit"] = SlotDef.Pbr("gw_dial", 20.4f).AtCentre();
            m.Slots["vent"] = SlotDef.Pbr("gw_gear", 2f);
            m.Slots["team1"] = SlotDef.Pbr("gw_copper", 4f);
            m.Slots["team2"] = SlotDef.Pbr("gw_cobalt", 4f);
            m.Slots["rail"] = SlotDef.Pbr("gw_steel", 1.6f);
            m.Slots["post"] = SlotDef.Pbr("gw_iron", 2f);
            m.Slots["gear"] = SlotDef.Pbr("gw_gear", 2f);
            m.Slots["iron"] = SlotDef.Pbr("gw_iron", 2f);
            m.Slots["pipe"] = SlotDef.Pbr("gw_pipe", 1.5f);
            m.DecorShadows = true;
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
            DressGearworks(g, m, H);
        }

        /// <summary>1.9.22: the clock's works - meshing gear trains behind the bases and under the corners, a pendulum
        /// swinging over the dial, copper steam pipes and hoist chains.</summary>
        static void DressGearworks(Geo g, MapDef m, float H)
        {
            Geo big = Kit.GearWheel("gear", "iron", 6.5f, 48, 0.6f, 6), mid = Kit.GearWheel("gear", "iron", 3.6f, 26, 0.5f, 5);
            Geo small = Kit.GearWheel("iron", "gear", 2.2f, 16, 0.4f, 4), under = Kit.GearWheel("gear", "iron", 9f, 64, 0.8f, 8);
            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                // a standing gear train behind the base (axes along x)
                g.Append(big, P(-53.2f, H - 1.2f, 0), M3.Euler(90, 90), 1f, true);
                g.Append(mid, P(-52.6f, H + 1.4f, 9.4f), M3.Euler(90, 90, 4), 1f, true);
                g.Append(small, P(-52.0f, H + 5.6f, -7.6f), M3.Euler(90, 90, 9), 1f, true);
                // copper pipe arch behind the spawn
                Kit.PipeRun(g, "pipe", "iron", new List<V3> { P(-50.9f, -4, -8.4f), P(-50.9f, H + 7.6f, -8.4f), P(-50.9f, H + 7.6f, 8.4f), P(-50.9f, -4, 8.4f) }, 0.26f, true);
                // gear trains turning under the corner gaps
                foreach (float sz in new[] { 1f, -1f })
                {
                    g.Append(under, P(-41, -7.5f, sz * 37), M3.Euler(sz * 7), 1f, false);
                    g.Append(mid, P(-27.5f, -4.2f, sz * 45.5f), M3.Euler(0, 0, 0), 1.6f, false);
                }
            }
            m.SetCentre(g);
            g.DecorMode = true;
            g.Append(Kit.Pendulum("iron", "gear", 22f, 1.6f), P(0, 34, 0), M3.Euler(90, 0, 9), 1f, false);
            for (int k = 0; k < 4; k++)
            {
                V2 c = V2.Dir(45 + 90 * k) * 15.5f;
                Kit.Chain(g, "iron", new V3(c, 26f), new V3(c, 9f), 0f, 0.32f);
                g.Torus("gear", new V3(c, 8.75f), 0.3f, 0.07f, 14, 5);
            }
            g.DecorMode = false;
        }
    
        // ===================================================================================
        // 6. PAINTER'S BEDROOM (Plaza): a skatepark on a paint-spattered drop cloth in the middle of an artist's
        //    bedroom, at 1:20 scale - the bed, the desk and the easel tower over the skaters. Art-book bases,
        //    a palette with paint-blob bumps in the middle, book manual pads, paintbrush rails and a tipped paint tin.
        // ===================================================================================
        const float RoomX = 104, RoomZ = 92, Ceil = 54;

        static MapDef Bedroom()
        {
            MapDef m = new MapDef { Name = "Painter's Bedroom", Base = "Plaza", FloorY = 0f,
                                    Blurb = "Skate a drop cloth on an artist's bedroom floor - the bed, the desk and the easel tower over you" };
            const string BS = "concrete";             // painterly brush-stroke shader for fabric, wood and paper
            const string ST = "round_platform_blocks"; // Standard shader for glossy paint and metal
            m.Slots["cloth"] = new SlotDef(BS, 18f, "dropcloth", 0.1f);
            m.Slots["clothramp"] = new SlotDef(BS, 18f, "dropcloth", 0.1f);
            m.Slots["roll"] = new SlotDef(BS, 10f, "dropcloth", 0.1f).Tinted(0.9f, 0.88f, 0.84f);
            m.Slots["rollside"] = new SlotDef(BS, 10f, "dropcloth", 0.1f).Tinted(0.82f, 0.8f, 0.76f);
            m.Slots["boards"] = new SlotDef(BS, 12f, "floorboards", 0.3f);
            m.Slots["wallpaper"] = new SlotDef(BS, 16f, "wallpaper", 0.15f).Unshadowed();
            m.Slots["ceiling"] = new SlotDef(BS, 12f, "plaster", 0.1f).Unshadowed();
            m.Slots["trim"] = new SlotDef(ST, 4f, "paint", 0.55f).Tinted("#f4f1ea");
            m.Slots["quilt"] = new SlotDef(BS, 11f, "quilt", 0.1f);
            m.Slots["linen"] = new SlotDef(BS, 5f, "linen", 0.1f);
            m.Slots["darkwood"] = new SlotDef(BS, 6f, "darkwood", 0.35f);
            m.Slots["pages"] = new SlotDef(BS, 2.5f, "pages", 0.1f);
            m.Slots["team1"] = new SlotDef(ST, 7f, "bookcloth", 0.2f).Tinted("#ff8a1f");
            m.Slots["team2"] = new SlotDef(ST, 7f, "bookcloth", 0.2f).Tinted("#2f8cff");
            m.Slots["bookred"] = new SlotDef(ST, 4f, "bookcloth", 0.2f).Tinted("#d63a5a");
            m.Slots["bookgreen"] = new SlotDef(ST, 4f, "bookcloth", 0.2f).Tinted("#3fae5a");
            m.Slots["bookpurple"] = new SlotDef(ST, 4f, "bookcloth", 0.2f).Tinted("#8a4fd8");
            m.Slots["bookyellow"] = new SlotDef(ST, 4f, "bookcloth", 0.2f).Tinted("#f2c230");
            m.Slots["bookteal"] = new SlotDef(ST, 4f, "bookcloth", 0.2f).Tinted("#1fa7a0");
            m.Slots["paper"] = new SlotDef(BS, 7f, "paper", 0.1f);
            m.Slots["darkcover"] = new SlotDef(ST, 5f, "bookcloth", 0.2f).Tinted(0.18f, 0.18f, 0.2f);
            m.Slots["palette"] = new SlotDef(BS, 12f, "palette", 0.3f);
            m.Slots["metal"] = new SlotDef(ST, 3f, "metal", 0.7f, 0.8f);
            m.Slots["eraser"] = new SlotDef(ST, 3f, "paint", 0.15f).Tinted("#ff9fb2");
            m.Slots["curtain"] = new SlotDef(ST, 9f, "curtain", 0.1f).Tinted("#ff5d8f");
            m.Slots["shade"] = new SlotDef(ST, 6f, "linen", 0.1f).Tinted("#ffd36b");
            m.Slots["glow"] = new SlotDef("concrete", 1f, "plaster").Tinted("#fff4c8").Sky(1f);
            m.Slots["terracotta"] = new SlotDef(ST, 4f, "plaster", 0.1f).Tinted("#d9774b");
            m.Slots["leaf"] = new SlotDef(ST, 4f, "paint", 0.2f).Tinted("#3f9b4f");
            m.Slots["painting1"] = new SlotDef(BS, 1f, "painting1", 0.25f);
            m.Slots["painting2"] = new SlotDef(BS, 1f, "painting2", 0.25f);
            m.Slots["painting3"] = new SlotDef(BS, 1f, "painting3", 0.25f);
            m.Slots["frame"] = new SlotDef(ST, 3f, "paint", 0.6f, 0.2f).Tinted("#d4a537");
            string[] paints = { "#e8336e", "#f5c518", "#2fb344", "#f4f1ea", "#7b3fe4", "#12b5b0", "#e03131", "#ff7a1a", "#2f6fff" };
            for (int i = 0; i < paints.Length; i++) m.Slots["paint" + i] = new SlotDef(ST, 4f, "paint", 0.75f).Tinted(paints[i]);
            m.Slots["rail"] = new SlotDef("rail_AT", 2.4f, "metal", 0.7f, 0.8f);
            m.Slots["post"] = new SlotDef("rail_AT", 2.4f, "metal", 0.7f, 0.8f);
            // 1.9.22: materials of its own (PBR texture sets) - cotton-duck drop cloth with real splatter, honey oak boards,
            // botanical damask wallpaper, patchwork quilt, mahogany, cloth-bound books, glossy wet paint, gilt frames
            m.Slots["cloth"] = SlotDef.Pbr("bd_dropcloth", 18f);
            m.Slots["clothramp"] = SlotDef.Pbr("bd_dropcloth", 18f);
            m.Slots["roll"] = SlotDef.Pbr("bd_dropcloth", 10f).Tinted(0.93f, 0.91f, 0.87f);
            m.Slots["rollside"] = SlotDef.Pbr("bd_dropcloth", 10f).Tinted(0.85f, 0.83f, 0.79f);
            m.Slots["boards"] = SlotDef.Pbr("bd_oak", 14f);
            m.Slots["wallpaper"] = SlotDef.Pbr("bd_wallpaper", 16f).Unshadowed();
            m.Slots["ceiling"] = SlotDef.Pbr("bd_plaster", 12f).Unshadowed();
            m.Slots["trim"] = SlotDef.Pbr("bd_wetpaint", 4f, 0.8f).Tinted("#f4f1ea");
            m.Slots["quilt"] = SlotDef.Pbr("bd_quilt", 11f);
            m.Slots["linen"] = SlotDef.Pbr("bd_linen", 5f);
            m.Slots["darkwood"] = SlotDef.Pbr("bd_mahogany", 6f);
            m.Slots["team1"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#ff8a1f");
            m.Slots["team2"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#2f8cff");
            m.Slots["bookred"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#c8324f");
            m.Slots["bookgreen"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#2f8f4a");
            m.Slots["bookpurple"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#7444c2");
            m.Slots["bookyellow"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#e9b829");
            m.Slots["bookteal"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted("#1a958f");
            m.Slots["darkcover"] = SlotDef.Pbr("bd_bookcloth", 3f).Tinted(0.2f, 0.2f, 0.23f);
            m.Slots["paper"] = SlotDef.Pbr("bd_paper", 7f);
            m.Slots["palette"] = SlotDef.Pbr("bd_palette", 12f);
            m.Slots["metal"] = SlotDef.Pbr("bd_metal", 3f);
            m.Slots["eraser"] = SlotDef.Pbr("bd_paper", 3f).Tinted("#ff9fb2");
            m.Slots["curtain"] = SlotDef.Pbr("bd_curtain", 9f);
            m.Slots["shade"] = SlotDef.Pbr("bd_shade", 6f);
            m.Slots["terracotta"] = SlotDef.Pbr("bd_terracotta", 4f);
            m.Slots["leaf"] = SlotDef.Pbr("bd_leaf", 4f);
            m.Slots["frame"] = SlotDef.Pbr("bd_gilt", 3f);
            for (int i = 0; i < paints.Length; i++) m.Slots["paint" + i] = SlotDef.Pbr("bd_wetpaint", 4f).Tinted(paints[i]);
            m.Slots["rail"] = SlotDef.Pbr("bd_metal", 2.4f);
            m.Slots["post"] = SlotDef.Pbr("bd_metal", 2.4f);
            m.Slots["rug"] = SlotDef.Pbr("bd_kilim", 14f);
            m.Templates["boost"] = "Boosts/Square Boost";
            m.Hide = new[] { "Arena_Art", "Curbs", "Boosts", "quarterpipe", "OutOfBounds" };
            m.Keep = new[] { "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn" };
            m.ClearX0 = -112; m.ClearX1 = 112; m.ClearZ0 = -100; m.ClearZ1 = 100; m.ClearY0 = -4; m.ClearY1 = 70;
            m.PlayX0 = -48; m.PlayX1 = 48; m.PlayZ0 = -36; m.PlayZ1 = 36;
            m.Build = BuildBedroom;
            return m;
        }

        static void BuildBedroom(Geo g, MapDef m)
        {
            const float H = 2.6f;
            float fx, fz, frad;
            // the drop cloth: its rolled-up edges make the quarter-pipe and the deck all round
            Perimeter(g, m, 56, 44, 12, 3.5f, Geo.ProfQP(H, 3.0f, 12), 9, -0.6f, "cloth", "clothramp", "roll", "rollside", "coping", out fx, out fz, out frad);
            m.SetCentre(g);
            Room(g);
            Bed(g);
            Desk(g);
            Easel(g);
            Shelves(g);
            Dresser(g);
            BrushBucket(g, Q(-63, 53));
            BookTower(g, Q(64, 52));

            // centre: a round palette with paint-blob bumps and a thumb hole
            m.SetCentre(g);
            const float PR = 8.5f, PH = 0.55f;
            g.Prism("palette", "palette", Geo.Circle(Q(0, 0), PR + 0.02f, 56), -0.2f, PH);
            List<V2> bank = Geo.ProfBank(2.6f, PH, 1.2f, 4);
            List<V2> rim = new List<V2>();
            foreach (V2 q in bank) rim.Add(Q(PR + 2.6f - q.x, q.y));
            g.Revolve("palette", Q(0, 0), rim, 0, 360, 56, true, false);
            g.LandingZone(P(0, PH, 0));
            int[] blobCols = { 0, 1, 2, 3, 4, 5 };
            for (int i = 0; i < 6; i++)
            {
                V2 c = V2.Dir(30 + i * 60) * 5.6f;
                if (i == 2 || i == 5) c = V2.Dir(30 + i * 60) * 5.0f;
                Blob(g, "paint" + blobCols[i], c, PH, 1.25f + (i % 2) * 0.2f, 0.32f);
            }
            g.DecorMode = true;
            g.Prism("cloth", null, Geo.Circle(Q(0, 6.4f), 0.95f, 24), PH, PH + 0.012f, false);           // thumb hole: the cloth shows through
            g.RingDeck("darkwood", null, Q(0, 6.4f), 0.95f, 1.15f, 0, 360, 24, PH, PH + 0.014f, false, false, false);
            g.DecorMode = false;

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base: two stacked art portfolios in the team colour, a leaning sketchbook to drop in
                g.Box(team, "pages", -56, -9, -44, 9, -0.6f, H - 1.2f);
                g.Box(team, "pages", -55.6f, -8.6f, -44.2f, 8.8f, H - 1.2f, H);
                g.Sweep(team, "pages", Q(-37, 0), 270, 17.6f, Geo.ProfBank(7, H, 2.4f, 6), 0, true, true, false, 4);
                Spawns8(g, side, -54, -50, 6.8f, H);
                g.Boost(P(-35.4f, 0.02f, 0), 90);

                // book manual pads with grind edges
                BookPad(g, "bookred", Q(-25, 12.5f), 18, 2.4f, 1.7f, 0.6f);
                BookPad(g, "bookgreen", Q(-25, -12.5f), -18, 2.4f, 1.7f, 0.6f);
                // a two-book stack with a sketchbook leaning on it (bank up, manual across, drop off)
                foreach (float sz in new[] { 1f, -1f })
                {
                    float cz = sz * 27f;
                    g.Box(sz > 0 ? "bookpurple" : "bookyellow", "pages", -20.4f, cz - 2.6f, -13.6f, cz + 2.6f, -0.5f, 0.6f);
                    g.Box(sz > 0 ? "bookteal" : "bookred", "pages", -20.0f, cz - 2.4f, -13.9f, cz + 2.4f, 0.6f, 1.2f);
                    g.RailLine(P(-19.9f, 1.23f, cz + sz * 2.4f), P(-14.0f, 1.23f, cz + sz * 2.4f), "ledge", false);
                    g.Sweep("paper", "darkcover", Q(-25.0f, cz), 90, 4.4f, Geo.ProfBank(5.0f, 1.2f, 1.5f, 4), 0, true, true, false);
                    g.Sweep("paper", "darkcover", Q(-8.9f, cz), 270, 4.4f, Geo.ProfBank(5.0f, 1.2f, 1.5f, 4), 0, true, true, false);
                }
                // paintbrush rails resting on erasers, along the long walls
                Brush(g, P(-31, 0, 33.2f), P(-14, 0, 33.2f), "paint6", "paint1");
                Brush(g, P(-14, 0, -33.2f), P(-31, 0, -33.2f), "paint4", "paint2");
                // paint-tube rollers
                TubeBump(g, Q(-8.5f, 19.5f), "paint8");
                TubeBump(g, Q(-8.5f, -19.5f), "paint0");
                // a tipped-over paint tin in the corner pocket, paint spilling toward the middle
                PaintTin(g, P(-39.5f, 0, 28.5f), 125, "paint7");
                // boosts down the lanes
                g.Boost(P(-4, 0.02f, 30.5f), 90);
                g.Boost(P(-4, 0.02f, -30.5f), 90);
            }
            m.SetCentre(g);
            g.KillOutside(new List<List<V2>> { Geo.RoundRect(-56, -44, 56, 44, 12) }, 1.5f, -1.5f, 16f);
            g.KillBox(P(-150, -60, -150), P(150, -8, 150));
        }

        /// <summary>The room: floorboards, wallpapered walls with a big window, skirting, ceiling with a lamp.</summary>
        static void Room(Geo g)
        {
            float X = RoomX, Z = RoomZ, T = 1.5f;
            g.Box("boards", null, -X, -Z, X, Z, -1.2f, -0.03f, false);
            // 1.9.22: a kilim rug between the drop cloth and the dresser
            g.Box("rug", "rug", 62, -30, 89, 30, -0.03f, 0.05f, false);
            // walls (the north one has the window: x -34..34, y 24..46)
            g.Box("wallpaper", "wallpaper", -X - T, -Z - T, -X, Z + T, -1.2f, Ceil, false);
            g.Box("wallpaper", "wallpaper", X, -Z - T, X + T, Z + T, -1.2f, Ceil, false);
            g.Box("wallpaper", "wallpaper", -X, -Z - T, X, -Z, -1.2f, Ceil, false);
            g.Box("wallpaper", "wallpaper", -X, Z, -34, Z + T, -1.2f, Ceil, false);
            g.Box("wallpaper", "wallpaper", 34, Z, X, Z + T, -1.2f, Ceil, false);
            g.Box("wallpaper", "wallpaper", -34, Z, 34, Z + T, -1.2f, 24, false);
            g.Box("wallpaper", "wallpaper", -34, Z, 34, Z + T, 46, Ceil, false);
            // window frame, mullions and sill
            g.Box("trim", "trim", -35.4f, Z - 0.9f, -34, Z + T, 24, 46, false);
            g.Box("trim", "trim", 34, Z - 0.9f, 35.4f, Z + T, 24, 46, false);
            g.Box("trim", "trim", -35.4f, Z - 0.9f, 35.4f, Z + T, 44.8f, 46.4f, false);
            g.Box("trim", "trim", -36.5f, Z - 3.0f, 36.5f, Z + T, 23.2f, 24.4f, false);
            g.Box("trim", "trim", -0.5f, Z - 0.3f, 0.5f, Z + 0.7f, 24, 46, false);
            g.Box("trim", "trim", -34, Z - 0.3f, 34, Z + 0.7f, 34.6f, 35.4f, false);
            // curtains on a rod either side of the window
            g.Cylinder("metal", "metal", P(-52, 50.5f, Z - 1.6f), P(52, 50.5f, Z - 1.6f), 0.35f, 0.35f, 10);
            foreach (float sx in new[] { -1f, 1f })
            {
                g.Sphere("metal", P(sx * 52.6f, 50.5f, Z - 1.6f), 0.7f, 10, 6);
                List<V2> folds = new List<V2>();
                const int N = 40;
                float x0 = sx < 0 ? -50 : 33, x1 = sx < 0 ? -33 : 50;
                for (int i = 0; i <= N; i++) { float x = x0 + (x1 - x0) * i / N; folds.Add(Q(x, Z - 1.6f + 0.55f * (float)Math.Sin(i * 1.9f))); }
                for (int i = N; i >= 0; i--) { float x = x0 + (x1 - x0) * i / N; folds.Add(Q(x, Z - 1.6f + 0.55f * (float)Math.Sin(i * 1.9f) + 0.35f)); }
                g.DecorMode = true;
                g.Prism("curtain", "curtain", folds, 2.5f, 50.2f, false, true, true);
                g.DecorMode = false;
            }
            // skirting boards
            g.Box("trim", "trim", -X, Z - 0.6f, X, Z, -0.5f, 2.2f, false);
            g.Box("trim", "trim", -X, -Z, X, -Z + 0.6f, -0.5f, 2.2f, false);
            g.Box("trim", "trim", -X, -Z, -X + 0.6f, Z, -0.5f, 2.2f, false);
            g.Box("trim", "trim", X - 0.6f, -Z, X, Z, -0.5f, 2.2f, false);
            // ceiling (seen from below), cornice and a pendant lamp over the middle
            g.DecorMode = true;
            g.Prism("ceiling", null, Geo.Rect(-X - T, -Z - T, X + T, Z + T), Ceil, Ceil + 1, false, false, true);
            g.Box("trim", "trim", -X, Z - 1.2f, X, Z, Ceil - 1.6f, Ceil, false);
            g.Box("trim", "trim", -X, -Z, X, -Z + 1.2f, Ceil - 1.6f, Ceil, false);
            g.Box("trim", "trim", -X, -Z, -X + 1.2f, Z, Ceil - 1.6f, Ceil, false);
            g.Box("trim", "trim", X - 1.2f, -Z, X, Z, Ceil - 1.6f, Ceil, false);
            g.Cylinder("metal", null, P(0, Ceil, 0), P(0, 41, 0), 0.12f, 0.12f, 6);
            g.BothSides("shade", () => g.Cylinder("shade", "shade", P(0, 41.5f, 0), P(0, 37.0f, 0), 2.0f, 5.5f, 28, false, 0, true, false));   // 1.9.25: its inside
            g.Sphere("glow", P(0, 37.6f, 0), 1.3f, 14, 8);
            g.DecorMode = false;
            // a door in the east wall, near the south corner
            g.Box("trim", "trim", X - 0.8f, -Z + 8, X, -Z + 10, -0.5f, 44, false);
            g.Box("trim", "trim", X - 0.8f, -Z + 30, X, -Z + 32, -0.5f, 44, false);
            g.Box("trim", "trim", X - 0.8f, -Z + 8, X, -Z + 32, 42, 44, false);
            g.Box("darkwood", "darkwood", X - 0.5f, -Z + 10, X, -Z + 30, -0.5f, 42, false);
            g.Sphere("metal", P(X - 1.0f, 20, -Z + 27.5f), 0.7f, 10, 6);
            // a painting over the desk (south wall) and one over the dresser (east wall), in gold frames
            Framed(g, "painting2", P(34, 22, -Z + 0.2f), P(-20, 0, 0), P(0, 20, 0), new V3(0, 0, 1));
            Framed(g, "painting3", P(X - 0.2f, 24, 13.5f), P(0, 0, -27), P(0, 21.6f, 0), new V3(-1, 0, 0));
            // a potted plant in the north-east corner
            g.Cylinder("terracotta", "terracotta", P(88, 0, 76), P(88, 9, 76), 4.6f, 5.6f, 24);
            for (int i = 0; i < 9; i++)
            {
                V2 d = V2.Dir(i * 40 + 10) * (i % 3 == 0 ? 1.2f : 3.0f);
                g.Sphere("leaf", P(88 + d.x, 12 + (i % 4) * 3.2f, 76 + d.y), 3.6f - (i % 3) * 0.5f, 10, 6, false, false, 0.6f, 0.4f, i);
            }
            // crumpled paper balls by the desk
            g.Sphere("paper", P(62, 2.4f, -70), 2.4f, 12, 8, false, false, 1f, 0.45f, 3);
            g.Sphere("paper", P(57, 2.0f, -63), 2.0f, 12, 8, false, false, 1f, 0.4f, 7);
            g.Sphere("paper", P(66, 1.8f, -61), 1.8f, 12, 8, false, false, 1f, 0.35f, 11);
        }

        static void Framed(Geo g, string pic, V3 corner, V3 right, V3 up, V3 facing)
        {
            V3 n = facing.Norm;
            g.Picture(pic, corner + n * 0.35f, right, up, facing);
            V3 r = right.Norm, u = up.Norm;
            float fw = 1.4f, depth = 0.9f;
            // four frame bars
            g.Beam("frame", corner - r * fw / 2 + n * (depth / 2), corner + right + r * fw / 2 + n * (depth / 2), fw, depth);
            g.Beam("frame", corner + up - r * fw / 2 + n * (depth / 2), corner + up + right + r * fw / 2 + n * (depth / 2), fw, depth);
            g.Beam("frame", corner + n * (depth / 2), corner + up + n * (depth / 2), fw, depth);
            g.Beam("frame", corner + right + n * (depth / 2), corner + right + up + n * (depth / 2), fw, depth);
        }

        static void Bed(Geo g)
        {
            float Z = RoomZ;
            foreach (float x in new[] { -16.0f, 16.0f })
                foreach (float z in new[] { 51.0f, Z - 2.0f })
                    g.Box("darkwood", "darkwood", x - 1.0f, z - 1.0f, x + 1.0f, z + 1.0f, -0.5f, 2.6f, false);
            g.Box("darkwood", "darkwood", -17, 50, 17, Z - 1, 2.6f, 5.0f, false);
            g.Prism("linen", "linen", Geo.RoundRect(-16.4f, 50.6f, 16.4f, Z - 1.4f, 1.6f, 4), 5.0f, 10.4f, false);
            g.Prism("quilt", "quilt", Geo.RoundRect(-17.6f, 49.4f, 17.6f, 79.5f, 1.4f, 4), 7.0f, 11.3f, false);
            g.Prism("linen", "linen", Geo.RoundRect(-17.7f, 77.4f, 17.7f, 81.2f, 1.2f, 3), 10.4f, 11.7f, false);
            foreach (float sx in new[] { -1f, 1f })
                g.Prism("linen", "linen", Geo.RoundRect(sx < 0 ? -15.2f : 1.6f, 81.4f, sx < 0 ? -1.6f : 15.2f, Z - 2.0f, 2.6f, 5), 10.4f, 13.6f, false);
            // headboard with an arched top
            List<V2> head = new List<V2> { Q(-18, -0.5f), Q(18, -0.5f) };
            for (int i = 0; i <= 16; i++) { float a = i / 16f; head.Add(Q(18 - 36 * a, 18.5f + 4.0f * (float)Math.Sin(a * Math.PI))); }
            g.Extrude("darkwood", "darkwood", head, P(0, 0, Z - 1.4f), new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1.4f));
            // a sketchbook and a pencil lying on the duvet
            g.OBox("darkcover", "paper", Q(7, 63), 4.2f, 3.0f, 15, 11.3f, 11.7f, false);
            g.Cylinder("paint1", "paint3", P(2, 11.5f, 69), P(8.5f, 11.5f, 71), 0.16f, 0.16f, 6);
        }

        static void Desk(Geo g)
        {
            float Z = -RoomZ;
            const float x0 = 16, x1 = 48, top = 14.6f;
            foreach (float x in new[] { x0 + 1, x1 - 1 })
                foreach (float z in new[] { Z + 1.5f, Z + 13.5f })
                    g.Box("darkwood", "darkwood", x - 0.7f, z - 0.7f, x + 0.7f, z + 0.7f, -0.5f, top, false);
            g.Box("darkwood", "darkwood", x0, Z + 0.4f, x1, Z + 15, top, top + 0.8f, false);
            // drawer unit with two drawers and knobs
            g.Box("darkwood", "darkwood", 37, Z + 1, x1 - 1.6f, Z + 14.4f, 5.5f, top, false);
            foreach (float y in new[] { 7.3f, 11.2f })
            {
                g.Box("darkwood", "darkwood", 37.5f, Z + 14.4f, x1 - 2.1f, Z + 14.8f, y - 1.5f, y + 1.5f, false);
                g.Sphere("metal", P((37.5f + x1 - 2.1f) / 2, y, Z + 15.1f), 0.4f, 8, 5);
            }
            float t2 = top + 0.8f;
            // a jar of brushes
            g.Cylinder("paint5", "paint5", P(22, t2, Z + 7), P(22, t2 + 3.2f, Z + 7), 1.5f, 1.5f, 18);
            string[] tips = { "paint0", "paint1", "paint2", "paint4", "paint6" };
            for (int i = 0; i < 5; i++)
            {
                V2 d = V2.Dir(i * 72) * 0.6f;
                V3 a = P(22 + d.x, t2 + 1.0f, Z + 7 + d.y), b = P(22 + d.x * 4.5f, t2 + 8.5f, Z + 7 + d.y * 4.5f);
                g.Cylinder(i % 2 == 0 ? "darkwood" : "paint6", null, a, b, 0.18f, 0.14f, 6);
                V3 dir = (b - a).Norm;
                g.Cylinder("metal", null, b, b + dir * 0.7f, 0.2f, 0.2f, 6);
                g.Cylinder(tips[i], tips[i], b + dir * 0.7f, b + dir * 2.0f, 0.24f, 0.04f, 6);
            }
            // books and a lamp
            g.Box("bookred", "pages", 27, Z + 2, 33, Z + 10, t2, t2 + 0.9f, false);
            g.Box("bookteal", "pages", 27.4f, Z + 2.4f, 32.6f, Z + 9.4f, t2 + 0.9f, t2 + 1.6f, false);
            g.Box("bookyellow", "pages", 27.8f, Z + 2.8f, 32.2f, Z + 9.0f, t2 + 1.6f, t2 + 2.2f, false);
            g.Cylinder("darkcover", "darkcover", P(43, t2, Z + 5), P(43, t2 + 0.5f, Z + 5), 2.0f, 2.0f, 18);
            g.Beam("darkcover", P(43, t2 + 0.5f, Z + 5), P(41, t2 + 9, Z + 7), 0.6f, 0.6f);
            g.Beam("darkcover", P(41, t2 + 9, Z + 7), P(35, t2 + 12, Z + 9), 0.6f, 0.6f);
            g.BothSides("darkcover", () => g.Cylinder("darkcover", null, P(35, t2 + 12.4f, Z + 9), P(34.2f, t2 + 9.4f, Z + 10), 1.0f, 3.0f, 18));   // 1.9.25: its inside
            g.DecorMode = true;
            g.Sphere("glow", P(34.3f, t2 + 9.8f, Z + 9.9f), 1.0f, 10, 6);
            g.DecorMode = false;
            // the chair, pulled out
            float cz = Z + 24;
            foreach (float x in new[] { 27.5f, 36.5f })
                foreach (float z in new[] { cz - 4, cz + 4 })
                    g.Beam("darkwood", P(x, -0.4f, z), P(x, 8.6f, z), 0.9f, 0.9f);
            g.Box("darkwood", "darkwood", 26.8f, cz - 4.7f, 37.2f, cz + 4.7f, 8.6f, 9.4f, false);
            g.Beam("darkwood", P(27.5f, 9.4f, cz + 4.2f), P(27.5f, 19.5f, cz + 5.2f), 0.9f, 0.9f);
            g.Beam("darkwood", P(36.5f, 9.4f, cz + 4.2f), P(36.5f, 19.5f, cz + 5.2f), 0.9f, 0.9f);
            g.Beam("darkwood", P(26.9f, 18.4f, cz + 5.1f), P(37.1f, 18.4f, cz + 5.1f), 2.2f, 0.8f);
            g.Beam("darkwood", P(26.9f, 13.2f, cz + 4.6f), P(37.1f, 13.2f, cz + 4.6f), 1.0f, 0.6f);
        }

        static void Easel(Geo g)
        {
            float Z = -72f;                      // front legs ~7 m from the drop cloth: it towers over the south side
            V3 apex = P(-38, 37, Z + 13);
            g.Beam("darkwood", P(-46.5f, 0, Z + 21), apex + P(-0.8f, 0, 0), 1.0f, 0.8f);
            g.Beam("darkwood", P(-29.5f, 0, Z + 21), apex + P(0.8f, 0, 0), 1.0f, 0.8f);
            g.Beam("darkwood", P(-38, 0, Z + 4), apex + P(0, -1, -0.6f), 1.0f, 0.8f);
            // canvas tray across the front legs and the painting on it, leaning back with the legs
            float lean = 8f / 37f;            // z per y
            float ty = 11f;
            float tz = Z + 21 - ty * lean;
            g.Beam("darkwood", P(-49, ty, tz + 0.9f), P(-27, ty, tz + 0.9f), 1.6f, 0.8f);
            float cw = 19f, ch = 23f;
            V3 bl = P(-38 + cw / 2, ty + 0.8f, tz + 0.5f);                 // seen from the room (+z): right is -x
            V3 right = P(-cw, 0, 0), up = new V3(0, 1, -lean).Norm * ch;
            V3 facing = V3.Cross(up, right).Norm;
            if (facing.z < 0) facing = -facing;
            g.Picture("painting1", bl + facing * 0.05f, right, up, facing);
            List<V2> rect = new List<V2> { Q(0, 0), Q(cw, 0), Q(cw, ch), Q(0, ch) };
            g.Extrude("linen", "linen", rect, bl + P(-cw, 0, 0) + new V3(0, 0, 0), P(1, 0, 0), up.Norm, -facing * 0.6f);
            // a stool with tubes of paint
            Z = -RoomZ;
            g.Cylinder("darkwood", "darkwood", P(-14, 8.6f, Z + 18), P(-14, 9.4f, Z + 18), 4.2f, 4.2f, 20);
            for (int i = 0; i < 3; i++)
            {
                V2 d = V2.Dir(i * 120 + 20) * 3.1f;
                g.Beam("darkwood", P(-14 + d.x * 1.3f, -0.4f, Z + 18 + d.y * 1.3f), P(-14 + d.x * 0.8f, 8.6f, Z + 18 + d.y * 0.8f), 0.8f, 0.8f);
            }
            for (int i = 0; i < 3; i++)
            {
                float z = Z + 16 + i * 1.6f;
                g.Cylinder("metal", null, P(-16.6f, 9.75f, z), P(-12.4f, 9.75f, z), 0.35f, 0.35f, 10);
                g.Cylinder("paint" + (i * 2 + 1), "paint" + (i * 2 + 1), P(-12.4f, 9.75f, z), P(-11.6f, 9.75f, z), 0.2f, 0.2f, 8);
            }
        }

        static void Shelves(Geo g)
        {
            // bookshelf against the west wall, behind the orange base
            float x0 = -RoomX, x1 = -RoomX + 7;
            g.Box("darkwood", "darkwood", x0, -21, x1, -20, -0.5f, 44, false);
            g.Box("darkwood", "darkwood", x0, 20, x1, 21, -0.5f, 44, false);
            string[] books = { "bookred", "bookteal", "bookyellow", "bookgreen", "bookpurple", "team1", "team2" };
            Random rng = new Random(19);
            for (int s = 0; s < 5; s++)
            {
                float y = s * 11f;
                g.Box("darkwood", "darkwood", x0, -20, x1, 20, y - 0.6f, y + 0.4f, false);
                if (s == 4) break;
                float z = -19.4f;
                int k = 0;
                while (z < 18.5f)
                {
                    float w = 1.1f + (float)rng.NextDouble() * 1.0f, h = 7.0f + (float)rng.NextDouble() * 2.6f;
                    if (s == 1 && k == 6)
                    {
                        // a row of paint jars on the second shelf
                        for (int j = 0; j < 4 && z < 17; j++) { g.Cylinder("paint" + ((j * 3 + 1) % 9), "metal", P(x1 - 3.4f, y + 0.4f, z + 1.4f), P(x1 - 3.4f, y + 3.4f, z + 1.4f), 1.3f, 1.3f, 14); z += 3.0f; }
                        k++;
                        continue;
                    }
                    g.Box(books[rng.Next(books.Length)], "pages", x0 + 0.6f, z, x1 - 0.8f, z + w, y + 0.4f, y + 0.4f + h, false);
                    z += w + 0.08f; k++;
                }
            }
            // a stack of paint tins in the north-west corner
            for (int i = 0; i < 3; i++) g.Cylinder("metal", "paint" + (i * 2), P(-92 + i * 7.2f, 0, 80), P(-92 + i * 7.2f, 7.6f, 80), 3.4f, 3.4f, 20);
            g.Cylinder("metal", "paint7", P(-88.4f, 7.6f, 80), P(-88.4f, 15.2f, 80), 3.4f, 3.4f, 20);
        }

        static void Dresser(Geo g)
        {
            float x0 = RoomX - 11, x1 = RoomX;
            g.Box("darkwood", "darkwood", x0, -19, x1, 19, -0.5f, 18, false);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 2; c++)
                {
                    float y = 1.5f + r * 5.4f, z = -18 + c * 18.2f;
                    g.Box("darkwood", "darkwood", x0 - 0.5f, z + 0.6f, x0, z + 17.2f, y, y + 4.8f, false);
                    g.Sphere("metal", P(x0 - 0.9f, y + 2.4f, z + 8.9f), 0.45f, 8, 5);
                }
            // a lamp on top
            g.Cylinder("terracotta", "terracotta", P(RoomX - 5.5f, 18, 10), P(RoomX - 5.5f, 25, 10), 2.6f, 1.6f, 18);
            g.BothSides("shade", () => g.Cylinder("shade", null, P(RoomX - 5.5f, 25.5f, 10), P(RoomX - 5.5f, 31.5f, 10), 5.0f, 3.2f, 24));   // 1.9.25: its inside
        }


        /// <summary>A 5-litre paint bucket full of long brushes, just outside a corner of the drop cloth.</summary>
        static void BrushBucket(Geo g, V2 c)
        {
            g.Cylinder("metal", "paint5", new V3(c, 0), new V3(c, 7.4f), 3.0f, 3.3f, 28);
            g.Cylinder("paint5", null, new V3(c, 2.4f), new V3(c, 5.6f), 3.08f, 3.28f, 28);      // label band
            g.Cylinder("metal", null, new V3(c, 7.4f), new V3(c, 7.7f), 3.4f, 3.4f, 28);
            string[] tips = { "paint0", "paint1", "paint2", "paint4", "paint6", "paint7", "paint8" };
            for (int i = 0; i < 7; i++)
            {
                V2 d = V2.Dir(i * 51 + 10) * (0.8f + (i % 3) * 0.7f);
                V3 a = new V3(c + d, 4.0f), b = new V3(c + d * 3.2f, 15.5f + (i % 3) * 2.2f);
                V3 dir = (b - a).Norm;
                g.Cylinder(i % 2 == 0 ? "darkwood" : "paint" + (i % 9), null, a, b, 0.28f, 0.22f, 8);
                g.Cylinder("metal", null, b, b + dir * 1.2f, 0.32f, 0.32f, 8);
                g.Cylinder(tips[i], tips[i], b + dir * 1.2f, b + dir * 3.4f, 0.4f, 0.06f, 8);
            }
            // drips down the side
            for (int i = 0; i < 5; i++)
            {
                V2 d = V2.Dir(150 + i * 14);
                float len = 1.5f + (i % 3) * 1.4f;
                g.Cylinder("paint5", "paint5", new V3(c + d * 3.32f, 7.5f), new V3(c + d * 3.32f, 7.5f - len), 0.25f, 0.18f, 6);
            }
        }

        /// <summary>A leaning tower of art books outside the other corner.</summary>
        static void BookTower(Geo g, V2 c)
        {
            string[] covers = { "bookteal", "bookred", "bookyellow", "bookpurple", "bookgreen", "darkcover", "bookred", "bookteal" };
            float y = 0;
            for (int i = 0; i < covers.Length; i++)
            {
                float hx = 4.6f - (i % 3) * 0.6f, hz = 3.4f - (i % 2) * 0.4f, th = 1.0f + (i % 3) * 0.35f;
                V2 o = c + Q((i % 2 == 0 ? 0.4f : -0.3f) * i * 0.2f, (i % 3 - 1) * 0.35f);
                g.OBox(covers[i], "pages", o, hx, hz, i * 9 - 20, y, y + th, false);
                y += th;
            }
            // a coffee mug on top
            g.Cylinder("paint3", "paint3", new V3(c, y), new V3(c, y + 2.0f), 1.0f, 1.0f, 18);
            g.Cylinder("paint3", null, new V3(c + Q(1.0f, 0), y + 1.0f), new V3(c + Q(1.7f, 0), y + 1.0f), 0.32f, 0.32f, 8);
        }

        /// <summary>A book lying flat (a manual pad) with grind edges along its long sides.</summary>
        static void BookPad(Geo g, string cover, V2 c, float yaw, float hx, float hz, float h)
        {
            g.OBox(cover, "pages", c, hx, hz, yaw, -0.5f, h);
            V2 f = V2.Dir(yaw), r = V2.Dir(yaw + 90);
            foreach (float s in new[] { -1f, 1f })
            {
                V2 a = c - r * (hx - 0.25f) + f * (s * hz), b = c + r * (hx - 0.25f) + f * (s * hz);
                g.RailLine(new V3(a, h + 0.03f), new V3(b, h + 0.03f), "ledge", false);
            }
        }

        /// <summary>A paintbrush resting on two erasers: a grind rail inside the handle.</summary>
        static void Brush(Geo g, V3 from, V3 to, string handle, string tip)
        {
            V3 d = (to - from).Norm;
            const float y = 0.66f, r = 0.17f;
            V3 a = new V3(from.x, y, from.z), b = new V3(to.x, y, to.z);
            foreach (float t in new[] { 0.15f, 0.8f })
            {
                V3 e = V3.Lerp(a, b, t);
                g.OBox("eraser", "eraser", e.XZ, 0.9f, 0.6f, (float)(Math.Atan2(d.x, d.z) * 180 / Math.PI), -0.3f, y - r);
            }
            g.Cylinder(handle, handle, a, b, r * 0.85f, r, 10);
            g.Cylinder("metal", null, b, b + d * 1.1f, r * 1.15f, r * 1.15f, 10);
            g.DecorMode = true;
            g.Cylinder(tip, tip, b + d * 1.1f, b + d * 3.0f, r * 1.35f, 0.05f, 10);
            g.DecorMode = false;
            g.RailLine(a + d * 0.4f + new V3(0, r - 0.03f, 0), b - d * 0.2f + new V3(0, r - 0.03f, 0), "ledge", false);
        }

        /// <summary>A squashed paint tube lying on the floor: a smooth roller to ride over.</summary>
        static void TubeBump(Geo g, V2 c, string capSlot)
        {
            List<V2> prof = Geo.ProfHump(1.3f, 0.5f, 1.3f, 0.42f, 0.9f);
            g.Sweep("metal", "metal", c - V2.Dir(90) * 1.55f, 90, 1.8f, prof, 0, true, true, false, 1);
            // crimped end and cap at the two sides
            g.Box("metal", "metal", c.x - 1.3f, c.y + 0.9f, c.x + 1.3f, c.y + 1.3f, -0.1f, 0.12f, false);
            g.Cylinder(capSlot, capSlot, new V3(c.x, 0.3f, c.y - 0.9f), new V3(c.x, 0.3f, c.y - 1.6f), 0.32f, 0.32f, 12);
            g.DecorMode = true;
            List<V2> squirt = new List<V2>();
            for (int i = 0; i < 24; i++) { float a = i * 15f; float rr = 0.9f + 0.25f * (float)Math.Sin(a * 0.1f) + (i % 3) * 0.08f; squirt.Add(c + Q(0, -2.6f) + V2.Dir(a) * rr); }
            g.Prism(capSlot, null, squirt, 0, 0.02f, false);
            g.DecorMode = false;
        }

        /// <summary>A paint tin on its side with its lid off and a puddle of paint running out.</summary>
        static void PaintTin(Geo g, V3 c, float yaw, string paintSlot)
        {
            V2 f = V2.Dir(yaw);
            const float R = 1.7f, L = 3.8f;
            V3 a = new V3(c.x - f.x * L / 2, R, c.z - f.y * L / 2), b = new V3(c.x + f.x * L / 2, R, c.z + f.y * L / 2);
            g.BothSides("metal", () => g.Cylinder("metal", "metal", a, b, R, R, 24, false, 0, true, false));   // 1.9.25: its inside round the paint
            V3 fw = new V3(f.x, 0, f.y);
            g.Cylinder(paintSlot, paintSlot, b - fw * 0.35f, b - fw * 0.3f, R * 0.96f, R * 0.96f, 24, false, 0, true, true);   // 1.9.25: closed both sides (seen from inside the tin)
            g.DecorMode = true;
            List<V2> puddle = new List<V2>();
            V2 o = new V2(b.x, b.z) + f * 2.6f;
            for (int i = 0; i < 40; i++)
            {
                float ang = i * 9f;
                V2 dd = V2.Dir(ang);
                float along = V2.Dot(dd, f);
                float rr = 2.2f + 1.6f * Math.Max(0, along) + 0.35f * (float)Math.Sin(i * 1.7f) + 0.2f * (float)Math.Cos(i * 3.1f);
                puddle.Add(o + dd * rr);
            }
            g.Prism(paintSlot, null, puddle, 0, 0.016f, false);
            g.DecorMode = false;
            // the lid lying nearby
            V2 side = V2.Dir(yaw + 90) * 3.6f;
            g.Cylinder("metal", paintSlot, new V3(c.x + side.x, 0, c.z + side.y), new V3(c.x + side.x, 0.12f, c.z + side.y), R * 1.02f, R * 1.02f, 24);
        }

        /// <summary>A blob of paint: a smooth dome to bump over.</summary>
        static void Blob(Geo g, string slot, V2 c, float y, float r, float h)
        {
            List<V2> prof = new List<V2>();
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                float rr = r * (1 - t);
                prof.Add(Q(rr, y + h * (float)Math.Pow(1 - (rr / r) * (rr / r), 0.6)));
            }
            g.Revolve(slot, c, prof, 0, 360, 24, true, false);
        }

        // ===================================================================================
        // 7. LUNAR BOWLS (Beach scene, relit): skate the Moon. The arena is the floor of a huge crater; smaller
        //    craters are the bowls, their raised rims the transitions. Black sky full of stars, Earth on the horizon.
        // ===================================================================================
        static MapDef Moon()
        {
            MapDef m = new MapDef { Name = "Lunar Bowls", Base = "Beach", FloorY = 0f,
                                    Blurb = "Skate the Moon: crater bowls under a black sky, with Earth hanging over the horizon" };
            const string BS = "concrete", ST = "round_platform_blocks";
            m.Slots["regolith"] = new SlotDef(BS, 16f, "regolith", 0.12f);
            m.Slots["regobank"] = new SlotDef(BS, 16f, "regolith", 0.12f).Tinted(0.94f, 0.94f, 0.95f);
            m.Slots["craterwall"] = new SlotDef(BS, 12f, "regolith", 0.12f).Tinted(0.86f, 0.86f, 0.88f);
            m.Slots["rimrock"] = new SlotDef(BS, 12f, "regolith", 0.1f).Tinted(0.78f, 0.78f, 0.8f);
            m.Slots["plain"] = new SlotDef(BS, 38f, "regolith", 0.1f).Tinted(0.9f, 0.9f, 0.92f);
            m.Slots["hills"] = new SlotDef(BS, 40f, "regolith", 0.1f).Tinted(0.7f, 0.7f, 0.72f);
            m.Slots["boulder"] = new SlotDef(BS, 6f, "regolith", 0.1f).Tinted(0.62f, 0.62f, 0.64f);
            m.Slots["team1"] = new SlotDef(ST, 6f, "hull", 0.45f, 0.2f).Tinted("#ff9a3c");
            m.Slots["team2"] = new SlotDef(ST, 6f, "hull", 0.45f, 0.2f).Tinted("#4f9dff");
            m.Slots["hull"] = new SlotDef(ST, 6f, "hull", 0.5f, 0.25f);
            m.Slots["ramp"] = new SlotDef(ST, 6f, "hull", 0.45f, 0.3f).Tinted(0.78f, 0.8f, 0.84f);
            m.Slots["foil"] = new SlotDef(ST, 2.5f, "foil", 0.8f, 0.9f);
            m.Slots["metal"] = new SlotDef(ST, 3f, "metal", 0.7f, 0.8f);
            m.Slots["solar"] = new SlotDef(ST, 1.6f, "hull", 0.85f, 0.5f).Tinted(0.12f, 0.2f, 0.48f);
            m.Slots["flag1"] = new SlotDef(ST, 4f, "bookcloth", 0.1f).Tinted("#ff8a1f");
            m.Slots["flag2"] = new SlotDef(ST, 4f, "bookcloth", 0.1f).Tinted("#2f8cff");
            m.Slots["stars"] = new SlotDef("concrete", 1f, "stars").Sky(1f);
            m.Slots["earth"] = new SlotDef("concrete", 1f, "earth").Sky(0.22f);
            m.Slots["rail"] = new SlotDef("rail_painted_metal", 2.4f, "metal", 0.7f, 0.8f);
            m.Slots["post"] = new SlotDef("rail_painted_metal", 2.4f, "metal", 0.7f, 0.8f);
            // 1.9.22: materials of its own (PBR texture sets) - regolith with micro-craters, boot prints and rover tracks,
            // rocky rims, vesicular basalt, white hull panels, anti-slip ramps, crinkled gold foil, a Milky Way sky
            m.Slots["regolith"] = SlotDef.Pbr("mn_regolith", 16f);
            m.Slots["regobank"] = SlotDef.Pbr("mn_regolith", 16f).Tinted(0.95f, 0.95f, 0.96f);
            m.Slots["craterwall"] = SlotDef.Pbr("mn_rimrock", 12f);
            m.Slots["rimrock"] = SlotDef.Pbr("mn_rimrock", 12f).Tinted(0.9f, 0.9f, 0.92f);
            m.Slots["plain"] = SlotDef.Pbr("mn_far", 40f);
            m.Slots["hills"] = SlotDef.Pbr("mn_far", 70f).Tinted(0.78f, 0.78f, 0.8f);
            m.Slots["boulder"] = SlotDef.Pbr("mn_basalt", 6f);
            m.Slots["team1"] = SlotDef.Pbr("mn_hull", 6f).Tinted("#ff9a3c");
            m.Slots["team2"] = SlotDef.Pbr("mn_hull", 6f).Tinted("#4f9dff");
            m.Slots["hull"] = SlotDef.Pbr("mn_hull", 6f);
            m.Slots["ramp"] = SlotDef.Pbr("mn_ramp", 6f);
            m.Slots["foil"] = SlotDef.Pbr("mn_foil", 2.5f);
            m.Slots["metal"] = SlotDef.Pbr("mn_alu", 3f);
            m.Slots["solar"] = SlotDef.Pbr("mn_solar", 3f);
            m.Slots["flag1"] = SlotDef.Pbr("mn_flag", 4f).Tinted("#ff8a1f");
            m.Slots["flag2"] = SlotDef.Pbr("mn_flag", 4f).Tinted("#2f8cff");
            m.Slots["stars"] = SlotDef.Pbr("mn_stars", 1f).Sky(1f);
            m.Slots["earth"] = SlotDef.Pbr("mn_earth", 1f).Sky(0.22f);
            m.Slots["rail"] = SlotDef.Pbr("mn_alu", 2.4f);
            m.Slots["post"] = SlotDef.Pbr("mn_alu", 2.4f);
            m.Slots["crate"] = SlotDef.Pbr("mn_hull_stripe", 3f);
            m.Slots["silverfoil"] = SlotDef.Pbr("mn_foil_silver", 2f);
            m.Templates["boost"] = "boost/Boost Chevron (2)";
            m.Hide = new[] { "art", "billboards & platforms", "boost", "grind prefabs", "OutOfBounds", "rails", "Ambient_Sound" };
            m.Keep = new[] { "Lighting", "Spawner", "MapMeshData", "MiniMapTextureReference", "LandingZoneSpawn", "DynamicSoundGroupCreator" };
            m.ClearX0 = -300; m.ClearX1 = 300; m.ClearZ0 = -300; m.ClearZ1 = 300; m.ClearY0 = -30; m.ClearY1 = 120;
            m.PlayX0 = -48; m.PlayX1 = 48; m.PlayZ0 = -34; m.PlayZ1 = 34;
            m.Ambient = new[] { 0.15f, 0.155f, 0.18f };
            m.SunColor = new[] { 1f, 0.98f, 0.95f };
            m.SunIntensity = 1.35f;
            m.NoFog = true;
            m.NoSkybox = true;
            m.Build = BuildMoon;
            return m;
        }

        static void BuildMoon(Geo g, MapDef m)
        {
            const float H = 3.0f;
            float fx, fz, frad;
            const float OX = 56, OZ = 44, OR = 24, DW = 4;
            // the big crater's wall: a bank all round, a rocky rim deck on top, an outer slope down to the plain
            Perimeter(g, m, OX, OZ, OR, DW, Geo.ProfBank(5.5f, H, 2.0f, 5), 9, -1.0f, "regolith", "regobank", "rimrock", "rimrock", null, out fx, out fz, out frad);
            m.SetCentre(g);
            OuterSlope(g, OX, OZ, OR, 9, H, 9f, "rimrock");
            Surroundings(g);
            Sky(g);

            // central crater bowl with coping on four stretches of its rim
            Crater(g, Q(0, 0), 10.5f, 3.0f, 3.4f, 1.2f, 6.0f, 64, true);
            g.LandingZone(P(0, 0, 0));

            for (int side = 0; side < 2; side++)
            {
                m.SetHalf(g, side);
                string team = m.Team(side);
                // base: a habitat deck in the team colour with a metal drop-in ramp
                g.Box(team, "hull", -56, -9, -44, 9, -1.0f, H);
                g.Sweep("ramp", "hull", Q(-37, 0), 270, 18, Geo.ProfBank(7, H, 2.4f, 6), 0, true, true, false, 4);
                Spawns8(g, side, -54, -50, 6.8f, H);
                g.Boost(P(-35.4f, 0.02f, 0), 90);
                Habitat(g, side);
                // two medium craters and two small ones
                Crater(g, Q(-28, 21.5f), 4.6f, 2.0f, 2.4f, 0.8f, 4.0f, 48, false);
                Crater(g, Q(-28, -21.5f), 4.6f, 2.0f, 2.4f, 0.8f, 4.0f, 48, false);
                Crater(g, Q(-9.5f, 28.2f), 1.6f, 0.8f, 1.2f, 0.4f, 2.4f, 32, false);
                Crater(g, Q(-9.5f, -28.2f), 1.6f, 0.8f, 1.2f, 0.4f, 2.4f, 32, false);
                // launch ramps aimed over the big crater's rim
                g.Sweep("ramp", "hull", Q(-26.2f, 6.5f), 90, 4.2f, Geo.ProfKicker(1.3f, 30), 0);
                g.Sweep("ramp", "hull", Q(-26.2f, -6.5f), 90, 4.2f, Geo.ProfKicker(1.3f, 30), 0);
                // pipeline rails along the long sides
                g.RailLine(P(-27, 0.55f, 32.0f), P(-16, 0.55f, 32.0f), "rail", true, 0);
                g.RailLine(P(-16, 0.55f, -32.0f), P(-27, 0.55f, -32.0f), "rail", true, 0);
                // boulders in the corners of the big crater
                g.Sphere("boulder", P(-40, 0.6f, 27), 1.7f, 12, 8, false, false, 0.75f, 0.35f, 31 + side);
                g.Sphere("boulder", P(-41.5f, 0.4f, -26), 1.3f, 12, 8, false, false, 0.7f, 0.3f, 37 + side);
                g.Boost(P(-4, 0.02f, 33.5f), 90);
                g.Boost(P(-4, 0.02f, -33.5f), 90);
            }
            // a lunar lander on one side of the middle, a rover on the other
            m.SetCentre(g);
            Lander(g, Q(0, 32));
            Rover(g, Q(0, -32.5f));
            g.KillOutside(new List<List<V2>> { Geo.RoundRect(-OX, -OZ, OX, OZ, OR) }, 1.4f, -1.5f, 16f);
            g.KillBox(P(-150, -60, -150), P(150, -8, 150));
        }

        /// <summary>A crater: a raised rim around a bowl. Floor radius r0 at y 0, a transition of height h (radius tr) up
        /// to the rim, a flat lip, then a bank down the outside. The floor inside is the arena floor.</summary>
        static void Crater(Geo g, V2 c, float r0, float h, float tr, float lip, float outRun, int segs, bool coping)
        {
            List<V2> qp = Geo.ProfQP(h, tr, 10);
            List<V2> prof = new List<V2>();
            foreach (V2 q in qp) prof.Add(Q(r0 + q.x, q.y));
            float rr = r0 + qp[qp.Count - 1].x;
            prof.Add(Q(rr + lip, h));
            List<V2> down = Geo.ProfBank(outRun, h, Math.Min(1.6f, outRun * 0.4f), 4);
            for (int i = down.Count - 2; i >= 0; i--) prof.Add(Q(rr + lip + outRun - down[i].x, down[i].y));
            g.Revolve("craterwall", c, prof, 0, 360, segs, true, true);
            if (coping)
            {
                List<V3> ring = Geo.ArcPts(c, rr + 0.05f, 0, 360, h + 0.04f, 48);
                for (int k = 0; k < 4; k++) g.Rail(Sub(ring, k * 12 + 2, 9), "coping", false);
            }
        }

        /// <summary>The outside of the big crater's wall: banks from the rim deck down to the plain, following the
        /// rounded-rectangle outline (gaps for the bases on the short sides).</summary>
        static void OuterSlope(Geo g, float ox, float oz, float orad, float baseHalf, float h, float run, string slot)
        {
            List<V2> prof = Geo.ProfBank(run, h, 3.0f, 5);
            List<V2> down = new List<V2>();
            foreach (V2 q in prof) down.Add(Q(run - q.x, q.y));
            down.Reverse();
            float cx = ox - orad, cz = oz - orad;
            for (int s = 0; s < 2; s++)
            {
                float sg = s == 0 ? 1 : -1;
                // long sides: the slope starts at the outer edge (z = +-oz) and runs outward
                g.Sweep(slot, null, Q(0, sg * (oz + run)), s == 0 ? 180 : 0, 2 * cx, prof, 0, false, false, false, 6);
                float sx = s == 0 ? -1 : 1;
                for (int k = 0; k < 2; k++)
                {
                    float kz = k == 0 ? 1 : -1;
                    float mid = kz * (cz + baseHalf) / 2, w = cz - baseHalf;
                    g.Sweep(slot, null, Q(sx * (ox + run), mid), s == 0 ? 90 : 270, w, prof, 0, false, false, false, 3);
                }
            }
            V2[] cc = { Q(cx, cz), Q(cx, -cz), Q(-cx, -cz), Q(-cx, cz) };
            float[] a0 = { 0, 90, 180, 270 };
            List<V2> cornerProf = new List<V2>();
            foreach (V2 q in down) cornerProf.Add(Q(orad + q.x, q.y));
            for (int c = 0; c < 4; c++) g.Revolve(slot, cc[c], cornerProf, a0[c], a0[c] + 90, 12, false, false);
        }

        /// <summary>The grey plain to the horizon, a few distant craters and a ring of mountains.</summary>
        static void Surroundings(Geo g)
        {
            g.Prism("plain", null, Geo.Circle(Q(0, 0), 520, 96), -1.5f, -0.04f, false, false);
            g.DecorMode = true;
            Random rng = new Random(77);
            V2[] far = { Q(-120, 95), Q(140, 70), Q(95, -130), Q(-150, -85), Q(30, 190), Q(-40, -200), Q(220, -10), Q(-230, 30) };
            foreach (V2 c in far)
            {
                float r0 = 14 + (float)rng.NextDouble() * 22, h = 3 + (float)rng.NextDouble() * 4;
                List<V2> prof = new List<V2> { Q(r0, -0.03f), Q(r0 + h * 0.9f, h * 0.7f), Q(r0 + h * 1.6f, h), Q(r0 + h * 2.4f, h * 0.85f), Q(r0 + h * 6f, -0.03f) };
                g.Revolve("plain", c, prof, 0, 360, 40, false, true);
            }
            // mountains: a ring of noisy ridges between 300 and 470 m
            const int NA = 160, NR = 7;
            V3[,] pos = new V3[NA + 1, NR]; V3[,] nrm = new V3[NA + 1, NR]; V2[,] uv = new V2[NA + 1, NR];
            float[] ph = new float[6]; for (int i = 0; i < 6; i++) ph[i] = (float)(rng.NextDouble() * 6.28);
            for (int i = 0; i <= NA; i++)
            {
                double a = 2 * Math.PI * (i % NA) / NA;
                float peak = 18 + 26 * (float)(0.5 + 0.5 * Math.Sin(a * 3 + ph[0])) * (float)(0.6 + 0.4 * Math.Sin(a * 7 + ph[1]))
                             + 9 * (float)Math.Sin(a * 17 + ph[2]) + 5 * (float)Math.Sin(a * 41 + ph[3]);
                for (int j = 0; j < NR; j++)
                {
                    float t = j / (float)(NR - 1);
                    float r = 300 + 170 * t;
                    float prof = (float)Math.Sin(Math.PI * Math.Min(1, t * 1.25f)) * (t < 0.8f ? 1 : 1 - (t - 0.8f) * 2);
                    float y = Math.Max(0, peak * prof + 4 * (float)Math.Sin(a * 29 + j + ph[4])) - 1.0f;
                    pos[i, j] = new V3((float)Math.Sin(a) * r, y, (float)Math.Cos(a) * r);
                    nrm[i, j] = new V3((float)-Math.Sin(a) * 0.35f, 1, (float)-Math.Cos(a) * 0.35f).Norm;
                    uv[i, j] = new V2((float)(a * 380), r);
                }
            }
            g.Grid("hills", pos, nrm, uv, false, false);
            g.DecorMode = false;
            // loose boulders on the plain
            for (int i = 0; i < 18; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2; float r = 75 + (float)rng.NextDouble() * 120, s = 1.5f + (float)rng.NextDouble() * 3.5f;
                g.DecorMode = true;
                g.Sphere("boulder", P((float)Math.Sin(a) * r, s * 0.3f, (float)Math.Cos(a) * r), s, 10, 7, false, false, 0.7f, s * 0.22f, 100 + i);
                g.DecorMode = false;
            }
        }

        /// <summary>The star sky (a dome seen from inside, self-lit) and Earth low over the north horizon.</summary>
        static void Sky(Geo g)
        {
            g.DecorMode = true;
            g.Sphere("stars", P(0, -60, 0), 840, 64, 32, true, true);
            V3 dir = new V3(0.22f, 0.27f, 1f).Norm;
            g.Sphere("earth", dir * 610, 62, 48, 24, false, true);
            g.DecorMode = false;
        }

        static void Habitat(Geo g, int side)
        {
            // outside the arena behind the base: a domed module, solar panels, an antenna and the team flag
            string flag = side == 0 ? "flag1" : "flag2";
            g.DecorMode = true;
            g.Sphere("hull", P(-70, 0, 0), 8.5f, 28, 10, false, false, 1f, 0, 0, 0f);
            g.Cylinder("hull", null, P(-70, -0.5f, 0), P(-70, 0.3f, 0), 8.6f, 8.6f, 28);
            g.Cylinder("metal", "hull", P(-61.5f, 2.2f, 0), P(-57.8f, 2.2f, 0), 2.0f, 2.0f, 16);
            foreach (float z in new[] { -17f, 17f })
            {
                g.Cylinder("metal", null, P(-68, -0.2f, z), P(-68, 4.6f, z), 0.25f, 0.25f, 8);
                g.OBox("solar", "metal", Q(-68, z), 5.5f, 3.2f, 90, 4.6f, 4.8f, false);
            }
            g.Cylinder("metal", null, P(-76, 0, -9), P(-76, 11, -9), 0.3f, 0.3f, 8);
            List<V2> dish = new List<V2>();
            for (int i = 0; i <= 8; i++) { float t = i / 8f; dish.Add(Q(3.2f * t, 11 + 1.1f * t * t)); }
            g.BothSides("metal", () => g.Revolve("metal", Q(-76, -9), dish, 0, 360, 24, false, true));   // 1.9.25: and its back
            // 1.9.22: a supply dump beside the module - striped cargo crates, foil-wrapped tanks
            g.Box("crate", "crate", -63, 10, -60, 13, 0, 3, false);
            g.Box("crate", "crate", -63.4f, 13.3f, -60.6f, 16.1f, 0, 2.4f, false);
            g.Box("crate", "crate", -62.5f, 10.5f, -60.5f, 12.5f, 3, 5, false);
            foreach (float z in new[] { -12.5f, -15.5f })
            {
                g.Lathe("silverfoil", P(-62, 0, z), new List<V2> { Q(0, 0), Q(1.1f, 0.15f), Q(1.3f, 0.8f), Q(1.3f, 4.2f), Q(1.1f, 4.85f), Q(0, 5.0f) }, 20);
                g.Torus("metal", P(-62, 1.2f, z), 1.32f, 0.07f, 20, 4);
                g.Torus("metal", P(-62, 3.8f, z), 1.32f, 0.07f, 20, 4);
            }
            g.DecorMode = false;
            // flag on the base corner (inside the arena, on the deck)
            g.Cylinder("metal", "metal", P(-55.2f, 3.0f, 8.2f), P(-55.2f, 11.5f, 8.2f), 0.12f, 0.12f, 8);
            g.Cylinder("metal", null, P(-55.2f, 11.3f, 8.2f), P(-55.2f, 11.3f, 3.2f), 0.06f, 0.06f, 6);
            g.DecorMode = true;
            g.Box(flag, flag, -55.26f, 3.2f, -55.14f, 8.1f, 8.0f, 11.3f, false);
            g.DecorMode = false;
        }

        static void Lander(Geo g, V2 c)
        {
            // descent stage: an octagonal gold-foil box on four splayed legs; ascent stage on top
            g.Prism("hull", "foil", Geo.RegularPoly(c, 2.6f, 8, 22.5f), 1.4f, 3.6f, false);
            for (int i = 0; i < 4; i++)
            {
                V2 d = V2.Dir(45 + i * 90);
                V3 top = new V3(c + d * 2.2f, 2.8f), foot = new V3(c + d * 4.8f, 0.25f);
                g.Beam("metal", top, foot, 0.28f, 0.28f);
                g.Beam("metal", new V3(c + d * 2.3f, 1.5f), new V3(c + d * 4.0f, 0.9f), 0.18f, 0.18f);
                g.Cylinder("metal", "metal", new V3(c + d * 4.8f, 0), new V3(c + d * 4.8f, 0.25f), 0.75f, 0.6f, 12);
            }
            g.Prism("hull", "hull", Geo.RegularPoly(c, 1.9f, 6, 0), 3.6f, 5.6f, false);
            g.Cylinder("metal", null, new V3(c, 5.6f), new V3(c, 7.2f), 0.08f, 0.08f, 6);
            g.Box("foil", "foil", c.x - 1.0f, c.y - 2.2f, c.x + 1.0f, c.y - 1.9f, 4.2f, 5.2f, false);
            // a ladder on the side facing the middle
            V2 ld = V2.Dir(180);
            g.Beam("metal", new V3(c + ld * 2.6f + Q(-0.4f, 0), 2.6f), new V3(c + ld * 4.4f + Q(-0.4f, 0), 0.3f), 0.1f, 0.1f);
            g.Beam("metal", new V3(c + ld * 2.6f + Q(0.4f, 0), 2.6f), new V3(c + ld * 4.4f + Q(0.4f, 0), 0.3f), 0.1f, 0.1f);
        }

        static void Rover(Geo g, V2 c)
        {
            g.Box("hull", "metal", c.x - 1.6f, c.y - 1.0f, c.x + 1.6f, c.y + 1.0f, 0.7f, 1.0f, false);
            foreach (float sx in new[] { -1.25f, 1.25f })
                foreach (float sz in new[] { -1.15f, 1.15f })
                    g.Cylinder("metal", "boulder", new V3(c.x + sx, 0.42f, c.y + sz - 0.18f), new V3(c.x + sx, 0.42f, c.y + sz + 0.18f), 0.42f, 0.42f, 14);
            g.Box("flag1", "metal", c.x - 0.9f, c.y - 0.6f, c.x - 0.2f, c.y + 0.6f, 1.0f, 1.35f, false);
            g.Box("flag2", "metal", c.x + 0.2f, c.y - 0.6f, c.x + 0.9f, c.y + 0.6f, 1.0f, 1.35f, false);
            g.Cylinder("metal", null, new V3(c.x - 1.3f, 1.0f, c.y), new V3(c.x - 1.3f, 2.6f, c.y), 0.05f, 0.05f, 6);
            List<V2> dish = new List<V2>();
            for (int i = 0; i <= 6; i++) { float t = i / 6f; dish.Add(Q(0.7f * t, 2.6f + 0.25f * t * t)); }
            g.BothSides("metal", () => g.Revolve("metal", Q(c.x - 1.3f, c.y), dish, 0, 360, 16, false, true));
        }
    }
}
