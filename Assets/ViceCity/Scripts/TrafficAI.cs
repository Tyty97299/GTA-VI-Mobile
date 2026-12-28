using System.Collections.Generic;
using UnityEngine;

/// <summary>One closed traffic loop: lane centre points, a speed limit per point and the crossing-zone passes.</summary>
public class TrafficRoute
{
    public Vector3[] points;
    public Vector2[] flat;      // x / z of each point, for cheap 2D maths
    public float[] limit;       // target speed in m/s at each point
    public float[] cum;         // distance along the loop from point 0
    public float total;         // loop length in metres
    public int count;
    public int[] zoneStart;     // first point index of each pass through the crossing box
    public int[] zoneEnd;       // last point index of each pass
}

/// <summary>
/// Road network of Vice City as one closed ring. The ring uses the old hotel-strip boulevard
/// (asphalt x -9.5..9.5, z -420..560) as its east leg and adds three new legs around the city:
/// north avenue through Downtown (z 626), west quay road through the Docks (x -262) and south
/// road through the Suburbs (z -486), joined by four radius-22 corners at x -1.525 / -262.
/// Lane centres sit 3.375 m right of the driving centre line (right-hand traffic).
/// </summary>
public static class TrafficRoads
{
    public const float RoadY = 0.03f;
    public const float XE = -1.525f, XW = -262f, ZN = 626f, ZS = -486f, CornerR = 22f, LaneHalf = 3.375f;

    private const float CityLimit = 12.5f;     // ~45 km/h
    private const float SuburbLimit = 11f;
    private const float CornerLimit = 9.5f;

    // Every junction box of the city: the old side-street crossing plus the six signalised junctions
    // and the two residential cross-street crossings.
    private const int BoxCount = 9;
    private static readonly float[] BoxX0 = { -12.5f, -139f, -278f, -278f, -278f, -174f, -84f, -174f, -84f };
    private static readonly float[] BoxX1 = { 4.2f, -109f, -246f, -246f, -246f, -146f, -56f, -146f, -56f };
    private static readonly float[] BoxZ0 = { 25f, 611f, 104f, 284f, -136f, -502f, -502f, -553f, -553f };
    private static readonly float[] BoxZ1 = { 45f, 641f, 136f, 316f, -104f, -470f, -470f, -530f, -530f };

    /// <summary>True inside (and just around) a junction box. Cars do not spawn here.</summary>
    public static bool IsInJunction(Vector3 p)
    {
        for (int i = 0; i < BoxCount; i++)
            if (p.x > BoxX0[i] && p.x < BoxX1[i] && p.z > BoxZ0[i] && p.z < BoxZ1[i]) return true;
        return false;
    }

