using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns the police response: a pool of police cars (cloned from the traffic car prefab with a
/// flashing light bar), roadblocks at 4 and 5 stars, foot officers, sight tracking for the wanted
/// system, and the bust checks (stopped on foot next to police, or wrecked car with police near).
/// </summary>
[DisallowMultipleComponent]
public class PoliceSpawner : MonoBehaviour
{
    public static PoliceSpawner Instance { get; private set; }

    public int poolSize = 10;
    public int officerPoolSize = 6;
    public float sightRange = 42f;
    public float spawnMinDistance = 48f;
    public float spawnMaxDistance = 120f;
    public float despawnDistance = 155f;

    private class UnitSlot
    {
        public GameObject go;
        public CarController car;
        public PoliceAI ai;
        public bool active;
        public bool roadblock;
        public Renderer lightRed;
        public Renderer lightBlue;
        public Light lightRedSrc;
        public Light lightBlueSrc;
        public MaterialPropertyBlock block;
        public float officerCooldown;
        public float roadblockSide;
    }

    private UnitSlot[] slots;
    private PoliceOfficer[] officers;
    private TrafficRoute route;
    private PlayerController player;
    private Camera cam;
    private float tickTimer;
    private float arrestTimer;
    private float wreckTimer;
    private Material redLightMat;
    private Material blueLightMat;

    // ---- read-only values for the HUD and tests
    public int ActiveChaserCount { get; private set; }
    public int ActiveRoadblockCount { get; private set; }
    public int ActiveOfficerCount { get; private set; }
    public float NearestChaserDistance { get; private set; } = 999f;
    public float MaxChaserDistanceTravelled { get; private set; }
    public int TotalSpawned { get; private set; }
    public int TimesBustedByArrest { get; private set; }
    public int TimesBustedByWreck { get; private set; }
    public int RammingContacts { get; private set; }

    private Collider playerBodyCollider;
    private Collider playerCarCollider;
    private CarController playerCarColliderOwner;

    /// <summary>Collider of the player body (for line-of-sight checks that must ignore the target itself).</summary>
    public Collider PlayerCollider
    {
        get
        {
            if (playerBodyCollider == null && player != null) playerBodyCollider = player.GetComponent<Collider>();
            return playerBodyCollider;
        }
    }

    /// <summary>Collider of the car the player is driving right now, or null on foot.</summary>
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
        route = TrafficRoads.BuildCityLoop();
        BuildPool();
        BuildOfficers();
    }

    private void BuildPool()
    {
        GameObject basePrefab = Resources.Load<GameObject>("Traffic/TrafficCar_White");
        if (basePrefab == null) basePrefab = Resources.Load<GameObject>("Traffic/TrafficCar_Teal");
        if (basePrefab == null && player.OwnedCar != null) basePrefab = player.OwnedCar.gameObject;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        redLightMat = MakeLightMaterial(shader, "PoliceLightRed", new Color(1f, 0.08f, 0.06f));
        blueLightMat = MakeLightMaterial(shader, "PoliceLightBlue", new Color(0.10f, 0.25f, 1f));

        slots = new UnitSlot[poolSize];
        if (basePrefab == null) return;

        for (int i = 0; i < poolSize; i++)
        {
            GameObject go = Instantiate(basePrefab, transform);
            go.name = "Police Car " + (i + 1);
            go.SetActive(false);

            var car = go.GetComponent<CarController>();
            if (car == null) continue;
            car.player = null;

            var tai = go.GetComponent<TrafficAI>();
            if (tai != null) { tai.enabled = false; tai.car = car; }

            var ec = go.GetComponent<EnterableCar>();
            if (ec != null) { ec.car = car; ec.ai = null; ec.hasDriver = false; }

            var ai = go.GetComponent<PoliceAI>();
            if (ai == null) ai = go.AddComponent<PoliceAI>();
            ai.car = car;
            ai.laneBias = (i & 1) == 0 ? -1 : 1;
            ai.Setup(this, player);
            ai.enabled = false;

            var slot = new UnitSlot { go = go, car = car, ai = ai };
            AddLightBar(go.transform, slot);
            slot.block = new MaterialPropertyBlock();
            slots[i] = slot;
        }
    }

    private static Material MakeLightMaterial(Shader shader, string name, Color emission)
    {
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var m = new Material(shader);
        m.name = name;
        Color dark = emission * 0.25f;
        dark.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", dark);
        if (m.HasProperty("_Color")) m.SetColor("_Color", dark);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
        m.EnableKeyword("_EMISSION");
        return m;
    }

    private void AddLightBar(Transform carRoot, UnitSlot slot)
    {
        slot.lightRed = AddLight(carRoot, "LightRed", new Vector3(-0.34f, 1.38f, -0.1f), redLightMat);
        slot.lightBlue = AddLight(carRoot, "LightBlue", new Vector3(0.34f, 1.38f, -0.1f), blueLightMat);
        // v0.4.1: flashing beacon point lights so the cruiser is easy to spot in the distance and at dusk.
        slot.lightRedSrc = AddBeaconLight(carRoot, "BeaconRed", new Vector3(-0.34f, 1.8f, -0.1f), new Color(1f, 0.10f, 0.08f));
        slot.lightBlueSrc = AddBeaconLight(carRoot, "BeaconBlue", new Vector3(0.34f, 1.8f, -0.1f), new Color(0.14f, 0.30f, 1f));
    }

    private static Light AddBeaconLight(Transform parent, string name, Vector3 localPos, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = 15f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        l.renderMode = LightRenderMode.Auto;
        l.enabled = false;
        return l;
    }

    private static Renderer AddLight(Transform parent, string name, Vector3 localPos, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.layer = 2;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(0.42f, 0.13f, 0.24f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return mr;
    }

    private void BuildOfficers()
    {
        officers = new PoliceOfficer[officerPoolSize];
        for (int i = 0; i < officerPoolSize; i++)
        {
            var go = new GameObject("Police Officer " + (i + 1));
            go.transform.SetParent(transform, false);
            var officer = go.AddComponent<PoliceOfficer>();
            officer.Init(this, player);
            officers[i] = officer;
        }
    }

    // ---------------------------------------------------------------- main loop

    private void Update()
    {
        if (player == null || slots == null || route == null) return;
        WantedSystem wanted = WantedSystem.Instance;
        if (wanted == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 playerPos = player.transform.position;
        Vector3 sightTarget = player.InCar && player.car != null
            ? player.car.transform.position + Vector3.up * 1.0f
            : playerPos + Vector3.up * 1.2f;
        Collider bodyCol = PlayerCollider;
        Collider carCol = PlayerCarCollider;

        // ---- what the police can see right now (the player body and the player's car do not block the view)
        float nearest = 999f;
        bool sight = false;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active) continue;
            Vector3 sp = s.go.transform.position;
            float d = GameUtil.FlatDist(sp, playerPos);
            if (d < nearest) nearest = d;
            if (!sight && d < sightRange)
            {
                Vector3 eye = sp + Vector3.up * 1.45f;
                if (GameUtil.HasClearLine(eye, sightTarget, bodyCol, carCol, transform)) sight = true;
            }
        }
        if (!sight)
        {
            // Foot officers can also see the player.
            for (int i = 0; i < officers.Length; i++)
            {
                PoliceOfficer o = officers[i];
                if (o == null || !o.Active) continue;
                float d = GameUtil.FlatDist(o.transform.position, playerPos);
                if (d < 30f && GameUtil.HasClearLine(o.transform.position + Vector3.up * 1.45f, sightTarget, bodyCol, carCol, transform)) { sight = true; break; }
            }
        }
        NearestChaserDistance = nearest;
        wanted.SetPoliceSight(sight, nearest);

        UpdateLights();
        UpdateOfficers(dt, wanted, playerPos);

        // ---- spawn / despawn logic on a short tick
        tickTimer -= dt;
        if (tickTimer <= 0f)
        {
            tickTimer = 0.35f;
            TickResponse(wanted, playerPos);
        }

        // ---- bust checks
        if (player.InCar)
        {
            arrestTimer = 0f;
            CarController pc = player.car;
            bool wrecked = pc != null && pc.Wrecked;
            float officerDist = NearestOfficerDistance(playerPos);
            bool policeClose = nearest < 30f || officerDist < 24f;
            if (wrecked && policeClose && wanted.Stars > 0 && !wanted.ResprayCooldown)
            {
                wreckTimer += dt;
                if (wreckTimer >= 1.2f)
                {
                    wreckTimer = 0f;
                    TimesBustedByWreck++;
                    wanted.Busted();
                    return;
                }
            }
            else wreckTimer = 0f;
        }
        else
        {
            wreckTimer = 0f;
            float officerDist = NearestOfficerDistance(playerPos);
            bool close = nearest < 5.2f || officerDist < 3.0f;
            if (close && player.IsOnFootStill && wanted.Stars > 0 && !wanted.ResprayCooldown)
            {
                arrestTimer += dt;
                if (arrestTimer >= 1.1f)
                {
                    arrestTimer = 0f;
                    TimesBustedByArrest++;
                    wanted.Busted();
                    return;
                }
            }
            else arrestTimer = Mathf.Max(0f, arrestTimer - dt * 2f);
        }
    }

    private void TickResponse(WantedSystem wanted, Vector3 playerPos)
    {
        int chasers = 0, roadblocks = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active) continue;
            if (s.roadblock) roadblocks++; else chasers++;
        }

        // Remove units that got too far away and are out of view.
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active || s.roadblock) continue;
            float d2 = GameUtil.FlatDistSq(s.go.transform.position, playerPos);
            bool tooFar = d2 > despawnDistance * despawnDistance;
            if (tooFar && !IsVisible(s.go.transform.position))
            {
                RecycleSlot(s);
                chasers--;
            }
            float travelled = s.ai != null ? s.ai.DistanceTravelled : 0f;
            if (travelled > MaxChaserDistanceTravelled) MaxChaserDistanceTravelled = travelled;
        }
        RammingContacts = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s != null && s.active && !s.roadblock && s.ai != null) RammingContacts += s.ai.RamContacts;
        }

        int targetChasers = wanted.ActiveUnitTarget;
        int guard = 0;
        while (chasers < targetChasers && guard++ < 3)
        {
            if (!TrySpawnChaser(playerPos, chasers == 0)) break;
            chasers++;
        }
        while (chasers > targetChasers)
        {
            UnitSlot far = null;
            float farSq = -1f;
            for (int i = 0; i < slots.Length; i++)
            {
                UnitSlot s = slots[i];
                if (s == null || !s.active || s.roadblock) continue;
                float d2 = GameUtil.FlatDistSq(s.go.transform.position, playerPos);
                if (d2 > farSq) { farSq = d2; far = s; }
            }
            if (far == null) break;
            RecycleSlot(far);
            chasers--;
        }

        int targetRoadblockCars = wanted.RoadblockTarget * 2;
        while (roadblocks < targetRoadblockCars)
        {
            if (!TrySpawnRoadblock(playerPos, roadblocks * 0.5f)) break;
            roadblocks++;
        }
        while (roadblocks > targetRoadblockCars)
        {
            for (int i = slots.Length - 1; i >= 0 && roadblocks > targetRoadblockCars; i--)
            {
                UnitSlot s = slots[i];
                if (s == null || !s.active || !s.roadblock) continue;
                RecycleSlot(s);
                roadblocks--;
            }
        }

        ActiveChaserCount = chasers;
        ActiveRoadblockCount = roadblocks;
    }

    private bool TrySpawnChaser(Vector3 playerPos, bool leadUnit)
    {
        UnitSlot free = null;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && !slots[i].active) { free = slots[i]; break; }
        }
        if (free == null) return false;

        int idx;
        Vector3 pos, dir;
        // v0.4.1: the first unit of a wanted episode appears ahead of a driving player, in the camera view,
        // and closes in within about 3 s. Later units spawn behind and come up the road as before.
        bool lead = leadUnit && player != null && player.InCar;
        if (!(lead && TryPickLeadRoadPoint(playerPos, out idx, out pos, out dir)))
        {
            if (!TryPickRoadPoint(playerPos, out idx, out pos, out dir)) return false;
        }

        free.roadblock = false;
        free.officerCooldown = 0f;
        free.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        free.go.SetActive(true);
        free.car.stolen = false;
        free.ai.Setup(this, player);
        free.ai.Begin(route, idx);
        free.active = true;
        TotalSpawned++;
        return true;
    }

    private bool TrySpawnRoadblock(Vector3 playerPos, float roadblockIndex)
    {
        UnitSlot free = null;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && !slots[i].active) { free = slots[i]; break; }
        }
        if (free == null) return false;

        // Place it across the road ahead of the player on the loop, 60 to 115 m in front.
        int playerIdx = NearestRouteIndex(playerPos);
        int n = route.count;
        int chosen = -1;
        Vector3 p = Vector3.zero, dir = Vector3.forward;
        for (int step = 10; step < 220; step++)
        {
            int idx = (playerIdx + step) % n;
            Vector3 q = route.points[idx];
            float d = GameUtil.FlatDist(q, playerPos);
            if (d < 60f) continue;
            if (d > 120f) break;
            if (TrafficRoads.IsInJunction(q)) continue;
            int next = (idx + 1) % n;
            Vector3 dd = route.points[next] - q;
            dd.y = 0f;
            if (dd.sqrMagnitude < 0.01f) continue;
            chosen = idx;
            p = q;
            dir = dd.normalized;
            break;
        }
        if (chosen < 0) return false;

        // Make sure the two roadblock cars land on opposite sides of the lane.
        float side = roadblockIndex > 0.25f ? 2.6f : -2.6f;
        Vector3 rightV = new Vector3(dir.z, 0f, -dir.x);
        Vector3 pos = p + rightV * side;

        free.roadblock = true;
        free.ai.enabled = false;
        free.ai.active = false;
        free.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(rightV, Vector3.up));
        free.go.SetActive(true);
        free.car.stolen = false;
        free.car.Repair();
        free.active = true;
        TotalSpawned++;
        return true;
    }

    private int NearestRouteIndex(Vector3 p)
    {
        int best = 0;
        float bestSq = float.MaxValue;
        for (int i = 0; i < route.count; i++)
        {
            Vector2 q = route.flat[i];
            float dx = q.x - p.x, dz = q.y - p.z;
            float d = dx * dx + dz * dz;
            if (d < bestSq) { bestSq = d; best = i; }
        }
        return best;
    }

    /// <summary>v0.4.1 lead intercept: a road point 40 to 64 m AHEAD of the player along the loop, inside the view.</summary>
    private bool TryPickLeadRoadPoint(Vector3 playerPos, out int idx, out Vector3 pos, out Vector3 dir)
    {
        int playerIdx = NearestRouteIndex(playerPos);
        int n = route.count;
        float playerCum = route.cum[playerIdx];
        for (int step = 4; step < 70; step++)
        {
            int cand = (playerIdx + step) % n;
            Vector3 p = route.points[cand];
            float along = route.cum[cand] - playerCum;
            if (along < 0f) along += route.total;
            if (along < 38f) continue;
            if (along > 68f) break;
            if (TrafficRoads.IsInJunction(p)) continue;
            if (IsBlocked(p, 9f)) continue;
            float d = GameUtil.FlatDist(p, playerPos);
            if (d < 30f || d > 85f) continue;
            int next = (cand + 1) % n;
            Vector3 dd = route.points[next] - p;
            dd.y = 0f;
            if (dd.sqrMagnitude < 0.01f) continue;
            idx = cand;
            pos = p;
            dir = dd.normalized;
            return true;
        }
        idx = -1;
        pos = Vector3.zero;
        dir = Vector3.forward;
        return false;
    }

    private bool TryPickRoadPoint(Vector3 playerPos, out int idx, out Vector3 pos, out Vector3 dir)
    {
        int playerIdx = NearestRouteIndex(playerPos);
        float playerCum = route.cum[playerIdx];
        // First choice: a lane point 48 to 150 m BEHIND the player along the loop, out of sight.
        // The unit then drives forward along the road and comes up behind the player.
        int n = route.count;
        float minSq = spawnMinDistance * spawnMinDistance;
        float maxSq = spawnMaxDistance * spawnMaxDistance;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            int cand = ((playerIdx - Random.Range(24, 61)) % n + n) % n;
            Vector3 p = route.points[cand];
            if (TrafficRoads.IsInJunction(p)) continue;
            float d2 = GameUtil.FlatDistSq(p, playerPos);
            if (d2 < minSq || d2 > maxSq) continue;
            float along = playerCum - route.cum[cand];
            if (along < 0f) along += route.total;
            if (along < spawnMinDistance || along > 150f) continue;
            if (IsVisible(p)) continue;
            if (IsBlocked(p, 10f)) continue;
            int next = (cand + 1) % n;
            Vector3 dd = route.points[next] - p;
            dd.y = 0f;
            if (dd.sqrMagnitude < 0.01f) continue;
            idx = cand;
            pos = p;
            dir = dd.normalized;
            return true;
        }
        // Fallback (for example when the player is far from the road): any road point in range.
        idx = -1;
        pos = Vector3.zero;
        dir = Vector3.forward;
        int start = Random.Range(0, n);
        for (int k = 0; k < 160; k++)
        {
            int cand = (start + k * 5) % n;
            Vector3 p = route.points[cand];
            if (TrafficRoads.IsInJunction(p)) continue;
            float d2 = GameUtil.FlatDistSq(p, playerPos);
            if (d2 < minSq || d2 > maxSq) continue;
            if (IsVisible(p)) continue;
            if (IsBlocked(p, 10f)) continue;
            int next = (cand + 1) % n;
            Vector3 dd = route.points[next] - p;
            dd.y = 0f;
            if (dd.sqrMagnitude < 0.01f) continue;
            idx = cand;
            pos = p;
            dir = dd.normalized;
            return true;
        }
        return false;
    }

    private bool IsBlocked(Vector3 p, float spacing)
    {
        float sq = spacing * spacing;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active) continue;
            if (GameUtil.FlatDistSq(s.go.transform.position, p) < sq) return true;
        }
        return false;
    }

    private bool IsVisible(Vector3 p)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;
        Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up * 0.8f);
        return vp.z > 0f && vp.x > -0.08f && vp.x < 1.08f && vp.y > -0.08f && vp.y < 1.08f;
    }

    /// <summary>Called by a unit that got stuck: moves it to a road point out of sight near the player.</summary>
    public void RelocateUnit(PoliceAI ai)
    {
        if (ai == null || player == null || route == null) return;
        Vector3 playerPos = player.transform.position;
        int playerIdx = NearestRouteIndex(playerPos);
        float playerCum = route.cum[playerIdx];
        for (int attempt = 0; attempt < 60; attempt++)
        {
            // 20 to 56 points behind the player on the loop: 40 to 110 m, out of sight. The unit then
            // drives forward along the road toward the player.
            int n = route.count;
            int cand = ((playerIdx - Random.Range(20, 57)) % n + n) % n;
            float along = playerCum - route.cum[cand];
            if (along < 0f) along += route.total;
            if (along < 42f || along > 95f) continue;
            Vector3 p = route.points[cand];
            if (TrafficRoads.IsInJunction(p)) continue;
            if (IsVisible(p)) continue;
            if (IsBlocked(p, 12f)) continue;
            int next = (cand + 1) % route.count;
            Vector3 dd = route.points[next] - p;
            dd.y = 0f;
            if (dd.sqrMagnitude < 0.01f) continue;
            ai.Relocate(cand, p, dd.normalized);
            return;
        }
    }

    /// <summary>The player took a police car: stop tracking it, leave the car to the player.</summary>
    public void OnUnitStolen(PoliceAI ai)
    {
        if (slots == null) return;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || s.ai != ai) continue;
            if (!s.active) return;
            s.active = false;
            s.roadblock = false;
            s.ai.active = false;
            s.ai.enabled = false;
            for (int k = 0; k < officers.Length; k++)
                if (officers[k] != null && officers[k].Active && officers[k].OwnerSlot == i) officers[k].Deactivate();
            return;
        }
    }

    private void RecycleSlot(UnitSlot s)
    {
        if (s == null) return;
        s.active = false;
        bool wasRoadblock = s.roadblock;
        s.roadblock = false;
        int index = System.Array.IndexOf(slots, s);
        if (!wasRoadblock && s.ai != null)
        {
            s.ai.active = false;
            s.ai.enabled = false;
            if (s.car != null && s.car.DrivenByAI) s.car.StopAI();
        }
        if (s.car != null) s.car.ForceStop();
        if (officers != null)
        {
            for (int k = 0; k < officers.Length; k++)
                if (officers[k] != null && officers[k].Active && officers[k].OwnerSlot == index) officers[k].Deactivate();
        }
        if (s.go != null && s.go.activeSelf) s.go.SetActive(false);
    }

    /// <summary>Removes every police car, roadblock and officer at once (busted, wasted, respray, escaped).</summary>
    public void ResetAll()
    {
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].active) RecycleSlot(slots[i]);
        }
        if (officers != null)
        {
            for (int i = 0; i < officers.Length; i++)
                if (officers[i] != null && officers[i].Active) officers[i].Deactivate();
        }
        arrestTimer = 0f;
        wreckTimer = 0f;
        NearestChaserDistance = 999f;
        ActiveChaserCount = 0;
        ActiveRoadblockCount = 0;
        ActiveOfficerCount = 0;
        RammingContacts = 0;
        MaxChaserDistanceTravelled = 0f;
    }

    // ---------------------------------------------------------------- officers

    private void UpdateOfficers(float dt, WantedSystem wanted, Vector3 playerPos)
    {
        int active = 0;
        for (int i = 0; i < officers.Length; i++)
        {
            PoliceOfficer o = officers[i];
            if (o == null || !o.Active) continue;
            o.Tick(dt);
            if (o.Active) active++;
        }
        ActiveOfficerCount = active;

        if (wanted.FootOfficerTarget <= 0) return;
        int maxOfficers = wanted.Stars >= 4 ? 4 : 2;
        if (active >= maxOfficers) return;

        // Deploy officers from a chase unit that has reached the player (or the wrecked player car).
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active || s.roadblock) continue;
            if (s.officerCooldown > 0f) { s.officerCooldown -= dt; continue; }
            Vector3 sp = s.go.transform.position;
            float d = GameUtil.FlatDist(sp, playerPos);
            bool playerOnFoot = !player.InCar;
            float stopDist = playerOnFoot ? 22f : (player.car != null && player.car.Wrecked ? 30f : 0f);
            if (stopDist <= 0f || d > stopDist) continue;
            if (playerOnFoot && s.car.SpeedKmh > 6f && d > 6f) continue;
            int deployed = DeployOfficers(s, i);
            if (deployed > 0) { s.officerCooldown = 7f; break; }
        }
    }

    private int DeployOfficers(UnitSlot s, int slotIndex)
    {
        int deployed = 0;
        Vector3 side = s.go.transform.right;
        side.y = 0f;
        if (side.sqrMagnitude < 0.01f) side = Vector3.right;
        side.Normalize();
        for (int k = 0; k < officers.Length && deployed < 2; k++)
        {
            PoliceOfficer o = officers[k];
            if (o == null || o.Active) continue;
            float dirSign = deployed == 0 ? 1f : -1f;
            Vector3 p = s.go.transform.position + side * (dirSign * 1.7f) - s.go.transform.forward * 0.6f;
            o.Activate(p, slotIndex);
            deployed++;
        }
        return deployed;
    }

    private float NearestOfficerDistance(Vector3 pos)
    {
        float best = 999f;
        if (officers == null) return best;
        for (int i = 0; i < officers.Length; i++)
        {
            PoliceOfficer o = officers[i];
            if (o == null || !o.Active) continue;
            float d = GameUtil.FlatDist(o.transform.position, pos);
            if (d < best) best = d;
        }
        return best;
    }

    /// <summary>True when any police car or officer is within range of a point (used for gunfire near police).</summary>
    public bool AnyUnitNear(Vector3 pos, float range)
    {
        float sq = range * range;
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                UnitSlot s = slots[i];
                if (s != null && s.active && GameUtil.FlatDistSq(s.go.transform.position, pos) < sq) return true;
            }
        }
        if (officers != null)
        {
            for (int i = 0; i < officers.Length; i++)
            {
                PoliceOfficer o = officers[i];
                if (o != null && o.Active && GameUtil.FlatDistSq(o.transform.position, pos) < sq) return true;
            }
        }
        return false;
    }

    /// <summary>Position of the active chase car nearest to a point (false when none is chasing).</summary>
    public bool NearestChaserPos(Vector3 pos, out Vector3 result)
    {
        result = Vector3.zero;
        float bestSq = float.MaxValue;
        bool found = false;
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                UnitSlot s = slots[i];
                if (s == null || !s.active || s.roadblock) continue;
                float d = GameUtil.FlatDistSq(s.go.transform.position, pos);
                if (d < bestSq) { bestSq = d; result = s.go.transform.position; found = true; }
            }
        }
        return found;
    }

    /// <summary>One active police car, for the HUD and tests.</summary>
    public struct UnitInfo
    {
        public Vector3 pos;
        public bool roadblock;
        public float stuck;
        public float travelled;
    }

    /// <summary>Copies every active police car into the buffer. Returns how many were written.</summary>
    public int GetActiveUnits(UnitInfo[] buffer)
    {
        int n = 0;
        if (slots == null || buffer == null) return 0;
        for (int i = 0; i < slots.Length && n < buffer.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active) continue;
            buffer[n].pos = s.go.transform.position;
            buffer[n].roadblock = s.roadblock;
            buffer[n].stuck = s.ai != null ? s.ai.StuckTime : 0f;
            buffer[n].travelled = s.ai != null ? s.ai.DistanceTravelled : 0f;
            n++;
        }
        return n;
    }

    /// <summary>Nearest active police car (chase or roadblock). False when no unit is on the map.</summary>
    public bool NearestUnitPos(Vector3 pos, out Vector3 result)
    {
        result = Vector3.zero;
        float bestSq = float.MaxValue;
        bool found = false;
        if (slots != null)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                UnitSlot s = slots[i];
                if (s == null || !s.active) continue;
                float d = GameUtil.FlatDistSq(s.go.transform.position, pos);
                if (d < bestSq) { bestSq = d; result = s.go.transform.position; found = true; }
            }
        }
        return found;
    }

    // ---------------------------------------------------------------- lights

    private void UpdateLights()
    {
        float t = Time.time * 7f;
        float redOn = Mathf.PingPong(t, 1f) > 0.5f ? 1f : 0.05f;
        float blueOn = 1.5f - redOn;
        Color r = new Color(1f, 0.12f, 0.08f) * (redOn * 5.6f);
        Color b = new Color(0.16f, 0.32f, 1f) * (blueOn * 5.6f);
        r.a = 1f;
        b.a = 1f;
        for (int i = 0; i < slots.Length; i++)
        {
            UnitSlot s = slots[i];
            if (s == null || !s.active || s.block == null) continue;
            if (s.lightRed != null)
            {
                s.block.SetColor("_EmissionColor", r);
                s.lightRed.SetPropertyBlock(s.block);
            }
            if (s.lightBlue != null)
            {
                s.block.SetColor("_EmissionColor", b);
                s.lightBlue.SetPropertyBlock(s.block);
            }
            // v0.4.1: one beacon light on at a time (red / blue alternate).
            bool redLit = redOn > 0.6f;
            if (s.lightRedSrc != null)
            {
                float li = redLit ? 3.4f : 0f;
                s.lightRedSrc.intensity = li;
                bool on = li > 0.01f;
                if (s.lightRedSrc.enabled != on) s.lightRedSrc.enabled = on;
            }
            if (s.lightBlueSrc != null)
            {
                float li = redLit ? 0f : 3.4f;
                s.lightBlueSrc.intensity = li;
                bool on = li > 0.01f;
                if (s.lightBlueSrc.enabled != on) s.lightBlueSrc.enabled = on;
            }
        }
    }
}

