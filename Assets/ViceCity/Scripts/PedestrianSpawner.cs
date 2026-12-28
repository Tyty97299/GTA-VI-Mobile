using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sidewalk graph of the Vice City strip, built from the measured road mesh:
/// boulevard sidewalks at x = 13.5 (beach side) and x = -13.3 (hotel side), the side street
/// sidewalks at z = 26.2 and z = 38.9, and the two crossings at the junction.
/// </summary>
public class SidewalkGraph
{
    public Vector3[] nodes;
    public int[][] links;
    public int count;

    private List<Vector3> pts;
    private List<List<int>> adj;
    private readonly Dictionary<float, int[]> gapZOut = new Dictionary<float, int[]>();
    private readonly Dictionary<float, int[]> gapZIn = new Dictionary<float, int[]>();
    private readonly Dictionary<float, int[]> gapX = new Dictionary<float, int[]>();

    private const float Y = 0.18f, RY = 0.02f, PY = 0.75f;
    private const float XE = -1.525f, XW = -262f, ZN = 626f, ZS = -486f, CR = 22f, Walk = 11.5f;

    /// <summary>
    /// Sidewalk graph of the whole city: the old beach boulevard strip, the ring-road sidewalks around
    /// Downtown, the Docks and the Suburbs (both sides of every leg and all four corners), the district
    /// side streets, the residential streets, the beach pier and the stadium plaza.
    /// </summary>
    public static SidewalkGraph Build()
    {
        var g = new SidewalkGraph();
        g.pts = new List<Vector3>(1500);
        g.adj = new List<List<int>>(1500);
        g.BuildCity();
        g.count = g.pts.Count;
        g.nodes = g.pts.ToArray();
        g.links = new int[g.count][];
        for (int i = 0; i < g.count; i++) g.links[i] = g.adj[i].ToArray();
        g.pts = null;
        g.adj = null;
        return g;
    }

