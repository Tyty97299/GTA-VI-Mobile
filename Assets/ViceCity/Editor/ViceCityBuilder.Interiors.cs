using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// v0.0.4 enterable world: five enterable buildings on the map (gun store, clothing store, two
// general stores, one house). Each has a street door (hinge + leaf), a real walk-in interior
// built inside its own footprint, a shop sign, an interior light and interaction spots. No scene
// loads or portals: the room is behind the door in the same scene. Everything is rebuilt by
// ViceCityBuilder.BuildAll (textures, materials, meshes and scene objects).
public static partial class ViceCityBuilder
{
    const float IntT = 0.3f;   // wall thickness of the enterable buildings

    class BuildingSpec
    {
        public string id, title, doorPrompt, signMat, extMat, floorMat, wallMat, roofMat, neonMat, frameMat;
        public BuildingKind kind;
        public float cx, cz, yaw, w, d, wallTop, ceilH, doorW, doorH, doorX, apronOut;
        public float winLX0, winLX1, winRX0, winRX1, winY0, winY1, signW;
        public bool house;
    }

    // ================================================================ textures

    static readonly Dictionary<char, string[]> SignGlyphs = new Dictionary<char, string[]>
    {
        { 'A', new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" } },
        { 'C', new[] { "01111", "10000", "10000", "10000", "10000", "10000", "01111" } },
        { 'D', new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" } },
        { 'E', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" } },
        { 'H', new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" } },
        { 'K', new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" } },
        { 'L', new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" } },
        { 'M', new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" } },
        { 'O', new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" } },
        { 'P', new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" } },
        { 'R', new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" } },
        { 'S', new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" } },
        { 'T', new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" } },
        { 'U', new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" } },
        { 'W', new[] { "10001", "10001", "10001", "10101", "10101", "11011", "10001" } },
        { 'Y', new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" } },
    };

    /// <summary>Neon shop sign texture: dark board, thin coloured border, hot letters with a soft glow.</summary>
    static void MakeSignTexture(string name, string text, Color col)
    {
        const int W = 512, H = 128, S = 11, Gap = 12;
        int totalW = text.Length * (5 * S) + (text.Length - 1) * Gap;
        int startX = (W - totalW) / 2;
        int textTop = (H + 7 * S) / 2;
        var mask = new bool[W * H];
        for (int li = 0; li < text.Length; li++)
        {
            if (!SignGlyphs.TryGetValue(text[li], out string[] g)) continue;
            int lx = startX + li * (5 * S + Gap);
            for (int row = 0; row < 7; row++)
            {
                string line = g[row];
                for (int gc = 0; gc < 5; gc++)
                {
                    if (line[gc] != '1') continue;
                    for (int yy = 0; yy < S; yy++)
                    {
                        for (int xx = 0; xx < S; xx++)
                        {
                            int px = lx + gc * S + xx;
                            int py = textTop - 1 - (row * S + yy);
                            if (px >= 0 && px < W && py >= 0 && py < H) mask[py * W + px] = true;
                        }
                    }
                }
            }
        }
        SaveFn(name, W, H, (x, y) =>
        {
            float grad = 0.045f + 0.03f * (y / (float)H);
            Color c = new Color(grad, grad * 1.05f, grad * 1.3f, 1f);
            int edge = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
            if (edge == 4 || edge == 5)
            {
                Color e = new Color(col.r * 0.55f + 0.04f, col.g * 0.55f + 0.04f, col.b * 0.55f + 0.04f, 1f);
                c = Color.Lerp(c, e, 0.85f);
            }
            float glow = 0f;
            int r = 5;
            for (int dy = -r; dy <= r; dy += 2)
            {
                for (int dx = -r; dx <= r; dx += 2)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sx >= W || sy < 0 || sy >= H) continue;
                    if (!mask[sy * W + sx]) continue;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= r) glow += 1f - d / (r + 1f);
                }
            }
            glow = Mathf.Clamp01(glow * 0.17f);
            if (glow > 0.01f)
            {
                c = new Color(Mathf.Clamp01(c.r + col.r * glow * 0.9f), Mathf.Clamp01(c.g + col.g * glow * 0.9f), Mathf.Clamp01(c.b + col.b * glow * 0.9f), 1f);
            }
            if (mask[y * W + x]) c = new Color(1f, 0.96f, 0.88f, 1f);
            return c;
        });
    }

    static void BuildInteriorTextures()
    {
        // interior floors
        SaveFn("P_TileFloor", 128, 128, (x, y) =>
        {
            int tx = x / 32, ty = y / 32;
            float v = ((tx + ty) & 1) == 0 ? 0.30f : 0.38f;
            v += 0.05f * (Hash(x / 2, y / 2, 101) - 0.5f);
            if (x % 32 < 2 || y % 32 < 2) v *= 0.55f;
            return C(v * 0.94f, v, v * 1.08f);
        });
        SaveFn("P_ShopTile", 128, 128, (x, y) =>
        {
            int tx = x / 32, ty = y / 32;
            bool light = ((tx + ty) & 1) == 0;
            Color c = light ? new Color(0.93f, 0.88f, 0.80f) : new Color(0.86f, 0.48f, 0.58f);
            float n = 0.92f + 0.10f * Hash(x / 2, y / 2, 103);
            if (x % 32 < 2 || y % 32 < 2) n *= 0.72f;
            return new Color(c.r * n, c.g * n, c.b * n, 1f);
        });
        SaveFn("P_ShopTile2", 128, 128, (x, y) =>
        {
            int tx = x / 32, ty = y / 32;
            bool light = ((tx + ty) & 1) == 0;
            Color c = light ? new Color(0.92f, 0.90f, 0.80f) : new Color(0.34f, 0.62f, 0.44f);
            float n = 0.92f + 0.10f * Hash(x / 2, y / 2, 107);
            if (x % 32 < 2 || y % 32 < 2) n *= 0.72f;
            return new Color(c.r * n, c.g * n, c.b * n, 1f);
        });
        SaveFn("P_WoodFloor", 128, 128, (x, y) =>
        {
            int row = y / 16;
            int off = (int)(Hash(row, 0, 109) * 64f);
            float tone = 0.78f + 0.16f * Hash(row, 1, 113);
            float grain = 0.05f * Mathf.Sin((x + off) * 0.22f + row * 1.7f);
            float v = tone + grain;
            if (y % 16 < 2) v *= 0.6f;
            if ((x + off) % 64 < 2) v *= 0.62f;
            return C(v * 0.62f, v * 0.42f, v * 0.26f);
        });
        SaveFn("P_IntConcrete", 128, 128, (x, y) =>
        {
            float v = 0.50f + 0.10f * Hash(x, y, 127) + 0.06f * Hash(x / 6, y / 6, 131) - 0.03f;
            if (x % 64 == 0 || y % 64 == 0) v *= 0.8f;
            return C(v, v * 0.99f, v * 0.96f);
        });
        // interior walls and ceiling
        SaveFn("P_WallCream", 64, 64, (x, y) =>
        {
            float v = 0.90f + 0.06f * (Hash(x, y, 137) - 0.5f);
            return C(v, v * 0.97f, v * 0.90f);
        });
        SaveFn("P_WallDark", 128, 128, (x, y) =>
        {
            float v = 0.22f + 0.05f * Hash(x / 2, y / 2, 139);
            if (x % 64 < 3 || y % 64 < 3) v *= 0.55f;
            if (x % 64 > 57 || y % 64 > 57) v *= 0.78f;
            return C(v * 0.9f, v * 0.98f, v * 1.15f);
        });
        SaveFn("P_WallTile", 128, 128, (x, y) =>
        {
            int row = y / 16;
            int off = (row % 2) * 16;
            float v = 0.66f + 0.08f * Hash((x + off) / 16, row, 149);
            if (y % 16 < 2 || (x + off) % 32 < 2) v *= 0.62f;
            return C(v * 0.82f, v * 0.98f, v * 0.98f);
        });
        SaveFn("P_CeilingPanel", 128, 128, (x, y) =>
        {
            float v = 0.86f + 0.04f * Hash(x, y, 151);
            if (x % 64 < 2 || y % 64 < 2) v *= 0.74f;
            return C(v, v, v);
        });
        // plain exterior facades (no windows: these buildings have their own doors and windows)
        SaveFn("P_ExtBrick", 128, 128, (x, y) =>
        {
            int row = y / 16;
            int off = (row % 2) * 16;
            float tone = 0.88f + 0.22f * Hash((x + off) / 32, row, 157);
            float n = 0.92f + 0.14f * Hash(x, y, 163);
            if (y % 16 < 2 || (x + off) % 32 < 2) return C(0.62f * n, 0.58f * n, 0.54f * n);
            return C(0.66f * tone * n, 0.30f * tone * n, 0.22f * tone * n);
        });
        SaveFn("P_ExtStucco", 128, 128, (x, y) =>
        {
            float v = 0.86f + 0.07f * Hash(x, y, 167) + 0.05f * Hash(x / 9, y / 9, 173);
            return C(v, v * 0.86f, v * 0.76f);
        });
        SaveFn("P_ExtPanelDark", 128, 128, (x, y) =>
        {
            float v = 0.26f + 0.04f * Hash(x, y, 179);
            if (x % 64 < 3 || y % 64 < 3) v *= 0.5f;
            if (y % 64 > 60) v *= 0.8f;
            return C(v * 0.92f, v * 0.96f, v * 1.08f);
        });
        SaveFn("P_ExtPanelTeal", 128, 128, (x, y) =>
        {
            float v = 0.80f + 0.06f * Hash(x, y, 181);
            if (x % 64 < 3 || y % 64 < 3) v *= 0.55f;
            if (y % 64 > 60) v *= 0.82f;
            return C(0.30f * v, 0.58f * v, 0.60f * v);
        });
        // glowing shop signs
        MakeSignTexture("P_ShopSign_ARMORY", "ARMORY", new Color(1f, 0.42f, 0.22f));
        MakeSignTexture("P_ShopSign_CLOTHES", "CLOTHES", new Color(1f, 0.34f, 0.70f));
        MakeSignTexture("P_ShopSign_MARKET", "MARKET", new Color(0.34f, 0.95f, 0.50f));
        MakeSignTexture("P_ShopSign_SUPPLY", "SUPPLY", new Color(0.30f, 0.80f, 1f));
        MakeSignTexture("P_ShopSign_HOME", "HOME", new Color(1f, 0.80f, 0.42f));
    }

    // ================================================================ materials

    static void BuildInteriorMaterials()
    {
        string E = "Environment";
        MakeLit("MI_Int_FloorTile", E, Color.white, 0.25f, 0.55f, baseTex: "Procedural/P_TileFloor");
        MakeLit("MI_Int_CheckFloor", E, Color.white, 0.05f, 0.45f, baseTex: "Procedural/P_ShopTile");
        MakeLit("MI_Int_CheckFloor2", E, Color.white, 0.05f, 0.45f, baseTex: "Procedural/P_ShopTile2");
        MakeLit("MI_Int_WoodFloor", E, Color.white, 0.05f, 0.40f, baseTex: "Procedural/P_WoodFloor");
        MakeLit("MI_Int_Concrete", E, Color.white, 0.05f, 0.30f, baseTex: "Procedural/P_IntConcrete");
        MakeLit("MI_Int_Wall", E, Color.white, 0.0f, 0.25f, baseTex: "Procedural/P_WallCream");
        MakeLit("MI_Int_WallDark", E, Color.white, 0.25f, 0.40f, baseTex: "Procedural/P_WallDark");
        MakeLit("MI_Int_WallTile", E, Color.white, 0.10f, 0.45f, baseTex: "Procedural/P_WallTile");
        MakeLit("MI_Int_Ceiling", E, Color.white, 0.0f, 0.20f, baseTex: "Procedural/P_CeilingPanel");
        MakeLit("MI_Ext_Brick", E, Color.white, 0.0f, 0.22f, baseTex: "Procedural/P_ExtBrick");
        MakeLit("MI_Ext_Stucco", E, Color.white, 0.0f, 0.30f, baseTex: "Procedural/P_ExtStucco");
        MakeLit("MI_Ext_PanelDark", E, Color.white, 0.35f, 0.45f, baseTex: "Procedural/P_ExtPanelDark");
        MakeLit("MI_Ext_PanelTeal", E, Color.white, 0.25f, 0.42f, baseTex: "Procedural/P_ExtPanelTeal");

        MakeLit("MI_Int_Red", E, Lin(178, 40, 36), 0.10f, 0.40f);
        MakeLit("MI_Int_Teal", E, Lin(30, 150, 156), 0.10f, 0.40f);
        MakeLit("MI_Int_Green", E, Lin(58, 142, 78), 0.05f, 0.35f);
        MakeLit("MI_Int_Orange", E, Lin(236, 132, 48), 0.05f, 0.35f);
        MakeLit("MI_Int_Blue", E, Lin(52, 92, 168), 0.05f, 0.35f);
        MakeLit("MI_Int_Purple", E, Lin(110, 70, 160), 0.05f, 0.35f);
        MakeLit("MI_Int_Pink", E, Lin(236, 110, 156), 0.05f, 0.35f);
        MakeLit("MI_Int_Yellow", E, Lin(240, 200, 70), 0.05f, 0.35f);
        MakeLit("MI_Int_Cream", E, Lin(238, 226, 200), 0.0f, 0.30f);
        MakeLit("MI_Int_Gold", E, Lin(226, 176, 62), 0.65f, 0.55f);
        MakeLit("MI_Int_Metal", E, Lin(150, 156, 164), 0.70f, 0.50f);
        MakeLit("MI_Int_Glass", E, Lin(40, 80, 110), 0.70f, 0.90f);
        MakeLit("MI_Int_GlassBlue", E, Lin(60, 110, 150), 0.60f, 0.90f);
        MakeLit("MI_Int_GlassLight", E, Lin(140, 196, 226), 0.35f, 0.92f);
        MakeLit("MI_Int_Mirror", E, Lin(190, 206, 220), 0.90f, 0.95f);
        MakeLit("MI_Int_White", E, Lin(236, 236, 232), 0.0f, 0.40f);
        MakeLit("MI_Int_Fridge", E, Lin(214, 222, 228), 0.45f, 0.60f);
        MakeLit("MI_Int_Cabinet", E, Lin(52, 112, 116), 0.05f, 0.40f);
        MakeLit("MI_Int_CounterTop", E, Lin(196, 178, 150), 0.0f, 0.45f);
        MakeLit("MI_Int_Dark", E, Lin(58, 36, 24), 0.0f, 0.35f);
        MakeLit("MI_Int_Black", E, Lin(22, 24, 28), 0.20f, 0.50f);
        MakeLit("MI_Int_Cardboard", E, Lin(172, 132, 86), 0.0f, 0.15f);
        MakeLit("MI_Int_Olive", E, Lin(78, 92, 58), 0.10f, 0.30f);
        MakeLit("MI_Int_Sofa", E, Lin(42, 118, 128), 0.0f, 0.20f);

        MakeLit("MI_Emit_Panel", E, Lin(255, 238, 206) * 0.1f, 0.0f, 0.50f, emissionColor: Lin(255, 236, 200) * 3.0f);
        MakeLit("MI_Emit_NeonPink", E, Lin(255, 80, 170) * 0.15f, 0.0f, 0.50f, emissionColor: Lin(255, 70, 165) * 3.4f);
        MakeLit("MI_Emit_NeonCyan", E, Lin(70, 220, 255) * 0.15f, 0.0f, 0.50f, emissionColor: Lin(60, 215, 255) * 3.2f);
        MakeLit("MI_Emit_NeonAmber", E, Lin(255, 180, 60) * 0.15f, 0.0f, 0.50f, emissionColor: Lin(255, 170, 50) * 3.2f);
        MakeLit("MI_Emit_NeonRed", E, Lin(255, 70, 50) * 0.15f, 0.0f, 0.50f, emissionColor: Lin(255, 60, 40) * 3.4f);
        MakeLit("MI_Emit_NeonGreen", E, Lin(70, 255, 130) * 0.15f, 0.0f, 0.50f, emissionColor: Lin(60, 250, 120) * 3.0f);
        MakeLit("MI_Int_Screen", E, Lin(20, 30, 46) * 0.2f, 0.20f, 0.80f, emissionColor: Lin(70, 120, 170) * 0.9f);
        MakeLit("MI_Int_DayGlass", E, Lin(150, 180, 205) * 0.6f, 0.20f, 0.85f, emissionColor: Lin(175, 210, 245) * 1.15f);

        // signs: the sign texture is the albedo and the emission, so the letters glow
        foreach (string sg in new[] { "ARMORY", "CLOTHES", "MARKET", "SUPPLY", "HOME" })
            MakeLit("MI_ShopSign_" + sg, E, Color.white, 0.0f, 0.30f,
                baseTex: "Procedural/P_ShopSign_" + sg, emissionTex: "Procedural/P_ShopSign_" + sg, emissionColor: Color.white * 1.5f);
    }

    // ================================================================ small geometry helpers

    static void IntBox(Chunk c, string mat, float x0, float x1, float y0, float y1, float z0, float z1, string topMat = null)
    {
        BoxE(c, mat, x0, x1, y0, y1, z0, z1, 1.5f, 1.5f, topMat);
    }

    /// <summary>Flush ceiling light panel: metal frame touching the ceiling plus a glowing panel under it.</summary>
    static void CeilPanel(Chunk c, float x, float z, float ceilY, float sx, float sz)
    {
        BoxE(c, "MI_Int_Metal", x - sx * 0.5f - 0.07f, x + sx * 0.5f + 0.07f, ceilY - 0.04f, ceilY, z - sz * 0.5f - 0.07f, z + sz * 0.5f + 0.07f, 1f, 1f);
        BoxE(c, "MI_Emit_Panel", x - sx * 0.5f, x + sx * 0.5f, ceilY - 0.08f, ceilY - 0.04f, z - sz * 0.5f, z + sz * 0.5f, 1f, 1f);
    }

    /// <summary>Cash register: dark body with a glowing screen strip, facing along "facing".</summary>
    static void CashRegister(Chunk c, float x, float z, float yBase, Vector3 facing)
    {
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.001f) facing = Vector3.forward;
        facing.Normalize();
        Vector3 ax = Vector3.Cross(Vector3.up, facing).normalized;
        Vector3 o = new Vector3(x, yBase, z);
        BoxFrame(c, "MI_Int_Black", o + Vector3.up * 0.11f, ax, Vector3.up, facing, 0.19f, 0.11f, 0.15f, 1.5f, 1.5f, null, null, 63);
        BoxFrame(c, "MI_Int_Black", o + Vector3.up * 0.27f + facing * 0.06f, ax, Vector3.up, facing, 0.17f, 0.07f, 0.04f, 1f, 1f, null, null, 63);
        BoxFrame(c, "MI_Int_Screen", o + Vector3.up * 0.27f + facing * 0.105f, ax, Vector3.up, facing, 0.14f, 0.05f, 0.012f, 1f, 1f, null, null, 63);
    }

    /// <summary>A gun silhouette for shop displays, pointing along +X rotated by yaw. Wood = sporting gun, else black.</summary>
    static void GunProp(Chunk c, float x, float y, float z, float len, float yaw, bool wood)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = q * Vector3.right;
        Vector3 fwd = q * Vector3.forward;
        string metal = "MI_MetalDark";
        string stockMat = wood ? "MI_Wood" : "MI_BlackPlastic";
        float L = len;
        System.Action<string, float, float, float, float, float, float> part = (mat, cx, cy, cz, sx, sy, sz) =>
        {
            Vector3 p = new Vector3(x, y, z) + right * cx + Vector3.up * cy + fwd * cz;
            BoxFrame(c, mat, p, right, Vector3.up, fwd, sx * 0.5f, sy * 0.5f, sz * 0.5f, 1f, 1f, null, null, 63);
        };
        part(metal, -L * 0.05f, 0f, 0f, L * 0.55f, L * 0.085f, 0.05f);
        part(metal, L * 0.34f, L * 0.012f, 0f, L * 0.34f, L * 0.045f, 0.035f);
        part(stockMat, -L * 0.38f, -L * 0.045f, 0f, L * 0.26f, L * 0.11f, 0.05f);
        part(stockMat, -L * 0.06f, -L * 0.11f, 0f, L * 0.07f, L * 0.13f, 0.04f);
        if (!wood) part(metal, L * 0.1f, -L * 0.13f, 0f, L * 0.045f, L * 0.16f, 0.035f);
    }

    static readonly string[] ProductMats =
    {
        "MI_Int_Red", "MI_Int_Yellow", "MI_Int_Blue", "MI_Int_Green", "MI_Int_Orange",
        "MI_Int_Purple", "MI_Int_Pink", "MI_Int_Cream", "MI_Int_Teal", "MI_Int_White"
    };
    static readonly string[] ClothMats =
    {
        "MI_Int_Teal", "MI_Int_Red", "MI_Int_Pink", "MI_Int_Gold", "MI_Int_Purple", "MI_Int_Cream",
        "MI_Int_Blue", "MI_Int_Orange", "MI_Int_White", "MI_Int_Yellow"
    };
    static readonly string[] AmmoMats = { "MI_Int_Olive", "MI_Int_Cardboard", "MI_Int_Red", "MI_Int_Black", "MI_Int_Metal", "MI_Int_White" };
    static readonly string[] ColdMats = { "MI_Int_White", "MI_Int_Blue", "MI_Int_Teal", "MI_Int_Cream", "MI_Int_Red", "MI_Int_Yellow" };
    static readonly string[] HardwareMats = { "MI_Int_Orange", "MI_Int_Blue", "MI_Int_Metal", "MI_Int_Yellow", "MI_Int_Red", "MI_Int_Cardboard", "MI_Int_White" };

    static string Pick(string[] palette, int a, int b, int seed)
    {
        int idx = (int)(Hash(a, b, seed) * palette.Length) % palette.Length;
        return palette[idx];
    }

    /// <summary>Open shelving with products, along Z, standing at xBack and reaching "depth" into the room along dir.</summary>
    static void ShelfRunZ(Chunk c, float xBack, float depth, int dir, float z0, float z1, float height, int shelves, int seed, string[] palette)
    {
        float x0 = xBack, x1 = xBack + dir * depth;
        float xa0 = Mathf.Min(x0, x1), xa1 = Mathf.Max(x0, x1);
        IntBox(c, "MI_Int_Metal", xBack, xBack + dir * depth, 0f, height, z0, z0 + 0.05f);
        IntBox(c, "MI_Int_Metal", xBack, xBack + dir * depth, 0f, height, z1 - 0.05f, z1);
        IntBox(c, "MI_Int_Cream", xBack, xBack + dir * 0.03f, 0f, height, z0, z1);
        for (int i = 0; i < shelves; i++)
        {
            float y = 0.14f + i * ((height - 0.24f) / shelves);
            float xa = Mathf.Min(x0 + dir * 0.04f, x1);
            float xb = Mathf.Max(x0 + dir * 0.04f, x1);
            IntBox(c, "MI_Int_Metal", xa, xb, y, y + 0.04f, z0 + 0.05f, z1 - 0.05f);
            float pz = z0 + 0.13f;
            int k = 0;
            while (pz < z1 - 0.2f)
            {
                float pw = 0.14f + 0.10f * Hash(seed + k, i, 211);
                if (pz + pw > z1 - 0.1f) break;
                float ph = 0.18f + 0.16f * Hash(seed + k, i * 3 + 1, 223);
                string pm = Pick(palette, seed + k, i * 5 + 2, 227);
                float xc = (xa0 + xa1) * 0.5f;
                float half = Mathf.Max(0.08f, (depth - 0.14f) * 0.5f);
                IntBox(c, pm, xc - half, xc + half, y + 0.04f, y + 0.04f + ph, pz, pz + pw);
                pz += pw + 0.05f;
                k++;
            }
        }
    }

    /// <summary>Open shelving with products, along X, standing at zBack and reaching "depth" into the room along dir.</summary>
    static void ShelfRunX(Chunk c, float zBack, float depth, int dir, float x0, float x1, float height, int shelves, int seed, string[] palette)
    {
        float z0 = zBack, z1 = zBack + dir * depth;
        float za0 = Mathf.Min(z0, z1), za1 = Mathf.Max(z0, z1);
        IntBox(c, "MI_Int_Metal", x0, x0 + 0.05f, 0f, height, zBack, zBack + dir * depth);
        IntBox(c, "MI_Int_Metal", x1 - 0.05f, x1, 0f, height, zBack, zBack + dir * depth);
        IntBox(c, "MI_Int_Cream", x0, x1, 0f, height, zBack, zBack + dir * 0.03f);
        for (int i = 0; i < shelves; i++)
        {
            float y = 0.14f + i * ((height - 0.24f) / shelves);
            float za = Mathf.Min(z0 + dir * 0.04f, z1);
            float zb = Mathf.Max(z0 + dir * 0.04f, z1);
            IntBox(c, "MI_Int_Metal", x0 + 0.05f, x1 - 0.05f, y, y + 0.04f, za, zb);
            float px = x0 + 0.14f;
            int k = 0;
            while (px < x1 - 0.2f)
            {
                float pw = 0.16f + 0.12f * Hash(seed + k, i, 229);
                if (px + pw > x1 - 0.1f) break;
                float ph = 0.18f + 0.18f * Hash(seed + k, i * 3 + 1, 233);
                string pm = Pick(palette, seed + k, i * 5 + 2, 239);
                float zc = (za0 + za1) * 0.5f;
                float half = Mathf.Max(0.08f, (depth - 0.14f) * 0.5f);
                IntBox(c, pm, px, px + pw, y + 0.04f, y + 0.04f + ph, zc - half, zc + half);
                px += pw + 0.05f;
                k++;
            }
        }
    }

    /// <summary>Double-sided shop aisle shelf (gondola) running along Z, centred at xc.</summary>
    static void GondolaZ(Chunk c, float xc, float z0, float z1, float height, int shelves, int seed, string[] palette)
    {
        float half = 0.5f;
        IntBox(c, "MI_Int_Cream", xc - 0.05f, xc + 0.05f, 0f, height, z0, z1);
        IntBox(c, "MI_Int_Metal", xc - half, xc + half, height, height + 0.05f, z0, z1);
        IntBox(c, "MI_Int_Metal", xc - half, xc + half, 0f, 0.12f, z0, z1);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < shelves; i++)
            {
                float y = 0.14f + i * ((height - 0.3f) / shelves);
                float xa = xc + side * 0.05f, xb = xc + side * (half - 0.02f);
                IntBox(c, "MI_Int_Metal", xa, xb, y, y + 0.04f, z0, z1);
                float pz = z0 + 0.10f;
                int k = 0;
                while (pz < z1 - 0.12f)
                {
                    float pw = 0.16f + 0.12f * Hash(seed + k * 3 + side, i, 251);
                    if (pz + pw > z1 - 0.08f) break;
                    float ph = 0.16f + 0.18f * Hash(seed + k, i * 3 + side + 5, 257);
                    string pm = Pick(palette, seed + k, i * 7 + side + 9, 263);
                    float xIn = xc + side * 0.08f, xOut = xc + side * (half - 0.06f);
                    IntBox(c, pm, xIn, xOut, y + 0.04f, y + 0.04f + ph, pz, pz + pw);
                    pz += pw + 0.04f;
                    k++;
                }
            }
        }
    }

    /// <summary>Clothing rail along Z at x = xc with hanging clothes in front and behind the rail.</summary>
    static void ClothesRackZ(Chunk c, float xc, float z0, float z1, int seed)
    {
        float top = 1.78f;
        float xa = xc - 0.30f, xb = xc + 0.30f;
        IntBox(c, "MI_Int_Gold", xc - 0.03f, xc + 0.03f, 0f, top, z0 - 0.04f, z0 + 0.02f);
        IntBox(c, "MI_Int_Gold", xc - 0.03f, xc + 0.03f, 0f, top, z1 - 0.02f, z1 + 0.04f);
        IntBox(c, "MI_Int_Gold", xc - 0.025f, xc + 0.025f, top - 0.05f, top, z0, z1);
        IntBox(c, "MI_Int_Gold", xa, xb, 0.02f, 0.09f, z0 + 0.10f, z0 + 0.16f);
        IntBox(c, "MI_Int_Gold", xa, xb, 0.02f, 0.09f, z1 - 0.16f, z1 - 0.10f);
        float pz = z0 + 0.12f;
        int k = 0;
        while (pz < z1 - 0.18f)
        {
            float w = 0.085f + 0.03f * Hash(seed + k, 1, 271);
            if (pz + w > z1 - 0.1f) break;
            string pm = Pick(ClothMats, seed + k, 2, 277);
            float drop = 0.78f + 0.16f * Hash(seed + k, 3, 281);
            IntBox(c, pm, xa, xb, top - 0.06f - drop, top - 0.06f, pz, pz + w);
            IntBox(c, pm, xc - 0.27f, xc + 0.27f, top - 0.20f, top - 0.06f, pz + 0.005f, pz + w - 0.005f);
            pz += w + 0.035f;
            k++;
        }
    }

    /// <summary>Simple dress mannequin wearing a jacket and pants.</summary>
    static void Mannequin(Chunk c, float x, float z, string topMat, string pantsMat)
    {
        IntBox(c, "MI_Int_White", x - 0.26f, x + 0.26f, 0f, 0.06f, z - 0.26f, z + 0.26f);
        Cyl(c, "MI_Int_White", x, z, 0.06f, 0.80f, 0.035f, 0.035f, 8, 1f, 1f, false);
        IntBox(c, pantsMat, x - 0.17f, x + 0.17f, 0.78f, 1.24f, z - 0.11f, z + 0.11f);
        IntBox(c, "MI_Int_White", x - 0.14f, x + 0.14f, 1.24f, 1.34f, z - 0.10f, z + 0.10f);
        IntBox(c, topMat, x - 0.22f, x + 0.22f, 1.34f, 1.84f, z - 0.12f, z + 0.12f);
        IntBox(c, topMat, x - 0.30f, x + 0.30f, 1.62f, 1.84f, z - 0.12f, z + 0.12f);
        IntBox(c, topMat, x - 0.37f, x - 0.21f, 1.28f, 1.78f, z - 0.08f, z + 0.08f);
        IntBox(c, topMat, x + 0.21f, x + 0.37f, 1.28f, 1.78f, z - 0.08f, z + 0.08f);
        IntBox(c, "MI_Int_White", x - 0.07f, x + 0.07f, 1.84f, 1.92f, z - 0.07f, z + 0.07f);
        IntBox(c, "MI_Int_White", x - 0.11f, x + 0.11f, 1.92f, 2.18f, z - 0.11f, z + 0.11f);
    }

    static void Chair(Chunk c, float x, float z, float yaw)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = q * Vector3.right, fwd = q * Vector3.forward;
        System.Action<string, float, float, float, float, float, float> part = (mat, cx, cy, cz, sx, sy, sz) =>
        {
            Vector3 p = new Vector3(x, 0f, z) + right * cx + Vector3.up * cy + fwd * cz;
            BoxFrame(c, mat, p, right, Vector3.up, fwd, sx * 0.5f, sy * 0.5f, sz * 0.5f, 1.5f, 1.5f, null, null, 63);
        };
        part("MI_Wood", 0f, 0.45f, 0f, 0.44f, 0.05f, 0.44f);           // seat
        part("MI_WoodDark", 0f, 0.72f, -0.20f, 0.44f, 0.5f, 0.05f);    // back rest
        part("MI_WoodDark", -0.18f, 0.22f, -0.18f, 0.05f, 0.44f, 0.05f);
        part("MI_WoodDark", 0.18f, 0.22f, -0.18f, 0.05f, 0.44f, 0.05f);
        part("MI_WoodDark", -0.18f, 0.22f, 0.18f, 0.05f, 0.44f, 0.05f);
        part("MI_WoodDark", 0.18f, 0.22f, 0.18f, 0.05f, 0.44f, 0.05f);
    }

    // ================================================================ shell, facade and door

    static void BuildShell(Chunk c, BuildingSpec s)
    {
        float W2 = s.w * 0.5f, D2 = s.d * 0.5f;
        float hw = W2 - IntT, hd = D2 - IntT;
        float dx0 = s.doorX - s.doorW * 0.5f, dx1 = s.doorX + s.doorW * 0.5f;
        string ext = s.extMat;

        // foundation + floor slab (its top face is the floor in every room and in the doorway)
        BoxE(c, "MI_Int_Concrete", -W2, W2, -0.32f, 0f, -D2, D2, 2.4f, 2.4f, s.floorMat);

        // outer walls (closed boxes in the exterior material)
        BoxE(c, ext, -W2, -hw, 0f, s.wallTop, -D2, D2, 2.2f, 1.8f);
        BoxE(c, ext, hw, W2, 0f, s.wallTop, -D2, D2, 2.2f, 1.8f);
        BoxE(c, ext, -W2, W2, 0f, s.wallTop, -D2, -hd, 2.2f, 1.8f);
        BoxE(c, ext, -W2, dx0, 0f, s.wallTop, hd, D2, 2.2f, 1.8f);
        BoxE(c, ext, dx1, W2, 0f, s.wallTop, hd, D2, 2.2f, 1.8f);
        BoxE(c, ext, dx0, dx1, s.doorH, s.wallTop, hd, D2, 2.2f, 1.8f);

        // corner boards on the facade (shops) for a finished street look
        if (!s.house)
        {
            IntBox(c, s.frameMat, -W2 - 0.02f, -W2 + 0.16f, 0f, s.wallTop, D2 - 0.14f, D2 + 0.06f);
            IntBox(c, s.frameMat, W2 - 0.16f, W2 + 0.02f, 0f, s.wallTop, D2 - 0.14f, D2 + 0.06f);
        }

        // interior wall finishes, 1 cm inside the wall boxes
        FaceZ(c, s.wallMat, -hd + 0.01f, -hw, hw, 0f, s.ceilH, true, 2.5f, 2.5f);
        FaceX(c, s.wallMat, -hw + 0.01f, -hd, hd, 0f, s.ceilH, true, 2.5f, 2.5f);
        FaceX(c, s.wallMat, hw - 0.01f, -hd, hd, 0f, s.ceilH, false, 2.5f, 2.5f);
        if (dx0 > -hw + 0.01f) FaceZ(c, s.wallMat, hd - 0.01f, -hw, dx0, 0f, s.ceilH, false, 2.5f, 2.5f);
        if (dx1 < hw - 0.01f) FaceZ(c, s.wallMat, hd - 0.01f, dx1, hw, 0f, s.ceilH, false, 2.5f, 2.5f);
        FaceZ(c, s.wallMat, hd - 0.01f, dx0, dx1, s.doorH, s.ceilH, false, 2.5f, 2.5f);

        // skirting boards
        IntBox(c, "MI_Int_Black", -hw, hw, 0f, 0.10f, -hd, -hd + 0.025f);
        IntBox(c, "MI_Int_Black", -hw, -hw + 0.025f, 0f, 0.10f, -hd, hd);
        IntBox(c, "MI_Int_Black", hw - 0.025f, hw, 0f, 0.10f, -hd, hd);
        IntBox(c, "MI_Int_Black", -hw, dx0, 0f, 0.10f, hd - 0.025f, hd);
        IntBox(c, "MI_Int_Black", dx1, hw, 0f, 0.10f, hd - 0.025f, hd);

        // ceiling slab (bottom face is the ceiling)
        BoxE(c, "MI_Int_Ceiling", -hw - 0.02f, hw + 0.02f, s.ceilH, s.ceilH + 0.16f, -hd - 0.02f, hd + 0.02f, 2.5f, 2.5f);

        // roof
        if (s.house)
        {
            // attic floor slab closes the roof space, then the gable roof (ridge along local X: slopes face the street)
            BoxE(c, ext, -W2, W2, s.wallTop, s.wallTop + 0.12f, -D2, D2, 2.2f, 1.8f);
            GableRoofLocal(c, s.roofMat, ext, Vector3.zero, Vector3.right, Vector3.forward, W2, D2, s.wallTop, s.wallTop + 2.55f, false, 0.5f, 3f, 3f);
        }
        else
        {
            // flat roof with a small overhang and a parapet wall around it
            BoxE(c, s.roofMat, -W2 - 0.3f, W2 + 0.3f, s.wallTop, s.wallTop + 0.2f, -D2 - 0.3f, D2 + 0.3f, 3f, 3f);
            float p0 = s.wallTop + 0.2f, p1 = s.wallTop + 0.56f;
            IntBox(c, ext, -W2 - 0.3f, W2 + 0.3f, p0, p1, D2, D2 + 0.3f);
            IntBox(c, ext, -W2 - 0.3f, W2 + 0.3f, p0, p1, -D2 - 0.3f, -D2);
            IntBox(c, ext, -W2 - 0.3f, -W2, p0, p1, -D2, D2);
            IntBox(c, ext, W2, W2 + 0.3f, p0, p1, -D2, D2);
        }
    }

    /// <summary>Exterior window panel applied on the facade (frame, sill, mullion and glass).</summary>
    static void ExtWindow(Chunk c, float x0, float x1, float y0, float y1, float z, string frameMat, string glassMat)
    {
        float t = 0.09f;
        float zf0 = z - 0.02f, zf1 = z + 0.07f;
        IntBox(c, frameMat, x0 - t, x1 + t, y1, y1 + t, zf0, zf1);
        IntBox(c, frameMat, x0 - t - 0.03f, x1 + t + 0.03f, y0 - t, y0, zf0 - 0.03f, zf1 + 0.05f);
        IntBox(c, frameMat, x0 - t, x0, y0, y1, zf0, zf1);
        IntBox(c, frameMat, x1, x1 + t, y0, y1, zf0, zf1);
        float mx = (x0 + x1) * 0.5f;
        IntBox(c, frameMat, mx - 0.035f, mx + 0.035f, y0, y1, zf0, zf1);
        IntBox(c, glassMat, x0, x1, y0, y1, z + 0.015f, z + 0.04f);
    }

    /// <summary>Room-side window: a bright "daylight" pane with a frame on the inside of the front wall.</summary>
    static void InteriorDayWindow(Chunk c, float x0, float x1, float y0, float y1, float hd, string frameMat)
    {
        float z = hd - 0.015f;
        FaceZ(c, "MI_Int_DayGlass", z - 0.006f, x0, x1, y0, y1, false, 2f, 2f);
        IntBox(c, frameMat, x0 - 0.08f, x1 + 0.08f, y1, y1 + 0.08f, hd - 0.07f, hd - 0.005f);
        IntBox(c, frameMat, x0 - 0.10f, x1 + 0.10f, y0 - 0.08f, y0, hd - 0.10f, hd - 0.005f);
        IntBox(c, frameMat, x0 - 0.08f, x0, y0, y1, hd - 0.07f, hd - 0.005f);
        IntBox(c, frameMat, x1, x1 + 0.08f, y0, y1, hd - 0.07f, hd - 0.005f);
        float mx = (x0 + x1) * 0.5f;
        IntBox(c, frameMat, mx - 0.035f, mx + 0.035f, y0, y1, hd - 0.06f, hd - 0.005f);
    }

    static void BuildFront(Chunk c, BuildingSpec s)
    {
        float W2 = s.w * 0.5f, D2 = s.d * 0.5f, hd = D2 - IntT, fz = D2;
        float dx0 = s.doorX - s.doorW * 0.5f, dx1 = s.doorX + s.doorW * 0.5f;

        if (s.house)
        {
            ExtWindow(c, s.winLX0, s.winLX1, s.winY0, s.winY1, fz, "MI_Trim_White", "MI_Glass");
            ExtWindow(c, s.winRX0, s.winRX1, s.winY0, s.winY1, fz, "MI_Trim_White", "MI_Glass");
            InteriorDayWindow(c, s.winLX0, s.winLX1, s.winY0, s.winY1, hd, "MI_Trim_White");
            InteriorDayWindow(c, s.winRX0, s.winRX1, s.winY0, s.winY1, hd, "MI_Trim_White");
            // door trim
            IntBox(c, "MI_Trim_White", dx0 - 0.14f, dx0, 0f, s.doorH + 0.14f, fz, fz + 0.06f);
            IntBox(c, "MI_Trim_White", dx1, dx1 + 0.14f, 0f, s.doorH + 0.14f, fz, fz + 0.06f);
            IntBox(c, "MI_Trim_White", dx0 - 0.14f, dx1 + 0.14f, s.doorH, s.doorH + 0.14f, fz, fz + 0.06f);
            return;
        }

        // ---- shop: glowing sign board above the door with neon strips above and below
        float signW = s.signW, signH = signW * 0.25f, signY = 3.43f;
        IntBox(c, "MI_Int_Black", s.doorX - signW * 0.5f - 0.12f, s.doorX + signW * 0.5f + 0.12f, signY - signH * 0.5f - 0.08f, signY + signH * 0.5f + 0.08f, fz - 0.02f, fz + 0.10f);
        LabelQuad(c, s.signMat, new Vector3(s.doorX, signY, fz + 0.115f), Vector3.forward, signW, signH);
        IntBox(c, s.neonMat, s.doorX - signW * 0.5f - 0.06f, s.doorX + signW * 0.5f + 0.06f, signY + signH * 0.5f + 0.11f, signY + signH * 0.5f + 0.16f, fz, fz + 0.11f);
        IntBox(c, s.neonMat, s.doorX - signW * 0.5f - 0.06f, s.doorX + signW * 0.5f + 0.06f, signY - signH * 0.5f - 0.16f, signY - signH * 0.5f - 0.11f, fz, fz + 0.11f);

        // door trim in the frame colour
        IntBox(c, s.frameMat, dx0 - 0.14f, dx0, 0f, s.doorH + 0.14f, fz, fz + 0.06f);
        IntBox(c, s.frameMat, dx1, dx1 + 0.14f, 0f, s.doorH + 0.14f, fz, fz + 0.06f);
        IntBox(c, s.frameMat, dx0 - 0.14f, dx1 + 0.14f, s.doorH, s.doorH + 0.14f, fz, fz + 0.06f);

        // storefront windows (outside glass + inside daylight pane)
        string frame = s.frameMat == "MI_Int_Black" ? "MI_Int_Metal" : s.frameMat;
        ExtWindow(c, s.winLX0, s.winLX1, s.winY0, s.winY1, fz, frame, "MI_Glass");
        ExtWindow(c, s.winRX0, s.winRX1, s.winY0, s.winY1, fz, frame, "MI_Glass");
        InteriorDayWindow(c, s.winLX0, s.winLX1, s.winY0, s.winY1, hd, frame);
        InteriorDayWindow(c, s.winRX0, s.winRX1, s.winY0, s.winY1, hd, frame);
    }

    /// <summary>Door leaf in hinge-local space: x from 0.02 fills the opening, hinge rotates about Y.</summary>
    static void BuildDoorLeaf(Chunk c, BuildingSpec s)
    {
        float x0 = 0.02f, x1 = s.doorW + 0.02f;
        float y0 = 0.02f, y1 = s.doorH;
        float front = 0.035f, back = -0.035f;

        if (s.house)
        {
            // solid timber door with raised panels and brass handles on both sides
            IntBox(c, "MI_House_Door", x0, x1, y0, y1, back, front);
            for (int row = 0; row < 3; row++)
            {
                float py0 = 0.16f + row * 0.74f;
                float py1 = Mathf.Min(py0 + 0.6f, y1 - 0.12f);
                IntBox(c, "MI_WoodDark", x0 + 0.17f, x1 - 0.17f, py0, py1, front, front + 0.014f);
                IntBox(c, "MI_WoodDark", x0 + 0.17f, x1 - 0.17f, py0, py1, back - 0.014f, back);
            }
            IntBox(c, "MI_Int_Gold", x1 - 0.17f, x1 - 0.10f, 0.98f, 1.1f, front, front + 0.05f);
            IntBox(c, "MI_Int_Gold", x1 - 0.17f, x1 - 0.10f, 0.98f, 1.1f, back - 0.05f, back);
            IntBox(c, "MI_Int_Gold", x1 - 0.36f, x1 - 0.08f, 1.02f, 1.06f, front + 0.02f, front + 0.055f);
            IntBox(c, "MI_Int_Gold", x1 - 0.36f, x1 - 0.08f, 1.02f, 1.06f, back - 0.055f, back - 0.02f);
        }
        else
        {
            // glass shop door with a coloured frame and chrome push bars
            float stile = 0.12f, topRail = 0.12f, botRail = 0.34f, mid = 1.02f, midRail = 0.09f;
            IntBox(c, s.frameMat, x0, x0 + stile, y0, y1, back, front);
            IntBox(c, s.frameMat, x1 - stile, x1, y0, y1, back, front);
            IntBox(c, s.frameMat, x0 + stile, x1 - stile, y1 - topRail, y1, back, front);
            IntBox(c, s.frameMat, x0 + stile, x1 - stile, y0, y0 + botRail, back, front);
            IntBox(c, s.frameMat, x0 + stile, x1 - stile, mid, mid + midRail, back, front);
            IntBox(c, "MI_Int_GlassBlue", x0 + stile, x1 - stile, y0 + botRail, mid, -0.012f, 0.012f);
            IntBox(c, "MI_Int_GlassBlue", x0 + stile, x1 - stile, mid + midRail, y1 - topRail, -0.012f, 0.012f);
            IntBox(c, "MI_Chrome", x0 + stile + 0.05f, x1 - stile - 0.05f, mid + 0.14f, mid + 0.19f, front, front + 0.05f);
            IntBox(c, "MI_Chrome", x0 + stile + 0.05f, x1 - stile - 0.05f, mid + 0.14f, mid + 0.19f, back - 0.05f, back);
            IntBox(c, "MI_Int_Metal", x0 + stile, x1 - stile, y0 + 0.03f, y0 + 0.15f, back - 0.006f, front + 0.006f);
        }
    }

    // ================================================================ the five buildings

    static void BuildOneBuilding(Transform parent, BuildingSpec s)
    {
        float W2 = s.w * 0.5f, D2 = s.d * 0.5f;
        float hw = W2 - IntT, hd = D2 - IntT;

        var go = new GameObject("B_" + s.id);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(s.cx, SY, s.cz);
        go.transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);

        var chunk = NewChunk("SM_Int_" + s.id);
        BuildShell(chunk, s);
        BuildFront(chunk, s);

        // street apron (shops) or front yard (house)
        if (!s.house)
        {
            BoxE(chunk, "MI_Int_Concrete", -W2, W2, -0.30f, 0f, D2, D2 + s.apronOut, 2.4f, 2.4f, s.floorMat);
        }
        else
        {
            BuildHomeOutside(chunk, s);
        }

        switch (s.kind)
        {
            case BuildingKind.GunStore: FurnishArmory(chunk, s); break;
            case BuildingKind.ClothingStore: FurnishClothes(chunk, s); break;
            case BuildingKind.House: FurnishHome(chunk, s); break;
            default:
                if (s.id == "Market") FurnishMarket(chunk, s);
                else FurnishSupply(chunk, s);
                break;
        }

        var shellGo = SaveChunk(chunk, go.transform, true, true, true);
        shellGo.name = "Shell and Furniture";

        // hinged door leaf
        float dx0 = s.doorX - s.doorW * 0.5f;
        var hinge = new GameObject("DoorHinge").transform;
        hinge.SetParent(go.transform, false);
        hinge.localPosition = new Vector3(dx0 - 0.02f, 0f, D2 - IntT * 0.5f);
        var leafChunk = NewChunk("SM_Int_" + s.id + "_Door");
        BuildDoorLeaf(leafChunk, s);
        var leafGo = SaveChunk(leafChunk, hinge, false, true, true);
        leafGo.name = "DoorLeaf";
        var bc = leafGo.AddComponent<BoxCollider>();
        bc.center = new Vector3(s.doorW * 0.5f + 0.02f, s.doorH * 0.5f + 0.02f, 0f);
        bc.size = new Vector3(s.doorW + 0.04f, s.doorH, 0.16f);

        var doorCenter = new GameObject("DoorCenter").transform;
        doorCenter.SetParent(go.transform, false);
        doorCenter.localPosition = new Vector3(s.doorX, 0.9f, D2 - IntT * 0.5f);

        // interior point light (switched off by EnterableBuilding while the player is far away)
        var lightGo = new GameObject("InteriorLight");
        lightGo.transform.SetParent(go.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, s.ceilH - 0.5f, s.house ? 0.4f : -0.3f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.83f, 0.64f, 1f);
        light.intensity = s.house ? 9f : (s.kind == BuildingKind.GeneralStore ? 11f : 10f);
        light.range = s.kind == BuildingKind.GeneralStore ? 20f : 17f;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;

        var eb = go.AddComponent<EnterableBuilding>();
        eb.buildingId = s.id;
        eb.displayName = s.title;
        eb.kind = s.kind;
        eb.doorPrompt = s.doorPrompt;
        eb.doorHinge = hinge;
        eb.doorCenter = doorCenter;
        eb.doorOpenAngle = 100f;
        eb.doorRange = 3.0f;
        eb.openSpeed = 420f;
        eb.halfWidth = hw + 0.02f;
        eb.halfDepth = hd + 0.02f;
        eb.ceilHeight = s.ceilH;
        eb.interiorLight = light;
        eb.lightRange = 34f;

        // interaction spots
        switch (s.id)
        {
            case "Armory":
                AddSpot(go.transform, eb, "Spot_Counter", new Vector3(0.3f, 0f, 2.5f), 2.6f, SpotAction.Shop, "SHOP", "use the gun counter");
                break;
            case "Clothes":
                AddSpot(go.transform, eb, "Spot_Counter", new Vector3(4.2f, 0f, -2.7f), 2.3f, SpotAction.Shop, "SHOP", "browse the outfits");
                break;
            case "Market":
                AddSpot(go.transform, eb, "Spot_Counter", new Vector3(5.3f, 0f, -3.2f), 2.2f, SpotAction.Shop, "SHOP", "use the checkout counter");
                break;
            case "Supply":
                AddSpot(go.transform, eb, "Spot_Counter", new Vector3(-4.1f, 0f, -1.8f), 2.2f, SpotAction.Shop, "SHOP", "use the checkout counter");
                break;
            default:
                AddSpot(go.transform, eb, "Spot_Bed", new Vector3(2.0f, 0f, -1.75f), 1.6f, SpotAction.Bed, "SLEEP", "sleep in bed");
                AddSpot(go.transform, eb, "Spot_Kitchen", new Vector3(-2.9f, 0f, -3.0f), 1.9f, SpotAction.Kitchen, "EAT", "eat at the kitchen");
                AddSpot(go.transform, eb, "Spot_Wardrobe", new Vector3(4.15f, 0f, -3.2f), 1.5f, SpotAction.Wardrobe, "WEAR", "open the wardrobe");
                break;
        }
    }

    static void AddSpot(Transform parent, EnterableBuilding eb, string name, Vector3 localPos, float radius, SpotAction action, string shortLabel, string prompt)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var spot = go.AddComponent<BuildingSpot>();
        spot.building = eb;
        spot.action = action;
        spot.shortLabel = shortLabel;
        spot.prompt = prompt;
        spot.radius = radius;
    }

    static void BuildEnterableBuildings(Transform envRoot)
    {
        var rootGo = new GameObject("Enterable Buildings (v004)");
        var root = rootGo.transform;
        root.SetParent(envRoot, false);

        var specs = new[]
        {
            // Dockside St (z = 120), north side. W 14, D 12.
            new BuildingSpec
            {
                id = "Armory", title = "ARMORY", kind = BuildingKind.GunStore, doorPrompt = "enter the ARMORY gun store",
                cx = -189f, cz = 139.4f, yaw = 180f, w = 14f, d = 12f, wallTop = 4.15f, ceilH = 3.2f,
                doorW = 1.8f, doorH = 2.45f, doorX = 0f, apronOut = 0.5f,
                winLX0 = -5.6f, winLX1 = -2.0f, winRX0 = 2.0f, winRX1 = 5.6f, winY0 = 0.8f, winY1 = 2.55f, signW = 4.4f,
                extMat = "MI_Ext_PanelDark", floorMat = "MI_Int_FloorTile", wallMat = "MI_Int_WallDark", roofMat = "MI_Int_Black",
                neonMat = "MI_Emit_NeonRed", frameMat = "MI_Int_Black", signMat = "MI_ShopSign_ARMORY"
            },
            // North Avenue (z = 626), north side, east of the Downtown storefront row. W 13, D 10.
            new BuildingSpec
            {
                id = "Clothes", title = "CLOTHES", kind = BuildingKind.ClothingStore, doorPrompt = "enter the CLOTHES store",
                cx = -18.5f, cz = 645.4f, yaw = 180f, w = 13f, d = 10f, wallTop = 4.15f, ceilH = 3.2f,
                doorW = 1.8f, doorH = 2.45f, doorX = 0f, apronOut = 1.5f,
                winLX0 = -5.2f, winLX1 = -1.9f, winRX0 = 1.9f, winRX1 = 5.2f, winY0 = 0.8f, winY1 = 2.55f, signW = 4.8f,
                extMat = "MI_Ext_Stucco", floorMat = "MI_Int_CheckFloor", wallMat = "MI_Int_Wall", roofMat = "MI_Int_White",
                neonMat = "MI_Emit_NeonPink", frameMat = "MI_Int_White", signMat = "MI_ShopSign_CLOTHES"
            },
            // Ring road (z = -486), north side, east of the strip mall. W 16, D 12.
            new BuildingSpec
            {
                id = "Market", title = "MARKET", kind = BuildingKind.GeneralStore, doorPrompt = "enter the MARKET",
                cx = -83f, cz = -466.6f, yaw = 180f, w = 16f, d = 12f, wallTop = 4.15f, ceilH = 3.2f,
                doorW = 1.8f, doorH = 2.45f, doorX = 0f, apronOut = 0.5f,
                winLX0 = -6.6f, winLX1 = -1.9f, winRX0 = 1.9f, winRX1 = 6.6f, winY0 = 0.8f, winY1 = 2.55f, signW = 4.8f,
                extMat = "MI_Ext_Brick", floorMat = "MI_Int_CheckFloor2", wallMat = "MI_Int_Wall", roofMat = "MI_Int_Concrete",
                neonMat = "MI_Emit_NeonGreen", frameMat = "MI_Int_Green", signMat = "MI_ShopSign_MARKET"
            },
            // Crane Way (z = 300), north side. W 14, D 11.
            new BuildingSpec
            {
                id = "Supply", title = "SUPPLY", kind = BuildingKind.GeneralStore, doorPrompt = "enter the SUPPLY store",
                cx = -189f, cz = 318.7f, yaw = 180f, w = 14f, d = 11f, wallTop = 4.15f, ceilH = 3.2f,
                doorW = 1.8f, doorH = 2.45f, doorX = 0f, apronOut = 0.3f,
                winLX0 = -5.6f, winLX1 = -1.9f, winRX0 = 1.9f, winRX1 = 5.6f, winY0 = 0.8f, winY1 = 2.55f, signW = 4.6f,
                extMat = "MI_Ext_PanelTeal", floorMat = "MI_Int_Concrete", wallMat = "MI_Int_WallTile", roofMat = "MI_Int_Concrete",
                neonMat = "MI_Emit_NeonAmber", frameMat = "MI_Int_Orange", signMat = "MI_ShopSign_SUPPLY"
            },
            // Suburbs street A (x = -160), west side lot between the houses at z = -525 and z = -558. W 12, D 9.6.
            new BuildingSpec
            {
                id = "Home", title = "HOME", kind = BuildingKind.House, doorPrompt = "open the front door of the house",
                cx = -180f, cz = -541f, yaw = 90f, w = 12f, d = 9.6f, wallTop = 3.45f, ceilH = 3.0f,
                doorW = 1.7f, doorH = 2.4f, doorX = 0f, apronOut = 7.6f,
                winLX0 = -4.5f, winLX1 = -2.7f, winRX0 = 2.7f, winRX1 = 4.5f, winY0 = 0.95f, winY1 = 2.35f, signW = 1.4f,
                extMat = "MI_Siding_Sky", floorMat = "MI_Int_WoodFloor", wallMat = "MI_Int_Wall", roofMat = "MI_Roof_Slate",
                neonMat = "MI_Emit_NeonAmber", frameMat = "MI_House_Door", signMat = "MI_ShopSign_HOME", house = true
            },
        };
        foreach (BuildingSpec s in specs) BuildOneBuilding(root, s);
        Debug.Log("[ViceCity] enterable buildings built: " + specs.Length);
    }

    // ================================================================ house outside (yard, porch, mailbox)

    static void BuildHomeOutside(Chunk c, BuildingSpec s)
    {
        float W2 = s.w * 0.5f, D2 = s.d * 0.5f;
        float yard = s.apronOut;   // 7.6 m from the front wall to the sidewalk edge
        // lawn from the house to the sidewalk, top flush with the sidewalk (local y = 0)
        BoxE(c, "MI_Grass", -W2 - 0.6f, W2 + 0.6f, -0.32f, 0f, D2, D2 + yard, 2.5f, 2.5f, "MI_Grass");
        // paved walkway from the porch to the sidewalk and the porch floor
        IntBox(c, "MI_Paving", -0.95f, 0.95f, 0f, 0.025f, D2, D2 + yard);
        IntBox(c, "MI_Paving", -1.65f, 1.65f, 0f, 0.03f, D2, D2 + 1.35f);

        // porch posts and roof
        IntBox(c, "MI_Trim_White", -1.56f, -1.42f, 0f, 2.72f, D2 + 0.95f, D2 + 1.09f);
        IntBox(c, "MI_Trim_White", 1.42f, 1.56f, 0f, 2.72f, D2 + 0.95f, D2 + 1.09f);
        IntBox(c, "MI_Trim_White", -1.70f, -1.30f, 2.60f, 2.72f, D2 + 0.9f, D2 + 1.2f);
        IntBox(c, "MI_Trim_White", 1.30f, 1.70f, 2.60f, 2.72f, D2 + 0.9f, D2 + 1.2f);
        BoxE(c, s.roofMat, -1.86f, 1.86f, 2.72f, 2.90f, D2 - 0.05f, D2 + 1.28f, 3f, 3f);
        // porch fascia with the HOME plaque
        IntBox(c, "MI_Trim_White", -1.88f, 1.88f, 2.54f, 2.98f, D2 + 1.24f, D2 + 1.34f);
        LabelQuad(c, s.signMat, new Vector3(0f, 2.76f, D2 + 1.355f), Vector3.forward, 1.4f, 0.35f);
        // porch side railings
        IntBox(c, "MI_Trim_White", -1.5f, -1.44f, 0.82f, 0.90f, D2 + 0.05f, D2 + 1.0f);
        IntBox(c, "MI_Trim_White", 1.44f, 1.5f, 0.82f, 0.90f, D2 + 0.05f, D2 + 1.0f);
        for (int i = 0; i < 4; i++)
        {
            float pz = D2 + 0.16f + i * 0.24f;
            IntBox(c, "MI_Trim_White", -1.49f, -1.45f, 0.03f, 0.82f, pz, pz + 0.04f);
            IntBox(c, "MI_Trim_White", 1.45f, 1.49f, 0.03f, 0.82f, pz, pz + 0.04f);
        }

        // mailbox by the sidewalk
        float mx = 1.75f, mz = D2 + yard - 0.75f;
        IntBox(c, "MI_WoodDark", mx - 0.045f, mx + 0.045f, 0f, 1.05f, mz - 0.045f, mz + 0.045f);
        IntBox(c, "MI_Int_Red", mx - 0.19f, mx + 0.19f, 1.05f, 1.32f, mz - 0.15f, mz + 0.24f);
        IntBox(c, "MI_Int_Yellow", mx + 0.19f, mx + 0.21f, 1.18f, 1.34f, mz - 0.02f, mz + 0.06f);

        // flower beds under the two front windows (low hedge boxes with coloured blooms)
        for (int side = -1; side <= 1; side += 2)
        {
            float bx0 = side < 0 ? s.winLX0 - 0.1f : s.winRX0 - 0.1f;
            float bx1 = side < 0 ? s.winLX1 + 0.1f : s.winRX1 + 0.1f;
            IntBox(c, "MI_Ext_Brick", bx0, bx1, 0f, 0.28f, D2, D2 + 0.5f);
            IntBox(c, "MI_Hedge", bx0 + 0.06f, bx1 - 0.06f, 0.28f, 0.5f, D2 + 0.06f, D2 + 0.44f);
            for (int i = 0; i < 5; i++)
            {
                float fx = Mathf.Lerp(bx0 + 0.25f, bx1 - 0.25f, i / 4f);
                string fm = i % 2 == 0 ? "MI_Int_Pink" : "MI_Int_Yellow";
                IntBox(c, fm, fx - 0.07f, fx + 0.07f, 0.5f, 0.6f, D2 + 0.2f, D2 + 0.34f);
            }
        }
    }

    // ================================================================ ARMORY (gun store)

    static void FurnishArmory(Chunk c, BuildingSpec s)
    {
        float hw = s.w * 0.5f - IntT, hd = s.d * 0.5f - IntT;   // 6.7, 5.7
        float cy = s.ceilH;

        // ---- glass gun counter in front of the entrance (spot at 0.3, 2.5 looks at it)
        IntBox(c, "MI_Int_Black", -3.15f, 3.15f, 0f, 0.08f, 0.97f, 1.55f);
        IntBox(c, "MI_Int_Dark", -3.1f, 3.1f, 0.08f, 0.9f, 0.95f, 1.55f);
        IntBox(c, "MI_Int_Red", -2.85f, 2.85f, 0.16f, 0.76f, 1.55f, 1.585f);
        IntBox(c, "MI_Int_Metal", -2.85f, 2.85f, 0.40f, 0.45f, 1.585f, 1.60f);
        IntBox(c, "MI_Int_Red", -3.22f, 3.22f, 0.9f, 0.96f, 0.9f, 1.6f);
        // glass case
        IntBox(c, "MI_Int_GlassLight", -3.1f, 3.1f, 0.96f, 1.32f, 1.55f, 1.58f);
        IntBox(c, "MI_Int_GlassLight", -3.1f, 3.1f, 0.96f, 1.32f, 0.92f, 0.95f);
        IntBox(c, "MI_Int_GlassLight", -3.1f, 3.1f, 1.32f, 1.35f, 0.92f, 1.58f);
        IntBox(c, "MI_Int_Metal", -3.14f, -3.08f, 0.9f, 1.35f, 0.9f, 1.6f);
        IntBox(c, "MI_Int_Metal", 3.08f, 3.14f, 0.9f, 1.35f, 0.9f, 1.6f);
        // guns inside the display case
        GunProp(c, -2.05f, 1.03f, 1.25f, 0.66f, 0f, false);
        GunProp(c, 0f, 1.03f, 1.25f, 0.62f, 0f, false);
        GunProp(c, 2.05f, 1.03f, 1.25f, 0.72f, 0f, true);
        // register on the case top
        CashRegister(c, -2.25f, 1.22f, 1.35f, new Vector3(0f, 0f, 1f));
        // small promo boxes on the case (ammo)
        IntBox(c, "MI_Int_Olive", 1.5f, 1.95f, 1.35f, 1.47f, 1.02f, 1.4f);
        IntBox(c, "MI_Int_Cardboard", 2.05f, 2.5f, 1.35f, 1.5f, 1.05f, 1.4f);

        // ---- back wall: gun racks and a low cabinet
        IntBox(c, "MI_Int_Dark", -4.7f, 4.7f, 0f, 0.9f, -hd, -hd + 0.55f, "MI_Int_CounterTop");
        IntBox(c, "MI_Int_Metal", -4.5f, -2.3f, 0.52f, 0.56f, -hd + 0.55f, -hd + 0.57f);
        IntBox(c, "MI_Int_Metal", -0.1f, 2.1f, 0.52f, 0.56f, -hd + 0.55f, -hd + 0.57f);
        IntBox(c, "MI_Int_WallDark", -4.7f, 4.7f, 0.95f, 2.8f, -hd, -hd + 0.06f);
        IntBox(c, "MI_Int_Metal", -4.7f, 4.7f, 1.62f, 1.67f, -hd + 0.06f, -hd + 0.11f);
        IntBox(c, "MI_Int_Metal", -4.7f, 4.7f, 2.26f, 2.31f, -hd + 0.06f, -hd + 0.11f);
        IntBox(c, "MI_Emit_NeonRed", -4.7f, 4.7f, 2.84f, 2.9f, -hd + 0.06f, -hd + 0.12f);
        // guns on the rack (two rows)
        GunProp(c, -3.45f, 1.95f, -hd + 0.17f, 0.96f, 0f, true);
        GunProp(c, -1.75f, 1.95f, -hd + 0.17f, 0.9f, 0f, false);
        GunProp(c, 0.25f, 1.95f, -hd + 0.17f, 1.02f, 0f, true);
        GunProp(c, 2.3f, 1.95f, -hd + 0.17f, 0.88f, 0f, false);
        GunProp(c, 3.95f, 1.95f, -hd + 0.17f, 0.94f, 0f, true);
        GunProp(c, -3.1f, 2.57f, -hd + 0.17f, 0.9f, 0f, false);
        GunProp(c, -1.2f, 2.57f, -hd + 0.17f, 0.98f, 0f, true);
        GunProp(c, 1.0f, 2.57f, -hd + 0.17f, 0.86f, 0f, false);
        GunProp(c, 3.0f, 2.57f, -hd + 0.17f, 1.0f, 0f, true);
        // ammo crates on the low cabinet
        IntBox(c, "MI_Int_Olive", -4.35f, -3.75f, 0.9f, 1.18f, -hd + 0.08f, -hd + 0.48f);
        IntBox(c, "MI_Int_Olive", -3.65f, -3.05f, 0.9f, 1.14f, -hd + 0.08f, -hd + 0.48f);
        IntBox(c, "MI_Int_Cardboard", 3.2f, 3.9f, 0.9f, 1.2f, -hd + 0.06f, -hd + 0.46f);

        // ---- left wall: ammo and gear shelving
        ShelfRunZ(c, -hw, 0.55f, 1, -4.9f, -0.4f, 2.15f, 4, 11, AmmoMats);

        // ---- right wall: two glass pistol cabinets and a tall gear shelf
        for (int i = 0; i < 2; i++)
        {
            float z0 = -4.5f + i * 1.75f, z1 = z0 + 1.6f;
            float x0 = hw - 0.55f;
            IntBox(c, "MI_Int_Dark", x0, hw, 0f, 0.9f, z0, z1, "MI_Int_CounterTop");
            IntBox(c, "MI_Int_GlassLight", x0 + 0.02f, x0 + 0.05f, 0.9f, 1.55f, z0, z1);
            IntBox(c, "MI_Int_GlassLight", x0, hw, 1.55f, 1.58f, z0, z1);
            IntBox(c, "MI_Int_Dark", x0, hw, 0.9f, 0.95f, z0, z1);
            IntBox(c, "MI_Int_Dark", x0, hw, 0.9f, 1.58f, z0, z0 + 0.04f);
            IntBox(c, "MI_Int_Dark", x0, hw, 0.9f, 1.58f, z1 - 0.04f, z1);
            GunProp(c, hw - 0.3f, 1.06f, (z0 + z1) * 0.5f - 0.36f, 0.44f, 90f, false);
            GunProp(c, hw - 0.3f, 1.06f, (z0 + z1) * 0.5f + 0.36f, 0.46f, 90f, false);
        }
        ShelfRunZ(c, hw, 0.5f, -1, 0.4f, 3.9f, 2.1f, 4, 17, AmmoMats);
        // sale poster board between the cabinets and the shelf
        IntBox(c, "MI_Emit_NeonAmber", hw - 0.02f, hw - 0.005f, 2.35f, 2.45f, -0.6f, 0.1f);

        // ---- crates near the entrance (front-left corner)
        IntBox(c, "MI_Int_Olive", -hw + 0.15f, -hw + 0.85f, 0f, 0.5f, 3.5f, 4.25f);
        IntBox(c, "MI_Int_Cardboard", -hw + 0.2f, -hw + 0.8f, 0.5f, 0.92f, 3.6f, 4.15f);
        IntBox(c, "MI_Int_Olive", -hw + 0.95f, -hw + 1.55f, 0f, 0.42f, 3.75f, 4.35f);
        // target dummy poster on the left wall near the door
        IntBox(c, "MI_Int_Cream", -hw + 0.01f, -hw + 0.04f, 1.0f, 2.3f, 1.4f, 2.2f);
        IntBox(c, "MI_Int_Red", -hw + 0.04f, -hw + 0.055f, 1.35f, 1.95f, 1.62f, 1.98f);
        IntBox(c, "MI_Int_Black", -hw + 0.055f, -hw + 0.065f, 1.48f, 1.82f, 1.70f, 1.90f);

        CeilPanel(c, -2.8f, 1.5f, cy, 1.1f, 2.4f);
        CeilPanel(c, 2.8f, 1.5f, cy, 1.1f, 2.4f);
        CeilPanel(c, 0f, -3.3f, cy, 1.1f, 2.2f);
    }

    // ================================================================ CLOTHES (clothing store)

    static void FurnishClothes(Chunk c, BuildingSpec s)
    {
        float hw = s.w * 0.5f - IntT, hd = s.d * 0.5f - IntT;   // 6.2, 4.7
        float cy = s.ceilH;

        // ---- checkout desk along the back wall on the right (spot at 4.2, -2.7)
        IntBox(c, "MI_Int_White", 2.9f, 5.9f, 0f, 1.0f, -hd, -hd + 0.7f);
        IntBox(c, "MI_Int_Pink", 2.9f, 5.9f, 0.86f, 1.0f, -hd + 0.7f, -hd + 0.73f);
        IntBox(c, "MI_Int_CounterTop", 2.84f, 5.96f, 1.0f, 1.05f, -hd - 0.0f, -hd + 0.78f);
        CashRegister(c, 5.3f, -hd + 0.38f, 1.05f, new Vector3(0f, 0f, 1f));
        // folded stack and gift boxes on the desk
        IntBox(c, "MI_Int_Teal", 3.2f, 3.75f, 1.05f, 1.17f, -hd + 0.2f, -hd + 0.55f);
        IntBox(c, "MI_Int_Pink", 3.28f, 3.7f, 1.17f, 1.27f, -hd + 0.24f, -hd + 0.5f);
        IntBox(c, "MI_Int_Gold", 4.35f, 4.6f, 1.05f, 1.22f, -hd + 0.24f, -hd + 0.5f);
        // large mirror behind the desk
        IntBox(c, "MI_Int_Mirror", 3.3f, 5.5f, 1.25f, 2.5f, -hd + 0.02f, -hd + 0.05f);
        IntBox(c, "MI_Int_Gold", 3.24f, 5.56f, 1.19f, 1.25f, -hd + 0.01f, -hd + 0.07f);
        IntBox(c, "MI_Int_Gold", 3.24f, 5.56f, 2.5f, 2.56f, -hd + 0.01f, -hd + 0.07f);

        // ---- back wall shelves with folded clothes (left of the desk)
        ShelfRunX(c, -hd, 0.45f, 1, -hw, 2.55f, 2.05f, 4, 31, ClothMats);
        IntBox(c, "MI_Emit_NeonPink", -hw, 2.55f, 2.12f, 2.2f, -hd + 0.02f, -hd + 0.08f);

        // ---- clothing racks
        ClothesRackZ(c, -hw + 0.45f, -4.1f, 0.3f, 101);      // left wall
        ClothesRackZ(c, -2.55f, -2.7f, 1.7f, 107);            // centre aisle island
        ClothesRackZ(c, hw - 0.45f, 0.5f, 3.6f, 113);         // right wall, front

        // ---- mannequins in the shop windows
        Mannequin(c, -4.2f, 3.55f, "MI_Int_Teal", "MI_CarPaint_Navy");
        Mannequin(c, -3.05f, 3.75f, "MI_Int_Red", "MI_Int_Cream");
        Mannequin(c, 3.25f, 3.6f, "MI_Int_Gold", "MI_Int_Black");
        Mannequin(c, 4.4f, 3.75f, "MI_Int_Purple", "MI_Int_Cream");

        // low display table with folded outfits in the middle front
        IntBox(c, "MI_Int_White", -1.5f, 0.3f, 0.0f, 0.55f, 2.5f, 3.3f, "MI_Int_CounterTop");
        IntBox(c, "MI_Int_Teal", -1.35f, -0.85f, 0.55f, 0.67f, 2.62f, 3.18f);
        IntBox(c, "MI_Int_Pink", -0.75f, -0.25f, 0.55f, 0.67f, 2.62f, 3.18f);
        IntBox(c, "MI_Int_Gold", -1.1f, -0.55f, 0.67f, 0.78f, 2.7f, 3.1f);

        // fitting room curtain (right wall, back) - a closed striped curtain panel
        IntBox(c, "MI_Int_Purple", hw - 0.5f, hw - 0.44f, 0.05f, 2.15f, -3.9f, -2.0f);
        IntBox(c, "MI_Int_Gold", hw - 0.52f, hw - 0.42f, 2.12f, 2.18f, -3.95f, -1.95f);
        IntBox(c, "MI_Int_Black", hw - 0.60f, hw - 0.44f, 0.0f, 0.05f, -4.0f, -1.95f);

        // ---- ceiling
        CeilPanel(c, -3.0f, 1.3f, cy, 1.1f, 2.4f);
        CeilPanel(c, 3.0f, 1.3f, cy, 1.1f, 2.4f);
        CeilPanel(c, 0f, -3.1f, cy, 1.1f, 2.2f);
        // neon accent strips inside, above the shop windows
        IntBox(c, "MI_Emit_NeonPink", -hw + 0.3f, s.winLX1 - 0.2f, 2.74f, 2.8f, hd - 0.1f, hd - 0.05f);
        IntBox(c, "MI_Emit_NeonPink", s.winRX0 + 0.2f, hw - 0.3f, 2.74f, 2.8f, hd - 0.1f, hd - 0.05f);
    }

    // ================================================================ MARKET (general store, Suburbs)

    static void FurnishMarket(Chunk c, BuildingSpec s)
    {
        float hw = s.w * 0.5f - IntT, hd = s.d * 0.5f - IntT;   // 7.7, 5.7
        float cy = s.ceilH;

        // ---- checkout counter, back right (spot at 5.3, -3.2)
        IntBox(c, "MI_Int_White", 3.9f, 7.0f, 0f, 0.95f, -hd, -hd + 0.85f);
        IntBox(c, "MI_Int_Green", 3.9f, 7.0f, 0.62f, 0.85f, -hd + 0.85f, -hd + 0.89f);
        IntBox(c, "MI_Int_CounterTop", 3.84f, 7.06f, 0.95f, 1.01f, -hd, -hd + 0.93f);
        CashRegister(c, 6.2f, -hd + 0.45f, 1.01f, new Vector3(0f, 0f, 1f));
        // little conveyor belt strip and basket stack
        IntBox(c, "MI_Int_Black", 4.25f, 5.45f, 1.01f, 1.035f, -hd + 0.22f, -hd + 0.68f);
        IntBox(c, "MI_Int_Red", 4.4f, 4.95f, 1.01f, 1.28f, -hd + 0.16f, -hd + 0.62f);
        IntBox(c, "MI_Int_Red", 4.44f, 4.91f, 1.28f, 1.32f, -hd + 0.2f, -hd + 0.58f);

        // ---- two double-sided aisle shelves
        GondolaZ(c, -4.1f, -3.0f, 2.5f, 1.75f, 4, 41, ProductMats);
        GondolaZ(c, -1.1f, -3.0f, 2.5f, 1.75f, 4, 43, ProductMats);

        // ---- left wall: chilled drinks / dairy shelves with a cyan header light
        ShelfRunZ(c, -hw, 0.6f, 1, -5.0f, -1.3f, 2.05f, 4, 47, ColdMats);
        IntBox(c, "MI_Emit_NeonCyan", -hw + 0.02f, -hw + 0.08f, 2.1f, 2.2f, -5.0f, -1.3f);

        // ---- right wall shelves (back part) and the produce stand (front part)
        ShelfRunZ(c, hw, 0.5f, -1, -4.2f, -0.6f, 2.0f, 4, 53, ProductMats);
        IntBox(c, "MI_Int_CounterTop", 4.6f, 7.15f, 0f, 0.78f, 0.5f, 2.0f, "MI_Int_CounterTop");
        IntBox(c, "MI_WoodDark", 4.75f, 7.0f, 0.78f, 0.9f, 0.6f, 1.9f, "MI_Wood");
        string[] fruit = { "MI_Int_Red", "MI_Int_Orange", "MI_Int_Yellow", "MI_Int_Green", "MI_Int_Purple", "MI_Int_Pink" };
        for (int i = 0; i < 6; i++)
        {
            float fx = 4.85f + (i % 3) * 0.72f, fz = 0.78f + (i / 3) * 0.55f;
            IntBox(c, "MI_Int_Cardboard", fx - 0.28f, fx + 0.28f, 0.9f, 1.0f, fz - 0.2f, fz + 0.2f);
            IntBox(c, fruit[i], fx - 0.24f, fx + 0.24f, 1.0f, 1.16f, fz - 0.16f, fz + 0.16f);
        }

        // ---- freezer chest near the front-left
        IntBox(c, "MI_Int_White", -6.7f, -4.7f, 0f, 0.82f, 2.5f, 3.6f);
        IntBox(c, "MI_Int_Blue", -6.7f, -4.7f, 0.82f, 0.88f, 2.5f, 3.6f);
        IntBox(c, "MI_Int_GlassLight", -6.55f, -4.85f, 0.88f, 0.91f, 2.6f, 3.5f);
        IntBox(c, "MI_Int_White", -6.72f, -4.68f, 0.3f, 0.45f, 3.6f, 3.64f);

        // ---- back wall: stock shelves and a staff door
        ShelfRunX(c, -hd, 0.5f, 1, -2.7f, 3.3f, 2.1f, 4, 59, ProductMats);
        IntBox(c, "MI_Int_Metal", 3.75f, 4.75f, 0f, 2.15f, -hd, -hd + 0.06f);
        IntBox(c, "MI_Int_Dark", 3.8f, 4.7f, 0.02f, 2.1f, -hd + 0.06f, -hd + 0.09f);
        IntBox(c, "MI_Chrome", 4.55f, 4.62f, 0.98f, 1.08f, -hd + 0.09f, -hd + 0.14f);

        // ceiling light panels
        CeilPanel(c, -4.2f, 1.9f, cy, 1.1f, 2.4f);
        CeilPanel(c, 0f, 1.9f, cy, 1.1f, 2.4f);
        CeilPanel(c, 4.2f, 1.9f, cy, 1.1f, 2.4f);
        CeilPanel(c, -1.5f, -3.5f, cy, 1.1f, 2.2f);
        CeilPanel(c, 2.5f, -3.5f, cy, 1.1f, 2.2f);
    }

    // ================================================================ SUPPLY (general store, Docks)

    static void FurnishSupply(Chunk c, BuildingSpec s)
    {
        float hw = s.w * 0.5f - IntT, hd = s.d * 0.5f - IntT;   // 6.7, 5.2
        float cy = s.ceilH;

        // ---- checkout counter along the left wall (spot at -4.1, -1.8)
        IntBox(c, "MI_Int_Cabinet", -hw, -hw + 0.85f, 0f, 0.92f, -3.5f, -0.2f);
        IntBox(c, "MI_Int_Orange", -hw + 0.85f, -hw + 0.89f, 0.6f, 0.82f, -3.5f, -0.2f);
        IntBox(c, "MI_Int_CounterTop", -hw, -hw + 0.95f, 0.92f, 0.98f, -3.56f, -0.14f);
        CashRegister(c, -hw + 0.48f, -2.8f, 0.98f, new Vector3(1f, 0f, 0f));
        IntBox(c, "MI_Int_Cardboard", -hw + 0.2f, -hw + 0.75f, 0.98f, 1.2f, -1.5f, -0.95f);
        IntBox(c, "MI_Int_Orange", -hw + 0.25f, -hw + 0.7f, 1.2f, 1.32f, -1.42f, -1.03f);
        IntBox(c, "MI_Emit_NeonCyan", -hw + 0.02f, -hw + 0.08f, 2.25f, 2.35f, -3.6f, -0.1f);

        // ---- two double-sided tool shelves in the middle
        GondolaZ(c, -2.3f, -4.3f, 1.3f, 1.8f, 4, 61, HardwareMats);
        GondolaZ(c, 1.9f, -4.3f, 1.3f, 1.8f, 4, 63, HardwareMats);

        // ---- back wall shelving and barrels in the back-left corner
        ShelfRunX(c, -hd, 0.55f, 1, -0.9f, 5.3f, 2.2f, 5, 67, HardwareMats);
        Cyl(c, "MI_Int_Blue", -5.95f, -4.45f, 0f, 0.92f, 0.3f, 0.3f, 12);
        Cyl(c, "MI_Int_Red", -5.25f, -4.6f, 0f, 0.92f, 0.3f, 0.3f, 12);
        Cyl(c, "MI_Int_Olive", -5.6f, -3.95f, 0.92f, 1.84f, 0.28f, 0.28f, 12);

        // ---- right wall: drinks shelf (front) and a gear shelf (back)
        ShelfRunZ(c, hw, 0.6f, -1, 1.2f, 4.6f, 2.05f, 4, 71, ColdMats);
        IntBox(c, "MI_Emit_NeonCyan", hw - 0.08f, hw - 0.02f, 2.1f, 2.2f, 1.2f, 4.6f);
        ShelfRunZ(c, hw, 0.5f, -1, -4.3f, -0.8f, 2.0f, 4, 73, HardwareMats);

        // ---- crates near the entrance (front-left)
        IntBox(c, "MI_Int_Olive", -hw + 0.2f, -hw + 0.95f, 0f, 0.55f, 2.9f, 3.7f);
        IntBox(c, "MI_Int_Cardboard", -hw + 0.25f, -hw + 0.9f, 0.55f, 1.0f, 3.0f, 3.6f);
        IntBox(c, "MI_Int_Cardboard", -hw + 1.05f, -hw + 1.7f, 0f, 0.48f, 3.1f, 3.85f);
        IntBox(c, "MI_Int_Orange", -hw + 1.1f, -hw + 1.65f, 0.48f, 0.72f, 3.2f, 3.75f);

        // tools on the wall by the door (right pier)
        IntBox(c, "MI_Int_Metal", 3.0f, 3.6f, 1.3f, 2.3f, hd - 0.08f, hd - 0.02f);
        Cyl(c, "MI_Int_Red", 3.3f, hd - 0.12f, 1.4f, 2.2f, 0.035f, 0.035f, 8);

        CeilPanel(c, -3.0f, 2.0f, cy, 1.1f, 2.4f);
        CeilPanel(c, 3.0f, 2.0f, cy, 1.1f, 2.4f);
        CeilPanel(c, 0f, -3.2f, cy, 1.1f, 2.2f);
    }

    // ================================================================ HOME (enterable house)

    static void FurnishHome(Chunk c, BuildingSpec s)
    {
        float hw = s.w * 0.5f - IntT, hd = s.d * 0.5f - IntT;   // 5.7, 4.5
        float cy = s.ceilH;

        // ---------------- bedroom (right side) ----------------
        // bed: headboard on the back wall, foot toward the room (spot at 2.0, -1.75)
        IntBox(c, "MI_WoodDark", 0.9f, 3.1f, 0f, 1.05f, -hd, -hd + 0.1f);
        IntBox(c, "MI_WoodDark", 0.95f, 3.05f, 0f, 0.34f, -hd + 0.1f, -2.35f);
        IntBox(c, "MI_Int_White", 1.0f, 3.0f, 0.34f, 0.62f, -hd + 0.12f, -2.4f);
        IntBox(c, "MI_Int_Sofa", 1.0f, 3.0f, 0.62f, 0.7f, -3.55f, -2.44f, "MI_Int_Sofa");
        IntBox(c, "MI_Int_White", 1.15f, 1.92f, 0.62f, 0.76f, -hd + 0.2f, -3.85f);
        IntBox(c, "MI_Int_White", 2.08f, 2.85f, 0.62f, 0.76f, -hd + 0.2f, -3.85f);
        IntBox(c, "MI_Int_Cream", 1.0f, 3.0f, 0.5f, 0.64f, -4.1f, -3.5f, "MI_Int_Cream");
        IntBox(c, "MI_Int_Red", 1.0f, 3.0f, 0.64f, 0.72f, -3.35f, -2.42f, "MI_Int_Red");
        // nightstand with a warm lamp
        IntBox(c, "MI_WoodDark", 3.2f, 3.85f, 0f, 0.55f, -hd, -3.85f, "MI_Wood");
        IntBox(c, "MI_Wood", 3.26f, 3.79f, 0.3f, 0.44f, -3.845f, -3.83f);
        IntBox(c, "MI_Int_Metal", 3.42f, 3.62f, 0.55f, 0.75f, -4.3f, -4.1f);
        Cyl(c, "MI_Emit_Panel", 3.52f, -4.2f, 0.73f, 0.96f, 0.15f, 0.09f, 12);
        // rug beside the bed
        IntBox(c, "MI_Int_Red", 1.0f, 3.4f, 0f, 0.016f, -2.14f, -1.1f, "MI_Int_Red");
        // wardrobe on the right wall (spot at 4.15, -3.2)
        IntBox(c, "MI_WoodDark", hw - 0.66f, hw, 0f, 2.25f, -3.62f, -1.4f);
        IntBox(c, "MI_WoodDark", hw - 0.7f, hw, 2.25f, 2.33f, -3.66f, -1.36f);
        IntBox(c, "MI_Wood", hw - 0.69f, hw - 0.66f, 0.1f, 2.15f, -3.56f, -2.55f);
        IntBox(c, "MI_Wood", hw - 0.69f, hw - 0.66f, 0.1f, 2.15f, -2.47f, -1.46f);
        IntBox(c, "MI_Int_Gold", hw - 0.72f, hw - 0.69f, 0.95f, 1.25f, -2.62f, -2.58f);
        IntBox(c, "MI_Int_Gold", hw - 0.72f, hw - 0.69f, 0.95f, 1.25f, -2.44f, -2.4f);

        // ---------------- kitchen (back-left) ----------------
        // base cabinets and worktop along the back wall
        IntBox(c, "MI_Int_Black", -hw, -0.3f, 0f, 0.08f, -hd, -hd + 0.6f);
        IntBox(c, "MI_Int_Cabinet", -hw, -0.3f, 0.08f, 0.84f, -hd, -hd + 0.58f);
        IntBox(c, "MI_Int_CounterTop", -hw, -0.24f, 0.84f, 0.9f, -hd, -hd + 0.66f);
        // cabinet doors seams
        for (int i = 0; i < 5; i++)
        {
            float dxs = -hw + 0.55f + i * 1.05f;
            IntBox(c, "MI_Wood", dxs, dxs + 0.06f, 0.2f, 0.78f, -hd + 0.58f, -hd + 0.61f);
        }
        // sink + faucet
        IntBox(c, "MI_Int_Metal", -4.6f, -3.8f, 0.9f, 0.925f, -hd + 0.08f, -hd + 0.58f);
        IntBox(c, "MI_Int_Black", -4.5f, -3.9f, 0.9f, 0.93f, -hd + 0.16f, -hd + 0.5f);
        IntBox(c, "MI_Chrome", -4.26f, -4.2f, 0.9f, 1.14f, -hd + 0.04f, -hd + 0.09f);
        IntBox(c, "MI_Chrome", -4.26f, -4.2f, 1.09f, 1.14f, -hd + 0.04f, -hd + 0.32f);
        // stove + oven + range hood
        IntBox(c, "MI_Int_Black", -2.6f, -1.65f, 0.9f, 0.94f, -hd + 0.02f, -hd + 0.62f);
        Cyl(c, "MI_Int_Metal", -2.32f, -hd + 0.22f, 0.94f, 0.955f, 0.09f, 0.09f, 12);
        Cyl(c, "MI_Int_Metal", -1.92f, -hd + 0.22f, 0.94f, 0.955f, 0.09f, 0.09f, 12);
        Cyl(c, "MI_Int_Metal", -2.32f, -hd + 0.47f, 0.94f, 0.955f, 0.09f, 0.09f, 12);
        Cyl(c, "MI_Int_Metal", -1.92f, -hd + 0.47f, 0.94f, 0.955f, 0.09f, 0.09f, 12);
        IntBox(c, "MI_Int_Black", -2.56f, -1.69f, 0.14f, 0.74f, -hd + 0.585f, -hd + 0.605f);
        IntBox(c, "MI_Chrome", -2.5f, -1.75f, 0.66f, 0.7f, -hd + 0.605f, -hd + 0.65f);
        IntBox(c, "MI_Int_Metal", -2.7f, -1.55f, 1.72f, 1.88f, -hd, -hd + 0.52f);
        IntBox(c, "MI_Int_Metal", -2.28f, -1.97f, 1.88f, cy, -hd, -hd + 0.28f);
        // upper wall cabinets
        IntBox(c, "MI_Int_Cabinet", -hw, -4.75f, 1.55f, 2.35f, -hd, -hd + 0.34f);
        IntBox(c, "MI_Int_Cabinet", -1.5f, -0.3f, 1.55f, 2.35f, -hd, -hd + 0.34f);
        IntBox(c, "MI_Wood", -hw + 0.02f, -4.77f, 1.6f, 2.3f, -hd + 0.34f, -hd + 0.36f);
        IntBox(c, "MI_Wood", -1.48f, -0.32f, 1.6f, 2.3f, -hd + 0.34f, -hd + 0.36f);
        // kettle and jars on the worktop
        IntBox(c, "MI_Chrome", -3.5f, -3.25f, 0.9f, 1.08f, -hd + 0.15f, -hd + 0.4f);
        Cyl(c, "MI_Int_Red", -5.2f, -hd + 0.3f, 0.9f, 1.12f, 0.07f, 0.06f, 10);
        Cyl(c, "MI_Int_Yellow", -5.0f, -hd + 0.42f, 0.9f, 1.06f, 0.06f, 0.055f, 10);
        // fridge by the left wall
        IntBox(c, "MI_Int_Fridge", -hw, -hw + 0.76f, 0f, 1.9f, -3.78f, -2.98f);
        IntBox(c, "MI_Int_Metal", -hw + 0.76f, -hw + 0.79f, 1.22f, 1.25f, -3.76f, -3.0f);
        IntBox(c, "MI_Int_Metal", -hw + 0.76f, -hw + 0.8f, 0.95f, 1.5f, -3.1f, -3.06f);
        IntBox(c, "MI_Int_Metal", -hw + 0.76f, -hw + 0.8f, 0.9f, 1.3f, -3.42f, -3.38f);
        // dining table and two chairs
        IntBox(c, "MI_WoodDark", -3.6f, -2.2f, 0.68f, 0.74f, -1.9f, -0.75f, "MI_Wood");
        IntBox(c, "MI_WoodDark", -3.52f, -3.46f, 0f, 0.68f, -1.82f, -1.76f);
        IntBox(c, "MI_WoodDark", -2.34f, -2.28f, 0f, 0.68f, -1.82f, -1.76f);
        IntBox(c, "MI_WoodDark", -3.52f, -3.46f, 0f, 0.68f, -0.89f, -0.83f);
        IntBox(c, "MI_WoodDark", -2.34f, -2.28f, 0f, 0.68f, -0.89f, -0.83f);
        Cyl(c, "MI_Int_White", -2.95f, -1.32f, 0.74f, 0.78f, 0.16f, 0.2f, 12);
        IntBox(c, "MI_Int_Orange", -3.1f, -2.95f, 0.78f, 0.84f, -1.42f, -1.28f);
        Chair(c, -2.9f, -2.22f, 0f);
        Chair(c, -1.78f, -1.32f, 270f);

        // ---------------- living room (front-left) ----------------
        // sofa against the left wall, facing the TV
        IntBox(c, "MI_Int_Sofa", -hw, -4.78f, 0.12f, 0.42f, 0.3f, 2.7f);
        IntBox(c, "MI_Int_Sofa", -hw, -hw + 0.28f, 0.42f, 0.98f, 0.3f, 2.7f);
        IntBox(c, "MI_Int_Sofa", -hw, -4.78f, 0.42f, 0.64f, 0.26f, 0.52f);
        IntBox(c, "MI_Int_Sofa", -hw, -4.78f, 0.42f, 0.64f, 2.48f, 2.74f);
        IntBox(c, "MI_Int_Cream", -4.78f, -4.74f, 0.42f, 0.5f, 0.56f, 1.48f);
        IntBox(c, "MI_Int_Cream", -4.78f, -4.74f, 0.42f, 0.5f, 1.52f, 2.44f);
        IntBox(c, "MI_Int_Yellow", -5.4f, -4.95f, 0.5f, 0.82f, 0.62f, 0.95f);
        IntBox(c, "MI_Int_Orange", -5.4f, -4.95f, 0.5f, 0.82f, 2.0f, 2.35f);
        // coffee table
        IntBox(c, "MI_WoodDark", -3.95f, -2.95f, 0.36f, 0.42f, 1.0f, 2.0f, "MI_Wood");
        IntBox(c, "MI_WoodDark", -3.9f, -3.84f, 0f, 0.36f, 1.05f, 1.11f);
        IntBox(c, "MI_WoodDark", -3.06f, -3.0f, 0f, 0.36f, 1.05f, 1.11f);
        IntBox(c, "MI_WoodDark", -3.9f, -3.84f, 0f, 0.36f, 1.89f, 1.95f);
        IntBox(c, "MI_WoodDark", -3.06f, -3.0f, 0f, 0.36f, 1.89f, 1.95f);
        IntBox(c, "MI_Int_Teal", -3.7f, -3.3f, 0.42f, 0.47f, 1.25f, 1.6f);
        // TV stand and TV on the right wall (front part), screen faces the sofa
        IntBox(c, "MI_WoodDark", hw - 0.66f, hw, 0f, 0.5f, 0.6f, 2.6f, "MI_Wood");
        IntBox(c, "MI_Int_Black", hw - 0.42f, hw - 0.34f, 0.5f, 0.74f, 1.5f, 1.7f);
        IntBox(c, "MI_Int_Black", hw - 0.5f, hw - 0.38f, 0.74f, 1.58f, 1.0f, 2.2f);
        IntBox(c, "MI_Int_Screen", hw - 0.515f, hw - 0.495f, 0.8f, 1.52f, 1.06f, 2.14f);
        // rug in the living room
        IntBox(c, "MI_Int_Purple", -1.6f, 0.7f, 0f, 0.016f, -0.4f, 1.9f, "MI_Int_Purple");
        IntBox(c, "MI_Int_Purple", -1.25f, 0.35f, 0.016f, 0.02f, -0.05f, 1.55f, "MI_Int_Cream");
        // floor lamp in the front-left corner
        Cyl(c, "MI_Int_Metal", -5.2f, 3.75f, 0f, 0.04f, 0.17f, 0.17f, 12);
        Cyl(c, "MI_Int_Metal", -5.2f, 3.75f, 0.04f, 1.52f, 0.025f, 0.025f, 8);
        Cyl(c, "MI_Emit_Panel", -5.2f, 3.75f, 1.42f, 1.7f, 0.21f, 0.14f, 12);
        // plant by the front window (right of the door)
        Cyl(c, "MI_Int_Red", 2.25f, 3.95f, 0f, 0.32f, 0.14f, 0.17f, 10);
        Cyl(c, "MI_WoodDark", 2.25f, 3.95f, 0.32f, 1.0f, 0.035f, 0.03f, 6);
        Cyl(c, "MI_LeafDark", 2.25f, 3.95f, 0.85f, 1.5f, 0.32f, 0.05f, 8);
        // coat rack by the door (left side)
        Cyl(c, "MI_WoodDark", -1.35f, 4.05f, 0f, 0.04f, 0.19f, 0.19f, 10);
        Cyl(c, "MI_WoodDark", -1.35f, 4.05f, 0.04f, 1.78f, 0.03f, 0.03f, 8);
        IntBox(c, "MI_Int_Red", -1.62f, -1.42f, 1.15f, 1.68f, 3.92f, 4.02f);
        // wall clock and picture frames
        IntBox(c, "MI_Int_White", -0.52f, 0.12f, 2.35f, 2.85f, -hd + 0.01f, -hd + 0.04f);
        IntBox(c, "MI_Int_Black", -0.46f, 0.06f, 2.41f, 2.79f, -hd + 0.04f, -hd + 0.05f);
        IntBox(c, "MI_Int_Teal", -0.42f, 0.02f, 2.45f, 2.75f, -hd + 0.05f, -hd + 0.055f);
        IntBox(c, "MI_Int_Cream", -hw + 0.01f, -hw + 0.04f, 1.25f, 2.15f, -1.5f, -0.5f);
        IntBox(c, "MI_Int_Orange", -hw + 0.04f, -hw + 0.05f, 1.4f, 2.0f, -1.35f, -0.65f);

        // ---------------- ceiling lights ----------------
        CeilPanel(c, -2.8f, 1.7f, cy, 1.0f, 1.9f);
        CeilPanel(c, 2.6f, 1.4f, cy, 1.0f, 1.9f);
        CeilPanel(c, -3.0f, -2.6f, cy, 1.0f, 1.7f);
    }
}
