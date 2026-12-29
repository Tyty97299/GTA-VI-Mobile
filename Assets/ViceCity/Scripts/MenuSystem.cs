using System;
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

    public enum View { None, Start, Pause, Settings, Phone }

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

    private readonly System.Collections.Generic.List<UiButton> startButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> pauseButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> phoneButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<UiButton> settingsButtons = new System.Collections.Generic.List<UiButton>();
    private readonly System.Collections.Generic.List<SettingRow> settingRows = new System.Collections.Generic.List<SettingRow>();
    private UiButton newGameButton, continueButton;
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
        if (v == View.Start) RefreshStart();
        if (v == View.Pause) RefreshPause();
        if (v == View.Phone) RefreshPhone(true);
        if (v == View.Settings) RefreshSettings();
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

        // Slow cinematic orbit around the player over the live city as the menu backdrop.
        menuOrbitAngle += Time.unscaledDeltaTime * 4.2f;
        Vector3 pivot = player.transform.position + Vector3.up * 2.1f;
        Quaternion rot = Quaternion.Euler(9f, menuOrbitAngle, 0f);
        Vector3 desired = pivot + rot * Vector3.back * 10.5f + Vector3.up * 0.9f;
        cam.transform.position = desired;
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation((pivot + Vector3.forward * 1.2f + Vector3.up * 0.2f) - desired, Vector3.up), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 52f, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
    }

    // ---------------------------------------------------------------- text refresh

    private void RefreshStart()
    {
        bool hasSave = SaveSystem.HasSave;
        newGameButton.enabled = true;
        continueButton.enabled = hasSave;
        if (hasSave)
        {
            continueButton.label.text = "CONTINUE";
            startSaveText.text = "SAVE:   " + SaveSystem.PeekSummary();
        }
        else
        {
            continueButton.label.text = "CONTINUE  <size=22>(NO SAVE YET)</size>";
            startSaveText.text = "START A NEW GAME  ·  YOUR PROGRESS SAVES AT THE SAFEHOUSE, MISSIONS AND PAUSE";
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
        GameFlow.StartNewGame();
        ShowView(View.None);
    }

    private void ContinueGame()
    {
        if (!SaveSystem.HasSave) { StartNewGame(); return; }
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

        // Dim the live city slightly and add a dark gradient at the bottom for readable text.
        var dim = GlassUI.Image(full, "Dim", null, new Color(0.01f, 0.015f, 0.05f, 0.34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.sprite = GlassUI.Disc; dim.type = Image.Type.Simple;
        var grad = GlassUI.Image(full, "BottomGrad", GlassUI.GradV, new Color(0.01f, 0.02f, 0.08f, 0.78f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(5000f, 760f));
        grad.type = Image.Type.Simple;

        // Liquid-light blobs behind the title.
        GlassUI.Image(full, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.30f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, 90f), new Vector2(1050f, 1050f)).type = Image.Type.Simple;
        GlassUI.Image(full, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.26f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(500f, 170f), new Vector2(980f, 980f)).type = Image.Type.Simple;
        GlassUI.Image(full, "GlowGold", GlassUI.SoftCircle, new Color(1f, 0.72f, 0.25f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(120f, -330f), new Vector2(1120f, 760f)).type = Image.Type.Simple;

        // Title glass chip.
        RectTransform chip = GlassUI.Rect("TitleChip", full, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(980f, 286f));
        GlassUI.Image(chip, "ChipFill", GlassUI.RoundFill, new Color(0.04f, 0.05f, 0.13f, 0.34f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 286f));
        GlassUI.Image(chip, "ChipStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.30f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 286f));
        GlassUI.Image(chip, "ChipLine", GlassUI.RoundFill, new Color(1f, 1f, 1f, 0.40f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(900f, 3f));

        var titleShadow = GlassUI.Text(chip, "TitleShadow", "GTA VI", 178, new Color(1f, 0.25f, 0.55f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(5f, -14f), new Vector2(940f, 190f), TextAnchor.MiddleCenter, false);
        titleShadow.rectTransform.anchoredPosition = new Vector2(6f, -8f);
        var title = GlassUI.Text(chip, "Title", "GTA VI", 178, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(940f, 190f), TextAnchor.MiddleCenter, false);
        var o = title.gameObject.AddComponent<Outline>();
        o.effectColor = new Color(0.15f, 0.05f, 0.25f, 0.75f); o.effectDistance = new Vector2(3f, -3f);
        GlassUI.Text(chip, "Mobile", "M O B I L E   ·   V I C E   C I T Y", 34, Ice, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(900f, 44f), TextAnchor.MiddleCenter);
        GlassUI.Text(chip, "Tag", "SUNSET CITY  ·  ENDLESS NEON  ·  v0.3.0", 22, new Color(1f, 0.84f, 0.42f, 0.95f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 13f), new Vector2(900f, 28f), TextAnchor.MiddleCenter);

        // Button card.
        RectTransform panel = GlassUI.GlassPanel(full, "StartPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(620f, 430f), GlassTint, 0.42f);
        newGameButton = MakeButton(panel, "NewGame", "NEW GAME", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(520f, 92f), new Color(0.98f, 0.36f, 0.62f, 0.94f), true, 38, StartNewGame);
        continueButton = MakeButton(panel, "Continue", "CONTINUE", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(520f, 92f), new Color(0.28f, 0.86f, 1f, 0.95f), false, 38, ContinueGame);
        UiButton settingsButton = MakeButton(panel, "Settings", "SETTINGS", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -268f), new Vector2(520f, 92f), new Color(0.72f, 0.58f, 1f, 0.95f), false, 38, delegate { OpenSettings(View.Start); });
        startButtons.Add(newGameButton);
        startButtons.Add(continueButton);
        startButtons.Add(settingsButton);

        startSaveText = GlassUI.Text(full, "SaveSummary", "", 24, new Color(0.90f, 0.94f, 1f, 0.86f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(1500f, 36f), TextAnchor.MiddleCenter);
        GlassUI.Text(full, "Footer", "TOUCH  ·  KEYBOARD  ·  GAMEPAD     |     MADE FOR IPHONE 15 PRO+", 21, new Color(1f, 1f, 1f, 0.55f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(1500f, 30f), TextAnchor.MiddleCenter);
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
        GlassUI.Text(panel, "Sub", "LIQUID GLASS  ·  v0.3.0", 22, Dim, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -46f), new Vector2(380f, 30f), TextAnchor.MiddleRight);

        string[] labels =
        {
            "GRAPHICS QUALITY", "MUSIC VOLUME", "SOUND EFFECTS", "LOOK SENSITIVITY",
            "INVERT LOOK", "TOUCH BUTTON SIZE", "TOUCH BUTTON LAYOUT", "RADIO"
        };
        for (int i = 0; i < labels.Length; i++)
        {
            var r = new SettingRow { id = i };
            float y = -104f - i * 82f;
            r.row = GlassUI.Rect("SettingRow" + i, panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(950f, 70f));
            var rowFill = r.row.gameObject.AddComponent<Image>();
            rowFill.sprite = GlassUI.RoundFill;
            rowFill.type = Image.Type.Sliced;
            rowFill.color = CardTint;
            rowFill.raycastTarget = true;
            GlassUI.Image(r.row, "RowStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.20f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(950f, 70f));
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

        // Two round liquid-glass buttons stacked at the top-right corner, inside the safe area.
        const float d = 86f;
        hudPauseRect = GlassUI.Rect("PauseButton", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(d, d));
        hudPauseBg = MakeRoundHudButton(hudPauseRect, d, Ice, "II", 34, false);
        hudPhoneRect = GlassUI.Rect("PhoneButton", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -110f), new Vector2(d, d));
        hudPhoneBg = MakeRoundHudButton(hudPhoneRect, d, Pink, "TEL", 26, true);
    }

    private static Image MakeRoundHudButton(RectTransform rt, float d, Color accent, string text, int fontSize, bool pill)
    {
        GlassUI.Image(rt, "Shadow", GlassUI.SoftCircle, new Color(0f, 0f, 0.02f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(d + 28f, d + 28f)).type = Image.Type.Simple;
        var fill = GlassUI.Image(rt, "Fill", GlassUI.Disc, new Color(0.05f, 0.07f, 0.16f, 0.66f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d));
        fill.type = Image.Type.Simple;
        GlassUI.Image(rt, "Ring", GlassUI.CircleRing, new Color(accent.r, accent.g, accent.b, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d)).type = Image.Type.Simple;
        var label = GlassUI.Text(rt, "Label", text, fontSize, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(d, d), TextAnchor.MiddleCenter);
        if (pill) label.rectTransform.anchoredPosition = new Vector2(0f, 1f);
        return fill;
    }
}