    private void BuildCity()
    {
        float nOut = ZN + Walk, nIn = ZN - Walk, sOut = ZS - Walk, sIn = ZS + Walk, wOut = XW - Walk, wIn = XW + Walk;

        // ---------- 1. Old hotel strip (beach boulevard)
        int eS = N(13.5f, -410f);
        int eN = Chain(eS, 13.5f, -402f, 13.5f, 556f, 8f);
        int wS = N(-13.3f, -410f);
        int wA = Chain(wS, -13.3f, -402f, -13.3f, 24f, 8f);
        int mouth = N(-12.9f, 32f, RY);
        L(wA, mouth);
        int wB = N(-13.3f, 40f);
        L(mouth, wB);
        int wN = Chain(wB, -13.3f, 48f, -13.3f, 556f, 8f);
        int eCross = Nearest(new Vector3(13.5f, 0f, 32f), 1.5f);
        if (eCross >= 0)
        {
            int c1 = N(4.8f, 31.6f, RY), c2 = N(-4.6f, 31.6f, RY);
            L(eCross, c1); L(c1, c2); L(c2, mouth);
        }
        int sn = N(-19.5f, 26.2f); L(wA, sn); Chain(sn, -25.5f, 26.2f, -100f, 26.2f, 6f);
        int ss = N(-19.5f, 38.9f); L(wB, ss); Chain(ss, -25.5f, 38.9f, -100f, 38.9f, 6f);

        // ---------- 2. Ring outer sidewalk: north on the beach side, west across Downtown, south down the quay, east through the Suburbs
        int p = Chain(eN, 12.8f, 561f, 10.0f, 568f, 5f);
        p = Chain(p, 10.0f, 576f, 10.0f, ZN - CR, 8f);
        p = ArcChain(p, XE - CR, ZN - CR, CR + Walk, 0f, 90f, 12f);
        p = Chain(p, -30f, nOut, -110f, nOut, 8f);
        int avenueOutEastEnd = p;
        int p2s = N(-136.9f, nOut);
        p2s = Chain(p2s, -144f, nOut, -234f, nOut, 8f);
        p = ArcChain(p2s, XW + CR, ZN - CR, CR + Walk, 90f, 180f, 12f);
        p = ChainGappedZ(p, wOut, ZN - CR, ZS + CR, 8f, new[] { 300f, 120f, -120f }, 9.3f, RY, gapZOut);
        p = ArcChain(p, XW + CR, ZS + CR, CR + Walk, 180f, 270f, 12f);
        p = ChainGappedX(p, sOut, XW + CR, XE - CR, 8f, new[] { -160f, -70f }, 8.3f, RY, gapX);
        p = ArcChain(p, XE - CR, ZS + CR, CR + Walk, 270f, 360f, 12f);
        p = Chain(p, 10.0f, ZS + CR + 6f, 10.0f, -424f, 8f);
        L(p, eS);

        // ---------- 3. Ring inner sidewalk: beach boulevard hotel side, inner side of every corner
        int q = Chain(wN, -13.1f, 561f, -13.025f, 568f, 5f);
        q = Chain(q, -13.025f, 576f, -13.025f, ZN - CR, 8f);
        q = ArcChain(q, XE - CR, ZN - CR, CR - Walk, 0f, 90f, 14f);
        q = Chain(q, -30f, nIn, -110f, nIn, 8f);
        int avenueInEastEnd = q;
        int q2s = N(-136.9f, nIn);
        q2s = Chain(q2s, -144f, nIn, -234f, nIn, 8f);
        q = ArcChain(q2s, XW + CR, ZN - CR, CR - Walk, 90f, 180f, 14f);
        q = ChainGappedZ(q, wIn, ZN - CR, ZS + CR, 8f, new[] { 300f, 120f, -120f }, 9.3f, RY, gapZIn);
        q = ArcChain(q, XW + CR, ZS + CR, CR - Walk, 180f, 270f, 14f);
        q = Chain(q, -234f, sIn, -30f, sIn, 8f);
        q = ArcChain(q, XE - CR, ZS + CR, CR - Walk, 270f, 360f, 14f);
        q = Chain(q, -13.025f, ZS + CR + 6f, -13.025f, -424f, 8f);
        L(q, wS);

        // ---------- 4. Downtown: Tower Street sidewalks (crossing the avenue) and the tower plaza loop
        float txE = -112.8f, txW = -135.2f;
        int te = Chain(-1, txE, 568f, txE, 610f, 7f);
        int teSouth = N(txE, nIn); L(te, teSouth); L(teSouth, avenueInEastEnd);
        int tc1 = N(txE, 620f, RY), tc2 = N(txE, ZN, RY), tc3 = N(txE, 632f, RY);
        L(teSouth, tc1); L(tc1, tc2); L(tc2, tc3);
        int teNorth = N(txE, nOut); L(tc3, teNorth); L(teNorth, avenueOutEastEnd);
        int teRun = Chain(teNorth, txE, 645f, txE, 740f, 7f);

        int tw = Chain(-1, txW, 568f, txW, 610f, 7f);
        int twSouth = N(txW, nIn); L(tw, twSouth); L(twSouth, q2s);
        int td1 = N(txW, 620f, RY), td2 = N(txW, ZN, RY), td3 = N(txW, 632f, RY);
        L(twSouth, td1); L(td1, td2); L(td2, td3);
        int twNorth = N(txW, nOut); L(td3, twNorth); L(twNorth, p2s);
        int twRun = Chain(twNorth, txW, 645f, txW, 740f, 7f);

        int pl1 = N(-130f, 744f), pl2 = N(-117f, 744f);
        L(teRun, pl2); L(twRun, pl1); L(pl1, pl2);
        int pl3 = N(-102f, 748f), pl4 = N(-102f, 762f), pl5 = N(-102f, 776f);
        int pl6 = N(-114f, 776f), pl7 = N(-134f, 776f), pl8 = N(-146f, 774f), pl9 = N(-146f, 760f), pl10 = N(-146f, 746f);
        L(pl2, pl3); L(pl3, pl4); L(pl4, pl5); L(pl5, pl6); L(pl6, pl7); L(pl7, pl8); L(pl8, pl9); L(pl9, pl10); L(pl10, pl1);

        // ---------- 5. Docks side streets east of the quay road
        DockStreet(120f, -124f);
        DockStreet(300f, -136f);
        DockStreet(-120f, -130f);

        // ---------- 6. Suburbs: two residential streets, the cross street between them and the cul-de-sac loops
        int[] ra = ResidentialStreet(-160f, gapX[-160f]);
        int[] rb = ResidentialStreet(-70f, gapX[-70f]);
        int cN = Chain(ra[0], -148f, -534f, -78f, -534f, 7f); L(cN, rb[2]);
        int cS = Chain(ra[1], -148f, -548.5f, -78f, -548.5f, 7f); L(cS, rb[3]);

        // ---------- 7. Beach pier deck and pier plaza loop
        int stripPier = Nearest(new Vector3(13.5f, 0f, -30f), 5f);
        int pe0 = N(16.5f, -30f, 0.45f);
        if (stripPier >= 0) L(stripPier, pe0);
        int pe = Chain(pe0, 22f, -30f, 96f, -30f, 10f, PY);
        int w1 = N(102f, -30f, PY), w2 = N(104f, -41f, PY), w3 = N(101f, -49f, PY), w4 = N(113f, -51f, PY);
        int w5 = N(127f, -51f, PY), w6 = N(136f, -41f, PY), w7 = N(136f, -27f, PY), w8 = N(130f, -13f, PY);
        int w9 = N(116f, -11f, PY), w10 = N(102f, -15f, PY), w11 = N(99f, -23f, PY);
        L(pe, w1); L(w1, w2); L(w2, w3); L(w3, w4); L(w4, w5); L(w5, w6); L(w6, w7); L(w7, w8); L(w8, w9); L(w9, w10); L(w10, w11); L(w11, w1);

        // ---------- 8. Stadium plaza loop in front of the stadium
        int sp0 = Nearest(new Vector3(-212f, 0f, -497.5f), 6f);
        int s1 = N(-208f, -504f), s2 = N(-232f, -508f), s3 = N(-244f, -518f), s4 = N(-240f, -532f);
        int s5 = N(-216f, -540f), s6 = N(-190f, -534f), s7 = N(-180f, -520f), s8 = N(-188f, -508f);
        if (sp0 >= 0) L(sp0, s1);
        L(s1, s2); L(s2, s3); L(s3, s4); L(s4, s5); L(s5, s6); L(s6, s7); L(s7, s8); L(s8, s1);
    }

