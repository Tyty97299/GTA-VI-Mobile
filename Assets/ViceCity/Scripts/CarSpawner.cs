using UnityEngine;

/// <summary>
/// Pooled ambient traffic. Starts a few traffic cars near the player (out of view, never on top of
/// the player), keeps them driving on the right along the road loop with TrafficAI, and returns
/// them to the pool when they get far away. Cars the player carjacks leave the traffic pool and
/// stay where the player leaves them; they can be entered again. No per-frame allocation:
/// the pool, the route and the driver figures are all made once in Start.
/// </summary>
[DisallowMultipleComponent]
public class CarSpawner : MonoBehaviour
{
    public static CarSpawner Instance { get; private set; }

    public int targetTraffic = 10;
    public int poolSize = 12;
    /// <summary>Optional separate prefab for the sedan traffic cars (imported yellow sedan). Loaded from Resources/Traffic/TrafficCar_Sedan when left empty.</summary>
    public GameObject sedanPrefab;
    public int sedanSlotEvery = 3;          // every Nth pool slot is the sedan
    public float minSpawnDistance = 58f;
    public float maxSpawnDistance = 115f;
    public float despawnDistance = 150f;     // traffic cars farther than this go back to the pool
    public float recycleDistance = 160f;     // cars the player left go back to the pool beyond this
    public float spawnInterval = 0.25f;
    public float minCarSpacing = 9f;
    public float stuckRecycleTime = 14f;

    private const int DriverPoolSize = 3;

    private static readonly string[] VariantNames =
    {
        "Teal", "Cream", "Pink", "Yellow", "Navy", "White", "Mint", "Coral"
    };

    private class PoolSlot
    {
        public GameObject go;
        public CarController car;
        public TrafficAI ai;
        public EnterableCar enterable;
        public bool active;
        public bool isTraffic;
    }

    private PoolSlot[] slots;
    private TrafficRoute route;
    private PlayerController player;
    private Camera cam;
    private CarController playerOwnedCar;
    private FleeingDriver[] drivers;
    private float spawnTimer;