    /// <summary>Closed ring road loop: north up the beach boulevard, west across Downtown, south down the quays, east through the Suburbs.</summary>
    public static TrafficRoute BuildCityLoop()
    {
        var pts = new List<Vector3>(1400);
        var lim = new List<float>(1400);

        // 1. East leg (old boulevard) northbound x = XE + LaneHalf = 1.85, z -400 -> ZN - R (604)
        AddLine(pts, lim, XE + LaneHalf, -400f, XE + LaneHalf, ZN - CornerR, CityLimit);
        // 2. NE corner: centre (XE - R, ZN - R), r = R + LaneHalf, 0 -> 90 deg
        AddArc(pts, lim, XE - CornerR, ZN - CornerR, CornerR + LaneHalf, 0f, 90f, CornerLimit);
        // 3. North avenue (Downtown) westbound z = ZN + LaneHalf, x XE - R -> XW + R
        AddLine(pts, lim, XE - CornerR, ZN + LaneHalf, XW + CornerR, ZN + LaneHalf, CityLimit);
        // 4. NW corner: centre (XW + R, ZN - R), 90 -> 180 deg
        AddArc(pts, lim, XW + CornerR, ZN - CornerR, CornerR + LaneHalf, 90f, 180f, CornerLimit);
        // 5. West leg (Docks quay road) southbound x = XW - LaneHalf, z ZN - R -> ZS + R
        AddLine(pts, lim, XW - LaneHalf, ZN - CornerR, XW - LaneHalf, ZS + CornerR, CityLimit);
        // 6. SW corner: centre (XW + R, ZS + R), 180 -> 270 deg
        AddArc(pts, lim, XW + CornerR, ZS + CornerR, CornerR + LaneHalf, 180f, 270f, CornerLimit);
        // 7. South road (Suburbs) eastbound z = ZS - LaneHalf, x XW + R -> XE - R
        AddLine(pts, lim, XW + CornerR, ZS - LaneHalf, XE - CornerR, ZS - LaneHalf, SuburbLimit);
        // 8. SE corner: centre (XE - R, ZS + R), 270 -> 360 deg
        AddArc(pts, lim, XE - CornerR, ZS + CornerR, CornerR + LaneHalf, 270f, 360f, CornerLimit);
        // 9. East leg z ZS + R (-464) -> -400, closes the loop
        AddLine(pts, lim, XE + LaneHalf, ZS + CornerR, XE + LaneHalf, -400f, CityLimit);

        int n = pts.Count;
        var route = new TrafficRoute();
        route.count = n;
        route.points = pts.ToArray();
        route.flat = new Vector2[n];
        route.limit = lim.ToArray();
        route.cum = new float[n];

        for (int i = 0; i < n; i++)
        {
            route.flat[i] = new Vector2(route.points[i].x, route.points[i].z);
            if (i > 0) route.cum[i] = route.cum[i - 1] + Vector2.Distance(route.flat[i - 1], route.flat[i]);
        }
        route.total = route.cum[n - 1] + Vector2.Distance(route.flat[n - 1], route.flat[0]);

        // Corner speed cap from the turning radius (steering and grip of the Sports profile).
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

        // Braking profile: reach the corner limit in time (two passes around the closed loop).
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

        // No junction-lock runs: ring traffic runs straight through its junctions and obeys the
        // signal phases instead (see TrafficSignals.StopAhead in TrafficAI.Update).
        route.zoneStart = new int[0];
        route.zoneEnd = new int[0];
        return route;
    }

    /// <summary>Old name kept for scripts from v0.0.1. Returns the city ring loop.</summary>
    public static TrafficRoute BuildBoulevardLoop()
    {
        return BuildCityLoop();
    }

    private static void AddLine(List<Vector3> pts, List<float> lim, float x0, float z0, float x1, float z1, float speed)
    {
        float dx = x1 - x0, dz = z1 - z0;
        float len = Mathf.Sqrt(dx * dx + dz * dz);
        int steps = Mathf.Max(1, Mathf.CeilToInt(len / 2f));
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)steps;
            pts.Add(new Vector3(x0 + dx * t, RoadY, z0 + dz * t));
            lim.Add(speed);
        }
    }

    private static void AddArc(List<Vector3> pts, List<float> lim, float cx, float cz, float r, float deg0, float deg1, float speed)
    {
        float sweep = Mathf.Abs(deg1 - deg0) * Mathf.Deg2Rad;
        int steps = Mathf.Max(2, Mathf.CeilToInt(sweep * r / 1.5f));
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.Lerp(deg0, deg1, i / (float)steps) * Mathf.Deg2Rad;
            pts.Add(new Vector3(cx + Mathf.Cos(a) * r, RoadY, cz + Mathf.Sin(a) * r));
            lim.Add(speed);
        }
    }
}

/// <summary>
/// Light AI driver for a traffic car. It uses the same CarController physics as the player car:
/// it only writes throttle and steering (CarController.SetAIInputs). It follows the lane-centre
/// route, brakes for slower corners, keeps a gap to any obstacle in front (cars, the player, walls),
/// and waits its turn at the side-street crossing. No per-frame allocation.
/// </summary>
[DisallowMultipleComponent]
public class TrafficAI : MonoBehaviour
{
    public CarController car;
    public TrafficRoute route;
    public int seg;
    public bool active;

