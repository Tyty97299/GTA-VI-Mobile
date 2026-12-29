using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Game HUD (shown while playing): cash, health, armor and car condition bars beside the minimap,
/// wanted stars and police status at the top centre, the active mission objective and timer, the
/// outcome / mission banner, the money toast, the notification line and the context prompt.
/// Built once at runtime; texts and colours only change when a value changes, so there is no
/// garbage per frame.
/// </summary>
[DisallowMultipleComponent]
public class GameHUD : MonoBehaviour
{
    private const float RefWidth = 1920f;
    private const float RefHeight = 1080f;
    private const float LeftX = 332f;           // starts right of the minimap (22 + 292) with a gap

    private static readonly Color Gold = new Color(1f, 0.82f, 0.22f, 1f);
    private static readonly Color StarOff = new Color(0.05f, 0.07f, 0.12f, 0.55f);
    private static readonly Color StarOn = new Color(1f, 0.84f, 0.20f, 1f);
    private static readonly Color CashColor = new Color(0.45f, 0.95f, 0.55f, 1f);
    private static readonly Color ArmorColor = new Color(0.42f, 0.78f, 1f, 1f);
    private static readonly Color TextColor = new Color(1f, 1f, 1f, 0.96f);
    private static readonly Color WarnColor = new Color(1f, 0.42f, 0.36f, 1f);
    private static readonly Color HideColor = new Color(0.55f, 0.85f, 1f, 1f);
    private static readonly Color SoftWhite = new Color(0.92f, 0.95f, 1f, 0.95f);

    private Canvas canvas;
    private Font font;
    private Sprite starSprite;
    private Texture2D starTex;

    private Text cashText;
    private Text healthLabel;
    private Image healthBg, healthFill;
    private RectTransform healthFillRt;
    private Text armorLabel;
    private Image armorBg, armorFill;
    private RectTransform armorFillRt;
    private Text carLabel;
    private Image carFill;
    private RectTransform carFillRt;
    private Image carBg;
    private readonly Image[] stars = new Image[WantedSystem.MaxStars];
    private Text statusText;
    private Text bannerText;
    private Text toastText;
    private Text promptText;
    private Text notifyText;
    private RectTransform objectiveRoot;
    private Text objectiveText, timerText, subtitleText, weaponText, ammoText;
    private RectTransform timerPillRef;
    private Image objectiveFill, batteryFill;
    private int lastWeapon = -1, lastAmmo = int.MinValue, lastMag = int.MinValue;

    private PlayerController player;
    private int lastCash = int.MinValue;
    private int lastStars = -1;
    private int lastHealth = int.MinValue;
    private int lastArmor = int.MinValue;
    private int lastCarHealth = int.MinValue;
    private bool lastInCar;
    private bool lastArmorShown;
    private bool lastObjectiveShown;
    private string lastStatus = null;
    private string lastBanner = null;
    private string lastToast = null;
    private string lastPrompt = null;
    private string lastNotify = null;
    private string lastObjective = null;
    private string lastTimer = null;
    private int lastTimerSeconds = int.MinValue;
    private bool lastHide;
    private bool lastCarBarShown;
    private bool lastClockFast;

    private void Awake()
    {
        Build();
    }

    private void OnDestroy()
    {
        if (starSprite != null) Destroy(starSprite);
        if (starTex != null) Destroy(starTex);
    }

    private void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Segoe UI" }, 32);

        starTex = CreateStarTexture(64);
        starSprite = Sprite.Create(starTex, new Rect(0f, 0f, 64f, 64f), new Vector2(0.5f, 0.5f), 100f);
        starSprite.name = "HudStar";

