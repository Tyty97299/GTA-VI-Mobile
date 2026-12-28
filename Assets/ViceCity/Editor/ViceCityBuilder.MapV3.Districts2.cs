using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// v0.0.2 bigger map, part 3: Suburbs, Vice Stadium, pier with Ferris wheel, quay bridge and map props.
public static partial class ViceCityBuilder
{
    static void WinBox(Chunk c, Vector3 centre, Vector3 ax, Vector3 az, float hx, float hz)
    {
        BoxFrame(c, "MI_House_Window", centre, ax, Vector3.up, az, hx, 0.62f, hz, 3f, 2f, null, null, 63);
    }

    /// <summary>Suburban house: siding walls, pitched roof, porch, door, windows, chimney, driveway, hedges and a yard tree.</summary>
    static void House(Chunk c, System.Random rng, float x, float z, float yawDeg, float w, float d, int floors)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f);
        Vector3 ax = q * Vector3.right, az = q * Vector3.forward;
        Vector3 o = new Vector3(x, 0f, z);
        System.Func<float, float, float, Vector3> P = (lx, ly, lz) => o + ax * lx + Vector3.up * ly + az * lz;
        float hx = w * 0.5f, hz = d * 0.5f;
        string siding = SidingMats[rng.Next(SidingMats.Length)];
        string roof = rng.NextDouble() < 0.55 ? "MI_Roof_Terracotta" : "MI_Roof_Slate";
        string accent = rng.NextDouble() < 0.5 ? "MI_Trim_White" : "MI_ConcretePanel";
        float wallH = floors == 1 ? 3.1f : 5.9f;
        float peak = wallH + (floors == 1 ? 2.3f : 2.7f);

        BoxFrame(c, siding, P(0f, (wallH + MapSlabTop) * 0.5f, 0f), ax, Vector3.up, az, hx, (wallH - MapSlabTop) * 0.5f, hz, 3f, 3f, null, null, 62);
        GableRoofLocal(c, roof, siding, o, ax, az, hx, hz, wallH, peak, false, 0.5f, 3f, 3f);
        // corner boards
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                BoxFrame(c, accent, P(sx * hx, wallH * 0.5f, sz * hz), ax, Vector3.up, az, 0.13f, wallH * 0.5f, 0.13f, 2f, 3f, null, null, 62);

        // door, lintel, porch slab, porch roof and posts
        float doorX = (rng.NextDouble() < 0.5 ? -1f : 1f) * hx * 0.36f;
        BoxFrame(c, "MI_House_Door", P(doorX, 1.07f, hz + 0.05f), ax, Vector3.up, az, 0.5f, 1.05f, 0.07f, 2f, 2f, null, null, 63);
        BoxFrame(c, accent, P(doorX, 2.14f, hz + 0.06f), ax, Vector3.up, az, 0.62f, 0.07f, 0.09f, 2f, 1f, null, null, 63);
        BoxFrame(c, "M_Concrete", P(doorX, 0.1f, hz + 0.62f), ax, Vector3.up, az, 1.5f, 0.12f, 0.72f, 3f, 1f, null, null, 63);
        BoxFrame(c, accent, P(doorX, 2.62f, hz + 0.62f), ax, Vector3.up, az, 1.6f, 0.07f, 0.78f, 2f, 1f, null, null, 63);
        foreach (float px in new[] { -1.35f, 1.35f })
            BoxFrame(c, accent, P(doorX + px, 1.3f, hz + 1.3f), ax, Vector3.up, az, 0.08f, 1.3f, 0.08f, 1f, 2f, null, null, 62);

        // front and back windows
        foreach (float wx in new[] { -hx * 0.66f, hx * 0.66f })
        {
            if (Mathf.Abs(wx - doorX) > 1.15f) WinBox(c, P(wx, 1.6f, hz + 0.03f), ax, az, 0.62f, 0.06f);
            WinBox(c, P(wx, 1.6f, -hz - 0.03f), ax, az, 0.62f, 0.06f);
            if (floors == 2)
            {
                WinBox(c, P(wx * 0.72f, 4.35f, hz + 0.03f), ax, az, 0.62f, 0.06f);
                WinBox(c, P(wx * 0.72f, 4.35f, -hz - 0.03f), ax, az, 0.62f, 0.06f);
            }
        }
        // side windows
        foreach (float sz in new[] { -1f, 1f })
        {
            WinBox(c, P(hx + 0.03f, 1.6f, sz * hz * 0.3f), ax, az, 0.06f, 0.62f);
            WinBox(c, P(-hx - 0.03f, 1.6f, sz * hz * 0.3f), ax, az, 0.06f, 0.62f);
            if (floors == 2) WinBox(c, P(hx + 0.03f, 4.35f, sz * hz * 0.3f), ax, az, 0.06f, 0.62f);
        }
        // chimney
        BoxFrame(c, "MI_Brick", P(hx * 0.46f, peak - 0.3f, hz * 0.32f), ax, Vector3.up, az, 0.36f, 0.95f, 0.36f, 2f, 2f, null, null, 62);
        // driveway from the house front to the street sidewalk
        float driveX = doorX > 0f ? -hx * 0.56f : hx * 0.56f;
        TopQuad(c, "MI_Paving", P(driveX - 1.3f, 0.03f, hz), P(driveX + 1.3f, 0.03f, hz), P(driveX + 1.3f, 0.03f, hz + 7.2f), P(driveX - 1.3f, 0.03f, hz + 7.2f), 3f, 3f);
        // hedges beside the porch
        foreach (float hxo in new[] { -2.35f, 2.35f })
            BoxFrame(c, "MI_Hedge", P(doorX + hxo, 0.42f, hz + 1.55f), ax, Vector3.up, az, 0.85f, 0.46f, 0.28f, 2f, 1f, null, null, 62);
        // yard tree
        Vector3 tp = P(-(hx + 0.9f), 0f, hz + 3.0f);
        Tree(c, tp.x, tp.z, 0.85f + (float)rng.NextDouble() * 0.35f, rng.Next(40));
    }

    // ================================================================ SUBURBS (south district)
    static void BuildSuburbs(Transform parent, Transform propsRoot)
    {
        var c = NewChunk("Suburbs");
        var rng = new System.Random(2207);

        // ---- land: suburbs slab (grass), annex yard between the old strip end and the basin, SE waterfront park
        Slab(c, "MI_Grass", -272f, 41f, -650f, -446f, MapSlabTop, -1.2f, 10f, 10f);
        Slab(c, "MI_Yard", -225f, 15f, -446f, -404f, MapSlabTop, -1.2f, 14f, 14f);
        Slab(c, "MI_Grass", 15f, 41f, -446f, -404f, MapSlabTop, -1.2f, 10f, 10f);
        // park promenade (past the old strip's south end)
        BoxE(c, "M_Concrete", 11.3f, 20f, MapSlabTop, 0.12f, -446f, -404f, 4f, 4f, null, 31);

        // ---- residential streets A (x -160) and B (x -70) with cul-de-sac bulbs at the south end
        foreach (float x0 in new[] { -160f, -70f })
        {
            RibbonTop(c, "M_Asphalt", LinePts(x0, -495.5f, x0, -596f, 2f), -5f, 5f, 0f, 8f, 8f);
            // cul-de-sac bulb: semicircle r 10 south of z -596
            var bc = new Vector3(x0, 0f, -596f);
            for (int i = 0; i < 12; i++)
            {
                float a0 = (180f + i * 15f) * Mathf.Deg2Rad, a1 = (180f + (i + 1) * 15f) * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(x0 + Mathf.Cos(a0) * 10f, 0f, -596f + Mathf.Sin(a0) * 10f);
                Vector3 p1 = new Vector3(x0 + Mathf.Cos(a1) * 10f, 0f, -596f + Mathf.Sin(a1) * 10f);
                TriOut(c, "M_Asphalt", bc, p0, p1, Vector3.up, 8f, 8f);
            }
            // kerb ring round the bulb
            for (int i = 0; i < 12; i++)
            {
                float a0 = (180f + i * 15f) * Mathf.Deg2Rad, a1 = (180f + (i + 1) * 15f) * Mathf.Deg2Rad;
                Vector3 p0 = new Vector3(x0 + Mathf.Cos(a0) * 10f, -0.02f, -596f + Mathf.Sin(a0) * 10f);
                Vector3 p1 = new Vector3(x0 + Mathf.Cos(a1) * 10f, -0.02f, -596f + Mathf.Sin(a1) * 10f);
                Vector3 p2 = new Vector3(x0 + Mathf.Cos(a1) * 9.7f, 0.14f, -596f + Mathf.Sin(a1) * 9.7f);
                Vector3 p3 = new Vector3(x0 + Mathf.Cos(a0) * 9.7f, 0.14f, -596f + Mathf.Sin(a0) * 9.7f);
                Face(c, "M_Concrete", p1, p0, p3, p2, 3f, 1f);
                TopQuad(c, "M_Concrete", new Vector3(x0 + Mathf.Cos(a0) * 9.7f, 0.14f, -596f + Mathf.Sin(a0) * 9.7f), new Vector3(x0 + Mathf.Cos(a1) * 9.7f, 0.14f, -596f + Mathf.Sin(a1) * 9.7f),
                    new Vector3(x0 + Mathf.Cos(a1) * 11.2f, 0.14f, -596f + Mathf.Sin(a1) * 11.2f), new Vector3(x0 + Mathf.Cos(a0) * 11.2f, 0.14f, -596f + Mathf.Sin(a0) * 11.2f), 3f, 3f);
            }
            // sidewalks (stop at the bulb)
            Curb(c, x0 - 7.6f, x0 - 5f, -495.5f, -592f);
            Curb(c, x0 + 5f, x0 + 7.6f, -495.5f, -592f);
            // a few street lamps and a stop sign post look via lamps
            StreetLamp(c, x0 - 6.3f, -512f, 90f, 6.4f);
            StreetLamp(c, x0 + 6.3f, -560f, 270f, 6.4f);
            StreetLamp(c, x0 - 6.3f, -578f, 90f, 6.4f);
        }
        // ---- cross street C (z -541) between the two residential streets
        RibbonTop(c, "M_Asphalt", LinePts(-155f, -541f, -75f, -541f, 2f), -5f, 5f, 0f, 8f, 8f);
        Curb(c, -155f, -75f, -536f, -533.4f);
        Curb(c, -155f, -75f, -548.6f, -546f);

        // ---- houses (26)
        // street A, west side (face east) and east side (face west)
        foreach (float hz in new[] { -509f, -525f, -558f, -574f, -588f })
        {
            House(c, rng, -179f, hz, 90f, 8.6f + (float)rng.NextDouble() * 1.2f, 8.0f + (float)rng.NextDouble() * 1.0f, rng.NextDouble() < 0.4 ? 2 : 1);
            House(c, rng, -141f, hz + (float)(rng.NextDouble() - 0.5), 270f, 8.6f + (float)rng.NextDouble() * 1.2f, 8.0f + (float)rng.NextDouble() * 1.0f, rng.NextDouble() < 0.4 ? 2 : 1);
            House(c, rng, -89f, hz, 90f, 8.6f + (float)rng.NextDouble() * 1.2f, 8.0f + (float)rng.NextDouble() * 1.0f, rng.NextDouble() < 0.4 ? 2 : 1);
            House(c, rng, -51f, hz + (float)(rng.NextDouble() - 0.5), 270f, 8.6f + (float)rng.NextDouble() * 1.2f, 8.0f + (float)rng.NextDouble() * 1.0f, rng.NextDouble() < 0.4 ? 2 : 1);
        }
        // cross street C: north side (face south) and south side (face north)
        foreach (float hx in new[] { -128f, -112f, -100f })
            House(c, rng, hx, -522f, 180f, 8.8f + (float)rng.NextDouble(), 8.0f + (float)rng.NextDouble() * 0.8f, rng.NextDouble() < 0.35 ? 2 : 1);
        foreach (float hx in new[] { -128f, -114f, -101f })
            House(c, rng, hx, -561f, 0f, 8.8f + (float)rng.NextDouble(), 8.0f + (float)rng.NextDouble() * 0.8f, rng.NextDouble() < 0.35 ? 2 : 1);
        // extra yard trees between the lots and along the ring road north side (behind the strip mall)
        // x -260..-112 only: the row stops west of the SE corner and the connector road (x -58..8, z -464..-420)
        for (int i = 0; i < 12; i++)
        {
            float tx = -258f + i * 13f + (float)rng.NextDouble() * 4f;
            float tz = -451.5f - (float)rng.NextDouble() * 3f;
            Tree(c, tx, tz, 0.9f + (float)rng.NextDouble() * 0.5f, rng.Next(40));
        }
        for (int i = 0; i < 6; i++)
            Tree(c, -262f + i * 9f, -636f + (float)rng.NextDouble() * 6f, 1.0f + (float)rng.NextDouble() * 0.4f, rng.Next(40));

        // ---- strip mall on the north side of the ring road: x -166..-94, z -470.5..-458.5
        BoxE(c, "MI_ConcretePanel", -166f, -94f, MapSlabTop, 4.6f, -470.5f, -458.5f, 8f, 8f, "MI_MetalRoof", 62);
        BoxE(c, "MI_House_Window", -164.4f, -95.6f, 0.3f, 3.0f, -470.62f, -470.5f, 4f, 3f, null, 61);
        string[] fascias = { "MI_Stucco_Coral", "MI_Stucco_Turquoise", "MI_Stucco_Yellow", "MI_Stucco_Pink", "MI_Stucco_Mint" };
        for (int i = 0; i < 5; i++)
        {
            float fx0 = -164.4f + i * 13.76f;
            BoxE(c, fascias[i], fx0, fx0 + 13.46f, 3.0f, 4.15f, -470.9f, -470.45f, 4f, 2f, null, 62);
        }
        for (int i = 0; i <= 6; i++)
        {
            float mx = -164.4f + i * 11.47f;
            BoxE(c, "MI_ConcretePanel", mx - 0.35f, mx + 0.35f, MapSlabTop, 4.6f, -470.95f, -470.4f, 2f, 5f, null, 62);
        }
        BoxE(c, "MI_MetalRoof", -165.5f, -94.5f, 3.3f, 3.5f, -473.0f, -470.5f, 4f, 4f, "MI_MetalRoof", 63);
        // roof sign facing the ring road
        BoxE(c, "MI_Shed_Teal", -137.5f, -122.5f, 4.6f, 8.5f, -471.3f, -470.6f, 4f, 4f, "MI_MetalRoof", 63);
        LabelQuad(c, "MI_Label_Suburbs", new Vector3(-130f, 6.55f, -471.36f), Vector3.back, 14f, 14f / 5.25f);
        Curb(c, -168f, -92f, -474.5f, -470.5f);

        // ---- Vice Stadium: ellipse centre (-214, -578), rx 42, rz 34, height 15
        const float scx = -214f, scz = -578f, srx = 42f, srz = 34f;
        const int N = 40;
        System.Func<float, float, float, Vector3> E = (deg, f, y) => new Vector3(scx + Mathf.Cos(deg * Mathf.Deg2Rad) * srx * f, y, scz + Mathf.Sin(deg * Mathf.Deg2Rad) * srz * f);
        for (int i = 0; i < N; i++)
        {
            float a0 = i * 360f / N, a1 = (i + 1) * 360f / N;
            // outer wall bands (clockwise seen from outside: a1 -> a0)
            Face(c, "MI_ConcretePanel", E(a1, 1.0f, MapSlabTop), E(a0, 1.0f, MapSlabTop), E(a0, 1.0f, 8f), E(a1, 1.0f, 8f), 6f, 6f);
            Face(c, "MI_Stadium_Coral", E(a1, 1.0f, 8f), E(a0, 1.0f, 8f), E(a0, 1.0f, 10.2f), E(a1, 1.0f, 10.2f), 6f, 2.2f);
            Face(c, "MI_Stadium_Teal", E(a1, 1.0f, 10.2f), E(a0, 1.0f, 10.2f), E(a0, 1.0f, 15f), E(a1, 1.0f, 15f), 6f, 4.8f);
            // roof canopy ring
            TopQuad(c, "MI_MetalRoof", E(a0, 1.02f, 15f), E(a0, 0.78f, 19f), E(a1, 0.78f, 19f), E(a1, 1.02f, 15f), 8f, 8f);
            // seating bowl and its top fascia
            TopQuad(c, "MI_StadiumSeats", E(a0, 0.78f, 19f), E(a0, 0.5f, 6f), E(a1, 0.5f, 6f), E(a1, 0.78f, 19f), 10f, 10f);
            Face(c, "MI_ConcretePanel", E(a1, 0.5f, 6f), E(a0, 0.5f, 6f), E(a0, 0.5f, 0.4f), E(a1, 0.5f, 0.4f), 6f, 4f);
        }
        // inner field (green pitch)
        for (int i = 0; i < N; i++)
        {
            float a0 = i * 360f / N, a1 = (i + 1) * 360f / N;
            TriOut(c, "MI_Field", new Vector3(scx, 0.6f, scz), E(a0, 0.44f, 0.6f), E(a1, 0.44f, 0.6f), Vector3.up, 10f, 10f);
        }
        // buttress fins around the wall
        for (int k = 0; k < 20; k++)
        {
            float a = k * 18f + 9f;
            Vector3 radial = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)).normalized;
            Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
            Vector3 pos = E(a, 1.0f, 7.5f) + radial * 0.45f;
            BoxFrame(c, "MI_ConcretePanel", pos, tangent, Vector3.up, radial, 0.38f, 7.5f, 0.5f, 3f, 8f, null, null, 31);
        }
        // floodlight towers at the four diagonals
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 basePos = new Vector3(scx + sx * srx * 0.82f, 0f, scz + sz * srz * 0.82f);
                Cyl(c, "MI_LampPost", basePos.x, basePos.z, MapSlabTop, 30f, 0.55f, 0.36f, 10, 2f, 6f, false);
                Vector3 toC = new Vector3(scx - basePos.x, 0f, scz - basePos.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, toC).normalized;
                Vector3 headC = basePos + Vector3.up * 31f + toC * 0.4f;
                BoxFrame(c, "MI_LampPost", headC, right, Vector3.up, toC, 3.2f, 1.45f, 0.38f, 3f, 3f, null, null, 63);
                BoxFrame(c, "MI_Emit_Flood", headC + toC * 0.42f, right, Vector3.up, toC, 2.8f, 1.1f, 0.08f, 2f, 2f, null, null, 63);
            }
        // VICE STADIUM scoreboard on the north roof edge, facing the ring road
        foreach (float px in new[] { -224f, -204f })
            BoxE(c, "MI_LampPost", px - 0.22f, px + 0.22f, 15.2f, 21.2f, -543.4f, -542.96f, 1f, 3f, null, 62);
        BoxE(c, "MI_Shed_Teal", -227f, -201f, 16.4f, 21.2f, -543.5f, -542.7f, 4f, 4f, "MI_MetalRoof", 63);
        LabelQuad(c, "MI_Label_Stadium", new Vector3(-214f, 18.8f, -542.62f), Vector3.forward, 22f, 22f / 9f);

        // stadium forecourt plaza (top y 0.18) in front of the north stand; stops at x -184 so it clears the street A houses
        BoxE(c, "MI_Paving", -252f, -184f, MapSlabTop, SY, -545f, -499f, 6f, 6f, null, 31);
        // ticket booths and planters on the plaza
        foreach (float bx in new[] { -238f, -194f })
        {
            BoxE(c, "MI_Stucco_Coral", bx - 1.6f, bx + 1.6f, SY, SY + 2.9f, -514f, -511.6f, 3f, 3f, "MI_MetalRoof", 62);
            BoxE(c, "MI_House_Window", bx - 1.3f, bx + 1.3f, SY + 1.2f, SY + 2.2f, -511.68f, -511.56f, 2f, 2f, null, 61);
        }
        Planter(c, -249f, -241f, -510f, -507.6f);
        Planter(c, -199f, -191f, -510f, -507.6f);
        Planter(c, -249f, -241f, -533f, -530.6f);
        Planter(c, -199f, -191f, -533f, -530.6f);
        // centre feature: round planter with three flag poles
        Cyl(c, "MI_ConcretePanel", -216f, -529f, SY, SY + 0.6f, 3.8f, 3.8f, 14, 3f, 2f);
        Cyl(c, "MI_Hedge", -216f, -529f, SY + 0.6f, SY + 1.0f, 3.3f, 3.3f, 14, 3f, 1f, true);
        foreach (float fx in new[] { -219.4f, -216f, -212.6f })
        {
            Cyl(c, "MI_Chrome", fx, -529f, SY + 0.9f, SY + 11.4f, 0.09f, 0.06f, 6, 1f, 1f, false);
            BoxE(c, "MI_Cloth_Coral", fx + 0.05f, fx + 1.9f, SY + 10.0f, SY + 11.2f, -529.1f, -528.98f, 2f, 2f, null, 62);
        }

        SaveChunk(c, parent, true, true, true).name = "Suburbs (streets, 26 houses, strip mall, Vice Stadium)";

        // ---- imported palms: stadium forecourt and the SE waterfront park
        var prng = new System.Random(2311);
        int pi = 0;
        foreach (var p in new[] { new Vector2(-240f, -502f), new Vector2(-224f, -502f), new Vector2(-206f, -502f), new Vector2(-190f, -502f), new Vector2(-248f, -516f), new Vector2(-240f, -540f), new Vector2(-200f, -542f), new Vector2(-187f, -524f) })
            PlacePalm(propsRoot, "Stadium Palm " + (++pi).ToString("00"), p.x, 0.16f, p.y, Rand(prng, 0f, 360f), Rand(prng, 1.15f, 1.45f));
        // SE park: gazebo, railing, benches, trees
        var pc = NewChunk("SE Waterfront Park");
        // gazebo at (29, -422)
        Cyl(pc, "MI_ConcretePanel", 29f, -422f, 0.12f, 0.4f, 3.6f, 3.6f, 10, 3f, 3f);
        for (int k = 0; k < 6; k++)
        {
            float a = k * 60f * Mathf.Deg2Rad;
            Cyl(pc, "MI_Trim_White", 29f + Mathf.Cos(a) * 3.0f, -422f + Mathf.Sin(a) * 3.0f, 0.4f, 3.3f, 0.13f, 0.11f, 6, 1f, 1f, false);
        }
        Cyl(pc, "MI_Roof_Terracotta", 29f, -422f, 3.3f, 5.6f, 4.3f, 0.25f, 10, 3f, 3f, false);
        // railing along the east and south sea edges
        foreach (var seg in new[] { new Vector4(40.4f, -444f, 40.4f, -408f), new Vector4(20f, -444.6f, 40.4f, -444.6f) })
        {
            float len = Vector2.Distance(new Vector2(seg.x, seg.y), new Vector2(seg.z, seg.w));
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 4f) + 1);
            for (int i = 0; i < posts; i++)
            {
                float t = i / (float)(posts - 1);
                float px = Mathf.Lerp(seg.x, seg.z, t), pz = Mathf.Lerp(seg.y, seg.w, t);
                BoxE(pc, "MI_LampPost", px - 0.09f, px + 0.09f, -0.3f, 1.15f, pz - 0.09f, pz + 0.09f, 1f, 2f, null, 62);
            }
            Beam(pc, "MI_LampPost", new Vector3(seg.x, 1.1f, seg.y), new Vector3(seg.z, 1.1f, seg.w), 0.12f, 0.1f, 2f, 2f);
            Beam(pc, "MI_LampPost", new Vector3(seg.x, 0.62f, seg.y), new Vector3(seg.z, 0.62f, seg.w), 0.08f, 0.08f, 2f, 2f);
        }
        foreach (var t in new[] { new Vector3(23f, -431f), new Vector3(34f, -437f), new Vector3(26f, -412f), new Vector3(36f, -411f), new Vector3(23f, -438f) })
            Tree(pc, t.x, t.z, 1.0f + (float)prng.NextDouble() * 0.3f, 7 + pi, "MI_Hedge", 0.12f);
        // benches
        foreach (var b in new[] { new Vector3(26f, -420f), new Vector3(32f, -424f), new Vector3(22f, -425f) })
        {
            BoxE(pc, "MI_Wood", b.x - 0.9f, b.x + 0.9f, 0.5f, 0.6f, b.z - 0.28f, b.z + 0.28f, 2f, 1f, null, 62);
            BoxE(pc, "MI_MetalDark", b.x - 0.8f, b.x - 0.66f, 0.12f, 0.5f, b.z - 0.25f, b.z + 0.25f, 1f, 1f, null, 62);
            BoxE(pc, "MI_MetalDark", b.x + 0.66f, b.x + 0.8f, 0.12f, 0.5f, b.z - 0.25f, b.z + 0.25f, 1f, 1f, null, 62);
        }
        SaveChunk(pc, parent, true, true, true).name = "SE Waterfront Park (gazebo, railing)";
        foreach (var p in new[] { new Vector2(21f, -409f), new Vector2(38f, -424f), new Vector2(22f, -436f), new Vector2(31f, -407f), new Vector2(38f, -440f) })
            PlacePalm(propsRoot, "Park Palm " + (++pi).ToString("00"), p.x, 0.1f, p.y, Rand(prng, 0f, 360f), Rand(prng, 1.1f, 1.4f));
    }

    // ================================================================ PIER with Ferris wheel (beach district landmark)
    static void BuildPier(Transform parent, Transform propsRoot)
    {
        var c = NewChunk("Beach Pier");
        // deck x 13.5..95 and the wider pier plaza x 95..140, both top y 0.75
        BoxE(c, "MI_DeckWood", 13.5f, 95f, 0.02f, 0.75f, -36f, -24f, 3f, 3f, "MI_DeckWood", 63);
        BoxE(c, "M_Concrete", 95f, 140f, 0.02f, 0.75f, -54f, -6f, 4f, 4f, "M_Concrete", 63);
        // steps from the boulevard sidewalk up to the deck
        BoxE(c, "MI_DeckWood", 11.5f, 12.5f, 0.1f, 0.37f, -32.5f, -27.5f, 3f, 2f, null, 63);
        BoxE(c, "MI_DeckWood", 12.5f, 13.3f, 0.1f, 0.56f, -32.5f, -27.5f, 3f, 2f, null, 63);
        BoxE(c, "MI_DeckWood", 13.0f, 14.0f, 0.1f, 0.74f, -32.5f, -27.5f, 3f, 2f, null, 63);

        // piles under the deck and plaza
        for (float px = 20f; px <= 94f; px += 10f)
        {
            Cyl(c, "MI_Wood", px, -34.6f, -1.0f, 0.05f, 0.38f, 0.34f, 8, 2f, 2f, false);
            Cyl(c, "MI_Wood", px, -25.4f, -1.0f, 0.05f, 0.38f, 0.34f, 8, 2f, 2f, false);
        }
        for (float px = 101f; px <= 137f; px += 12f)
        {
            Cyl(c, "MI_ConcretePanel", px, -51f, -1.0f, 0.1f, 0.5f, 0.45f, 8, 2f, 2f, false);
            Cyl(c, "MI_ConcretePanel", px, -9f, -1.0f, 0.1f, 0.5f, 0.45f, 8, 2f, 2f, false);
            Cyl(c, "MI_ConcretePanel", px, -30f, -1.0f, 0.1f, 0.5f, 0.45f, 8, 2f, 2f, false);
        }
        // deck railings (posts + top and mid rail) on both sides
        foreach (float rz in new[] { -35.85f, -24.15f })
        {
            for (float px = 15f; px <= 94.5f; px += 4.3f)
                BoxE(c, "MI_Trim_White", px - 0.09f, px + 0.09f, 0.75f, 1.85f, rz - 0.09f, rz + 0.09f, 1f, 2f, null, 62);
            Beam(c, "MI_Trim_White", new Vector3(14f, 1.72f, rz), new Vector3(95f, 1.72f, rz), 0.2f, 0.12f, 4f, 1f);
            Beam(c, "MI_Trim_White", new Vector3(14f, 1.24f, rz), new Vector3(95f, 1.24f, rz), 0.08f, 0.08f, 4f, 1f);
        }
        // plaza balustrade on west, north and south edges (gap at the deck mouth z -36..-24)
        foreach (float px in new[] { 95.2f })
        {
            Beam(c, "MI_Trim_White", new Vector3(px, 1.72f, -54f), new Vector3(px, 1.72f, -36.2f), 0.2f, 0.12f, 4f, 1f);
            Beam(c, "MI_Trim_White", new Vector3(px, 1.72f, -23.8f), new Vector3(px, 1.72f, -6f), 0.2f, 0.12f, 4f, 1f);
            foreach (float pz in new[] { -53.8f, -49.5f, -45.2f, -40.9f, -36.4f, -23.6f, -19.3f, -15f, -10.7f, -6.2f })
                BoxE(c, "MI_Trim_White", px - 0.09f, px + 0.09f, 0.75f, 1.85f, pz - 0.09f, pz + 0.09f, 1f, 2f, null, 62);
        }
        foreach (float pz in new[] { -53.85f, -6.15f })
        {
            for (float px = 98f; px <= 139.5f; px += 4.3f)
                BoxE(c, "MI_Trim_White", px - 0.09f, px + 0.09f, 0.75f, 1.85f, pz - 0.09f, pz + 0.09f, 1f, 2f, null, 62);
            Beam(c, "MI_Trim_White", new Vector3(95.5f, 1.72f, pz), new Vector3(140f, 1.72f, pz), 0.2f, 0.12f, 4f, 1f);
        }
        for (float px = 95.3f; px <= 139.5f; px += 4.4f)
            BoxE(c, "MI_Trim_White", px - 0.09f, px + 0.09f, 0.75f, 1.85f, -5.94f, -5.76f, 1f, 2f, null, 62);
        // also rail the plaza's east edge x = 139.9
        for (float pz = -53.8f; pz <= -6.3f; pz += 4.4f)
            BoxE(c, "MI_Trim_White", 139.72f, 139.9f, 0.75f, 1.85f, pz - 0.09f, pz + 0.09f, 1f, 2f, null, 62);
        Beam(c, "MI_Trim_White", new Vector3(139.82f, 1.72f, -54f), new Vector3(139.82f, 1.72f, -6f), 0.2f, 0.12f, 4f, 1f);

        // entrance arch with the PIER sign (x 95.2..96.8), facing the boulevard
        foreach (float az in new[] { -35.2f, -24.8f })
            BoxE(c, "MI_Stucco_White", 95.4f, 96.6f, 0.75f, 8.3f, az - 0.6f, az + 0.6f, 3f, 4f, null, 62);
        BoxE(c, "MI_Stucco_White", 95.2f, 96.8f, 7.6f, 9.2f, -36.4f, -23.6f, 3f, 2f, null, 62);
        BoxE(c, "MI_Stucco_Coral", 95.55f, 96.45f, 9.2f, 13.1f, -36.2f, -23.8f, 3f, 3f, "MI_Trim_White", 63);
        LabelQuad(c, "MI_Label_Pier", new Vector3(95.48f, 11.15f, -30f), Vector3.left, 11.2f, 11.2f / 3.75f);
        // warm string of globe lamps under the arch beam
        for (float gz = -34.5f; gz <= -25.5f; gz += 3f) Blob(c, "MI_Emit_Warm", 96f, 7.2f, gz, 0.28f, 0.28f, 0.28f, 6, 3);

        // deck lamps
        foreach (float lx in new[] { 26f, 48f, 70f, 88f })
        {
            StreetLamp(c, lx, -35.1f, 0f, 4.6f, 0.75f);
            StreetLamp(c, lx + 11f, -24.9f, 180f, 4.6f, 0.75f);
        }

        // pavilion / snack kiosk at the plaza's south-east corner
        Cyl(c, "MI_Stucco_White", 130f, -46f, 0.75f, 5.0f, 4.0f, 4.0f, 8, 4f, 4f);
        Cyl(c, "MI_Stucco_Turquoise", 130f, -46f, 2.6f, 3.4f, 4.04f, 4.04f, 8, 4f, 1f, false);
        Cyl(c, "MI_Roof_Terracotta", 130f, -46f, 5.0f, 7.7f, 4.9f, 0.3f, 8, 3f, 3f, true);
        Blob(c, "MI_Emit_Warm", 130f, 8.1f, -46f, 0.3f, 0.3f, 0.3f, 6, 3);
        // benches on the pier plaza
        foreach (var b in new[] { new Vector3(104f, -12f), new Vector3(122f, -50.5f), new Vector3(136f, -34f), new Vector3(102f, -44f) })
        {
            BoxE(c, "MI_Wood", b.x - 0.9f, b.x + 0.9f, 1.15f, 1.25f, b.z - 0.28f, b.z + 0.28f, 2f, 1f, null, 62);
            BoxE(c, "MI_MetalDark", b.x - 0.8f, b.x - 0.66f, 0.75f, 1.15f, b.z - 0.25f, b.z + 0.25f, 1f, 1f, null, 62);
            BoxE(c, "MI_MetalDark", b.x + 0.66f, b.x + 0.8f, 0.75f, 1.15f, b.z - 0.25f, b.z + 0.25f, 1f, 1f, null, 62);
        }

        SaveChunk(c, parent, true, true, true).name = "Beach Pier (deck, plaza, PIER arch, pavilion)";

        BuildFerrisWheel(parent);

        // imported palms: on the sand either side of the pier and along the boulevard approach
        var prng = new System.Random(311);
        int pi = 0;
        foreach (var p in new[] { new Vector2(18f, -48f), new Vector2(23f, -43f), new Vector2(19f, -13f), new Vector2(25f, -8f), new Vector2(31f, 3f), new Vector2(29f, -58f), new Vector2(36f, -50f), new Vector2(37f, -9f) })
            PlacePalm(propsRoot, "Pier Beach Palm " + (++pi).ToString("00"), p.x, 0.06f, p.y, Rand(prng, 0f, 360f), Rand(prng, 1.1f, 1.5f));
    }

    static void BuildFerrisWheel(Transform parent)
    {
        // ---- static support: plinth, A-frame legs, cross ties, hub drum
        var c = NewChunk("Ferris Wheel Support");
        BoxE(c, "MI_ConcretePanel", 108f, 124f, 0.75f, 1.35f, -33.5f, -14.5f, 4f, 4f, "M_Concrete", 63);
        foreach (float lx in new[] { 114.2f, 117.8f })
        {
            foreach (float lz in new[] { -32.6f, -15.4f })
                Beam(c, "MI_Shed_Steel", new Vector3(lx, 1.35f, lz), new Vector3(lx, 20.25f, -24f + Mathf.Sign(lz + 24f) * 0.5f), 0.5f, 0.55f, 3f, 3f);
            Beam(c, "MI_Shed_Steel", new Vector3(lx, 9.6f, -28.2f), new Vector3(lx, 9.6f, -19.8f), 0.3f, 0.3f, 3f, 3f);
            Beam(c, "MI_Shed_Steel", new Vector3(lx, 2.0f, -31.6f), new Vector3(lx, 9.4f, -28.4f), 0.2f, 0.2f, 2f, 2f);
            Beam(c, "MI_Shed_Steel", new Vector3(lx, 2.0f, -16.4f), new Vector3(lx, 9.4f, -19.6f), 0.2f, 0.2f, 2f, 2f);
        }
        BoxE(c, "MI_Shed_Coral", 115.2f, 116.8f, 19.15f, 21.35f, -25.1f, -22.9f, 2f, 2f, null, 63);
        BoxE(c, "MI_Stucco_Coral", 113.2f, 118.8f, 1.35f, 2.35f, -26.2f, -21.8f, 2f, 2f, "MI_MetalRoof", 62);   // ticket booth at the base
        SaveChunk(c, parent, true, true, true).name = "Ferris Wheel Support";

        // ---- rotating wheel (hub-local coordinates: axle along X, wheel in the Y-Z plane)
        var w = NewChunk("Ferris Wheel");
        const float R = 17f;
        const int seg = 32;
        for (int i = 0; i < seg; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / seg;
            Vector3 radial = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            Vector3 tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
            float segLen = 2f * Mathf.PI * R / seg + 0.12f;
            BoxFrame(w, i % 2 == 0 ? "MI_Trim_White" : "MI_Shed_Coral", radial * R, Vector3.right, tangent, radial, 0.42f, segLen * 0.5f, 0.32f, 4f, 2f, null, null, 63);
            // inner ring
            float R2 = R * 0.62f;
            BoxFrame(w, "MI_Trim_White", radial * R2, Vector3.right, tangent, radial, 0.22f, (2f * Mathf.PI * R2 / seg) * 0.5f + 0.06f, 0.18f, 4f, 2f, null, null, 63);
        }
        // spokes
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            Vector3 dir = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            float da = 12f * Mathf.PI / 180f * (i % 2 == 0 ? 1f : -1f);
            Vector3 dir2 = new Vector3(0f, Mathf.Cos(a + da), Mathf.Sin(a + da));
            Beam(w, "MI_Chrome", dir * 1.3f, dir2 * R, 0.13f, 0.13f, 2f, 2f);
        }
        // hub
        BoxE(w, "MI_Shed_Coral", -0.7f, 0.7f, -1.5f, 1.5f, -1.5f, 1.5f, 2f, 2f, null, 63);
        // gondolas hanging on the inside of the rim
        string[] cab = { "MI_Shed_Coral", "MI_Shed_Teal", "MI_Shed_Blue", "MI_Shed_Steel" };
        for (int i = 0; i < 16; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / 16f;
            Vector3 radial = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            Vector3 tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
            Vector3 pos = radial * (R - 1.65f);
            BoxFrame(w, cab[i % 4], pos, Vector3.right, radial, tangent, 0.92f, 1.0f, 1.05f, 2f, 2f, null, null, 63);
            BoxFrame(w, "MI_House_Window", pos, Vector3.right, radial, tangent, 0.955f, 0.44f, 0.8f, 2f, 2f, null, null, 63);
        }
        // warm rim lights
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            Blob(w, "MI_Emit_Warm", 0f, Mathf.Cos(a) * (R + 0.38f), Mathf.Sin(a) * (R + 0.38f), 0.3f, 0.3f, 0.3f, 6, 3);
        }
        var wheelGo = SaveChunk(w, parent, false, true, false);
        wheelGo.name = "Ferris Wheel (spins)";
        wheelGo.transform.localPosition = new Vector3(116f, 20.25f, -24f);
        var spinner = wheelGo.AddComponent<WorldSpinner>();
        spinner.axis = Vector3.right;
        spinner.degreesPerSecond = 6f;
    }

    // ================================================================ QUAY BRIDGE (over the turning basin, x = -262)
    static void BuildBridge(Transform parent)
    {
        var c = NewChunk("Quay Bridge");
        // deck body (the asphalt and sidewalks on top come from the ring roads chunk)
        BoxE(c, "MI_ConcretePanel", -274.9f, -249.1f, -0.9f, -0.015f, -446f, -404f, 6f, 6f, "M_Concrete", 63);
        // solid parapet rails on both sidewalk edges
        foreach (float rx in new[] { -274.55f, -249.45f })
        {
            for (float z = -443.5f; z <= -406.6f; z += 3.7f)
                BoxE(c, "MI_ConcretePanel", rx - 0.14f, rx + 0.14f, SY, 1.32f, z - 0.14f, z + 0.14f, 2f, 2f, null, 62);
            BoxE(c, "MI_ConcretePanel", rx - 0.2f, rx + 0.2f, 1.2f, 1.44f, -446f, -404f, 3f, 1f, null, 63);
        }
        // four pylons in the water with lamp globes and stay cables to mid-span
        foreach (float px in new[] { -275.9f, -248.1f })
            foreach (float pz in new[] { -443f, -407f })
            {
                BoxE(c, "MI_ConcretePanel", px - 0.9f, px + 0.9f, -0.8f, 8.0f, pz - 0.9f, pz + 0.9f, 3f, 4f, "MI_ConcretePanel", 62);
                BoxE(c, "MI_Stucco_Coral", px - 1.08f, px + 1.08f, 8.0f, 8.7f, pz - 1.08f, pz + 1.08f, 3f, 2f, null, 63);
                Blob(c, "MI_Emit_Warm", px, 9.15f, pz, 0.34f, 0.34f, 0.34f, 6, 3);
                float ex = px < -262f ? -274.8f : -249.2f;
                Beam(c, "MI_LampPost", new Vector3(px, 7.4f, pz), new Vector3(ex, 0.5f, -425f), 0.13f, 0.13f, 2f, 2f);
            }
        SaveChunk(c, parent, true, true, true).name = "Quay Bridge (pylons, cables, balustrade)";
    }

    // ================================================================ traffic signal poles, signs, road blocks, strip palms
    static void BuildMapProps(Transform parent, Transform propsRoot)
    {
        var sigRoot = new GameObject("Traffic Signal Poles").transform;
        sigRoot.SetParent(parent, false);

        // J1: four-way, Downtown avenue x Tower Street
        Signal(sigRoot, "Signal J1 NE n-s", -112.8f, 637.3f, 180f, 0, 1);
        Signal(sigRoot, "Signal J1 NW n-s", -135.2f, 637.3f, 180f, 0, 1);
        Signal(sigRoot, "Signal J1 SW n-s", -135.2f, 614.7f, 0f, 0, 1);
        Signal(sigRoot, "Signal J1 SE n-s", -112.8f, 614.7f, 0f, 0, 1);
        Signal(sigRoot, "Signal J1 SE e-w", -113.6f, 615.5f, 270f, 0, 0);
        Signal(sigRoot, "Signal J1 NE e-w", -113.6f, 636.5f, 270f, 0, 0);
        Signal(sigRoot, "Signal J1 SW e-w", -134.4f, 615.5f, 90f, 0, 0);
        Signal(sigRoot, "Signal J1 NW e-w", -134.4f, 636.5f, 90f, 0, 0);

        // Dock junctions: kind 1 (ring runs north-south)
        float[] dockZ = { 300f, 120f, -120f };
        for (int j = 0; j < 3; j++)
        {
            float gz = dockZ[j];
            int jn = j + 1;
            Signal(sigRoot, "Signal J" + (jn + 1) + " N right", -250.8f, gz + 11.2f, 180f, jn, 1);
            Signal(sigRoot, "Signal J" + (jn + 1) + " N left", -273.2f, gz + 11.2f, 180f, jn, 1);
            Signal(sigRoot, "Signal J" + (jn + 1) + " S right", -250.8f, gz - 11.2f, 0f, jn, 1);
            Signal(sigRoot, "Signal J" + (jn + 1) + " S left", -273.2f, gz - 11.2f, 0f, jn, 1);
            Signal(sigRoot, "Signal J" + (jn + 1) + " side N", -247.6f, gz + 11.4f, 270f, jn, 0);
            Signal(sigRoot, "Signal J" + (jn + 1) + " side S", -247.6f, gz - 11.4f, 270f, jn, 0);
        }

        // Suburb junctions: kind 2 (ring runs east-west)
        float[] resX = { -160f, -70f };
        for (int j = 0; j < 2; j++)
        {
            float gx = resX[j];
            int jn = j + 4;
            Signal(sigRoot, "Signal J" + (jn + 1) + " EB right", gx + 6.6f, -497.0f, 270f, jn, 0);
            Signal(sigRoot, "Signal J" + (jn + 1) + " WB right", gx - 6.6f, -497.0f, 90f, jn, 0);
            Signal(sigRoot, "Signal J" + (jn + 1) + " EB left", gx + 6.6f, -475.0f, 270f, jn, 0);
            Signal(sigRoot, "Signal J" + (jn + 1) + " WB left", gx - 6.6f, -475.0f, 90f, jn, 0);
            Signal(sigRoot, "Signal J" + (jn + 1) + " side E", gx + 5.6f, -498.4f, 180f, jn, 1);
            Signal(sigRoot, "Signal J" + (jn + 1) + " side W", gx - 5.6f, -498.4f, 180f, jn, 1);
        }

        // pole signs at the new junctions
        PlaceStreetSign(propsRoot, 1, -138.5f, 614.3f, 0f);
        PlaceStreetSign(propsRoot, 2, -109.5f, 614.3f, 0f);
        PlaceStreetSign(propsRoot, 3, -138.5f, 637.7f, 180f);
        PlaceStreetSign(propsRoot, 4, -109.5f, 637.7f, 180f);
        foreach (float gz in dockZ)
        {
            PlaceStreetSign(propsRoot, 1, -250.8f, gz + 12.2f, 180f);
            PlaceStreetSign(propsRoot, 3, -250.8f, gz - 12.2f, 0f);
            PlaceStreetSign(propsRoot, 2, -246.2f, gz + 12.2f, 270f);
        }
        foreach (float gx in resX)
        {
            PlaceStreetSign(propsRoot, 4, gx + 7.4f, -497.2f, 0f);
            PlaceStreetSign(propsRoot, 2, gx - 7.4f, -497.2f, 0f);
            PlaceStreetSign(propsRoot, 3, gx + 7.4f, -475.4f, 180f);
        }
        // extra pole signs along the docks quay road and the suburbs road
        for (float z = -380f; z <= 540f; z += 92f) PlaceStreetSign(propsRoot, 2, -249.9f, z, 0f);
        foreach (float x in new[] { -236f, -150f, -44f, 14f }) PlaceStreetSign(propsRoot, 1, x, -475.6f, 180f);

        // road blocks closing the dead ends: Tower Street south end and the three dock side streets
        for (int i = 0; i < 6; i++)
            PlaceRoadBlock(propsRoot, 1 + (i % 4), -131.2f + i * 2.9f, 567.6f, 0f, 0.02f);
        float[] streetEnd = { -136f, -124f, -130f };
        for (int s = 0; s < 3; s++)
            for (int i = 0; i < 6; i++)
                PlaceRoadBlock(propsRoot, 1 + ((i + s) % 4), streetEnd[s] + 1.5f, dockZ[s] - 7.25f + i * 2.9f, 90f, 0.02f);

        // palms along the old strip south of the hotels (z -404..-260) and north of the old palm run (z 300..520)
        var rng = new System.Random(809);
        int pi = 0;
        for (float z = -402f; z <= -262f; z += 16f)
        {
            PlacePalm(propsRoot, "Strip Palm S " + (++pi).ToString("00"), -11.85f, 0.16f, z, Rand(rng, 0f, 360f), Rand(rng, 1.2f, 1.5f));
            PlacePalm(propsRoot, "Strip Palm S " + (++pi).ToString("00"), 11.65f, 0.16f, z + 8f, Rand(rng, 0f, 360f), Rand(rng, 1.2f, 1.5f));
        }
        for (float z = 300f; z <= 540f; z += 20f)
        {
            PlacePalm(propsRoot, "Strip Palm N " + (++pi).ToString("00"), 11.65f, 0.16f, z, Rand(rng, 0f, 360f), Rand(rng, 1.2f, 1.5f));
            PlacePalm(propsRoot, "Strip Palm N " + (++pi).ToString("00"), -11.85f, 0.16f, z + 10f, Rand(rng, 0f, 360f), Rand(rng, 1.2f, 1.5f));
        }
    }
}
