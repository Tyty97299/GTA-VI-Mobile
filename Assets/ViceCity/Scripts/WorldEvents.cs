using UnityEngine;

/// <summary>
/// Small ring buffer of things that happen in the world (gunshots, crashes, alarms, fights).
/// Pedestrians and police read it to react to events they can hear. No allocation at runtime.
/// </summary>
public static class WorldEvents
{
    public const int Gunshot = 1;
    public const int Crash = 2;
    public const int Alarm = 3;
    public const int Fight = 4;
    public const int Siren = 5;
    public const int Carjack = 6;

    public struct Event
    {
        public int id;
        public int kind;
        public Vector3 pos;
        public float time;
        public float radius;
        public bool byPlayer;
    }

    private const int Capacity = 32;
    private static readonly Event[] events = new Event[Capacity];
    private static int nextId = 1;
    private static int latestIndex = -1;

    /// <summary>Id of the most recent event (0 when nothing has happened yet).</summary>
    public static int LatestId => nextId - 1;

    public static void Reset()
    {
        for (int i = 0; i < Capacity; i++) events[i] = default;
        nextId = 1;
        latestIndex = -1;
    }

    public static void Raise(int kind, Vector3 pos, float radius, bool byPlayer)
    {
        int slot = (nextId - 1) % Capacity;
        events[slot] = new Event { id = nextId, kind = kind, pos = pos, time = Time.time, radius = radius, byPlayer = byPlayer };
        latestIndex = slot;
        nextId++;
    }

    public static void RaiseGunshot(Vector3 pos, bool byPlayer) { Raise(Gunshot, pos, 48f, byPlayer); }
    public static void RaiseCrash(Vector3 pos, float severity) { Raise(Crash, pos, Mathf.Clamp(18f + severity * 1.2f, 18f, 40f), false); }
    public static void RaiseAlarm(Vector3 pos, bool byPlayer) { Raise(Alarm, pos, 32f, byPlayer); }
    public static void RaiseFight(Vector3 pos, bool byPlayer) { Raise(Fight, pos, 16f, byPlayer); }
    public static void RaiseCarjack(Vector3 pos, bool byPlayer) { Raise(Carjack, pos, 16f, byPlayer); }

    /// <summary>Index in the ring buffer for an event id, or -1 when the event was overwritten or never existed.</summary>
    public static int SlotOf(int id)
    {
        if (id <= 0 || id >= nextId) return -1;
        if (nextId - 1 - id >= Capacity) return -1;
        int slot = (id - 1) % Capacity;
        return events[slot].id == id ? slot : -1;
    }

    public static bool TryGet(int id, out Event ev)
    {
        int slot = SlotOf(id);
        if (slot < 0) { ev = default; return false; }
        ev = events[slot];
        return true;
    }

    /// <summary>Newest event of the given kind newer than afterId, or false when there is none.</summary>
    public static bool TryGetLatest(int kind, int afterId, out Event ev)
    {
        for (int id = nextId - 1; id > afterId && id > nextId - 1 - Capacity && id > 0; id--)
        {
            Event e = events[(id - 1) % Capacity];
            if (e.id == id && e.kind == kind) { ev = e; return true; }
        }
        ev = default;
        return false;
    }

    public static void Clear()
    {
        Reset();
    }
}

/// <summary>Cheap shared world queries (ground height, line of sight). No allocation.</summary>
public static class GameUtil
{
    public const int GroundMask = ~0;

    /// <summary>Ground height under a point (x, z), or fallbackY when nothing is hit.</summary>
    public static float GroundY(float x, float z, float fallbackY, float probeTop = 3f, float probeDown = 8f)
    {
        Vector3 origin = new Vector3(x, fallbackY + probeTop, z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, probeDown, GroundMask, QueryTriggerInteraction.Ignore))
        {
            if (Mathf.Abs(hit.point.y - fallbackY) < 3f) return hit.point.y;
        }
        return fallbackY;
    }

    /// <summary>True when nothing blocks the segment from "from" to "to" (triggers ignored).</summary>
    public static bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.05f) return true;
        return !Physics.Raycast(from, delta / dist, dist - 0.05f, GroundMask, QueryTriggerInteraction.Ignore);
    }

    private static readonly RaycastHit[] losHits = new RaycastHit[16];

    /// <summary>Line of sight that ignores up to three allowed colliders (for example the player body
    /// and the player's own car, which are the target being looked at). No allocation.</summary>
    public static bool HasClearLine(Vector3 from, Vector3 to, Collider allowedA, Collider allowedB)
    {
        return HasClearLine(from, to, allowedA, allowedB, null);
    }

    /// <summary>Same as HasClearLine, and also ignores every collider under ignoreRoot (for example the
    /// police cars themselves: a chaser must see past its colleagues and its own body).</summary>
    public static bool HasClearLine(Vector3 from, Vector3 to, Collider allowedA, Collider allowedB, Transform ignoreRoot)
    {
        Vector3 delta = to - from;
        float dist = delta.magnitude;
        if (dist < 0.05f) return true;
        int count = Physics.RaycastNonAlloc(from, delta / dist, losHits, dist, GroundMask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Collider bestCol = null;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = losHits[i];
            Collider c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (ignoreRoot != null && (c.transform == ignoreRoot || c.transform.IsChildOf(ignoreRoot))) continue;
            if (h.distance < best) { best = h.distance; bestCol = c; }
        }
        if (bestCol == null) return true;
        if (allowedA != null && (bestCol == allowedA || bestCol.transform.IsChildOf(allowedA.transform))) return true;
        if (allowedB != null && (bestCol == allowedB || bestCol.transform.IsChildOf(allowedB.transform))) return true;
        return false;
    }

    /// <summary>Planar (x, z) distance squared.</summary>
    public static float FlatDistSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    public static float FlatDist(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
