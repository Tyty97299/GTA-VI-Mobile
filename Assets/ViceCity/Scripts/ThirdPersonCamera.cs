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
        Vector3 desired = pivot + rot * Vector3.back * distance;
        transform.position = desired;
        transform.rotation = Quaternion.LookRotation((pivot + Vector3.up * 0.15f) - transform.position, Vector3.up);
        currentDistance = distance;
        initialised = true;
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

        float wanted = distance;
        if (Physics.SphereCast(pivot, 0.3f, backDir, out RaycastHit hit, distance, ~0, QueryTriggerInteraction.Ignore))
            wanted = Mathf.Max(1.4f, hit.distance);

        currentDistance = Mathf.Lerp(currentDistance, wanted, 10f * Time.deltaTime);
        Vector3 desiredPos = pivot + backDir * currentDistance + Vector3.up * 0.15f;
        transform.position = Vector3.Lerp(transform.position, desiredPos, 14f * Time.deltaTime);
        Vector3 lookAt = pivot + Vector3.up * 0.15f;
        if ((lookAt - transform.position).sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookAt - transform.position, Vector3.up), 16f * Time.deltaTime);
    }
}
