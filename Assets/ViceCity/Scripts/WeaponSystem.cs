using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// On-foot shooting: pistol and rifle, auto-aim lock near the screen centre (or tap FIRE to snap and shoot),
/// hitscan bullets, recoil, short spread, reload, pooled tracers, muzzle flash and impact effects.
/// Touch input comes from MobileTouchInput; keyboard fallback (RMB aim, F fire, R reload, Q switch, 1/2)
/// only works while the touch UI is shown on foot.
/// </summary>
[DisallowMultipleComponent]
public class WeaponSystem : MonoBehaviour
{
    private class WeaponDef
    {
        public string name;
        public int magSize;
        public float damage;
        public float fireInterval;
        public float reloadTime;
        public float spreadDeg;
        public float bloomPerShot;
        public float maxBloom;
        public float range;
        public float aimRange;
        public float aimMaxAngle;
        public float recoilPitch;
        public float recoilYaw;
        public int pellets;
        public int price;
        public string desc;
    }

    private static readonly WeaponDef[] Weapons =
    {
        new WeaponDef
        {
            name = "PISTOL", desc = "Reliable sidearm. 12 rounds", price = 0, pellets = 1,
            magSize = 12, damage = 28f, fireInterval = 0.22f, reloadTime = 1.1f,
            spreadDeg = 0.55f, bloomPerShot = 0.45f, maxBloom = 2.4f, range = 55f,
            aimRange = 30f, aimMaxAngle = 32f, recoilPitch = 1.5f, recoilYaw = 0.5f
        },
        new WeaponDef
        {
            name = "RIFLE", desc = "Automatic rifle. 30 rounds, long range", price = 600, pellets = 1,
            magSize = 30, damage = 16f, fireInterval = 0.11f, reloadTime = 1.8f,
            spreadDeg = 0.75f, bloomPerShot = 0.30f, maxBloom = 2.6f, range = 85f,
            aimRange = 46f, aimMaxAngle = 26f, recoilPitch = 0.75f, recoilYaw = 0.4f
        },
        new WeaponDef
        {
            name = "SMG", desc = "Very fast fire. 36 rounds", price = 450, pellets = 1,
            magSize = 36, damage = 20f, fireInterval = 0.075f, reloadTime = 1.5f,
            spreadDeg = 1.1f, bloomPerShot = 0.26f, maxBloom = 3.2f, range = 55f,
            aimRange = 32f, aimMaxAngle = 30f, recoilPitch = 0.55f, recoilYaw = 0.6f
        },
        new WeaponDef
        {
            name = "SHOTGUN", desc = "7 pellets per shot. Close range", price = 750, pellets = 7,
            magSize = 6, damage = 15f, fireInterval = 0.85f, reloadTime = 2.0f,
            spreadDeg = 5.5f, bloomPerShot = 0.4f, maxBloom = 2.0f, range = 30f,
            aimRange = 24f, aimMaxAngle = 34f, recoilPitch = 3.0f, recoilYaw = 0.9f
        }
    };

    public const string OwnedKey = "gtavi.weapons";
    public static WeaponSystem Instance { get; private set; }

    public static int WeaponCount => Weapons.Length;
    public static string WeaponName(int index) { return index >= 0 && index < Weapons.Length ? Weapons[index].name : ""; }
    public static string WeaponDesc(int index) { return index >= 0 && index < Weapons.Length ? Weapons[index].desc : ""; }
    public static int WeaponPrice(int index) { return index >= 0 && index < Weapons.Length ? Weapons[index].price : 0; }

