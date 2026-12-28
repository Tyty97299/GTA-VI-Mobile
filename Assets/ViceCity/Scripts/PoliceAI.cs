using UnityEngine;

/// <summary>
/// Driver brain for one police car. It uses the same CarController physics as every other car
/// (CarController.SetAIInputs). It follows the road loop toward the player, switches to direct
/// pursuit to ram or box the player car when close, stops to deploy officers when the player is
/// on foot, brakes for obstacles, backs out when blocked, and relocates out of sight when stuck.
/// </summary>
[DisallowMultipleComponent]
public class PoliceAI : MonoBehaviour
{
    public CarController car;
    public TrafficRoute route;
    public int seg;
    public bool active;
    public PoliceSpawner owner;

    public float DistanceTravelled { get; private set; }
    public float ClosestDistance { get; private set; } = 999f;
    public float StuckTime { get; private set; }
    public bool DirectPursuit { get; private set; }
    public int RamContacts { get; private set; }

    private Transform tr;
    private Rigidbody rb;
    private PlayerController player;
    private float steerSmooth;
    private int targetIdx;
    private float retargetTimer;
    private Vector3 lastPos;
    private int sidestep;
    /// <summary>Preferred side when an obstacle sits straight ahead (set per unit by the spawner).</summary>
    public int laneBias = 1;
    private float maneuverTime;
    private float ramCooldown;
    private float relocateCheck;

    public void Setup(PoliceSpawner spawner, PlayerController p)
    {
        owner = spawner;
        player = p;
        tr = transform;
        if (car == null) car = GetComponent<CarController>();
        rb = car != null ? car.rb : GetComponent<Rigidbody>();
    }

    public void Begin(TrafficRoute r, int startSeg)
    {
        if (tr == null) Setup(owner, player);
        route = r;
        seg = Mathf.Clamp(startSeg, 0, r.count - 1);
        targetIdx = seg;
        active = true;
        enabled = true;
        steerSmooth = 0f;
        StuckTime = 0f;
        DistanceTravelled = 0f;
        ClosestDistance = 999f;
        DirectPursuit = false;
        RamContacts = 0;
        sidestep = 0;
        maneuverTime = 0f;
        ramCooldown = 0f;
        relocateCheck = 0f;
        retargetTimer = 0f;
        lastPos = tr.position;
        if (car != null)
        {
            car.player = null;
            car.Repair();
            car.StartAI();
        }
    }

    public void End()
    {
        active = false;
        enabled = false;
        if (car != null && car.DrivenByAI) car.StopAI();
    }

    public void Relocate(int newSeg, Vector3 pos, Vector3 dir)
    {
        tr.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        seg = newSeg;
        targetIdx = newSeg;
        retargetTimer = 0f;
        steerSmooth = 0f;
        StuckTime = 0f;
        maneuverTime = 0f;
        relocateCheck = 0f;
        lastPos = pos;
    }

    private int Next(int i)
    {
        i++;
        return i >= route.count ? 0 : i;
    }

    private int NearestIndex(Vector3 p)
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