    /// <summary>Seconds the car has been blocked by an obstacle while it wanted to move.</summary>
    public float StuckTime { get; private set; }

    private const float LookAheadBase = 5.5f;
    private const float LookAheadPerSpeed = 0.75f;
    private const float MaxLookAhead = 15f;
    private const float ObstacleCheckDistance = 26f;
    private const float StopGap = 2.6f;
    private const float BrakeDecel = 6.0f;
    private const float SteerPerDegree = 1f / 26f;
    private const float JunctionApproach = 17f;
    private const float JunctionLockTimeout = 6f;

    // One car at a time may be inside the crossing box.
    private static TrafficAI junctionOwner;
    private static float junctionOwnerTime;

    private Transform tr;
    private Rigidbody rb;
    private float steerSmooth;
    private int zoneRun;

    public static void ResetJunction()
    {
        junctionOwner = null;
        junctionOwnerTime = 0f;
    }

    private void Awake()
    {
        tr = transform;
        if (car == null) car = GetComponent<CarController>();
        rb = car != null ? car.rb : GetComponent<Rigidbody>();
    }

    private void OnDisable()
    {
        if (junctionOwner == this) junctionOwner = null;
    }

    /// <summary>Starts driving the route from the given point index.</summary>
    public void Begin(TrafficRoute newRoute, int startSeg)
    {
        if (tr == null) { tr = transform; if (car == null) car = GetComponent<CarController>(); rb = car != null ? car.rb : GetComponent<Rigidbody>(); }
        route = newRoute;
        seg = startSeg % newRoute.count;
        active = true;
        steerSmooth = 0f;
        StuckTime = 0f;
        zoneRun = 0;
        enabled = true;
        if (junctionOwner == this) junctionOwner = null;
        // Pick the first crossing pass ahead of (or at) the start point.
        int runs = route.zoneStart.Length;
        for (int i = 0; i < runs; i++)
        {
            if (route.zoneStart[i] >= seg) { zoneRun = i; break; }
        }
    }

    /// <summary>Stops driving (the car was taken by the player, or it goes back to the pool).</summary>
    public void End()
    {
        active = false;
        if (junctionOwner == this) junctionOwner = null;
        enabled = false;
    }

    private int Next(int i)
    {
        i++;
        return i >= route.count ? 0 : i;
    }

    private bool InRun(int point, int run)
    {
        int zs = route.zoneStart[run];
        int ze = route.zoneEnd[run];
        return zs <= ze ? (point >= zs && point <= ze) : (point >= zs || point <= ze);
    }

