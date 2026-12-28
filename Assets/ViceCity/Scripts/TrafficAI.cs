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
/// Road network of the Vice City strip as lane-centre loops. Built once at startup from the
/// measured road mesh: boulevard asphalt x -9.5..9.5 (centre line x 0.2), z -420..560;
/// side street asphalt x -152..-9.5, z 27..38 (centre line z 32.4).
/// </summary>
public static class TrafficRoads
{
    public const float RoadY = 0.03f;

    private const float BoulevardLimit = 12.5f;   // ~45 km/h
    private const float SideStreetLimit = 9.5f;
    private const float JunctionLimit = 6.5f;
    private const float UTurnLimit = 5.0f;

    // Crossing box where the side street meets the boulevard.
    private const float ZoneMinX = -11.5f, ZoneMaxX = 3.8f, ZoneMinZ = 25.5f, ZoneMaxZ = 44.5f;

    /// <summary>True inside (and just around) the junction box. Cars do not spawn here.</summary>
    public static bool IsInJunction(Vector3 p)
    {
        return p.x > -12.5f && p.x < 4.2f && p.z > 25.0f && p.z < 45.0f;
    }

    /// <summary>
    /// One closed loop over the whole strip, right-hand traffic:
    /// north on the boulevard inner lane (x 1.85, z 50..260) -> U-turn far north -> south on the outer
    /// lane (x -4.9) through the junction down to z -240 -> U-turn far south -> north again and left into
    /// the side street (lane z 35.0) -> U-turn before the backdrop wall at x -78.3 -> back east (lane
    /// z 29.8) -> left turn onto the northbound lane and north again. The loop starts north of the
    /// junction, so the crossing passes never wrap around the array ends.
    /// </summary>
    public static TrafficRoute BuildBoulevardLoop()
    {
        var pts = new List<Vector3>(720);
        var lim = new List<float>(720);

        // 1. Northbound, x = 1.85, z 50 -> 260
        AddLine(pts, lim, 1.85f, 50f, 1.85f, 260f, BoulevardLimit);
        // 2. U-turn at the north end: centre (-1.525, 260), r 3.375, 0 -> 180 deg
        AddArc(pts, lim, -1.525f, 260f, 3.375f, 0f, 180f, UTurnLimit);
        // 3. Southbound, x = -4.9, z 260 -> -240 (straight through the junction)
        AddLine(pts, lim, -4.9f, 260f, -4.9f, -240f, BoulevardLimit);
        // 4. U-turn at the south end: centre (-1.525, -240), r 3.375, 180 -> 360 deg
        AddArc(pts, lim, -1.525f, -240f, 3.375f, 180f, 360f, UTurnLimit);
        // 5. Northbound, x = 1.85, z -240 -> 30
        AddLine(pts, lim, 1.85f, -240f, 1.85f, 30f, BoulevardLimit);
        // 6. Left turn into the side street: centre (-3.15, 30), r 5.0, 0 -> 90 deg (ends at (-3.15, 35.0))
        AddArc(pts, lim, -3.15f, 30f, 5.0f, 0f, 90f, JunctionLimit);
        // The side street is clear from x -9.5 to about x -85; the City Backdrop wall closes it at x -88.
        // 7. Side street westbound, z = 35.0, x -3.15 -> -78.3
        AddLine(pts, lim, -3.15f, 35f, -78.3f, 35f, SideStreetLimit);
        // 8. U-turn before the wall: centre (-78.3, 32.4), r 2.6, 90 -> 270 deg (swings to x -80.9)
        AddArc(pts, lim, -78.3f, 32.4f, 2.6f, 90f, 270f, UTurnLimit);
        // 9. Side street eastbound, z = 29.8, x -78.3 -> -3.65
        AddLine(pts, lim, -78.3f, 29.8f, -3.65f, 29.8f, SideStreetLimit);
        // 10. Left turn onto the northbound lane: centre (-3.65, 35.3), r 5.5, -90 -> 0 deg
        AddArc(pts, lim, -3.65f, 35.3f, 5.5f, -90f, 0f, JunctionLimit);
        // 11. Northbound, x = 1.85, z 35.3 -> 50 (closes the loop)
        AddLine(pts, lim, 1.85f, 35.3f, 1.85f, 50f, JunctionLimit);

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

        // Crossing-box passes (runs of points inside the junction box).
        var zs = new List<int>(2);
        var ze = new List<int>(2);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = route.points[i];
            bool inside = p.x > ZoneMinX && p.x < ZoneMaxX && p.z > ZoneMinZ && p.z < ZoneMaxZ;
            if (!inside) continue;
            if (zs.Count > 0 && ze[ze.Count - 1] == i - 1) ze[ze.Count - 1] = i;
            else { zs.Add(i); ze.Add(i); }
        }
        route.zoneStart = zs.ToArray();
        route.zoneEnd = ze.ToArray();
        return route;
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

        // ---- Crossing rule: one car at a time inside the junction box; wait at the stop line.
        int runs = route.zoneStart.Length;
        if (runs > 0 && zoneRun >= 0 && zoneRun < runs)
        {
            if (junctionOwner != null && !junctionOwner.active) junctionOwner = null;
            int zs = route.zoneStart[zoneRun];
            int ze = route.zoneEnd[zoneRun];
            if (InRun(seg, zoneRun))
            {
                if (junctionOwner == null || junctionOwner == this || Time.time - junctionOwnerTime > JunctionLockTimeout)
                {
                    junctionOwner = this;
                }
                if (junctionOwner == this) junctionOwnerTime = Time.time;
                if (seg == ze || seg == Next(ze) || seg == Next(Next(ze)))
                {
                    if (junctionOwner == this) junctionOwner = null;
                    zoneRun = zoneRun + 1 < runs ? zoneRun + 1 : 0;
                }
            }
            else
            {
                float ahead = route.cum[zs] - route.cum[seg];
                if (ahead < 0f) ahead += route.total;
                if (ahead <= JunctionApproach)
                {
                    if (junctionOwner == null || junctionOwner == this || Time.time - junctionOwnerTime > JunctionLockTimeout)
                    {
                        junctionOwner = this;
                        junctionOwnerTime = Time.time;
                    }
                    else
                    {
                        // Wait before the box.
                        float toStop = ahead - 1.6f;
                        if (toStop <= 0.25f) targetSpeed = 0f;
                        else
                        {
                            float cap = Mathf.Sqrt(2f * BrakeDecel * toStop);
                            if (cap < targetSpeed) targetSpeed = cap;
                        }
                    }
                }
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