    private void DockStreet(float z0, float deadEnd)
    {
        int[] corners;
        if (!gapZIn.TryGetValue(z0, out corners)) return;
        int a = Chain(-1, -246f, z0 + 8f, deadEnd + 4f, z0 + 8f, 7f);
        int b = Chain(-1, -246f, z0 - 8f, deadEnd + 4f, z0 - 8f, 7f);
        L(corners[0], a);
        L(corners[1], b);
        L(a, b);
    }

    /// <summary>Returns { eastBefore, eastAfter, westBefore, westAfter } corner nodes at the cross-street gap.</summary>
    private int[] ResidentialStreet(float x0, int[] ringCorners)
    {
        float xE = x0 + 6.3f, xW = x0 - 6.3f;
        var ge = new Dictionary<float, int[]>();
        var gw = new Dictionary<float, int[]>();
        int eStart = N(xE, -504f);
        int wStart = N(xW, -504f);
        if (ringCorners != null)
        {
            // ringCorners: { before = west side of the gap, after = east side of the gap }
            L(ringCorners[0], wStart);
            L(ringCorners[1], eStart);
        }
        int eEnd = ChainGappedZ(eStart, xE, -504f, -588f, 7f, new[] { -541f }, 7.5f, RY, ge);
        int wEnd = ChainGappedZ(wStart, xW, -504f, -588f, 7f, new[] { -541f }, 7.5f, RY, gw);
        int[] ce = ge[-541f], cw = gw[-541f];
        // Cul-de-sac turning loop at the south end (z -588 .. -606)
        int b1 = N(xE + 1.5f, -597f, RY), b2 = N(x0, -606f, RY), b3 = N(xW - 1.5f, -597f, RY);
        L(eEnd, b1); L(b1, b2); L(b2, b3); L(b3, wEnd);
        return new[] { ce[0], ce[1], cw[0], cw[1] };
    }

    private int N(float x, float z, float y = Y)
    {
        pts.Add(new Vector3(x, y, z));
        adj.Add(new List<int>(4));
        return pts.Count - 1;
    }

    private void L(int a, int b)
    {
        if (a < 0 || b < 0 || a == b) return;
        if (!adj[a].Contains(b)) adj[a].Add(b);
        if (!adj[b].Contains(a)) adj[b].Add(a);
    }

