using UnityEngine;

/// <summary>
/// Driving chase-camera add-on for ThirdPersonCamera. It does not replace the camera script.
/// While the player drives it: widens the follow distance and the field of view with speed,
/// springs the yaw behind the car when the player is not looking around, drifts wide in turns,
/// dips on braking and adds a subtle road-bump micro-shake (rougher on sand than on asphalt).
/// CarController adds this component at runtime; on foot it does nothing.
/// </summary>
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(ThirdPersonCamera))]
public class DrivingCamera : MonoBehaviour
{
    public float driveDistance = 8.8f;
    public float speedDistanceBoost = 1.5f;
    public float speedFovBoost = 11f;
    public float fovSmooth = 4f;
    public float yawSpring = 2.6f;
    public float lookReleaseDelay = 0.6f;

    [Header("Spring chase (v0.3.4)")]
    public float turnOffsetMax = 0.9f;      // metres the camera drifts to the outside of a turn
    public float turnOffsetSmooth = 2.4f;
    public float turnYawRef = 50f;          // deg/s of yaw rate that reaches the full offset
    public float turnLateralRef = 9f;       // m/s of sideways slide that reaches the full offset

    [Header("Brake dip (v0.3.4)")]
    public float brakeDip = 0.35f;          // metres the camera drops under braking
    public float brakeFovPull = 2f;         // degrees of FOV pull-in under braking

    [Header("Road bump micro-shake (v0.3.4)")]
    public float shakeAsphalt = 0.012f;     // metres at full speed
    public float shakeSand = 0.021f;
    public float shakeSpeedRef = 30f;       // m/s that counts as full speed for the shake

    private ThirdPersonCamera follow;
    private Camera cam;
    private Transform trackedTarget;
    private CarController car;
    private float baseFov;
    private float currentFov;
    private float smoothedRatio;
    private float lastYaw;
    private float lookTimer;
    private float prevCarYaw;
    private bool hasCarYaw;
    private float turnOffset;
    private float brakeDipNow;
    private float sandFactor;
    private float shakeSeedX;
    private float shakeSeedZ;
    private float baseDistance = -1f;

    private void Awake()
    {
        follow = GetComponent<ThirdPersonCamera>();
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        baseFov = cam != null ? cam.fieldOfView : 62f;
        currentFov = baseFov;
        if (follow != null) lastYaw = follow.yaw;
        shakeSeedX = (transform.position.x * 0.137f) % 17f;
        shakeSeedZ = (transform.position.z * 0.173f) % 19f;
    }

