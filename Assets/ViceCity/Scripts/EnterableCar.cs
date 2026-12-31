using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Marks a car the player can enter. A traffic car has a driver: when the player enters it
/// (carjack), the AI stops, the driver leaves through the near door and runs away. A car the
/// player has left stays where it is and can be entered again without a driver.
/// </summary>
[DisallowMultipleComponent]
public class EnterableCar : MonoBehaviour
{
    /// <summary>Every active enterable car. Kept small (one pool), so looping over it allocates nothing.</summary>
    public static readonly List<EnterableCar> All = new List<EnterableCar>(16);

    public CarController car;
    public TrafficAI ai;
    public bool hasDriver = true;

    public bool HasDriver => hasDriver;

    private FleeingDriver driver;

    private void Awake()
    {
        if (car == null) car = GetComponent<CarController>();
        if (ai == null) ai = GetComponent<TrafficAI>();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>Gives this car a pooled driver figure to use when it is carjacked.</summary>
    public void SetDriver(FleeingDriver pooledDriver)
    {
        driver = pooledDriver;
    }

    /// <summary>Called when the player takes this car. The driver gets out and flees.</summary>
    public void OnPlayerEnter()
    {
        if (ai != null) ai.End();
        if (!hasDriver) return;
        hasDriver = false;
        if (driver == null) return;

        // Out through the right (kerb-side) door, then run straight away from the road.
        Vector3 side = transform.right;
        side.y = 0f;
        if (side.sqrMagnitude < 0.001f) side = Vector3.right;
        side.Normalize();
        Vector3 pos = transform.position + side * 2.0f;
        if (Physics.Raycast(pos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
            pos.y = hit.point.y + 0.05f;
        else
            pos.y = transform.position.y + 0.05f;
        driver.Begin(pos, side);
    }
}

/// <summary>
/// Pooled driver figure that leaves a carjacked car. It runs in a straight line away from the road
/// for a few seconds with a simple run cycle, stops at a wall, then hides until the next carjack.
/// The body is a copy of the player model parts, so it uses the existing meshes and materials.
/// It has no collider and never allocates per frame.
/// </summary>
public class FleeingDriver : MonoBehaviour
{
    public float runSpeed = 5.4f;
    public float lifetime = 6f;

    private const float LegLength = 0.86f;
    private const float SwingDeg = 38f;
    private static readonly float StridePerCycle = 4f * LegLength * Mathf.Sin(SwingDeg * Mathf.Deg2Rad);

    private Transform torso, armL, armR, legL, legR;
    private Vector3 baseTorsoPos;
    private Quaternion baseArmLRot = Quaternion.identity, baseArmRRot = Quaternion.identity, baseLegLRot = Quaternion.identity, baseLegRRot = Quaternion.identity;
    private Vector3 dir;
    private float timer;
    private float phase;
    private bool running;

    /// <summary>Caches the limb transforms of the model copy. Call once after the copy is made.</summary>
    public void Init(Transform root)
    {
        torso = FindChild(root, "Torso");
        armL = FindChild(root, "ArmL");
        armR = FindChild(root, "ArmR");
        legL = FindChild(root, "LegL");
        legR = FindChild(root, "LegR");
        if (torso != null) baseTorsoPos = torso.localPosition;
        // v0.4.1: keep the imported -90 deg X stand-up rotation of the FBX parts.
        if (armL != null) baseArmLRot = armL.localRotation;
        if (armR != null) baseArmRRot = armR.localRotation;
        if (legL != null) baseLegLRot = legL.localRotation;
        if (legR != null) baseLegRRot = legR.localRotation;
        PedPalette.EnableAssetFill(root.gameObject);   // v0.4.1: turn the self-fill emission back on after the asset reload
    }

    private static Transform FindChild(Transform root, string childName)
    {
        Transform[] all = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name == childName) return all[i];
        return null;
    }

    /// <summary>Starts a run from worldPos in direction runDir. Returns false if this figure is still busy.</summary>
    public bool Begin(Vector3 worldPos, Vector3 runDir)
    {
        if (running) return false;
        dir = runDir;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
        dir.Normalize();
        transform.position = worldPos;
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        phase = 0f;
        timer = lifetime;
        running = true;
        gameObject.SetActive(true);
        return true;
    }

    private void Update()
    {
        if (!running) return;
        float dt = Time.deltaTime;
        timer -= dt;
        if (timer <= 0f)
        {
            Hide();
            return;
        }

        // Stop at a wall or building instead of running through it.
        Vector3 chest = transform.position + Vector3.up * 1.0f;
        if (Physics.Raycast(chest, dir, 1.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            Hide();
            return;
        }

        transform.position += dir * (runSpeed * dt);

        // Simple run cycle, same style as the player limbs. v0.3.6: the cadence follows runSpeed and
        // the leg stride so the feet do not slide.
        phase += dt * (Mathf.PI * 2f * runSpeed) / StridePerCycle;
        float swing = Mathf.Sin(phase) * SwingDeg;
        if (legL != null) legL.localRotation = Quaternion.Euler(swing, 0f, 0f) * baseLegLRot;
        if (legR != null) legR.localRotation = Quaternion.Euler(-swing, 0f, 0f) * baseLegRRot;
        if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.85f, 0f, 0f) * baseArmLRot;
        if (armR != null) armR.localRotation = Quaternion.Euler(swing * 0.85f, 0f, 0f) * baseArmRRot;
        if (torso != null) torso.localPosition = baseTorsoPos + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.04f);
    }

    private void Hide()
    {
        running = false;
        gameObject.SetActive(false);
    }
}