    // ---- public read-only values for a later HUD and sound
    /// <summary>0 = pistol, 1 = rifle, 2 = SMG, 3 = shotgun.</summary>
    public int CurrentWeaponIndex => current;
    public string CurrentWeaponName => Weapons[current].name;
    public int CurrentAmmo => ammo[current];
    public int MagazineSize => Weapons[current].magSize;
    public bool IsAiming => aiming;
    /// <summary>True while a shot was fired in the last 0.12 s.</summary>
    public bool IsShooting => Time.time - lastShotTime < 0.12f;
    public bool IsReloading => reloading;
    public bool HasAimTarget => lockedTarget != null && lockedTarget.IsAlive;
    public TargetDummy AimTarget => lockedTarget;
    public bool IsHitConfirmed => Time.time - lastHitTime < 0.12f;
    /// <summary>Goes up by one for every shot. A sound script can watch it for gunfire.</summary>
    public int ShotsFired => shotsFired;
    /// <summary>Goes up by one for every reload that starts.</summary>
    public int ReloadsStarted => reloadsStarted;
    /// <summary>Goes up by one for every weapon switch.</summary>
    public int WeaponSwitches => weaponSwitches;

    [System.NonSerialized] public PlayerController player;

    private Transform cameraTransform;
    private ThirdPersonCamera followCam;
    private Collider playerCollider;

    private readonly int[] ammo = new int[Weapons.Length];
    private readonly bool[] owned = new bool[Weapons.Length];
    private int current;

    private TargetDummy lockedTarget;
    private bool aiming;
    private bool reloading;
    private float reloadTimer;
    private float nextFireTime;
    private float lastShotTime = -10f;
    private float lastHitTime = -10f;
    private float bloom;
    private int shotsFired;
    private int reloadsStarted;
    private int weaponSwitches;

    private bool prevReloadHeld;
    private bool prevSwitchHeld;
    private bool poseActive;

    // Hit buffer shared by all ray casts (no allocation).
    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    // ---- pooled tracers
    private const int TracerCount = 12;
    private const float TracerLife = 0.07f;
    private LineRenderer[] tracers;
    private float[] tracerTimers;
    private int tracerHead;

    // ---- pooled particles (one system each, manual Emit)
    private ParticleSystem muzzlePs;
    private ParticleSystem dustPs;
    private ParticleSystem sparkPs;
    private ParticleSystem.EmitParams emit;

    // ---- held weapon models
    private Transform[] muzzlePoints;
    private Transform[] gunRoots;

    private void Awake()
    {
        Instance = this;
        player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            cameraTransform = player.cameraTransform;
            followCam = player.followCam;
            playerCollider = player.GetComponent<Collider>();
        }

        for (int i = 0; i < Weapons.Length; i++) ammo[i] = Weapons[i].magSize;
        current = 0;
        LoadOwned();

        BuildEffects();
        BuildGuns();
        RefreshGunVisibility();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        UpdateTracers(dt);
        if (player == null) return;
        if (cameraTransform == null) cameraTransform = player.cameraTransform;
        if (followCam == null) followCam = player.followCam;

        // No shooting in a car, and no shooting while the touch menu is off, the game is paused, or a full-screen overlay is open.
        bool canUse = !player.InCar && MobileTouchInput.Active && !ShopMenuUI.IsOpen && GameFlow.GameplayInput;
        if (!canUse)
        {
            if (poseActive || aiming || reloading || lockedTarget != null) ClearCombat();
            prevReloadHeld = false;
            prevSwitchHeld = false;
            return;
        }

        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool aimHeld = MobileTouchInput.Aim || (mouse != null && mouse.rightButton.isPressed);
        bool fireHeld = MobileTouchInput.Fire || (kb != null && kb.fKey.isPressed);
        bool reloadHeld = MobileTouchInput.Reload;
        bool switchHeld = MobileTouchInput.SwitchWeapon;

        bool reloadTap = (reloadHeld && !prevReloadHeld) || (kb != null && kb.rKey.wasPressedThisFrame);
        bool switchTap = (switchHeld && !prevSwitchHeld) || (kb != null && kb.qKey.wasPressedThisFrame);
        prevReloadHeld = reloadHeld;
        prevSwitchHeld = switchHeld;

