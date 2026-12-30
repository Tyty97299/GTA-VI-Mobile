using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Third-person character: walk, run, jump, enter the sports car or carjack any traffic car.</summary>
public class PlayerController : MonoBehaviour
{
    public CarController car;
    public Transform cameraTransform;
    public ThirdPersonCamera followCam;
    public Transform model;
    public Transform torso, armL, armR, legL, legR;
    /// <summary>v0.3.4: rigged humanoid animator replacement for the old limb-swing parts (null = old parts).</summary>
    public PlayerRig rig;

    public float walkSpeed = 4.2f;
    public float runSpeed = 8.2f;
    public float jumpSpeed = 6.8f;
    public float gravity = -20f;
    public float enterRange = 3.8f;

    [Header("Health")]
    public float maxHealth = 100f;
    [Header("Armor")]
    public float maxArmor = 100f;

    private CharacterController cc;
    private float verticalVel;
    private float phase;
    private float animBlend;
    private bool inCar;
    private Vector3 facing = Vector3.forward;
    private float aimKick;
    private Vector3 lastPos;
    private int groundedFrame = -100;   // frames right after a teleport count as grounded (no fall/land pop)

    // The car the player started with (the scene sports car); kept so it can always be re-entered.
    private CarController ownedCar;
    private CarController nearestCar;
    private EnterableCar nearestEnterable;

    /// <summary>Aim pose hook used by WeaponSystem: raise the arms and face the aim point.</summary>
    [System.NonSerialized] public bool aimPose;
    [System.NonSerialized] public Vector3 aimPosePoint;

    public bool InCar => inCar;
    public float Health { get; private set; }
    public float MaxHealth => maxHealth;
    public float HealthRatio => maxHealth > 0f ? Mathf.Clamp01(Health / maxHealth) : 0f;
    /// <summary>Body armor from 0 to MaxArmor. It soaks up 70% of incoming damage until it breaks.</summary>
    public float Armor { get; private set; }
    public float MaxArmor => maxArmor;
    public float ArmorRatio => maxArmor > 0f ? Mathf.Clamp01(Armor / maxArmor) : 0f;
    public bool IsDead => Health <= 0f;
    public float LastDamageTime { get; private set; } = -10f;
    /// <summary>Planar speed on foot in metres per second (0 while driving).</summary>
    public float CurrentSpeed { get; private set; }
    /// <summary>On foot and almost still: the police can make an arrest.</summary>
    public bool IsOnFootStill => !inCar && CurrentSpeed < 1.3f;
    public CarController OwnedCar => ownedCar;

    /// <summary>The car within reach right now (owned car or any traffic car), or null.</summary>
    public CarController NearestCar => nearestCar;

    /// <summary>The enterable traffic car within reach, or null when the nearest car is the owned one.</summary>
    public EnterableCar NearestEnterable => nearestEnterable;

    /// <summary>True when the nearest car still has a driver that will leave if the player takes the wheel.</summary>
    public bool NearDriverCar => nearestCar != null && nearestEnterable != null && nearestEnterable.HasDriver;