    private int Chain(int from, float x0, float z0, float x1, float z1, float step, float y = Y)
    {
        float dx = x1 - x0, dz = z1 - z0;
        float len = Mathf.Sqrt(dx * dx + dz * dz);
        int n = Mathf.Max(1, Mathf.RoundToInt(len / step));
        int prev = from;
        for (int i = 1; i <= n; i++)
        {
            float t = i / (float)n;
            int cur = N(x0 + dx * t, z0 + dz * t, y);
            if (prev >= 0) L(prev, cur);
            prev = cur;
        }
        return prev;
    }

    private int ArcChain(int from, float cx, float cz, float r, float a0, float a1, float stepDeg, float y = Y)
    {
        float sweep = Mathf.Abs(a1 - a0);
        int n = Mathf.Max(1, Mathf.RoundToInt(sweep / stepDeg));
        int prev = from;
        for (int i = 0; i <= n; i++)
        {
            if (i == 0 && prev >= 0) continue;
            float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad;
            int cur = N(cx + Mathf.Cos(a) * r, cz + Mathf.Sin(a) * r, y);
            if (prev >= 0) L(prev, cur);
            prev = cur;
        }
        return prev;
    }

    private int ChainGappedZ(int from, float x, float zStart, float zEnd, float step, float[] gaps, float gapHalf, float crossY, Dictionary<float, int[]> outGaps)
    {
        float d = zEnd < zStart ? -1f : 1f;
        var sorted = new List<float>(gaps);
        sorted.Sort((a, b) => d < 0 ? b.CompareTo(a) : a.CompareTo(b));
        int prev = from >= 0 ? from : N(x, zStart);
        float cursor = zStart;
        foreach (float gz in sorted)
        {
            float before = gz - d * gapHalf;
            float after = gz + d * gapHalf;
            prev = Chain(prev, x, cursor, x, before, step);
            int cross = N(x, gz, crossY); L(prev, cross);
            int afterNode = N(x, after); L(cross, afterNode);
            if (outGaps != null) outGaps[gz] = new[] { prev, afterNode };
            prev = afterNode;
            cursor = after;
        }
        prev = Chain(prev, x, cursor, x, zEnd, step);
        return prev;
    }

    private int ChainGappedX(int from, float z, float xStart, float xEnd, float step, float[] gaps, float gapHalf, float crossY, Dictionary<float, int[]> outGaps)
    {
        float d = xEnd < xStart ? -1f : 1f;
        var sorted = new List<float>(gaps);
        sorted.Sort((a, b) => d < 0 ? b.CompareTo(a) : a.CompareTo(b));
        int prev = from >= 0 ? from : N(xStart, z);
        float cursor = xStart;
        foreach (float gx in sorted)
        {
            float before = gx - d * gapHalf;
            float after = gx + d * gapHalf;
            prev = Chain(prev, cursor, z, before, z, step);
            int cross = N(gx, z, crossY); L(prev, cross);
            int afterNode = N(after, z); L(cross, afterNode);
            if (outGaps != null) outGaps[gx] = new[] { prev, afterNode };
            prev = afterNode;
            cursor = after;
        }
        prev = Chain(prev, cursor, z, xEnd, z, step);
        return prev;
    }

    private int Nearest(Vector3 p, float maxDist)
    {
        int best = -1;
        float bestSq = maxDist * maxDist;
        for (int i = 0; i < pts.Count; i++)
        {
            float dx = pts[i].x - p.x, dz = pts[i].z - p.z;
            float d = dx * dx + dz * dz;
            if (d < bestSq) { bestSq = d; best = i; }
        }
        return best;
    }

    public int NextNode(int current, int previous)
    {
        int[] list = links[current];
        if (list.Length == 0) return -1;
        if (list.Length == 1) return list[0];
        // Prefer not to walk straight back; pick among the other links.
        int start = Random.Range(0, list.Length);
        for (int k = 0; k < list.Length; k++)
        {
            int cand = list[(start + k) % list.Length];
            if (cand != previous) return cand;
        }
        return list[0];
    }