/// <summary>One foot police officer: runs at the player, shoots when the player is on foot with a clear
/// line, and holds position when close. The spawner handles the arrest.</summary>
[DisallowMultipleComponent]
public class PoliceOfficer : MonoBehaviour
{
    public bool Active { get; private set; }
    public int OwnerSlot { get; private set; } = -1;

    private PoliceSpawner spawner;
    private PlayerController player;
    private PedVisual visual;
    private Transform tr;
    private float groundY;
    private float groundTimer;
    private float animPhase;
    private float speed;
    private float shootTimer;
    private float lifeTimer;

    public void Init(PoliceSpawner owner, PlayerController p)
    {
        spawner = owner;
        player = p;
        tr = transform;
        visual = PedVisual.Build(tr, PedPalette.Police());
        gameObject.SetActive(false);
    }

    public void Activate(Vector3 pos, int ownerSlot)
    {
        OwnerSlot = ownerSlot;
        groundY = GameUtil.GroundY(pos.x, pos.z, 0.2f, 2.5f, 8f);
        tr.position = new Vector3(pos.x, groundY + 0.02f, pos.z);
        speed = 0f;
        shootTimer = 0.9f;
        lifeTimer = 0f;
        animPhase = 0f;
        Active = true;
        gameObject.SetActive(true);
    }