    private void Start()
    {
        Instance = this;
        TrafficAI.ResetJunction();
        CleanEnterableList();

        player = FindAnyObjectByType<PlayerController>();
        if (player == null) { enabled = false; return; }
        cam = Camera.main;
        playerOwnedCar = player.car;
        route = TrafficRoads.BuildCityLoop();
        BuildDrivers();
        BuildPool();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private static void CleanEnterableList()
    {
        var all = EnterableCar.All;
        for (int i = all.Count - 1; i >= 0; i--)
            if (all[i] == null) all.RemoveAt(i);
    }

    private void BuildDrivers()
    {
        drivers = new FleeingDriver[DriverPoolSize];
        // v0.3.4: the fleeing driver uses its own light prefab (old limb model). The player model is now a
        // 47k-triangle rigged character with an Animator, too heavy to clone for a short flee.
        GameObject driverPrefab = Resources.Load<GameObject>("FleeingDriver");
        if (driverPrefab == null)
        {
            if (player == null || player.model == null) return;
        }
        for (int i = 0; i < DriverPoolSize; i++)
        {
            GameObject go = driverPrefab != null ? Instantiate(driverPrefab, transform, false) : Instantiate(player.model.gameObject, transform, false);
            go.name = "Fleeing Driver " + (i + 1);
            var fd = go.AddComponent<FleeingDriver>();
            fd.Init(go.transform);
            go.SetActive(false);
            drivers[i] = fd;
        }
    }

    private void BuildPool()
    {
        slots = new PoolSlot[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            string variant = VariantNames[i % VariantNames.Length];
            bool useSedan = sedanSlotEvery > 0 && i % sedanSlotEvery == 0;
            GameObject prefab = null;
            if (useSedan)
            {
                prefab = sedanPrefab != null ? sedanPrefab : Resources.Load<GameObject>("Traffic/TrafficCar_Sedan");
            }
            if (prefab == null) prefab = Resources.Load<GameObject>("Traffic/TrafficCar_" + variant);
            GameObject go = null;
            if (prefab != null)
            {
                go = Instantiate(prefab, transform);
            }
            else if (playerOwnedCar != null)
            {
                // Fallback when the prefabs were not built: clone the scene sports car.
                go = Instantiate(playerOwnedCar.gameObject, transform);
                go.name = "Traffic Car " + variant;
            }
            if (go == null) continue;

            go.SetActive(false);
            var car = go.GetComponent<CarController>();
            if (car == null) continue;
            car.player = null;

            var ai = go.GetComponent<TrafficAI>();
            if (ai == null) ai = go.AddComponent<TrafficAI>();
            ai.car = car;
            ai.enabled = false;

            var ec = go.GetComponent<EnterableCar>();
            if (ec == null) ec = go.AddComponent<EnterableCar>();
            ec.car = car;
            ec.ai = ai;
            ec.hasDriver = true;
            ec.enabled = true;
            if (drivers != null && drivers.Length > 0) ec.SetDriver(drivers[i % drivers.Length]);

            slots[i] = new PoolSlot { go = go, car = car, ai = ai, enterable = ec };
        }
    }

    /// <summary>Takes a pooled car out of service for good (sold at the chop shop). No-op for the player's own car.</summary>
    public bool ConsumeCar(CarController car)
    {
        if (slots == null || car == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            PoolSlot s = slots[i];
            if (s == null || s.car != car) continue;
            if (s.active) Recycle(s);
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (slots == null || player == null) return;
        spawnTimer -= Time.deltaTime;
        if (spawnTimer > 0f) return;
        spawnTimer = spawnInterval;

        Vector3 playerPos = player.transform.position;
        int trafficCount = 0;

        for (int i = 0; i < slots.Length; i++)
        {
            PoolSlot s = slots[i];
            if (s == null || !s.active) continue;

            // A traffic car the player has taken is no longer traffic.
            if (s.isTraffic && (!s.ai.active || s.ai.enabled == false)) s.isTraffic = false;

            Vector3 carPos = s.go.transform.position;
            float dx = carPos.x - playerPos.x;
            float dz = carPos.z - playerPos.z;
            float distSq = dx * dx + dz * dz;
            bool playerDrivingThis = player.InCar && player.car == s.car;

            if (s.isTraffic)
            {
                bool tooFar = distSq > despawnDistance * despawnDistance;
                bool stuckFar = s.ai.StuckTime > stuckRecycleTime && distSq > 28f * 28f;
                if (tooFar || stuckFar)
                {
                    Recycle(s);
                    continue;
                }
                trafficCount++;
            }
            else if (!playerDrivingThis && distSq > recycleDistance * recycleDistance)
            {
                Recycle(s);
            }
        }

        // Fill the traffic up to the target (a few spawns per tick while the pool fills).
        int guard = 0;
        while (trafficCount < targetTraffic && guard < 4)
        {
            guard++;
            if (!TrySpawn(playerPos)) break;
            trafficCount++;
        }
    }

    private bool TrySpawn(Vector3 playerPos)
    {
        PoolSlot free = null;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && !slots[i].active) { free = slots[i]; break; }
        }
        if (free == null) return false;

        int n = route.count;
        float minSq = minSpawnDistance * minSpawnDistance;
        float maxSq = maxSpawnDistance * maxSpawnDistance;

        for (int attempt = 0; attempt < 16; attempt++)
        {
            int idx = Random.Range(0, n);
            Vector3 p = route.points[idx];
            float dx = p.x - playerPos.x;
            float dz = p.z - playerPos.z;
            float distSq = dx * dx + dz * dz;
            if (distSq < minSq || distSq > maxSq) continue;
            if (TrafficRoads.IsInJunction(p)) continue;
            if (IsVisible(p)) continue;
            if (IsBlocked(p, playerPos)) continue;

            // First tries: only cars that drive toward the player. Later tries: any direction.
            if (attempt < 8)
            {
                int next = idx + 1 >= n ? 0 : idx + 1;
                Vector3 dir = route.points[next] - p;
                if (dir.x * -dx + dir.z * -dz <= 0f) continue;
            }

            Activate(free, idx);
            return true;
        }
        return false;
    }