        if (kb != null && kb.digit1Key.wasPressedThisFrame) SwitchTo(0);
        else if (kb != null && kb.digit2Key.wasPressedThisFrame) SwitchTo(1);
        else if (kb != null && kb.digit3Key.wasPressedThisFrame) SwitchTo(2);
        else if (kb != null && kb.digit4Key.wasPressedThisFrame) SwitchTo(3);
        else if (switchTap) SwitchToNextOwned();

        WeaponDef w = Weapons[current];

        if (reloadTap) StartReload();
        if (reloading)
        {
            reloadTimer -= dt;
            if (reloadTimer <= 0f)
            {
                reloading = false;
                ammo[current] = w.magSize;
                nextFireTime = Time.time + 0.12f;
            }
        }

        // Aim lock: nearest-to-screen-centre target in front of the camera, within range.
        aiming = aimHeld;
        if (aimHeld || fireHeld)
            lockedTarget = FindBestTarget(w.aimRange, w.aimMaxAngle);
        else if (Time.time - lastShotTime > 0.4f || (lockedTarget != null && !lockedTarget.IsAlive))
            lockedTarget = null;

        // Fire (tap-to-shoot: a short press fires one shot with snap aim; hold repeats at the fire rate).
        if (fireHeld && !reloading && Time.time >= nextFireTime)
        {
            if (ammo[current] > 0)
            {
                bool locked = lockedTarget != null && lockedTarget.IsAlive;
                Vector3 aimPoint = locked ? lockedTarget.AimPoint : Vector3.zero;
                FireShot(w, aimPoint, locked);
                ammo[current]--;
                lastShotTime = Time.time;
                nextFireTime = Time.time + w.fireInterval;
                shotsFired++;
                bloom = Mathf.Min(bloom + w.bloomPerShot, w.maxBloom);
                if (ammo[current] <= 0) StartReload();
            }
            else
            {
                StartReload();
            }
        }
        bloom = Mathf.Max(0f, bloom - (2.2f + bloom * 2.2f) * dt);

        // Aim pose: raise the arms and face the target while aiming or just after a shot.
        bool pose = aimHeld || fireHeld || (Time.time - lastShotTime < 0.45f);
        if (pose)
        {
            Vector3 camFwd = cameraTransform != null ? cameraTransform.forward : player.transform.forward;
            Vector3 point = (lockedTarget != null && lockedTarget.IsAlive)
                ? lockedTarget.AimPoint
                : (cameraTransform != null ? cameraTransform.position : player.transform.position + Vector3.up * 1.5f) + camFwd * 20f;
            player.aimPose = true;
            player.aimPosePoint = point;
        }
        else if (poseActive)
        {
            player.aimPose = false;
        }
        poseActive = pose;

