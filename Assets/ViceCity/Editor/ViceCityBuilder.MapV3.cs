using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// v0.0.2 bigger map (piece 2): a ring road around three new districts (Downtown, Docks, Suburbs)
// joined to the old beach hotel strip (Beach & Boardwalk), with landmarks (Vice Tower, pier with
// Ferris wheel, Vice Stadium, quay bridge), a real map edge (sea, bay, hills) and working traffic
// lights. Everything here is procedural and rebuilt by ViceCityBuilder.BuildAll; the imported
// city assets (palms, Building01Blue, Bricktown lights/signs/blocks, UNS sea water) are placed on top.
public static partial class ViceCityBuilder
{
    // ---- city ring layout (shared with TrafficRoads / SidewalkGraph at runtime)
    public const float MapXE = -1.525f, MapXW = -262f, MapZN = 626f, MapZS = -486f, MapR = 22f;
    const float RHalf = 9.5f, SWalk = 3.4f, SY = 0.18f;   // road half width, sidewalk width, sidewalk top
    const float MapSlabTop = -0.02f;

    const string MapMeshRoot = MeshRoot + "/MapV3";
    const string ProcTexRel = "Procedural";
    const string SignalPrefabPath = StreetPropPrefabFolder + "/TrafficSignal.prefab";

