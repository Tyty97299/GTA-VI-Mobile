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

    public static SidewalkGraph Build()
    {
        var g = new SidewalkGraph();
        g.pts = new List<Vector3>(200);
        g.adj = new List<List<int>>(200);

        // 1. Beach-side sidewalk (continuous): x = 13.5, z -200..240 step 8.
        int rightFirst = g.AddNode(13.5f, -200f, 0.18f);
        int rightLast = rightFirst;
        for (float z = -192f; z <= 240.5f; z += 8f) rightLast = g.AddEdge(rightLast, g.AddNode(13.5f, z, 0.18f));

        // 2. Hotel-side sidewalk: x = -13.3, z -200..24 (step 8), gap across the side street mouth,
        //    then z 40..240. The gap is bridged by a crossing node on the road at (-12.9, 32).
        int leftFirst = g.AddNode(-13.3f, -200f, 0.18f);
        int leftLast = leftFirst;
        for (float z = -192f; z <= 24.5f; z += 8f) leftLast = g.AddEdge(leftLast, g.AddNode(-13.3f, z, 0.18f));
        int leftNorthCorner = leftLast;                      // (-13.3, 24)
        int mouthCross = g.AddNode(-12.9f, 32f, 0.0f);
        int leftSouthCorner = g.AddNode(-13.3f, 40f, 0.18f);
        g.AddBidirectional(leftNorthCorner, mouthCross);
        g.AddBidirectional(mouthCross, leftSouthCorner);
        leftLast = leftSouthCorner;
        for (float z = 48f; z <= 240.5f; z += 8f) leftLast = g.AddEdge(leftLast, g.AddNode(-13.3f, z, 0.18f));

        // 3. Boulevard crossing at z = 32: from the right sidewalk node (13.5, 32) across the road to
        //    the hotel-side node (-13.3, 32-cross). The right node is found by scanning the right line.
        int rightCross = -1;
        for (int i = rightFirst; i <= rightLast; i++)
            if (Mathf.Abs(g.pts[i].z - 32f) < 0.6f && g.pts[i].x > 0f) { rightCross = i; break; }
        if (rightCross >= 0)
        {
            int c1 = g.AddNode(4.8f, 31.6f, 0.0f);
            int c2 = g.AddNode(-4.6f, 31.6f, 0.0f);
            g.AddBidirectional(rightCross, c1);
            g.AddBidirectional(c1, c2);
            g.AddBidirectional(c2, mouthCross);
        }

        // 4. Side street sidewalks: north z = 26.2, south z = 38.9, x -19.5..-99.5 step 6.
        int northFirst = g.AddNode(-19.5f, 26.2f, 0.18f);
        int northLast = northFirst;
        for (float x = -25.5f; x >= -100f; x -= 6f) northLast = g.AddEdge(northLast, g.AddNode(x, 26.2f, 0.18f));
        int southFirst = g.AddNode(-19.5f, 38.9f, 0.18f);
        int southLast = southFirst;
        for (float x = -25.5f; x >= -100f; x -= 6f) southLast = g.AddEdge(southLast, g.AddNode(x, 38.9f, 0.18f));
        g.AddBidirectional(leftNorthCorner, northFirst);
        g.AddBidirectional(leftSouthCorner, southFirst);

        g.count = g.pts.Count;
        g.nodes = g.pts.ToArray();
        g.links = new int[g.count][];
        for (int i = 0; i < g.count; i++) g.links[i] = g.adj[i].ToArray();
        g.pts = null;
        g.adj = null;
        return g;
    }

    private int AddNode(float x, float z, float fallbackY)
    {
        float y = GameUtil.GroundY(x, z, fallbackY, 2.5f, 7f);
        pts.Add(new Vector3(x, y, z));
        adj.Add(new List<int>(4));
        return pts.Count - 1;
    }

    private int AddEdge(int from, int to)
    {
        AddBidirectional(from, to);
        return to;
    }

    private void AddBidirectional(int a, int b)
    {
        if (a < 0 || b < 0 || a == b) return;
        if (!adj[a].Contains(b)) adj[a].Add(b);
        if (!adj[b].Contains(a)) adj[b].Add(a);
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
        for (int attempt = 0; attempt < 30; attempt++)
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