    public void Deactivate()
    {
        Active = false;
        OwnerSlot = -1;
        if (gameObject != null && gameObject.activeSelf) gameObject.SetActive(false);
    }

    public void Tick(float dt)
    {
        if (!Active || player == null) return;
        lifeTimer += dt;

        Vector3 pos = tr.position;
        Vector3 target = player.InCar && player.car != null ? player.car.transform.position : player.transform.position;
        float dist = GameUtil.FlatDist(pos, target);
        bool onFoot = !player.InCar;

        Vector3 to = target - pos;
        to.y = 0f;
        Vector3 dir = dist > 0.01f ? to / dist : tr.forward;

        float stopAt = onFoot ? 2.2f : 3.2f;
        if (dist > stopAt)
        {
            speed = Mathf.MoveTowards(speed, 4.5f, 18f * dt);
            pos += dir * (speed * dt);
            tr.rotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
        }
        else
        {
            speed = Mathf.MoveTowards(speed, 0f, 24f * dt);
            if (dist > 0.01f) tr.rotation = Quaternion.Euler(0f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 0f);
        }

        groundTimer -= dt;
        if (groundTimer <= 0f)
        {
            groundTimer = 0.3f;
            groundY = GameUtil.GroundY(pos.x, pos.z, groundY, 2.5f, 8f);
        }
        pos.y = Mathf.Lerp(pos.y, groundY + 0.02f, 1f - Mathf.Exp(-12f * dt));
        tr.position = pos;

        // Shoot only at the player on foot with a clear line.
        if (shootTimer > 0f) shootTimer -= dt;
        if (onFoot && dist < 18f && dist > 1.5f && shootTimer <= 0f)
        {
            if (spawner != null && GameUtil.HasClearLine(pos + Vector3.up * 1.5f, target + Vector3.up * 1.3f, spawner.PlayerCollider, spawner.PlayerCarCollider))
            {
                shootTimer = 0.85f;
                player.TakeDamage(6f);
                WorldEvents.RaiseGunshot(pos + Vector3.up * 1.4f, false);
            }
        }

        // Simple run cycle. v0.3.6: the cadence follows the real speed and the 0.84 m leg stride so
        // the feet do not slide.
        float moveBlend = Mathf.Clamp01(speed / 1.2f);
        float swingAngle = 38f * moveBlend;
        float stride = 4f * 0.84f * Mathf.Sin(swingAngle * Mathf.Deg2Rad);
        animPhase += dt * (stride > 0.05f ? (Mathf.PI * 2f * speed) / stride : 0f);
        float swing = Mathf.Sin(animPhase) * swingAngle;
        if (visual.legL != null) visual.legL.localRotation = Quaternion.Euler(swing, 0f, 0f) * visual.legLRot;
        if (visual.legR != null) visual.legR.localRotation = Quaternion.Euler(-swing, 0f, 0f) * visual.legRRot;
        if (visual.armL != null) visual.armL.localRotation = Quaternion.Euler(-swing * 0.6f, 0f, 0f) * visual.armLRot;
        if (visual.armR != null) visual.armR.localRotation = Quaternion.Euler(onFoot && dist < 20f ? -78f : swing * 0.6f, 0f, 0f) * visual.armRRot;
        if (visual.torso != null) visual.torso.localRotation = visual.torsoRot;

        // Officers give up after a long time without a unit nearby.
        if (lifeTimer > 35f) Deactivate();
    }
}
