using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// GTA-style car: enter/exit, throttle, brake, reverse, gears, speed-sensitive steering,
/// tyre grip with handbrake drift, body pitch / roll and brake / reverse lights.
/// The car is driven by Rigidbody velocity edits in FixedUpdate. No per-frame allocation.
/// </summary>
public class CarController : MonoBehaviour
{
    public PlayerController player;
    public Rigidbody rb;
    public Transform visual;
    public Transform[] frontWheels;
    public Transform[] rearWheels;

    [Header("Car class")]
    public VehicleClass vehicleClass = VehicleClass.Sports;

    [Header("Legacy tuning (overwritten by the car class at Awake)")]
    public float maxSpeed = 40f;
    public float reverseSpeed = 11f;
    public float accel = 8.2f;
    public float reverseAccel = 5.8f;
    public float brakeDecel = 24f;
    public float steerRate = 100f;
    public float maxSteer = 34f;
    public float grip = 9.5f;
    public float handbrakeGrip = 1.35f;
    public float wheelRadius = 0.34f;

    [Header("Steering feel")]
    [Tooltip("Joystick / stick dead zone before the car starts to turn.")]
    public float steerDeadzone = 0.08f;

    [Header("Brake lights")]
    public float brakeLightBoost = 3.5f;
    public float reverseLightBoost = 2.2f;

    [Header("Condition")]
    public float maxHealth = 100f;
    public float health = 100f;
    /// <summary>True when the player took this car from traffic (or from the street). It can be sold at the chop shop.</summary>
    public bool stolen;

    private VehicleProfile profile;
    private Transform body;
    private Renderer tailRenderer;
    private int tailIndex = -1;
    private MaterialPropertyBlock tailBlock;
    private Color tailBaseColor = Color.white;
    private int tailMode = -1;
    private Renderer[] tailRenderers;
    private int[] tailIndices;
    private MaterialPropertyBlock[] tailBlocks;
    private Color[] tailColors;

    private bool driving;
    private bool aiDriven;
    private int enterFrame = -100;
    private Collider playerCollider;
    private readonly Collider[] overlapBuffer = new Collider[12];
    private readonly RaycastHit[] groundBuffer = new RaycastHit[8];
    private static readonly float[] ExitSideOffsets = { 2.05f, -2.05f, 2.55f, -2.55f };
    private float aiThrottle;
    private float aiSteer;
    private bool aiHandbrake;
    private float throttle;
    private float steerInput;
    private bool handbrake;
    private bool prevHandbrake;

    private float currentSteer;       // -1..1 smoothed steering input
    private float wheelSpin;
    private float yawRateNow;         // degrees per second
    private int currentGear = 1;      // -1 reverse, 0..4 forward gears
    private float shiftTimer;
    private float prevForwardSpeed;
    private float longAccelSmooth;
    private float latAccelNow;
    private bool brakingNow;
    private bool reversingNow;

    // Body movement (applied to the Body child so the wheels stay on the road).
    private float bodyPitch;
    private float bodyRoll;
    private float bodyPitchVel;
    private float bodyRollVel;

    // Public values for HUD, audio and camera (read only).
    public bool Driven => driving;
    /// <summary>True only while the player is at the wheel (not the traffic AI).</summary>
    public bool DrivenByPlayer => driving && !aiDriven;
    /// <summary>True while the light traffic AI is driving this car.</summary>
    public bool DrivenByAI => driving && aiDriven;
    public float LastStateChange { get; private set; } = -10f;
    public VehicleClass Class => vehicleClass;
    public float SpeedKmh { get; private set; }
    public float SpeedRatio { get; private set; }
    public int CurrentGear => currentGear;
    public bool IsDrifting { get; private set; }
    public float EngineLoad { get; private set; }
    public bool Braking => brakingNow;
    public bool Reversing => reversingNow;
    public float Health => health;
    public float MaxHealth => maxHealth;
    public float HealthRatio => maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
    public bool Wrecked => health <= 0f;
    public float LastDamageTime { get; private set; } = -10f;
    private float lastCrashTime = -10f;

