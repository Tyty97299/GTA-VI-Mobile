using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>v0.3.0 player settings: graphics quality, sound, touch controls size and layout, look.</summary>
public static class GameSettings
{
    public const int MinQuality = 0, MaxQuality = 2;
    public static readonly string[] QualityNames = { "60 FPS PERFORMANCE", "60 FPS BALANCED", "30 FPS HIGH FIDELITY" };
    public static readonly string[] LayoutNames = { "RIGHT-HANDED (STICK LEFT)", "LEFT-HANDED (STICK RIGHT)" };

    public static int Quality { get; private set; }
    public static float MusicVolume { get; private set; }
    public static float SfxVolume { get; private set; }
    public static float TouchScale { get; private set; }
    public static int TouchLayout { get; private set; }      // 0 = joystick left, buttons right; 1 = mirrored
    public static bool InvertLook { get; private set; }
    public static float LookSensitivity { get; private set; }
    public static bool RadioOn { get; private set; }
    public static bool PerfOverlay { get; private set; }

    /// <summary>Goes up on every change so listeners (touch layout, audio, minimap) can refresh.</summary>
    public static int Version { get; private set; }
    private static bool loaded;

    public static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        int defaultQuality = Application.isMobilePlatform ? 1 : 2;
        Quality = Mathf.Clamp(PlayerPrefs.GetInt("gtavi.set.quality", defaultQuality), MinQuality, MaxQuality);
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("gtavi.set.music", 0.55f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("gtavi.set.sfx", 0.85f));
        TouchScale = Mathf.Clamp(PlayerPrefs.GetFloat("gtavi.set.touchscale", 1f), 0.85f, 1.30f);
        TouchLayout = Mathf.Clamp(PlayerPrefs.GetInt("gtavi.set.touchlayout", 0), 0, 1);
        InvertLook = PlayerPrefs.GetInt("gtavi.set.invertlook", 0) == 1;
        LookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat("gtavi.set.looksens", 1f), 0.5f, 1.6f);
        RadioOn = PlayerPrefs.GetInt("gtavi.set.radio", 1) == 1;
        PerfOverlay = PlayerPrefs.GetInt("gtavi.set.perfoverlay", 0) == 1;
        Apply();
    }

    private static void SavePrefs()
    {
        PlayerPrefs.SetInt("gtavi.set.quality", Quality);
        PlayerPrefs.SetFloat("gtavi.set.music", MusicVolume);
        PlayerPrefs.SetFloat("gtavi.set.sfx", SfxVolume);
        PlayerPrefs.SetFloat("gtavi.set.touchscale", TouchScale);
        PlayerPrefs.SetInt("gtavi.set.touchlayout", TouchLayout);
        PlayerPrefs.SetInt("gtavi.set.invertlook", InvertLook ? 1 : 0);
        PlayerPrefs.SetFloat("gtavi.set.looksens", LookSensitivity);
        PlayerPrefs.SetInt("gtavi.set.radio", RadioOn ? 1 : 0);
        PlayerPrefs.SetInt("gtavi.set.perfoverlay", PerfOverlay ? 1 : 0);
        PlayerPrefs.Save();
    }

    private static void Bump() { Version++; Apply(); SavePrefs(); }

    public static void SetQuality(int v) { EnsureLoaded(); v = Mathf.Clamp(v, MinQuality, MaxQuality); if (v == Quality) return; Quality = v; Bump(); }
    public static void CycleQuality(int dir) { EnsureLoaded(); Quality = (Quality + dir + 3) % 3; Bump(); }
    public static void SetMusicVolume(float v) { EnsureLoaded(); v = Mathf.Clamp01(Mathf.Round(v * 20f) / 20f); if (Mathf.Approximately(v, MusicVolume)) return; MusicVolume = v; Bump(); }
    public static void SetSfxVolume(float v) { EnsureLoaded(); v = Mathf.Clamp01(Mathf.Round(v * 20f) / 20f); if (Mathf.Approximately(v, SfxVolume)) return; SfxVolume = v; Bump(); }
    public static void SetTouchScale(float v) { EnsureLoaded(); v = Mathf.Clamp(Mathf.Round(v * 20f) / 20f, 0.85f, 1.30f); if (Mathf.Approximately(v, TouchScale)) return; TouchScale = v; Bump(); }
    public static void CycleTouchLayout(int dir) { EnsureLoaded(); TouchLayout = (TouchLayout + dir + 2) % 2; Bump(); }
    public static void ToggleInvertLook() { EnsureLoaded(); InvertLook = !InvertLook; Bump(); }
    public static void SetLookSensitivity(float v) { EnsureLoaded(); v = Mathf.Clamp(Mathf.Round(v * 10f) / 10f, 0.5f, 1.6f); if (Mathf.Approximately(v, LookSensitivity)) return; LookSensitivity = v; Bump(); }
    public static void ToggleRadio() { EnsureLoaded(); RadioOn = !RadioOn; Bump(); }
    public static void TogglePerfOverlay() { EnsureLoaded(); PerfOverlay = !PerfOverlay; Bump(); }
    public static void SetRadioOn(bool on) { EnsureLoaded(); if (on == RadioOn) return; RadioOn = on; Bump(); }

    /// <summary>Applies the quality tier to the active URP asset and the quality settings.</summary>
    public static void Apply()
    {
        float renderScale, shadowDist, lod;
        int msaa;
        if (Quality <= 0) { renderScale = 0.72f; shadowDist = 26f; msaa = 1; lod = 0.8f; }
        else if (Quality == 1) { renderScale = 0.86f; shadowDist = 42f; msaa = 1; lod = 1f; }
        else { renderScale = 1f; shadowDist = Application.isMobilePlatform ? 48f : 120f; msaa = Application.isMobilePlatform ? 1 : 2; lod = 1.4f; }

        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp != null)
        {
            urp.renderScale = renderScale;
            urp.shadowDistance = shadowDist;
            if (urp.msaaSampleCount != msaa) urp.msaaSampleCount = msaa;
        }
        QualitySettings.shadowDistance = shadowDist;
        QualitySettings.lodBias = lod;

        // 60 fps modes target 60; the high-fidelity mode targets 30 for more visual detail (shadow range, LOD bias, MSAA).
        int targetFps = Quality >= 2 ? 30 : 60;
        if (Application.targetFrameRate != targetFps) Application.targetFrameRate = targetFps;
        if (PerfDirector.Instance != null) PerfDirector.Instance.ApplyMode();
    }
}

