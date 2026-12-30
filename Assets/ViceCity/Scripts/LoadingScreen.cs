using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v0.3.5 branded loading screen. It shows at boot (before the scene loads, then while the city
/// warms up) and between the start menu and the game world. It draws a Vice City sunset
/// backdrop, the game logo, a stage label, a rotating spinner and a real progress bar driven by
/// Assets unload progress, traffic and crowd readiness and shader warm-up frames. Every
/// animation runs on unscaled time, so it also works while the game is paused.
/// </summary>
[DisallowMultipleComponent]
public class LoadingScreen : MonoBehaviour
{
    public static LoadingScreen Instance { get; private set; }

    private static readonly Color Navy = new Color(0.027f, 0.031f, 0.071f, 1f);
    private static readonly Color Ice = new Color(0.62f, 0.90f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.40f, 0.74f, 1f);
    private static readonly Color Warm = new Color(1f, 0.56f, 0.24f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.30f, 1f);
    private static readonly Color SoftWhite = new Color(0.94f, 0.96f, 1f, 0.96f);
    private static readonly Color Dim = new Color(0.80f, 0.84f, 0.94f, 0.74f);

    private const float TrackW = 860f;
    private const float TrackH = 16f;
    private const float MinBootSeconds = 1.05f;
    private const float MinGameSeconds = 0.85f;

    private static readonly string[] Tips =
    {
        "HOLD THE GAS THROUGH A CORNER TO DRIFT AND KEEP YOUR SPEED.",
        "HIDDEN VICE TOKENS GLOW. LOOK ON ROOFTOPS, IN ALLEYS AND ON THE BEACH.",
        "STOP THE CAR AND PRESS EXIT TO STEP OUT.",
        "STOP ON A GARAGE MARKER TO OPEN THE GARAGE AND PAINT YOUR CAR.",
        "BREAK LINE OF SIGHT TO LOSE THE POLICE. THE STARS COOL DOWN.",
        "TAP THE PHONE BUTTON TO START A STORY MISSION.",
        "SAND IS SLOW. KEEP TO THE BEACH ROAD WHEN YOU ARE IN A HURRY."
    };

    private Canvas canvas;
    private CanvasGroup group;
    private RawImage backdrop;
    private Texture2D backdropTex;
    private RectTransform fillRt;
    private Image fillImage, spinner;
    private RectTransform spinnerRt;
    private Text percentText, stageText, tipText;

    private float target;
    private float shown = -1f;
    private int shownPercent = -1;
    private string stage = "";
    private bool busy;
    private Vector2Int lastScreen;
    private float spin;
    private float lastBootSeconds, lastLoadSeconds;

    /// <summary>Seconds the last boot reveal took.</summary>
    public float LastBootSeconds => lastBootSeconds;
    /// <summary>Seconds the last menu-to-game load took.</summary>
    public float LastLoadSeconds => lastLoadSeconds;
    /// <summary>True when the loading canvas is on screen.</summary>
    public bool Visible => canvas != null && canvas.gameObject.activeSelf && group != null && group.alpha > 0.01f;

    /// <summary>True while a loading sequence runs. Input and new load requests are ignored.</summary>
    public bool Busy => busy;
    /// <summary>Progress that the bar shows now (0..1, smoothed toward the real value).</summary>
    public float Progress => Mathf.Clamp01(shown);
    /// <summary>Current stage label, for example "WARMING SHADERS".</summary>
    public string Stage => stage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootHook()
    {
        if (Instance != null) return;
        var go = new GameObject("Loading Screen");
        go.AddComponent<LoadingScreen>();
        DontDestroyOnLoad(go);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Build();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- public API

    /// <summary>Boot screen: runs the real warm-up stages, then fades out to the start menu.</summary>
    public void BeginBootReveal()
    {
        if (busy) return;
        StartCoroutine(BootRoutine());
    }

    /// <summary>Shows the loading screen, runs loadAction (new game or continue), finishes the warm-up and fades into the world.</summary>
    public void LoadIntoGame(Action loadAction)
    {
        if (busy) return;
        StartCoroutine(GameRoutine(loadAction));
    }

    /// <summary>Removes the boot screen at once (used when the scene has no player and nothing will reveal it).</summary>
    public void HideImmediate()
    {
        StopAllCoroutines();
        busy = false;
        if (group != null) group.alpha = 0f;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- sequences

    private IEnumerator BootRoutine()
    {
        busy = true;
        float startTime = Time.unscaledTime;
        lastBootSeconds = 0f;
        canvas.gameObject.SetActive(true);
        group.alpha = 1f;
        PickTip();
        shown = 0f;
        shownPercent = -1;
        ApplyProgress();
        SetStage("STARTING VICE CITY", 0.04f);
        yield return null;

        // 1. Let the menu aerial view render under the overlay, then release unused Assets.
        SetStage("LOADING CITY DATA", 0.12f);
        yield return null;
        AsyncOperation unload = Resources.UnloadUnusedAssets();
        while (!unload.isDone)
        {
            target = Mathf.Lerp(0.12f, 0.42f, Mathf.Clamp01(unload.progress));
            yield return null;
        }

        // 2. Real readiness: traffic pool and pedestrian system exist.
        SetStage("SPAWNING TRAFFIC AND CROWD", 0.50f);
        float readyBy = Time.unscaledTime + 3f;
        while (Time.unscaledTime < readyBy && (CarSpawner.Instance == null || PedestrianSpawner.Instance == null)) yield return null;

        // 3. Warm-up frames so menu materials and shaders compile behind the overlay.
        SetStage("WARMING SHADERS", 0.58f);
        for (int i = 0; i < 6; i++)
        {
            target = Mathf.Lerp(0.58f, 0.94f, (i + 1) / 6f);
            yield return new WaitForEndOfFrame();
        }

        SetStage("READY", 1f);
        while (shown < 0.999f || Time.unscaledTime - startTime < MinBootSeconds) yield return null;
        float holdUntil = Time.unscaledTime + 0.3f;
        while (Time.unscaledTime < holdUntil) yield return null;

        yield return FadeTo(0f, 0.6f);
        canvas.gameObject.SetActive(false);
        busy = false;
        lastBootSeconds = Time.unscaledTime - startTime;
        Debug.Log("[LoadingScreen] boot reveal finished in " + lastBootSeconds.ToString("0.00") + " s");
    }

    private IEnumerator GameRoutine(Action loadAction)
    {
        busy = true;
        float startTime = Time.unscaledTime;
        lastLoadSeconds = 0f;
        canvas.gameObject.SetActive(true);
        PickTip();
        shown = 0f;
        shownPercent = -1;
        ApplyProgress();
        SetStage("ENTERING VICE CITY", 0.04f);
        group.alpha = 0f;
        yield return FadeTo(1f, 0.24f);

        // Real load: save file or new game state, player reset, camera snap. It runs under the opaque overlay.
        if (loadAction != null) loadAction();
        GameFlow.PushOverlay(); // freeze the world while the rest loads
        yield return null;

        SetStage("STREAMING THE CITY", 0.16f);
        AsyncOperation unload = Resources.UnloadUnusedAssets();
        while (!unload.isDone)
        {
            target = Mathf.Lerp(0.16f, 0.56f, Mathf.Clamp01(unload.progress));
            yield return null;
        }

        SetStage("PREPARING SHADERS", 0.64f);
        for (int i = 0; i < 5; i++)
        {
            target = Mathf.Lerp(0.64f, 0.94f, (i + 1) / 5f);
            yield return new WaitForEndOfFrame();
        }

        SetStage("READY", 1f);
        while (shown < 0.999f || Time.unscaledTime - startTime < MinGameSeconds) yield return null;
        float holdUntil = Time.unscaledTime + 0.2f;
        while (Time.unscaledTime < holdUntil) yield return null;

        GameFlow.PopOverlay(); // the world starts moving as it fades in
        yield return FadeTo(0f, 0.5f);
        canvas.gameObject.SetActive(false);
        busy = false;
        lastLoadSeconds = Time.unscaledTime - startTime;
        Debug.Log("[LoadingScreen] game load finished in " + lastLoadSeconds.ToString("0.00") + " s");
    }

    private IEnumerator FadeTo(float to, float duration)
    {
        float from = group.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            group.alpha = Mathf.SmoothStep(from, to, Mathf.Clamp01(t));
            yield return null;
        }
        group.alpha = to;
    }

    private void PickTip()
    {
        if (tipText != null) tipText.text = "<color=#FFD24C>TIP</color>   " + Tips[UnityEngine.Random.Range(0, Tips.Length)];
    }

    private void SetStage(string label, float progress)
    {
        stage = label;
        target = Mathf.Clamp01(progress);
        if (stageText != null && stageText.text != label) stageText.text = label;
    }

    // ---------------------------------------------------------------- frame update (unscaled)

    private void Update()
    {
        if (canvas == null || !canvas.gameObject.activeSelf) return;
        float dt = Time.unscaledDeltaTime;

        if (Screen.width != lastScreen.x || Screen.height != lastScreen.y) UpdateBackdrop();

        if (shown < target)
        {
            float speed = Mathf.Max(0.5f, (target - shown) * 4.5f);
            shown = Mathf.Min(target, shown + dt * speed);
            ApplyProgress();
        }

        spin -= 320f * dt;
        if (spinnerRt != null && spinnerRt.localRotation.eulerAngles.z != spin)
            spinnerRt.localRotation = Quaternion.Euler(0f, 0f, spin);
        if (spinner != null)
        {
            float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 5f);
            spinner.color = new Color(Pink.r, Pink.g, Pink.b, pulse);
        }
    }

    private void ApplyProgress()
    {
        float p = Mathf.Clamp01(shown);
        float w = TrackW * p;
        if (fillRt != null)
        {
            fillRt.sizeDelta = new Vector2(w, TrackH);
            bool on = w > 1f;
            if (fillImage.enabled != on) fillImage.enabled = on;
        }
        int pct = Mathf.RoundToInt(p * 100f);
        if (pct != shownPercent && percentText != null)
        {
            shownPercent = pct;
            percentText.text = pct + "%";
        }
    }

    private void UpdateBackdrop()
    {
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (backdrop == null || backdropTex == null) return;
        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        float screenAspect = sw / sh;
        float texAspect = backdropTex.width / (float)backdropTex.height;
        if (screenAspect > texAspect)
        {
            float h = texAspect / screenAspect;
            backdrop.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
        }
        else
        {
            float w = screenAspect / texAspect;
            backdrop.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
        }
    }

    // ---------------------------------------------------------------- build

    private static RectTransform Stretch(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rt = GlassUI.FullRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    private void Build()
    {
        canvas = GlassUI.MakeCanvas(transform, "LoadingCanvas", 600);
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = true;

        RectTransform root = GlassUI.FullRect("Root", canvas.transform);
        var blocker = root.gameObject.AddComponent<Image>();
        blocker.color = Navy;
        blocker.raycastTarget = true;

        // ---- backdrop: Vice City sunset poster (covers the screen at any aspect ratio)
        backdropTex = Resources.Load<Texture2D>("Loading/LoadingBackdrop");
        RectTransform backRt = GlassUI.FullRect("Backdrop", root);
        backdrop = backRt.gameObject.AddComponent<RawImage>();
        backdrop.texture = backdropTex;
        backdrop.color = backdropTex != null ? Color.white : new Color(0.04f, 0.05f, 0.13f, 1f);
        backdrop.raycastTarget = false;

        // ---- colour grade: light navy tint on top, strong navy gradient at the bottom for the text
        Stretch("Tint", root, null, new Color(0.02f, 0.025f, 0.08f, 0.14f));
        RectTransform grad = Stretch("BottomShade", root, GlassUI.GradV, new Color(0.022f, 0.028f, 0.075f, 0.97f));
        grad.localScale = new Vector3(1f, -1f, 1f);
        GlassUI.Image(root, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.16f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-260f, 240f), new Vector2(980f, 980f)).type = Image.Type.Simple;
        GlassUI.Image(root, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.12f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(220f, -200f), new Vector2(900f, 900f)).type = Image.Type.Simple;

        RectTransform safe = GlassUI.FullRect("SafeArea", root);

        // ---- logo lockup (same word mark as the start menu)
        RectTransform logo = GlassUI.Rect("Logo", safe, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 208f), new Vector2(760f, 260f));
        GlassUI.Text(logo, "Logo1", "grand theft", 46, Color.white, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 196f), new Vector2(420f, 52f), TextAnchor.MiddleLeft, true, FontStyle.Bold);
        GlassUI.Text(logo, "Logo2", "auto", 58, Color.white, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(4f, 128f), new Vector2(200f, 70f), TextAnchor.MiddleLeft, true, FontStyle.Bold);
        GlassUI.Text(logo, "VI_Shadow", "VI", 112, Warm, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(188f, 100f), new Vector2(220f, 118f), TextAnchor.MiddleLeft, false, FontStyle.Bold);
        Text vi = GlassUI.Text(logo, "VI", "VI", 112, Pink, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(180f, 106f), new Vector2(220f, 118f), TextAnchor.MiddleLeft, false, FontStyle.Bold);
        var outline = vi.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.30f, 0.06f, 0.46f, 0.95f);
        outline.effectDistance = new Vector2(4f, -4f);
        GlassUI.Text(logo, "Edition", "M O B I L E   E D I T I O N", 19, Ice, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 88f), new Vector2(520f, 26f), TextAnchor.MiddleLeft, true, FontStyle.Normal);
        GlassUI.Image(logo, "Rule", GlassUI.RoundFill, new Color(1f, 0.40f, 0.72f, 0.92f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 70f), new Vector2(560f, 4f));
        GlassUI.Image(logo, "RuleCyan", GlassUI.RoundFill, new Color(0.35f, 0.85f, 1f, 0.65f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(6f, 64f), new Vector2(300f, 3f));

        // ---- progress block
        RectTransform bar = GlassUI.Rect("Progress", safe, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 116f), new Vector2(TrackW, 120f));

        // spinner + stage label
        spinnerRt = GlassUI.Rect("Spinner", bar, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(15f, 54f), new Vector2(30f, 30f));
        spinner = spinnerRt.gameObject.AddComponent<Image>();
        spinner.sprite = GlassUI.SpinnerArc;
        spinner.color = Pink;
        spinner.raycastTarget = false;

        stageText = GlassUI.Text(bar, "Stage", "", 22, SoftWhite, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(42f, 38f), new Vector2(700f, 32f), TextAnchor.MiddleLeft, true, FontStyle.Bold);
        percentText = GlassUI.Text(bar, "Percent", "0%", 24, Color.white, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(TrackW, 36f), new Vector2(120f, 32f), TextAnchor.MiddleRight, true, FontStyle.Bold);

        // track
        RectTransform track = GlassUI.Rect("Track", bar, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 8f), new Vector2(TrackW, TrackH));
        var trackBg = track.gameObject.AddComponent<Image>();
        trackBg.sprite = GlassUI.RoundFill;
        trackBg.type = Image.Type.Sliced;
        trackBg.color = new Color(0.06f, 0.08f, 0.18f, 0.82f);
        trackBg.raycastTarget = false;
        GlassUI.Image(track, "TrackStroke", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.32f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(TrackW, TrackH));

        // fill (left anchored pill; width = progress)
        fillRt = GlassUI.Rect("Fill", track, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, TrackH));
        fillImage = fillRt.gameObject.AddComponent<Image>();
        fillImage.sprite = GlassUI.RoundFill;
        fillImage.type = Image.Type.Sliced;
        fillImage.color = new Color(1f, 0.36f, 0.66f, 1f);
        fillImage.raycastTarget = false;
        fillImage.enabled = false;
        // warm highlight on the right end of the fill for the pink-to-orange glow
        GlassUI.Image(fillRt, "FillWarm", GlassUI.RoundFill, new Color(1f, 0.62f, 0.28f, 0.85f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(Mathf.Min(320f, TrackW), TrackH - 2f));
        GlassUI.Image(fillRt, "FillSheen", GlassUI.RoundFill, new Color(1f, 1f, 1f, 0.38f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(TrackW, 4f));

        // tip line
        tipText = GlassUI.Text(safe, "Tip", "", 19, Dim, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(112f, 82f), new Vector2(1200f, 26f), TextAnchor.MiddleLeft, true, FontStyle.Normal);

        // version, bottom right
        GlassUI.Text(safe, "Version", "VICE CITY  ·  v" + Application.version, 18, new Color(1f, 1f, 1f, 0.58f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 34f), new Vector2(420f, 26f), TextAnchor.MiddleRight, true, FontStyle.Normal);

        UpdateBackdrop();
        canvas.gameObject.SetActive(false);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (canvas != null && canvas.gameObject.activeSelf) UpdateBackdrop();
    }
}