    public int NearestNode(Vector3 p, float maxDist)
    {
        int best = -1;
        float bestSq = maxDist * maxDist;
        for (int i = 0; i < count; i++)
        {
            float dx = nodes[i].x - p.x, dz = nodes[i].z - p.z;
            float d = dx * dx + dz * dz;
            if (d < bestSq) { bestSq = d; best = i; }
        }
        return best;
    }
}

/// <summary>
/// Pooled pedestrians near the player: builds the pool once, keeps about 26 active around the
/// player on the sidewalk graph, recycles them when far away or when they reach home, and lets
/// them talk to each other. No Instantiate at runtime after Start, no per-frame allocation.
/// </summary>
[DisallowMultipleComponent]
public class PedestrianSpawner : MonoBehaviour
{
    public static PedestrianSpawner Instance { get; private set; }

    public int poolSize = 28;
    public int targetActive = 26;
    public float minSpawnDistance = 22f;
    public float maxSpawnDistance = 56f;
    public float despawnDistance = 80f;
    public float spawnInterval = 0.2f;
    public int spawnsPerTick = 4;

    private Pedestrian[] peds;
    private SidewalkGraph graph;
    private PlayerController player;
    private Camera cam;
    private float spawnTimer;
    private int outfitCursor;

    public PlayerController Player => player;
    public SidewalkGraph Graph => graph;

    private Collider playerBodyCollider;
    private Collider playerCarCollider;
    private CarController playerCarColliderOwner;

    public Collider PlayerCollider
    {
        get
        {
            if (playerBodyCollider == null && player != null) playerBodyCollider = player.GetComponent<Collider>();
            return playerBodyCollider;
        }
    }

    public Collider PlayerCarCollider
    {
        get
        {
            CarController c = player != null && player.InCar ? player.car : null;
            if (c != playerCarColliderOwner)
            {
                playerCarColliderOwner = c;
                playerCarCollider = c != null ? c.GetComponent<Collider>() : null;
            }
            return playerCarCollider;
        }
    }
    public int ActiveCount { get; private set; }
    public int TotalSpawned { get; private set; }
    public int TotalRecycled { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        if (player == null) { enabled = false; return; }
        cam = Camera.main;
        graph = SidewalkGraph.Build();
        peds = new Pedestrian[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject("Pedestrian " + (i + 1));
            go.transform.SetParent(transform, false);
            var ped = go.AddComponent<Pedestrian>();
            peds[i] = ped;
            ped.Init(this, i, graph);
        }
    }

    private void Update()
    {
        if (peds == null || player == null) return;
        spawnTimer -= Time.deltaTime;
        if (spawnTimer > 0f) return;
        spawnTimer = spawnInterval;

        Vector3 playerPos = player.transform.position;
        float despawnSq = despawnDistance * despawnDistance;
        int active = 0;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian p = peds[i];
            if (p == null || !p.gameObject.activeSelf) continue;
            if (GameUtil.FlatDistSq(p.transform.position, playerPos) > despawnSq)
            {
                Recycle(p);
                continue;
            }
            active++;
        }
        ActiveCount = active;

