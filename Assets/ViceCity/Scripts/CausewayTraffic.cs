using UnityEngine;

/// <summary>
/// v0.4.0: drives a few traffic cars along the bay causeway loop (ramp, over-water deck and the
/// overlook roundabout). Reuses the normal car physics and TrafficAI pure-pursuit driver: the
/// closed loop is generated from the spline by V040SplineRoads and stored as points + speed limits.
/// Zero per-frame allocation. Cars that fall off the deck or get stuck are put back on the route.
/// </summary>
[DisallowMultipleComponent]
public class CausewayTraffic : MonoBehaviour
{
    public Vector3[] points;          // closed loop of lane-centre points (y = road height)
    public float[] limits;            // target speed in m/s at each point
    public int carCount = 3;
    public string[] prefabNames =
    {
        "Traffic/TrafficCar_Teal", "Traffic/TrafficCar_Coral", "Traffic/TrafficCar_Cream"
    };

    private class Cruiser
    {
        public CarController car;
        public TrafficAI ai;
        public Rigidbody rb;
        public float stuckTime;
        public float lostTime;
    }

    private Cruiser[] cruisers;
    private TrafficRoute route;
    private bool built;

    private void Start()
    {
        Build();
    }

    private void Build()
    {
        if (built || points == null || points.Length < 12) return;
        built = true;

        int n = points.Length;
        route = new TrafficRoute();
        route.count = n;
        route.points = (Vector3[])points.Clone();
        route.flat = new Vector2[n];
        route.limit = new float[n];
        route.cum = new float[n];
        for (int i = 0; i < n; i++)
        {
            route.flat[i] = new Vector2(points[i].x, points[i].z);
            route.limit[i] = limits != null && i < limits.Length ? limits[i] : 9.5f;
            if (i > 0) route.cum[i] = route.cum[i - 1] + Vector2.Distance(route.flat[i - 1], route.flat[i]);
        }
        route.total = route.cum[n - 1] + Vector2.Distance(route.flat[n - 1], route.flat[0]);

        // Corner speed cap (same rule as the city ring).
        for (int i = 0; i < n; i++)
        {
            int prev = i == 0 ? n - 1 : i - 1;
            int next = i == n - 1 ? 0 : i + 1;
            Vector2 a = route.flat[i] - route.flat[prev];
            Vector2 b = route.flat[next] - route.flat[i];
            float la = a.magnitude, lb = b.magnitude;
            if (la < 0.01f || lb < 0.01f) continue;
            float angle = Vector2.Angle(a, b) * Mathf.Deg2Rad;
            if (angle < 0.02f) continue;
            float radius = (la + lb) * 0.5f / angle;
            float vTurn = Mathf.Min(1.45f * radius, Mathf.Sqrt(6.0f * radius));
            if (vTurn < route.limit[i]) route.limit[i] = vTurn;
        }
        // Braking profile, two passes so the loop is consistent at the wrap point.
        const float planBrake = 4.2f;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int k = 0; k < n; k++)
            {
                int i = n - 1 - k;
                int next = i == n - 1 ? 0 : i + 1;
                float ds = Vector2.Distance(route.flat[i], route.flat[next]);
                float vMax = Mathf.Sqrt(route.limit[next] * route.limit[next] + 2f * planBrake * ds);
                if (vMax < route.limit[i]) route.limit[i] = vMax;
            }
        }
        route.zoneStart = new int[0];
        route.zoneEnd = new int[0];

        int want = Mathf.Clamp(carCount, 0, 6);
        cruisers = new Cruiser[want];
        for (int c = 0; c < want; c++)
        {
            string pn = prefabNames != null && prefabNames.Length > 0 ? prefabNames[c % prefabNames.Length] : "Traffic/TrafficCar_Teal";
            GameObject prefab = Resources.Load<GameObject>(pn);
            if (prefab == null) continue;
            int idx = Mathf.RoundToInt(n * (0.15f + 0.62f * c / Mathf.Max(1, want - 1))) % n;
            if (want == 1) idx = n / 4;
            Spawn(c, prefab, idx);
        }
    }

    private void Spawn(int slot, GameObject prefab, int idx)
    {
        int n = route.count;
        float yaw = Yaw(points[idx], points[(idx + 1) % n]);
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 pos = points[idx];
        GameObject go = Instantiate(prefab, pos, rot, transform);
        go.name = "Causeway Car " + slot;
        CarController car = go.GetComponent<CarController>();
        if (car == null) { Destroy(go); return; }
        car.player = null;
        TrafficAI ai = go.GetComponent<TrafficAI>();
        if (ai == null) ai = go.AddComponent<TrafficAI>();
        ai.car = car;
        Rigidbody rb = go.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.position = pos + Vector3.up * 0.05f;
            rb.rotation = rot;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        car.StartAI();
        ai.Begin(route, idx);
        cruisers[slot] = new Cruiser { car = car, ai = ai, rb = rb };
    }

    private static float Yaw(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) return 0f;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    private void Update()
    {
        if (!built || cruisers == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        int n = route.count;
        for (int c = 0; c < cruisers.Length; c++)
        {
            Cruiser cr = cruisers[c];
            if (cr == null || cr.car == null) continue;
            // The player took the car: it is no longer ours to drive.
            if (!cr.car.DrivenByAI) { cr.stuckTime = 0f; cr.lostTime = 0f; continue; }

            Vector3 p = cr.car.transform.position;
            float roadY = points[Mathf.Clamp(cr.ai.seg, 0, n - 1)].y;
            // Fell below the deck (off the side of the causeway) for more than half a second.
            if (p.y < roadY - 4f) cr.lostTime += dt; else cr.lostTime = 0f;

            float speed = cr.rb != null ? cr.rb.linearVelocity.magnitude : 0f;
            if (cr.car.DrivenByAI && speed < 0.25f) cr.stuckTime += dt; else cr.stuckTime = 0f;

            if (cr.lostTime > 0.5f || cr.stuckTime > 5f)
            {
                int idx = (cr.ai.seg + 12) % n;
                Quaternion rot = Quaternion.Euler(0f, Yaw(points[idx], points[(idx + 1) % n]), 0f);
                if (cr.rb != null)
                {
                    cr.rb.position = points[idx] + Vector3.up * 0.05f;
                    cr.rb.rotation = rot;
                    cr.rb.linearVelocity = Vector3.zero;
                    cr.rb.angularVelocity = Vector3.zero;
                }
                cr.car.transform.SetPositionAndRotation(points[idx] + Vector3.up * 0.05f, rot);
                cr.ai.Begin(route, idx);
                cr.stuckTime = 0f;
                cr.lostTime = 0f;
            }
        }
    }
}
