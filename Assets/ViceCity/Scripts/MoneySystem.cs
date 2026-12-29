using UnityEngine;

/// <summary>
/// Player cash. Saved with PlayerPrefs under "gtavi.cash". Every change goes through Add / Spend /
/// LoseCash so the HUD and the tests can read one source of truth.
/// </summary>
[DefaultExecutionOrder(-60)]
[DisallowMultipleComponent]
public class MoneySystem : MonoBehaviour
{
    public const string PrefKey = "gtavi.cash";
    public const int EscapeReward = 100;
    public const int CarSaleReward = 250;
    public const int AtmReward = 120;
    public const int StoreReward = 160;
    public const int ClinicCost = 50;
    public const int RepairCost = 80;
    public const int ResprayCost = 150;

    public static MoneySystem Instance { get; private set; }

    public int Cash { get; private set; }
    public int TotalEarned { get; private set; }
    public int TotalSpent { get; private set; }
    public int SaveCount { get; private set; }

    /// <summary>Last change text for the HUD toast, for example "+$250 Car sold".</summary>
    public string LastChangeText { get; private set; } = "";
    public float LastChangeTime { get; private set; } = -100f;
    public int LastChangeAmount { get; private set; }

    private void Awake()
    {
        Instance = this;
        Load();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Load()
    {
        Cash = Mathf.Max(0, PlayerPrefs.GetInt(PrefKey, 0));
    }

    public void Save()
    {
        PlayerPrefs.SetInt(PrefKey, Cash);
        PlayerPrefs.Save();
        SaveCount++;
    }

    public void Add(int amount, string reason)
    {
        if (amount <= 0) return;
        Cash += amount;
        TotalEarned += amount;
        Notify(amount, reason);
        Save();
    }

    public bool CanAfford(int amount) { return Cash >= amount; }

    /// <summary>Sets the balance directly (New Game start cash, loading a save).</summary>
    public void SetCash(int amount)
    {
        Cash = Mathf.Max(0, amount);
        Save();
    }

    public bool Spend(int amount, string reason)
    {
        if (amount <= 0 || Cash < amount) return false;
        Cash -= amount;
        TotalSpent += amount;
        Notify(-amount, reason);
        Save();
        return true;
    }

    /// <summary>Removes cash for a fine or a bust. Never goes below zero.</summary>
    public int LoseCash(int amount, string reason)
    {
        if (amount <= 0 || Cash <= 0) return 0;
        int lost = Mathf.Min(amount, Cash);
        Cash -= lost;
        Notify(-lost, reason);
        Save();
        return lost;
    }

    private void Notify(int delta, string reason)
    {
        LastChangeAmount = delta;
        LastChangeTime = Time.time;
        LastChangeText = (delta >= 0 ? "+$" : "-$") + Mathf.Abs(delta) + (string.IsNullOrEmpty(reason) ? "" : "  " + reason);
        // Pooled floating popup over the player / car (no new objects in play).
        PlayerController p = FindAnyObjectByType<PlayerController>();
        if (p != null && GameFlow.Playing)
        {
            Vector3 at = p.InCar && p.car != null ? p.car.transform.position : p.transform.position;
            WorldFxPool.MoneyPopup(at, (delta >= 0 ? "+$" : "-$") + Mathf.Abs(delta), delta < 0);
        }
    }

    /// <summary>Clears the saved balance and the session counters (test helper).</summary>
    public void ResetAll()
    {
        Cash = 0;
        TotalEarned = 0;
        TotalSpent = 0;
        LastChangeText = "";
        LastChangeTime = -100f;
        PlayerPrefs.DeleteKey(PrefKey);
        PlayerPrefs.Save();
    }
}