/// <summary>Saved progress written to Application.persistentDataPath/save.json.</summary>
[Serializable]
public class SaveData
{
    public int version = 1;
    public bool hasSave;
    public int cash;
    public int weaponMask = 1;
    public int weaponCurrent;
    public int outfitMask = 1;
    public int outfitCurrent;
    public bool[] missionsDone = new bool[0];
    public bool[] tokensTaken = new bool[0];
    public float posX, posY, posZ;
    public bool hasPos;
    public float timeOfDay = 17.4f;
    public int weather;
    public int carPaint;
    public bool paintChosen;
    public float playSeconds;
    public string savedAt = "";
}

/// <summary>One JSON save file that ties the v0.3.0 progress together (missions, tokens, time, car paint, cash, gear).</summary>
public static class SaveSystem
{
    public static SaveData Current { get; private set; } = new SaveData();

    public static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");

    public static bool HasSave
    {
        get
        {
            try { return File.Exists(SavePath) && LoadFile().hasSave; }
            catch { return false; }
        }
    }

    private static SaveData LoadFile()
    {
        try
        {
            if (!File.Exists(SavePath)) return new SaveData();
            string json = File.ReadAllText(SavePath);
            SaveData d = JsonUtility.FromJson<SaveData>(json);
            return d ?? new SaveData();
        }
        catch { return new SaveData(); }
    }