    /// <summary>True when a car is close enough to enter or carjack (same rule as the E / ENTER key).</summary>
    public bool CanEnterCar => nearestCar != null && Time.time - nearestCar.LastStateChange > 0.3f;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        ownedCar = car;
        Health = maxHealth;
        lastPos = transform.position;
    }

    private void FindNearestCar()
    {
        float best = enterRange;
        CarController bestCar = null;
        EnterableCar bestEc = null;

        if (ownedCar != null && !ownedCar.DrivenByPlayer && !ownedCar.Wrecked)
        {
            float d = Vector3.Distance(transform.position, ownedCar.transform.position);
            if (d < best) { best = d; bestCar = ownedCar; bestEc = null; }
        }

        var all = EnterableCar.All;
        for (int i = 0; i < all.Count; i++)
        {
            EnterableCar ec = all[i];
            if (ec == null || ec.car == null || ec.car.DrivenByPlayer || ec.car.Wrecked) continue;
            float d = Vector3.Distance(transform.position, ec.transform.position);
            if (d < best) { best = d; bestCar = ec.car; bestEc = ec; }
        }

        nearestCar = bestCar;
        nearestEnterable = bestEc;
    }

    private void Update()
    {
        if (inCar)
        {
            // Keep the player transform on the car while driving, so every system that reads
            // player.transform.position (traffic, peds, police, markers) follows the car on the big map.
            if (car != null) transform.position = car.transform.position;
            nearestCar = null;
            nearestEnterable = null;
            CurrentSpeed = 0f;
            lastPos = transform.position;
            return;
        }

        FindNearestCar();

        var kb = Keyboard.current;
        var pad = Gamepad.current;

        // v0.3.0: no movement, jump or interact while the start menu, pause menu, phone or garage overlay is open.
        bool allowInput = GameFlow.GameplayInput && !ShopMenuUI.IsOpen;
        Vector2 move = Vector2.zero;
        if (allowInput)
        {
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
            }
            if (pad != null)
            {
                Vector2 ls = pad.leftStick.ReadValue();
                if (ls.sqrMagnitude > 0.04f) move += ls;
            }
            move += MobileTouchInput.Move;
        }
        move = Vector2.ClampMagnitude(move, 1f);

        bool run = allowInput && ((kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) || (pad != null && pad.leftShoulder.isPressed) || MobileTouchInput.Run);
        bool jump = allowInput && ((kb != null && kb.spaceKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame) || MobileTouchInput.ConsumeJump());

        float camYaw = cameraTransform != null ? cameraTransform.eulerAngles.y : 0f;
        Vector3 dir = Quaternion.Euler(0f, camYaw, 0f) * new Vector3(move.x, 0f, move.y);
        // v0.3.6: move along a unit direction scaled by the stick amount. The old code used the
        // unnormalised dir, so a partial stick scaled the speed twice and the feet slid.
        Vector3 moveDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.zero;
        float targetSpeed = move.magnitude * (run && !aimPose ? runSpeed : walkSpeed);
        if (moveDir.sqrMagnitude > 0.0001f) facing = moveDir;
        if (aimPose)
        {
            targetSpeed *= 0.65f;
            Vector3 toAim = aimPosePoint - transform.position;
            toAim.y = 0f;
            if (toAim.sqrMagnitude > 0.01f) facing = toAim.normalized;
        }
        if (aimKick > 0f) aimKick = Mathf.MoveTowards(aimKick, 0f, 8f * Time.deltaTime);

        // v0.3.6: a jump starts from the ground. Keep the rig "grounded" on the jump frame so the
        // Jump trigger takes JumpStart (the FreeFall transition is listed first and would skip it,
        // leaving the trigger queued for a second jump after landing). Air presses do not queue a jump.
        bool teleported = Time.frameCount - groundedFrame <= 4;
        bool wasGrounded = cc.isGrounded || teleported;
        bool jumpedNow = jump && wasGrounded;
        if (wasGrounded)
        {
            verticalVel = -2f;
            if (jumpedNow) verticalVel = jumpSpeed;
        }
        else
        {
            verticalVel += gravity * Time.deltaTime;
        }

        cc.Move((moveDir * targetSpeed + Vector3.up * verticalVel) * Time.deltaTime);

        // v0.3.2 safety net: if the capsule ever ends up high above the ground below it (a physics push or a bad
        // exit point), put it back on that ground instead of letting it float or fly.
        if (!cc.isGrounded && transform.position.y > 0.6f)
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out RaycastHit floorHit, 300f, ~0, QueryTriggerInteraction.Ignore))
            {
                Collider fc = floorHit.collider;
                if (fc != null && !fc.isTrigger && !fc.transform.IsChildOf(transform) && transform.position.y - floorHit.point.y > 4.0f)
                {
                    cc.enabled = false;
                    transform.position = new Vector3(transform.position.x, floorHit.point.y + 0.08f, transform.position.z);
                    cc.enabled = true;
                    verticalVel = 0f;
                }
            }
        }

        if (model != null && facing.sqrMagnitude > 0.001f)
        {
            // The character mesh faces Unity +Z.
            model.localRotation = Quaternion.Slerp(model.localRotation, Quaternion.LookRotation(facing, Vector3.up), 12f * Time.deltaTime);
        }

        if (rig != null)
        {
            // v0.3.6: pass the real planar speed so the rig matches the clip stride (no foot sliding),
            // and forward the aim flag every frame (SetAim was never reached through AnimateLimbs).
            rig.SetAim(aimPose, aimPose ? aimPosePoint : Vector3.zero);
            rig.SetMotion(move.magnitude, run && !aimPose, cc.isGrounded || teleported || jumpedNow, jumpedNow, targetSpeed);
        }
        else AnimateLimbs(move.magnitude, run);

        bool interact = allowInput && ((kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || (pad != null && pad.buttonWest.wasPressedThisFrame) || MobileTouchInput.ConsumeInteract());
        if (interact)
        {
            if (ShopSystem.Instance != null && ShopSystem.Instance.TryInteract(this)) { }
            else if (CanEnterCar && nearestCar != null) EnterCar(nearestCar);
            else if (WorldMarkers.Instance != null && WorldMarkers.Instance.TryInteract(this)) { }
            else if (MissionSystem.Instance != null) MissionSystem.Instance.TryInteract(this);
        }

        float dt = Time.deltaTime;
        if (dt > 0.0001f) CurrentSpeed = GameUtil.FlatDist(transform.position, lastPos) / dt;
        lastPos = transform.position;
    }

    private void AnimateLimbs(float movingAmount, bool running)
    {
        float target = movingAmount > 0.05f ? (running ? 1.7f : 1f) : 0f;
        animBlend = Mathf.Lerp(animBlend, target, 8f * Time.deltaTime);
        phase += Time.deltaTime * (6.5f + animBlend * 5f) * Mathf.Max(movingAmount, 0.001f);
        float swing = Mathf.Sin(phase) * 34f * animBlend;
        float air = cc.isGrounded ? 0f : 1f;
        float tuck = Mathf.Sin(Time.time * 2f) * 1.5f;

        if (legL != null) legL.localRotation = Quaternion.Euler(swing + air * 14f, 0f, 0f);
        if (legR != null) legR.localRotation = Quaternion.Euler(-swing - air * 14f, 0f, 0f);
        if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.8f - air * 24f, 0f, 0f);
        if (armR != null) armR.localRotation = Quaternion.Euler(swing * 0.8f - air * 24f, 0f, 0f);
        if (aimPose)
        {
            float lift = 10f * aimKick;
            if (armR != null) armR.localRotation = Quaternion.Euler(-80f - lift, 0f, 0f);
            if (armL != null) armL.localRotation = Quaternion.Euler(-66f - lift * 0.6f, 24f, 26f);
        }
        if (torso != null) torso.localPosition = new Vector3(0f, 0.94f + Mathf.Abs(Mathf.Sin(phase)) * 0.025f * animBlend + tuck * 0.002f, 0f);
    }

    /// <summary>Small arm kick on a shot (called by WeaponSystem).</summary>
    public void KickAim() { aimKick = 1f; }

    /// <summary>Lowers player health (police bullets, angry pedestrians). Body armor soaks up 70% first.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f || Health <= 0f) return;
        if (Armor > 0f)
        {
            float absorbed = Mathf.Min(Armor, amount * 0.7f);
            Armor -= absorbed;
            amount -= absorbed;
            if (Armor < 0.01f) Armor = 0f;
        }
        Health = Mathf.Max(0f, Health - amount);
        LastDamageTime = Time.time;
    }

    /// <summary>Adds or removes body armor (clamped to 0..MaxArmor).</summary>
    public void AddArmor(float amount)
    {
        Armor = Mathf.Clamp(Armor + amount, 0f, maxArmor);
    }

    public void ClearArmor()
    {
        Armor = 0f;
    }

    /// <summary>Restores health up to the maximum (food, drinks, bed).</summary>
    public void Heal(float amount)
    {
        if (amount <= 0f || Health <= 0f) return;
        Health = Mathf.Min(maxHealth, Health + amount);
    }

    /// <summary>Restores full health (clinic, respawn).</summary>
    public void HealFull()
    {
        Health = maxHealth;
    }

    /// <summary>Enters the current car (kept for existing callers).</summary>
    public void EnterCar()
    {
        EnterCar(car);
    }

    /// <summary>Enters any car: the scene sports car or a traffic car (carjack).</summary>
    public void EnterCar(CarController target)
    {
        if (target == null) return;
        bool stolenCar = target != ownedCar;
        bool firstSteal = stolenCar && !target.stolen;

        car = target;
        inCar = true;
        nearestCar = null;
        nearestEnterable = null;
        if (cc != null) cc.enabled = false;
        // v0.3.6: put the animator back to idle before hiding the model, so a jump or fall state never sticks.
        if (rig != null) { rig.SetAim(false); rig.ResetMotion(); }
        if (model != null) model.gameObject.SetActive(false);

        // Taking a traffic car: the AI driver stops and the driver leaves and flees.
        EnterableCar ec = target.GetComponent<EnterableCar>();
        bool hadDriver = ec != null && ec.HasDriver;
        if (ec != null) ec.OnPlayerEnter();

        target.Enter(this);
        if (followCam != null) followCam.SetTarget(target.transform, 8.8f, 1.9f);

        if (firstSteal)
        {
            target.stolen = true;
            if (WantedSystem.Instance != null)
                WantedSystem.Instance.ReportCrime(hadDriver ? CrimeType.Carjack : CrimeType.CarTheft, target.transform.position, true);
            WorldEvents.RaiseCarjack(target.transform.position, true);
        }
    }

    public void ExitCar(Vector3 worldPos)
    {
        bool wasInCar = inCar;
        // v0.3.2: never start the player above the local ground (a high exit point looked like being launched).
        float groundBelow = worldPos.y;
        if (Physics.Raycast(worldPos + Vector3.up * 0.6f, Vector3.down, out RaycastHit gh, 40f, ~0, QueryTriggerInteraction.Ignore))
        {
            Collider hc = gh.collider;
            if (hc != null && !hc.isTrigger && !hc.transform.IsChildOf(transform))
                groundBelow = gh.point.y;
        }
        if (worldPos.y - groundBelow > 1.0f) worldPos = new Vector3(worldPos.x, groundBelow + 0.08f, worldPos.z);
        if (cc != null) cc.enabled = false;
        transform.position = worldPos;
        if (cc != null) cc.enabled = true;
        groundedFrame = Time.frameCount;
        if (model != null) model.gameObject.SetActive(true);
        // v0.3.6: start clean in idle on exit (no leftover landing or jump state).
        if (rig != null) rig.ResetMotion();
        inCar = false;
        verticalVel = 0f;
        aimPose = false;
        nearestCar = null;
        nearestEnterable = null;
        lastPos = transform.position;
        CurrentSpeed = 0f;
        if (wasInCar) car = ownedCar;
        if (followCam != null)
        {
            followCam.SetTarget(transform, 5.4f, 1.5f);
            followCam.SnapNow();
        }
    }

    /// <summary>Puts the player back on foot at a safe spot, out of any car, with the camera snapped behind.</summary>
    public void ResetToSafeSpot(Vector3 pos)
    {
        if (inCar)
        {
            CarController current = car;
            if (current != null) current.ForceStop();
            inCar = false;
            if (cc != null) cc.enabled = true;
            if (model != null) model.gameObject.SetActive(true);
            if (rig != null) rig.ResetMotion();
            car = ownedCar;
            if (followCam != null) followCam.SetTarget(transform, 5.4f, 1.5f);
        }
        if (ownedCar != null)
        {
            ownedCar.stolen = false;
            ownedCar.Repair();
        }
        float groundY = GameUtil.GroundY(pos.x, pos.z, pos.y - 0.1f, 2.5f, 8f);
        if (cc != null) cc.enabled = false;
        transform.position = new Vector3(pos.x, groundY + 0.08f, pos.z);
        if (cc != null) cc.enabled = true;
        groundedFrame = Time.frameCount;
        if (rig != null && !inCar) rig.ResetMotion();
        verticalVel = 0f;
        aimPose = false;
        nearestCar = null;
        nearestEnterable = null;
        CurrentSpeed = 0f;
        lastPos = transform.position;
        if (followCam != null)
        {
            followCam.SetTarget(transform, 5.4f, 1.5f);
            followCam.SnapNow();
        }
    }

    private void OnGUI()
    {
        if (inCar) return;
        if (MobileTouchInput.Active) return;
        if (!GameFlow.Playing || GameFlow.OverlayOpen || ShopMenuUI.IsOpen) return;
        if (ShopSystem.Instance != null && ShopSystem.Instance.CurrentPrompt.Length > 0)
        {
            GUI.Label(new Rect(20, Screen.height - 46, 760, 26), ShopSystem.Instance.CurrentPrompt);
            return;
        }
        if (WorldMarkers.Instance != null && WorldMarkers.Instance.CurrentPrompt.Length > 0)
        {
            GUI.Label(new Rect(20, Screen.height - 46, 760, 26), WorldMarkers.Instance.CurrentPrompt);
            return;
        }
        if (MissionSystem.Instance != null && MissionSystem.Instance.CurrentPrompt.Length > 0)
        {
            GUI.Label(new Rect(20, Screen.height - 46, 760, 26), MissionSystem.Instance.CurrentPrompt);
            return;
        }
        if (nearestCar != null)
        {
            if (NearDriverCar) GUI.Label(new Rect(20, Screen.height - 46, 520, 26), "Press E / ENTER to jack the traffic car");
            else GUI.Label(new Rect(20, Screen.height - 46, 420, 26), "Press E / ENTER to drive this car");
        }
        else
        {
            GUI.Label(new Rect(20, Screen.height - 46, 760, 26), "WASD move  |  Shift run  |  Space jump  |  Mouse look  |  E / ENTER use doors, shops, beds and cars  |  F2 touch UI to shoot");
        }
    }
}
