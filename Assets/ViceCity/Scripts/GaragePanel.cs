using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// v0.3.0 liquid-glass garage panel. Opens when the player stops a car in a GARAGE marker:
/// dynamic respray / repair service button, ten paint swatches that repaint the car at once,
/// and a status line. It freezes the game as an overlay.
/// </summary>
[DefaultExecutionOrder(410)]
[DisallowMultipleComponent]
public class GaragePanel : MonoBehaviour
{
    public static GaragePanel Instance { get; private set; }

    private static readonly Color Ice = new Color(0.62f, 0.90f, 1f, 1f);
    private static readonly Color Pink = new Color(1f, 0.42f, 0.72f, 1f);
    private static readonly Color Mint = new Color(0.42f, 0.95f, 0.66f, 1f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.30f, 1f);
    private static readonly Color Coral = new Color(1f, 0.45f, 0.38f, 1f);
    private static readonly Color SoftWhite = new Color(0.94f, 0.96f, 1f, 0.96f);
    private static readonly Color Dim = new Color(0.72f, 0.76f, 0.86f, 0.74f);

    private class PanelButton
    {
        public RectTransform root;
        public Image fill;
        public Text label;
        public Color accent;
        public bool primary;
        public Action onClick;
        public float pressedUntil;
        public bool enabled = true;
    }

    private Canvas canvas;
    private CarController car;
    private Text statusText, cashText, carInfoText, serviceLabel;
    private Image serviceFill;
    private Text[] swatchLabels;
    private Image[] swatchRings;
    private Image[] swatchFills;
    private PanelButton serviceButton, closeButton;
    private float statusUntil = -1f;
    private Color statusDefaultColor = SoftWhite;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        Instance = this;
        Build();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Open(CarController target)
    {
        if (IsOpen || target == null) return;
        car = target;
        IsOpen = true;
        canvas.enabled = true;
        GameFlow.PushOverlay();
        statusUntil = -1f;
        SetStatus("Choose a paint colour or use the service button.", SoftWhite, 0f);
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        canvas.enabled = false;
        car = null;
        GameFlow.PopOverlay();
    }

    private void SetStatus(string text, Color color, float seconds = 3f)
    {
        statusText.text = text;
        statusText.color = color;
        statusDefaultColor = color;
        statusUntil = seconds > 0f ? Time.unscaledTime + seconds : -1f;
    }

    private void Update()
    {
        if (!IsOpen) return;
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (statusUntil > 0f && Time.unscaledTime > statusUntil) { statusUntil = -1f; statusText.color = Dim; }

        Vector2 pos;
        if (UiTap.Pressed(out pos))
        {
            AnimateButton(serviceButton);
            AnimateButton(closeButton);
            if (GlassUI.Hit(serviceButton.root, pos)) { TapService(); return; }
            if (GlassUI.Hit(closeButton.root, pos)) { Click(); Close(); return; }
            if (swatchRings != null && car != null)
            {
                for (int i = 0; i < swatchRings.Length; i++)
                {
                    if (!GlassUI.Hit((RectTransform)swatchRings[i].transform, pos)) continue;
                    car.SetPaint(i);
                    Click();
                    SetStatus("PAINTED  -  " + CarController.PaintNames[i], Mint);
                    Refresh();
                    return;
                }
            }
        }
        // Pressed scale reset.
        Relax(serviceButton);
        Relax(closeButton);
    }

    private void Click() { if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick(); }

    private static void AnimateButton(PanelButton b)
    {
        if (b == null) return;
        b.pressedUntil = Time.unscaledTime + 0.13f;
        b.root.localScale = new Vector3(0.965f, 0.965f, 1f);
    }

    private static void Relax(PanelButton b)
    {
        if (b == null) return;
        if (b.root.localScale.x < 0.999f && Time.unscaledTime > b.pressedUntil) b.root.localScale = Vector3.one;
    }

