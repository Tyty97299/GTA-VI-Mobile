using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// v0.0.2 bigger map, part 2: Downtown (north) and Docks (west) district geometry.
public static partial class ViceCityBuilder
{
    static readonly string[] GlassMats = { "MI_Tower_Blue", "MI_Tower_Teal", "MI_Tower_Dark", "MI_Tower_Slate", "MI_Office_Cream", "MI_Office_Coral" };
    static readonly string[] ContainerMats = { "MI_Container_Orange", "MI_Container_Teal", "MI_Container_Blue", "MI_Container_Red", "MI_Container_Yellow", "MI_Container_Green", "MI_Container_White", "MI_Container_Maroon" };
    static readonly string[] SidingMats = { "MI_Siding_White", "MI_Siding_Aqua", "MI_Siding_Peach", "MI_Siding_Lemon", "MI_Siding_Lavender", "MI_Siding_Mint", "MI_Siding_Coral", "MI_Siding_Sky" };

    static void Curb(Chunk c, float x0, float x1, float z0, float z1, float topY = SY, string mat = "M_Concrete")
    {
        BoxE(c, mat, x0, x1, MapSlabTop, topY, z0, z1, 4f, 4f, null, 31);
    }

    static void Tree(Chunk c, float x, float z, float s, int seed, string leaf = "MI_TreeLeaf", float baseY = MapSlabTop)
    {
        Cyl(c, "MI_Wood", x, z, baseY, baseY + 2.6f * s, 0.24f * s, 0.16f * s, 6, 2f, 2f, false);
        Blob(c, leaf, x, baseY + 3.5f * s, z, 1.9f * s, 1.7f * s, 1.9f * s, 7, 3);
        float ox = ((seed % 3) - 1) * 0.9f * s, oz = (((seed / 3) % 3) - 1) * 0.9f * s;
        Blob(c, leaf, x + ox, baseY + 4.4f * s, z + oz, 1.25f * s, 1.15f * s, 1.25f * s, 6, 3);
    }

    static void StreetLamp(Chunk c, float x, float z, float yawDeg, float h = 7.6f, float baseY = SY)
    {
        Cyl(c, "MI_LampPost", x, z, baseY, baseY + h, 0.13f, 0.09f, 6, 1f, 1f, false);
        Vector3 d = Quaternion.Euler(0f, yawDeg, 0f) * Vector3.forward;
        Vector3 top = new Vector3(x, baseY + h, z);
        Vector3 arm = top + d * 2.3f + Vector3.up * 0.25f;
        Beam(c, "MI_LampPost", top, arm, 0.12f, 0.12f, 1f, 1f);
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        BoxFrame(c, "MI_Emit_LampWarm", arm - Vector3.up * 0.16f, q * Vector3.right, Vector3.up, d, 0.24f, 0.12f, 0.52f, 1f, 1f, null, null, 63);
    }

    static void Planter(Chunk c, float x0, float x1, float z0, float z1, float baseY = SY, float height = 0.62f)
    {
        BoxE(c, "MI_ConcretePanel", x0, x1, baseY, baseY + height, z0, z1, 3f, 1f, null, 63);
        BoxE(c, "MI_Hedge", x0 + 0.25f, x1 - 0.25f, baseY + height, baseY + height + 0.4f, z0 + 0.25f, z1 - 0.25f, 2f, 1f, null, 63);
    }

    /// <summary>Office / glass tower with a podium, optional setback crown, parapet, roof plant and antenna.</summary>
    static void TowerBox(Chunk c, float cx, float cz, float w, float d, float h, string mat, string baseMat, int seed)
    {
        float hw = w * 0.5f, hd = d * 0.5f;
        BoxE(c, baseMat, cx - hw - 1.4f, cx + hw + 1.4f, MapSlabTop, 7.5f, cz - hd - 1.4f, cz + hd + 1.4f, 12f, 12f, "MI_ConcretePanel", 62);
        float shaftTop = h > 62f ? h - 14f : h;
        BoxE(c, mat, cx - hw, cx + hw, 7.5f, shaftTop, cz - hd, cz + hd, 16f, 16f, "MI_ConcretePanel", 62);
        if (h > 62f)
        {
            float tw = hw * 0.68f, td = hd * 0.68f;
            BoxE(c, mat, cx - tw, cx + tw, shaftTop, h, cz - td, cz + td, 14f, 14f, "MI_ConcretePanel", 62);
            BoxE(c, "MI_ConcretePanel", cx - tw - 0.3f, cx + tw + 0.3f, h, h + 0.9f, cz - td - 0.3f, cz + td + 0.3f, 6f, 6f, null, 62);
            BoxE(c, "MI_ConcretePanel", cx - tw * 0.45f, cx + tw * 0.45f, h + 0.9f, h + 3.4f, cz - td * 0.45f, cz + td * 0.45f, 4f, 4f, "MI_MetalRoof", 62);
        }
        else
        {
            BoxE(c, "MI_ConcretePanel", cx - hw - 0.3f, cx + hw + 0.3f, h, h + 0.9f, cz - hd - 0.3f, cz + hd + 0.3f, 6f, 6f, null, 62);
            BoxE(c, "MI_ConcretePanel", cx - hw * 0.4f, cx + hw * 0.4f, h + 0.9f, h + 3.0f, cz - hd * 0.4f, cz + hd * 0.4f, 4f, 4f, "MI_MetalRoof", 62);
        }
        if (h > 86f)
        {
            float ax = cx + (seed % 2 == 0 ? hw * 0.25f : -hw * 0.25f), az = cz + (seed % 3 == 0 ? hd * 0.2f : -hd * 0.2f);
            Cyl(c, "MI_Chrome", ax, az, h + 1.0f, h + 21f, 0.28f, 0.10f, 6, 1f, 1f, false);
            Blob(c, "MI_Emit_RedLight", ax, h + 21.3f, az, 0.45f, 0.45f, 0.45f, 6, 3);
        }
    }

