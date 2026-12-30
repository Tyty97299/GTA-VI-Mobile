using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Splines;

/// <summary>
/// v0.4.0 Track 3: builds the bay causeway as a spline ribbon (deck, raised kerbs + walkways,
/// concrete barriers, steel rails, fascia, piers, lamp posts), the overlook roundabout, the turning
/// pad at the base, a matching MeshCollider, and the closed traffic loop driven by CausewayTraffic.
/// The road centre line is a SplineContainer saved in the scene. Idempotent: rebuilds "V040 Causeway".
/// Run: unity command script run --file Assets/ViceCity/Editor/V040SplineRoads.cs --entry V040SplineRoads.Build
/// </summary>
public static class V040SplineRoads
{
    private const string ScenePath = "Assets/Scenes/ViceCity.unity";
    private const string ReportPath = "Tools/Blender/reports/v040_spline_roads.txt";
    private const string RootName = "V040 Causeway";

    // Cross-section (metres, relative to the road centre line at road height 0).
    private const float RoadHalf = 4.2f;
    private const float WalkOuter = 6.0f;
    private const float SideTop = 0.20f;
    private const float BarrierInner = 5.60f;
    private const float BarrierTop = 1.05f;
    private const float RailTop = 1.13f;
    private const float DeckBottom = -1.10f;
    private const float LaneOffset = 2.0f;

    // Causeway centre line: turning pad -> ramp -> curve -> over-water straight north -> overlook
    // terrace (open sea at x = 98.5, z = 700; the old north-west corner was inside Downtown skeleton towers).
    private static readonly Vector3[] Knots =
    {
        new Vector3(24.5f, 0.21f, 548f),
        new Vector3(26.6f, 0.34f, 548f),
        new Vector3(70.5f, 5.05f, 548f),
        new Vector3(84.0f, 5.05f, 548f),
        new Vector3(98.5f, 5.05f, 562.5f),
        new Vector3(98.5f, 5.05f, 600f),
        new Vector3(98.5f, 5.05f, 640f),
        new Vector3(98.5f, 5.05f, 684.4f),
    };
    private static readonly Vector3 PadCenter = new Vector3(17f, 0.21f, 548f);
    private const float PadRadius = 7.5f;
    private static readonly Vector3 OverlookCenter = new Vector3(98.5f, 5.05f, 700f);
    private const float OverlookRoadR = 15.6f;
    private const float OverlookWalkIn = 14.0f;
    private const float OverlookWalkOut = 15.2f;
    private const float IslandR = 3.4f;
    private const float IslandH = 0.25f;

    // ------------------------------------------------------------------ helpers

    private class MeshBuf
    {
        public readonly List<Vector3>[] v;
        public readonly List<int>[] t;
        public readonly List<Vector2>[] uv;

        public MeshBuf(int subs)
        {
            v = new List<Vector3>[subs]; t = new List<int>[subs]; uv = new List<Vector2>[subs];
            for (int i = 0; i < subs; i++) { v[i] = new List<Vector3>(); t[i] = new List<int>(); uv[i] = new List<Vector2>(); }
        }

        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = v[sub].Count;
            v[sub].Add(a); v[sub].Add(b); v[sub].Add(c); v[sub].Add(d);
            uv[sub].Add(ua); uv[sub].Add(ub); uv[sub].Add(uc); uv[sub].Add(ud);
            t[sub].Add(i); t[sub].Add(i + 1); t[sub].Add(i + 2);
            t[sub].Add(i); t[sub].Add(i + 2); t[sub].Add(i + 3);
        }

