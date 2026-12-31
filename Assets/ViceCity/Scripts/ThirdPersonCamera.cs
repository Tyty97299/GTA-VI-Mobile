using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Third-person orbit follow camera for the player and the sports car.</summary>
public class ThirdPersonCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 5.4f;
    public float height = 1.5f;
    public float yaw = 90f;
    public float pitch = 12f;
    public float sensitivity = 0.14f;
    public float touchLookSensitivity = 0.22f;
    public float minPitch = -18f;
    public float maxPitch = 68f;

    private float currentDistance;
    private bool initialised;
    private Vector3 aimPoint;
    private bool hasAimPoint;
    private float recoilKick;

    // v0.4.1 camera collision: the camera keeps a clear sphere around its near plane and shortens the arm
    // near palm trunks, lamp posts and walls, so it never sits inside a trunk.
    private const float ProbeRadius = 0.30f;
    private const float ClearRadius = 0.44f;
    private const float MinArm = 0.85f;
    private readonly Collider[] camHits = new Collider[12];

    public void SetTarget(Transform newTarget, float newDistance, float newHeight)
    {
        target = newTarget;
        distance = newDistance;
        height = newHeight;
        currentDistance = newDistance;
    }

    /// <summary>Soft aim lock: the camera turns so this world point sits near the screen centre (set by WeaponSystem).</summary>
    public void SetAimPoint(Vector3 point)
    {
        aimPoint = point;
        hasAimPoint = true;
    }

    /// <summary>Stops the aim lock.</summary>
    public void ClearAimPoint() { hasAimPoint = false; }

    /// <summary>Adds an upward camera kick in degrees (recoil). It fades out by itself.</summary>
    public void AddRecoil(float pitchUp) { recoilKick = Mathf.Clamp(recoilKick + pitchUp, 0f, 14f); }

    private void Start()
    {
        if (target != null) SnapToTarget();
    }

    /// <summary>Jumps the camera to its normal place behind the target (after a respawn or teleport).</summary>
    public void SnapNow()
    {
        if (target != null) SnapToTarget();
    }

    private void SnapToTarget()
    {
        Vector3 pivot = target.position + Vector3.up * height;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backDir = (rot * Vector3.back).normalized;
        float hitDist = distance;
        if (Physics.SphereCast(pivot, ProbeRadius, backDir, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            hitDist = Mathf.Max(MinArm, hit.distance - 0.08f);
        float usedArm;
        Vector3 pos = ResolveCamera(pivot, backDir, hitDist, out usedArm);
        transform.position = pos;
        transform.rotation = Quaternion.LookRotation((pivot + Vector3.up * 0.15f) - transform.position, Vector3.up);
        currentDistance = Mathf.Clamp(usedArm, 0.3f, distance);
        initialised = true;
    }

    private bool IsBlocker(Collider c)
    {
        if (c == null) return false;
        if (c.gameObject.layer == 2) return false;                 // Ignore Raycast props (peds, markers)
        if (c.isTrigger) return false;
        if (c is CharacterController) return false;
        if (target != null && (c.transform == target || c.transform.IsChildOf(target))) return false;
        Vector3 s = c.bounds.size;
        if (s.y < 0.5f && s.x < 0.5f && s.z < 0.5f) return false;  // tiny ground clutter
        return true;
    }

    private bool BlockedAt(Vector3 pos, float radius)
    {
        int n = Physics.OverlapSphereNonAlloc(pos, radius, camHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (IsBlocker(camHits[i])) return true;
        return false;
    }

    /// <summary>Shortens the arm until the camera sphere is clear, then pushes the camera sideways out of any
    /// remaining overlap (for example when the player stands right against a palm trunk).</summary>
    private Vector3 ResolveCamera(Vector3 pivot, Vector3 backDir, float arm, out float usedArm)
    {
        Vector3 off = Vector3.up * 0.15f;
        float a = arm;
        Vector3 pos = pivot + backDir * a + off;
        while (a > MinArm && BlockedAt(pos, ClearRadius))
        {
            a = Mathf.Max(MinArm, a - 0.30f);
            pos = pivot + backDir * a + off;
        }
        if (BlockedAt(pos, ClearRadius))
        {
            for (int iter = 0; iter < 3 && BlockedAt(pos, ClearRadius); iter++)
            {
                int n = Physics.OverlapSphereNonAlloc(pos, ClearRadius, camHits, ~0, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    Collider c = camHits[i];
                    if (!IsBlocker(c)) continue;
                    Bounds b = c.bounds;
                    Vector3 axis = new Vector3(b.center.x, pos.y, b.center.z);
                    Vector3 away = pos - axis; away.y = 0f;
                    if (away.sqrMagnitude < 0.0001f) { away = -backDir; away.y = 0f; }
                    away.Normalize();
                    float radius = Mathf.Max(b.extents.x, b.extents.z);
                    float need = radius + ClearRadius + 0.06f;
                    float dx = pos.x - axis.x, dz = pos.z - axis.z;
                    if (dx * dx + dz * dz < need * need)
                    {
                        pos = new Vector3(axis.x, pos.y, axis.z) + away * need;
                        moved = true;
                    }
                }
                if (!moved) break;
            }
        }
        usedArm = Mathf.Max(0.3f, Vector3.Dot(pos - pivot - off, backDir));
        return pos;
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (!initialised) SnapToTarget();

        // v0.3.0: look is frozen in menus and overlays, and follows the Settings sensitivity / invert options.
        bool allowLook = GameFlow.GameplayInput && !ShopMenuUI.IsOpen;
        float lookScale = GameSettings.LookSensitivity;
        float invert = GameSettings.InvertLook ? -1f : 1f;
        Vector2 look = Vector2.zero;
        var mouse = Mouse.current;
        if (allowLook && mouse != null && !MobileTouchInput.SuppressMouseLook) look += mouse.delta.ReadValue() * 0.11f;
        var pad = Gamepad.current;
        if (allowLook && pad != null) look += pad.rightStick.ReadValue() * 140f * Time.deltaTime;

        // Touch drag on the right side of the screen (reference pixels -> degrees).
        Vector2 touchLook = MobileTouchInput.ConsumeLook();
        if (!allowLook) touchLook = Vector2.zero;
        yaw += touchLook.x * touchLookSensitivity * lookScale;
        pitch = Mathf.Clamp(pitch - touchLook.y * touchLookSensitivity * lookScale * invert, minPitch, maxPitch);

        look *= lookScale;
        if (invert < 0f) look.y = -look.y;
        yaw += look.x * sensitivity;
        pitch = Mathf.Clamp(pitch - look.y * sensitivity, minPitch, maxPitch);

        Vector3 pivot = target.position + Vector3.up * height;

        // Aim lock: turn the camera so the aim point sits in the screen centre.
        if (hasAimPoint)
        {
            Vector3 toAim = aimPoint - pivot;
            float flat = Mathf.Sqrt(toAim.x * toAim.x + toAim.z * toAim.z);
            if (flat > 0.05f)
            {
                float wantYaw = Mathf.Atan2(toAim.x, toAim.z) * Mathf.Rad2Deg;
                float wantPitch = -Mathf.Atan2(toAim.y, flat) * Mathf.Rad2Deg;
                float blend = 1f - Mathf.Exp(-10f * Time.deltaTime);
                yaw = Mathf.LerpAngle(yaw, wantYaw, blend);
                pitch = Mathf.Lerp(pitch, Mathf.Clamp(wantPitch, minPitch, maxPitch), blend);
            }
        }

        // Recoil kick fades back to zero.
        recoilKick = Mathf.Lerp(recoilKick, 0f, 1f - Mathf.Exp(-9f * Time.deltaTime));
        float usePitch = Mathf.Clamp(pitch + recoilKick, minPitch, maxPitch);

        Quaternion rot = Quaternion.Euler(usePitch, yaw, 0f);
        Vector3 backDir = (rot * Vector3.back).normalized;

        // v0.4.1 camera collision: sweep the arm along the view ray, pull in fast when a trunk or wall is hit,
        // then confirm the camera sphere is clear of every collider before it is placed.
        float wanted = distance;
        if (Physics.SphereCast(pivot, ProbeRadius, backDir, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            wanted = Mathf.Max(MinArm, hit.distance - 0.08f);
        float blendRate = 1f - Mathf.Exp(-(wanted < currentDistance ? 28f : 5f) * Time.deltaTime);
        currentDistance = Mathf.Lerp(currentDistance, wanted, blendRate);

        float usedArm;
        Vector3 desiredPos = ResolveCamera(pivot, backDir, currentDistance, out usedArm);
        if (BlockedAt(transform.position, ClearRadius * 0.92f))
            transform.position = desiredPos;                          // never stay inside a trunk / post
        else
            transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-14f * Time.deltaTime));
        if (BlockedAt(transform.position, ClearRadius * 0.85f))
            transform.position = desiredPos;

        Vector3 lookAt = pivot + Vector3.up * 0.15f;
        currentDistance = Mathf.Clamp(Vector3.Distance(transform.position, lookAt), 0.3f, distance);
        if ((lookAt - transform.position).sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookAt - transform.position, Vector3.up), 16f * Time.deltaTime);
    }
}