    /// <summary>Short text for the Continue button, read without loading the game.</summary>
    public static string PeekSummary()
    {
        SaveData d = LoadFile();
        if (!d.hasSave) return "";
        int missions = 0;
        if (d.missionsDone != null) for (int i = 0; i < d.missionsDone.Length; i++) if (d.missionsDone[i]) missions++;
        int tokens = 0;
        if (d.tokensTaken != null) for (int i = 0; i < d.tokensTaken.Length; i++) if (d.tokensTaken[i]) tokens++;
        return "$" + d.cash + "   MISSIONS " + missions + "/5   TOKENS " + tokens + "/24   " + d.savedAt;
    }

    /// <summary>Collects the live game state and writes save.json.</summary>
    public static bool Save()
    {
        try
        {
            var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            if (player == null) return false;
            SaveData d = new SaveData();
            d.hasSave = true;
            d.cash = MoneySystem.Instance != null ? MoneySystem.Instance.Cash : 0;
            d.weaponMask = WeaponSystem.Instance != null ? WeaponSystem.Instance.OwnedMask : 1;
            d.weaponCurrent = WeaponSystem.Instance != null ? WeaponSystem.Instance.CurrentWeaponIndex : 0;
            ShopSystem shop = ShopSystem.Instance;
            PlayerOutfit outfit = shop != null ? shop.Outfit : null;
            if (outfit == null && player != null) outfit = player.GetComponent<PlayerOutfit>();
            d.outfitMask = outfit != null ? outfit.OwnedMask : 1;
            d.outfitCurrent = outfit != null ? outfit.Current : 0;
            d.missionsDone = MissionSystem.Instance != null ? MissionSystem.Instance.ExportDone() : new bool[5];
            d.tokensTaken = PickupSystem.Instance != null ? PickupSystem.Instance.ExportTokens() : new bool[24];
            Vector3 p = player.InCar && player.car != null ? player.car.transform.position : player.transform.position;
            d.posX = p.x; d.posY = p.y; d.posZ = p.z;
            d.hasPos = true;
            d.timeOfDay = WorldAtmosphere.Instance != null ? WorldAtmosphere.Instance.TimeOfDay : 17.4f;
            d.weather = WorldAtmosphere.Instance != null ? WorldAtmosphere.Instance.Weather : 0;
            CarController owned = player.OwnedCar;
            d.paintChosen = owned != null && owned.PaintChosen;
            d.carPaint = owned != null ? owned.PaintIndex : 0;
            d.playSeconds = SessionClock.PlaySeconds;
            d.savedAt = DateTime.Now.ToString("MMM d, HH:mm");
            Current = d;
            File.WriteAllText(SavePath, JsonUtility.ToJson(d, true));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[SaveSystem] save failed: " + e.Message);
            return false;
        }
    }

    /// <summary>Applies save.json to the live systems. Returns false when there is no save.</summary>
    public static bool Load()
    {
        SaveData d = LoadFile();
        if (!d.hasSave) return false;
        Current = d;
        if (MoneySystem.Instance != null) MoneySystem.Instance.SetCash(d.cash);
        if (WeaponSystem.Instance != null) WeaponSystem.Instance.ApplyOwnedMask(d.weaponMask, d.weaponCurrent);
        ShopSystem shop = ShopSystem.Instance;
        PlayerOutfit outfit = shop != null ? shop.Outfit : null;
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (outfit == null && player != null) outfit = player.GetComponent<PlayerOutfit>();
        if (outfit != null) outfit.ApplyMask(d.outfitMask, d.outfitCurrent);
        if (MissionSystem.Instance != null) MissionSystem.Instance.ImportDone(d.missionsDone);
        if (PickupSystem.Instance != null) PickupSystem.Instance.ImportTokens(d.tokensTaken);
        if (WorldAtmosphere.Instance != null) WorldAtmosphere.Instance.ApplyState(d.timeOfDay, d.weather);
        if (player != null && d.hasPos)
        {
            Vector3 pos = new Vector3(d.posX, d.posY, d.posZ);
            if (float.IsNaN(pos.x) || pos.sqrMagnitude < 0.01f) pos = new Vector3(12.3f, 0.22f, -88f);
            player.ResetToSafeSpot(pos);
            if (player.OwnedCar != null && d.paintChosen) player.OwnedCar.RestorePaint(d.carPaint);
        }
        return true;
    }