    private void TapService()
    {
        if (car == null || MoneySystem.Instance == null) return;
        WantedSystem wanted = WantedSystem.Instance;
        int stars = wanted != null ? wanted.Stars : 0;
        bool damaged = car.Health < car.MaxHealth - 0.5f;
        if (stars > 0)
        {
            if (!MoneySystem.Instance.Spend(MoneySystem.ResprayCost, "Respray")) { Deny(MoneySystem.ResprayCost); return; }
            wanted.Respray();
            car.Repair();
            WorldMarkers.Instance?.NotifyService(true);
            Click();
            SetStatus("RESPRAYED  -  NEW PAINT AND THE POLICE LOST YOU", Mint);
        }
        else if (damaged)
        {
            if (!MoneySystem.Instance.Spend(MoneySystem.RepairCost, "Repair")) { Deny(MoneySystem.RepairCost); return; }
            car.Repair();
            WorldMarkers.Instance?.NotifyService(false);
            Click();
            SetStatus("REPAIRED  -  CAR BACK TO 100%", Mint);
        }
        Refresh();
    }

    private void Deny(int cost)
    {
        Click();
        SetStatus("NOT ENOUGH CASH  -  NEED $" + cost, Coral);
    }

    private void Refresh()
    {
        if (car == null) return;
        MoneySystem money = MoneySystem.Instance;
        WantedSystem wanted = WantedSystem.Instance;
        int stars = wanted != null ? wanted.Stars : 0;
        cashText.text = "$" + (money != null ? money.Cash : 0);
        carInfoText.text = "CAR CONDITION  " + Mathf.CeilToInt(car.HealthRatio * 100f) + "%" + (stars > 0 ? "   -   WANTED  " + new string('*', stars) : "   -   NO POLICE");
        carInfoText.color = stars > 0 ? Coral : (car.HealthRatio < 0.5f ? Gold : Mint);

        bool damaged = car.Health < car.MaxHealth - 0.5f;
        if (serviceButton != null)
        {
            if (stars > 0)
            {
                serviceLabel.text = "RESPRAY + REPAIR   $" + MoneySystem.ResprayCost;
                serviceButton.enabled = money == null || money.Cash >= MoneySystem.ResprayCost;
                serviceButton.primary = true;
            }
            else if (damaged)
            {
                serviceLabel.text = "REPAIR CAR   $" + MoneySystem.RepairCost;
                serviceButton.enabled = money == null || money.Cash >= MoneySystem.RepairCost;
                serviceButton.primary = true;
            }
            else
            {
                serviceLabel.text = "CAR IS IN PERFECT SHAPE";
                serviceButton.enabled = false;
                serviceButton.primary = false;
            }
            serviceButton.fill.color = !serviceButton.enabled ? new Color(0.3f, 0.33f, 0.42f, 0.5f) : (serviceButton.primary ? new Color(0.98f, 0.36f, 0.62f, 0.94f) : new Color(0.1f, 0.13f, 0.25f, 0.62f));
            serviceLabel.color = serviceButton.enabled ? Color.white : new Color(1f, 1f, 1f, 0.5f);
        }

        int active = car.PaintChosen ? car.PaintIndex : -1;
        if (swatchRings != null)
        {
            for (int i = 0; i < swatchRings.Length; i++)
            {
                swatchRings[i].color = i == active ? Color.white : new Color(1f, 1f, 1f, 0.28f);
                swatchRings[i].rectTransform.sizeDelta = i == active ? new Vector2(166f, 112f) : new Vector2(156f, 102f);
            }
        }
    }

    // ---------------------------------------------------------------- build

