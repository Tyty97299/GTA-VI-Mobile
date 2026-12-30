using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v0.3.1 performance core.
/// - TickManager: one Update for small periodic jobs (slow ticks), so they do not each run their own Update.
/// - PerfDirector: measured frame-time driven dynamic resolution (URP hardware dynamic resolution on Metal).
///   It never reads the wanted level or the police; it uses the rolling average frame time, the worst frame
///   and a GPU cost estimate built from frame time plus effect load (rain, explosions, dense traffic).
/// - PerfOverlay: optional on-device numbers (FPS, frame time, worst frame, GC alloc per frame, draw calls,
///   triangles, render scale).
/// </summary>
[DisallowMultipleComponent]
public class TickManager : MonoBehaviour
{
    public static TickManager Instance { get; private set; }

    private struct Job { public Action<float> action; public float interval; public float due; }
    private readonly List<Job> jobs = new List<Job>(16);
    private float clock;

    public static TickManager Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Tick Manager");
        return go.AddComponent<TickManager>();
    }

    private void Awake()
    {
        Instance = this;
        jobs.Clear();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Runs the action every interval seconds (unscaled time) from the single tick Update.</summary>
    public static void Register(Action<float> action, float interval)
    {
        if (action == null) return;
        TickManager tm = Ensure();
        tm.jobs.Add(new Job { action = action, interval = Mathf.Max(0.02f, interval), due = 0f });
    }

    private void Update()
    {
        float now = Time.unscaledTime;
        for (int i = 0; i < jobs.Count; i++)
        {
            Job j = jobs[i];
            if (now < j.due) continue;
            j.due = now + j.interval;
            jobs[i] = j;
            j.action(j.interval);
        }
    }
}

/// <summary>Measured frame statistics and effect load, shared by the dynamic resolution and the overlay.</summary>
public static class PerfStats
{
    public const int Window = 120;
    private static readonly float[] frames = new float[Window];
    private static int head, count;
    private static float frameMsSum;
    private static float worstMs;
    private static float worstWindowStart;

    public static float FrameMsAvg { get; private set; }
    public static float FrameMsWorst { get; private set; }
    public static float Fps { get; private set; }
    public static float GpuLoad { get; private set; }          // 0..1+ estimate from frame time against the budget
    public static float EffectLoad { get; private set; }       // 0..1 rain, explosions, dense traffic
    public static float GcBytesPerFrame { get; private set; }
    public static int DrawCalls { get; private set; }
    public static int Triangles { get; private set; }
    public static float RenderScale { get; private set; } = 1f;
    public static float TargetFrameMs { get; private set; } = 16.6667f;

    private static float explosionPulse;
    private static float lastSampleTime;
    private static int lastGcFrame = -1;
    private static long lastGcMemory;

    private static ProfilerRecorder gcRecorder, drawRecorder, triRecorder, texRecorder;

    /// <summary>v0.4.0: texture memory in bytes (Profiler counter, falls back to Texture.currentTextureMemory).</summary>
    public static long TextureMemoryBytes { get; private set; }

    public static void Reset()
    {
        head = count = 0; frameMsSum = 0f; worstMs = 0f; worstWindowStart = 0f;
        FrameMsAvg = 0f; FrameMsWorst = 0f; Fps = 0f; explosionPulse = 0f;
    }

    /// <summary>Registers a big visual event (explosion, large crash) so the resolution can react at once.</summary>
    public static void PulseExplosion()
    {
        explosionPulse = 1f;
    }

    public static void StartRecorders()
    {
        if (gcRecorder.Valid) return;
        gcRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        drawRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        triRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        texRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
        lastGcFrame = -1;
        lastGcMemory = GC.GetTotalMemory(false);
    }

    public static void StopRecorders()
    {
        if (gcRecorder.Valid) gcRecorder.Dispose();
        if (drawRecorder.Valid) drawRecorder.Dispose();
        if (triRecorder.Valid) triRecorder.Dispose();
    }

