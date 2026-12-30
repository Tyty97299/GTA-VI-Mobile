using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// v0.3.0 liquid-glass front end: start menu (New Game / Continue / Settings), pause menu
/// (Resume / Settings / Quit to Menu), the settings panel (graphics quality, sound, touch size and
/// layout, invert look, sensitivity, radio), the in-game PHONE panel (character, missions, save),
/// and the small PHONE / PAUSE buttons on the HUD. Everything is built at runtime and reads taps
/// itself (Input System touch and mouse), so it works at Time.timeScale = 0.
/// </summary>
[DefaultExecutionOrder(400)]
[DisallowMultipleComponent]
public class MenuSystem : MonoBehaviour
{
    public static MenuSystem Instance { get; private set; }

    public enum View { None, Start, Pause, Settings, Phone, Map, About }

    private static readonly Color Ice = new Color(0.62f, 0.90f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.42f, 0.72f, 1f);
    private static readonly Color Mint = new Color(0.42f, 0.95f, 0.66f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.30f, 1f);
    private static readonly Color Coral = new Color(1f, 0.45f, 0.38f, 1f);
    private static readonly Color Violet = new Color(0.72f, 0.58f, 1f, 1f);
    private static readonly Color SoftWhite = new Color(0.94f, 0.96f, 1f, 0.96f);
    private static readonly Color Dim = new Color(0.72f, 0.76f, 0.86f, 0.72f);
    private static readonly Color GlassTint = new Color(0.045f, 0.06f, 0.14f, 0.60f);
    private static readonly Color CardTint = new Color(0.08f, 0.10f, 0.22f, 0.55f);

    private class UiButton
    {
        public RectTransform root;
        public Image fill;
        public Image stroke;
        public Image icon;
        public Text label;
        public Color accent;
        public Color baseFill;
        public bool primary;
        public Action onClick;
        public float pressedUntil;
        public bool enabled = true;
    }

    private class SettingRow
    {
        public RectTransform row;
        public RectTransform left;
        public RectTransform right;
        public Text valueText;
        public int id;
    }

    private Canvas mainCanvas;
    private Canvas hudCanvas;
    private RectTransform startRoot;
    private RectTransform pauseRoot;
    private RectTransform phoneRoot;
    private RectTransform settingsRoot;
    private RectTransform mapRoot;
    private RectTransform aboutRoot;
    private RectTransform mapTapRect;
    private readonly List<UiButton> mapButtons = new List<UiButton>();
    private readonly List<UiButton> aboutButtons = new List<UiButton>();
    private RectTransform[] mapMissionPins;
    private Text[] mapMissionNames;
    private RectTransform mapPlayerArrow;
    private Text playerCardName, playerCardRank, playerCardCash, playerCardClock;
    private Image playerCardBattery;
    private float mapRefreshTimer;

    private readonly System.Collections.Generic.List<UiButton> startButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> pauseButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> phoneButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> settingsButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<SettingRow> settingRows = new System.Collections.Generic.List<SettingRow>();
    private UiButton newGameButton, continueButton, sfxButton;
    private Text startSaveText;
    private Text pauseSavedText;
    private RectTransform[] phoneMissionRows;
    private Text[] phoneMissionNames, phoneMissionInfo, phoneMissionStatus;
    private Text phoneClock, phoneName, phoneStats, phoneRadioValue;
    private RectTransform phoneRadioRow;

    private RectTransform hudPauseRect, hudPhoneRect;
    private Image hudPauseBg, hudPhoneBg;

    private View view = View.None;
    private View settingsReturn = View.Start;
    private PlayerController player;
    private Camera cam;
    private float menuOrbitAngle = 205f;
    private float phoneRefreshTimer;
    private bool phoneBuiltInfo;
    private float lastVersionSeen = -1;

    public View CurrentView => view;

    private void Awake()
    {
        Instance = this;
        GameSettings.EnsureLoaded();
        BuildAll();
        TickManager.Register(SlowTick, 0.5f);
    }

    /// <summary>Slow periodic UI refresh driven by the single TickManager instead of a per-frame Update.</summary>
    private void SlowTick(float dt)
    {
        if (view == View.Start) RefreshStart();
        else if (view == View.Map) RefreshMap();
    }

    private void OnEnable()
    {
        GameFlow.StateChanged += OnGameStateChanged;
    }

    private void OnDisable()
    {
        GameFlow.StateChanged -= OnGameStateChanged;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        if (player != null) cam = Camera.main;
        OnGameStateChanged();
    }

    private void OnGameStateChanged()
    {
        if (GameFlow.State == GameState.Menu)
        {
            if (view != View.Settings) ShowView(View.Start);
            else settingsReturn = View.Start;
        }
        else if (GameFlow.State == GameState.Paused)
        {
            if (view != View.Settings) ShowView(View.Pause);
        }
        else
        {
            if (view != View.None) ShowView(View.None);
        }
        RefreshHudButtons();
    }