        int guard = 0;
        while (active < targetActive && guard < spawnsPerTick)
        {
            guard++;
            if (!SpawnOne(playerPos)) break;
            active++;
        }
        ActiveCount = active;
    }

    private bool SpawnOne(Vector3 playerPos)
    {
        Pedestrian ped = null;
        for (int i = 0; i < peds.Length; i++)
        {
            if (peds[i] != null && !peds[i].gameObject.activeSelf) { ped = peds[i]; break; }
        }
        if (ped == null) return false;

        float minSq = minSpawnDistance * minSpawnDistance;
        float maxSq = maxSpawnDistance * maxSpawnDistance;
        for (int attempt = 0; attempt < 260; attempt++)
        {
            int node = Random.Range(0, graph.count);
            Vector3 p = graph.nodes[node];
            float d2 = GameUtil.FlatDistSq(p, playerPos);
            if (d2 < minSq || d2 > maxSq) continue;
            if (IsVisible(p)) continue;
            if (IsCrowded(p, 2.6f)) continue;

            outfitCursor = (outfitCursor + 1 + Random.Range(0, 3)) % PedPalette.OutfitCount;
            ped.Activate(node, outfitCursor);
            TotalSpawned++;
            return true;
        }
        return false;
    }

    private bool IsCrowded(Vector3 p, float spacing)
    {
        float sq = spacing * spacing;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian o = peds[i];
            if (o == null || !o.gameObject.activeSelf) continue;
            if (GameUtil.FlatDistSq(o.transform.position, p) < sq) return true;
        }
        return false;
    }

    private bool IsVisible(Vector3 p)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;
        Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up * 1.0f);
        return vp.z > 0f && vp.x > -0.08f && vp.x < 1.08f && vp.y > -0.08f && vp.y < 1.08f;
    }

    /// <summary>Takes a pedestrian out of the world (reached home, too far, or a scripted clean-up).</summary>
    public void Recycle(Pedestrian ped)
    {
        if (ped == null) return;
        if (ped.gameObject.activeSelf)
        {
            ped.gameObject.SetActive(false);
            TotalRecycled++;
        }
    }

    public void NotifyDisabled(Pedestrian ped)
    {
        // Bookkeeping only; active counts are refreshed on the spawn tick.
    }

    public Pedestrian PedByIndex(int index)
    {
        if (peds == null || index < 0 || index >= peds.Length) return null;
        return peds[index];
    }

    // ---------------------------------------------------------------- helpers used by Pedestrian

    /// <summary>Cheap pedestrian-to-pedestrian push so walkers do not stand inside each other.</summary>
    public Vector3 Separation(Pedestrian self, Vector3 pos)
    {
        Vector3 push = Vector3.zero;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian o = peds[i];
            if (o == null || o == self || !o.gameObject.activeSelf) continue;
            Vector3 op = o.transform.position;
            float dx = pos.x - op.x, dz = pos.z - op.z;
            float d2 = dx * dx + dz * dz;
            if (d2 < 0.81f && d2 > 0.0001f)
            {
                float d = Mathf.Sqrt(d2);
                float f = (0.9f - d) / 0.9f;
                push.x += dx / d * f * 2.2f;
                push.z += dz / d * f * 2.2f;
            }
        }
        return push;
    }

    /// <summary>Two available pedestrians near each other start a conversation.</summary>
    public bool TryStartTalk(Pedestrian self)
    {
        Vector3 pos = self.transform.position;
        Pedestrian best = null;
        float bestD = 9f;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian o = peds[i];
            if (o == null || o == self || !o.gameObject.activeSelf || !o.IsAvailableForTalk) continue;
            float d = GameUtil.FlatDist(pos, o.transform.position);
            if (d < bestD) { bestD = d; best = o; }
        }
        if (best == null) return false;
        float duration = 3.5f + Random.value * 3f;
        self.SetTalkPartner(best.Index, duration);
        best.SetTalkPartner(self.Index, duration);
        return true;
    }

    /// <summary>Nearest pedestrian that is running away right now (for contagious fear).</summary>
    public Pedestrian FindFleeingNear(Vector3 pos, float range, Pedestrian self)
    {
        Pedestrian best = null;
        float bestSq = range * range;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian o = peds[i];
            if (o == null || o == self || !o.gameObject.activeSelf) continue;
            if (o.State != PedState.Flee && o.State != PedState.Cower) continue;
            float d = GameUtil.FlatDistSq(o.transform.position, pos);
            if (d < bestSq) { bestSq = d; best = o; }
        }
        return best;
    }

    // ---------------------------------------------------------------- stats for the HUD and tests

    public int CountInState(PedState state)
    {
        int n = 0;
        if (peds == null) return 0;
        for (int i = 0; i < peds.Length; i++)
            if (peds[i] != null && peds[i].gameObject.activeSelf && peds[i].State == state) n++;
        return n;
    }

    public int ThreatenedCount()
    {
        int n = 0;
        if (peds == null) return 0;
        float now = Time.time;
        for (int i = 0; i < peds.Length; i++)
        {
            Pedestrian p = peds[i];
            if (p != null && p.gameObject.activeSelf && now - p.LastThreatTime < 8f) n++;
        }
        return n;
    }

    public string StateSummary()
    {
        var sb = new System.Text.StringBuilder(160);
        sb.Append("active=").Append(ActiveCount);
        foreach (PedState st in System.Enum.GetValues(typeof(PedState)))
        {
            int c = CountInState(st);
            if (c > 0) sb.Append(' ').Append(st).Append('=').Append(c);
        }
        return sb.ToString();
    }
}
