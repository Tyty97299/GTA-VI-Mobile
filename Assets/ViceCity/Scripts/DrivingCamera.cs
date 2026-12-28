using UnityEngine;

/// <summary>
/// Driving chase-camera add-on for ThirdPersonCamera. It does not replace the camera script.
/// While the player drives it: widens the follow distance and the field of view with speed,
/// and springs the yaw behind the car when the player is not looking around. No shake.
/// CarController adds this component at runtime; on foot it does nothing.
/// </summary>
[DefaultExecutionOrder(200)]
[RequireComponent(typeof(ThirdPersonCamera))]
public class DrivingCamera : MonoBehaviour
{
    public float driveDistance = 8.8f;
    public float speedDistanceBoost = 1.5f;
    public float speedFovBoost = 10f;
    public float fovSmooth = 4f;
    public float yawSpring = 2.6f;
    public float lookReleaseDelay = 0.6f;

    private ThirdPersonCamera follow;
    private Camera cam;
    private Transform trackedTarget;
    private CarController car;
    private float baseFov;
    private float currentFov;
    private float smoothedRatio;
    private float lastYaw;
    private float lookTimer;

    private void Awake()
    {
        follow = GetComponent<ThirdPersonCamera>();
        cam = GetComponent<Camera>();
        if (cam == null) cam = Camera.main;
        baseFov = cam != null ? cam.fieldOfView : 62f;
        currentFov = baseFov;
        if (follow != null) lastYaw = follow.yaw;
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
        }

        bool driving = car != null && car.Driven;
        if (!driving)
        {
            smoothedRatio = Mathf.Lerp(smoothedRatio, 0f, 1f - Mathf.Exp(-fovSmooth * dt));
            if (cam != null)
            {
                currentFov = Mathf.Lerp(currentFov, baseFov, 1f - Mathf.Exp(-fovSmooth * dt));
                cam.fieldOfView = currentFov;
            }
            if (follow != null) lastYaw = follow.yaw;
            return;
        }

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
        follow.distance = driveDistance + speedDistanceBoost * smoothedRatio;

        // Wider field of view at speed.
        if (cam != null)
        {
            float wantedFov = baseFov + speedFovBoost * smoothedRatio;
            currentFov = Mathf.Lerp(currentFov, wantedFov, 1f - Mathf.Exp(-fovSmooth * dt));
            cam.fieldOfView = currentFov;
        }

        lastYaw = follow.yaw;
    }
}