        public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            int i = v[sub].Count;
            v[sub].Add(a); v[sub].Add(b); v[sub].Add(c);
            uv[sub].Add(ua); uv[sub].Add(ub); uv[sub].Add(uc);
            t[sub].Add(i); t[sub].Add(i + 1); t[sub].Add(i + 2);
        }

        public Mesh ToMesh(Material[] mats)
        {
            var mesh = new Mesh { name = "V040Causeway" };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>();
            var subs = new List<int[]>();
            for (int s = 0; s < v.Length; s++)
            {
                int baseIdx = verts.Count;
                verts.AddRange(v[s]); uvs.AddRange(uv[s]);
                var idx = t[s].ToArray();
                for (int k = 0; k < idx.Length; k++) idx[k] += baseIdx;
                subs.Add(idx);
            }
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = v.Length;
            for (int s = 0; s < v.Length; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    private static readonly Vector3 Up = Vector3.up;

    /// <summary>Quad between sample i0 and i1: edge A at (xa, ya), edge B at (xb, yb). Order (A,B) sets the facing.</summary>
    private static void Sweep(MeshBuf mb, int sub, Vector3[] P, Vector3[] R, float[] S, int i0, int i1, float xa, float ya, float xb, float yb, float ua, float ub)
    {
        Vector3 a0 = P[i0] + R[i0] * xa + Up * ya;
        Vector3 a1 = P[i1] + R[i1] * xa + Up * ya;
        Vector3 b1 = P[i1] + R[i1] * xb + Up * yb;
        Vector3 b0 = P[i0] + R[i0] * xb + Up * yb;
        mb.Quad(sub, a0, a1, b1, b0, new Vector2(ua, S[i0]), new Vector2(ua, S[i1]), new Vector2(ub, S[i1]), new Vector2(ub, S[i0]));
    }

    private static void AddBox(MeshBuf mb, int sub, Vector3 c, Vector3 axU, Vector3 axV, Vector3 axW, float hU, float hV, float hW)
    {
        Vector3 U = axU * hU, V = axV * hV, W = axW * hW;
        Face(mb, sub, c, V, W);   // +U
        Face(mb, sub, c, W, V);   // -U
        Face(mb, sub, c, W, U);   // +V
        Face(mb, sub, c, U, W);   // -V
        Face(mb, sub, c, U, V);   // +W
        Face(mb, sub, c, V, U);   // -W
    }

    private static void Face(MeshBuf mb, int sub, Vector3 c, Vector3 u, Vector3 v)
    {
        mb.Quad(sub, c - u - v, c + u - v, c + u + v, c - u + v, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
    }

    // ------------------------------------------------------------------ build

    [MenuItem("ViceCity/V040/Build Spline Causeway")]
    public static void Build()
    {
        var sb = new StringBuilder();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        GameObject old = GameObject.Find(RootName);
        if (old != null) Object.DestroyImmediate(old);
        GameObject root = new GameObject(RootName);

        // ---- Materials
        Material mAsphalt = FindMat("V035_Asphalt", "M_Asphalt");
        Material mConcrete = FindMat("V035_CurbConcrete", "M_Concrete");
        Material mMetal = FindMat("MI_MetalDark", "M_Metal");
        Material mLamp = FindMat("MI_Emit_LampWarm", "MI_Emit_Lamp", "MI_Lamp", "MI_Trim_White");
        if (mLamp == null) mLamp = mMetal;
        sb.AppendLine("mats: asphalt=" + Name(mAsphalt) + " concrete=" + Name(mConcrete) + " metal=" + Name(mMetal) + " lamp=" + Name(mLamp));

        // ---- Spline (saved in the scene)
        GameObject splineGo = new GameObject("V040 Causeway Spline");
        splineGo.transform.SetParent(root.transform, false);
        var container = splineGo.AddComponent<SplineContainer>();
        Spline spline = container.Spline;
        spline.Clear();
        int kc = Knots.Length;
        for (int i = 0; i < kc; i++)
        {
            Vector3 prev = Knots[Mathf.Max(0, i - 1)], next = Knots[Mathf.Min(kc - 1, i + 1)];
            Vector3 tan = (next - prev) / 6f;
            // Monotone height handles: no vertical tangent at a flat knot (stops a hump past the ramp top).
            if ((next.y - Knots[i].y) * (Knots[i].y - prev.y) <= 0f) tan.y = 0f;
            spline.Add(new BezierKnot(Knots[i], -tan, tan));
        }

        // ---- Dense sample + arc-length resample
        const int Dense = 1600;
        var dP = new Vector3[Dense + 1]; var dS = new float[Dense + 1];
        for (int i = 0; i <= Dense; i++)
        {
            dP[i] = (Vector3)spline.EvaluatePosition(i / (float)Dense);
            dS[i] = i == 0 ? 0f : dS[i - 1] + Vector3.Distance(dP[i - 1], dP[i]);
        }
        float total = dS[Dense];
        const float Step = 1.0f;
        int n = Mathf.Max(8, Mathf.FloorToInt(total / Step) + 1);
        var P = new Vector3[n]; var S = new float[n];
        int ptr = 0;
        for (int i = 0; i < n; i++)
        {
            float target = Mathf.Min(i * Step, total);
            while (ptr < Dense - 1 && dS[ptr + 1] < target) ptr++;
            float seg = Mathf.Max(dS[ptr + 1] - dS[ptr], 0.0001f);
            float f = Mathf.Clamp01((target - dS[ptr]) / seg);
            P[i] = Vector3.Lerp(dP[ptr], dP[ptr + 1], f);
            S[i] = target;
        }
        var R = new Vector3[n];
        float maxY = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = P[Mathf.Max(0, i - 1)], b = P[Mathf.Min(n - 1, i + 1)];
            Vector3 t = b - a; t.y = 0f;
            if (t.sqrMagnitude < 0.0001f) t = Vector3.forward;
            t.Normalize();
            R[i] = Vector3.Cross(Up, t).normalized;   // right side of travel
            if (P[i].y > maxY) maxY = P[i].y;
        }
        sb.AppendLine("spline: knots=" + kc + " length=" + total.ToString("0.0") + "m samples=" + n + " maxY=" + maxY.ToString("0.00"));

        // ---- Ribbon deck (submeshes: 0 asphalt, 1 concrete, 2 metal)
        var deck = new MeshBuf(3);
        for (int i = 0; i < n - 1; i++)
        {
            int a = i, b = i + 1;
            // road
            Sweep(deck, 0, P, R, S, a, b, -RoadHalf, 0f, RoadHalf, 0f, -RoadHalf, RoadHalf);
            // left walkway top + inner kerb face
            Sweep(deck, 1, P, R, S, a, b, -WalkOuter, SideTop, -RoadHalf, SideTop, -WalkOuter, -RoadHalf);
            Sweep(deck, 1, P, R, S, a, b, -RoadHalf, SideTop, -RoadHalf, 0f, SideTop, 0f);
            // right walkway top + inner kerb face
            Sweep(deck, 1, P, R, S, a, b, RoadHalf, SideTop, WalkOuter, SideTop, RoadHalf, WalkOuter);
            Sweep(deck, 1, P, R, S, a, b, RoadHalf, 0f, RoadHalf, SideTop, 0f, SideTop);
            // left barrier: inner face (toward road), top, outer fascia
            Sweep(deck, 1, P, R, S, a, b, -BarrierInner, BarrierTop, -BarrierInner, SideTop, BarrierTop, SideTop);
            Sweep(deck, 1, P, R, S, a, b, -WalkOuter, BarrierTop, -BarrierInner - 0.25f, BarrierTop, -WalkOuter, -BarrierInner);
            Sweep(deck, 1, P, R, S, a, b, -WalkOuter, DeckBottom, -WalkOuter, BarrierTop, DeckBottom, BarrierTop);
            // right barrier: inner face (toward road), top, outer fascia
            Sweep(deck, 1, P, R, S, a, b, BarrierInner, SideTop, BarrierInner, BarrierTop, SideTop, BarrierTop);
            Sweep(deck, 1, P, R, S, a, b, BarrierInner + 0.25f, BarrierTop, WalkOuter, BarrierTop, BarrierInner, WalkOuter);
            Sweep(deck, 1, P, R, S, a, b, WalkOuter, BarrierTop, WalkOuter, DeckBottom, BarrierTop, DeckBottom);
            // underside
            Sweep(deck, 1, P, R, S, a, b, WalkOuter, DeckBottom, -WalkOuter, DeckBottom, WalkOuter, -WalkOuter);
            // steel rail caps on the barriers
            Sweep(deck, 2, P, R, S, a, b, -BarrierInner - 0.35f, RailTop, -BarrierInner - 0.13f, RailTop, -WalkOuter, -BarrierInner);
            Sweep(deck, 2, P, R, S, a, b, BarrierInner + 0.13f, RailTop, BarrierInner + 0.35f, RailTop, BarrierInner, WalkOuter);
        }
        // ---- Turning pad at the base (road disc + kerb ring)
        var padCol = new MeshBuf(1);
        Disc(deck, 0, PadCenter, PadRadius, 0f, 32);
        Disc(padCol, 0, PadCenter, PadRadius, 0f, 32);
        Collar(deck, 1, PadCenter, PadRadius, 0f, 0.14f, 32, false);
        Ring(deck, 1, PadCenter, PadRadius, PadRadius + 0.35f, 0.14f, 0f, 360f, 36, false);

        // ---- Overlook terrace (disc r = 15.6, island, raised walkway ring, barrier ring, fascia, rails)
        var ovCol = new MeshBuf(1);
        const float gapBar = 17.0f, gapWalk = 18.5f;
        Disc(deck, 0, OverlookCenter, OverlookRoadR, 0f, 56);
        Disc(ovCol, 0, OverlookCenter, OverlookRoadR, 0f, 56);
        // island: skirt (facing out) + top
        Collar(deck, 1, OverlookCenter, IslandR, 0f, IslandH, 28, true);
        Disc(deck, 1, OverlookCenter, IslandR, IslandH, 28);
        Collar(ovCol, 0, OverlookCenter, IslandR, 0f, IslandH, 28, true);
        Disc(ovCol, 0, OverlookCenter, IslandR, IslandH, 28);
        // The neck opens on the SOUTH side of the terrace (approach from the south, heading north).
        float gapBar0 = 270f + gapBar, gapBar1 = 630f - gapBar, gapWalk0 = 270f + gapWalk, gapWalk1 = 630f - gapWalk;
        // walkway ring (raised) + inner kerb face
        Ring(deck, 1, OverlookCenter, OverlookWalkIn, OverlookWalkOut, SideTop, gapWalk0, gapWalk1, 48, false);
        Ring(deck, 1, OverlookCenter, OverlookWalkOut, OverlookRoadR - 0.4f, SideTop, gapBar0, gapBar1, 48, false);
        Collar(deck, 1, OverlookCenter, OverlookWalkIn, 0f, SideTop, 48, false, gapWalk0, gapWalk1);
        // barrier ring: inner face (toward centre), top (r 15.2..15.6), fascia
        Collar(deck, 1, OverlookCenter, OverlookWalkOut, SideTop, BarrierTop, 48, false, gapBar0, gapBar1);
        Ring(deck, 1, OverlookCenter, OverlookWalkOut, OverlookRoadR, BarrierTop, gapBar0, gapBar1, 48, false);
        Collar(deck, 1, OverlookCenter, OverlookRoadR, DeckBottom, BarrierTop, 56, true);
        Ring(deck, 1, OverlookCenter, OverlookRoadR - 0.02f, OverlookRoadR, RailTop, gapBar0 + 1.0f, gapBar1 - 1.0f, 48, false);
        // underside
        DiscDown(deck, 1, OverlookCenter, OverlookRoadR, DeckBottom, 40);
        // barrier end caps at the neck opening
        for (int side = -1; side <= 1; side += 2)
        {
            float ang = (side < 0 ? 270f - gapBar : 270f + gapBar) * Mathf.Deg2Rad;
            Vector3 inward = -new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 radial = -inward;
            Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * side;
            Vector3 c = OverlookCenter + radial * (OverlookWalkOut + OverlookRoadR) * 0.5f + Up * (SideTop + BarrierTop) * 0.5f;
            AddBox(deck, 1, c, radial, tangent, Up, (OverlookRoadR - OverlookWalkOut) * 0.5f, 0.02f, (BarrierTop - SideTop) * 0.5f);
        }
        // collider for the terrace: walkway ring, barrier ring inner wall + top
        Ring(ovCol, 0, OverlookCenter, OverlookWalkIn, OverlookWalkOut + 0.1f, SideTop, gapWalk0, gapWalk1, 48, false);
        Collar(ovCol, 0, OverlookCenter, OverlookWalkOut, SideTop, BarrierTop + 0.05f, 48, false, gapBar0, gapBar1);
        Ring(ovCol, 0, OverlookCenter, OverlookWalkOut, OverlookRoadR, BarrierTop, gapBar0, gapBar1, 48, false);

        // ---- Neck wedge fill between the spline end (z = 684.4, heading north) and the terrace circle
        var neck = new MeshBuf(1);
        float endZ = P[n - 1].z, endY = P[n - 1].y, neckCx = OverlookCenter.x;
        for (int side = -1; side <= 1; side += 2)
        {
            const int K = 8;
            for (int k = 0; k < K; k++)
            {
                float dx0 = side * RoadHalf * (k / (float)K);
                float dx1 = side * RoadHalf * ((k + 1) / (float)K);
                float zc0 = OverlookCenter.z - Mathf.Sqrt(Mathf.Max(0.01f, OverlookRoadR * OverlookRoadR - dx0 * dx0));
                float zc1 = OverlookCenter.z - Mathf.Sqrt(Mathf.Max(0.01f, OverlookRoadR * OverlookRoadR - dx1 * dx1));
                Vector3 a = new Vector3(neckCx + dx0, endY, endZ), b = new Vector3(neckCx + dx1, endY, endZ);
                Vector3 c = new Vector3(neckCx + dx1, endY, zc1), d = new Vector3(neckCx + dx0, endY, zc0);
                Vector2 ua = new Vector2(a.x, a.z), ub = new Vector2(b.x, b.z), uc = new Vector2(c.x, c.z), ud = new Vector2(d.x, d.z);
                if (side > 0)
                {
                    deck.Quad(0, a, d, c, b, ua, ud, uc, ub);
                    neck.Quad(0, a, d, c, b, ua, ud, uc, ub);
                }
                else
                {
                    deck.Quad(0, a, b, c, d, ua, ub, uc, ud);
                    neck.Quad(0, a, b, c, d, ua, ub, uc, ud);
                }
            }
        }

        // ---- Ribbon collider (road, walkways, barrier inner faces + tops)
        var col = new MeshBuf(1);
        for (int i = 0; i < n - 1; i++)
        {
            int a = i, b = i + 1;
            Sweep(col, 0, P, R, S, a, b, -RoadHalf, 0f, RoadHalf, 0f, 0, 0);
            Sweep(col, 0, P, R, S, a, b, -WalkOuter, SideTop, -RoadHalf, SideTop, 0, 0);
            Sweep(col, 0, P, R, S, a, b, -BarrierInner, BarrierTop + 0.08f, -BarrierInner, SideTop, 0, 0);
            Sweep(col, 0, P, R, S, a, b, -WalkOuter, BarrierTop + 0.08f, -BarrierInner, BarrierTop + 0.08f, 0, 0);
            Sweep(col, 0, P, R, S, a, b, RoadHalf, SideTop, WalkOuter, SideTop, 0, 0);
            Sweep(col, 0, P, R, S, a, b, BarrierInner, SideTop, BarrierInner, BarrierTop + 0.08f, 0, 0);
            Sweep(col, 0, P, R, S, a, b, BarrierInner, BarrierTop + 0.08f, WalkOuter, BarrierTop + 0.08f, 0, 0);
        }

        // ---- Piers under the elevated deck (every 22 m)
        var piers = new MeshBuf(1);
        float nextPier = 30f;
        for (int i = 0; i < n; i++)
        {
            if (S[i] < nextPier) continue;
            if (P[i].y < 2.2f) { nextPier = S[i] + 6f; continue; }
            AddPier(piers, P[i], R[i], P[i].y);
            nextPier = S[i] + 22f;
        }
        // overlook piers: centre column + 4 outer columns
        AddPier(piers, OverlookCenter, Vector3.right, OverlookCenter.y, 2.6f);
        for (int k = 0; k < 4; k++)
        {
            float ang = (45f + k * 90f) * Mathf.Deg2Rad;
            Vector3 c = OverlookCenter + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 10.5f;
            AddPier(piers, c, Vector3.right, OverlookCenter.y, 1.4f);
        }

        // ---- Lamp posts along the elevated deck (alternating sides) + 4 on the overlook walkway
        var lamps = new MeshBuf(2);
        nextPier = 42f;
        int sideFlip = 1;
        for (int i = 0; i < n; i++)
        {
            if (S[i] < nextPier) continue;
            if (P[i].y < 2.6f) { nextPier = S[i] + 6f; continue; }
            AddLamp(lamps, P[i] + R[i] * (sideFlip * 5.8f) + Up * SideTop, -R[i] * sideFlip);
            sideFlip = -sideFlip;
            nextPier = S[i] + 24f;
        }
        for (int k = 0; k < 4; k++)
        {
            float ang = (45f + k * 90f) * Mathf.Deg2Rad;
            Vector3 radial = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            AddLamp(lamps, OverlookCenter + radial * 14.6f + Up * SideTop, -radial);
        }

        // ---- Build renderers
        Material[] deckMats = { mAsphalt, mConcrete, mMetal };
        GameObject deckGo = MakeRenderer("Causeway Deck", root.transform, deck.ToMesh(deckMats), deckMats);
        GameObject piersGo = MakeRenderer("Causeway Piers", root.transform, piers.ToMesh(new[] { mConcrete }), new[] { mConcrete });
        Material[] lampMats = { mMetal, mLamp };
        GameObject lampsGo = MakeRenderer("Causeway Lamps", root.transform, lamps.ToMesh(lampMats), lampMats);
        // combine collider meshes (ribbon + terrace + pad + neck) into one non-convex MeshCollider
        var allCol = new MeshBuf(1);
        JoinInto(allCol, 0, col); JoinInto(allCol, 0, ovCol); JoinInto(allCol, 0, padCol); JoinInto(allCol, 0, neck);
        GameObject colGo = new GameObject("Causeway Collider");
        colGo.transform.SetParent(root.transform, false);
        var mc = colGo.AddComponent<MeshCollider>();
        mc.sharedMesh = allCol.ToMesh(null);
        mc.convex = false;
        SetStatic(deckGo); SetStatic(piersGo); SetStatic(lampsGo); SetStatic(colGo);

        // ---- Closed traffic loop for CausewayTraffic
        var rp = new List<Vector3>(n * 2 + 120);
        var rl = new List<float>(n * 2 + 120);
        // outbound lane (right side of travel), from the pad to the overlook
        for (int i = 0; i < n; i++)
        {
            rp.Add(P[i] + R[i] * LaneOffset);
            rl.Add(P[i].y > 3.5f ? 8.0f : 7.0f);
        }
        // overlook roundabout (CCW), lane circle radius 8.0; starts at the south entry (270 deg)
        for (float ang = 285f; ang < 630f; ang += 3f)
        {
            float r = ang * Mathf.Deg2Rad;
            rp.Add(OverlookCenter + new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)) * 8.0f);
            rl.Add(6.0f);
        }
        // return lane (right side of travel when going back)
        for (int i = n - 1; i >= 0; i--)
        {
            rp.Add(P[i] - R[i] * LaneOffset);
            rl.Add(P[i].y > 3.5f ? 8.0f : 7.0f);
        }
        // base turning circle (CCW), lane circle radius 6.0
        for (float ang = 15f; ang <= 345f; ang += 9f)
        {
            float r = ang * Mathf.Deg2Rad;
            rp.Add(PadCenter + new Vector3(Mathf.Cos(r), 0f, Mathf.Sin(r)) * 6.0f);
            rl.Add(5.0f);
        }
        GameObject trafficGo = new GameObject("Causeway Traffic");
        trafficGo.transform.SetParent(root.transform, false);
        var ct = trafficGo.AddComponent<CausewayTraffic>();
        ct.points = rp.ToArray();
        ct.limits = rl.ToArray();
        ct.carCount = 3;
        sb.AppendLine("traffic loop: points=" + rp.Count);

        // ---- Palms: overlook island + two at the turning pad (V040 palm with vertex-colour wind)
        GameObject palmModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ViceCity/V040/Models/V040_Palm_1_1.fbx");
        int palms = 0;
        if (palmModel != null)
        {
            PlacePalm(root.transform, palmModel, OverlookCenter + Up * IslandH, 35f, 1.0f); palms++;
            PlacePalm(root.transform, palmModel, new Vector3(11.2f, 0.22f, 541.2f), 110f, 0.92f); palms++;
            PlacePalm(root.transform, palmModel, new Vector3(11.2f, 0.22f, 554.8f), 250f, 0.92f); palms++;
        }
        sb.AppendLine("palms placed=" + palms + " (model " + (palmModel != null ? "found" : "MISSING") + ")");

        // ---- Report numbers
        int tris = 0;
        foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            tris += mf.sharedMesh.triangles.Length / 3;
            sb.AppendLine("  " + mr.name + ": verts=" + mf.sharedMesh.vertexCount + " tris=" + mf.sharedMesh.triangles.Length / 3 + " mats=" + mr.sharedMaterials.Length);
        }
        sb.AppendLine("total render tris=" + tris);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, sb.ToString());
        Debug.Log("[V040SplineRoads] done\n" + sb);
    }

    // ------------------------------------------------------------------ geometry helpers

    private static void AddPier(MeshBuf mb, Vector3 top, Vector3 right, float roadY, float colHalf = 1.1f)
    {
        Vector3 fwd = Vector3.Cross(right, Up).normalized;
        float colTop = roadY - 1.1f, colBot = -3.0f;
        AddBox(mb, 0, new Vector3(top.x, (colTop + colBot) * 0.5f, top.z), right, Up, fwd, colHalf, (colTop - colBot) * 0.5f, colHalf);
        // hammerhead cap beam under the deck
        AddBox(mb, 0, new Vector3(top.x, roadY - 1.7f, top.z), right, Up, fwd, 5.2f, 0.62f, 1.05f);
    }

    private static void AddLamp(MeshBuf mb, Vector3 basePos, Vector3 inward)
    {
        Vector3 fwd = Vector3.Cross(Up, inward).normalized;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        // pole
        AddBox(mb, 0, basePos + Up * 2.7f, inward, Up, fwd, 0.08f, 2.7f, 0.08f);
        // arm reaching over the road
        Vector3 armC = basePos + Up * 5.42f + inward.normalized * 0.8f;
        AddBox(mb, 0, armC, inward, Up, fwd, 0.85f, 0.055f, 0.055f);
        // lamp head (emissive)
        Vector3 headC = basePos + Up * 5.32f + inward.normalized * 1.55f;
        AddBox(mb, 1, headC, inward, Up, fwd, 0.30f, 0.07f, 0.13f);
    }

    /// <summary>Flat disc (fan) facing UP. UVs are metres in world XZ. Winding: centre, next, current (CCW from above).</summary>
    private static void Disc(MeshBuf mb, int sub, Vector3 c, float r, float y, int segs)
    {
        Vector3 cc = new Vector3(c.x, c.y + y, c.z);
        for (int i = 0; i < segs; i++)
        {
            float a0 = i / (float)segs * Mathf.PI * 2f, a1 = (i + 1) / (float)segs * Mathf.PI * 2f;
            Vector3 p0 = cc + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r;
            Vector3 p1 = cc + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
            mb.Tri(sub, cc, p1, p0, new Vector2(cc.x, cc.z), new Vector2(p1.x, p1.z), new Vector2(p0.x, p0.z));
        }
    }

    /// <summary>Flat disc facing DOWN (underside).</summary>
    private static void DiscDown(MeshBuf mb, int sub, Vector3 c, float r, float y, int segs)
    {
        Vector3 cc = new Vector3(c.x, c.y + y, c.z);
        for (int i = 0; i < segs; i++)
        {
            float a0 = i / (float)segs * Mathf.PI * 2f, a1 = (i + 1) / (float)segs * Mathf.PI * 2f;
            Vector3 p0 = cc + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r;
            Vector3 p1 = cc + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
            mb.Tri(sub, cc, p0, p1, new Vector2(cc.x, cc.z), new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z));
        }
    }

    /// <summary>Flat ring (annulus) facing up between r0 and r1, from deg0 to deg1.</summary>
    private static void Ring(MeshBuf mb, int sub, Vector3 c, float r0, float r1, float y, float deg0, float deg1, int segs, bool planarUV)
    {
        float span = Mathf.Abs(deg1 - deg0);
        int steps = Mathf.Max(2, Mathf.CeilToInt(segs * span / 360f));
        for (int i = 0; i < steps; i++)
        {
            float a0 = Mathf.Lerp(deg0, deg1, i / (float)steps) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(deg0, deg1, (i + 1) / (float)steps) * Mathf.Deg2Rad;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 i0 = c + d0 * r0 + Up * y, i1 = c + d1 * r0 + Up * y, o1 = c + d1 * r1 + Up * y, o0 = c + d0 * r1 + Up * y;
            Vector2 u0 = planarUV ? new Vector2(i0.x, i0.z) : new Vector2(r0, a0 * r0);
            Vector2 u1 = planarUV ? new Vector2(i1.x, i1.z) : new Vector2(r0, a1 * r0);
            Vector2 u2 = planarUV ? new Vector2(o1.x, o1.z) : new Vector2(r1, a1 * r0);
            Vector2 u3 = planarUV ? new Vector2(o0.x, o0.z) : new Vector2(r1, a0 * r0);
            mb.Quad(sub, i0, i1, o1, o0, u0, u1, u2, u3);
        }
    }

    /// <summary>Vertical cylinder wall at radius r from y0 to y1. facingOut = true: normal away from centre.</summary>
    private static void Collar(MeshBuf mb, int sub, Vector3 c, float r, float y0, float y1, int segs, bool facingOut, float deg0 = 0f, float deg1 = 360f)
    {
        float span = Mathf.Abs(deg1 - deg0);
        int steps = Mathf.Max(2, Mathf.CeilToInt(segs * span / 360f));
        for (int i = 0; i < steps; i++)
        {
            float a0 = Mathf.Lerp(deg0, deg1, i / (float)steps) * Mathf.Deg2Rad;
            float a1 = Mathf.Lerp(deg0, deg1, (i + 1) / (float)steps) * Mathf.Deg2Rad;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            Vector3 t0 = c + d0 * r + Up * y1, t1 = c + d1 * r + Up * y1, b1 = c + d1 * r + Up * y0, b0 = c + d0 * r + Up * y0;
            Vector2 uv0 = new Vector2(a0 * r, y0), uv1 = new Vector2(a1 * r, y0), uv2 = new Vector2(a1 * r, y1), uv3 = new Vector2(a0 * r, y1);
            // (top0, top1, bot1, bot0) faces outward
            if (facingOut) mb.Quad(sub, t0, t1, b1, b0, uv3, uv2, uv1, uv0);
            else mb.Quad(sub, b0, b1, t1, t0, uv0, uv1, uv2, uv3);
        }
    }

    private static void JoinInto(MeshBuf dst, int sub, MeshBuf src)
    {
        var a = src.v[0]; var b = src.t[0]; var c = src.uv[0];
        int baseIdx = dst.v[sub].Count;
        dst.v[sub].AddRange(a); dst.uv[sub].AddRange(c);
        for (int i = 0; i < b.Count; i++) dst.t[sub].Add(b[i] + baseIdx);
    }

    private static GameObject MakeRenderer(string name, Transform parent, Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return go;
    }

    private static void PlacePalm(Transform parent, GameObject model, Vector3 pos, float yaw, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.name = "V040 Causeway Palm";
        SetStatic(go);
    }

    private static void SetStatic(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
    }

    private static Material FindMat(params string[] names)
    {
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/ViceCity" });
        foreach (string want in names)
        {
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == want) return AssetDatabase.LoadAssetAtPath<Material>(p);
            }
        }
        // Broad fallback: any material whose name contains one of the wanted fragments.
        foreach (string want in names)
        {
            string key = want.Replace("MI_", "").Replace("M_", "").Replace("V035_", "").Replace("V034_", "");
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p).IndexOf(key, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return AssetDatabase.LoadAssetAtPath<Material>(p);
            }
        }
        return null;
    }

    private static string Name(Material m) { return m != null ? m.name : "NULL"; }
}