    private bool IsVisible(Vector3 p)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return true;
        Vector3 vp = cam.WorldToViewportPoint(p + Vector3.up * 0.8f);
        return vp.z > 0f && vp.x > -0.06f && vp.x < 1.06f && vp.y > -0.06f && vp.y < 1.06f;
    }

    private bool IsBlocked(Vector3 p, Vector3 playerPos)
    {
        float minSq = minCarSpacing * minCarSpacing;
        float dx = p.x - playerPos.x, dz = p.z - playerPos.z;
        if (dx * dx + dz * dz < minSq) return true;

        if (playerOwnedCar != null)
        {
            Vector3 o = playerOwnedCar.transform.position;
            dx = p.x - o.x; dz = p.z - o.z;
            if (dx * dx + dz * dz < minSq) return true;
        }
        if (player.InCar && player.car != null)
        {
            Vector3 o = player.car.transform.position;
            dx = p.x - o.x; dz = p.z - o.z;
            if (dx * dx + dz * dz < minSq) return true;
        }
        for (int i = 0; i < slots.Length; i++)
        {
            PoolSlot s = slots[i];
            if (s == null || !s.active) continue;
            Vector3 o = s.go.transform.position;
            dx = p.x - o.x; dz = p.z - o.z;
            if (dx * dx + dz * dz < minSq) return true;
        }
        return false;
    }

    private void Activate(PoolSlot s, int idx)
    {
        int n = route.count;
        int next = idx + 1 >= n ? 0 : idx + 1;
        Vector3 p = route.points[idx];
        Vector3 dir = route.points[next] - p;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;

        s.go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir.normalized, Vector3.up));
        s.go.SetActive(true);
        // Traffic cars ride at a fixed road height so their box clears the lane paint (the road
        // mesh collider includes paint strips 1.2 cm above the asphalt, which can catch a resting box).
        Rigidbody body = s.car.rb;
        if (body != null)
        {
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ | RigidbodyConstraints.FreezePositionY;
        }
        s.enterable.hasDriver = true;
        s.car.stolen = false;       // a fresh traffic car is not stolen, even if the pooled slot was used before
        s.ai.car = s.car;
        s.ai.Begin(route, idx);
        s.car.player = null;
        s.car.StartAI();
        s.active = true;
        s.isTraffic = true;
    }

    private void Recycle(PoolSlot s)
    {
        if (s.isTraffic || s.ai.enabled) s.ai.End();
        if (s.car.DrivenByAI) s.car.StopAI();
        s.car.player = null;
        s.enterable.hasDriver = true;
        s.active = false;
        s.isTraffic = false;
        s.go.SetActive(false);
    }

    /// <summary>Read-only numbers for the HUD and for Play Mode checks.</summary>
    public int ActiveTrafficCount
    {
        get
        {
            if (slots == null) return 0;
            int count = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].active && slots[i].isTraffic) count++;
            return count;
        }
    }

    public int ActivePoolCount
    {
        get
        {
            if (slots == null) return 0;
            int count = 0;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].active) count++;
            return count;
        }
    }
}

/// <summary>
/// Creates the traffic system after the scene loads, so the existing Vice City scene needs no
/// rebuild. Scenes without the player car are left alone.
/// </summary>
public static class TrafficBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        if (Object.FindAnyObjectByType<CarSpawner>() != null) return;
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null || player.car == null) return;
        var go = new GameObject("Traffic System");
        go.AddComponent<CarSpawner>();
    }
}