        var canvasGo = new GameObject("GameHUDCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 180;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(canvasGo.transform, false);
        var safe = (RectTransform)safeGo.transform;
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = Vector2.zero;
        safe.offsetMax = Vector2.zero;

        // ---- wanted stars + battery (top right, as in the reference HUD)
        const float starSize = 46f;
        const float starGap = 6f;
        const float starRight = -150f;
        var starRow = MakeRect("Stars", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(starRight, -18f), new Vector2(6 * starSize + 5 * starGap, starSize));
        for (int i = 0; i < stars.Length; i++)
        {
            var img = MakeImage(starRow, "Star" + i, new Vector2((i - (stars.Length - 1) * 0.5f) * (starSize + starGap), 0f), new Vector2(starSize, starSize), StarOff);
            img.sprite = starSprite;
            stars[i] = img;
        }
        // Battery: glass pill with a fill bar.
        RectTransform bat = MakeRect("Battery", safe, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -28f), new Vector2(84f, 38f));
        var batBg = bat.gameObject.AddComponent<Image>(); batBg.sprite = GlassUI.RoundFill; batBg.type = Image.Type.Sliced; batBg.color = new Color(0.04f, 0.06f, 0.14f, 0.66f); batBg.raycastTarget = false;
        GlassUI.Image(bat, "BatStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.55f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 38f));
        batteryFill = GlassUI.Image(bat, "BatFill", GlassUI.RoundFill, new Color(0.86f, 0.95f, 1f, 0.95f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(62f, 20f));
        GlassUI.Image(bat, "BatTip", GlassUI.RoundFill, new Color(1f, 1f, 1f, 0.75f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-3f, 0f), new Vector2(6f, 16f));

        // ---- weapon glass card under the stars, cash below it (top right)
        RectTransform weaponCard = GlassUI.GlassPanel(safe, "WeaponCard", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -78f), new Vector2(300f, 116f), new Color(0.045f, 0.06f, 0.14f, 0.62f), 0.35f);
        weaponText = MakeText(weaponCard, "Weapon", "PISTOL", 24, SoftWhite, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(260f, 30f), TextAnchor.UpperLeft);
        ammoText = MakeText(weaponCard, "Ammo", "0/0", 40, Color.white, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 12f), new Vector2(260f, 50f), TextAnchor.LowerRight);
        cashText = MakeText(safe, "Cash", "$0", 42, CashColor, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-26f, -214f), new Vector2(420f, 52f), TextAnchor.MiddleRight);

        // ---- mission banner pill (top centre): title + subtitle, as in the reference HUD
        objectiveRoot = MakeRect("Objective", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(700f, 96f));
        objectiveFill = objectiveRoot.gameObject.AddComponent<Image>();
        objectiveFill.sprite = GlassUI.RoundFill;
        objectiveFill.type = Image.Type.Sliced;
        objectiveFill.color = new Color(0.04f, 0.055f, 0.13f, 0.66f);
        objectiveFill.raycastTarget = false;
        GlassUI.Image(objectiveRoot, "Stroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.30f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700f, 96f));
        objectiveText = MakeText(objectiveRoot, "Text", "VICE CITY", 32, Color.white, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(640f, 40f), TextAnchor.MiddleCenter);
        subtitleText = MakeText(objectiveRoot, "Subtitle", "EXPLORE THE CITY", 21, Gold, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(640f, 30f), TextAnchor.MiddleCenter);
        // v0.3.2: the timer sits in its own small pill under the banner, so it never overlaps the objective title.
        RectTransform timerPill = MakeRect("TimerPill", safe, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(132f, 44f));
        var timerBg = timerPill.gameObject.AddComponent<Image>();
        timerBg.sprite = GlassUI.RoundFill;
        timerBg.type = Image.Type.Sliced;
        timerBg.color = new Color(0.04f, 0.055f, 0.13f, 0.72f);
        timerBg.raycastTarget = false;
        GlassUI.Image(timerPill, "Stroke", GlassUI.RoundStroke, new Color(1f, 0.82f, 0.3f, 0.45f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(132f, 44f));
        timerText = MakeText(timerPill, "Timer", "", 30, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(132f, 40f), TextAnchor.MiddleCenter);
        timerPill.gameObject.SetActive(false);
        timerPillRef = timerPill;
        statusText = subtitleText;

        // ---- health / armor / car bars in the left column under the minimap
        const float BarX = 28f;
        healthLabel = MakeText(safe, "HealthLabel", "HEALTH", 20, new Color(1f, 1f, 1f, 0.88f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(BarX + 2f, -420f), new Vector2(200f, 24f), TextAnchor.MiddleLeft);
        healthBg = MakeImage(safe, "HealthBg", new Vector2(BarX, -446f), new Vector2(240f, 16f), new Color(0.02f, 0.03f, 0.06f, 0.72f));
        healthBg.rectTransform.anchorMin = new Vector2(0f, 1f);
        healthBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        healthBg.rectTransform.pivot = new Vector2(0f, 1f);
        healthFill = MakeImage(healthBg.rectTransform, "HealthFill", Vector2.zero, new Vector2(236f, 12f), CashColor);
        healthFillRt = healthFill.rectTransform;
        healthFillRt.anchorMin = new Vector2(0f, 0.5f);
        healthFillRt.anchorMax = new Vector2(0f, 0.5f);
        healthFillRt.pivot = new Vector2(0f, 0.5f);
        healthFillRt.anchoredPosition = new Vector2(2f, 0f);
        healthFillRt.sizeDelta = new Vector2(236f, 12f);

        armorLabel = MakeText(safe, "ArmorLabel", "ARMOR", 20, new Color(0.82f, 0.92f, 1f, 0.9f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(BarX + 2f, -468f), new Vector2(200f, 24f), TextAnchor.MiddleLeft);
        armorBg = MakeImage(safe, "ArmorBg", new Vector2(BarX, -494f), new Vector2(240f, 14f), new Color(0.02f, 0.03f, 0.06f, 0.72f));
        armorBg.rectTransform.anchorMin = new Vector2(0f, 1f);
        armorBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        armorBg.rectTransform.pivot = new Vector2(0f, 1f);
        armorFill = MakeImage(armorBg.rectTransform, "ArmorFill", Vector2.zero, new Vector2(236f, 10f), ArmorColor);
        armorFillRt = armorFill.rectTransform;
        armorFillRt.anchorMin = new Vector2(0f, 0.5f);
        armorFillRt.anchorMax = new Vector2(0f, 0.5f);
        armorFillRt.pivot = new Vector2(0f, 0.5f);
        armorFillRt.anchoredPosition = new Vector2(2f, 0f);
        armorFillRt.sizeDelta = new Vector2(236f, 10f);
        armorBg.gameObject.SetActive(false);
        armorLabel.gameObject.SetActive(false);

        carLabel = MakeText(safe, "CarLabel", "CAR", 20, new Color(1f, 1f, 1f, 0.88f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(BarX + 2f, -516f), new Vector2(200f, 24f), TextAnchor.MiddleLeft);
        carBg = MakeImage(safe, "CarBg", new Vector2(BarX, -542f), new Vector2(240f, 14f), new Color(0.02f, 0.03f, 0.06f, 0.72f));
        carBg.rectTransform.anchorMin = new Vector2(0f, 1f);
        carBg.rectTransform.anchorMax = new Vector2(0f, 1f);
        carBg.rectTransform.pivot = new Vector2(0f, 1f);
        carFill = MakeImage(carBg.rectTransform, "CarFill", Vector2.zero, new Vector2(236f, 10f), new Color(0.35f, 0.85f, 1f, 1f));
        carFillRt = carFill.rectTransform;
        carFillRt.anchorMin = new Vector2(0f, 0.5f);
        carFillRt.anchorMax = new Vector2(0f, 0.5f);
        carFillRt.pivot = new Vector2(0f, 0.5f);
        carFillRt.anchoredPosition = new Vector2(2f, 0f);
        carFillRt.sizeDelta = new Vector2(236f, 10f);
        carBg.gameObject.SetActive(false);
        carLabel.gameObject.SetActive(false);

        toastText = MakeText(safe, "Toast", "", 26, Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(LeftX, -18f), new Vector2(760f, 36f), TextAnchor.MiddleLeft);

        // ---- centre banner, notification line, prompt
        bannerText = MakeText(safe, "Banner", "", 46, Gold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 96f), new Vector2(1500f, 70f), TextAnchor.MiddleCenter);
        var bs = bannerText.GetComponent<Outline>();
        if (bs == null) bs = bannerText.gameObject.AddComponent<Outline>();
        bs.effectColor = new Color(0f, 0f, 0f, 0.7f); bs.effectDistance = new Vector2(2f, -2f);

        notifyText = MakeText(safe, "Notify", "", 30, Color.white, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(1400f, 42f), TextAnchor.MiddleCenter);
        promptText = MakeText(safe, "Prompt", "", 32, TextColor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 152f), new Vector2(1300f, 44f), TextAnchor.MiddleCenter);
    }

    private void SetCarBarVisible(bool visible)
    {
        if (lastCarBarShown == visible) return;
        lastCarBarShown = visible;
        if (carBg != null) carBg.gameObject.SetActive(visible);
        if (carLabel != null) carLabel.gameObject.SetActive(visible);
    }

    private void ApplySafeArea()
    {
        Transform safe = canvas.transform.Find("SafeArea");
        if (safe == null) return;
        var rt = (RectTransform)safe;
        Rect sa = Screen.safeArea;
        float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        Vector2 min = new Vector2(sa.xMin / w, sa.yMin / h), max = new Vector2(sa.xMax / w, sa.yMax / h);
        if (rt.anchorMin != min) rt.anchorMin = min;
        if (rt.anchorMax != max) rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null || canvas == null) return;

        bool playing = GameFlow.Playing;
        if (canvas.enabled != playing) canvas.enabled = playing;
        if (!playing) return;
        ApplySafeArea();

        MoneySystem money = MoneySystem.Instance;
        WantedSystem wanted = WantedSystem.Instance;

        // ---- cash
        int cash = money != null ? money.Cash : 0;
        if (cash != lastCash)
        {
            lastCash = cash;
            cashText.text = "$" + cash.ToString("N0");
        }

        // ---- health
        int hp = Mathf.CeilToInt(player.HealthRatio * 100f);
        if (hp != lastHealth)
        {
            lastHealth = hp;
            healthFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 236f * (hp / 100f)), 12f);
            healthFill.color = hp > 55 ? CashColor : (hp > 25 ? Gold : WarnColor);
            healthLabel.text = "HEALTH " + Mathf.CeilToInt(player.Health);
        }

        // ---- armor (shown while the player has armor or is driving a car)
        bool inCar = player.InCar && player.car != null;
        int armor = Mathf.CeilToInt(player.Armor);
        bool showArmor = armor > 0 || inCar;
        if (showArmor != lastArmorShown)
        {
            // Layout: the car bar sits at -152 when armor is hidden, and at -194 (with the toast pushed down) when shown.
            lastArmorShown = showArmor;
            if (armorBg.gameObject.activeSelf != showArmor) { armorBg.gameObject.SetActive(showArmor); armorLabel.gameObject.SetActive(showArmor); }
            carLabel.rectTransform.anchoredPosition = new Vector2(28f + 2f, showArmor ? -520f : -468f);
            carBg.rectTransform.anchoredPosition = new Vector2(28f, showArmor ? -546f : -494f);
        }
        if (armor != lastArmor)
        {
            lastArmor = armor;
            armorFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 236f * player.ArmorRatio), 10f);
            armorLabel.text = "ARMOR " + armor;
            armorFill.color = ArmorColor;
        }

        // ---- car condition bar (only while driving)
        SetCarBarVisible(inCar);
        if (inCar)
        {
            int ch = Mathf.CeilToInt(player.car.HealthRatio * 100f);
            if (ch != lastCarHealth || inCar != lastInCar)
            {
                lastCarHealth = ch;
                carFillRt.sizeDelta = new Vector2(Mathf.Max(0f, 236f * (ch / 100f)), 10f);
                carFill.color = ch > 45 ? new Color(0.35f, 0.85f, 1f, 1f) : WarnColor;
                carLabel.text = player.car.Wrecked ? "CAR WRECKED" : "CAR " + ch + "%";
            }
        }
        lastInCar = inCar;

        // ---- wanted stars
        int wantedStars = wanted != null ? wanted.Stars : 0;
        if (wantedStars != lastStars)
        {
            lastStars = wantedStars;
            for (int i = 0; i < stars.Length; i++)
                stars[i].color = i < wantedStars ? StarOn : StarOff;
        }
        if (wantedStars > 0)
        {
            float pulse = wanted.PoliceSight ? 0.75f + 0.25f * Mathf.Sin(Time.time * 10f) : 1f;
            Color on = new Color(StarOn.r, StarOn.g, StarOn.b, pulse);
            for (int i = 0; i < wantedStars && i < stars.Length; i++) stars[i].color = on;
        }

        // ---- police status line
        bool hide = wanted != null && wanted.IsHiding && wantedStars > 0;
        string status = "";
        if (wanted != null && wantedStars > 0)
        {
            if (wanted.PoliceSight) status = "POLICE SEE YOU";
            else if (wanted.TimeSinceSeen < wanted.HideDelay) status = "SEARCHING  -  STAY OUT OF SIGHT  " + (wanted.HideDelay - wanted.TimeSinceSeen).ToString("0.0") + "s";
            else status = (hide ? "HIDING" : "LOST THEM") + "  -  NEXT STAR IN " + Mathf.Max(0f, wanted.SecondsToNextStar).ToString("0.0") + "s";
        }
        bool missionActiveNow = MissionSystem.Instance != null && MissionSystem.Instance.HasActive;
        if (!missionActiveNow)
        {
            status = wanted != null && wantedStars > 0 ? status : (WorldAtmosphere.Instance != null ? WorldAtmosphere.Instance.DistrictName(player.transform.position) : "VICE BEACH") + "  ·  FREE ROAM";
        }
        if (status != lastStatus)
        {
            lastStatus = status;
            if (subtitleText != null) subtitleText.text = status;
            if (subtitleText != null) subtitleText.color = wanted != null && wanted.PoliceSight ? WarnColor : (hide ? HideColor : Gold);
        }

        // ---- mission banner title and timer (the banner stays up with VICE CITY when no mission is active)
        MissionSystem ms = MissionSystem.Instance;
        bool objectiveShown = ms != null && ms.HasActive;
        if (!objectiveRoot.gameObject.activeSelf) objectiveRoot.gameObject.SetActive(true);
        string obj = objectiveShown ? ms.ObjectiveText : "VICE CITY";
        if (obj != lastObjective)
        {
            lastObjective = obj;
            objectiveText.text = obj.Length > 36 ? obj.Substring(0, 35) + "." : obj;
        }
        if (objectiveShown)
        {
            bool hasTimer = ms.TimeLeft >= 0f;
            if (timerPillRef != null && timerPillRef.gameObject.activeSelf != hasTimer) timerPillRef.gameObject.SetActive(hasTimer);
            if (timerText.gameObject.activeSelf != hasTimer) timerText.gameObject.SetActive(hasTimer);
            if (hasTimer)
            {
                int secs = Mathf.CeilToInt(ms.TimeLeft);
                if (secs != lastTimerSeconds)
                {
                    lastTimerSeconds = secs;
                    timerText.text = (secs / 60) + ":" + (secs % 60).ToString("00");
                    timerText.color = secs <= 20 ? WarnColor : Gold;
                }
                bool fast = secs <= 20;
                if (fast != lastClockFast || lastTimer == null)
                {
                    lastClockFast = fast;
                    objectiveFill.color = fast ? new Color(0.22f, 0.05f, 0.07f, 0.72f) : new Color(0.04f, 0.055f, 0.13f, 0.66f);
                }
                lastTimer = "on";
            }
            else lastTimer = null;
        }
        else
        {
            if (timerPillRef != null && timerPillRef.gameObject.activeSelf) timerPillRef.gameObject.SetActive(false);
            if (timerText.gameObject.activeSelf) timerText.gameObject.SetActive(false);
        }

        // ---- weapon name and ammo (right card)
        WeaponSystem ws = WeaponSystem.Instance;
        if (ws != null)
        {
            int wi = ws.CurrentWeaponIndex, wa = ws.CurrentAmmo, wm = ws.MagazineSize;
            if (wi != lastWeapon || lastWeapon < 0)
            {
                lastWeapon = wi;
                weaponText.text = ws.CurrentWeaponName.ToUpperInvariant();
            }
            if (wa != lastAmmo || wm != lastMag)
            {
                lastAmmo = wa; lastMag = wm;
                ammoText.text = wa + "/" + wm;
                ammoText.color = wa <= Mathf.Max(1, wm / 5) ? WarnColor : Color.white;
            }
        }

        // ---- banner (mission banners win over the police outcome banner)
        string banner = "";
        Color bannerCol = Gold;
        if (ms != null && Time.unscaledTime < ms.BannerUntil)
        {
            banner = ms.BannerText;
            bannerCol = ms.BannerColor;
        }
        else if (wanted != null)
        {
            banner = wanted.BannerText;
            bannerCol = banner.StartsWith("BUSTED") || banner.StartsWith("WASTED") ? WarnColor : (banner.StartsWith("ESCAPED") ? CashColor : Gold);
        }
        if (banner != lastBanner)
        {
            lastBanner = banner;
            bannerText.text = banner;
            bannerText.color = bannerCol;
        }

        // ---- money toast
        string toast = money != null && Time.time - money.LastChangeTime < 3f ? money.LastChangeText : "";
        if (toast != lastToast)
        {
            lastToast = toast;
            toastText.text = toast;
            toastText.color = money != null && money.LastChangeAmount < 0 ? WarnColor : CashColor;
        }

        // ---- notification line (tokens, pickups, saved game, radio)
        string notify = HudNotify.Current;
        if (notify != lastNotify)
        {
            lastNotify = notify;
            notifyText.text = notify;
            notifyText.color = HudNotify.Color;
        }

        // ---- context prompt
        string prompt = ShopSystem.Instance != null ? ShopSystem.Instance.CurrentPrompt : "";
        if (prompt.Length == 0 && WorldMarkers.Instance != null) prompt = WorldMarkers.Instance.CurrentPrompt;
        if (prompt.Length == 0 && ms != null) prompt = ms.CurrentPrompt;
        if (prompt != lastPrompt)
        {
            lastPrompt = prompt;
            promptText.text = prompt;
        }
    }

    // ---------------------------------------------------------------- UI helpers

    private static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static Image MakeImage(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Text MakeText(Transform parent, string name, string text, int fontSize, Color color, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<Text>();
        t.font = font;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.alignment = alignment;
        t.color = color;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }

    private static Texture2D CreateStarTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "HudStarTex";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var pixels = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - c) / c;
                float dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                float lobe = Mathf.Abs(Mathf.Cos(ang * 2.5f));
                float boundary = 0.94f * (0.42f + 0.58f * Mathf.Pow(lobe, 1.4f));
                float a = Mathf.Clamp01((boundary - r) * 14f + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}

/// <summary>
/// Creates the v0.0.2 gameplay systems after the scene loads, so ViceCity.unity needs no rebuild:
/// money, wanted level, world markers, police, pedestrians and the game HUD.
/// </summary>
public static class GameplayBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        WorldEvents.Reset();
        PedPalette.Reset();

        Ensure<MoneySystem>("Money System");
        Ensure<WantedSystem>("Wanted System");
        Ensure<ShopSystem>("Shop System");
        Ensure<WorldMarkers>("World Markers");
        Ensure<PoliceSpawner>("Police System");
        Ensure<PedestrianSpawner>("Pedestrian System");
        Ensure<GameHUD>("Game HUD");
    }

    private static void Ensure<T>(string name) where T : Component
    {
        if (Object.FindAnyObjectByType<T>() != null) return;
        var go = new GameObject(name);
        go.AddComponent<T>();
    }
}