    /// <summary>New Game: clears the save file and puts every system back to its starting state.</summary>
    public static void StartNewGame()
    {
        try { if (File.Exists(SavePath)) File.Delete(SavePath); } catch { }
        Current = new SaveData();
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (MoneySystem.Instance != null) MoneySystem.Instance.SetCash(250);
        if (WeaponSystem.Instance != null) WeaponSystem.Instance.ApplyOwnedMask(1, 0);
        ShopSystem shop = ShopSystem.Instance;
        PlayerOutfit outfit = shop != null ? shop.Outfit : null;
        if (outfit == null && player != null) outfit = player.GetComponent<PlayerOutfit>();
        if (outfit != null) outfit.ApplyMask(1, 0);
        if (MissionSystem.Instance != null) MissionSystem.Instance.ResetProgress();
        if (PickupSystem.Instance != null) PickupSystem.Instance.ResetProgress();
        if (WorldAtmosphere.Instance != null) WorldAtmosphere.Instance.ApplyState(WorldAtmosphere.StartHour, 0);
        if (WantedSystem.Instance != null) WantedSystem.Instance.ClearWanted();
        if (player != null)
        {
            if (player.InCar && player.car != null && player.car != player.OwnedCar) player.car.ForceStop();
            player.ResetToSafeSpot(new Vector3(12.3f, 0.22f, -88f));
            player.HealFull();
            player.AddArmor(-999f);
            if (player.OwnedCar != null)
            {
                CarController oc = player.OwnedCar;
                Vector3 p = new Vector3(6.0f, 0.03f, -76f);
                oc.ForceStop();
                oc.transform.position = p;
                oc.transform.rotation = Quaternion.identity;
                if (oc.rb != null) { oc.rb.position = p; oc.rb.rotation = Quaternion.identity; }
                oc.Repair();
                oc.ClearPaint();
            }
        }
        SessionClock.Reset();
        Save(); // writes the fresh state so Continue works right away
    }
}

/// <summary>Counts play time while the game is running.</summary>
public static class SessionClock
{
    public static float PlaySeconds;
    public static void Reset() { PlaySeconds = 0f; }
}

/// <summary>Small transient banner shared by pickups and extras. GameHUD shows it.</summary>
public static class HudNotify
{
    public static string Text { get; private set; } = "";
    public static float Until { get; private set; } = -1f;
    public static Color Color { get; private set; } = Color.white;
    public static void Show(string text, Color color, float seconds = 3f)
    {
        Text = text;
        Color = color;
        Until = Time.unscaledTime + seconds;
    }
    public static string Current => Time.unscaledTime < Until ? Text : "";
}

public enum GameState { Menu, Playing, Paused }

/// <summary>Owns the high level game state: start menu, playing, pause, and full-screen overlays (phone, garage).</summary>
public static class GameFlow
{
    public static GameState State { get; private set; } = GameState.Menu;
    public static int OverlayCount { get; private set; }
    public static bool Playing => State == GameState.Playing;
    public static bool OverlayOpen => OverlayCount > 0;
    /// <summary>True when gameplay input (movement, driving, shooting, car enter/exit) should reach the world.</summary>
    public static bool GameplayInput => State == GameState.Playing && OverlayCount == 0;
    /// <summary>True when the on-screen touch controls should be shown.</summary>
    public static bool TouchAllowed => State == GameState.Playing && OverlayCount == 0;
    public static event Action StateChanged;