    /// <summary>Point on the lane loop at an arc distance from the loop start (wraps around the loop).</summary>
    private Vector2 PointAtDistance(float d)
    {
        int n = route.count;
        if (d >= route.total) d -= route.total * Mathf.Floor(d / route.total);
        if (d < 0f) d += route.total * (Mathf.Floor(-d / route.total) + 1f);
        int lo = 0, hi = n - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) >> 1;
            if (route.cum[mid] <= d) lo = mid; else hi = mid - 1;
        }
        int a = lo;
        int b = Next(a);
        float abLen = a == n - 1 ? route.total - route.cum[a] : route.cum[b] - route.cum[a];
        float t = abLen > 0.0001f ? Mathf.Clamp01((d - route.cum[a]) / abLen) : 0f;
        return Vector2.Lerp(route.flat[a], route.flat[b], t);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!active || car == null || ramCooldown > 0f) return;
        if (collision.rigidbody == null || player == null || !player.InCar || player.car == null) return;
        if (collision.rigidbody != player.car.rb) return;
        float impact = collision.relativeVelocity.magnitude;
        if (impact < 4f) return;
        ramCooldown = 0.4f;
        RamContacts++;
        // Ramming the player's car damages it.
        player.car.ApplyDamage(Mathf.Min(14f, impact * 0.6f));
    }

    private void Update()
    {
        if (!active || route == null || car == null || player == null) return;
        if (car.DrivenByPlayer)
        {
            // The player carjacked this police car: hand it over to the player, it is no longer a unit.
            if (owner != null) owner.OnUnitStolen(this);
            return;
        }
        if (!car.DrivenByAI) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (ramCooldown > 0f) ramCooldown -= dt;

        float px = tr.position.x, pz = tr.position.z;
        float step = Vector3.Distance(tr.position, lastPos);
        if (step < 5f) DistanceTravelled += step;   // ignore teleports (relocation)
        lastPos = tr.position;

        // Progress along the road loop.
        for (int k = 0; k < 6; k++)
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

        bool playerInCar = player.InCar && player.car != null;
        Vector3 target = playerInCar ? player.car.transform.position : player.transform.position;
        float distToTarget = GameUtil.FlatDist(tr.position, target);
        if (distToTarget < ClosestDistance) ClosestDistance = distToTarget;

        retargetTimer -= dt;
        if (retargetTimer <= 0f)
        {
            retargetTimer = 0.45f;
            targetIdx = NearestIndex(target);
        }

        float ahead = route.cum[targetIdx] - route.cum[seg];
        if (ahead < 0f) ahead += route.total;
        bool playerOnFoot = !playerInCar;
        // Chase directly only when close. Far away the unit stays on the road and comes along the loop.
        bool direct = playerInCar ? distToTarget < 26f : distToTarget < 8f;
        DirectPursuit = direct;
        // Behind on the loop or left far behind: take a fresh road position ahead of the player, out of sight.
        relocateCheck -= dt;
        if (!direct && relocateCheck <= 0f && (ahead > 150f || distToTarget > 130f))
        {
            relocateCheck = 5f;
            if (owner != null) { owner.RelocateUnit(this); return; }
        }

        float aimX, aimZ;
        float desiredSpeed;
        if (direct)
        {
            aimX = target.x;
            aimZ = target.z;
            // Lead a moving player car so the unit cuts it off and rams or boxes it.
            if (playerInCar && player.car.rb != null && distToTarget < 20f)
            {
                Vector3 pv = player.car.rb.linearVelocity;
                float lead = Mathf.Clamp(distToTarget / 26f, 0.05f, 0.5f);
                aimX += pv.x * lead;
                aimZ += pv.z * lead;
            }
            float tx = aimX - px, tz = aimZ - pz;
            float tl = Mathf.Sqrt(tx * tx + tz * tz);
            float angleAbs = 0f;
            if (tl > 0.01f)
            {
                float crossA = fwd.z * tx - fwd.x * tz;
                float dotA = fwd.x * tx + fwd.z * tz;
                angleAbs = Mathf.Abs(Mathf.Atan2(crossA, dotA) * Mathf.Rad2Deg);
            }
            desiredSpeed = Mathf.Lerp(27f, 8f, Mathf.Clamp01(angleAbs / 75f));
            if (distToTarget < 4f) desiredSpeed = playerInCar ? 12f : 0f;
            if (!playerInCar && distToTarget < 10f) desiredSpeed = 0f;
        }
        else
        {
            float look = Mathf.Clamp(5f + speed * 0.35f, 5f, 11f);
            look = Mathf.Min(look, Mathf.Max(ahead, 2f));
            Vector2 aim = PointAtDistance(route.cum[seg] + look);
            aimX = aim.x;
            aimZ = aim.y;
            desiredSpeed = Mathf.Min(route.limit[seg] + 10f, 27f);
            // Player on foot at the roadside: pull over at the nearest lane point and let the officers out.
            if (playerOnFoot && ahead < 8f && distToTarget < 26f) desiredSpeed = 0f;
        }

        // Steering: pure-pursuit toward the aim point.
        float toX = aimX - px, toZ = aimZ - pz;
        float steerTarget = 0f;
        if (toX * toX + toZ * toZ > 0.04f)
        {
            float cross = fwd.z * toX - fwd.x * toZ;
            float dot = fwd.x * toX + fwd.z * toZ;
            float angle = Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;
            steerTarget = Mathf.Clamp(angle / 23f, -1f, 1f);
        }
        steerSmooth = Mathf.MoveTowards(steerSmooth, steerTarget, 7f * dt);

        // Obstacles ahead: brake, then a small back-and-turn maneuver around a stopped car (or a
        // roadblock), then ask the spawner for a fresh road position out of sight. The player's own
        // car is never braked for (ramming it is the point).
        bool hardBlocked = false;
        float check = Mathf.Clamp(speed * speed / (2f * 8f) + 6f, 5f, 24f);
        Vector3 origin = tr.position + Vector3.up * 0.95f + fwd * 2.7f;
        if (Physics.SphereCast(origin, 0.4f, fwd, out RaycastHit hit, check, ~0, QueryTriggerInteraction.Ignore))
        {
            bool isPlayerCar = playerInCar && hit.rigidbody != null && hit.rigidbody == player.car.rb;
            if (!isPlayerCar && hit.rigidbody != rb && hit.collider != null)
            {
                float free = hit.distance + 0.9f - 2.2f;
                if (free <= 0.3f) hardBlocked = true;
                else
                {
                    float cap = Mathf.Sqrt(2f * 6.5f * free);
                    if (cap < desiredSpeed) desiredSpeed = cap;
                }
                if (free < 3.5f)
                {
                    Vector3 local = tr.InverseTransformPoint(hit.point);
                    if (local.x > 0.2f) sidestep = -1;
                    else if (local.x < -0.2f) sidestep = 1;
                    else if (sidestep == 0) sidestep = laneBias;
                }
            }
        }

        if (maneuverTime > 0f && !hardBlocked && speed > 4f)
        {
            // Moving again: the obstacle was cleared.
            maneuverTime = 0f;
            StuckTime = 0f;
        }
        if (hardBlocked && maneuverTime <= 0f && speed > 2f)
        {
            // Still rolling up to it: brake.
            desiredSpeed = 0f;
        }
        else if (hardBlocked || maneuverTime > 0f)
        {
            maneuverTime += dt;
            StuckTime = maneuverTime;
            if (maneuverTime > 6.5f)
            {
                // No way through: try the other side and relocate out of sight.
                maneuverTime = 0f;
                StuckTime = 0f;
                sidestep = -sidestep;
                if (owner != null) owner.RelocateUnit(this);
                return;
            }
            float m = maneuverTime % 2.2f;
            if (m < 0.7f)
            {
                // Back out with the wheels turned so the nose swings toward the free side.
                car.SetAIInputs(-0.85f, -sidestep * 0.85f, false);
                return;
            }
            if (m < 1.6f)
            {
                // Crawl forward with the wheels turned to pass the obstacle.
                desiredSpeed = 7f;
                steerSmooth = Mathf.MoveTowards(steerSmooth, sidestep * 0.95f, 12f * dt);
            }
            else
            {
                desiredSpeed = 0f;
            }
        }

        float err = desiredSpeed - speed;
        float throttle;
        if (desiredSpeed <= 0.3f) throttle = speed > 0.6f ? -1f : 0f;
        else
        {
            throttle = Mathf.Clamp(err * 0.3f, -0.9f, 1f);
            if (err > 0.05f && throttle < 0.22f) throttle = 0.22f;
        }
        car.SetAIInputs(throttle, steerSmooth, false);
    }
}