    // ================================================================ DOWNTOWN (north district)
    static void BuildDowntown(Transform parent, Transform propsRoot)
    {
        var c = NewChunk("Downtown");

        // ---- land: north slab from the bay (west) to the sea wall (east)
        Slab(c, "MI_Paving", -345f, 41f, 560f, 790f, MapSlabTop, -1.2f, 10f, 10f);
        // bay-edge parapet: keeps cars on the apron instead of sliding off into the bay
        BoxE(c, "MI_Concrete", -345.25f, -344.45f, MapSlabTop, 1.0f, 560f, 790f, 6f, 2f);

        // ---- Tower Street (x = -124), from the dead end at z 566 to the tower plaza at z 740
        RoadZ(c, -124f, 566f, 740f, false);
        Paint(c, LinePts(-124f, 566f, -124f, 616.5f, 2f));
        Paint(c, LinePts(-124f, 635.5f, -124f, 740f, 2f));
        WalkZ(c, -124f, 566f, 616.5f, 1); WalkZ(c, -124f, 566f, 616.5f, -1);
        WalkZ(c, -124f, 635.5f, 740f, 1); WalkZ(c, -124f, 635.5f, 740f, -1);

        // dead end: brick wall closing the street toward the old skyline, with a concrete cap
        BoxE(c, "MI_Brick", -138f, -110f, MapSlabTop, 3.4f, 564.2f, 565.6f, 6f, 6f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_ConcretePanel", -138.3f, -109.7f, 3.4f, 3.7f, 563.9f, 565.9f, 4f, 4f, null, 62);

        // zebra crossings at the avenue junction (J1)
        Zebra(c, -141.2f, 626f, 90f, RHalf);
        Zebra(c, -106.8f, 626f, 90f, RHalf);
        Zebra(c, -124f, 640.6f, 0f, RHalf);
        Zebra(c, -124f, 609.4f, 0f, RHalf);

        // ---- Vice Tower plaza: raised paving pad x -160..-88, z 740..790
        BoxE(c, "MI_Paving", -160f, -88f, MapSlabTop, SY, 740f, 790f, 6f, 6f, null, 31);
        Planter(c, -154f, -146f, 743f, 746f);
        Planter(c, -102f, -94f, 743f, 746f);
        Planter(c, -157f, -154f, 756f, 764f);
        Planter(c, -94f, -91f, 756f, 764f);
        Planter(c, -154f, -146f, 783f, 786f);
        Planter(c, -102f, -94f, 783f, 786f);

        // ---- Vice Tower (208 m): tiered art-deco setback tower, spire and beacon
        const float tx = -124f;
        BoxE(c, "MI_Office_Cream", -142f, -106f, SY, 12f, 750f, 776f, 12f, 12f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_Tower_Blue", -138f, -110f, 12f, 34f, 754f, 772f, 16f, 16f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_Tower_Dark", -134f, -114f, 34f, 86f, 757f, 769f, 16f, 16f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_Tower_Slate", -130f, -118f, 86f, 130f, 759.5f, 766.5f, 16f, 16f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_Tower_Blue", -127f, -121f, 130f, 156f, 761f, 765f, 12f, 12f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_ConcretePanel", -128.5f, -119.5f, 156f, 157f, 759.5f, 766.5f, 4f, 4f, "MI_MetalRoof", 62);
        Cyl(c, "MI_Chrome", tx, 763f, 157f, 208f, 1.25f, 0.22f, 8, 4f, 8f, false);
        Blob(c, "MI_Emit_RedLight", tx, 208.7f, 763f, 0.8f, 0.8f, 0.8f, 7, 4);
        // art-deco corner fins on the first glass tier
        foreach (float fx in new[] { -137.2f, -110.8f })
            foreach (float fz in new[] { 754.1f, 771.9f })
                BoxE(c, "MI_ConcretePanel", fx - 0.7f, fx + 0.7f, 12f, 34f, fz - 0.7f, fz + 0.7f, 2f, 8f, null, 62);
        // entrance canopy and glass doors on the south face
        BoxE(c, "MI_MetalRoof", -131f, -117f, 3.6f, 4.0f, 748.2f, 750.2f, 4f, 4f, "MI_MetalRoof", 62);
        BoxE(c, "MI_Glass", -129.5f, -118.5f, SY, 3.5f, 749.86f, 750.02f, 4f, 4f, null, 62);
        LabelQuad(c, "MI_Label_Tower", new Vector3(tx, 8.6f, 749.84f), Vector3.back, 25f, 25f / 7.5f);
        // flag poles at the plaza front
        foreach (float fx in new[] { -140f, -124f, -108f })
        {
            Cyl(c, "MI_Chrome", fx, 742.2f, SY, 9.6f, 0.09f, 0.06f, 6, 1f, 1f, false);
            BoxE(c, "MI_Cloth_Coral", fx + 0.05f, fx + 1.9f, 8.2f, 9.4f, 742.1f, 742.22f, 2f, 2f, null, 62);
        }

        // ---- towers: glass / office towers in rows north of the avenue, behind the south storefronts,
        // and along the south side west of Tower Street (the NE corner island stays clear of towers)
        var towers = new (float x, float z, float w, float d, float h, int m)[]
        {
            // south of the avenue (between the old skyline and the storefront row)
            (-97f, 588f, 24f, 28f, 58f, 0), (-65f, 588f, 26f, 28f, 42f, 5), (25f, 588f, 20f, 28f, 50f, 3),
            // south of the avenue, west of Tower Street (empty slab between the avenue and the old strip north end)
            (-166f, 590f, 28f, 30f, 64f, 4), (-204f, 590f, 30f, 30f, 88f, 3), (-235f, 590f, 22f, 30f, 54f, 5), (-322f, 590f, 26f, 30f, 70f, 1),
            // north of the avenue, first row
            (-322f, 672f, 28f, 36f, 56f, 0), (-286f, 672f, 30f, 36f, 88f, 3), (-248f, 672f, 32f, 36f, 48f, 4), (-206f, 672f, 34f, 36f, 112f, 2), (-168f, 672f, 32f, 36f, 70f, 1),
            (-86f, 672f, 30f, 36f, 78f, 1), (-48f, 672f, 32f, 36f, 98f, 0), (-10f, 672f, 32f, 36f, 54f, 5), (24f, 672f, 24f, 36f, 64f, 3),
            // far north row (leaves the tower plaza clear)
            (-326f, 730f, 30f, 40f, 72f, 1), (-288f, 730f, 32f, 40f, 132f, 2), (-246f, 730f, 34f, 40f, 92f, 0), (-200f, 730f, 36f, 40f, 60f, 5),
            (-62f, 730f, 28f, 40f, 68f, 3), (-26f, 730f, 32f, 40f, 104f, 0), (12f, 730f, 28f, 40f, 58f, 4),
        };
        for (int i = 0; i < towers.Length; i++)
        {
            var t = towers[i];
            string shaft = GlassMats[t.m];
            string baseMat = t.m == 0 ? "MI_Office_Cream" : t.m == 5 ? "MI_ConcretePanel" : (i % 2 == 0 ? "MI_Office_Cream" : "MI_Office_Coral");
            TowerBox(c, t.x, t.z, t.w, t.d, t.h, shaft, baseMat, i);
        }

        // ---- street-level storefront rows along both sides of the avenue (imported Building01Blue).
        // Seven bays per side: the row stops at x -35 so the NE corner arc (x -58..8, z 569..639) stays open.
        for (int i = 0; i < 7; i++)
        {
            float bx = -104f + i * 11.5f;
            PlaceBuilding(propsRoot, "Downtown Storefront S " + (i + 1).ToString("00"), bx, 0f, 610.0f, 0f, 1.1f, 1.45f, 1.0f);
            PlaceBuilding(propsRoot, "Downtown Storefront N " + (i + 1).ToString("00"), bx, 0f, 642.2f, 180f, 1.1f, 1.45f, 1.0f);
        }
        // clinic on Tower Street (west-facing front)
        PlaceBuilding(propsRoot, "Downtown Clinic", -107.0f, 0f, 651f, 270f, 1.25f, 1.7f, 1.6f);

        // ---- street furniture
        for (float x = -334f; x <= 26f; x += 26f)
        {
            if (x > -144f && x < -104f) continue;
            if (!InCornerZone(x, 613.8f, 0.5f)) StreetLamp(c, x, 613.8f, 0f);
            if (!InCornerZone(x + 13f, 638.2f, 0.5f)) StreetLamp(c, x + 13f, 638.2f, 180f);
        }
        for (float z = 576f; z <= 606f; z += 24f) { StreetLamp(c, -112.1f, z, 270f); StreetLamp(c, -135.9f, z + 8f, 90f); }
        for (float z = 650f; z <= 734f; z += 24f) { StreetLamp(c, -112.1f, z, 270f); StreetLamp(c, -135.9f, z + 8f, 90f); }

        SaveChunk(c, parent, true, true, true).name = "Downtown (towers, Vice Tower, Tower Street)";

        // ---- imported palms (real LP_Palm_Tree_02 prefabs) along the avenue, Tower Street and the plaza
        var prng = new System.Random(905);
        int pi = 0;
        for (float x = -336f; x <= 32f; x += 15f)
        {
            if (x > -148f && x < -100f) continue;
            // the avenue sidewalk runs x -234..-30; west of that is the corner arc / bay apron
            float psx = x + Rand(prng, -1.2f, 1.2f), pnx = x + 7f + Rand(prng, -1.2f, 1.2f);
            if (x > -232f && x < -32f && !InCornerZone(psx, 614.8f, 1.0f))
                PlacePalm(propsRoot, "Downtown Palm " + (++pi).ToString("00"), psx, 0.16f, 614.8f, Rand(prng, 0f, 360f), Rand(prng, 1.15f, 1.45f));
            if (x + 7f > -232f && x + 7f < -32f && !InCornerZone(pnx, 637.5f, 1.0f))
                PlacePalm(propsRoot, "Downtown Palm " + (++pi).ToString("00"), pnx, 0.16f, 637.5f, Rand(prng, 0f, 360f), Rand(prng, 1.15f, 1.45f));
        }
        for (float z = 574f; z <= 738f; z += 14f)
        {
            if (z > 608f && z < 644f) continue;
            PlacePalm(propsRoot, "Tower St Palm " + (++pi).ToString("00"), -112.9f, 0.16f, z, Rand(prng, 0f, 360f), Rand(prng, 1.1f, 1.35f));
            PlacePalm(propsRoot, "Tower St Palm " + (++pi).ToString("00"), -135.1f, 0.16f, z + 6f, Rand(prng, 0f, 360f), Rand(prng, 1.1f, 1.35f));
        }
        foreach (var p in new[] { new Vector3(-158f, 0.16f, 744f), new Vector3(-90f, 0.16f, 744f), new Vector3(-158f, 0.16f, 787f), new Vector3(-90f, 0.16f, 787f), new Vector3(-168f, 0.16f, 764f), new Vector3(-80f, 0.16f, 764f) })
            PlacePalm(propsRoot, "Plaza Palm " + (++pi).ToString("00"), p.x, p.y, p.z, Rand(prng, 0f, 360f), Rand(prng, 1.2f, 1.5f));
    }

    // ================================================================ DOCKS (west district)
    static void Warehouse(Chunk c, float x0, float x1, float z0, float z1, float h, string mat, string roofMat, int doors, float ridgeH = 3.2f)
    {
        BoxE(c, mat, x0, x1, MapSlabTop, h, z0, z1, 5f, 5f, null, 62);
        GableRoofLocal(c, roofMat, mat, new Vector3((x0 + x1) * 0.5f, 0f, (z0 + z1) * 0.5f), Vector3.right, Vector3.forward, (x1 - x0) * 0.5f, (z1 - z0) * 0.5f, h, h + ridgeH, true, 0.5f, 4f, 4f);
        float len = z1 - z0;
        for (int i = 0; i < doors; i++)
        {
            float zc = z0 + len * (i + 0.5f) / doors;
            BoxE(c, "MI_MetalDark", x0 - 0.14f, x0, 0f, 5.2f, zc - 2.2f, zc + 2.2f, 4f, 4f, null, 61);
            BoxE(c, "MI_Shed_Steel", x0 - 0.22f, x0 - 0.14f, 5.2f, 5.6f, zc - 2.5f, zc + 2.5f, 4f, 4f, null, 61);
        }
        BoxE(c, "MI_House_Window", x0 - 0.08f, x0, h * 0.56f, h * 0.68f, z0 + 2f, z1 - 2f, 4f, 4f, null, 61);
    }

    static void ContainerStack(Chunk c, System.Random rng, float cx, float cz, bool alongZ, int levels, float baseY = 0.01f, string fixedMat = null)
    {
        for (int k = 0; k < levels; k++)
        {
            string mat = fixedMat ?? ContainerMats[rng.Next(ContainerMats.Length)];
            float y0 = baseY + k * 2.62f;
            float sx = alongZ ? 2.6f : 6.06f, sz = alongZ ? 6.06f : 2.6f;
            BoxE(c, mat, cx - sx * 0.5f, cx + sx * 0.5f, y0, y0 + 2.6f, cz - sz * 0.5f, cz + sz * 0.5f, 3f, 2.6f, mat, 63);
        }
    }

    static void ContainerYard(Chunk c, System.Random rng, float x0, float x1, float z0, float z1, bool alongZ)
    {
        float acrossStep = 2.95f, alongStep = 6.35f;
        // "across" = the narrow side direction, "along" = container length direction
        float ax0 = x0 + 1.5f, ax1 = x1 - 1.5f, az0 = z0 + 3.2f, az1 = z1 - 3.2f;
        if (alongZ)
        {
            for (float x = ax0; x <= ax1; x += acrossStep)
                for (float z = az0; z <= az1; z += alongStep)
                {
                    if (rng.NextDouble() < 0.32) continue;
                    int levels = rng.NextDouble() < 0.58 ? 1 : rng.NextDouble() < 0.72 ? 2 : 3;
                    ContainerStack(c, rng, x, z, true, levels);
                }
        }
        else
        {
            for (float z = az0; z <= az1; z += acrossStep)
                for (float x = ax0 + 1.6f; x <= ax1; x += alongStep)
                {
                    if (rng.NextDouble() < 0.32) continue;
                    int levels = rng.NextDouble() < 0.58 ? 1 : rng.NextDouble() < 0.72 ? 2 : 3;
                    ContainerStack(c, rng, x, z, false, levels);
                }
        }
    }

    static void Crane(Chunk c, float x, float z, float yawDeg, string mat, float boom = 58f, bool carry = true)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        Vector3 bx = q * Vector3.left;       // boom direction (west at yaw 0)
        Vector3 bz = q * Vector3.forward;    // lateral
        System.Func<float, float, float, Vector3> P = (lat, y, along) => new Vector3(x, 0f, z) + bz * lat + Vector3.up * y + bx * along;
        string steel = "MI_Shed_Steel";
        // portal frame: 4 legs, sill beams, top beams
        foreach (float lat in new[] { -5.5f, 5.5f })
        {
            foreach (float al in new[] { -6f, 6f })
                BoxFrame(c, mat, P(lat, 12f, al), bz, Vector3.up, bx, 0.6f, 12f, 0.6f, 3f, 6f, null, null, 62);
            BoxFrame(c, steel, P(lat, 24f, 0f), bz, Vector3.up, bx, 0.45f, 0.5f, 7f, 2f, 2f, null, null, 63);
            BoxFrame(c, steel, P(lat, 1.2f, 0f), bz, Vector3.up, bx, 0.4f, 0.45f, 6.6f, 2f, 2f, null, null, 63);
            Beam(c, steel, P(lat, 1.8f, -6f), P(lat, 22.6f, 6f), 0.3f, 0.3f, 2f, 2f);
        }
        foreach (float al in new[] { -6f, 6f })
            BoxFrame(c, mat, P(0f, 24f, al), bz, Vector3.up, bx, 6.1f, 0.55f, 0.5f, 3f, 3f, null, null, 63);
        // machinery house and A-frame
        BoxFrame(c, steel, P(0f, 26.8f, 3.4f), bz, Vector3.up, bx, 4.6f, 2.8f, 4.4f, 4f, 4f, "MI_MetalRoof", null, 62);
        Vector3 apex = P(0f, 45f, 2f);
        foreach (float lat in new[] { -4.6f, 4.6f })
        {
            Beam(c, mat, P(lat, 24.6f, -3.5f), apex, 0.65f, 0.65f, 3f, 3f);
            Beam(c, mat, P(lat, 24.6f, 6f), apex, 0.55f, 0.55f, 3f, 3f);
        }
        BoxFrame(c, mat, P(0f, 44.9f, 2f), bz, Vector3.up, bx, 5.2f, 0.6f, 0.8f, 3f, 3f, null, null, 63);
        // boom: from hinge 34 m up, sloping down 15 degrees
        float ang = 15f * Mathf.Deg2Rad;
        Vector3 hinge = P(0f, 34f, -5f);
        Vector3 tip = hinge + bx * (Mathf.Cos(ang) * boom) - Vector3.up * (Mathf.Sin(ang) * boom);
        Beam(c, mat, hinge, tip, 1.3f, 2.0f, 4f, 4f);
        // stays and back stays
        Beam(c, steel, apex, Vector3.Lerp(hinge, tip, 0.62f) + Vector3.up * 1.0f, 0.22f, 0.22f, 2f, 2f);
        Beam(c, steel, apex, tip + Vector3.up * 0.6f, 0.18f, 0.18f, 2f, 2f);
        Beam(c, steel, P(0f, 27.5f, 7.6f), apex, 0.26f, 0.26f, 2f, 2f);
        // counterweight
        BoxFrame(c, "MI_ConcretePanel", P(0f, 26.6f, 9.4f), bz, Vector3.up, bx, 3.1f, 1.9f, 2.4f, 4f, 4f, null, null, 63);
        // trolley, cables and spreader with a hanging container
        if (carry)
        {
            Vector3 sp = hinge + bx * (Mathf.Cos(ang) * (boom - 12f)) - Vector3.up * (Mathf.Sin(ang) * (boom - 12f)) - Vector3.up * 4.6f;
            var rng = new System.Random(Mathf.RoundToInt(x + z * 3f));
            BoxFrame(c, steel, sp, bz, Vector3.up, bx, 1.4f, 0.35f, 3.1f, 2f, 2f, null, null, 63);
            BoxFrame(c, ContainerMats[rng.Next(ContainerMats.Length)], sp - Vector3.up * 2.42f, bz, Vector3.up, bx, 1.3f, 1.3f, 3.03f, 3f, 2.6f, null, null, 63);
            foreach (float lat in new[] { -1.2f, 1.2f })
            {
                Beam(c, "MI_MetalDark", sp + bz * lat - Vector3.up * 0.3f, sp + bz * lat + Vector3.up * 4.2f, 0.08f, 0.08f, 1f, 1f);
            }
        }
    }

    static void BuildDocks(Transform parent, Transform propsRoot)
    {
        var c = NewChunk("Docks");
        var rng = new System.Random(1203);

        // ---- land: docks slab + concrete quay apron along the bay
        Slab(c, "MI_Yard", -345f, -16f, -404f, 560f, MapSlabTop, -1.2f, 14f, 14f);
        TopQuad(c, "M_Concrete", new Vector3(-345f, 0.015f, -404f), new Vector3(-272f, 0.015f, -404f), new Vector3(-272f, 0.015f, 560f), new Vector3(-345f, 0.015f, 560f), 6f, 6f);
        // quay parapet along the bay and the canal edge (both sides of the bridge): a real edge that keeps cars out of the water
        BoxE(c, "MI_Concrete", -345.25f, -344.45f, 0.015f, 1.0f, -404f, 560f, 6f, 2f);
        BoxE(c, "MI_Concrete", -345.25f, -276f, 0.015f, 1.0f, -404.8f, -404f, 6f, 2f);
        BoxE(c, "MI_Concrete", -248.4f, -16f, 0.015f, 1.0f, -404.8f, -404f, 6f, 2f);

        // ---- three side streets east of the quay road, each ending at a fence and road blocks
        float[] streetZ = { 300f, 120f, -120f };
        float[] streetEnd = { -136f, -124f, -130f };
        for (int i = 0; i < streetZ.Length; i++)
        {
            float gz = streetZ[i], de = streetEnd[i];
            var pts = LinePts(-252.5f, gz, de, gz, 2f);
            RibbonTop(c, "M_Asphalt", pts, -RHalf, RHalf, 0f, 8f, 8f);
            Paint(c, pts);
            Curb(c, -249.1f, de, gz + RHalf, gz + RHalf + SWalk);
            Curb(c, -249.1f, de, gz - RHalf - SWalk, gz - RHalf);
            // fence wall across the dead end
            BoxE(c, "MI_Shed_Steel", de - 0.5f, de, MapSlabTop, 3.2f, gz - 12.9f, gz + 12.9f, 4f, 4f, "MI_MetalRoof", 62);
            for (float fz = gz - 11.5f; fz <= gz + 11.6f; fz += 5.75f)
                BoxE(c, "MI_LampPost", de - 0.75f, de + 0.15f, MapSlabTop, 3.5f, fz - 0.16f, fz + 0.16f, 1f, 2f, null, 62);
            Zebra(c, de + 6.5f, gz, 0f, RHalf);
        }

        // ---- warehouses (16) along the east side of the quay road, fronts facing the ring
        Warehouse(c, -244f, -220f, 520f, 552f, 11f, "MI_Shed_Coral", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -218f, 476f, 512f, 10f, "MI_Shed_Teal", "MI_MetalRoof", 2);
        Warehouse(c, -242f, -216f, 436f, 468f, 12f, "MI_Shed_Steel", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -220f, 390f, 428f, 10f, "MI_Shed_Blue", "MI_MetalRoof", 2);
        Warehouse(c, -242f, -218f, 344f, 382f, 11f, "MI_Shed_Coral", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -220f, 250f, 283f, 12f, "MI_Shed_Teal", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -218f, 196f, 242f, 10f, "MI_Shed_Steel", "MI_MetalRoof", 2);
        Warehouse(c, -242f, -220f, 150f, 188f, 9f, "MI_Shed_Coral", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -220f, 60f, 102f, 11f, "MI_Shed_Blue", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -218f, 4f, 52f, 12f, "MI_Shed_Coral", "MI_MetalRoof", 3);
        Warehouse(c, -244f, -220f, -50f, -6f, 10f, "MI_Shed_Teal", "MI_MetalRoof", 2);
        Warehouse(c, -242f, -218f, -98f, -58f, 11f, "MI_Shed_Steel", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -220f, -190f, -140f, 10f, "MI_Shed_Coral", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -220f, -250f, -200f, 12f, "MI_Shed_Blue", "MI_MetalRoof", 2);
        Warehouse(c, -244f, -218f, -330f, -260f, 11f, "MI_Shed_Teal", "MI_MetalRoof", 3);
        Warehouse(c, -242f, -218f, -395f, -340f, 9f, "MI_Shed_Steel", "MI_MetalRoof", 2);

        // ---- DOCKS roof sign on the central warehouse (faces the ring road)
        BoxE(c, "MI_Shed_Teal", -243.8f, -243.3f, 11.8f, 15.9f, 12f, 40f, 4f, 4f, "MI_MetalRoof", 63);
        LabelQuad(c, "MI_Label_Docks", new Vector3(-243.86f, 13.85f, 26f), Vector3.left, 15f, 4f);
        foreach (float pz in new[] { 14f, 26f, 38f })
            BoxE(c, "MI_LampPost", -243.4f, -242.6f, 12f, 14.6f, pz - 0.2f, pz + 0.2f, 1f, 2f, null, 62);

        // ---- container yards, quay stacks and ship deck boxes
        ContainerYard(c, rng, -214f, -166f, 404f, 460f, true);
        ContainerYard(c, rng, -212f, -170f, 200f, 246f, true);
        ContainerYard(c, rng, -212f, -170f, 12f, 56f, true);
        ContainerYard(c, rng, -214f, -156f, -268f, -200f, true);
        // quay yard stacks near the cranes
        for (float z = 236f; z <= 264f; z += 6.35f) ContainerStack(c, rng, -318f, z, true, 1 + rng.Next(3));
        for (float z = 238f; z <= 262f; z += 6.35f) ContainerStack(c, rng, -322f, z, true, 1 + rng.Next(2));
        for (float z = 64f; z <= 88f; z += 6.35f) ContainerStack(c, rng, -330f, z, true, 1 + rng.Next(3));

        // ---- tank farm (south-east of the docks) with bund wall and pipes
        foreach (var t in new[] { new Vector2(-190f, -375f), new Vector2(-164f, -375f), new Vector2(-190f, -349f) })
        {
            Cyl(c, "MI_Shed_Steel", t.x, t.y, MapSlabTop, 13f, 7.2f, 7.2f, 20, 5f, 5f);
            Cyl(c, "MI_ConcretePanel", t.x, t.y, 13f, 13.5f, 7.45f, 7.45f, 20, 4f, 4f);
            Cyl(c, "MI_Shed_Coral", t.x, t.y, 9.6f, 10.6f, 7.28f, 7.28f, 20, 4f, 1.2f, false);
            Cyl(c, "MI_LampPost", t.x, t.y, 13.5f, 14.1f, 0.5f, 0.5f, 6, 1f, 1f);
        }
        Beam(c, "MI_Shed_Steel", new Vector3(-183f, 1.1f, -375f), new Vector3(-171f, 1.1f, -375f), 0.42f, 0.42f, 2f, 2f);
        Beam(c, "MI_Shed_Steel", new Vector3(-190f, 1.1f, -368f), new Vector3(-190f, 1.1f, -356f), 0.42f, 0.42f, 2f, 2f);
        Beam(c, "MI_Shed_Steel", new Vector3(-190f, 1.1f, -368f), new Vector3(-190f, 6f, -368f), 0.3f, 0.3f, 2f, 2f);
        BoxE(c, "MI_ConcretePanel", -200.2f, -153.8f, MapSlabTop, 0.8f, -385.2f, -384.8f, 3f, 1f, null, 62);
        BoxE(c, "MI_ConcretePanel", -200.2f, -153.8f, MapSlabTop, 0.8f, -339.2f, -338.8f, 3f, 1f, null, 62);
        BoxE(c, "MI_ConcretePanel", -200.2f, -199.8f, MapSlabTop, 0.8f, -385.2f, -338.8f, 3f, 1f, null, 62);
        BoxE(c, "MI_ConcretePanel", -154.2f, -153.8f, MapSlabTop, 0.8f, -385.2f, -338.8f, 3f, 1f, null, 62);

        // ---- factory hall with two chimneys (north-east of the docks)
        BoxE(c, "MI_Brick", -190f, -146f, MapSlabTop, 16f, 474f, 548f, 12f, 12f, "MI_MetalRoof", 62);
        GableRoofLocal(c, "MI_MetalRoof", "MI_Brick", new Vector3(-168f, 0f, 511f), Vector3.right, Vector3.forward, 22f, 37f, 16f, 20.5f, true, 0.6f, 6f, 6f);
        BoxE(c, "MI_House_Window", -186f, -150f, 6.5f, 12f, 473.8f, 474f, 6f, 6f, null, 61);
        BoxE(c, "MI_Glass", -172f, -164f, SY, 5.5f, 473.8f, 474f, 4f, 4f, null, 61);
        foreach (var ch in new[] { new Vector2(-152f, 540f), new Vector2(-154f, 520f) })
        {
            Cyl(c, "MI_Brick", ch.x, ch.y, 0f, 38f, 2.6f, 1.9f, 12, 5f, 5f, false);
            Cyl(c, "MI_ConcretePanel", ch.x, ch.y, 30f, 32.5f, 2.25f, 2.14f, 12, 3f, 1f, false);
            Cyl(c, "MI_MetalDark", ch.x, ch.y, 38f, 40f, 2.05f, 2.05f, 12, 3f, 1f, false);
        }
        // boiler house
        BoxE(c, "MI_Shed_Steel", -146f, -134f, MapSlabTop, 9f, 500f, 516f, 4f, 4f, "MI_MetalRoof", 62);

        // ---- harbour cranes on the quay apron (boom over the water / cargo ship)
        Crane(c, -300f, 60f, 0f, "MI_Crane_Orange", 40f, false);
        Crane(c, -300f, 344f, 0f, "MI_Crane_Orange");
        Crane(c, -300f, 392f, 0f, "MI_Crane_Orange");
        Crane(c, -300f, 470f, 0f, "MI_Crane_Orange", 18f, false);

        // ---- cargo ship alongside the quay (moored west of the apron)
        BoxE(c, "MI_MetalDark", -373f, -349f, -0.8f, 9.5f, 318f, 446f, 8f, 8f, "MI_Shed_Steel", 31);
        BoxE(c, "MI_Shed_Coral", -373.12f, -348.88f, 0.3f, 1.7f, 318f, 446f, 8f, 1.4f, null, 39);
        BoxE(c, "MI_MetalDark", -367f, -355f, -0.8f, 9.5f, 304f, 318f, 8f, 8f, "MI_Shed_Steel", 31);
        // hatch coamings
        foreach (float hz in new[] { 331f, 354f, 377f, 399f })
            BoxE(c, "MI_Shed_Steel", -370f, -352f, 9.5f, 12.5f, hz - 9.5f, hz + 9.5f, 5f, 3f, "MI_MetalRoof", 62);
        // deck containers
        var srng = new System.Random(4411);
        foreach (float hz in new[] { 331f, 354f, 377f, 399f })
        {
            foreach (float hx in new[] { -366.3f, -355.7f })
            {
                int levels = 1 + srng.Next(2);
                ContainerStack(c, srng, hx, hz, true, levels, 12.5f);
            }
        }
        // bridge superstructure at the stern
        BoxE(c, "MI_Stucco_White", -371f, -351f, 9.5f, 26f, 420f, 440f, 6f, 6f, "MI_ConcretePanel", 62);
        BoxE(c, "MI_Glass", -371.1f, -350.9f, 26f, 29.4f, 420.2f, 440f, 6f, 4f, null, 62);
        BoxE(c, "MI_House_Window", -371.15f, -350.85f, 27.0f, 28.6f, 421.5f, 438.5f, 4f, 2f, null, 62);
        BoxE(c, "MI_ConcretePanel", -372f, -350f, 29.4f, 30.2f, 419.2f, 440.8f, 4f, 4f, null, 62);
        Cyl(c, "MI_Chrome", -361f, 432f, 30.2f, 37f, 0.22f, 0.1f, 6, 1f, 1f, false);
        Cyl(c, "MI_Shed_Coral", -361f, 414f, 22f, 32f, 2.3f, 2.1f, 10, 4f, 4f);
        Cyl(c, "MI_MetalDark", -361f, 414f, 30.5f, 32.2f, 2.25f, 2.2f, 10, 4f, 1f, false);
        BoxE(c, "MI_Shed_Steel", -364f, -358f, 19f, 21.5f, 441f, 447f, 3f, 3f, null, 62);
        // lifeboats on both bridge wings
        foreach (float lx in new[] { -374f, -347.5f })
            BoxE(c, "MI_Shed_Coral", lx - 0.7f, lx + 0.7f, 14.5f, 16.6f, 423f, 431f, 3f, 3f, null, 62);

        // ---- quay bollards and railings along the apron edge
        for (float z = -390f; z <= 550f; z += 40f)
        {
            Cyl(c, "MI_MetalDark", -343.6f, z, 0.015f, 0.68f, 0.26f, 0.22f, 8, 1f, 1f);
        }

        // ---- yard lamps
        for (float z = -380f; z <= 540f; z += 46f)
        {
            StreetLamp(c, -247.6f, z + 8f, 270f, 8.4f, MapSlabTop);
            StreetLamp(c, -282f, z, 90f, 9f, 0.015f);
        }
        // a few lamps along the side streets
        for (float sx = -240f; sx <= -150f; sx += 30f)
            foreach (float gz in streetZ) StreetLamp(c, sx, gz + 11.9f, 180f, 7f);

        SaveChunk(c, parent, true, true, true).name = "Docks (warehouses, quay, cranes, cargo ship, factory)";

        // ---- imported assets on the docks: blue dock office building and a few palms by the office
        PlaceBuilding(propsRoot, "Docks Office", -286f, 0.02f, 4f, 90f, 2.2f, 1.5f, 1.6f);
        var prng = new System.Random(1307);
        int pi = 0;
        foreach (var p in new[] { new Vector2(-280f, 16f), new Vector2(-280f, -8f), new Vector2(-336f, 18f), new Vector2(-336f, -10f), new Vector2(-288f, 118f), new Vector2(-288f, 158f), new Vector2(-332f, 196f), new Vector2(-332f, 220f) })
            PlacePalm(propsRoot, "Docks Palm " + (++pi).ToString("00"), p.x, 0.015f, p.y, Rand(prng, 0f, 360f), Rand(prng, 1.1f, 1.35f));
    }
}