    /// <summary>Called by GameFlow right after the menu closes so the follow camera snaps behind the player.</summary>
    public void OnLeftMenu()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (cam == null) cam = Camera.main;
        if (cam != null && GameFlow.State == GameState.Playing) cam.fieldOfView = 62f;
    }

    // ---------------------------------------------------------------- view control

    private void ShowView(View v)
    {
        view = v;
        startRoot.gameObject.SetActive(v == View.Start);
        pauseRoot.gameObject.SetActive(v == View.Pause);
        phoneRoot.gameObject.SetActive(v == View.Phone);
        settingsRoot.gameObject.SetActive(v == View.Settings);
        if (mapRoot != null) mapRoot.gameObject.SetActive(v == View.Map);
        if (aboutRoot != null) aboutRoot.gameObject.SetActive(v == View.About);
        if (v == View.Start) RefreshStart();
        if (v == View.Pause) RefreshPause();
        if (v == View.Phone) RefreshPhone(true);
        if (v == View.Settings) RefreshSettings();
        if (v == View.Map) RefreshMap();
        RefreshHudButtons();
    }

    private void OpenSettings(View from)
    {
        settingsReturn = from;
        ShowView(View.Settings);
    }

    private void BackFromSettings()
    {
        if (settingsReturn == View.Start) ShowView(View.Start);
        else if (settingsReturn == View.Pause) ShowView(View.Pause);
        else if (settingsReturn == View.Phone) ShowView(View.Phone);
        else if (settingsReturn == View.Map) ShowView(View.Map);
        else if (settingsReturn == View.About) ShowView(View.About);
        else ShowView(View.None);
    }

    private void OpenPause()
    {
        if (!GameFlow.Playing || GameFlow.OverlayOpen) return;
        if (ShopMenuUI.IsOpen && ShopSystem.Instance != null) ShopSystem.Instance.CloseMenu();
        GameFlow.Pause();
        ShowView(View.Pause);
    }

    private void ResumeGame()
    {
        GameFlow.Resume();
        ShowView(View.None);
    }

    private void OpenPhone()
    {
        if (!GameFlow.Playing || view == View.Phone) return;
        if (ShopMenuUI.IsOpen && ShopSystem.Instance != null) ShopSystem.Instance.CloseMenu();
        if (!GameFlow.OverlayOpen) GameFlow.PushOverlay();
        ShowView(View.Phone);
    }

    /// <summary>Opens the phone from the world mission board (called by MissionSystem).</summary>
    public void OpenPhoneMenu() { OpenPhone(); }

    private void ClosePhone(bool popOverlay = true)
    {
        if (view != View.Phone) return;
        ShowView(View.None);
        if (popOverlay) GameFlow.PopOverlay();
    }

    private void QuitToMenu()
    {
        ShowView(View.None);
        GameFlow.ResetOverlays(); // clears the overlay count without re-showing a view
        GameFlow.QuitToMenu();
        ShowView(View.Start);
    }

    // ---------------------------------------------------------------- update / input

    private void Update()
    {
        if (GameSettings.Version != lastVersionSeen)
        {
            lastVersionSeen = GameSettings.Version;
            if (view == View.Settings) RefreshSettings();
        }
        if (GameFlow.GameplayInput) SessionClock.PlaySeconds += Time.unscaledDeltaTime;

        RefreshHudButtons();
        UpdateButtonVisuals();

        HandleKeys();

        Vector2 pos;
        if (UiTap.Pressed(out pos)) HandleTap(pos);

        if (view == View.Phone)
        {
            phoneRefreshTimer -= Time.unscaledDeltaTime;
            if (phoneRefreshTimer <= 0f)
            {
                phoneRefreshTimer = 0.25f;
                RefreshPhone(false);
            }
        }
    }

    private void HandleKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (view == View.Settings) { BackFromSettings(); Click(); return; }
            if (view == View.Phone) { ClosePhone(); Click(); return; }
            if (view == View.Map) { ShowView(View.Start); Click(); return; }
            if (view == View.About) { ShowView(View.Start); Click(); return; }
            if (GameFlow.State == GameState.Playing)
            {
                if (ShopMenuUI.IsOpen) return;   // the shop menu handles Esc itself
                if (GameFlow.OverlayCount > 0) return; // garage panel handles Esc itself
                OpenPause();
                Click();
                return;
            }
            if (GameFlow.State == GameState.Paused && view == View.Pause)
            {
                ResumeGame();
                Click();
                return;
            }
        }

        if (GameFlow.State == GameState.Menu && (view == View.Start || view == View.None))
        {
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (SaveSystem.HasSave) ContinueGame(); else StartNewGame();
                Click();
            }
        }

        if (GameFlow.GameplayInput && !ShopMenuUI.IsOpen && (kb.pKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
        {
            OpenPhone();
            Click();
        }
        if (GameFlow.GameplayInput && !ShopMenuUI.IsOpen && kb.backquoteKey.wasPressedThisFrame) { OpenPause(); Click(); }
    }

    private static void Click()
    {
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
    }

    private void HandleTap(Vector2 pos)
    {
        switch (view)
        {
            case View.Start:
                if (TapList(startButtons, pos)) return;
                if (GlassUI.Hit(mapTapRect, pos)) { ShowView(View.Map); Click(); return; }
                break;
            case View.Pause:
                if (TapList(pauseButtons, pos)) return;
                break;
            case View.Settings:
                if (TapList(settingsButtons, pos)) return;
                TapSettings(pos);
                break;
            case View.Phone:
                if (TapList(phoneButtons, pos)) return;
                TapPhone(pos);
                break;
            case View.Map:
                if (TapList(mapButtons, pos)) return;
                break;
            case View.About:
                if (TapList(aboutButtons, pos)) return;
                break;
            case View.None:
                if (hudCanvas.enabled)
                {
                    if (GlassUI.Hit(hudPauseRect, pos)) { OpenPause(); Click(); return; }
                    if (GlassUI.Hit(hudPhoneRect, pos)) { OpenPhone(); Click(); return; }
                }
                break;
        }
    }

    private bool TapList(System.Collections.Generic.List<UiButton> list, Vector2 pos)
    {
        for (int i = 0; i < list.Count; i++)
        {
            UiButton b = list[i];
            if (b.root == null || !b.root.gameObject.activeInHierarchy) continue;
            if (!GlassUI.Hit(b.root, pos)) continue;
            if (!b.enabled) { Click(); return true; }
            b.pressedUntil = Time.unscaledTime + 0.14f;
            Click();
            if (b.onClick != null) b.onClick();
            return true;
        }
        return false;
    }

    /// <summary>True when a screen tap is on one of the HUD quick buttons (touch controls ignore those taps).</summary>
    public static bool HudButtonsContain(Vector2 screenPos)
    {
        if (Instance == null || Instance.hudCanvas == null || !Instance.hudCanvas.enabled) return false;
        return GlassUI.Hit(Instance.hudPauseRect, screenPos) || GlassUI.Hit(Instance.hudPhoneRect, screenPos);
    }

    // ---------------------------------------------------------------- per-frame visuals

    private void RefreshHudButtons()
    {
        if (hudCanvas == null) return;
        bool show = GameFlow.Playing && GameFlow.OverlayCount == 0 && !ShopMenuUI.IsOpen;
        if (hudCanvas.enabled != show) hudCanvas.enabled = show;
        if (!show) return;
        ApplySafe(hudCanvas);
        bool pulse = hudPauseRect != null && hudPauseRect.localScale.x > 0.99f;
        if (pulse) { hudPauseRect.localScale = Vector3.one; hudPhoneRect.localScale = Vector3.one; }
    }

    private void UpdateButtonVisuals()
    {
        float now = Time.unscaledTime;
        AnimateList(startButtons, now);
        AnimateList(pauseButtons, now);
        AnimateList(phoneButtons, now);
        AnimateList(settingsButtons, now);
        AnimateList(mapButtons, now);
        AnimateList(aboutButtons, now);
    }

    private static void AnimateList(System.Collections.Generic.List<UiButton> list, float now)
    {
        for (int i = 0; i < list.Count; i++)
        {
            UiButton b = list[i];
            if (b.root == null) continue;
            bool pressed = now < b.pressedUntil;
            float s = pressed ? 0.965f : 1f;
            if (Mathf.Abs(b.root.localScale.x - s) > 0.001f) b.root.localScale = new Vector3(s, s, 1f);
            if (b.fill != null)
            {
                Color c = b.primary ? b.accent : b.baseFill;
                if (!b.enabled) c = new Color(0.3f, 0.33f, 0.42f, 0.45f);
                else if (pressed) c = b.primary ? Color.Lerp(b.accent, Color.white, 0.28f) : new Color(b.accent.r * 0.45f + 0.12f, b.accent.g * 0.45f + 0.12f, b.accent.b * 0.45f + 0.16f, 0.86f);
                b.fill.color = c;
            }
            if (b.label != null) b.label.color = b.enabled ? (b.primary ? Color.white : SoftWhite) : new Color(1f, 1f, 1f, 0.45f);
        }
    }

    private void LateUpdate()
    {
        if (GameFlow.State != GameState.Menu) return;
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        // Aerial golden-hour view over the live city fills the right half of the start menu,
        // while the left glass panel sits on top of the same live frame.
        menuOrbitAngle += Time.unscaledDeltaTime * 1.8f;
        float rad = menuOrbitAngle * Mathf.Deg2Rad;
        // v0.3.2: high 3/4 aerial view over the whole strip (sea on the right, boulevard and skyline centre), like the reference card.
        Vector3 desired = new Vector3(52f + Mathf.Sin(rad) * 12f, 124f, -326f + Mathf.Cos(rad) * 10f);
        Vector3 look = new Vector3(-78f, 2f, 86f);
        cam.transform.position = desired;
        cam.transform.rotation = Quaternion.LookRotation(look - desired, Vector3.up);
        cam.fieldOfView = 54f;
        cam.farClipPlane = Mathf.Max(cam.farClipPlane, 900f);
    }

    // ---------------------------------------------------------------- text refresh

    private void RefreshStart()
    {
        bool hasSave = SaveSystem.HasSave;
        newGameButton.enabled = true;
        continueButton.enabled = true;
        continueButton.label.text = hasSave
            ? "<size=44>PLAY</size>\n<size=19>CONTINUE STORY  |  ONLINE</size>"
            : "<size=44>PLAY</size>\n<size=19>START STORY  |  ONLINE</size>";
        if (sfxButton != null && sfxButton.icon != null)
        {
            bool sfxOn = GameSettings.SfxVolume > 0.01f;
            Sprite s = sfxOn ? GlassUI.SpeakerIcon : GlassUI.MuteIcon;
            if (sfxButton.icon.sprite != s) sfxButton.icon.sprite = s;
            Color ic = sfxOn ? new Color(0.86f, 0.94f, 1f, 0.96f) : new Color(1f, 0.50f, 0.44f, 0.96f);
            if (sfxButton.icon.color != ic) sfxButton.icon.color = ic;
        }
        if (hasSave) startSaveText.text = "SAVE:   " + SaveSystem.PeekSummary();
        else startSaveText.text = "NO SAVE YET  ·  PROGRESS SAVES AT THE SAFEHOUSE, MISSIONS AND PAUSE";

        // Live player card: cash, rank from progress, world clock and battery.
        int cash = MoneySystem.Instance != null ? MoneySystem.Instance.Cash : (SaveSystem.Current != null ? SaveSystem.Current.cash : 0);
        playerCardCash.text = "$" + cash.ToString("N0");
        int done = MissionSystem.Instance != null ? MissionSystem.Instance.CompletedCount : 0;
        int tokens = PickupSystem.Instance != null ? PickupSystem.Instance.TokenCount : 0;
        int rank = 1 + done * 3 + tokens + Mathf.Clamp((int)(SessionClock.PlaySeconds / 180f), 0, 60);
        playerCardRank.text = "RANK " + rank;
        WorldAtmosphere atmo = WorldAtmosphere.Instance;
        playerCardClock.text = atmo != null ? Clock12(atmo.TimeOfDay) : "09:05 AM";
        float battery = Mathf.Clamp01(SystemInfo.batteryLevel >= 0f ? SystemInfo.batteryLevel : 0.8f);
        playerCardBattery.rectTransform.sizeDelta = new Vector2(Mathf.Max(4f, 30f * battery), 12f);
    }

    private static string Clock12(float hour)
    {
        int h = Mathf.FloorToInt(hour) % 24;
        int m = Mathf.FloorToInt((hour - Mathf.Floor(hour)) * 60f);
        string suffix = h >= 12 ? "PM" : "AM";
        int h12 = h % 12; if (h12 == 0) h12 = 12;
        return h12.ToString("00") + ":" + m.ToString("00") + " " + suffix;
    }

    private void RefreshMap()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (mapPlayerArrow != null && player != null)
        {
            Vector3 p = player.InCar && player.car != null ? player.car.transform.position : player.transform.position;
            float u = Mathf.InverseLerp(MinimapHUD.WorldMinX, MinimapHUD.WorldMinX + MinimapHUD.WorldW, p.x);
            float v = Mathf.InverseLerp(-520f, 700f, p.z);
            mapPlayerArrow.anchoredPosition = new Vector2((u - 0.5f) * 1300f, (v - 0.5f) * 760f);
            if (cam == null) cam = Camera.main;
            if (cam != null) mapPlayerArrow.localRotation = Quaternion.Euler(0f, 0f, -cam.transform.eulerAngles.y);
        }
        if (mapMissionNames != null && MissionSystem.Instance != null)
        {
            for (int i = 0; i < mapMissionNames.Length; i++)
            {
                bool done = MissionSystem.Instance.IsDone(i);
                bool active = MissionSystem.Instance.ActiveIndex == i;
                mapMissionNames[i].color = active ? Gold : (done ? Mint : SoftWhite);
            }
        }
    }

    private void RefreshPause()
    {
        pauseSavedText.text = "PROGRESS SAVED  ·  " + (MoneySystem.Instance != null ? "$" + MoneySystem.Instance.Cash : "");
    }

    // ---------------------------------------------------------------- settings

    private void TapSettings(Vector2 pos)
    {
        for (int i = 0; i < settingRows.Count; i++)
        {
            SettingRow r = settingRows[i];
            bool left = GlassUI.Hit(r.left, pos);
            bool right = GlassUI.Hit(r.right, pos);
            bool row = GlassUI.Hit(r.row, pos);
            if (!left && !right && !row) continue;
            StepSetting(r.id, left ? -1 : 1);
            r.valueText.color = Gold;
            return;
        }
    }

    private void StepSetting(int id, int dir)
    {
        switch (id)
        {
            case 0: GameSettings.CycleQuality(dir); break;
            case 1: GameSettings.SetMusicVolume(GameSettings.MusicVolume + dir * 0.1f); break;
            case 2: GameSettings.SetSfxVolume(GameSettings.SfxVolume + dir * 0.1f); break;
            case 3: GameSettings.SetLookSensitivity(GameSettings.LookSensitivity + dir * 0.1f); break;
            case 4: GameSettings.ToggleInvertLook(); break;
            case 5: GameSettings.SetTouchScale(GameSettings.TouchScale + dir * 0.05f); break;
            case 6: GameSettings.CycleTouchLayout(dir); break;
            case 7: GameSettings.ToggleRadio(); break;
            case 8: GameSettings.TogglePerfOverlay(); break;
        }
        RefreshSettings();
    }

    private static string Bar(float v, int segments = 10)
    {
        int on = Mathf.RoundToInt(Mathf.Clamp01(v) * segments);
        var sb = new System.Text.StringBuilder(segments * 2 + 8);
        sb.Append("<color=#FFD24C>");
        for (int i = 0; i < segments; i++) sb.Append(i < on ? '■' : '□');
        sb.Append("</color>  ").Append(Mathf.RoundToInt(v * 100f)).Append('%');
        return sb.ToString();
    }

    private void RefreshSettings()
    {
        for (int i = 0; i < settingRows.Count; i++)
        {
            SettingRow r = settingRows[i];
            string v;
            switch (r.id)
            {
                case 0: v = GameSettings.QualityNames[GameSettings.Quality]; break;
                case 1: v = Bar(GameSettings.MusicVolume); break;
                case 2: v = Bar(GameSettings.SfxVolume); break;
                case 3: v = GameSettings.LookSensitivity.ToString("0.0") + "x"; break;
                case 4: v = GameSettings.InvertLook ? "ON" : "OFF"; break;
                case 5: v = Mathf.RoundToInt(GameSettings.TouchScale * 100f).ToString() + "%"; break;
                case 6: v = GameSettings.TouchLayout == 0 ? "STICK LEFT" : "STICK RIGHT"; break;
                case 7: v = GameSettings.RadioOn ? "ON" : "OFF"; break;
                case 8: v = GameSettings.PerfOverlay ? "ON" : "OFF"; break;
                default: v = ""; break;
            }
            r.valueText.text = v;
            r.valueText.color = SoftWhite;
        }
    }

    // ---------------------------------------------------------------- phone

    private void TapPhone(Vector2 pos)
    {
        if (phoneRadioRow != null && GlassUI.Hit(phoneRadioRow, pos))
        {
            if (AudioDirector.Instance != null) AudioDirector.Instance.NextStation();
            RefreshPhone(true);
            return;
        }
        if (phoneMissionRows != null)
        {
            for (int i = 0; i < phoneMissionRows.Length; i++)
            {
                if (phoneMissionRows[i] == null || !phoneMissionRows[i].gameObject.activeInHierarchy) continue;
                if (!GlassUI.Hit(phoneMissionRows[i], pos)) continue;
                if (MissionSystem.Instance != null)
                {
                    int idx = i;
                    ClosePhone();
                    if (!MissionSystem.Instance.StartMission(idx, true))
                        HudNotify.Show("FINISH THE ACTIVE MISSION FIRST", Coral, 2.5f);
                }
                return;
            }
        }
    }

    private void RefreshPhone(bool full)
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return;
        WorldAtmosphere atmo = WorldAtmosphere.Instance;
        AudioDirector audio = AudioDirector.Instance;
        string where = atmo != null ? atmo.DistrictName(player.transform.position) : "VICE CITY";
        phoneClock.text = (atmo != null ? atmo.ClockText : "18:00") + "  ·  " + where + "  ·  " + (atmo != null ? atmo.WeatherText : "CLEAR");
        phoneName.text = "VICE RUNNER";
        ShopSystem shop = ShopSystem.Instance;
        PlayerOutfit outfit = shop != null ? shop.Outfit : null;
        string outfitName = outfit != null ? PlayerOutfit.Outfits[outfit.Current].name : "TEAL JACKET";
        WeaponSystem ws = WeaponSystem.Instance;
        WantedSystem wanted = WantedSystem.Instance;
        int stars = wanted != null ? wanted.Stars : 0;
        phoneStats.text =
            "STYLE        " + outfitName + "\n" +
            "CASH         $" + (MoneySystem.Instance != null ? MoneySystem.Instance.Cash : 0) + "\n" +
            "WANTED       " + (stars > 0 ? new string('★', stars) + new string('☆', WantedSystem.MaxStars - stars) : "CLEAN") + "\n" +
            "WEAPON       " + (ws != null ? ws.CurrentWeaponName : "PISTOL") + "\n" +
            "MISSIONS     " + (MissionSystem.Instance != null ? MissionSystem.Instance.CompletedCount : 0) + " / 5\n" +
            "VICE TOKENS  " + (PickupSystem.Instance != null ? PickupSystem.Instance.TokenCount : 0) + " / 24\n" +
            "PLAY TIME    " + ((int)SessionClock.PlaySeconds / 60).ToString("00") + ":" + ((int)SessionClock.PlaySeconds % 60).ToString("00");
        if (phoneRadioValue != null) phoneRadioValue.text = audio != null ? audio.StationName : "OFF";

        if (phoneMissionNames != null && MissionSystem.Instance != null)
        {
            MissionSystem ms = MissionSystem.Instance;
            for (int i = 0; i < 5 && i < phoneMissionNames.Length; i++)
            {
                phoneMissionNames[i].text = MissionSystem.MissionName(i);
                bool done = ms.IsDone(i);
                bool active = ms.ActiveIndex == i;
                phoneMissionStatus[i].text = active ? "ACTIVE" : (done ? "DONE" : "START");
                phoneMissionStatus[i].color = active ? Gold : (done ? Mint : Ice);
                phoneMissionInfo[i].text = "$" + ms.MissionReward(i) + (done ? " REPLAY" : "") + "  ·  " + MissionSystem.MissionBrief(i);
                phoneMissionRows[i].gameObject.SetActive(true);
            }
        }
    }

    private void StartNewGame()
    {
        if (LoadingScreen.Instance != null && LoadingScreen.Instance.Busy) return;
        if (LoadingScreen.Instance != null)
        {
            // v0.3.5: branded loading screen between the menu and the world.
            LoadingScreen.Instance.LoadIntoGame(GameFlow.StartNewGame);
            return;
        }
        GameFlow.StartNewGame();
        ShowView(View.None);
    }

    private void ContinueGame()
    {
        if (LoadingScreen.Instance != null && LoadingScreen.Instance.Busy) return;
        if (!SaveSystem.HasSave) { StartNewGame(); return; }
        if (LoadingScreen.Instance != null)
        {
            LoadingScreen.Instance.LoadIntoGame(GameFlow.ContinueGame);
            return;
        }
        GameFlow.ContinueGame();
        ShowView(View.None);
    }

    // ---------------------------------------------------------------- build: helpers

    private static void RemoveAllChildren(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
    }

    private UiButton MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
        Color accent, bool primary, int fontSize, Action onClick)
    {
        var b = new UiButton();
        b.accent = accent;
        b.primary = primary;
        b.baseFill = new Color(0.10f, 0.13f, 0.25f, 0.62f);
        b.onClick = onClick;

        b.root = GlassUI.Rect(name + "_Root", parent, anchor, pivot, pos, size);
        var shadow = GlassUI.Image(b.root, "Shadow", GlassUI.RoundFill, new Color(0f, 0f, 0.03f, 0.35f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), size + new Vector2(8f, 10f));
        shadow.transform.SetAsFirstSibling();
        b.fill = GlassUI.Image(b.root, "Fill", GlassUI.RoundFill, primary ? accent : b.baseFill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        b.fill.raycastTarget = true;
        GlassUI.Image(b.root, "Sheen", GlassUI.RoundFill, new Color(1f, 1f, 1f, primary ? 0.20f : 0.08f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(size.x - 10f, Mathf.Min(34f, size.y * 0.42f)));
        GlassUI.Image(b.root, "TopLine", GlassUI.RoundFill, new Color(1f, 1f, 1f, primary ? 0.55f : 0.34f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(size.x - 40f, 3f));
        b.stroke = GlassUI.Image(b.root, "Stroke", GlassUI.RoundStroke, primary ? new Color(1f, 1f, 1f, 0.55f) : new Color(accent.r, accent.g, accent.b, 0.72f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        b.label = GlassUI.Text(b.root, "Label", text, fontSize, SoftWhite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter);
        return b;
    }

    private static void ApplySafe(Canvas c)
    {
        if (c == null) return;
        Transform safe = c.transform.Find("SafeArea");
        if (safe == null) return;
        var rt = (RectTransform)safe;
        Rect sa = Screen.safeArea;
        float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        rt.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
        rt.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ---------------------------------------------------------------- build: everything

    private void BuildAll()
    {
        mainCanvas = GlassUI.MakeCanvas(transform, "MenuCanvas", 300);
        RectTransform mainSafe = GlassUI.FullRect("MainRoot", mainCanvas.transform);

        BuildStart(mainSafe);
        BuildPause(mainSafe);
        BuildSettings(mainSafe);
        BuildPhone(mainSafe);
        BuildMap(mainSafe);
        BuildAbout(mainSafe);
        BuildHudButtons();

        startRoot.gameObject.SetActive(false);
        pauseRoot.gameObject.SetActive(false);
        settingsRoot.gameObject.SetActive(false);
        phoneRoot.gameObject.SetActive(false);
        hudCanvas.enabled = false;
    }

    private void BuildStart(RectTransform root)
    {
        startRoot = GlassUI.FullRect("StartMenu", root);
        RectTransform full = startRoot;

        // ---- LEFT HALF: dark liquid-glass panel over the live aerial city view on the right.
        const float panelW = 760f;
        RectTransform left = GlassUI.Rect("LeftPanel", full, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(panelW, 1080f));
        GlassUI.Image(left, "BackFill", null, new Color(0.022f, 0.028f, 0.075f, 0.93f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(panelW, 1080f));
        GlassUI.Image(left, "GlowPink", GlassUI.SoftCircle, new Color(0.95f, 0.25f, 0.60f, 0.20f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-120f, 140f), new Vector2(720f, 720f)).type = Image.Type.Simple;
        GlassUI.Image(left, "GlowCyan", GlassUI.SoftCircle, new Color(0.20f, 0.75f, 1f, 0.16f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(-140f, -120f), new Vector2(760f, 760f)).type = Image.Type.Simple;
        // Neon edge line that separates the glass panel from the live map view.
        GlassUI.Image(left, "EdgePink", null, new Color(1f, 0.35f, 0.72f, 0.85f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(4f, 1080f));
        GlassUI.Image(left, "EdgeCyan", null, new Color(0.35f, 0.85f, 1f, 0.55f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(7f, 0f), new Vector2(10f, 1080f));

        // ---- logo
        GlassUI.Text(left, "Logo1", "grand theft", 54, Color.white, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(panelW * 0.5f, -54f), new Vector2(600f, 60f), TextAnchor.MiddleCenter, true, FontStyle.Bold);
        GlassUI.Text(left, "Logo2", "auto", 66, Color.white, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(panelW * 0.5f + 74f, -108f), new Vector2(300f, 74f), TextAnchor.MiddleRight, true, FontStyle.Bold);
        // v0.3.2: pink-to-violet "VI" with a warm offset shadow, like the reference logo.
        var viShadow = GlassUI.Text(left, "LogoVI_Shadow", "VI", 132, new Color(1f, 0.52f, 0.22f, 0.95f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(panelW * 0.5f + 76f, -152f), new Vector2(240f, 130f), TextAnchor.MiddleLeft, false, FontStyle.Bold);
        viShadow.rectTransform.anchoredPosition = new Vector2(panelW * 0.5f + 84f, -156f);
        var vi = GlassUI.Text(left, "LogoVI", "VI", 132, new Color(1f, 0.40f, 0.74f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(panelW * 0.5f + 76f, -148f), new Vector2(240f, 130f), TextAnchor.MiddleLeft, false, FontStyle.Bold);
        var viOutline = vi.gameObject.AddComponent<Outline>();
        viOutline.effectColor = new Color(0.30f, 0.06f, 0.46f, 0.95f); viOutline.effectDistance = new Vector2(4f, -4f);
        GlassUI.Text(left, "MobileEdition", "M O B I L E   E D I T I O N", 21, Ice, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(panelW * 0.5f, -278f), new Vector2(600f, 28f), TextAnchor.MiddleCenter);

        // ---- player card (avatar, name, rank, money, clock / battery)
        RectTransform card = GlassUI.GlassPanel(left, "PlayerCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -322f), new Vector2(680f, 112f), new Color(0.08f, 0.10f, 0.22f, 0.66f), 0.32f);
        RectTransform avatar = GlassUI.Rect("Avatar", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(76f, 76f));
        var avBg = avatar.gameObject.AddComponent<Image>(); avBg.sprite = GlassUI.RoundFill; avBg.type = Image.Type.Sliced; avBg.color = new Color(0.30f, 0.64f, 0.92f, 1f); avBg.raycastTarget = false;
        GlassUI.Image(avatar, "AvPink", null, new Color(1f, 0.40f, 0.62f, 0.45f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(76f, 34f));
        GlassUI.Text(avatar, "AvLetter", "J", 46, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(70f, 60f), TextAnchor.MiddleCenter, true, FontStyle.Bold);
        playerCardName = GlassUI.Text(card, "Name", "JASON_01", 32, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -22f), new Vector2(300f, 38f), TextAnchor.MiddleLeft);
        playerCardRank = GlassUI.Text(card, "Rank", "RANK 24", 21, new Color(0.80f, 0.86f, 0.96f, 0.9f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(114f, -62f), new Vector2(260f, 28f), TextAnchor.MiddleLeft, true, FontStyle.Normal);
        playerCardCash = GlassUI.Text(card, "Cash", "$1,250,000", 32, new Color(0.45f, 0.95f, 0.60f, 1f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 16f), new Vector2(300f, 38f), TextAnchor.MiddleRight);
        // Clock and battery in the top right of the card.
        playerCardClock = GlassUI.Text(card, "Clock", "09:05 AM", 20, new Color(0.92f, 0.95f, 1f, 0.92f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(150f, 26f), TextAnchor.MiddleRight, true, FontStyle.Normal);
        // v0.3.2: battery sits left of the clock with a clear gap (it used to overlap the time).
        RectTransform bat = GlassUI.Rect("CardBattery", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-228f, -27f), new Vector2(46f, 22f));
        var batBg = bat.gameObject.AddComponent<Image>(); batBg.sprite = GlassUI.RoundFill; batBg.type = Image.Type.Sliced; batBg.color = new Color(0.04f, 0.06f, 0.14f, 0.8f); batBg.raycastTarget = false;
        GlassUI.Image(bat, "BatStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.7f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 22f));
        playerCardBattery = GlassUI.Image(bat, "BatFill", GlassUI.RoundFill, new Color(0.86f, 0.95f, 1f, 0.95f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(30f, 12f));

        // ---- big gradient PLAY button
        Action playAction = delegate { if (SaveSystem.HasSave) ContinueGame(); else StartNewGame(); };
        continueButton = MakeButton(left, "Play", "PLAY\n<size=19>CONTINUE STORY  |  ONLINE</size>", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -452f), new Vector2(680f, 118f), new Color(1f, 0.32f, 0.62f, 0.96f), true, 44, playAction);
        // Gradient look: warm orange wash on the right half + pink outer glow.
        continueButton.fill.color = new Color(1f, 0.32f, 0.62f, 0.96f);
        // v0.3.5: the warm gradient sits under the label (sibling index 2, right after Shadow and Fill) so the text stays crisp.
        var gradWarm = GlassUI.Image(continueButton.root, "GradWarm", GlassUI.RoundFill, new Color(1f, 0.56f, 0.24f, 0.62f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(360f, 110f));
        gradWarm.transform.SetSiblingIndex(2);
        GlassUI.Image(continueButton.root, "Glow", GlassUI.RoundStroke, new Color(1f, 0.35f, 0.62f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 138f));
        var playTri = GlassUI.Image(continueButton.root, "PlayTri", GlassUI.Arrow, new Color(1f, 1f, 1f, 0.96f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(46f, 46f));
        playTri.type = Image.Type.Simple; playTri.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        SetLeftLabel(continueButton, 112f, 540f, 104f);
        startButtons.Add(continueButton);

        // ---- SETTINGS and ABOUT buttons
        UiButton settingsButton = MakeButton(left, "SettingsStart", "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -590f), new Vector2(680f, 92f), new Color(0.72f, 0.58f, 1f, 0.95f), false, 36, delegate { OpenSettings(View.Start); });
        GlassUI.Image(settingsButton.root, "Gear", GlassUI.CircleRing, Ice, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 0f), new Vector2(48f, 48f)).type = Image.Type.Simple;
        GlassUI.Image(settingsButton.root, "GearHub", GlassUI.Disc, Ice, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 0f), new Vector2(16f, 16f)).type = Image.Type.Simple;
        settingsButton.label.text = "<size=34>SETTINGS</size>\n<size=17><color=#B8C2DA>CONTROLS, AUDIO & GRAPHICS</color></size>";
        SetLeftLabel(settingsButton, 102f, 560f, 84f);
        startButtons.Add(settingsButton);

        UiButton aboutButton = MakeButton(left, "AboutStart", "", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -698f), new Vector2(680f, 92f), new Color(0.42f, 0.60f, 1f, 0.95f), false, 36, delegate { ShowView(View.About); });
        GlassUI.Image(aboutButton.root, "Shield", GlassUI.RoundStroke, Ice, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 0f), new Vector2(44f, 50f));
        GlassUI.Text(aboutButton.root, "Info", "i", 30, Ice, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(58f, 1f), new Vector2(30f, 36f), TextAnchor.MiddleCenter);
        aboutButton.label.text = "<size=34>ABOUT</size>\n<size=17><color=#B8C2DA>GAME INFO, CREDITS & VERSION</color></size>";
        SetLeftLabel(aboutButton, 102f, 560f, 84f);
        startButtons.Add(aboutButton);

        // ---- bottom row (v0.3.5): sound toggle (round, real speaker icon) + NEW GAME button.
        // The old STORE / SOCIAL CLUB pills only showed a toast, so they are gone.
        sfxButton = MakeRoundStartButton(left, new Vector2(-311f, -818f), 58f, Ice, GlassUI.SpeakerIcon, "Sound", delegate { float v = GameSettings.SfxVolume > 0.01f ? 0f : 0.85f; GameSettings.SetSfxVolume(v); RefreshStart(); });
        newGameButton = MakeButton(left, "NewGame", "NEW GAME", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(31f, -818f), new Vector2(618f, 58f), new Color(0.28f, 0.86f, 1f, 0.9f), false, 25, StartNewGame);
        startButtons.Add(newGameButton);
        startSaveText = GlassUI.Text(left, "SaveSummary", "", 17, new Color(0.86f, 0.90f, 1f, 0.78f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -900f), new Vector2(680f, 24f), TextAnchor.MiddleCenter, true, FontStyle.Normal);
        GlassUI.Text(left, "Footer", "v" + Application.version + "  ·  TOUCH · KEYBOARD · GAMEPAD  ·  MADE FOR IPHONE 15 PRO+", 15, new Color(1f, 1f, 1f, 0.45f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -952f), new Vector2(680f, 22f), TextAnchor.MiddleCenter, true, FontStyle.Normal);

        // ---- RIGHT HALF: live aerial city view with pins, compass and the tap-to-expand map pill.
        mapTapRect = GlassUI.Rect("MapTapArea", full, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1160f, 1200f));
        BuildMapPins(full);
        BuildCompass(full);
        RectTransform expand = GlassUI.Rect("ExpandPill", full, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-230f, 30f), new Vector2(360f, 46f));
        var exFill = expand.gameObject.AddComponent<Image>(); exFill.sprite = GlassUI.RoundFill; exFill.type = Image.Type.Sliced; exFill.color = new Color(0.04f, 0.06f, 0.14f, 0.62f); exFill.raycastTarget = false;
        GlassUI.Image(expand, "ExStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.42f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 46f));
        GlassUI.Text(expand, "Txt", "TAP TO EXPAND MAP", 22, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(340f, 32f), TextAnchor.MiddleCenter);
    }

    private static void SetLeftLabel(UiButton b, float x, float w, float h)
    {
        RectTransform rt = b.label.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(w, h);
        b.label.alignment = TextAnchor.MiddleLeft;
    }

    private static void HudNotifyShow(string text)
    {
        HudNotify.Show(text, Color.white, 2.5f);
    }

    private UiButton MakeRoundStartButton(Transform parent, Vector2 pos, float d, Color accent, Sprite icon, string name, Action onClick)
    {
        var b = new UiButton();
        b.accent = accent; b.baseFill = new Color(0.08f, 0.10f, 0.22f, 0.66f); b.onClick = onClick;
        b.root = GlassUI.Rect("Round_" + name, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(d, d));
        b.fill = GlassUI.Image(b.root, "Fill", GlassUI.Disc, b.baseFill, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d));
        b.fill.type = Image.Type.Simple; b.fill.raycastTarget = true;
        b.stroke = GlassUI.Image(b.root, "Stroke", GlassUI.CircleRing, new Color(1f, 1f, 1f, 0.72f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d));
        b.stroke.type = Image.Type.Simple;
        b.icon = GlassUI.Image(b.root, "Icon", icon, new Color(0.86f, 0.94f, 1f, 0.96f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d * 0.56f, d * 0.56f));
        b.icon.type = Image.Type.Simple;
        startButtons.Add(b);
        return b;
    }

    private void BuildMapPins(RectTransform full)
    {
        // Decorative markers over the live aerial view: mission star, gun shop, home, car, marina, boutiques.
        Color[] colors = { Gold, new Color(0.25f, 0.80f, 1f), Violet, Pink, new Color(1f, 0.62f, 0.25f), Mint };
        string[] glyphs = { "★", "G", "H", "C", "P", "B" };
        Vector2[] pos = { new Vector2(-520f, 90f), new Vector2(-300f, 40f), new Vector2(-660f, -40f), new Vector2(-380f, -170f), new Vector2(-740f, -250f), new Vector2(-180f, -230f) };
        RectTransform layer = GlassUI.Rect("MapPins", full, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1160f, 1080f));
        for (int i = 0; i < colors.Length; i++)
        {
            RectTransform pin = GlassUI.Rect("Pin" + i, layer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(52f, 52f));
            GlassUI.Image(pin, "Shadow", GlassUI.SoftCircle, new Color(0f, 0f, 0.02f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(84f, 84f)).type = Image.Type.Simple;
            GlassUI.Image(pin, "Fill", GlassUI.Disc, new Color(0.05f, 0.07f, 0.16f, 0.88f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f)).type = Image.Type.Simple;
            GlassUI.Image(pin, "Ring", GlassUI.CircleRing, colors[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f)).type = Image.Type.Simple;
            GlassUI.Text(pin, "Glyph", glyphs[i], 24, colors[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(52f, 40f), TextAnchor.MiddleCenter);
        }
    }

    private void BuildCompass(RectTransform full)
    {
        RectTransform compass = GlassUI.Rect("Compass", full, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-150f, 130f), new Vector2(150f, 150f));
        GlassUI.Image(compass, "Ring", GlassUI.CircleRing, new Color(1f, 1f, 1f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f)).type = Image.Type.Simple;
        GlassUI.Image(compass, "RingIn", GlassUI.CircleRing, new Color(1f, 1f, 1f, 0.30f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f)).type = Image.Type.Simple;
        GlassUI.Image(compass, "VLine", null, new Color(1f, 1f, 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 140f));
        GlassUI.Image(compass, "HLine", null, new Color(1f, 1f, 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 2f));
        GlassUI.Image(compass, "Needle", GlassUI.Arrow, new Color(1f, 0.42f, 0.70f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(14f, 54f)).type = Image.Type.Simple;
        GlassUI.Text(compass, "N", "N", 24, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(40f, 28f), TextAnchor.MiddleCenter);
        GlassUI.Text(compass, "S", "S", 20, new Color(1f, 1f, 1f, 0.8f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(40f, 24f), TextAnchor.MiddleCenter);
        GlassUI.Text(compass, "E", "E", 20, new Color(1f, 1f, 1f, 0.8f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-8f, 0f), new Vector2(36f, 24f), TextAnchor.MiddleCenter);
        GlassUI.Text(compass, "W", "W", 20, new Color(1f, 1f, 1f, 0.8f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, 0f), new Vector2(36f, 24f), TextAnchor.MiddleCenter);
    }

    private void BuildMap(RectTransform root)
    {
        mapRoot = GlassUI.FullRect("MapView", root);
        RectTransform full = mapRoot;
        var dim = GlassUI.Image(full, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.82f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(full, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.16f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-520f, 120f), new Vector2(980f, 980f)).type = Image.Type.Simple;
        GlassUI.Image(full, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.16f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(540f, -120f), new Vector2(960f, 960f)).type = Image.Type.Simple;

        RectTransform panel = GlassUI.GlassPanel(full, "MapPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -8f), new Vector2(1380f, 930f), GlassTint, 0.44f);
        GlassUI.Image(panel, "Accent", GlassUI.RoundFill, Pink, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -26f), new Vector2(10f, 40f));
        GlassUI.Text(panel, "Title", "VICE CITY MAP", 42, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(62f, -22f), new Vector2(600f, 48f), TextAnchor.MiddleLeft);
        GlassUI.Text(panel, "Sub", "TAP A MISSION PIN TO START IT", 20, Gold, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -34f), new Vector2(520f, 28f), TextAnchor.MiddleRight);

        // Map image: the same live map texture as the minimap, cropped to the whole city.
        RectTransform mapArea = GlassUI.Rect("MapArea", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(1300f, 760f));
        var areaMask = mapArea.gameObject.AddComponent<Image>(); areaMask.sprite = GlassUI.RoundFill; areaMask.type = Image.Type.Sliced; areaMask.color = new Color(0.03f, 0.05f, 0.11f, 0.95f); areaMask.raycastTarget = false;
        var mask = mapArea.gameObject.AddComponent<Mask>(); mask.showMaskGraphic = true;
        var mapImgGo = new GameObject("MapImage", typeof(RectTransform));
        mapImgGo.transform.SetParent(mapArea, false);
        var mrt = (RectTransform)mapImgGo.transform;
        mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.offsetMin = Vector2.zero; mrt.offsetMax = Vector2.zero;
        var raw = mapImgGo.AddComponent<RawImage>();
        raw.raycastTarget = false; raw.color = new Color(1f, 1f, 1f, 0.98f);
        raw.texture = MinimapHUD.Instance != null ? MinimapHUD.Instance.MapTexture : null;
        if (raw.texture == null)
        {
            var mh = FindAnyObjectByType<MinimapHUD>();
            if (mh != null) raw.texture = mh.MapTexture;
        }
        // Only show the playable part of the map texture (z -520 .. 700) so it fills the wide panel.
        float v0 = (-520f - MinimapHUD.WorldMinZ) / MinimapHUD.WorldH;
        float v1 = (700f - MinimapHUD.WorldMinZ) / MinimapHUD.WorldH;
        raw.uvRect = new Rect(0f, v0, 1f, v1 - v0);

        // Mission pins.
        float mapW = 1300f, mapH = 760f;
        mapMissionPins = new RectTransform[5];
        mapMissionNames = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            Vector3 wp = MissionSystem.MissionPinPosition(i);
            float u = Mathf.InverseLerp(MinimapHUD.WorldMinX, MinimapHUD.WorldMinX + MinimapHUD.WorldW, wp.x);
            float v = Mathf.InverseLerp(-520f, 700f, wp.z);
            Vector2 p = new Vector2((u - 0.5f) * mapW, (v - 0.5f) * mapH);
            RectTransform pin = GlassUI.Rect("MissionPin" + i, mapArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), p, new Vector2(52f, 52f));
            GlassUI.Image(pin, "Shadow", GlassUI.SoftCircle, new Color(0f, 0f, 0.02f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(82f, 82f)).type = Image.Type.Simple;
            GlassUI.Image(pin, "Fill", GlassUI.Disc, new Color(0.05f, 0.07f, 0.16f, 0.9f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f)).type = Image.Type.Simple;
            GlassUI.Image(pin, "Ring", GlassUI.CircleRing, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f)).type = Image.Type.Simple;
            GlassUI.Text(pin, "Num", (i + 1).ToString(), 24, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(52f, 40f), TextAnchor.MiddleCenter);
            mapMissionPins[i] = pin;
            var btn = new UiButton { root = pin, onClick = MakeMissionStarter(i) };
            mapButtons.Add(btn);
        }
        // Player arrow.
        mapPlayerArrow = GlassUI.Rect("MapPlayer", mapArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f));
        GlassUI.Image(mapPlayerArrow, "Arrow", GlassUI.Arrow, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f)).type = Image.Type.Simple;

        // Legend / mission list under the map.
        for (int i = 0; i < 5; i++)
        {
            mapMissionNames[i] = GlassUI.Text(panel, "MissionLabel" + i, (i + 1) + "  " + MissionSystem.MissionName(i), 22, SoftWhite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f + i * 252f, -866f), new Vector2(246f, 30f), TextAnchor.MiddleLeft, true, FontStyle.Normal);
        }

        UiButton close = MakeButton(panel, "CloseMap", "CLOSE MAP", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -56f), new Vector2(180f, 46f), Ice, false, 22, delegate { ShowView(View.Start); });
        close.root.anchoredPosition = new Vector2(-36f, -66f);
        mapButtons.Add(close);
        mapRoot.gameObject.SetActive(false);
    }

    private Action MakeMissionStarter(int index)
    {
        return delegate
        {
            if (MissionSystem.Instance != null && MissionSystem.Instance.HasActive) { HudNotifyShow("FINISH THE ACTIVE MISSION FIRST"); return; }
            if (!GameFlow.Playing)
            {
                bool cont = SaveSystem.HasSave;
                if (LoadingScreen.Instance != null && LoadingScreen.Instance.Busy) return;
                if (LoadingScreen.Instance != null)
                {
                    int idx = index;
                    bool c = cont;
                    ShowView(View.None);
                    LoadingScreen.Instance.LoadIntoGame(delegate
                    {
                        if (c) GameFlow.ContinueGame(); else GameFlow.StartNewGame();
                        if (MissionSystem.Instance != null) MissionSystem.Instance.StartMission(idx, true);
                    });
                    return;
                }
                if (cont) GameFlow.ContinueGame(); else GameFlow.StartNewGame();
            }
            if (MissionSystem.Instance != null)
            {
                ShowView(View.None);
                MissionSystem.Instance.StartMission(index, true);
            }
        };
    }

    private void BuildAbout(RectTransform root)
    {
        aboutRoot = GlassUI.FullRect("AboutView", root);
        var dim = GlassUI.Image(aboutRoot, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.78f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(aboutRoot, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380f, 100f), new Vector2(880f, 880f)).type = Image.Type.Simple;
        GlassUI.Image(aboutRoot, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(420f, -140f), new Vector2(860f, 860f)).type = Image.Type.Simple;
        RectTransform panel = GlassUI.GlassPanel(aboutRoot, "AboutPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 760f), GlassTint, 0.46f);
        GlassUI.Image(panel, "Accent", GlassUI.RoundFill, Ice, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -36f), new Vector2(10f, 48f));
        GlassUI.Text(panel, "Title", "ABOUT", 50, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -30f), new Vector2(400f, 56f), TextAnchor.MiddleLeft);
        GlassUI.Text(panel, "Sub", "VICE CITY  ·  v" + Application.version, 22, Dim, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -44f), new Vector2(420f, 30f), TextAnchor.MiddleRight);
        GlassUI.Text(panel, "Body",
            "GTA VI MOBILE  ·  VICE CITY\n\n" +
            "An open-world Vice City sandbox for iPhone 15 Pro and newer.\n" +
            "5 story missions, 24 hidden Vice Tokens, a garage, shops, a\n" +
            "phone, day and night, weather, radio, traffic, pedestrians,\n" +
            "police and a wanted level.\n\n" +
            "GRAPHICS  URP 17 forward+  ·  Metal  ·  dynamic resolution\n" +
            "60 FPS performance / balanced modes and a 30 FPS high-fidelity mode\n" +
            "LOD groups  ·  baked occlusion culling  ·  GPU Resident Drawer\n\n" +
            "DESIGN  Tylian  ·  Built with Unity 6000.7.1f1\n" +
            "Reference art by the owner. Made for iPhone.",
            25, SoftWhite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -110f), new Vector2(820f, 540f), TextAnchor.UpperLeft, true, FontStyle.Normal);
        UiButton back = MakeButton(panel, "BackAbout", "BACK", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(320f, 70f), Ice, false, 32, delegate { ShowView(View.Start); });
        aboutButtons.Add(back);
        aboutRoot.gameObject.SetActive(false);
    }

    private void BuildPause(RectTransform root)
    {
        pauseRoot = GlassUI.FullRect("PauseMenu", root);
        var dim = GlassUI.Image(pauseRoot, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.62f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(pauseRoot, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, 120f), new Vector2(860f, 860f)).type = Image.Type.Simple;
        GlassUI.Image(pauseRoot, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(380f, -140f), new Vector2(820f, 820f)).type = Image.Type.Simple;

        RectTransform panel = GlassUI.GlassPanel(pauseRoot, "PausePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(660f, 620f), GlassTint, 0.46f);
        GlassUI.Text(panel, "Title", "PAUSED", 72, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 86f), TextAnchor.MiddleCenter);
        pauseSavedText = GlassUI.Text(panel, "Saved", "PROGRESS SAVED", 24, Mint, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(600f, 32f), TextAnchor.MiddleCenter);

        UiButton resume = MakeButton(panel, "Resume", "RESUME", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(520f, 92f), new Color(0.28f, 0.88f, 0.62f, 0.94f), true, 38, ResumeGame);
        UiButton settings = MakeButton(panel, "Settings", "SETTINGS", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(520f, 92f), new Color(0.72f, 0.58f, 1f, 0.95f), false, 38, delegate { OpenSettings(View.Pause); });
        UiButton quit = MakeButton(panel, "Quit", "QUIT TO MENU", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -410f), new Vector2(520f, 92f), new Color(1f, 0.45f, 0.38f, 0.95f), false, 38, QuitToMenu);
        pauseButtons.Add(resume);
        pauseButtons.Add(settings);
        pauseButtons.Add(quit);
        GlassUI.Text(panel, "Hint", "ESC  RESUMES", 20, new Color(1f, 1f, 1f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(600f, 26f), TextAnchor.MiddleCenter);
    }

    private void BuildSettings(RectTransform root)
    {
        settingsRoot = GlassUI.FullRect("SettingsMenu", root);
        var dim = GlassUI.Image(settingsRoot, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.70f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(settingsRoot, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-420f, 0f), new Vector2(980f, 980f)).type = Image.Type.Simple;
        GlassUI.Image(settingsRoot, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(450f, 60f), new Vector2(940f, 940f)).type = Image.Type.Simple;

        RectTransform panel = GlassUI.GlassPanel(settingsRoot, "SettingsPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1050f, 900f), GlassTint, 0.46f);
        GlassUI.Image(panel, "Accent", GlassUI.RoundFill, Pink, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -36f), new Vector2(10f, 48f));
        GlassUI.Text(panel, "Title", "SETTINGS", 50, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -32f), new Vector2(600f, 58f), TextAnchor.MiddleLeft);
        GlassUI.Text(panel, "Sub", "VICE CITY  ·  v" + Application.version, 22, Dim, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -46f), new Vector2(420f, 30f), TextAnchor.MiddleRight);

        string[] labels =
        {
            "GRAPHICS QUALITY", "MUSIC VOLUME", "SOUND EFFECTS", "LOOK SENSITIVITY",
            "INVERT LOOK", "TOUCH BUTTON SIZE", "TOUCH BUTTON LAYOUT", "RADIO", "PERFORMANCE OVERLAY"
        };
        for (int i = 0; i < labels.Length; i++)
        {
            var r = new SettingRow { id = i };
            float y = -98f - i * 74f;
            r.row = GlassUI.Rect("SettingRow" + i, panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(950f, 64f));
            var rowFill = r.row.gameObject.AddComponent<Image>();
            rowFill.sprite = GlassUI.RoundFill;
            rowFill.type = Image.Type.Sliced;
            rowFill.color = CardTint;
            rowFill.raycastTarget = true;
            GlassUI.Image(r.row, "RowStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(950f, 64f));
            GlassUI.Text(r.row, "Label", labels[i], 26, SoftWhite, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(400f, 40f), TextAnchor.MiddleLeft);

            r.left = GlassUI.Rect("Left", r.row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-340f, 0f), new Vector2(56f, 52f));
            var lbg = r.left.gameObject.AddComponent<Image>(); lbg.sprite = GlassUI.RoundFill; lbg.type = Image.Type.Sliced; lbg.color = new Color(0.20f, 0.26f, 0.46f, 0.75f); lbg.raycastTarget = false;
            GlassUI.Text(r.left, "Txt", "<", 34, Ice, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(58f, 44f), TextAnchor.MiddleCenter);

            r.valueText = GlassUI.Text(r.row, "Value", "", 25, SoftWhite, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-64f, 0f), new Vector2(280f, 44f), TextAnchor.MiddleCenter);

            r.right = GlassUI.Rect("Right", r.row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(56f, 52f));
            var rbg = r.right.gameObject.AddComponent<Image>(); rbg.sprite = GlassUI.RoundFill; rbg.type = Image.Type.Sliced; rbg.color = new Color(0.20f, 0.26f, 0.46f, 0.75f); rbg.raycastTarget = false;
            GlassUI.Text(r.right, "Txt", ">", 34, Ice, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(58f, 44f), TextAnchor.MiddleCenter);

            settingRows.Add(r);
        }

        UiButton back = MakeButton(panel, "Back", "BACK", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(320f, 70f), new Color(0.28f, 0.86f, 1f, 0.95f), false, 32, BackFromSettings);
        settingsButtons.Add(back);
    }

    private void BuildPhone(RectTransform root)
    {
        phoneRoot = GlassUI.FullRect("PhoneMenu", root);
        var dim = GlassUI.Image(phoneRoot, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.66f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(phoneRoot, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400f, 120f), new Vector2(920f, 920f)).type = Image.Type.Simple;
        GlassUI.Image(phoneRoot, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(430f, -160f), new Vector2(900f, 900f)).type = Image.Type.Simple;

        RectTransform panel = GlassUI.GlassPanel(phoneRoot, "PhonePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(1320f, 900f), GlassTint, 0.46f);
        GlassUI.Image(panel, "Accent", GlassUI.RoundFill, Ice, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -32f), new Vector2(10f, 48f));
        GlassUI.Text(panel, "Title", "PHONE", 50, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -28f), new Vector2(300f, 58f), TextAnchor.MiddleLeft);
        phoneClock = GlassUI.Text(panel, "Clock", "", 24, Gold, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -38f), new Vector2(800f, 36f), TextAnchor.MiddleRight);

        // Left: character card
        RectTransform left = GlassUI.GlassPanel(panel, "CharacterCard", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -104f), new Vector2(430f, 640f), CardTint, 0.3f);
        GlassUI.Text(left, "CardTitle", "CHARACTER", 24, Ice, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(360f, 30f), TextAnchor.MiddleLeft);
        phoneName = GlassUI.Text(left, "Name", "VICE RUNNER", 46, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -54f), new Vector2(380f, 56f), TextAnchor.MiddleLeft);
        phoneStats = GlassUI.Text(left, "Stats", "", 25, SoftWhite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -132f), new Vector2(380f, 380f), TextAnchor.UpperLeft);
        phoneStats.lineSpacing = 1.45f;
        phoneStats.horizontalOverflow = HorizontalWrapMode.Wrap;
        phoneRadioRow = GlassUI.Rect("RadioRow", left, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(374f, 68f));
        var rfill = phoneRadioRow.gameObject.AddComponent<Image>(); rfill.sprite = GlassUI.RoundFill; rfill.type = Image.Type.Sliced; rfill.color = new Color(0.14f, 0.18f, 0.34f, 0.8f); rfill.raycastTarget = true;
        GlassUI.Image(phoneRadioRow, "Stroke", GlassUI.RoundStroke, new Color(1f, 0.45f, 0.72f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(374f, 68f));
        GlassUI.Text(phoneRadioRow, "L", "RADIO", 24, Pink, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(120f, 32f), TextAnchor.MiddleLeft);
        phoneRadioValue = GlassUI.Text(phoneRadioRow, "V", "NEON FM", 24, SoftWhite, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(240f, 32f), TextAnchor.MiddleRight);

        // Right: missions card
        RectTransform right = GlassUI.GlassPanel(panel, "MissionCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -104f), new Vector2(766f, 640f), CardTint, 0.3f);
        GlassUI.Text(right, "CardTitle", "MISSIONS  -  TAP TO START", 24, Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(600f, 30f), TextAnchor.MiddleLeft);

        phoneMissionRows = new RectTransform[5];
        phoneMissionNames = new Text[5];
        phoneMissionInfo = new Text[5];
        phoneMissionStatus = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            RectTransform row = GlassUI.Rect("MissionRow" + i, right, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f - i * 112f), new Vector2(706f, 100f));
            var fill = row.gameObject.AddComponent<Image>(); fill.sprite = GlassUI.RoundFill; fill.type = Image.Type.Sliced; fill.color = new Color(0.13f, 0.17f, 0.32f, 0.72f); fill.raycastTarget = true;
            GlassUI.Image(row, "Stroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(706f, 100f));
            phoneMissionNames[i] = GlassUI.Text(row, "Name", "", 30, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -12f), new Vector2(480f, 38f), TextAnchor.MiddleLeft);
            phoneMissionInfo[i] = GlassUI.Text(row, "Info", "", 21, new Color(0.78f, 0.83f, 0.93f, 0.9f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f, 12f), new Vector2(520f, 28f), TextAnchor.MiddleLeft);
            phoneMissionStatus[i] = GlassUI.Text(row, "Status", "", 28, Ice, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(170f, 40f), TextAnchor.MiddleRight);
            phoneMissionRows[i] = row;
        }

        // Bottom buttons: four equal 280 px buttons with 16 px gaps, centred on the panel.
        float by = 28f;
        Vector2 ba = new Vector2(0.5f, 0f), bp = new Vector2(0.5f, 0f), bs = new Vector2(280f, 74f);
        UiButton save = MakeButton(panel, "Save", "SAVE GAME", ba, bp, new Vector2(-444f, by), bs, new Color(0.28f, 0.88f, 0.62f, 0.95f), false, 30, delegate { SaveSystem.Save(); HudNotify.Show("GAME SAVED", Mint, 2.5f); RefreshPhone(true); });
        UiButton set = MakeButton(panel, "Settings", "SETTINGS", ba, bp, new Vector2(-148f, by), bs, new Color(0.72f, 0.58f, 1f, 0.95f), false, 30, delegate { OpenSettings(View.Phone); });
        UiButton main = MakeButton(panel, "MainMenu", "MAIN MENU", ba, bp, new Vector2(148f, by), bs, new Color(1f, 0.45f, 0.38f, 0.95f), false, 30, delegate { ClosePhone(); QuitToMenu(); });
        UiButton close = MakeButton(panel, "Close", "CLOSE", ba, bp, new Vector2(444f, by), bs, new Color(0.28f, 0.86f, 1f, 0.95f), true, 30, delegate { ClosePhone(); });
        phoneButtons.Add(save);
        phoneButtons.Add(set);
        phoneButtons.Add(main);
        phoneButtons.Add(close);
    }

    private void BuildHudButtons()
    {
        hudCanvas = GlassUI.MakeCanvas(transform, "HudButtonsCanvas", 215);
        RectTransform safe = GlassUI.FullRect("SafeArea", hudCanvas.transform);

        // v0.3.2: the two round liquid-glass buttons sit at the top right under the money, like the reference HUD
        // (bottom centre made them collide with the mission prompt and the notification line).
        const float d = 70f;
        hudPauseRect = GlassUI.Rect("PauseButton", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-108f, -284f), new Vector2(d, d));
        hudPauseBg = MakeRoundHudButton(hudPauseRect, d, Ice, GlassUI.PauseIcon, 34f);
        hudPhoneRect = GlassUI.Rect("PhoneButton", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -284f), new Vector2(d, d));
        hudPhoneBg = MakeRoundHudButton(hudPhoneRect, d, Pink, GlassUI.PhoneIcon, 36f);
    }

    // v0.3.5: round HUD buttons show real drawn icons (pause bars, phone) instead of "II" / "TEL" text.
    private static Image MakeRoundHudButton(RectTransform rt, float d, Color accent, Sprite icon, float iconSize)
    {
        GlassUI.Image(rt, "Shadow", GlassUI.SoftCircle, new Color(0f, 0f, 0.02f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(d + 28f, d + 28f)).type = Image.Type.Simple;
        var fill = GlassUI.Image(rt, "Fill", GlassUI.Disc, new Color(0.05f, 0.07f, 0.16f, 0.66f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d));
        fill.type = Image.Type.Simple;
        GlassUI.Image(rt, "Ring", GlassUI.CircleRing, new Color(accent.r, accent.g, accent.b, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d)).type = Image.Type.Simple;
        var ico = GlassUI.Image(rt, "Icon", icon, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(iconSize, iconSize));
        ico.type = Image.Type.Simple;
        return fill;
    }
}