    /// <summary>Lowers car health (crashes, police ramming, bullets). Zero health means the car is wrecked.</summary>
    public void ApplyDamage(float amount)
    {
        if (amount <= 0f || health <= 0f) return;
        health = Mathf.Max(0f, health - amount);
        LastDamageTime = Time.time;
        // A car that just reached zero health blows up: pooled explosion effect (no Instantiate in play).
        if (health <= 0f) WorldFxPool.Explosion(transform.position);
    }

    /// <summary>Restores the car to full condition (garage repair, respawn after a bust).</summary>
    public void Repair()
    {
        health = maxHealth;
    }

    // ---------------------------------------------------------------- v0.3.0 paint (garage)

    /// <summary>Paint names for the garage swatches. Index matches PaintColors and SetPaint.</summary>
    public static readonly string[] PaintNames =
    {
        "SUNSET ORANGE", "MIDNIGHT BLACK", "PEARL WHITE", "VICE PINK", "NEON CYAN",
        "ELECTRIC LIME", "ROYAL PURPLE", "GOLD RUSH", "CRIMSON", "OCEAN BLUE"
    };

    /// <summary>sRGB paint colours shown on the garage swatches.</summary>
    public static readonly Color[] PaintColors =
    {
        new Color(1f, 0.31f, 0.165f), new Color(0.09f, 0.10f, 0.125f), new Color(0.93f, 0.94f, 0.96f), new Color(1f, 0.25f, 0.59f), new Color(0.12f, 0.78f, 0.92f),
        new Color(0.55f, 0.92f, 0.27f), new Color(0.47f, 0.25f, 0.82f), new Color(0.92f, 0.73f, 0.25f), new Color(0.78f, 0.125f, 0.17f), new Color(0.12f, 0.35f, 0.78f)
    };

    public int PaintIndex { get; private set; }
    public bool PaintChosen { get; private set; }
    private MaterialPropertyBlock paintBlock;
    private int[] paintIndices;