    private void Build()
    {
        canvas = GlassUI.MakeCanvas(transform, "GarageCanvas", 320);
        RectTransform root = GlassUI.FullRect("GarageRoot", canvas.transform);

        var dim = GlassUI.Image(root, "Dim", GlassUI.Disc, new Color(0.01f, 0.015f, 0.05f, 0.68f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5000f, 3000f));
        dim.type = Image.Type.Simple;
        GlassUI.Image(root, "GlowPink", GlassUI.SoftCircle, new Color(1f, 0.30f, 0.62f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-420f, 140f), new Vector2(940f, 940f)).type = Image.Type.Simple;
        GlassUI.Image(root, "GlowCyan", GlassUI.SoftCircle, new Color(0.25f, 0.82f, 1f, 0.22f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(430f, -150f), new Vector2(920f, 920f)).type = Image.Type.Simple;

        RectTransform panel = GlassUI.GlassPanel(root, "GaragePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1220f, 850f), new Color(0.045f, 0.06f, 0.14f, 0.64f), 0.46f);
        GlassUI.Image(panel, "Accent", GlassUI.RoundFill, new Color(0.30f, 0.85f, 1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -34f), new Vector2(10f, 50f));
        GlassUI.Text(panel, "Title", "GARAGE WORKS", 50, Color.white, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -30f), new Vector2(600f, 58f), TextAnchor.MiddleLeft);
        cashText = GlassUI.Text(panel, "Cash", "$0", 44, Mint, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -30f), new Vector2(320f, 56f), TextAnchor.MiddleRight);
        carInfoText = GlassUI.Text(panel, "CarInfo", "", 25, Mint, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(72f, -92f), new Vector2(1000f, 34f), TextAnchor.MiddleLeft);

        // Paint swatches: 10 colours, 5 per row.
        GlassUI.Text(panel, "PaintTitle", "PAINT", 24, Ice, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -150f), new Vector2(300f, 30f), TextAnchor.MiddleLeft);
        int n = CarController.PaintNames.Length;
        swatchRings = new Image[n];
        swatchFills = new Image[n];
        swatchLabels = new Text[n];
        for (int i = 0; i < n; i++)
        {
            int col = i % 5, row = i / 5;
            Vector2 p = new Vector2(-470f + col * 188f + 70f, -238f - row * 142f);
            RectTransform tile = GlassUI.Rect("Swatch" + i, panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), p, new Vector2(156f, 102f));
            var fill = tile.gameObject.AddComponent<Image>();
            fill.sprite = GlassUI.RoundFill; fill.type = Image.Type.Sliced;
            fill.color = CarController.PaintColors[i];
            fill.raycastTarget = false;
            GlassUI.Image(tile, "Gloss", GlassUI.RoundFill, new Color(1f, 1f, 1f, 0.20f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(140f, 34f));
            var ring = GlassUI.Image(tile, "Ring", GlassUI.RoundStroke, new Color(1f, 1f, 1f, 0.28f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(156f, 102f));
            ring.transform.SetAsLastSibling();
            swatchRings[i] = ring;
            swatchFills[i] = fill;
            swatchLabels[i] = GlassUI.Text(panel, "SwatchLabel" + i, CarController.PaintNames[i], 18, SoftWhite, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(p.x, p.y - 106f), new Vector2(186f, 24f), TextAnchor.MiddleCenter);
        }

        // Service + close buttons.
        serviceButton = MakeButton(panel, "Service", "RESPRAY + REPAIR  $150", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(680f, 86f), new Color(0.98f, 0.36f, 0.62f, 0.94f), true, 34, TapService);
        serviceLabel = serviceButton.label;
        closeButton = MakeButton(panel, "Close", "CLOSE", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(280f, 56f), new Color(0.28f, 0.86f, 1f, 0.95f), false, 26, delegate { Click(); Close(); });

        statusText = GlassUI.Text(panel, "Status", "", 24, SoftWhite, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1100f, 34f), TextAnchor.MiddleCenter);

        canvas.enabled = false;
    }

    private PanelButton MakeButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color accent, bool primary, int fontSize, System.Action onClick)
    {
        var b = new PanelButton { accent = accent, primary = primary, onClick = onClick };
        b.root = GlassUI.Rect(name + "_Root", parent, anchor, pivot, pos, size);
        GlassUI.Image(b.root, "Shadow", GlassUI.RoundFill, new Color(0f, 0f, 0.03f, 0.35f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), size + new Vector2(8f, 10f));
        b.fill = GlassUI.Image(b.root, "Fill", GlassUI.RoundFill, primary ? accent : new Color(0.1f, 0.13f, 0.25f, 0.62f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        GlassUI.Image(b.root, "Sheen", GlassUI.RoundFill, new Color(1f, 1f, 1f, primary ? 0.20f : 0.08f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(size.x - 10f, Mathf.Min(30f, size.y * 0.42f)));
        GlassUI.Image(b.root, "Stroke", GlassUI.RoundStroke, primary ? new Color(1f, 1f, 1f, 0.55f) : new Color(accent.r, accent.g, accent.b, 0.72f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        b.label = GlassUI.Text(b.root, "Label", text, fontSize, SoftWhite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAnchor.MiddleCenter);
        return b;
    }
}