    // ================================================================ procedural textures
    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }

    static void SavePixels(string name, int w, int h, Color[] px)
    {
        string dir = TexRoot + "/" + ProcTexRel;
        EnsureFolder(dir);
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(dir + "/" + name + ".png", tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static void SaveFn(string name, int w, int h, System.Func<int, int, Color> fn)
    {
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = fn(x, y);
        SavePixels(name, w, h, px);
    }

    static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

    static void GlassTex(string name, int seed, float r, float g, float b, float litChance)
    {
        const int W = 256;
        var alb = new Color[W * W];
        var emi = new Color[W * W];
        for (int y = 0; y < W; y++)
        {
            for (int x = 0; x < W; x++)
            {
                int cx = x / 32, cy = y / 32, lx = x % 32, ly = y % 32;
                Color c;
                Color e = new Color(0f, 0f, 0f, 1f);
                if (lx < 3 || ly < 3)
                {
                    float f = 0.60f + 0.08f * Hash(x, y, seed);
                    c = C(f * 0.96f, f * 0.94f, f * 0.88f);
                }
                else
                {
                    float t = (ly - 3) / 29f;
                    float sh = 0.70f + 0.38f * t;
                    c = C(r * sh, g * sh, b * sh);
                    float n = Hash(cx * 7 + 3, cy * 13 + 5, seed);
                    if (n < litChance)
                    {
                        c = C(1f, 0.80f * (0.72f + 0.3f * Hash(cx, cy, seed + 5)), 0.52f);
                        e = C(1f, 0.70f, 0.36f);
                    }
                    else if (n > 0.86f) c *= 0.74f;
                }
                alb[y * W + x] = c;
                emi[y * W + x] = e;
            }
        }
        SavePixels(name, W, W, alb);
        SavePixels(name + "_E", W, W, emi);
    }

    static void GridTex(string name, int seed, Color wall, Color glass, Color frame, int cols, int rows, float litChance)
    {
        const int W = 256;
        var alb = new Color[W * W];
        var emi = new Color[W * W];
        int cw = W / cols, ch = W / rows;
        for (int y = 0; y < W; y++)
        {
            for (int x = 0; x < W; x++)
            {
                int cx = x / cw, cy = y / ch, lx = x % cw, ly = y % ch;
                float gr = 0.92f + 0.08f * Hash(x, y, seed);
                Color c = new Color(wall.r * gr, wall.g * gr, wall.b * gr, 1f);
                Color e = new Color(0f, 0f, 0f, 1f);
                int wx = cw / 5, wy = ch / 5;
                bool inWin = lx > wx && lx < cw - wx - 1 && ly > wy && ly < ch - wy - 1;
                if (inWin)
                {
                    float n = Hash(cx * 5 + 1, cy * 11 + 2, seed);
                    if (n < litChance) { c = C(1f, 0.76f, 0.46f); e = C(0.9f, 0.62f, 0.32f); }
                    else { c = glass * (0.85f + 0.3f * (ly / (float)ch)); }
                }
                else if (lx == wx || lx == cw - wx - 1 || ly == wy || ly == ch - wy - 1)
                {
                    c = frame;
                }
                alb[y * W + x] = c;
                emi[y * W + x] = e;
            }
        }
        SavePixels(name, W, W, alb);
        SavePixels(name + "_E", W, W, emi);
    }

    static void RibbedTex(string name, int seed, float dark, float light, float period, int seamEvery)
    {
        const int W = 256;
        SaveFn(name, W, W, (x, y) =>
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 2f / period);
            float v = Mathf.Lerp(dark, light, wave) + 0.04f * (Hash(x, y, seed) - 0.5f);
            if (seamEvery > 0 && y % seamEvery < 2) v *= 0.72f;
            return C(v, v, v);
        });
    }

    static void BuildProcLabels()
    {
        // 5x7 pixel font for the district and landmark signs
        var font = new Dictionary<char, string[]>
        {
            { 'A', new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
            { 'B', new[] { "####.", "#...#", "#...#", "####.", "#...#", "#...#", "####." } },
            { 'C', new[] { ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." } },
            { 'D', new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." } },
            { 'E', new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" } },
            { 'H', new[] { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
            { 'I', new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "#####" } },
            { 'K', new[] { "#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#" } },
            { 'L', new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" } },
            { 'M', new[] { "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" } },
            { 'N', new[] { "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" } },
            { 'O', new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'P', new[] { "####.", "#...#", "#...#", "####.", "#....", "#....", "#...." } },
            { 'R', new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" } },
            { 'S', new[] { ".####", "#....", "#....", ".###.", "....#", "....#", "####." } },
            { 'T', new[] { "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." } },
            { 'U', new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'V', new[] { "#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.." } },
            { 'W', new[] { "#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#" } },
            { 'Y', new[] { "#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.." } },
        };
        foreach (var kv in new (string text, string name)[] { ("PIER", "Label_Pier"), ("VICE STADIUM", "Label_Stadium"), ("VICE TOWER", "Label_Tower"), ("DOCKS", "Label_Docks"), ("DOWNTOWN", "Label_Downtown"), ("SUBURBS", "Label_Suburbs") })
        {
            string text = kv.text;
            int scale = 8, cw = 6, w = text.Length * cw * scale, h = 8 * scale;
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int ci = x / (cw * scale), lx = (x % (cw * scale)) / scale, ly = 7 - (y / scale);
                    // Retro sign look: bright amber board with dark letters, so it reads without emission.
                    Color c = C(1f, 0.80f, 0.36f);
                    bool border = x < 4 || y < 4 || x >= w - 4 || y >= h - 4;
                    if (border) c = C(0.16f, 0.10f, 0.08f);
                    else if (ci < text.Length && lx < 5 && ly < 7 && font.TryGetValue(text[ci], out string[] g) && g[ly][lx] == '#')
                        c = C(0.08f, 0.06f, 0.16f);
                    px[y * w + x] = c;
                }
            }
            SavePixels(kv.name, w, h, px);
        }
    }

    static void BuildProceduralTextures()
    {
        string dir = TexRoot + "/" + ProcTexRel;
        EnsureFolder(dir);
        Directory.CreateDirectory(dir);
        // glass curtain walls (albedo + lit-window emission)
        GlassTex("P_Glass_Blue", 11, 0.22f, 0.36f, 0.52f, 0.24f);
        GlassTex("P_Glass_Teal", 23, 0.16f, 0.44f, 0.46f, 0.22f);
        GlassTex("P_Glass_Dark", 37, 0.14f, 0.18f, 0.26f, 0.30f);
        GlassTex("P_Glass_Slate", 41, 0.32f, 0.30f, 0.44f, 0.20f);
        // offices and brick with punched windows
        GridTex("P_Office_Cream", 51, C(0.86f, 0.80f, 0.68f), C(0.14f, 0.20f, 0.28f), C(0.94f, 0.90f, 0.82f), 6, 6, 0.22f);
        GridTex("P_Office_Coral", 53, C(0.88f, 0.50f, 0.40f), C(0.12f, 0.18f, 0.26f), C(0.96f, 0.88f, 0.78f), 6, 6, 0.22f);
        GridTex("P_Brick", 59, C(0.58f, 0.27f, 0.20f), C(0.12f, 0.16f, 0.22f), C(0.90f, 0.84f, 0.74f), 6, 6, 0.26f);
        // concrete panels
        SaveFn("P_ConcretePanel", 256, 256, (x, y) =>
        {
            float v = 0.66f + 0.06f * (Hash(x / 2, y / 2, 3) - 0.5f);
            if (x % 64 < 2 || y % 64 < 2) v *= 0.78f;
            return C(v, v * 0.98f, v * 0.94f);
        });
        // tintable ribs: corrugated metal, containers, deck wood, siding
        RibbedTex("P_Corrugated", 5, 0.62f, 0.88f, 12.56f, 64);
        RibbedTex("P_Container", 7, 0.58f, 0.86f, 19f, 32);
        SaveFn("P_Siding", 256, 256, (x, y) =>
        {
            float board = 0.88f + 0.07f * Hash(0, y / 21, 9);
            if (y % 21 < 2) board *= 0.66f;
            board += 0.03f * (Hash(x, y, 13) - 0.5f);
            return C(board, board, board);
        });
        SaveFn("P_DeckWood", 256, 256, (x, y) =>
        {
            float plank = 0.72f + 0.16f * Hash(0, y / 22, 17);
            float grain = 0.06f * Mathf.Sin(x * 0.35f + Hash(0, y / 22, 19) * 9f);
            float v = plank + grain;
            if (y % 22 < 2) v *= 0.55f;
            return C(v * 0.82f, v * 0.62f, v * 0.44f);
        });
        // roofs
        SaveFn("P_RoofTile", 256, 256, (x, y) =>
        {
            int row = y / 20, off = (row % 2) * 16;
            float wave = 0.5f + 0.5f * Mathf.Sin((x + off) * Mathf.PI * 2f / 32f);
            float v = 0.62f + 0.28f * wave;
            if (y % 20 < 3) v *= 0.62f;
            return C(0.82f * v, 0.42f * v, 0.28f * v);
        });
        SaveFn("P_RoofShingle", 256, 256, (x, y) =>
        {
            int row = y / 16, off = (row % 2) * 12;
            float v = 0.50f + 0.26f * Hash((x + off) / 24, row, 29) + 0.05f * (Hash(x, y, 31) - 0.5f);
            if (y % 16 < 2) v *= 0.6f;
            return C(v * 0.86f, v * 0.86f, v * 0.92f);
        });
        // grass, park field, paving, yard asphalt, stadium seats, hills
        SaveFn("P_Grass", 256, 256, (x, y) =>
        {
            float n = 0.55f * Hash(x / 3, y / 3, 33) + 0.45f * Hash(x / 11, y / 11, 35);
            return C(0.20f + 0.14f * n, 0.42f + 0.18f * n, 0.15f + 0.08f * n);
        });
        SaveFn("P_Field", 256, 256, (x, y) =>
        {
            float stripe = ((x / 32) % 2 == 0) ? 1.0f : 0.86f;
            float n = 0.9f + 0.12f * Hash(x / 4, y / 4, 37);
            return C(0.18f * stripe * n, 0.52f * stripe * n, 0.20f * stripe * n);
        });
        SaveFn("P_Paving", 256, 256, (x, y) =>
        {
            float v = 0.66f + 0.07f * Hash(x / 2, y / 2, 43);
            if (x % 32 < 2 || y % 32 < 2) v *= 0.80f;
            return C(v, v * 0.96f, v * 0.88f);
        });
        SaveFn("P_Yard", 256, 256, (x, y) =>
        {
            float v = 0.24f + 0.08f * Hash(x, y, 47) + 0.04f * Hash(x / 7, y / 7, 49);
            return C(v, v, v * 1.04f);
        });
        SaveFn("P_StadiumSeats", 256, 256, (x, y) =>
        {
            float row = y / 14f;
            int band = ((int)(row / 3f)) % 3;
            Color c = band == 0 ? C(0.16f, 0.52f, 0.56f) : band == 1 ? C(0.86f, 0.84f, 0.78f) : C(0.86f, 0.40f, 0.30f);
            float v = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(y * Mathf.PI / 14f));
            if (y % 14 < 2) v *= 0.5f;
            return C(c.r * v, c.g * v, c.b * v);
        });
        SaveFn("P_Hills", 256, 256, (x, y) =>
        {
            float n = 0.5f * Hash(x / 5, y / 5, 53) + 0.5f * Hash(x / 17, y / 17, 57);
            float streak = 0.5f + 0.5f * Mathf.Sin(x * 0.09f + Hash(x / 9, 0, 59) * 6f);
            return C(0.20f + 0.14f * n, 0.34f + 0.16f * n + 0.05f * streak, 0.14f + 0.08f * n);
        });
        BuildProcLabels();
        BuildInteriorTextures();
        AssetDatabase.Refresh();
        Debug.Log("[ViceCity] procedural map textures written");
    }

    // ================================================================ map materials
    static void BuildMapMaterials()
    {
        string E = "Environment";
        // downtown glass towers (albedo + lit-window emission)
        MakeLit("MI_Tower_Blue", E, Color.white, 0.40f, 0.82f, baseTex: "Procedural/P_Glass_Blue", emissionTex: "Procedural/P_Glass_Blue_E", emissionColor: Color.white * 1.5f);
        MakeLit("MI_Tower_Teal", E, Color.white, 0.40f, 0.82f, baseTex: "Procedural/P_Glass_Teal", emissionTex: "Procedural/P_Glass_Teal_E", emissionColor: Color.white * 1.5f);
        MakeLit("MI_Tower_Dark", E, Color.white, 0.45f, 0.84f, baseTex: "Procedural/P_Glass_Dark", emissionTex: "Procedural/P_Glass_Dark_E", emissionColor: Color.white * 1.6f);
        MakeLit("MI_Tower_Slate", E, Color.white, 0.40f, 0.80f, baseTex: "Procedural/P_Glass_Slate", emissionTex: "Procedural/P_Glass_Slate_E", emissionColor: Color.white * 1.5f);
        MakeLit("MI_Office_Cream", E, Color.white, 0.10f, 0.40f, baseTex: "Procedural/P_Office_Cream", emissionTex: "Procedural/P_Office_Cream_E", emissionColor: Color.white * 1.1f);
        MakeLit("MI_Office_Coral", E, Color.white, 0.10f, 0.40f, baseTex: "Procedural/P_Office_Coral", emissionTex: "Procedural/P_Office_Coral_E", emissionColor: Color.white * 1.1f);
        MakeLit("MI_Brick", E, Color.white, 0.05f, 0.25f, baseTex: "Procedural/P_Brick", emissionTex: "Procedural/P_Brick_E", emissionColor: Color.white * 1.1f);
        MakeLit("MI_ConcretePanel", E, Color.white, 0.05f, 0.28f, baseTex: "Procedural/P_ConcretePanel");
        // tinted ribbed materials
        MakeLit("MI_Shed_Coral", E, Lin(232, 122, 96), 0.20f, 0.35f, baseTex: "Procedural/P_Corrugated");
        MakeLit("MI_Shed_Teal", E, Lin(96, 168, 172), 0.20f, 0.35f, baseTex: "Procedural/P_Corrugated");
        MakeLit("MI_Shed_Blue", E, Lin(108, 142, 190), 0.20f, 0.35f, baseTex: "Procedural/P_Corrugated");
        MakeLit("MI_Shed_Steel", E, Lin(196, 194, 188), 0.45f, 0.42f, baseTex: "Procedural/P_Corrugated");
        MakeLit("MI_Crane_Orange", E, Lin(236, 128, 44), 0.25f, 0.40f, baseTex: "Procedural/P_Container");
        MakeLit("MI_Stadium_Coral", E, Lin(230, 108, 88), 0.15f, 0.35f, baseTex: "Procedural/P_Container");
        MakeLit("MI_Stadium_Teal", E, Lin(64, 160, 170), 0.15f, 0.35f, baseTex: "Procedural/P_Container");
        MakeLit("MI_MetalRoof", E, Lin(168, 170, 176), 0.55f, 0.50f, baseTex: "Procedural/P_Corrugated");
        var containers = new (string n, int r, int g, int b)[]
        {
            ("Orange", 232, 110, 48), ("Teal", 40, 150, 156), ("Blue", 52, 86, 170), ("Red", 190, 54, 46),
            ("Yellow", 236, 186, 62), ("Green", 70, 140, 78), ("White", 224, 220, 210), ("Maroon", 132, 52, 62)
        };
        foreach (var ct in containers) MakeLit("MI_Container_" + ct.n, E, Lin(ct.r, ct.g, ct.b), 0.25f, 0.38f, baseTex: "Procedural/P_Container");
        var siding = new (string n, int r, int g, int b)[]
        {
            ("White", 240, 236, 224), ("Aqua", 152, 214, 210), ("Peach", 246, 190, 152), ("Lemon", 242, 220, 140),
            ("Lavender", 196, 180, 220), ("Mint", 170, 218, 176), ("Coral", 240, 150, 130), ("Sky", 170, 198, 232)
        };
        foreach (var sd in siding) MakeLit("MI_Siding_" + sd.n, E, Lin(sd.r, sd.g, sd.b), 0f, 0.32f, baseTex: "Procedural/P_Siding");
        MakeLit("MI_Trim_White", E, Lin(244, 240, 230), 0f, 0.35f);
        MakeLit("MI_Roof_Terracotta", E, Color.white, 0f, 0.22f, baseTex: "Procedural/P_RoofTile");
        MakeLit("MI_Roof_Slate", E, Color.white, 0f, 0.25f, baseTex: "Procedural/P_RoofShingle");
        MakeLit("MI_Grass", E, Color.white, 0f, 0.10f, baseTex: "Procedural/P_Grass");
        MakeLit("MI_Field", E, Color.white, 0f, 0.12f, baseTex: "Procedural/P_Field");
        MakeLit("MI_Paving", E, Color.white, 0f, 0.22f, baseTex: "Procedural/P_Paving");
        MakeLit("MI_Yard", E, Color.white, 0f, 0.20f, baseTex: "Procedural/P_Yard");
        MakeLit("MI_StadiumSeats", E, Color.white, 0f, 0.30f, baseTex: "Procedural/P_StadiumSeats");
        MakeLit("MI_Hills", E, Color.white, 0f, 0.08f, baseTex: "Procedural/P_Hills");
        MakeLit("MI_DeckWood", E, Color.white, 0f, 0.25f, baseTex: "Procedural/P_DeckWood");
        MakeLit("MI_Hedge", E, Lin(66, 128, 56), 0f, 0.12f, baseTex: "Procedural/P_Grass");
        MakeLit("MI_TreeLeaf", E, Lin(92, 158, 68), 0f, 0.10f, baseTex: "Procedural/P_Grass");
        MakeLit("MI_House_Door", E, Lin(92, 58, 38), 0f, 0.40f);
        MakeLit("MI_House_Window", E, Lin(28, 46, 66), 0.45f, 0.86f);
        // labels: amber boards with dark letters; a gentle emission makes them glow at dusk
        foreach (string ln in new[] { "Pier", "Stadium", "Tower", "Docks", "Downtown", "Suburbs" })
            MakeLit("MI_Label_" + ln, E, Color.white, 0f, 0.2f, baseTex: "Procedural/Label_" + ln, emissionTex: "Procedural/Label_" + ln, emissionColor: Color.white * 0.85f);
        // floodlights and signal lamps
        MakeLit("MI_Emit_Flood", E, Lin(255, 248, 226) * 0.1f, 0f, 0.5f, emissionColor: Lin(255, 246, 218) * 5.0f);
        MakeLit("MI_Emit_White", E, Lin(255, 252, 240) * 0.1f, 0f, 0.5f, emissionColor: Lin(255, 248, 232) * 4.0f);
        MakeLit("MI_LampPost", E, Lin(34, 38, 42), 0.55f, 0.55f);
        MakeLit("MI_Lamp_Red", E, Lin(255, 40, 30) * 0.15f, 0f, 0.5f, emissionColor: Lin(255, 40, 30) * 0.05f);
        MakeLit("MI_Lamp_Amber", E, Lin(255, 170, 30) * 0.15f, 0f, 0.5f, emissionColor: Lin(255, 170, 30) * 0.05f);
        MakeLit("MI_Lamp_Green", E, Lin(40, 255, 120) * 0.15f, 0f, 0.5f, emissionColor: Lin(40, 255, 120) * 0.05f);
        // v0.0.4 enterable buildings: interior floors, walls, lights and shop signs
        BuildInteriorMaterials();
    }

    // ================================================================ geometry helpers
    class Bag
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
    }

    class Chunk
    {
        public string name;
        public readonly Dictionary<string, Bag> bags = new Dictionary<string, Bag>();
        public Bag B(string mat)
        {
            Bag b;
            if (!bags.TryGetValue(mat, out b)) { b = new Bag(); bags[mat] = b; }
            return b;
        }
    }

    static Chunk NewChunk(string name) { return new Chunk { name = name }; }

    /// <summary>p0..p3 clockwise seen from outside; p0->p1 is horizontal (u), p0->p3 is vertical (v).</summary>
    static void Face(Chunk c, string mat, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float uTile, float vTile)
    {
        Bag b = c.B(mat);
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
        if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(p2 - p0, p3 - p0);
        n.Normalize();
        float u = Vector3.Distance(p0, p1) / uTile, v = Vector3.Distance(p0, p3) / vTile;
        int i = b.v.Count;
        b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.v.Add(p3);
        b.n.Add(n); b.n.Add(n); b.n.Add(n); b.n.Add(n);
        b.uv.Add(new Vector2(0f, 0f)); b.uv.Add(new Vector2(u, 0f)); b.uv.Add(new Vector2(u, v)); b.uv.Add(new Vector2(0f, v));
        b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2);
        b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3);
    }

    /// <summary>Face with explicit UV 0..1 (for label panels).</summary>
    static void Face01(Chunk c, string mat, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        Bag b = c.B(mat);
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
        int i = b.v.Count;
        b.v.Add(p0); b.v.Add(p1); b.v.Add(p2); b.v.Add(p3);
        b.n.Add(n); b.n.Add(n); b.n.Add(n); b.n.Add(n);
        b.uv.Add(new Vector2(0f, 0f)); b.uv.Add(new Vector2(1f, 0f)); b.uv.Add(new Vector2(1f, 1f)); b.uv.Add(new Vector2(0f, 1f));
        b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2);
        b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3);
    }

    /// <summary>Generic box from a centre, three unit axes and half sizes. faceMask bits: 1 +X, 2 -X, 4 +Z, 8 -Z, 16 +Y, 32 -Y.</summary>
    static void BoxFrame(Chunk c, string mat, Vector3 o, Vector3 ax, Vector3 ay, Vector3 az, float hx, float hy, float hz,
        float uTile, float vTile, string topMat, string bottomMat, int mask)
    {
        System.Func<float, float, float, Vector3> P = (x, y, z) => o + ax * (x * hx) + ay * (y * hy) + az * (z * hz);
        if ((mask & 1) != 0) Face(c, mat, P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), uTile, vTile);
        if ((mask & 2) != 0) Face(c, mat, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), uTile, vTile);
        if ((mask & 4) != 0) Face(c, mat, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), uTile, vTile);
        if ((mask & 8) != 0) Face(c, mat, P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), uTile, vTile);
        if ((mask & 16) != 0) Face(c, topMat ?? mat, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), uTile, vTile);
        if ((mask & 32) != 0) Face(c, bottomMat ?? mat, P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), uTile, vTile);
    }

    static void Box(Chunk c, string mat, float cx, float cy, float cz, float sx, float sy, float sz,
        float uTile = 8f, float vTile = 8f, float yawDeg = 0f, string topMat = null, int mask = 63)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        BoxFrame(c, mat, new Vector3(cx, cy, cz), q * Vector3.right, Vector3.up, q * Vector3.forward,
            sx * 0.5f, sy * 0.5f, sz * 0.5f, uTile, vTile, topMat, null, mask);
    }

    /// <summary>Axis-aligned box from its extents (x0..x1, y0..y1, z0..z1).</summary>
    static void BoxE(Chunk c, string mat, float x0, float x1, float y0, float y1, float z0, float z1,
        float uTile = 8f, float vTile = 8f, string topMat = null, int mask = 63)
    {
        Box(c, mat, (x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f, Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0), uTile, vTile, 0f, topMat, mask);
    }

    static void Beam(Chunk c, string mat, Vector3 a, Vector3 b, float w, float h, float uTile = 2f, float vTile = 2f)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.01f) return;
        Vector3 fwd = d / len;
        Vector3 upRef = Mathf.Abs(fwd.y) > 0.95f ? Vector3.forward : Vector3.up;
        Vector3 right = Vector3.Cross(upRef, fwd).normalized;
        Vector3 up = Vector3.Cross(fwd, right).normalized;
        BoxFrame(c, mat, (a + b) * 0.5f, right, up, fwd, w * 0.5f, h * 0.5f, len * 0.5f, uTile, vTile, null, null, 63);
    }

    static void Cyl(Chunk c, string mat, float cx, float cz, float y0, float y1, float r0, float r1, int sides, float uTile = 4f, float vTile = 4f, bool cap = true)
    {
        Bag b = c.B(mat);
        float da = Mathf.PI * 2f / sides;
        if (cap)
        {
            Vector3 cc = new Vector3(cx, y1, cz);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * da, a1 = (i + 1) * da;
                Vector3 p0 = cc, p1 = new Vector3(cx + Mathf.Cos(a1) * r1, y1, cz + Mathf.Sin(a1) * r1), p2 = new Vector3(cx + Mathf.Cos(a0) * r1, y1, cz + Mathf.Sin(a0) * r1);
                int idx = b.v.Count;
                b.v.Add(p0); b.v.Add(p1); b.v.Add(p2);
                b.n.Add(Vector3.up); b.n.Add(Vector3.up); b.n.Add(Vector3.up);
                b.uv.Add(new Vector2(0.5f, 0.5f));
                b.uv.Add(new Vector2(p1.x / uTile, p1.z / vTile)); b.uv.Add(new Vector2(p2.x / uTile, p2.z / vTile));
                b.t.Add(idx); b.t.Add(idx + 1); b.t.Add(idx + 2);
            }
        }
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * da, a1 = (i + 1) * da;
            Vector3 p0 = new Vector3(cx + Mathf.Cos(a1) * r0, y0, cz + Mathf.Sin(a1) * r0);
            Vector3 p1 = new Vector3(cx + Mathf.Cos(a0) * r0, y0, cz + Mathf.Sin(a0) * r0);
            Vector3 p2 = new Vector3(cx + Mathf.Cos(a0) * r1, y1, cz + Mathf.Sin(a0) * r1);
            Vector3 p3 = new Vector3(cx + Mathf.Cos(a1) * r1, y1, cz + Mathf.Sin(a1) * r1);
            Face(c, mat, p0, p1, p2, p3, uTile, vTile);
        }
    }

    /// <summary>Low-poly ellipsoid (tree canopies, bushes).</summary>
    static void Blob(Chunk c, string mat, float cx, float cy, float cz, float rx, float ry, float rz, int seg = 8, int rings = 4)
    {
        Bag b = c.B(mat);
        int baseIdx = b.v.Count;
        for (int j = 0; j <= rings; j++)
        {
            float lat = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, j / (float)rings);
            float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
            for (int i = 0; i <= seg; i++)
            {
                float lon = i * Mathf.PI * 2f / seg;
                Vector3 p = new Vector3(cx + Mathf.Cos(lon) * cl * rx, cy + sl * ry, cz + Mathf.Sin(lon) * cl * rz);
                Vector3 nn = new Vector3(Mathf.Cos(lon) * cl / rx, sl / ry, Mathf.Sin(lon) * cl / rz).normalized;
                b.v.Add(p); b.n.Add(nn);
                b.uv.Add(new Vector2(i / (float)seg * 2f, j / (float)rings * 2f));
            }
        }
        int row = seg + 1;
        for (int j = 0; j < rings; j++)
        {
            for (int i = 0; i < seg; i++)
            {
                int a = baseIdx + j * row + i, bb = a + 1, cc = a + row, dd = cc + 1;
                b.t.Add(a); b.t.Add(dd); b.t.Add(bb);
                b.t.Add(a); b.t.Add(cc); b.t.Add(dd);
            }
        }
    }

    static void TopQuad(Chunk c, string mat, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float uTile, float vTile)
    {
        // ensure +Y facing winding, u along the longer horizontal edge
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
        if (n.y < 0f) Face(c, mat, p0, p3, p2, p1, uTile, vTile);
        else Face(c, mat, p0, p1, p2, p3, uTile, vTile);
    }

    /// <summary>Triangle with normal = cross(b-a, d-a).</summary>
    static void Tri(Chunk c, string mat, Vector3 a, Vector3 b, Vector3 d, float uTile = 4f, float vTile = 4f)
    {
        Bag bg = c.B(mat);
        Vector3 n = Vector3.Cross(b - a, d - a).normalized;
        int i = bg.v.Count;
        bg.v.Add(a); bg.v.Add(b); bg.v.Add(d);
        bg.n.Add(n); bg.n.Add(n); bg.n.Add(n);
        bg.uv.Add(new Vector2(0f, 0f));
        bg.uv.Add(new Vector2(Vector3.Distance(a, b) / uTile, 0f));
        bg.uv.Add(new Vector2(0f, Vector3.Distance(a, d) / vTile));
        bg.t.Add(i); bg.t.Add(i + 1); bg.t.Add(i + 2);
    }

    static void TriOut(Chunk c, string mat, Vector3 a, Vector3 b, Vector3 d, Vector3 outward, float uTile = 4f, float vTile = 4f)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0f) Tri(c, mat, a, d, b, uTile, vTile);
        else Tri(c, mat, a, b, d, uTile, vTile);
    }

    /// <summary>Text panel facing along normal; text reads left to right when seen from the normal side.</summary>
    static void LabelQuad(Chunk c, string mat, Vector3 center, Vector3 normal, float width, float height)
    {
        Vector3 N = normal.normalized;
        Vector3 U = Vector3.up;
        Vector3 R = Vector3.Cross(N, U);
        Vector3 bl = center - R * (width * 0.5f) - U * (height * 0.5f);
        Vector3 br = center + R * (width * 0.5f) - U * (height * 0.5f);
        Vector3 tr = center + R * (width * 0.5f) + U * (height * 0.5f);
        Vector3 tl = center - R * (width * 0.5f) + U * (height * 0.5f);
        Bag b = c.B(mat);
        int i = b.v.Count;
        b.v.Add(bl); b.v.Add(tl); b.v.Add(tr); b.v.Add(br);
        b.n.Add(N); b.n.Add(N); b.n.Add(N); b.n.Add(N);
        b.uv.Add(new Vector2(0f, 0f)); b.uv.Add(new Vector2(0f, 1f)); b.uv.Add(new Vector2(1f, 1f)); b.uv.Add(new Vector2(1f, 0f));
        b.t.Add(i); b.t.Add(i + 1); b.t.Add(i + 2);
        b.t.Add(i); b.t.Add(i + 2); b.t.Add(i + 3);
    }

    /// <summary>Pitched roof with two slopes and two gable ends. ridgeAlongZ: ridge runs along local Z.</summary>
    static void GableRoofLocal(Chunk c, string matRoof, string matWall, Vector3 origin, Vector3 ax, Vector3 az,
        float hx, float hz, float wallTop, float peak, bool ridgeAlongZ, float overhang = 0.45f, float uTile = 3f, float vTile = 3f)
    {
        System.Func<float, float, float, Vector3> P = (x, y, z) => origin + ax * x + Vector3.up * y + az * z;
        float o = overhang;
        if (ridgeAlongZ)
        {
            float xm = (hx + hz) * 0.5f;   // unused, ridge sits at local x = 0
            TopQuad(c, matRoof, P(-hx - o, wallTop, -hz - o), P(0f, peak, -hz - o), P(0f, peak, hz + o), P(-hx - o, wallTop, hz + o), uTile, vTile);
            TopQuad(c, matRoof, P(hx + o, wallTop, -hz - o), P(hx + o, wallTop, hz + o), P(0f, peak, hz + o), P(0f, peak, -hz - o), uTile, vTile);
            TriOut(c, matWall, P(-hx, wallTop, hz), P(hx, wallTop, hz), P(0f, peak, hz), az, uTile, vTile);
            TriOut(c, matWall, P(-hx, wallTop, -hz), P(hx, wallTop, -hz), P(0f, peak, -hz), -az, uTile, vTile);
        }
        else
        {
            TopQuad(c, matRoof, P(-hx - o, wallTop, hz + o), P(hx + o, wallTop, hz + o), P(hx + o, peak, 0f), P(-hx - o, peak, 0f), uTile, vTile);
            TopQuad(c, matRoof, P(-hx - o, wallTop, -hz - o), P(-hx - o, peak, 0f), P(hx + o, peak, 0f), P(hx + o, wallTop, -hz - o), uTile, vTile);
            TriOut(c, matWall, P(hx, wallTop, -hz), P(hx, wallTop, hz), P(hx, peak, 0f), ax, uTile, vTile);
            TriOut(c, matWall, P(-hx, wallTop, -hz), P(-hx, wallTop, hz), P(-hx, peak, 0f), -ax, uTile, vTile);
        }
    }

    static GameObject PlacePalm(Transform parent, string label, float x, float y, float z, float yaw, float scale)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PalmPrefabPath);
        if (prefab == null) return null;
        var go = PlacePrefab(prefab, parent, label, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale, scale));
        foreach (MeshCollider mc in go.GetComponentsInChildren<MeshCollider>(true))
            if (!mc.gameObject.name.EndsWith("LOD0")) mc.enabled = false;
        return go;
    }

    static GameObject PlaceBuilding(Transform parent, string label, float x, float y, float z, float yaw, float sx, float sy, float sz)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingPrefabPath);
        if (prefab == null) return null;
        var go = PlacePrefab(prefab, parent, label, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), new Vector3(sx, sy, sz));
        return go;
    }

    static void FaceX(Chunk c, string mat, float x, float z0, float z1, float y0, float y1, bool positiveX, float uTile, float vTile)
    {
        if (positiveX) Face(c, mat, new Vector3(x, y0, z1), new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), uTile, vTile);
        else Face(c, mat, new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), uTile, vTile);
    }

    static void FaceZ(Chunk c, string mat, float z, float x0, float x1, float y0, float y1, bool positiveZ, float uTile, float vTile)
    {
        if (positiveZ) Face(c, mat, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), uTile, vTile);
        else Face(c, mat, new Vector3(x1, y0, z), new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), uTile, vTile);
    }

    /// <summary>Ground slab with top and four skirt walls (map edges, quays, sea walls).</summary>
    static void Slab(Chunk c, string topMat, float x0, float x1, float z0, float z1, float topY, float bottomY, float uTile, float vTile, string skirtMat = "MI_ConcretePanel")
    {
        TopQuad(c, topMat, new Vector3(x0, topY, z0), new Vector3(x1, topY, z0), new Vector3(x1, topY, z1), new Vector3(x0, topY, z1), uTile, vTile);
        FaceX(c, skirtMat, x1, z0, z1, bottomY, topY, true, 6f, 6f);
        FaceX(c, skirtMat, x0, z0, z1, bottomY, topY, false, 6f, 6f);
        FaceZ(c, skirtMat, z1, x0, x1, bottomY, topY, true, 6f, 6f);
        FaceZ(c, skirtMat, z0, x0, x1, bottomY, topY, false, 6f, 6f);
    }

    static List<Vector2> LinePts(float x0, float z0, float x1, float z1, float step = 2f)
    {
        var pts = new List<Vector2>();
        float dx = x1 - x0, dz = z1 - z0;
        float len = Mathf.Sqrt(dx * dx + dz * dz);
        int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
        for (int i = 0; i <= n; i++) pts.Add(new Vector2(x0 + dx * i / n, z0 + dz * i / n));
        return pts;
    }

    static List<Vector2> ArcPts(float cx, float cz, float r, float a0Deg, float a1Deg, float stepDeg = 4f)
    {
        var pts = new List<Vector2>();
        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(a1Deg - a0Deg) / stepDeg));
        for (int i = 0; i <= n; i++)
        {
            float a = Mathf.Lerp(a0Deg, a1Deg, i / (float)n) * Mathf.Deg2Rad;
            pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r));
        }
        return pts;
    }

    static Vector2 RightOf(Vector2 dir) { return new Vector2(dir.y, -dir.x); }

    /// <summary>Horizontal ribbon between two lateral offsets from a polyline (offsets: + = right of travel).</summary>
    static void RibbonTop(Chunk c, string mat, List<Vector2> pts, float offA, float offB, float y, float uTile, float vTile)
    {
        float vAcc = 0f;
        for (int i = 0; i + 1 < pts.Count; i++)
        {
            Vector2 a = pts[i], b = pts[i + 1];
            float segLen = Vector2.Distance(a, b);
            Vector2 dir = (b - a) / Mathf.Max(segLen, 0.0001f);
            Vector2 r = RightOf(dir);
            Vector3 p0 = new Vector3(a.x + r.x * offA, y, a.y + r.y * offA);
            Vector3 p1 = new Vector3(a.x + r.x * offB, y, a.y + r.y * offB);
            Vector3 p2 = new Vector3(b.x + r.x * offB, y, b.y + r.y * offB);
            Vector3 p3 = new Vector3(b.x + r.x * offA, y, b.y + r.y * offA);
            TopQuad(c, mat, p0, p1, p2, p3, uTile, vTile);
            vAcc += segLen;
        }
    }

    /// <summary>Curved dashed / solid line along a polyline at a lateral offset.</summary>
    static void LineStrips(Chunk c, string mat, List<Vector2> pts, float off, float width, float dash, float gap, float y)
    {
        float total = 0f;
        var cum = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++) { total += Vector2.Distance(pts[i - 1], pts[i]); cum[i] = total; }
        System.Func<float, Vector2> at = s =>
        {
            for (int i = 1; i < pts.Count; i++)
            {
                if (s <= cum[i] || i == pts.Count - 1)
                {
                    float seg = Mathf.Max(cum[i] - cum[i - 1], 0.0001f);
                    return Vector2.Lerp(pts[i - 1], pts[i], Mathf.Clamp01((s - cum[i - 1]) / seg));
                }
            }
            return pts[pts.Count - 1];
        };
        System.Func<float, Vector2> dirAt = s =>
        {
            for (int i = 1; i < pts.Count; i++)
            {
                if (s <= cum[i] || i == pts.Count - 1)
                {
                    Vector2 dd = pts[i] - pts[i - 1];
                    return dd.sqrMagnitude > 0.000001f ? dd.normalized : Vector2.up;
                }
            }
            return Vector2.up;
        };
        float step = dash + gap;
        for (float s = 0f; s < total - 0.05f; s += step)
        {
            float e = Mathf.Min(s + dash, total);
            const int sub = 6;
            for (int k = 0; k < sub; k++)
            {
                float s0 = Mathf.Lerp(s, e, k / (float)sub), s1 = Mathf.Lerp(s, e, (k + 1) / (float)sub);
                Vector2 a = at(s0), b = at(s1), ra = RightOf(dirAt(s0)), rb = RightOf(dirAt(s1));
                float hw = width * 0.5f;
                TopQuad(c, mat, new Vector3(a.x + ra.x * (off - hw), y, a.y + ra.y * (off - hw)),
                    new Vector3(a.x + ra.x * (off + hw), y, a.y + ra.y * (off + hw)),
                    new Vector3(b.x + rb.x * (off + hw), y, b.y + rb.y * (off + hw)),
                    new Vector3(b.x + rb.x * (off - hw), y, b.y + rb.y * (off - hw)), 4f, 4f);
            }
        }
    }

    // ================================================================ roads
    /// <summary>Straight road along Z (constant x): asphalt, paint, then sidewalk runs on each side.</summary>
    static void RoadZ(Chunk c, float x, float z0, float z1, bool paint = true)
    {
        var pts = LinePts(x, z0, x, z1, 2f);
        RibbonTop(c, "M_Asphalt", pts, -RHalf, RHalf, 0f, 8f, 8f);
        Paint(c, pts, paint);
    }

    static void RoadX(Chunk c, float z, float x0, float x1, bool paint = true)
    {
        var pts = LinePts(x0, z, x1, z, 2f);
        RibbonTop(c, "M_Asphalt", pts, -RHalf, RHalf, 0f, 8f, 8f);
        Paint(c, pts, paint);
    }

    static void Paint(Chunk c, List<Vector2> pts, bool full = true, float half = RHalf, bool centre = true)
    {
        if (centre)
        {
            LineStrips(c, "MI_RoadPaintYellow", pts, -0.22f, 0.13f, 100000f, 0f, 0.012f);
            LineStrips(c, "MI_RoadPaintYellow", pts, 0.22f, 0.13f, 100000f, 0f, 0.012f);
        }
        if (full && half >= 9f)
        {
            LineStrips(c, "MI_RoadPaintWhite", pts, -3.4f, 0.13f, 3f, 3f, 0.012f);
            LineStrips(c, "MI_RoadPaintWhite", pts, 3.4f, 0.13f, 3f, 3f, 0.012f);
        }
    }

    /// <summary>Sidewalk strip on one side of a straight road along Z. side +1 = east (+X), -1 = west.</summary>
    static void WalkZ(Chunk c, float x, float z0, float z1, int side)
    {
        float a = x + side * RHalf, b = x + side * (RHalf + SWalk);
        float xa = Mathf.Min(a, b), xb = Mathf.Max(a, b);
        TopQuad(c, "M_Concrete", new Vector3(xa, SY, z0), new Vector3(xb, SY, z0), new Vector3(xb, SY, z1), new Vector3(xa, SY, z1), 4f, 4f);
        FaceX(c, "M_Concrete", a, z0, z1, 0f, SY, side < 0, 4f, 4f);
        FaceX(c, "M_Concrete", b, z0, z1, MapSlabTop, SY, side > 0, 4f, 4f);
    }

    /// <summary>Sidewalk strip on one side of a straight road along X. side +1 = north (+Z), -1 = south.</summary>
    static void WalkX(Chunk c, float z, float x0, float x1, int side)
    {
        float a = z + side * RHalf, b = z + side * (RHalf + SWalk);
        float za = Mathf.Min(a, b), zb = Mathf.Max(a, b);
        TopQuad(c, "M_Concrete", new Vector3(x0, SY, za), new Vector3(x1, SY, za), new Vector3(x1, SY, zb), new Vector3(x0, SY, zb), 4f, 4f);
        FaceZ(c, "M_Concrete", a, x0, x1, 0f, SY, side < 0, 4f, 4f);
        FaceZ(c, "M_Concrete", b, x0, x1, MapSlabTop, SY, side > 0, 4f, 4f);
    }

    /// <summary>True inside a ring corner (road + sidewalks + margin) on the quadrant that the corner arc sweeps. Keeps buildings, palms and lamps out of the four corner arcs.</summary>
    static bool InCornerZone(float x, float z, float margin = 1.5f)
    {
        float r = MapR + RHalf + SWalk + margin;
        float[] cx = { MapXE - MapR, MapXW + MapR, MapXW + MapR, MapXE - MapR };
        float[] cz = { MapZN - MapR, MapZN - MapR, MapZS + MapR, MapZS + MapR };
        for (int i = 0; i < 4; i++)
        {
            float dx = x - cx[i], dz = z - cz[i];
            // quadrant order: NE (+,+), NW (-,+), SW (-,-), SE (+,-)
            bool quad = i == 0 ? (dx > 0f && dz > 0f) : i == 1 ? (dx < 0f && dz > 0f) : i == 2 ? (dx < 0f && dz < 0f) : (dx > 0f && dz < 0f);
            if (quad && dx * dx + dz * dz < r * r) return true;
        }
        return false;
    }

    static void RingQuad(Chunk c, string mat, float cx, float cz, float r0, float r1, float a0, float a1, float y, float uTile, float vTile)
    {
        Vector2 pA0 = new Vector2(cx + Mathf.Cos(a0 * Mathf.Deg2Rad) * r0, cz + Mathf.Sin(a0 * Mathf.Deg2Rad) * r0);
        Vector2 pA1 = new Vector2(cx + Mathf.Cos(a0 * Mathf.Deg2Rad) * r1, cz + Mathf.Sin(a0 * Mathf.Deg2Rad) * r1);
        Vector2 pB1 = new Vector2(cx + Mathf.Cos(a1 * Mathf.Deg2Rad) * r1, cz + Mathf.Sin(a1 * Mathf.Deg2Rad) * r1);
        Vector2 pB0 = new Vector2(cx + Mathf.Cos(a1 * Mathf.Deg2Rad) * r0, cz + Mathf.Sin(a1 * Mathf.Deg2Rad) * r0);
        TopQuad(c, mat, new Vector3(pA0.x, y, pA0.y), new Vector3(pA1.x, y, pA1.y), new Vector3(pB1.x, y, pB1.y), new Vector3(pB0.x, y, pB0.y), uTile, vTile);
    }

    static void RingWall(Chunk c, string mat, float cx, float cz, float r, float a0, float a1, float y0, float y1, bool faceIn, float uTile, float vTile)
    {
        Vector3 P(float a, float y) { return new Vector3(cx + Mathf.Cos(a * Mathf.Deg2Rad) * r, y, cz + Mathf.Sin(a * Mathf.Deg2Rad) * r); }
        if (faceIn) Face(c, mat, P(a0, y0), P(a1, y0), P(a1, y1), P(a0, y1), uTile, vTile);
        else Face(c, mat, P(a1, y0), P(a0, y0), P(a0, y1), P(a1, y1), uTile, vTile);
    }

    /// <summary>A ring corner: asphalt, both sidewalks, kerbs and paint arcs.</summary>
    static void ArcRoad(Chunk c, float cx, float cz, float a0, float a1)
    {
        const float step = 6f;
        int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / step));
        for (int i = 0; i < n; i++)
        {
            float sa = Mathf.Lerp(a0, a1, i / (float)n), sb = Mathf.Lerp(a0, a1, (i + 1) / (float)n);
            RingQuad(c, "M_Asphalt", cx, cz, MapR - RHalf, MapR + RHalf, sa, sb, 0f, 8f, 8f);
            RingQuad(c, "M_Concrete", cx, cz, MapR - RHalf - SWalk, MapR - RHalf, sa, sb, SY, 4f, 4f);
            RingQuad(c, "M_Concrete", cx, cz, MapR + RHalf, MapR + RHalf + SWalk, sa, sb, SY, 4f, 4f);
            RingWall(c, "M_Concrete", cx, cz, MapR - RHalf, sa, sb, 0f, SY, false, 4f, 4f);
            RingWall(c, "M_Concrete", cx, cz, MapR + RHalf, sa, sb, 0f, SY, true, 4f, 4f);
            RingWall(c, "M_Concrete", cx, cz, MapR - RHalf - SWalk, sa, sb, MapSlabTop, SY, true, 4f, 4f);
            RingWall(c, "M_Concrete", cx, cz, MapR + RHalf + SWalk, sa, sb, MapSlabTop, SY, false, 4f, 4f);
        }
        var centre = ArcPts(cx, cz, MapR, a0, a1, 6f);
        LineStrips(c, "MI_RoadPaintYellow", centre, -0.22f, 0.13f, 100000f, 0f, 0.012f);
        LineStrips(c, "MI_RoadPaintYellow", centre, 0.22f, 0.13f, 100000f, 0f, 0.012f);
        LineStrips(c, "MI_RoadPaintWhite", centre, -3.4f, 0.13f, 1.6f, 1.6f, 0.012f);
        LineStrips(c, "MI_RoadPaintWhite", centre, 3.4f, 0.13f, 1.6f, 1.6f, 0.012f);
    }

    /// <summary>Zebra crossing across a road: bars run along the pedestrian walking direction.</summary>
    static void Zebra(Chunk c, float cx, float cz, float yawDeg, float roadHalf, float depth = 3.2f)
    {
        // local: bars span x from -roadHalf+0.8 to +roadHalf-0.8 (across the road), each bar 0.55 wide along z, depth along z.
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        int bars = Mathf.FloorToInt((roadHalf * 2f - 1.6f) / 1.15f) + 1;
        for (int i = 0; i < bars; i++)
        {
            float lx = -(roadHalf - 0.8f) + i * ((roadHalf * 2f - 1.6f) / Mathf.Max(1, bars - 1));
            Vector3 p0 = new Vector3(cx, 0.014f, cz) + q * new Vector3(lx - 0.28f, 0f, -depth * 0.5f);
            Vector3 p1 = new Vector3(cx, 0.014f, cz) + q * new Vector3(lx + 0.28f, 0f, -depth * 0.5f);
            Vector3 p2 = new Vector3(cx, 0.014f, cz) + q * new Vector3(lx + 0.28f, 0f, depth * 0.5f);
            Vector3 p3 = new Vector3(cx, 0.014f, cz) + q * new Vector3(lx - 0.28f, 0f, depth * 0.5f);
            TopQuad(c, "MI_RoadPaintWhite", p0, p1, p2, p3, 4f, 4f);
        }
    }

    static void BuildRingRoads(Transform parent)
    {
        var c = NewChunk("Ring Roads");
        float xNE = MapXE - MapR, zNE = MapZN - MapR, xNW = MapXW + MapR, zNW = MapZN - MapR;
        float xSW = MapXW + MapR, zSW = MapZS + MapR, xSE = MapXE - MapR, zSE = MapZS + MapR;

        // --- east leg connectors (old boulevard ends at z -420 and 560)
        RoadZ(c, MapXE, 560f, zNE);
        WalkZ(c, MapXE, 560f, zNE, 1);
        WalkZ(c, MapXE, 560f, zNE, -1);
        RoadZ(c, MapXE, MapZS + MapR, -420f);
        WalkZ(c, MapXE, MapZS + MapR, -420f, 1);
        WalkZ(c, MapXE, MapZS + MapR, -420f, -1);

        // --- corners
        ArcRoad(c, xNE, zNE, 0f, 90f);
        ArcRoad(c, xNW, zNW, 90f, 180f);
        ArcRoad(c, xSW, zSW, 180f, 270f);
        ArcRoad(c, xSE, zSE, 270f, 360f);

        // --- north avenue (Downtown), z = 626, x from -23.525 to -240; sidewalk gap at Tower Street (x -136.9..-111.1)
        RoadX(c, MapZN, xNE, xNW);
        WalkX(c, MapZN, xNE, -136.9f, 1); WalkX(c, MapZN, -111.1f, xNW, 1);
        WalkX(c, MapZN, xNE, -136.9f, -1); WalkX(c, MapZN, -111.1f, xNW, -1);

        // --- west leg (Docks quay road), x = -262, z from 604 to -464; sidewalk gaps at side streets z 300, 120, -120
        RoadZ(c, MapXW, zNW, MapZS + MapR);
        float[] gapsZ = { 300f, 120f, -120f };
        foreach (int side in new[] { 1, -1 })
        {
            float cursor = zNW;
            foreach (float gz in gapsZ)
            {
                WalkZ(c, MapXW, gz + 9.3f, cursor, side);
                cursor = gz - 9.3f;
            }
            WalkZ(c, MapXW, MapZS + MapR, cursor, side);
        }

        // --- south road (Suburbs), z = -486, x from -240 to -23.525; south sidewalk gaps at residential streets x -160, -70
        RoadX(c, MapZS, xNW, xSE);
        WalkX(c, MapZS, xSW, xSE, 1);
        WalkX(c, MapZS, -168.3f, xSW, -1);
        WalkX(c, MapZS, -151.7f, -78.3f, -1);
        WalkX(c, MapZS, -61.7f, xSE, -1);

        // --- corner pads at the signalised junctions so the slab never shows a hole at the kerb returns
        void Pad(float x0, float x1, float z0, float z1)
        {
            TopQuad(c, "M_Concrete", new Vector3(x0, SY, z0), new Vector3(x1, SY, z0), new Vector3(x1, SY, z1), new Vector3(x0, SY, z1), 4f, 4f);
        }
        // Tower St x avenue corners
        Pad(-140.3f, -136.9f, 613.1f, 616.5f); Pad(-111.1f, -107.7f, 613.1f, 616.5f);
        Pad(-140.3f, -136.9f, 635.5f, 638.9f); Pad(-111.1f, -107.7f, 635.5f, 638.9f);
        // Docks side street mouths
        foreach (float gz in gapsZ)
        {
            Pad(-252.5f, -249.1f, gz + 9.3f, gz + 12.7f); Pad(-252.5f, -249.1f, gz - 12.7f, gz - 9.3f);
        }
        // Residential mouths: corner pads between the ring sidewalk gap and the street sidewalks
        foreach (float gx in new[] { -160f, -70f })
        {
            Pad(gx - 8.3f, gx - 5f, -499f, -495.5f); Pad(gx + 5f, gx + 8.3f, -499f, -495.5f);
        }

        var go = SaveChunk(c, parent, true, false, true);
        go.name = "Ring Roads";
    }

    // ================================================================ junctions: signals, signs, zebra
    static void Signal(Transform parent, string name, float x, float z, float yaw, int junction, int axis)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SignalPrefabPath);
        if (prefab == null) { Debug.LogWarning("[ViceCity] missing signal prefab"); return; }
        GameObject go = PlacePrefab(prefab, parent, name, new Vector3(x, SY, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
        var sig = go.GetComponent<TrafficSignal>();
        if (sig != null) { sig.junction = junction; sig.axis = axis; }
    }

    static void PlaceStreetSign(Transform parent, int design, float x, float z, float yaw, float y = SY)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StreetPropPrefabFolder + "/StreetProps_PoleSign_" + design + ".prefab");
        if (prefab == null) return;
        PlacePrefab(prefab, parent, "Pole Sign " + design + " (" + Mathf.RoundToInt(x) + "," + Mathf.RoundToInt(z) + ")", new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
    }

    static void PlaceRoadBlock(Transform parent, int design, float x, float z, float yaw, float y = SY)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StreetPropPrefabFolder + "/StreetProps_RoadBlock_" + design + ".prefab");
        if (prefab == null) return;
        PlacePrefab(prefab, parent, "Road Block " + design + " (" + Mathf.RoundToInt(x) + "," + Mathf.RoundToInt(z) + ")", new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
    }

    /// <summary>Builds the TrafficSignal prefab: the imported Bricktown traffic light plus three emissive lamp lenses.</summary>
    public static void BuildSignalPrefab()
    {
        EnsureFolder(StreetPropPrefabFolder);
        GameObject lightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TrafficLightPrefabPath);
        if (lightPrefab == null) { Debug.LogError("[ViceCity] signal prefab: missing " + TrafficLightPrefabPath); return; }

        var root = new GameObject("TrafficSignal");
        var pole = (GameObject)PrefabUtility.InstantiatePrefab(lightPrefab);
        pole.name = "Pole";
        pole.transform.SetParent(root.transform, false);

        // Lens faces sit at local (-0.44, 4.06 / 3.73 / 3.40, 0.62) and look along +Z.
        float[] ys = { 4.06f, 3.73f, 3.40f };
        string[] mats = { "MI_Lamp_Red", "MI_Lamp_Amber", "MI_Lamp_Green" };
        string[] names = { "LampRed", "LampAmber", "LampGreen" };
        var renderers = new Renderer[3];
        for (int k = 0; k < 3; k++)
        {
            var disc = new GameObject(names[k]);
            disc.transform.SetParent(root.transform, false);
            disc.transform.localPosition = new Vector3(-0.44f, ys[k], 0f);
            var mf = disc.AddComponent<MeshFilter>();
            mf.sharedMesh = GetLampDiscMesh();
            var mr = disc.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats[mats[k]];
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            renderers[k] = mr;
        }
        var sig = root.AddComponent<TrafficSignal>();
        sig.redLamp = renderers[0];
        sig.amberLamp = renderers[1];
        sig.greenLamp = renderers[2];
        sig.junction = 0;
        sig.axis = 0;

        PrefabUtility.SaveAsPrefabAsset(root, SignalPrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[ViceCity] built signal prefab " + SignalPrefabPath);
    }

    static Mesh GetLampDiscMesh()
    {
        string path = MeshRoot + "/MapV3/SignalLampDisc.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        EnsureFolder(MeshRoot + "/MapV3");
        var m = new Mesh();
        m.name = "SignalLampDisc";
        const int seg = 10;
        float r = 0.115f;
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>();
        v.Add(new Vector3(0f, 0f, 0.635f)); n.Add(Vector3.forward); uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.635f));
            n.Add(Vector3.forward);
            uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 1; i <= seg; i++)
        {
            // facing +Z: clockwise seen from +Z
            t.Add(0); t.Add(i + 1); t.Add(i);
        }
        // fix winding: check first triangle normal and flip if needed
        Vector3 nn = Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]);
        if (nn.z < 0f)
        {
            for (int i = 0; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
        }
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ================================================================ water, hills, islands
    static void PlaceWater(Transform parent, string name, float x0, float x1, float z0, float z1, float y = 0.40f)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WaterPrefabPath);
        if (prefab == null) { Debug.LogWarning("[ViceCity] missing water prefab " + WaterPrefabPath); return; }
        Vector3 pos = new Vector3(x0, y, z0);
        Vector3 scale = new Vector3((x1 - x0) / 100f, 1f, (z1 - z0) / 100f);
        var go = PlacePrefab(prefab, parent, name, pos, Quaternion.identity, scale);
        var col = go.GetComponent<Collider>();
        if (col != null) col.enabled = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
    }

    static void BuildMapWater(Transform parent)
    {
        var waterRoot = new GameObject("Map Water (UNS_Water_Flat)").transform;
        waterRoot.SetParent(parent, false);
        // It is a ring 1 world root child: keep world-space local coordinates.
        waterRoot.localPosition = Vector3.zero;
        // west bay and harbour basin
        PlaceWater(waterRoot, "Bay West", -945f, -345f, -446f, 640f);
        PlaceWater(waterRoot, "Bay North West", -945f, -345f, 640f, 1440f);
        PlaceWater(waterRoot, "Bay South West", -945f, -272f, -650f, -446f);
        // turning basin between the Docks and the Suburbs, left and right of the quay bridge deck (x -275..-249)
        PlaceWater(waterRoot, "Turning Basin West", -345f, -275f, -446f, -404f);
        PlaceWater(waterRoot, "Turning Basin East", -249f, -225f, -446f, -404f);
        // south sea and east sea extensions (the existing v0.0.1 plane covers x 41..741, z -530..670)
        PlaceWater(waterRoot, "South Sea", -945f, 41f, -1350f, -650f);
        PlaceWater(waterRoot, "South East Sea", 41f, 741f, -1350f, -530f);
        PlaceWater(waterRoot, "North Sea", 41f, 756f, 670f, 1370f);
    }

    static void AddRidge(Chunk c, System.Random rng, float x0, float x1, float z0, float z1, float height, int nx, int nz, float seedPhase)
    {
        var grid = new Vector3[nx + 1, nz + 1];
        for (int i = 0; i <= nx; i++)
        {
            float tx = i / (float)nx;
            float x = Mathf.Lerp(x0, x1, tx);
            float profile = 0.72f + 0.20f * Mathf.Sin(x * 0.017f + seedPhase) + 0.11f * Mathf.Sin(x * 0.041f + seedPhase * 2.3f) + 0.07f * Mathf.Sin(x * 0.093f + seedPhase * 4.1f);
            for (int j = 0; j <= nz; j++)
            {
                float tz = j / (float)nz;
                float rise = Mathf.Sin(Mathf.Clamp01(tz * 1.15f) * Mathf.PI * 0.5f);
                float fall = tz > 0.72f ? Mathf.Lerp(1f, 0.62f, (tz - 0.72f) / 0.28f) : 1f;
                float h = height * profile * rise * fall * (0.86f + 0.22f * Hash(i, j, 61));
                if (j == 0) h = -0.25f;
                grid[i, j] = new Vector3(x, h, Mathf.Lerp(z0, z1, tz));
            }
        }
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                TopQuad(c, "MI_Hills", grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1], 26f, 26f);
            }
        }
    }

    static void BuildHills(Transform parent)
    {
        var c = NewChunk("Hills and Islands");
        // northern ridge behind Downtown and a taller back ridge
        AddRidge(c, new System.Random(701), -420f, 140f, 786f, 1000f, 78f, 34, 7, 0.6f);
        AddRidge(c, new System.Random(702), -720f, 300f, 960f, 1240f, 135f, 34, 6, 2.2f);
        // low hills behind the western edge of the Docks (north-west corner) and the Suburbs (south-west shore)
        AddRidge(c, new System.Random(703), -345f, -250f, 790f, 900f, 46f, 12, 5, 4.4f);
        // two distant islands in the western bay for the horizon
        AddRidge(c, new System.Random(704), -760f, -600f, 20f, 190f, 34f, 12, 5, 1.4f);
        AddRidge(c, new System.Random(705), -800f, -640f, 300f, 470f, 44f, 12, 5, 3.1f);
        // small green bluff south-west of the suburbs
        AddRidge(c, new System.Random(706), -390f, -300f, -760f, -650f, 22f, 9, 4, 5.2f);
        var go = SaveChunk(c, parent, false, false, true);
        go.name = "Hills and Islands (map edge)";
    }

    // ================================================================ chunk -> mesh asset -> scene object
    static GameObject SaveChunk(Chunk c, Transform parent, bool collider, bool castShadows, bool receiveShadows)
    {
        EnsureFolder(MapMeshRoot);
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var mats = new List<Material>();
        var subTris = new List<List<int>>();
        foreach (var kv in c.bags)
        {
            Bag b = kv.Value;
            if (b.t.Count == 0) continue;
            Material m;
            if (!Mats.TryGetValue(kv.Key, out m))
            {
                Debug.LogWarning("[ViceCity] map chunk " + c.name + ": no material " + kv.Key);
                m = Mats["MI_WhitePaint"];
            }
            int baseIdx = verts.Count;
            verts.AddRange(b.v); norms.AddRange(b.n); uvs.AddRange(b.uv);
            var tris = new List<int>(b.t.Count);
            for (int i = 0; i < b.t.Count; i++) tris.Add(b.t[i] + baseIdx);
            mats.Add(m);
            subTris.Add(tris);
        }
        var mesh = new Mesh();
        mesh.name = c.name;
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = subTris.Count;
        for (int s = 0; s < subTris.Count; s++) mesh.SetTriangles(subTris[s], s, false);
        mesh.RecalculateBounds();
        string path = MapMeshRoot + "/" + c.name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject(c.name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats.ToArray();
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = receiveShadows;
        if (collider)
        {
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }
        go.isStatic = false;
        Debug.Log("[ViceCity] chunk " + c.name + ": verts " + verts.Count + " tris " + (mesh.triangles.Length / 3) + " mats " + mats.Count);
        return go;
    }

    // ================================================================ entry
    static void BuildMapV3(Transform envRoot)
    {
        var mapRoot = new GameObject("Map v003 (Bigger City)").transform;
        mapRoot.SetParent(envRoot, false);
        mapRoot.localPosition = Vector3.zero;
        var propsRoot = new GameObject("Map Props (palms, signs, blocks, offices)").transform;
        propsRoot.SetParent(mapRoot, false);
        BuildRingRoads(mapRoot);
        BuildDowntown(mapRoot, propsRoot);
        BuildDocks(mapRoot, propsRoot);
        BuildSuburbs(mapRoot, propsRoot);
        BuildPier(mapRoot, propsRoot);
        BuildBridge(mapRoot);
        BuildMapProps(mapRoot, propsRoot);
        BuildMapWater(mapRoot);
        BuildHills(mapRoot);
        BuildSignalNetwork(mapRoot);
        Debug.Log("[ViceCity] Map v003 built");
    }

    static void BuildSignalNetwork(Transform parent)
    {
        var go = new GameObject("Traffic Signals");
        go.transform.SetParent(parent, false);
        var net = go.AddComponent<TrafficSignalNetwork>();
        // kind 0 = four-way, 1 = ring runs north-south, 2 = ring runs east-west
        net.junctions = new[]
        {
            new TrafficSignalNetwork.JunctionDef { x = -124f, z = MapZN, halfX = 15f, halfZ = 15f, kind = 0 },   // 0 Downtown avenue x Tower St
            new TrafficSignalNetwork.JunctionDef { x = MapXW, z = 300f, halfX = 15f, halfZ = 15f, kind = 1 },      // 1 Crane Way
            new TrafficSignalNetwork.JunctionDef { x = MapXW, z = 120f, halfX = 15f, halfZ = 15f, kind = 1 },      // 2 Dockside St
            new TrafficSignalNetwork.JunctionDef { x = MapXW, z = -120f, halfX = 15f, halfZ = 15f, kind = 1 },     // 3 Wharf St
            new TrafficSignalNetwork.JunctionDef { x = -160f, z = MapZS, halfX = 15f, halfZ = 15f, kind = 2 },     // 4 Suburb street A
            new TrafficSignalNetwork.JunctionDef { x = -70f, z = MapZS, halfX = 15f, halfZ = 15f, kind = 2 },      // 5 Suburb street B
        };
    }
}