    private void Update()
    {
        if (!active || route == null || car == null || !car.DrivenByAI) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        int n = route.count;
        float px = tr.position.x;
        float pz = tr.position.z;

        // ---- Progress along the route: advance the current point while the car has passed it.
        for (int k = 0; k < 5; k++)
        {
            int b = Next(seg);
            Vector2 A = route.flat[seg];
            Vector2 B = route.flat[b];
            Vector2 AB = B - A;
            float t = ((px - A.x) * AB.x + (pz - A.y) * AB.y) / Mathf.Max(AB.sqrMagnitude, 0.0001f);
            if (t >= 1f) seg = b; else break;
        }

        Vector3 fwd = tr.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 vel = rb != null ? rb.linearVelocity : Vector3.zero;
        float speed = Mathf.Max(0f, vel.x * fwd.x + vel.z * fwd.z);

        // ---- Steering: pure pursuit toward a point on the lane centre line ahead of the car.
        float look = Mathf.Clamp(LookAheadBase + speed * LookAheadPerSpeed, 4.5f, MaxLookAhead);
        Vector2 target = LookAheadPoint(px, pz, look);
        float tx = target.x - px, tz = target.y - pz;
        float steerTarget = 0f;
        if (tx * tx + tz * tz > 0.04f)
        {
            // Signed angle from the car forward to the target: positive = target is to the right.
            float cross = fwd.z * tx - fwd.x * tz;
            float dot = fwd.x * tx + fwd.z * tz;
            float angle = Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;
            steerTarget = Mathf.Clamp(angle * SteerPerDegree, -1f, 1f);
        }
        steerSmooth = Mathf.MoveTowards(steerSmooth, steerTarget, 5f * dt);

        // ---- Speed target: lane limit (already smoothed for corners).
        float targetSpeed = route.limit[seg];

        // ---- Red and amber lights: brake for the stop line and wait behind it. The ring carries
        // traffic straight through its junctions, so the shared junction lock is no longer needed.
        float signalDist;
        if (TrafficSignals.StopAhead(tr.position, fwd, speed, out signalDist))
        {
            float toStop = signalDist - 1.0f;
            if (toStop <= 0.3f) targetSpeed = 0f;
            else
            {
                float cap = Mathf.Sqrt(2f * BrakeDecel * toStop);
                if (cap < targetSpeed) targetSpeed = cap;
            }
        }

        // ---- Obstacle ahead: cars, the player, walls. Stop behind them instead of hitting them.
        // The sphere starts ahead of our own box (half length 2.3 m), so it never overlaps it.
        float check = Mathf.Clamp(speed * speed / (2f * BrakeDecel) + 7f, 5f, ObstacleCheckDistance);
        Vector3 origin = tr.position + Vector3.up * 0.95f + fwd * 2.8f;
        if (Physics.SphereCast(origin, 0.35f, fwd, out RaycastHit hit, check, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody != rb && hit.collider != null)
            {
                // Gap from our front bumper to the obstacle surface, minus the gap we want to keep.
                float free = hit.distance + 0.85f - StopGap;
                if (free <= 0f) targetSpeed = 0f;
                else
                {
                    float cap = Mathf.Sqrt(2f * BrakeDecel * free);
                    if (cap < targetSpeed) targetSpeed = cap;
                }
            }
        }

        // ---- Throttle from the speed error.
        float err = targetSpeed - speed;
        float throttle;
        if (targetSpeed <= 0.05f)
            throttle = speed > 0.5f ? -1f : 0f;
        else
        {
            throttle = Mathf.Clamp(err * 0.25f, -0.8f, 0.85f);
            if (err > 0.05f && throttle < 0.16f) throttle = 0.16f;
        }

        // Stuck timer: the car wants to move but something blocks it.
        if (targetSpeed > 0.5f && speed < 0.25f) StuckTime += dt;
        else StuckTime = 0f;

        car.SetAIInputs(throttle, steerSmooth, false);
    }

    private Vector2 LookAheadPoint(float px, float pz, float distance)
    {
        int n = route.count;
        int a = seg;
        int b = Next(a);
        Vector2 A = route.flat[a];
        Vector2 B = route.flat[b];
        Vector2 P = new Vector2(px, pz);
        Vector2 AB = B - A;
        float len = Mathf.Max(AB.magnitude, 0.0001f);
        float t0 = Mathf.Clamp01(((P.x - A.x) * AB.x + (P.y - A.y) * AB.y) / (len * len));
        float remain = len * (1f - t0);
        float need = distance;
        int guard = 0;
        while (remain < need && guard < 48)
        {
            need -= remain;
            a = b;
            b = Next(a);
            A = route.flat[a];
            B = route.flat[b];
            len = Mathf.Max(Vector2.Distance(A, B), 0.0001f);
            remain = len;
            t0 = 0f;
            guard++;
        }
        float t = Mathf.Clamp01(t0 + need / len);
        return Vector2.Lerp(A, B, t);
    }
}