    private static bool IsSandHit(Collider c)
    {
        if (c == null) return false;
        string n = c.name;
        return n.IndexOf("sand", System.StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("beach", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void LateUpdate()
    {
        if (follow == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Transform target = follow.target;
        if (target != trackedTarget)
        {
            trackedTarget = target;
            car = target != null ? target.GetComponent<CarController>() : null;
            hasCarYaw = false;
            turnOffset = 0f;
            brakeDipNow = 0f;
            sandFactor = 0f;
        }

        bool driving = car != null && car.Driven;
        if (!driving)
        {
            smoothedRatio = Mathf.Lerp(smoothedRatio, 0f, 1f - Mathf.Exp(-fovSmooth * dt));
            turnOffset = Mathf.Lerp(turnOffset, 0f, 1f - Mathf.Exp(-turnOffsetSmooth * dt));
            brakeDipNow = Mathf.Lerp(brakeDipNow, 0f, 1f - Mathf.Exp(-3f * dt));
            if (cam != null)
            {
                currentFov = Mathf.Lerp(currentFov, baseFov, 1f - Mathf.Exp(-fovSmooth * dt));
                cam.fieldOfView = currentFov;
            }
            hasCarYaw = false;
            lastYaw = follow.yaw;
            return;
        }

        float speed = car.SpeedKmh / 3.6f;   // planar speed in m/s
        float ratio = car.SpeedRatio;
        smoothedRatio = Mathf.Lerp(smoothedRatio, ratio, 1f - Mathf.Exp(-3f * dt));

        // Detect a manual look (mouse, stick or touch drag) by the yaw change the camera made.
        float camYawDelta = Mathf.Abs(Mathf.DeltaAngle(lastYaw, follow.yaw));
        if (camYawDelta > 0.05f) lookTimer = lookReleaseDelay;
        else if (lookTimer > 0f) lookTimer -= dt;

        // Spring behind the car heading once the player stops looking.
        if (lookTimer <= 0f)
        {
            float targetYaw = car.transform.eulerAngles.y;
            float delta = Mathf.DeltaAngle(follow.yaw, targetYaw);
            float rate = yawSpring * (0.5f + 0.5f * smoothedRatio);
            follow.yaw += delta * (1f - Mathf.Exp(-rate * dt));
        }

        // Wider chase distance at speed (the base distance is set by PlayerController on enter).
        baseDistance = driveDistance + speedDistanceBoost * smoothedRatio;
        follow.distance = baseDistance;

        // ---- v0.3.4: spring/lagged chase offset, drifts to the outside of a turn.
        float carYaw = car.transform.eulerAngles.y;
        float yawRate = hasCarYaw ? Mathf.DeltaAngle(prevCarYaw, carYaw) / dt : 0f;
        prevCarYaw = carYaw;
        hasCarYaw = true;
        float lateralSpeed = car.rb != null ? Vector3.Dot(car.rb.linearVelocity, car.transform.right) : 0f;
        // Right turn: yaw rate positive, slide negative -> turnNorm positive -> offset to the car's left (outside).
        float turnNorm = Mathf.Clamp(yawRate / turnYawRef - lateralSpeed / turnLateralRef, -1f, 1f);
        float turnTarget = -turnNorm * turnOffsetMax * (0.3f + 0.7f * smoothedRatio);
        turnOffset = Mathf.Lerp(turnOffset, turnTarget, 1f - Mathf.Exp(-turnOffsetSmooth * dt));

        // ---- v0.3.4: dip on braking (fast in, slow out).
        float dipTarget = (car.Braking && speed > 3f) ? brakeDip * Mathf.Clamp01(speed / 20f) : 0f;
        float dipRate = dipTarget > brakeDipNow ? 9f : 3f;
        brakeDipNow = Mathf.Lerp(brakeDipNow, dipTarget, 1f - Mathf.Exp(-dipRate * dt));
        float dip01 = brakeDip > 0.001f ? Mathf.Clamp01(brakeDipNow / brakeDip) : 0f;

        // ---- v0.3.4: surface check for the micro-shake (asphalt fine, sand rough).
        bool sand = false;
        if (Physics.Raycast(car.transform.position + Vector3.up * 1.0f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider c = hit.collider;
            if (c != null && !c.isTrigger && !c.transform.IsChildOf(car.transform)) sand = IsSandHit(c);
        }
        sandFactor = Mathf.Lerp(sandFactor, sand ? 1f : 0f, 1f - Mathf.Exp(-8f * dt));
        float speed01 = Mathf.Clamp01(speed / Mathf.Max(shakeSpeedRef, 0.01f));
        float amp = Mathf.Lerp(shakeAsphalt, shakeSand, sandFactor) * speed01 * Mathf.Sqrt(speed01);
        float freq = Mathf.Lerp(17f, 9f, sandFactor);
        float t = Time.time;
        float nx = (Mathf.PerlinNoise(t * freq + shakeSeedX, 0.37f) - 0.5f) * 2f
                 + (Mathf.PerlinNoise(t * freq * 1.73f + shakeSeedZ, 4.11f) - 0.5f);
        float ny = (Mathf.PerlinNoise(0.71f, t * freq * 1.21f + shakeSeedX) - 0.5f) * 2f
                 + (Mathf.PerlinNoise(3.13f, t * freq * 2.07f + shakeSeedZ) - 0.5f);
        Vector3 carRight = car.transform.right;
        Vector3 camRight = transform.right;
        Vector3 camUp = transform.up;

        // Wider field of view at speed, small pull-in under braking.
        if (cam != null)
        {
            float wantedFov = baseFov + speedFovBoost * smoothedRatio - brakeFovPull * dip01;
            currentFov = Mathf.Lerp(currentFov, wantedFov, 1f - Mathf.Exp(-fovSmooth * dt));
            cam.fieldOfView = currentFov;
        }

        // ---- Apply the camera feel AFTER ThirdPersonCamera has placed the camera (execution order 200).
        Vector3 pos = transform.position;
        pos += carRight * turnOffset;
        pos += Vector3.up * (-brakeDipNow + ny * amp * 0.6f);
        pos += camRight * (nx * amp);
        transform.position = pos;

        // Keep the car framed while the spring offset moves the camera sideways.
        Vector3 lookAt = car.transform.position + Vector3.up * 1.15f + car.transform.forward * (1.2f + 0.8f * smoothedRatio) + camUp * (-brakeDipNow * 0.25f);
        Vector3 toLook = lookAt - pos;
        if (toLook.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toLook, Vector3.up), 1f - Mathf.Exp(-9f * dt));

        lastYaw = follow.yaw;
    }
}