        if (followCam != null)
        {
            if (lockedTarget != null && lockedTarget.IsAlive && (aimHeld || fireHeld))
                followCam.SetAimPoint(lockedTarget.AimPoint);
            else
                followCam.ClearAimPoint();
        }
    }

    // ---------------------------------------------------------------- control helpers

    public bool IsOwned(int index) { return index >= 0 && index < owned.Length && owned[index]; }

    /// <summary>Gives the weapon (after a purchase) and switches to it.</summary>
    public void OwnWeapon(int index)
    {
        if (index < 0 || index >= Weapons.Length) return;
        owned[index] = true;
        SaveOwned();
        SwitchTo(index);
    }

    private void LoadOwned()
    {
        int mask = PlayerPrefs.GetInt(OwnedKey, 1);
        for (int i = 0; i < owned.Length; i++) owned[i] = i == 0 || ((mask >> i) & 1) == 1;
        if (!owned[current]) current = 0;
    }

    private void SaveOwned()
    {
        int mask = 0;
        for (int i = 0; i < owned.Length; i++) if (owned[i]) mask |= 1 << i;
        PlayerPrefs.SetInt(OwnedKey, mask);
        PlayerPrefs.Save();
    }

    /// <summary>Test helper: back to the starting pistol only.</summary>
    public void ResetOwnedWeapons()
    {
        for (int i = 0; i < owned.Length; i++) { owned[i] = i == 0; ammo[i] = Weapons[i].magSize; }
        SaveOwned();
        current = 0;
        reloading = false;
        RefreshGunVisibility();
    }

    // ---------------------------------------------------------------- v0.3.0 save support

    /// <summary>Bit mask of the owned weapons (bit 0 = pistol).</summary>
    public int OwnedMask
    {
        get
        {
            int mask = 0;
            for (int i = 0; i < owned.Length; i++) if (owned[i]) mask |= 1 << i;
            return mask;
        }
    }

    /// <summary>Applies a saved weapon mask and current weapon, then saves them to PlayerPrefs.</summary>
    public void ApplyOwnedMask(int mask, int currentIndex)
    {
        for (int i = 0; i < owned.Length; i++)
        {
            owned[i] = i == 0 || ((mask >> i) & 1) == 1;
            ammo[i] = Weapons[i].magSize;
        }
        SaveOwned();
        PlayerPrefs.Save();
        current = Mathf.Clamp(currentIndex, 0, Weapons.Length - 1);
        if (!owned[current]) current = 0;
        reloading = false;
        lockedTarget = null;
        RefreshGunVisibility();
    }

    /// <summary>Switches to a gun the player owns. Returns false when it is not owned.</summary>
    public bool SwitchTo(int index)
    {
        if (index < 0 || index >= Weapons.Length || !owned[index]) return false;
        if (index == current) return true;
        current = index;
        reloading = false;
        reloadTimer = 0f;
        lockedTarget = null;
        bloom = 0f;
        nextFireTime = Time.time + 0.2f;
        weaponSwitches++;
        RefreshGunVisibility();
        return true;
    }

    /// <summary>Q / SWITCH button: cycles only through the guns the player owns.</summary>
    public void SwitchToNextOwned()
    {
        for (int step = 1; step < Weapons.Length; step++)
        {
            int idx = (current + step) % Weapons.Length;
            if (owned[idx]) { SwitchTo(idx); return; }
        }
    }

    private void StartReload()
    {
        WeaponDef w = Weapons[current];
        if (reloading || ammo[current] >= w.magSize) return;
        reloading = true;
        reloadTimer = w.reloadTime;
        reloadsStarted++;
    }

    private void ClearCombat()
    {
        aiming = false;
        reloading = false;
        reloadTimer = 0f;
        lockedTarget = null;
        bloom = 0f;
        poseActive = false;
        if (player != null) player.aimPose = false;
        if (followCam != null) followCam.ClearAimPoint();
    }

    private void RefreshGunVisibility()
    {
        if (gunRoots == null) return;
        for (int i = 0; i < gunRoots.Length; i++)
            if (gunRoots[i] != null) gunRoots[i].gameObject.SetActive(i == current);
    }

    // ---------------------------------------------------------------- auto-aim

    private TargetDummy FindBestTarget(float maxRange, float maxAngle)
    {
        Vector3 eye = player.transform.position + Vector3.up * 1.5f;
        Vector3 camPos = cameraTransform != null ? cameraTransform.position : eye;
        Vector3 camFwd = cameraTransform != null ? cameraTransform.forward : player.transform.forward;

        var list = TargetDummy.All;
        TargetDummy best = null;
        float bestScore = float.MaxValue;

        for (int i = 0; i < list.Count; i++)
        {
            TargetDummy d = list[i];
            if (d == null || !d.IsAlive) continue;

            Vector3 p = d.AimPoint;
            Vector3 fromPlayer = p - eye;
            float dist = fromPlayer.magnitude;
            if (dist > maxRange || dist < 0.4f) continue;

            Vector3 toTarget = p - camPos;
            float camDist = toTarget.magnitude;
            if (camDist < 0.05f) continue;
            float dot = Vector3.Dot(camFwd, toTarget) / camDist;
            if (dot <= 0.2f) continue; // behind the camera / player
            if (Vector3.Dot(camFwd, fromPlayer) <= 0f) continue;

            float angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;
            if (angle > maxAngle) continue;

            // Must be visible from the player's eye.
            if (Physics.Linecast(eye, p, out RaycastHit wall, ~0, QueryTriggerInteraction.Ignore))
            {
                if (wall.collider != d.BodyCollider) continue;
            }

            float score = angle + dist * 0.15f;
            if (score < bestScore)
            {
                bestScore = score;
                best = d;
            }
        }
        return best;
    }

    /// <summary>Ray from the camera centre (crosshair) that skips the player's own collider.</summary>
    private bool CameraCentreAimPoint(Vector3 origin, Vector3 direction, float range, out Vector3 point)
    {
        point = origin + direction * range;
        float best = range;
        bool found = false;
        int count = Physics.RaycastNonAlloc(origin, direction, hitBuffer, range, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hitBuffer[i];
            Collider c = h.collider;
            if (c == null || c.isTrigger) continue;
            if (c == playerCollider || (player != null && c.transform.IsChildOf(player.transform))) continue;
            if (h.distance < best)
            {
                best = h.distance;
                point = h.point;
                found = true;
            }
        }
        return found;
    }

    // ---------------------------------------------------------------- firing

    private void FireShot(WeaponDef w, Vector3 targetPoint, bool locked)
    {
        Vector3 camFwd = cameraTransform != null ? cameraTransform.forward : player.transform.forward;
        Vector3 camPos = cameraTransform != null ? cameraTransform.position : player.transform.position + Vector3.up * 1.5f;

        Transform mz = muzzlePoints != null ? muzzlePoints[current] : null;
        Vector3 muzzlePos = mz != null
            ? mz.position
            : player.transform.position + Vector3.up * 1.45f + camFwd * 0.6f;

        Vector3 target = targetPoint;
        if (!locked) CameraCentreAimPoint(camPos, camFwd, w.range, out target);

        Vector3 baseDir = target - muzzlePos;
        if (baseDir.sqrMagnitude < 0.04f) baseDir = camFwd;
        else baseDir.Normalize();

        int pellets = Mathf.Max(1, w.pellets);
        for (int p = 0; p < pellets; p++)
        {
            // Short spread cone plus bloom from sustained fire.
            float spread = w.spreadDeg + bloom + (locked ? -0.15f : 0.5f);
            if (spread < 0.05f) spread = 0.05f;
            float ang = Random.value * Mathf.PI * 2f;
            float rad = Mathf.Sqrt(Random.value) * spread * Mathf.Deg2Rad;
            Vector3 right = Vector3.Cross(Vector3.up, baseDir);
            if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
            else right.Normalize();
            Vector3 up = Vector3.Cross(baseDir, right);
            Vector3 dir = (baseDir + right * (Mathf.Cos(ang) * Mathf.Tan(rad)) + up * (Mathf.Sin(ang) * Mathf.Tan(rad))).normalized;

            // Hitscan bullet.
            Vector3 end = muzzlePos + dir * w.range;
            Vector3 normal = -dir;
            bool hitSomething = false;
            float best = w.range;
            RaycastHit bestHit = default;

            int count = Physics.RaycastNonAlloc(muzzlePos, dir, hitBuffer, w.range, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hitBuffer[i];
                Collider c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (c == playerCollider || (player != null && c.transform.IsChildOf(player.transform))) continue;
                if (h.distance < best)
                {
                    best = h.distance;
                    bestHit = h;
                    hitSomething = true;
                }
            }

            if (hitSomething)
            {
                end = bestHit.point;
                normal = bestHit.normal;
                TargetDummy dummy = bestHit.collider.GetComponentInParent<TargetDummy>();
                if (dummy != null && dummy.IsAlive)
                {
                    dummy.ApplyDamage(w.damage);
                    lastHitTime = Time.time;
                }
            }

            SpawnTracer(muzzlePos, end);
            EmitImpact(end, normal, hitSomething);
        }

        EmitMuzzleFlash(muzzlePos);
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayShot(w.pellets > 1);

        // Gunfire is heard by pedestrians, watched by witnesses and raises the wanted level.
        WorldEvents.RaiseGunshot(muzzlePos, true);
        if (WantedSystem.Instance != null && player != null)
            WantedSystem.Instance.ReportCrime(CrimeType.Gunfire, player.transform.position, true);

        // Recoil: camera kick and gun kick.
        if (followCam != null) followCam.AddRecoil(w.recoilPitch * (locked ? 0.75f : 1f));
        if (player != null) player.KickAim();
    }

    // ---------------------------------------------------------------- effects (pooled)

    private void BuildEffects()
    {
        Shader fx = Resources.Load<Shader>("VCShootingFX");
        if (fx == null) fx = Shader.Find("Sprites/Default");
        if (fx == null) fx = Shader.Find("Universal Render Pipeline/Lit");

        Material tracerMat = MakeFxMaterial(fx, 5f, 1f);    // additive
        Material flashMat = MakeFxMaterial(fx, 5f, 1f);     // additive
        Material sparkMat = MakeFxMaterial(fx, 5f, 1f);     // additive
        Material dustMat = MakeFxMaterial(fx, 5f, 10f);     // alpha blend

        // ---- tracer lines
        tracers = new LineRenderer[TracerCount];
        tracerTimers = new float[TracerCount];
        for (int i = 0; i < TracerCount; i++)
        {
            var go = new GameObject("Tracer" + i);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = tracerMat;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = 0.045f;
            lr.endWidth = 0.02f;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.enabled = false;
            tracers[i] = lr;
        }

        muzzlePs = BuildParticleSystem("MuzzleFlash", flashMat, 32, 0f, false);
        dustPs = BuildParticleSystem("ImpactDust", dustMat, 64, 0.15f, true);
        sparkPs = BuildParticleSystem("ImpactSparks", sparkMat, 64, 1.4f, false);
    }

    private static Material MakeFxMaterial(Shader shader, float srcBlend, float dstBlend)
    {
        var m = new Material(shader);
        m.name = "ShootingFX_Runtime";
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", srcBlend);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", dstBlend);
        return m;
    }

    private ParticleSystem BuildParticleSystem(string name, Material mat, int maxParticles, float gravity, bool fadeOut)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;                 // system stays running; emission is manual only
        main.playOnAwake = true;
        main.duration = 5f;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = 0.2f;
        main.gravityModifier = gravity;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;

        if (fadeOut)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = ParticleSystemRenderSpace.View;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private void SpawnTracer(Vector3 from, Vector3 to)
    {
        if (tracers == null) return;
        int idx = tracerHead;
        tracerHead = (tracerHead + 1) % TracerCount;
        LineRenderer lr = tracers[idx];
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startColor = new Color(1f, 0.86f, 0.5f, 0.95f);
        lr.endColor = new Color(1f, 0.7f, 0.32f, 0.75f);
        lr.enabled = true;
        tracerTimers[idx] = TracerLife;
    }

    private void UpdateTracers(float dt)
    {
        if (tracers == null) return;
        for (int i = 0; i < TracerCount; i++)
        {
            if (tracerTimers[i] <= 0f) continue;
            tracerTimers[i] -= dt;
            if (tracerTimers[i] <= 0f)
            {
                tracers[i].enabled = false;
                continue;
            }
            float a = tracerTimers[i] / TracerLife;
            tracers[i].startColor = new Color(1f, 0.86f, 0.5f, 0.95f * a);
            tracers[i].endColor = new Color(1f, 0.7f, 0.32f, 0.75f * a);
        }
    }

    private void EmitMuzzleFlash(Vector3 pos)
    {
        if (muzzlePs == null) return;
        emit.position = pos;
        emit.velocity = Vector3.zero;
        emit.startSize = Random.Range(0.28f, 0.42f);
        emit.startLifetime = 0.05f;
        emit.startColor = new Color(1f, 0.82f, 0.42f, 1f);
        muzzlePs.Emit(emit, 1);
        emit.startSize = Random.Range(0.12f, 0.2f);
        emit.startColor = new Color(1f, 0.97f, 0.85f, 1f);
        muzzlePs.Emit(emit, 1);
    }

    private void EmitImpact(Vector3 pos, Vector3 normal, bool onSurface)
    {
        // Dust puff.
        if (dustPs != null)
        {
            Vector3 origin = pos + normal * 0.03f;
            for (int i = 0; i < 4; i++)
            {
                emit.position = origin;
                emit.velocity = normal * Random.Range(0.6f, 1.4f)
                    + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(-0.3f, 0.9f), Random.Range(-0.7f, 0.7f));
                emit.startSize = Random.Range(0.14f, 0.3f);
                emit.startLifetime = Random.Range(0.3f, 0.55f);
                emit.startColor = new Color(0.78f, 0.72f, 0.62f, 0.8f);
                dustPs.Emit(emit, 1);
            }
        }

        // Sparks (also on targets so hits read clearly).
        if (sparkPs != null)
        {
            int count = onSurface ? 5 : 3;
            Vector3 origin = pos + normal * 0.04f;
            for (int i = 0; i < count; i++)
            {
                Vector3 jitter = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(-0.2f, 0.8f), Random.Range(-0.6f, 0.6f));
                emit.position = origin;
                emit.velocity = (normal * 0.7f + jitter).normalized * Random.Range(2.5f, 6f);
                emit.startSize = Random.Range(0.05f, 0.09f);
                emit.startLifetime = Random.Range(0.14f, 0.26f);
                emit.startColor = new Color(1f, 0.72f, 0.32f, 1f);
                sparkPs.Emit(emit, 1);
            }
        }
    }

    // ---------------------------------------------------------------- weapon models

    private void BuildGuns()
    {
        gunRoots = new Transform[Weapons.Length];
        muzzlePoints = new Transform[Weapons.Length];
        if (player == null || player.armR == null) return;

        Material metal = MakeGunMaterial("GunMetal", new Color(0.09f, 0.10f, 0.12f), 0.75f, 0.55f);
        Material grip = MakeGunMaterial("GunGrip", new Color(0.05f, 0.05f, 0.06f), 0.1f, 0.3f);
        Material wood = MakeGunMaterial("GunWood", new Color(0.36f, 0.21f, 0.11f), 0.05f, 0.35f);

        // Held in the right hand: holder points along the arm, so with the aim pose (armR at -80 deg X)
        // the gun points straight ahead.
        Transform hand = player.armR;

        // ---- pistol
        Transform pRoot = new GameObject("PistolModel").transform;
        pRoot.SetParent(hand, false);
        pRoot.localPosition = new Vector3(0f, -0.5f, 0.02f);
        pRoot.localRotation = Quaternion.Euler(78f, 0f, 0f);
        AddGunPart(pRoot, "Slide", new Vector3(0f, 0.055f, 0.12f), new Vector3(0.055f, 0.075f, 0.32f), Quaternion.identity, metal);
        AddGunPart(pRoot, "Grip", new Vector3(0f, -0.04f, -0.01f), new Vector3(0.05f, 0.16f, 0.085f), Quaternion.Euler(12f, 0f, 0f), grip);
        Transform pMuzzle = new GameObject("Muzzle").transform;
        pMuzzle.SetParent(pRoot, false);
        pMuzzle.localPosition = new Vector3(0f, 0.055f, 0.31f);
        gunRoots[0] = pRoot;
        muzzlePoints[0] = pMuzzle;

        // ---- rifle
        Transform rRoot = new GameObject("RifleModel").transform;
        rRoot.SetParent(hand, false);
        rRoot.localPosition = new Vector3(0f, -0.5f, 0.02f);
        rRoot.localRotation = Quaternion.Euler(78f, 0f, 0f);
        AddGunPart(rRoot, "Body", new Vector3(0f, 0.06f, 0.2f), new Vector3(0.06f, 0.1f, 0.72f), Quaternion.identity, metal);
        AddGunPart(rRoot, "Stock", new Vector3(0f, 0.035f, -0.24f), new Vector3(0.055f, 0.12f, 0.26f), Quaternion.identity, wood);
        AddGunPart(rRoot, "Magazine", new Vector3(0f, -0.09f, 0.14f), new Vector3(0.045f, 0.2f, 0.1f), Quaternion.Euler(-14f, 0f, 0f), grip);
        AddGunPart(rRoot, "Barrel", new Vector3(0f, 0.075f, 0.68f), new Vector3(0.035f, 0.035f, 0.28f), Quaternion.identity, metal);
        AddGunPart(rRoot, "Sight", new Vector3(0f, 0.13f, 0.3f), new Vector3(0.03f, 0.05f, 0.12f), Quaternion.identity, grip);
        Transform rMuzzle = new GameObject("Muzzle").transform;
        rMuzzle.SetParent(rRoot, false);
        rMuzzle.localPosition = new Vector3(0f, 0.075f, 0.84f);
        gunRoots[1] = rRoot;
        muzzlePoints[1] = rMuzzle;

        // ---- SMG
        Transform sRoot = new GameObject("SmgModel").transform;
        sRoot.SetParent(hand, false);
        sRoot.localPosition = new Vector3(0f, -0.5f, 0.02f);
        sRoot.localRotation = Quaternion.Euler(78f, 0f, 0f);
        AddGunPart(sRoot, "Body", new Vector3(0f, 0.06f, 0.14f), new Vector3(0.065f, 0.11f, 0.46f), Quaternion.identity, metal);
        AddGunPart(sRoot, "Magazine", new Vector3(0f, -0.12f, 0.12f), new Vector3(0.045f, 0.26f, 0.075f), Quaternion.Euler(-6f, 0f, 0f), grip);
        AddGunPart(sRoot, "Barrel", new Vector3(0f, 0.07f, 0.44f), new Vector3(0.04f, 0.04f, 0.2f), Quaternion.identity, metal);
        AddGunPart(sRoot, "Stock", new Vector3(0f, 0.05f, -0.2f), new Vector3(0.04f, 0.055f, 0.24f), Quaternion.identity, grip);
        Transform sMuzzle = new GameObject("Muzzle").transform;
        sMuzzle.SetParent(sRoot, false);
        sMuzzle.localPosition = new Vector3(0f, 0.07f, 0.55f);
        gunRoots[2] = sRoot;
        muzzlePoints[2] = sMuzzle;

        // ---- shotgun
        Transform gRoot = new GameObject("ShotgunModel").transform;
        gRoot.SetParent(hand, false);
        gRoot.localPosition = new Vector3(0f, -0.5f, 0.02f);
        gRoot.localRotation = Quaternion.Euler(78f, 0f, 0f);
        AddGunPart(gRoot, "Barrel", new Vector3(0f, 0.07f, 0.42f), new Vector3(0.045f, 0.05f, 0.86f), Quaternion.identity, metal);
        AddGunPart(gRoot, "Pump", new Vector3(0f, 0.03f, 0.34f), new Vector3(0.07f, 0.075f, 0.22f), Quaternion.identity, wood);
        AddGunPart(gRoot, "Receiver", new Vector3(0f, 0.055f, -0.1f), new Vector3(0.06f, 0.1f, 0.26f), Quaternion.identity, metal);
        AddGunPart(gRoot, "Stock", new Vector3(0f, 0.02f, -0.36f), new Vector3(0.055f, 0.12f, 0.3f), Quaternion.identity, wood);
        Transform gMuzzle = new GameObject("Muzzle").transform;
        gMuzzle.SetParent(gRoot, false);
        gMuzzle.localPosition = new Vector3(0f, 0.07f, 0.86f);
        gunRoots[3] = gRoot;
        muzzlePoints[3] = gMuzzle;
    }

    private static Material MakeGunMaterial(string name, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
        m.name = name;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    private static void AddGunPart(Transform parent, string name, Vector3 localPos, Vector3 scale, Quaternion localRot, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.layer = 2; // Ignore Raycast
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }
}