    private void FindPaintIndices()
    {
        paintIndices = null;
        if (tailRenderer == null) return;
        Material[] mats = tailRenderer.sharedMaterials;
        var list = new System.Collections.Generic.List<int>(2);
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] == null) continue;
            string n = mats[i].name;
            if (n.IndexOf("Car_Body", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (n.IndexOf("Body2", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            list.Add(i);
        }
        paintIndices = list.ToArray();
    }

    /// <summary>Repaints the car body with garage paint index 0..9 (kept in a material property block).</summary>
    public void SetPaint(int index)
    {
        index = Mathf.Clamp(index, 0, PaintColors.Length - 1);
        if (paintIndices == null) FindPaintIndices();
        if (paintIndices == null || paintIndices.Length == 0 || tailRenderer == null) return;
        if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
        paintBlock.Clear();
        paintBlock.SetColor("_BaseColor", PaintColors[index].linear);
        for (int i = 0; i < paintIndices.Length; i++) tailRenderer.SetPropertyBlock(paintBlock, paintIndices[i]);
        PaintIndex = index;
        PaintChosen = true;
    }

    /// <summary>Restores a saved paint choice (used when loading a save).</summary>
    public void RestorePaint(int index)
    {
        SetPaint(index);
    }

    /// <summary>Back to the factory paint.</summary>
    public void ClearPaint()
    {
        PaintChosen = false;
        PaintIndex = 0;
        if (paintIndices == null) FindPaintIndices();
        if (paintIndices != null && tailRenderer != null)
            for (int i = 0; i < paintIndices.Length; i++) tailRenderer.SetPropertyBlock(null, paintIndices[i]);
    }

    /// <summary>Stops the car at once and leaves it parked (used when the player respawns after a bust).</summary>
    public void ForceStop()
    {
        if (driving) ClearDrivingState();
        aiDriven = false;
        throttle = 0f;
        steerInput = 0f;
        aiThrottle = 0f;
        aiSteer = 0f;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!driving || rb == null) return;
        if (Time.time - lastCrashTime < 0.2f) return;
        float impact = collision.relativeVelocity.magnitude;
        if (impact < 6f) return;
        if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.6f) return;   // landing on the road, not a crash
        lastCrashTime = Time.time;
        float dmg = (impact - 6f) * 2.2f;
        if (dmg <= 0.5f) return;
        ApplyDamage(dmg);
        WorldEvents.RaiseCrash(transform.position, impact);
    }

    /// <summary>True when the driver may leave the car. Works while moving or stopped; only the frame the player got in is blocked.</summary>
    public bool CanExitCar => driving && !aiDriven && Time.frameCount > enterFrame;

    /// <summary>Sets the throttle (-1..1), steer (-1..1) and handbrake used while the traffic AI drives.</summary>
    public void SetAIInputs(float newThrottle, float newSteer, bool newHandbrake)
    {
        aiThrottle = Mathf.Clamp(newThrottle, -1f, 1f);
        aiSteer = Mathf.Clamp(newSteer, -1f, 1f);
        aiHandbrake = newHandbrake;
    }

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }

        body = visual != null ? visual.Find("Body") : null;
        if (body == null) body = visual;
        tailRenderer = body != null ? body.GetComponent<Renderer>() : null;
        FindTailLight();

        ApplyProfile(vehicleClass);

        // Hook the chase camera add-on without touching the scene.
        ThirdPersonCamera follow = player != null ? player.followCam : null;
        if (follow == null) follow = FindAnyObjectByType<ThirdPersonCamera>();
        if (follow != null && follow.GetComponent<DrivingCamera>() == null)
            follow.gameObject.AddComponent<DrivingCamera>();

        // v0.3.4: dusk/night headlights (spot lights + additive light cones) and tire FX (skid marks, smoke, sand dust).
        if (GetComponent<VehicleLighting>() == null) gameObject.AddComponent<VehicleLighting>();
        if (GetComponent<TireFx>() == null) gameObject.AddComponent<TireFx>();
    }

    private void FindTailLight()
    {
        if (body == null) return;
        // v0.3.4: tail / brake light materials can sit on the body or on its own child renderers.
        var renderers = new System.Collections.Generic.List<Renderer>();
        var indices = new System.Collections.Generic.List<int>();
        var blocks = new System.Collections.Generic.List<MaterialPropertyBlock>();
        var colours = new System.Collections.Generic.List<Color>();
        foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;
                string n = m.name;
                bool tail = n.IndexOf("Tail", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("RearLight", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Rear_Light", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Brake", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!tail) continue;
                renderers.Add(r);
                indices.Add(i);
                blocks.Add(new MaterialPropertyBlock());
                colours.Add(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.red);
            }
        }
        tailRenderers = renderers.ToArray();
        tailIndices = indices.ToArray();
        tailBlocks = blocks.ToArray();
        tailColors = colours.ToArray();
        tailIndex = tailRenderers.Length > 0 ? 0 : -1;
    }

    /// <summary>Changes the car class at runtime (weight, power, grip, body movement).</summary>
    public void SetVehicleClass(VehicleClass newClass)
    {
        vehicleClass = newClass;
        ApplyProfile(newClass);
    }

    private void ApplyProfile(VehicleClass type)
    {
        profile = VehicleProfile.Get(type);
        maxSpeed = profile.maxSpeed;
        reverseSpeed = profile.reverseSpeed;
        accel = profile.engineAccel;
        reverseAccel = profile.reverseAccel;
        brakeDecel = profile.brakeDecel;
        steerRate = profile.yawRate;
        maxSteer = profile.maxSteer;
        grip = profile.gripRate;
        handbrakeGrip = profile.handbrakeGripRate;
        if (rb != null) rb.mass = profile.mass;
    }

    public void Enter(PlayerController newDriver)
    {
        player = newDriver;
        playerCollider = newDriver != null ? newDriver.GetComponent<Collider>() : null;
        aiDriven = false;
        BeginDriving();
    }

    /// <summary>Hands the car to the light traffic AI. Same physics and handling as the player car.</summary>
    public void StartAI()
    {
        player = null;
        aiDriven = true;
        aiThrottle = 0f;
        aiSteer = 0f;
        aiHandbrake = false;
        BeginDriving();
    }

    /// <summary>Stops the traffic AI and parks the car where it is (kinematic).</summary>
    public void StopAI()
    {
        if (driving) ClearDrivingState();
        aiDriven = false;
        aiThrottle = 0f;
        aiSteer = 0f;
        aiHandbrake = false;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    private void BeginDriving()
    {
        driving = true;
        enterFrame = Time.frameCount;
        LastStateChange = Time.time;
        prevHandbrake = false;
        yawRateNow = 0f;
        shiftTimer = 0f;
        prevForwardSpeed = 0f;
        longAccelSmooth = 0f;
        latAccelNow = 0f;
        brakingNow = false;
        reversingNow = false;
        currentGear = 1;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    private void ClearDrivingState()
    {
        driving = false;
        LastStateChange = Time.time;
        throttle = 0f;
        steerInput = 0f;
        currentSteer = 0f;
        handbrake = false;
        prevHandbrake = false;
        yawRateNow = 0f;
        brakingNow = false;
        reversingNow = false;
        IsDrifting = false;
        EngineLoad = 0f;
        bodyPitch = bodyRoll = 0f;
        bodyPitchVel = bodyRollVel = 0f;
        if (body != null) body.localRotation = Quaternion.identity;
        SetTailMode(0);
        SpeedKmh = 0f;
        SpeedRatio = 0f;
    }

    private void Exit()
    {
        // Stop at once so the car cannot roll on without a driver.
        ClearDrivingState();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        if (player == null) return;
        if (playerCollider == null) playerCollider = player.GetComponent<Collider>();

        // Try one side, then the other, then a little farther out. Each point needs flat ground
        // under it and room for the player capsule (no wall, no other car).
        // v0.3.2: the fallback is the ground under the car itself, never a point above the roof.
        // The old +1.35 m fallback could drop the player from the roof (or from a launched car) and read as flying.
        Vector3 origin = transform.position;
        float fallbackY = GameUtil.GroundY(origin.x, origin.z, origin.y + 1.0f, 3f, 8f);
        if (float.IsNaN(fallbackY) || fallbackY < -50f) fallbackY = origin.y;
        Vector3 stand = new Vector3(origin.x, fallbackY + 0.08f, origin.z);
        bool found = false;
        for (int ring = 0; ring < 3 && !found; ring++)
        {
            float extra = ring * 0.45f;
            for (int i = 0; i < ExitSideOffsets.Length; i++)
            {
                float offset = ExitSideOffsets[i];
                float sign = offset >= 0f ? 1f : -1f;
                Vector3 approx = origin + transform.right * (sign * (Mathf.Abs(offset) + extra));
                if (TryStandPoint(approx, out Vector3 point))
                {
                    stand = point;
                    found = true;
                    break;
                }
            }
        }
        player.ExitCar(stand);
    }

    /// <summary>True when a player can stand near approx: flat ground below and no wall or car inside the capsule.</summary>
    private bool TryStandPoint(Vector3 approx, out Vector3 stand)
    {
        stand = approx;
        Vector3 probe = approx + Vector3.up * 1.7f;
        int groundCount = Physics.RaycastNonAlloc(probe, Vector3.down, groundBuffer, 7f, ~0, QueryTriggerInteraction.Ignore);
        bool gotGround = false;
        Vector3 ground = Vector3.zero;
        float bestDist = float.MaxValue;
        for (int i = 0; i < groundCount; i++)
        {
            RaycastHit h = groundBuffer[i];
            Collider c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (player != null && (c == playerCollider || c.transform.IsChildOf(player.transform))) continue;
            if (h.distance < bestDist)
            {
                bestDist = h.distance;
                ground = h.point;
                gotGround = true;
            }
        }
        if (!gotGround) return false;

        Vector3 p = ground + Vector3.up * 0.1f;
        int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.5f, p + Vector3.up * 1.3f, 0.32f, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == null || c.isTrigger) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (player != null && (c == playerCollider || c.transform.IsChildOf(player.transform))) continue;
            return false;
        }
        stand = p;
        return true;
    }

    private void Update()
    {
        if (!driving) return;

        if (aiDriven)
        {
            // Traffic AI: inputs come from TrafficAI, every other part of the car behaves the same.
            throttle = aiThrottle;
            steerInput = aiSteer;
            handbrake = aiHandbrake;
            UpdateTelemetry();
            UpdateBody(dt: Time.deltaTime);
            UpdateWheels();
            UpdateTailLights();
            return;
        }

        // v0.3.0: the pedals, steering and EXIT are off while the pause menu, phone or garage overlay is open.
        if (!GameFlow.GameplayInput || ShopMenuUI.IsOpen)
        {
            throttle = 0f;
            steerInput = 0f;
            handbrake = false;
            UpdateTelemetry();
            UpdateBody(dt: Time.deltaTime);
            UpdateWheels();
            UpdateTailLights();
            return;
        }

        var kb = Keyboard.current;
        var pad = Gamepad.current;
        throttle = 0f;
        steerInput = 0f;
        handbrake = false;

        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerInput += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerInput -= 1f;
            if (kb.spaceKey.isPressed) handbrake = true;

            // Editor / desktop test keys: switch car class while driving.
            if (kb.digit1Key.wasPressedThisFrame) SetVehicleClass(VehicleClass.Sedan);
            if (kb.digit2Key.wasPressedThisFrame) SetVehicleClass(VehicleClass.Sports);
            if (kb.digit3Key.wasPressedThisFrame) SetVehicleClass(VehicleClass.Heavy);
        }
        if (pad != null)
        {
            throttle += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            steerInput += pad.leftStick.ReadValue().x;
            if (pad.buttonSouth.isPressed) handbrake = true;
        }
        // On-screen touch pedals, handbrake and steering (all zero when the touch UI is hidden).
        if (MobileTouchInput.Throttle > 0f) throttle += MobileTouchInput.Throttle;
        if (MobileTouchInput.Brake > 0f) throttle -= MobileTouchInput.Brake;
        steerInput += MobileTouchInput.Steer;
        if (MobileTouchInput.Handbrake) handbrake = true;
        throttle = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steerInput, -1f, 1f);

        // Leave the car: E / ENTER, gamepad West, the touch EXIT button (PressExit) or any interact press.
        // There is no speed or "slow down" gate: the button always gets the player out.
        bool touchExit = MobileTouchInput.ConsumeExit();
        bool interactPressed = MobileTouchInput.ConsumeInteract();
        bool exitPressed = touchExit || interactPressed
            || (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            || (pad != null && pad.buttonWest.wasPressedThisFrame);
        if (exitPressed && CanExitCar) { Exit(); return; }
        if (!driving) return;

        UpdateTelemetry();
        UpdateBody(dt: Time.deltaTime);
        UpdateWheels();
        UpdateTailLights();
    }

    private void UpdateTelemetry()
    {
        if (rb == null) return;
        Vector3 v = rb.linearVelocity;
        float planarSpeed = Mathf.Sqrt(v.x * v.x + v.z * v.z);
        SpeedKmh = planarSpeed * 3.6f;
        SpeedRatio = Mathf.Clamp01(Mathf.Abs(GetForwardSpeed()) / Mathf.Max(maxSpeed, 0.01f));
        EngineLoad = Mathf.Clamp01(Mathf.Abs(throttle));
        IsDrifting = driving && planarSpeed > 4f && (handbrake || Mathf.Abs(GetLateralSpeed()) > 3f);
    }

    private float GetForwardSpeed()
    {
        if (rb == null) return 0f;
        return Vector3.Dot(rb.linearVelocity, transform.forward);
    }

    private float GetLateralSpeed()
    {
        if (rb == null) return 0f;
        return Vector3.Dot(rb.linearVelocity, transform.right);
    }

    private static float ApplyDeadzone(float value, float deadzone)
    {
        float a = Mathf.Abs(value);
        if (a <= deadzone) return 0f;
        return Mathf.Sign(value) * ((a - deadzone) / (1f - deadzone));
    }

    private void FixedUpdate()
    {
        if (!driving || rb == null || rb.isKinematic) return;

        // A wrecked car has no drive: it rolls to a stop on the handbrake.
        if (Wrecked) { throttle = 0f; steerInput = 0f; handbrake = true; }

        float dt = Time.fixedDeltaTime;
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        Vector3 vel = rb.linearVelocity;
        Vector3 planar = new Vector3(vel.x, 0f, vel.z);

        float fSpeed = Vector3.Dot(planar, fwd);
        float speedAbs = Mathf.Abs(fSpeed);
        float speedRatio = Mathf.Clamp01(speedAbs / Mathf.Max(maxSpeed, 0.01f));
        int dir = fSpeed >= 0f ? 1 : -1;

        // ---- Steering input: small dead zone, responsive, quick self-centre.
        float steerTarget = ApplyDeadzone(steerInput, steerDeadzone);
        float turnToward = Mathf.Abs(steerTarget) < Mathf.Abs(currentSteer) ? profile.steerReturn : profile.steerResponse;
        currentSteer = Mathf.MoveTowards(currentSteer, steerTarget, turnToward * dt);

        // ---- Gearbox: pick gear from speed, brief torque cut on upshift.
        int newGear = -1;
        if (fSpeed >= -0.3f)
        {
            newGear = profile.gearEnds.Length - 1;
            for (int i = 0; i < profile.gearEnds.Length; i++)
            {
                if (speedRatio <= profile.gearEnds[i]) { newGear = i; break; }
            }
        }
        if (newGear != currentGear)
        {
            if (newGear > currentGear && currentGear >= 0) shiftTimer = profile.shiftTime;
            currentGear = newGear;
        }
        if (shiftTimer > 0f) shiftTimer -= dt;

        // ---- Engine, brake and reverse.
        brakingNow = false;
        reversingNow = false;
        float driveAccel = 0f;

        if (throttle > 0.02f)
        {
            if (fSpeed < -0.8f)
            {
                driveAccel = brakeDecel * throttle;   // gas while rolling back: brake first
                brakingNow = true;
            }
            else if (fSpeed < maxSpeed)
            {
                int g = Mathf.Max(0, currentGear);
                float prevEnd = g == 0 ? 0f : profile.gearEnds[g - 1];
                float frac = Mathf.Clamp01((speedRatio - prevEnd) / Mathf.Max(profile.gearEnds[g] - prevEnd, 0.001f));
                float torque = profile.gearTorque[g] * (1f - 0.55f * frac);
                float cut = shiftTimer > 0f ? profile.shiftCut : 1f;
                float topFade = 1f - 0.75f * speedRatio * speedRatio * speedRatio * speedRatio;
                driveAccel = profile.engineAccel * torque * cut * topFade * throttle;
                EngineLoad = throttle;
            }
        }
        else if (throttle < -0.02f)
        {
            float amount = -throttle;
            if (fSpeed > 0.8f)
            {
                driveAccel = -brakeDecel * amount;    // brake
                brakingNow = true;
            }
            else if (fSpeed > -reverseSpeed)
            {
                driveAccel = -profile.reverseAccel * amount;
                reversingNow = true;
            }
        }
        else
        {
            EngineLoad = 0f;
        }

        planar += fwd * driveAccel * dt;

        // Do not let braking overshoot through zero into the other direction.
        float fAfterDrive = Vector3.Dot(planar, fwd);
        if (brakingNow)
        {
            if (fSpeed > 0f && fAfterDrive < 0f) planar -= fwd * fAfterDrive;
            else if (fSpeed < 0f && fAfterDrive > 0f) planar -= fwd * fAfterDrive;
        }

        // ---- Handbrake: slows the car and starts a drift; a small tail kick on entry.
        bool handbrakeDown = handbrake;
        if (handbrakeDown && !prevHandbrake && speedAbs > 6f && Mathf.Abs(currentSteer) > 0.15f)
            yawRateNow += Mathf.Sign(currentSteer) * profile.tailKick * dir;
        prevHandbrake = handbrakeDown;

        if (handbrakeDown)
        {
            float fNow = Vector3.Dot(planar, fwd);
            float fSlow = Mathf.MoveTowards(fNow, 0f, profile.handbrakeDecel * dt);
            planar += fwd * (fSlow - fNow);
        }
        else if (Mathf.Abs(throttle) < 0.05f)
        {
            // Coasting: rolling resistance and engine braking.
            planar *= Mathf.Exp(-profile.rollingDrag * dt);
            planar = Vector3.MoveTowards(planar, Vector3.zero, profile.coastDecel * dt);
        }

        // ---- Tyre grip: remove sideways speed, capped by what the tyres can hold.
        // The cap lets the car slide a little in fast corners and a lot on the handbrake.
        float lateralSpeed = Vector3.Dot(planar, right);
        float latAccel;
        if (handbrakeDown)
            latAccel = Mathf.Clamp(-lateralSpeed * profile.handbrakeGripRate, -profile.handbrakeMaxGrip, profile.handbrakeMaxGrip);
        else
        {
            float gripCap = profile.maxGripAccel * (1f - 0.3f * speedRatio);
            latAccel = Mathf.Clamp(-lateralSpeed * profile.gripRate, -gripCap, gripCap);
        }
        planar += right * latAccel * dt;

        // A slide scrubs a little speed.
        if (Mathf.Abs(lateralSpeed) > 1f)
            planar -= planar * Mathf.Min(0.06f * Mathf.Abs(lateralSpeed) * dt, 0.25f);

        // ---- Speed clamp (top speed forward, reverse limit).
        float newF = Vector3.Dot(planar, fwd);
        if (newF > maxSpeed) planar -= fwd * (newF - maxSpeed);
        if (newF < -reverseSpeed) planar -= fwd * (newF + reverseSpeed);

        // v0.3.2: the car is never launched into the air. A bump, kerb, pier step or palm hit could give the body a
        // large upward velocity (it rose 2.7 m on the beach at speed). Upward speed is capped and the body settles
        // back onto the road under it.
        float groundY = GameUtil.GroundY(rb.position.x, rb.position.z, rb.position.y, 2.0f, 12f);
        float aboveGround = rb.position.y - groundY;
        if (vel.y > 0.2f) vel.y = 0.2f;
        if (aboveGround > 0.45f) vel.y = Mathf.Min(vel.y, -Mathf.Min(6f, (aboveGround - 0.30f) * 4f));

        rb.linearVelocity = new Vector3(planar.x, vel.y, planar.z);

        // ---- Steering: less turn at high speed, more swing while drifting.
        float finalF = Vector3.Dot(planar, fwd);
        float finalAbs = Mathf.Abs(finalF);
        float finalRatio = Mathf.Clamp01(finalAbs / Mathf.Max(maxSpeed, 0.01f));
        float turnDir = finalF >= 0f ? 1f : -1f;

        float speedForTurn = Mathf.Clamp01(finalAbs / 2.2f);
        float highSpeedFactor = Mathf.Lerp(1f, profile.highSpeedSteer, Mathf.Pow(finalRatio, 0.8f));
        float steerScale = handbrakeDown ? 1f + profile.driftYawBoost : 1f;
        float targetYawRate = currentSteer * profile.yawRate * speedForTurn * highSpeedFactor * turnDir * steerScale;
        yawRateNow = Mathf.Lerp(yawRateNow, targetYawRate, 1f - Mathf.Exp(-profile.yawResponse * dt));
        if (Mathf.Abs(yawRateNow) > 0.001f)
            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, yawRateNow * dt, 0f));

        // ---- Body movement targets: dip on brake, squat on gas, lean in turns.
        float longAccel = Mathf.Clamp((finalF - prevForwardSpeed) / Mathf.Max(dt, 0.0001f), -20f, 20f);
        prevForwardSpeed = finalF;
        longAccelSmooth = Mathf.Lerp(longAccelSmooth, longAccel, 1f - Mathf.Exp(-12f * dt));
        latAccelNow = latAccel;

        // ---- Wheel spin.
        wheelSpin += (finalF / Mathf.Max(wheelRadius, 0.05f)) * Mathf.Rad2Deg * dt;
        if (wheelSpin > 360f) wheelSpin -= 360f;
        else if (wheelSpin < -360f) wheelSpin += 360f;
    }

    private void UpdateBody(float dt)
    {
        if (body == null) return;
        float pitchTarget = Mathf.Clamp(-longAccelSmooth * profile.pitchPerAccel, -profile.maxPitch, profile.maxPitch);
        float rollTarget = Mathf.Clamp(latAccelNow * profile.rollPerAccel, -profile.maxRoll, profile.maxRoll);
        bodyPitch = Mathf.SmoothDamp(bodyPitch, pitchTarget, ref bodyPitchVel, 0.11f, 18f, dt);
        bodyRoll = Mathf.SmoothDamp(bodyRoll, rollTarget, ref bodyRollVel, 0.13f, 18f, dt);
        // Positive X pitch = nose down. Positive Z roll = lean left (outward in a right turn).
        body.localRotation = Quaternion.Euler(bodyPitch, 0f, bodyRoll);
    }

    private void UpdateTailLights()
    {
        int mode = brakingNow ? 1 : (reversingNow ? 2 : 0);
        SetTailMode(mode);
    }

    private void SetTailMode(int mode)
    {
        if (tailIndex < 0 || tailRenderers == null || tailRenderers.Length == 0) return;
        if (mode == tailMode) return;
        tailMode = mode;
        for (int k = 0; k < tailRenderers.Length; k++)
        {
            if (tailRenderers[k] == null) continue;
            Color c;
            if (mode == 1) c = tailColors[k] * brakeLightBoost;
            else if (mode == 2) c = new Color(1f, 0.92f, 0.85f, 1f) * reverseLightBoost;
            else c = tailColors[k];
            c.a = 1f;
            tailBlocks[k].SetColor("_EmissionColor", c);
            tailRenderers[k].SetPropertyBlock(tailBlocks[k], tailIndices[k]);
        }
    }

    private void UpdateWheels()
    {
        float speedRatio = SpeedRatio;
        float visualSteer = currentSteer * maxSteer * Mathf.Lerp(1f, 0.55f, speedRatio);
        if (frontWheels != null)
        {
            for (int i = 0; i < frontWheels.Length; i++)
            {
                if (frontWheels[i] != null)
                    frontWheels[i].localRotation = Quaternion.Euler(0f, visualSteer, 0f) * Quaternion.Euler(wheelSpin, 0f, 0f);
            }
        }
        if (rearWheels != null)
        {
            for (int i = 0; i < rearWheels.Length; i++)
            {
                if (rearWheels[i] != null)
                    rearWheels[i].localRotation = Quaternion.Euler(wheelSpin, 0f, 0f);
            }
        }
    }
}