    private static void ApplyTime()
    {
        bool frozen = State != GameState.Playing || OverlayCount > 0;
        Time.timeScale = frozen ? 0f : 1f;
        AudioListener.pause = frozen;
    }

    private static void Raise() { ApplyTime(); if (StateChanged != null) StateChanged(); }

    public static void BeginAtMenu()
    {
        OverlayCount = 0;
        State = GameState.Menu;
        Raise();
    }

    public static void StartNewGame()
    {
        OverlayCount = 0;
        SaveSystem.StartNewGame();
        State = GameState.Playing;
        SnapCamera();
        Raise();
    }

    public static void ContinueGame()
    {
        OverlayCount = 0;
        if (!SaveSystem.Load())
        {
            SaveSystem.StartNewGame();
        }
        State = GameState.Playing;
        SnapCamera();
        Raise();
    }

    public static void Pause()
    {
        if (State != GameState.Playing || OverlayCount > 0) return;
        State = GameState.Paused;
        SaveSystem.Save();
        Raise();
    }

    public static void Resume()
    {
        if (State != GameState.Paused) return;
        State = GameState.Playing;
        Raise();
    }

    public static void QuitToMenu()
    {
        SaveSystem.Save();
        OverlayCount = 0;
        State = GameState.Menu;
        var p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (p != null)
        {
            if (p.InCar && p.car != null && p.car != p.OwnedCar) p.car.ForceStop();
            if (WantedSystem.Instance != null) WantedSystem.Instance.ClearWanted();
            p.ResetToSafeSpot(new Vector3(12.3f, 0.22f, -88f));
            p.HealFull();
        }
        Raise();
    }

    public static void PushOverlay()
    {
        OverlayCount++;
        Raise();
    }

    public static void PopOverlay()
    {
        OverlayCount = Mathf.Max(0, OverlayCount - 1);
        Raise();
    }

    public static void ResetOverlays()
    {
        OverlayCount = 0;
        Raise();
    }

    private static void SnapCamera()
    {
        var p = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (p != null)
        {
            if (p.followCam != null) p.followCam.SnapNow();
            if (MenuSystem.Instance != null) MenuSystem.Instance.OnLeftMenu();
        }
    }
}

/// <summary>Creates every v0.3.0 system after the scene loads and opens the start menu.</summary>
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player == null)
        {
            if (LoadingScreen.Instance != null) LoadingScreen.Instance.HideImmediate();
            return;
        }

        GameSettings.EnsureLoaded();
        OverlayCountReset();

        Ensure<AudioDirector>("Audio Director");
        Ensure<WorldAtmosphere>("World Atmosphere");
        Ensure<MissionSystem>("Mission System");
        Ensure<PickupSystem>("Pickup System");
        Ensure<MinimapHUD>("Minimap HUD");
        Ensure<GaragePanel>("Garage Panel");
        Ensure<MenuSystem>("Menu System");
        TickManager.Ensure();
        PerfStats.Reset();
        if (UnityEngine.Object.FindAnyObjectByType<PerfDirector>() == null) new GameObject("Perf Director").AddComponent<PerfDirector>();
        if (UnityEngine.Object.FindAnyObjectByType<PerfOverlay>() == null) new GameObject("Perf Overlay").AddComponent<PerfOverlay>();

        GameFlow.BeginAtMenu();
        // v0.3.5: reveal the start menu through the branded boot loading screen.
        if (LoadingScreen.Instance != null) LoadingScreen.Instance.BeginBootReveal();
    }

    private static void OverlayCountReset() { while (GameFlow.OverlayCount > 0) GameFlow.PopOverlay(); }

    private static void Ensure<T>(string name) where T : Component
    {
        if (UnityEngine.Object.FindAnyObjectByType<T>() != null) return;
        var go = new GameObject(name);
        go.AddComponent<T>();
    }
}
