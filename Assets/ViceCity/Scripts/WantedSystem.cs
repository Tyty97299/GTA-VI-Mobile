using UnityEngine;

/// <summary>Crimes that can raise the wanted level.</summary>
public enum CrimeType
{
    Gunfire,
    GunfireNearPolice,
    HitPedestrian,
    Carjack,
    CarTheft,
    Robbery,
    AssaultPolice
}

/// <summary>
/// Wanted level (1 to 5 stars), crime reports, decay when out of sight, hiding bonus, respray
/// amnesty, and the busted / wasted reset. PoliceSpawner reports whether police can see the player.
/// </summary>
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public class WantedSystem : MonoBehaviour
{
    public const int MaxStars = 5;
    public static readonly Vector3 SafeSpot = new Vector3(12.3f, 0.3f, -88f);

    public static WantedSystem Instance { get; private set; }

    public int Stars { get; private set; }
    public int HighestStars { get; private set; }
    public int CrimesReported { get; private set; }
    public int TimesBusted { get; private set; }
    public int TimesWasted { get; private set; }
    public int TimesEscaped { get; private set; }
    public int TimesResprayed { get; private set; }

    /// <summary>True while the police can see the player (set by PoliceSpawner every frame).</summary>
    public bool PoliceSight { get; private set; }
    public float NearestUnitDistance { get; private set; } = 999f;
    /// <summary>Seconds since the player was last seen by police or committed a crime.</summary>
    public float TimeSinceSeen { get; private set; }
    public float LastCrimeTime { get; private set; } = -100f;
    public Vector3 LastKnownPos { get; private set; }

    /// <summary>True when the player is on foot, still and unseen: stars drop faster.</summary>
    public bool IsHiding { get; private set; }
    /// <summary>Seconds until the next star drops (HUD readout); negative when the delay has not started.</summary>
    public float SecondsToNextStar { get; private set; } = -1f;
    public float HideDelay { get; private set; }

    /// <summary>Last outcome line for the HUD: BUSTED, WASTED, ESCAPED, RESPRAYED.</summary>
    public string LastOutcome { get; private set; } = "";
    public float LastOutcomeTime { get; private set; } = -100f;
    public string BannerText => Time.time - LastOutcomeTime < 3.5f ? LastOutcome : "";

    private float lastStarChangeTime = -100f;
    private float decayProgress;
    private float respraySafeUntil = -1f;
    private float responseDelayUntil = -1f;
    private float seenHoldUntil = -1f;
    private float lastResetTime = -100f;
    private PlayerController player;

    public bool ResprayCooldown => Time.time < respraySafeUntil;
    /// <summary>True when police units should be on the player now.</summary>
    public bool PoliceActive => Stars > 0 && !ResprayCooldown && Time.time >= responseDelayUntil;
    /// <summary>How many chase cars the current star level calls for.</summary>
    public int ActiveUnitTarget => !PoliceActive ? 0 : Mathf.Clamp(Stars, 1, 5);
    public int RoadblockTarget => !PoliceActive || Stars < 4 ? 0 : (Stars >= 5 ? 2 : 1);
    public int FootOfficerTarget => !PoliceActive || Stars < 2 ? 0 : (Stars >= 4 ? 4 : 2);

    private void Awake()
    {
        Instance = this;
        player = FindAnyObjectByType<PlayerController>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        if (player.Health <= 0f && Time.time - lastResetTime > 1f)
            Wasted();
    }

    /// <summary>Called by PoliceSpawner every frame with what the police can see right now.</summary>
    public void SetPoliceSight(bool sight, float nearestDistance)
    {
        NearestUnitDistance = nearestDistance;
        PoliceSight = sight && Stars > 0 && !ResprayCooldown;
        if (PoliceSight)
        {
            seenHoldUntil = Time.time + 0.6f;
            decayProgress = 0f;
        }
    }

    /// <summary>Raises the wanted level for a crime. Witnessed must be true for the crime to count.</summary>
    public void ReportCrime(CrimeType type, Vector3 pos, bool witnessed)
    {
        if (!witnessed) return;

        // Automatic rifle fire reports once per burst, not once per bullet.
        if (type == CrimeType.Gunfire && Stars > 0 && Time.time - LastCrimeTime < 1.2f)
        {
            LastCrimeTime = Time.time;
            seenHoldUntil = Time.time + 0.6f;
            return;
        }

        bool nearPolice = PoliceSpawner.Instance != null && PoliceSpawner.Instance.AnyUnitNear(pos, 35f);
        if (type == CrimeType.Gunfire && nearPolice) type = CrimeType.GunfireNearPolice;

        int want;
        switch (type)
        {
            case CrimeType.GunfireNearPolice:
            case CrimeType.AssaultPolice:
                want = Mathf.Clamp(Mathf.Max(Stars + 1, 2), 1, MaxStars);
                break;
            default:
                want = Mathf.Clamp(Stars + 1, 1, MaxStars);
                break;
        }

        CrimesReported++;
        LastCrimeTime = Time.time;
        LastKnownPos = pos;
        seenHoldUntil = Time.time + 1.0f;
        responseDelayUntil = Mathf.Max(responseDelayUntil, Time.time + 0.25f);   // v0.4.1: first unit on scene within ~3 s
        SetStars(want);
    }

    private void SetStars(int value)
    {
        value = Mathf.Clamp(value, 0, MaxStars);
        if (value == Stars)
        {
            lastStarChangeTime = Time.time;
            return;
        }
        int old = Stars;
        Stars = value;
        lastStarChangeTime = Time.time;
        decayProgress = 0f;
        if (Stars > HighestStars) HighestStars = Stars;

        if (Stars == 0 && old > 0)
            respraySafeUntil = Mathf.Max(respraySafeUntil, Time.time + 1.5f);
        if (Stars > old && old == 0)
            responseDelayUntil = Mathf.Max(responseDelayUntil, Time.time + 0.25f);
    }

    /// <summary>Called by the respray garage: clears the wanted level and keeps police away for a while.</summary>
    public void Respray()
    {
        TimesResprayed++;
        respraySafeUntil = Time.time + 12f;
        SetStars(0);
        LastOutcome = "RESPRAYED - POLICE LOST YOU";
        LastOutcomeTime = Time.time;
    }

    /// <summary>Busted: fine, reset to the safe spot, wanted cleared, police called off.</summary>
    public void Busted()
    {
        if (player == null) return;
        TimesBusted++;
        int loss = 0;
        if (MoneySystem.Instance != null)
        {
            int cash = MoneySystem.Instance.Cash;
            loss = Mathf.Clamp(Mathf.RoundToInt(cash * 0.25f), 25, 500);
            loss = MoneySystem.Instance.LoseCash(loss, "Busted fine");
        }
        LastOutcome = "BUSTED  -$" + loss;
        LastOutcomeTime = Time.time;
        ClearWantedAndResetPlayer();
    }

    /// <summary>Wasted: small medical bill, reset to the safe spot, wanted cleared.</summary>
    public void Wasted()
    {
        if (player == null) return;
        TimesWasted++;
        int loss = 0;
        if (MoneySystem.Instance != null)
        {
            int cash = MoneySystem.Instance.Cash;
            loss = Mathf.Clamp(Mathf.RoundToInt(cash * 0.10f), 0, 500);
            loss = MoneySystem.Instance.LoseCash(loss, "Hospital bill");
        }
        LastOutcome = "WASTED  -$" + loss;
        LastOutcomeTime = Time.time;
        ClearWantedAndResetPlayer();
    }

    private void ClearWantedAndResetPlayer()
    {
        // No escape reward for a bust or a wasted.
        lastResetTime = Time.time;
        decayProgress = 0f;
        Stars = 0;
        lastStarChangeTime = Time.time;
        PoliceSight = false;
        TimeSinceSeen = 0f;
        IsHiding = false;
        SecondsToNextStar = -1f;
        responseDelayUntil = Time.time + 2f;
        respraySafeUntil = Time.time + 3f;

        if (PoliceSpawner.Instance != null) PoliceSpawner.Instance.ResetAll();
        player.ResetToSafeSpot(SafeSpot);
        player.HealFull();
        player.ClearArmor();
    }

    /// <summary>Clears the wanted level without a reward (used by tests and by a scripted clear).</summary>
    public void ClearWanted()
    {
        Stars = 0;
        decayProgress = 0f;
        PoliceSight = false;
        SecondsToNextStar = -1f;
        if (PoliceSpawner.Instance != null) PoliceSpawner.Instance.ResetAll();
    }

    private void LateUpdate()
    {
        if (player == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (Stars <= 0)
        {
            TimeSinceSeen = 0f;
            IsHiding = false;
            SecondsToNextStar = -1f;
            return;
        }

        bool hidden = player.IsOnFootStill && !PoliceSight && Time.time > seenHoldUntil;
        IsHiding = hidden;

        bool seen = PoliceSight || Time.time < seenHoldUntil;
        if (seen)
        {
            TimeSinceSeen = 0f;
            decayProgress = 0f;
            SecondsToNextStar = -1f;
            return;
        }

        TimeSinceSeen += dt;
        HideDelay = 5f + Stars * 1.5f;
        if (TimeSinceSeen < HideDelay)
        {
            SecondsToNextStar = HideDelay - TimeSinceSeen;
            return;
        }

        // Hiding on foot drops stars about twice as fast as breaking line of sight in a car.
        float perStar = hidden ? 1.3f : 2.5f;
        decayProgress += dt;
        SecondsToNextStar = Mathf.Max(0f, perStar - decayProgress);
        if (decayProgress >= perStar)
        {
            decayProgress = 0f;
            int next = Mathf.Max(0, Stars - 1);
            Stars = next;
            lastStarChangeTime = Time.time;
            if (next == 0)
            {
                TimesEscaped++;
                int bonus = MoneySystem.EscapeReward;
                LastOutcome = "ESCAPED  +$" + bonus;
                LastOutcomeTime = Time.time;
                if (MoneySystem.Instance != null) MoneySystem.Instance.Add(bonus, "Escaped the police");
                respraySafeUntil = Mathf.Max(respraySafeUntil, Time.time + 1.5f);
                if (PoliceSpawner.Instance != null) PoliceSpawner.Instance.ResetAll();
            }
            else
            {
                LastOutcome = "";
            }
        }
    }
}