    /// <summary>Called once per frame (unscaled delta) from PerfDirector.</summary>
    public static void Sample(float unscaledDelta)
    {
        float ms = Mathf.Clamp(unscaledDelta * 1000f, 0.01f, 500f);
        if (count == Window)
        {
            frameMsSum -= frames[head];
        }
        else count++;
        frames[head] = ms;
        frameMsSum += ms;
        head = (head + 1) % Window;

        FrameMsAvg = frameMsSum / count;
        if (Time.unscaledTime - worstWindowStart > 2f)
        {
            worstWindowStart = Time.unscaledTime;
            worstMs = ms;
        }
        else if (ms > worstMs) worstMs = ms;
        FrameMsWorst = worstMs;
        Fps = FrameMsAvg > 0.001f ? 1000f / FrameMsAvg : 0f;

        int target = Application.targetFrameRate > 0 ? Application.targetFrameRate : 60;
        TargetFrameMs = 1000f / target;
        GpuLoad = FrameMsAvg / TargetFrameMs;

        // Effect load: rain, explosion pulse and nearby traffic / pedestrians.
        explosionPulse = Mathf.MoveTowards(explosionPulse, 0f, unscaledDelta * 0.9f);
        WorldAtmosphere atmo = WorldAtmosphere.Instance;
        float rain = atmo != null && atmo.Weather == 2 ? 0.55f : (atmo != null && atmo.Weather == 1 ? 0.15f : 0f);
        float traffic = 0f;
        CarSpawner spawner = CarSpawner.Instance;
        if (spawner != null) traffic = Mathf.Clamp01(spawner.ActivePoolCount / 12f) * 0.25f;
        EffectLoad = Mathf.Clamp01(rain + explosionPulse * 0.85f + traffic);

        RenderScale = Mathf.Max(ScalableBufferManager.widthScaleFactor, 0.01f);

        TextureMemoryBytes = texRecorder.Valid && texRecorder.LastValue > 0 ? texRecorder.LastValue : (long)Texture.currentTextureMemory;
        if (gcRecorder.Valid)
        {
            GcBytesPerFrame = gcRecorder.LastValue;
            DrawCalls = (int)drawRecorder.LastValue;
            Triangles = (int)triRecorder.LastValue;
        }
        else
        {
            int f = Time.frameCount;
            long mem = GC.GetTotalMemory(false);
            if (lastGcFrame >= 0 && f > lastGcFrame) GcBytesPerFrame = Mathf.Max(0, mem - lastGcMemory) / (float)(f - lastGcFrame);
            lastGcFrame = f;
            lastGcMemory = mem;
            DrawCalls = 0;
            Triangles = 0;
        }
        lastSampleTime = Time.unscaledTime;
    }
}

/// <summary>
/// Dynamic resolution driver. Walks the hardware render scale down when the measured frame time misses the
/// budget (60 fps or 30 fps high-fidelity mode) and walks it back up after the frame time recovers.
/// Also reacts faster to heavy effects: rain, dense traffic, explosions.
/// </summary>
[DefaultExecutionOrder(-300)]
[DisallowMultipleComponent]
public class PerfDirector : MonoBehaviour
{
    public static PerfDirector Instance { get; private set; }

    // v0.3.3: full native resolution (1.0) unless the frame time misses the budget. Dynamic resolution
    // is only a fallback and never drops below 0.85 in any graphics mode.
    // 0 = 60 fps performance, 1 = 60 fps balanced, 2 = 30 fps high fidelity.
    public static readonly float[] MaxScale = { 1.00f, 1.00f, 1.00f };
    public static readonly float[] MinScale = { 0.85f, 0.85f, 0.85f };

    public float CurrentScale { get; private set; } = 1f;
    public float CurrentMin { get; private set; } = 0.85f;
    public float CurrentMax { get; private set; } = 1f;
    public float LastChangeTime { get; private set; } = -10f;
    public int ScaleChanges { get; private set; }
    public bool DynamicEnabled { get; private set; }

    private float evalTimer;
    private float recoverTimer;
    private float appliedScale = -1f;
    private int lastQuality = -1;
    private Camera cameraRef;

