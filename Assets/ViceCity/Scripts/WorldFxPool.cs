using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// v0.3.1 pooled world effects: explosion fireballs (one pooled ParticleSystem per slot, no Instantiate in play),
/// and pooled floating cash popups (world-space canvases). Everything is created once on first use and reused.
/// </summary>
[DefaultExecutionOrder(-80)]
public class WorldFxPool : MonoBehaviour
{
    public static WorldFxPool Instance { get; private set; }

    private const int ExplosionCount = 6;
    private const int PopupCount = 10;

    private ParticleSystem[] explosions;
    private int explosionHead;

    private RectTransform[] popups;
    private Text[] popupTexts;
    private float[] popupUntil;
    private Vector3[] popupBase;
    private int popupHead;
    private Canvas popupCanvas;
    private Camera cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<WorldFxPool>() == null) new GameObject("World FX Pool").AddComponent<WorldFxPool>();
    }

    private void Awake()
    {
        Instance = this;
        BuildExplosions();
        BuildPopups();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildExplosions()
    {
        explosions = new ParticleSystem[ExplosionCount];
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material mat = new Material(sh);
        mat.name = "RT_ExplosionMat";
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        for (int i = 0; i < ExplosionCount; i++)
        {
            var go = new GameObject("ExplosionFX" + i);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.maxParticles = 90;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 13f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.25f, 0.95f), new Color(1f, 0.3f, 0.12f, 0.9f));
            main.gravityModifier = -0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.7f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            explosions[i] = ps;
        }
    }

    private void BuildPopups()
    {
        var canvasGo = new GameObject("MoneyPopupCanvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        popupCanvas = canvasGo.AddComponent<Canvas>();
        popupCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        popupCanvas.sortingOrder = 195;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(GlassUI.RefWidth, GlassUI.RefHeight);
        scaler.matchWidthOrHeight = 0.5f;
        popupCanvas.enabled = false;
        popups = new RectTransform[PopupCount];
        popupTexts = new Text[PopupCount];
        popupUntil = new float[PopupCount];
        popupBase = new Vector3[PopupCount];
        for (int i = 0; i < PopupCount; i++)
        {
            Text t = GlassUI.Text(popupCanvas.transform, "Popup" + i, "", 34, new Color(0.45f, 0.95f, 0.60f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 44f), TextAnchor.MiddleCenter);
            popups[i] = t.rectTransform;
            popupTexts[i] = t;
            popups[i].gameObject.SetActive(false);
        }
    }

    /// <summary>Pooled explosion burst at a world point (car wreck, big crash).</summary>
    public static void Explosion(Vector3 pos)
    {
        if (Instance == null) return;
        Instance.PlayExplosion(pos);
        PerfStats.PulseExplosion();
    }

    private void PlayExplosion(Vector3 pos)
    {
        if (explosions == null) return;
        ParticleSystem ps = explosions[explosionHead];
        explosionHead = (explosionHead + 1) % ExplosionCount;
        ps.transform.position = pos + Vector3.up * 0.8f;
        ps.Emit(70);
    }

    /// <summary>Pooled floating cash text above a world point ("+$250 Car sold").</summary>
    public static void MoneyPopup(Vector3 world, string text, bool negative)
    {
        if (Instance == null || string.IsNullOrEmpty(text)) return;
        Instance.PlayPopup(world, text, negative);
    }

    private void PlayPopup(Vector3 world, string text, bool negative)
    {
        if (popups == null) return;
        int i = popupHead;
        popupHead = (popupHead + 1) % PopupCount;
        popupTexts[i].text = text;
        popupTexts[i].color = negative ? new Color(1f, 0.45f, 0.38f, 1f) : new Color(0.45f, 0.95f, 0.60f, 1f);
        popupBase[i] = world + Vector3.up * 2.2f;
        popupUntil[i] = Time.unscaledTime + 1.3f;
        if (!popups[i].gameObject.activeSelf) popups[i].gameObject.SetActive(true);
    }

    private void LateUpdate()
    {
        if (popups == null) return;
        bool any = false;
        float now = Time.unscaledTime;
        if (cam == null) cam = Camera.main;
        for (int i = 0; i < PopupCount; i++)
        {
            if (!popups[i].gameObject.activeSelf) continue;
            float left = popupUntil[i] - now;
            if (left <= 0f) { popups[i].gameObject.SetActive(false); continue; }
            any = true;
            if (cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(popupBase[i] + Vector3.up * (1.3f - left) * 0.8f);
                if (sp.z > 0f)
                {
                    Vector2 local;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)popupCanvas.transform, sp, null, out local);
                    popups[i].anchoredPosition = local;
                    Color c = popupTexts[i].color; c.a = Mathf.Clamp01(left / 0.4f); popupTexts[i].color = c;
                }
                else popups[i].gameObject.SetActive(false);
            }
        }
        if (popupCanvas.enabled != any && !any) popupCanvas.enabled = false;
        else if (any && !popupCanvas.enabled) popupCanvas.enabled = true;
    }
}