    private void Awake()
    {
        Instance = this;
        PerfStats.StartRecorders();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        PerfStats.StopRecorders();
    }

    private void OnEnable()
    {
        GameFlow.StateChanged += OnStateChanged;
    }

    private void OnDisable()
    {
        GameFlow.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged()
    {
        RefreshCamera();
    }

    private void RefreshCamera()
    {
        if (cameraRef == null) cameraRef = Camera.main;
        if (cameraRef == null)
        {
            foreach (Camera c in Camera.allCameras)
            {
                if (c != null) { cameraRef = c; break; }
            }
        }
        if (cameraRef != null && !cameraRef.allowDynamicResolution) cameraRef.allowDynamicResolution = true;
    }

    /// <summary>Re-reads the graphics mode (called by GameSettings.Apply).</summary>
    public void ApplyMode()
    {
        int q = Mathf.Clamp(GameSettings.Quality, 0, 2);
        lastQuality = q;
        CurrentMax = MaxScale[q];
        CurrentMin = MinScale[q];
        DynamicEnabled = true;
        RefreshCamera();
        if (CurrentScale > CurrentMax || CurrentScale < CurrentMin)
        {
            CurrentScale = Mathf.Clamp(CurrentScale, CurrentMin, CurrentMax);
            appliedScale = -1f;
        }
    }

    private void Update()
    {
        if (lastQuality != GameSettings.Quality) ApplyMode();
        PerfStats.Sample(Time.unscaledDeltaTime);
        if (cameraRef == null || !cameraRef.isActiveAndEnabled) RefreshCamera();
        if (cameraRef != null && !cameraRef.allowDynamicResolution) cameraRef.allowDynamicResolution = true;

        // Do not change resolution around the menus (the camera is authored there); still keeps the last scale.
        evalTimer += Time.unscaledDeltaTime;
        if (evalTimer < 0.35f) return;
        evalTimer = 0f;

        float avg = PerfStats.FrameMsAvg;
        float budget = PerfStats.TargetFrameMs;          // 16.67 ms at 60 fps, 33.33 ms at 30 fps
        float load = PerfStats.GpuLoad;                  // avg / budget
        float effect = PerfStats.EffectLoad;             // rain, explosions, dense traffic
        float worst = PerfStats.FrameMsWorst;

        // GPU load estimate: measured frame time is the proxy on a phone (no GPU timer is exposed to scripts).
        // When the frame time misses the budget, or a heavy effect is active and we are close to the budget,
        // drop the render scale one step. Big explosions/rain give a faster, bigger step.
        bool overBudget = load > 0.97f || (worst > budget * 1.6f && avg > budget * 0.85f);
        bool effectStress = effect > 0.55f && load > 0.84f;
        bool denseStress = effect > 0.30f && load > 0.90f;

        if (overBudget || effectStress || denseStress)
        {
            recoverTimer = 0f;
            float step = (load > 1.15f || effect > 0.7f) ? 0.07f : 0.035f;
            float next = Mathf.Max(CurrentMin, CurrentScale - step);
            if (next < CurrentScale - 0.001f) SetScale(next);
        }
        else if (load < 0.80f && effect < 0.40f)
        {
            // Frame time recovered: step back up after a short steady period.
            recoverTimer += 0.35f;
            if (recoverTimer >= 1.4f)
            {
                recoverTimer = 1.0f;
                float next = Mathf.Min(CurrentMax, CurrentScale + 0.025f);
                if (next > CurrentScale + 0.001f) SetScale(next);
            }
        }
        else
        {
            recoverTimer = Mathf.Max(0f, recoverTimer - 0.15f);
        }
    }

    private void SetScale(float scale)
    {
        CurrentScale = Mathf.Clamp(scale, 0f, 1f);
        AppliedScale();
    }

    private void AppliedScale()
    {
        if (Mathf.Abs(appliedScale - CurrentScale) < 0.0005f) return;
        appliedScale = CurrentScale;
        if (cameraRef != null) cameraRef.allowDynamicResolution = true;
        ScalableBufferManager.ResizeBuffers(CurrentScale, CurrentScale);
        ScaleChanges++;
        LastChangeTime = Time.unscaledTime;
    }

    private void LateUpdate()
    {
        // Apply pending scale once the camera is valid, and keep it applied after a camera swap.
        if (DynamicEnabled && cameraRef != null)
        {
            if (Mathf.Abs(appliedScale - CurrentScale) > 0.0005f) AppliedScale();
        }
    }
}

/// <summary>Optional in-game numbers for reading performance on the phone (Settings > PERFORMANCE OVERLAY).</summary>
[DisallowMultipleComponent]
public class PerfOverlay : MonoBehaviour
{
    private Canvas canvas;
    private RectTransform panel;
    private readonly StringBuilder sb = new StringBuilder(320);
    private Text text;
    private float nextRefresh;
    private int shownDrawCalls, shownTriangles;
    private float shownFps, shownMs, shownWorst, shownGcKb, shownScale;
    private int shownMode = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<PerfDirector>() == null) new GameObject("Perf Director").AddComponent<PerfDirector>();
        if (FindAnyObjectByType<PerfOverlay>() == null) new GameObject("Perf Overlay").AddComponent<PerfOverlay>();
    }

    private void Awake()
    {
        const float w = 560f, h = 196f;
        canvas = GlassUI.MakeCanvas(transform, "PerfOverlayCanvas", 460);
        RectTransform root = GlassUI.Rect("PerfPanel", canvas.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(w, h));
        panel = root;
        var bg = root.gameObject.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = GlassUI.RoundFill;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.color = new Color(0.01f, 0.02f, 0.06f, 0.72f);
        bg.raycastTarget = false;
        GlassUI.Image(root, "Stroke", GlassUI.RoundStroke, new Color(0.4f, 0.9f, 1f, 0.6f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, h));
        text = GlassUI.Text(root, "Text", "", 22, new Color(0.85f, 0.97f, 1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -12f), new Vector2(w - 36f, h - 24f), TextAnchor.UpperLeft, true, FontStyle.Normal);
        text.lineSpacing = 1.12f;
        // v0.3.1: keep the canvas enabled and hide only the panel. A root canvas that is
        // disabled in Awake and enabled later did not draw until the next state change.
        panel.gameObject.SetActive(false);
    }

    private void Update()
    {
        bool show = GameSettings.PerfOverlay && (GameFlow.Playing || GameFlow.State == GameState.Paused || GameFlow.State == GameState.Menu);
        if (panel != null && panel.gameObject.activeSelf != show) panel.gameObject.SetActive(show);
        if (!show) return;
        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.25f;

        shownFps = PerfStats.Fps;
        shownMs = PerfStats.FrameMsAvg;
        shownWorst = PerfStats.FrameMsWorst;
        shownGcKb = PerfStats.GcBytesPerFrame / 1024f;
        shownDrawCalls = PerfStats.DrawCalls;
        shownTriangles = PerfStats.Triangles;
        shownScale = PerfStats.RenderScale;
        PerfDirector dir = PerfDirector.Instance;
        if (dir != null) shownScale = dir.CurrentScale;
        shownMode = GameSettings.Quality;

        sb.Length = 0;
        sb.Append("FPS ").Append(shownFps.ToString("0")).Append("   FRAME ").Append(shownMs.ToString("0.0")).Append(" ms   WORST ").Append(shownWorst.ToString("0.0")).Append(" ms\n");
        sb.Append("GC ").Append(shownGcKb.ToString("0.0")).Append(" KB/frame   DRAW CALLS ").Append(shownDrawCalls).Append("   TRIS ").Append(shownTriangles).Append('\n');
        sb.Append("RENDER SCALE ").Append(Mathf.RoundToInt(shownScale * 100f)).Append("%   MODE ").Append(GameSettings.QualityNames[Mathf.Clamp(shownMode, 0, 2)]).Append('\n');
        sb.Append("EFFECT LOAD ").Append(Mathf.RoundToInt(PerfStats.EffectLoad * 100f)).Append("%   RES ").Append(Screen.width).Append('x').Append(Screen.height);
        text.text = sb.ToString();
    }
}
