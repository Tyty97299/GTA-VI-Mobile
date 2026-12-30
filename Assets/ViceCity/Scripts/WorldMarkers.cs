using UnityEngine;

public enum MarkerKind
{
    Atm,
    Store,
    Clinic,
    ChopShop,
    Garage
}

/// <summary>
/// World markers for money: rob an ATM or a store, heal at the clinic, sell a stolen car at the
/// chop shop, respray / repair at the garage. Built at runtime with simple glowing pads and a
/// floating label. One Update loop checks what the player is standing or parked in.
/// </summary>
[DisallowMultipleComponent]
public class WorldMarkers : MonoBehaviour
{
    public static WorldMarkers Instance { get; private set; }

    private class Marker
    {
        public MarkerKind kind;
        public Vector3 pos;
        public float radius;
        public string label;
        public Color color;
        public float cooldownUntil;
        public Transform pad;
        public Material material;
        public TextMesh text;
        public float baseY;
        public float stableTime;
        public bool armed = true;
    }

    // Boulevard right sidewalk (y 0.18) and right kerb lane (y 0.03) near the player spawn (12.3, -88).
    private static readonly Vector3 AtmPos = new Vector3(13.5f, 0.18f, -70f);
    private static readonly Vector3 StorePos = new Vector3(13.5f, 0.18f, -108f);
    private static readonly Vector3 ClinicPos = new Vector3(13.2f, 0.18f, -96f);
    private static readonly Vector3 ChopPos = new Vector3(6.0f, 0f, -40f);
    private static readonly Vector3 GaragePos = new Vector3(6.2f, 0f, -116f);

    // District markers give a reason to drive the full loop: Downtown (clinic, ATM), Docks (chop
    // shop, garage), Suburbs (store, stadium ATM). The beach strip keeps its five markers above.
    private static readonly Vector3 DowntownClinicPos = new Vector3(-112.6f, 0.18f, 650f);
    private static readonly Vector3 DowntownAtmPos = new Vector3(-102f, 0.18f, 637.4f);
    private static readonly Vector3 DocksChopPos = new Vector3(-292f, 0.03f, 138f);
    private static readonly Vector3 DocksGaragePos = new Vector3(-292f, 0.03f, 246f);
    private static readonly Vector3 SuburbStorePos = new Vector3(-130f, 0.18f, -474.6f);
    private static readonly Vector3 StadiumAtmPos = new Vector3(-204f, 0.2f, -508f);

    public const float AtmCooldown = 25f;
    public const float StoreCooldown = 30f;
    public const float StableTimeNeeded = 0.9f;

    private Marker[] markers;
    private PlayerController player;
    private Camera cam;
    private Marker promptMarker;
    private string currentPrompt = "";

    public string CurrentPrompt => currentPrompt;
    public int RobberiesDone { get; private set; }
    public int CarsSold { get; private set; }
    public int HealsDone { get; private set; }
    public int RepairsDone { get; private set; }
    public int RespraysDone { get; private set; }

    // ---- v0.3.0 accessors for the minimap and the garage panel
    public int MarkerCount => markers != null ? markers.Length : 0;

    public bool GetMarker(int index, out Vector3 pos, out Color color)
    {
        pos = Vector3.zero; color = Color.white;
        if (markers == null || index < 0 || index >= markers.Length) return false;
        pos = markers[index].pos;
        color = markers[index].color;
        return true;
    }

    /// <summary>Called by the garage panel after a paid service.</summary>
    public void NotifyService(bool respray)
    {
        if (respray) RespraysDone++; else RepairsDone++;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController>();
        cam = Camera.main;
        BuildMarkers();
    }

    private void BuildMarkers()
    {
        markers = new Marker[]
        {
            Make(MarkerKind.Atm, AtmPos, 2.6f, "ATM  [E] ROB $120", new Color(1f, 0.80f, 0.25f)),
            Make(MarkerKind.Store, StorePos, 2.6f, "STORE  [E] ROB $160", new Color(1f, 0.50f, 0.20f)),
            Make(MarkerKind.Clinic, ClinicPos, 2.4f, "CLINIC  [E] HEAL $50", new Color(0.35f, 0.95f, 0.55f)),
            Make(MarkerKind.ChopShop, ChopPos, 4.6f, "CHOP SHOP  -  STOP TO SELL STOLEN CAR  $250", new Color(0.78f, 0.45f, 1f)),
            Make(MarkerKind.Garage, GaragePos, 4.6f, "GARAGE  -  STOP TO PAINT OR REPAIR", new Color(0.30f, 0.85f, 1f)),
            // Downtown
            Make(MarkerKind.Clinic, DowntownClinicPos, 2.4f, "CLINIC  [E] HEAL $50", new Color(0.35f, 0.95f, 0.55f)),
            Make(MarkerKind.Atm, DowntownAtmPos, 2.6f, "ATM  [E] ROB $120", new Color(1f, 0.80f, 0.25f)),
            // Docks
            Make(MarkerKind.ChopShop, DocksChopPos, 4.8f, "CHOP SHOP  -  STOP TO SELL STOLEN CAR  $250", new Color(0.78f, 0.45f, 1f)),
            Make(MarkerKind.Garage, DocksGaragePos, 4.8f, "GARAGE  -  STOP TO PAINT OR REPAIR", new Color(0.30f, 0.85f, 1f)),
            // Suburbs
            Make(MarkerKind.Store, SuburbStorePos, 2.6f, "STORE  [E] ROB $160", new Color(1f, 0.50f, 0.20f)),
            Make(MarkerKind.Atm, StadiumAtmPos, 2.6f, "ATM  [E] ROB $120", new Color(1f, 0.80f, 0.25f)),
        };
    }

    private Marker Make(MarkerKind kind, Vector3 pos, float radius, string label, Color color)
    {
        var m = new Marker { kind = kind, pos = pos, radius = radius, label = label, color = color, baseY = pos.y };

        float ground = GameUtil.GroundY(pos.x, pos.z, pos.y, 2.5f, 8f);

        var padGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        padGo.name = "Marker_" + kind;
        var col = padGo.GetComponent<Collider>();
        if (col != null) Destroy(col);
        padGo.transform.SetParent(transform, false);
        padGo.transform.position = new Vector3(pos.x, ground + 0.06f, pos.z);
        padGo.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
        var mr = padGo.GetComponent<MeshRenderer>();
        m.material = MakeMarkerMaterial(kind, color);
        mr.sharedMaterial = m.material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        m.pad = padGo.transform;
        m.pad.gameObject.layer = 2;

        var textGo = new GameObject("MarkerLabel_" + kind);
        textGo.transform.SetParent(transform, false);
        textGo.transform.position = new Vector3(pos.x, ground + 2.5f, pos.z);
        m.text = textGo.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        m.text.font = font;
        m.text.fontSize = 56;
        m.text.characterSize = 0.075f;
        m.text.anchor = TextAnchor.MiddleCenter;
        m.text.alignment = TextAlignment.Center;
        m.text.color = new Color(color.r, color.g, color.b, 1f);
        m.text.text = label;
        var tr = textGo.GetComponent<MeshRenderer>();
        if (font != null) tr.sharedMaterial = font.material;
        tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        tr.receiveShadows = false;
        textGo.layer = 2;
        return m;
    }

    private static Material MakeMarkerMaterial(MarkerKind kind, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader);
        m.name = "Marker_" + kind;
        // v0.4.0: matte dark pad. The old glossy mid-purple pad caught the street lamp, the sky reflection and bloom
        // and read as a flat pale-lilac disc on the wet road in night shots.
        Color dark = color * 0.10f;
        dark.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", dark);
        if (m.HasProperty("_Color")) m.SetColor("_Color", dark);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", color * 0.06f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
        if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        m.EnableKeyword("_EMISSION");
        return m;
    }

    private void Update()
    {
        if (player == null) { player = FindAnyObjectByType<PlayerController>(); if (player == null) return; }
        if (markers == null) return;
        if (cam == null) cam = Camera.main;

        float dt = Time.deltaTime;
        promptMarker = null;
        currentPrompt = "";
        if (!GameFlow.Playing || ShopMenuUI.IsOpen)
        {
            // Keep the world labels facing the camera behind the start menu and pause menu.
            if (cam != null)
                for (int i = 0; i < markers.Length; i++)
                    if (markers[i].text != null) markers[i].text.transform.rotation = cam.transform.rotation;
            return;
        }

        Vector3 playerPos = player.transform.position;
        CarController car = player.InCar ? player.car : null;
        Vector3 carPos = car != null ? car.transform.position : Vector3.zero;
        float carSpeed = car != null ? car.SpeedKmh : 0f;

        for (int i = 0; i < markers.Length; i++)
        {
            Marker m = markers[i];
            bool carMarker = m.kind == MarkerKind.ChopShop || m.kind == MarkerKind.Garage;
            bool cooling = Time.time < m.cooldownUntil;

            // Billboard label behind the camera.
            if (cam != null && m.text != null)
                m.text.transform.rotation = cam.transform.rotation;

            // Pad brightness: glow when the player is in the zone, dim when on cooldown.
            if (m.material != null)
            {
                bool inZone = carMarker
                    ? car != null && GameUtil.FlatDistSq(carPos, m.pos) < m.radius * m.radius
                    : !player.InCar && GameUtil.FlatDistSq(playerPos, m.pos) < m.radius * m.radius;
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f + i);
                // v0.4.0: was 1.6 / 0.8 (a bright disc under the new ACES bloom); keep the pad a subtle glow.
                float strength = cooling ? 0.0f : (inZone ? 0.34f : 0.05f * pulse);
                Color c = m.color * strength;
                c.a = 1f;
                if (m.material.HasProperty("_EmissionColor")) m.material.SetColor("_EmissionColor", c);
            }

            if (carMarker)
            {
                if (car == null) { m.stableTime = 0f; m.armed = true; continue; }
                bool inside = GameUtil.FlatDistSq(carPos, m.pos) < m.radius * m.radius;
                if (!inside || carSpeed > 3f) { m.stableTime = 0f; m.armed = true; continue; }
                if (m.kind == MarkerKind.Garage && GaragePanel.Instance != null && GaragePanel.Instance.IsOpen) { m.stableTime = 0f; continue; }
                m.stableTime += dt;
                if (promptMarker == null)
                {
                    promptMarker = m;
                    currentPrompt = m.kind == MarkerKind.ChopShop ? "CHOP SHOP: stop here to sell" : "GARAGE: stop here to open paint and repair";
                }
                if (m.stableTime >= StableTimeNeeded && m.armed)
                {
                    m.stableTime = 0f;
                    if (m.kind == MarkerKind.ChopShop) TrySellCar(car);
                    else if (GaragePanel.Instance != null) { m.armed = false; GaragePanel.Instance.Open(car); }
                    else TryGarage(car);
                }
            }
            else if (!player.InCar)
            {
                float d = GameUtil.FlatDist(playerPos, m.pos);
                if (d < m.radius)
                {
                    if (promptMarker == null)
                    {
                        promptMarker = m;
                        currentPrompt = m.label;
                    }
                }
            }
        }
    }

    /// <summary>E / ENTER on foot near an ATM, a store or the clinic.</summary>
    public bool TryInteract(PlayerController p)
    {
        if (p == null || p.InCar || markers == null) return false;
        Vector3 pos = p.transform.position;
        Marker best = null;
        float bestDist = float.MaxValue;
        for (int i = 0; i < markers.Length; i++)
        {
            Marker m = markers[i];
            if (m.kind == MarkerKind.ChopShop || m.kind == MarkerKind.Garage) continue;
            float d = GameUtil.FlatDist(pos, m.pos);
            if (d < m.radius && d < bestDist) { best = m; bestDist = d; }
        }
        if (best == null) return false;

        if (best.kind == MarkerKind.Clinic)
        {
            if (p.Health >= p.MaxHealth - 0.01f)
            {
                if (WantedSystem.Instance != null) { }
                return false;
            }
            if (MoneySystem.Instance == null || !MoneySystem.Instance.Spend(MoneySystem.ClinicCost, "Clinic")) return false;
            p.HealFull();
            HealsDone++;
            return true;
        }

        if (Time.time < best.cooldownUntil) return false;
        best.cooldownUntil = Time.time + (best.kind == MarkerKind.Atm ? AtmCooldown : StoreCooldown);

        int reward = best.kind == MarkerKind.Atm ? MoneySystem.AtmReward : MoneySystem.StoreReward;
        if (MoneySystem.Instance != null) MoneySystem.Instance.Add(reward, best.kind == MarkerKind.Atm ? "ATM robbed" : "Store robbed");
        RobberiesDone++;
        if (WantedSystem.Instance != null) WantedSystem.Instance.ReportCrime(CrimeType.Robbery, best.pos, true);
        WorldEvents.RaiseAlarm(best.pos, true);
        return true;
    }

    /// <summary>Sells a stolen car that is stopped in the chop shop zone.</summary>
    public bool TrySellCar(CarController car)
    {
        if (car == null || player == null) return false;
        if (!car.stolen)
        {
            return false;
        }
        Vector3 carPos = car.transform.position;
        Vector3 exitPos = carPos - car.transform.right * 2.2f;
        float groundY = GameUtil.GroundY(exitPos.x, exitPos.z, 0.1f, 2.5f, 8f);

        // Get the player out first, then take the car out of the pool.
        car.ForceStop();
        player.ExitCar(new Vector3(exitPos.x, groundY + 0.08f, exitPos.z));
        if (CarSpawner.Instance != null) CarSpawner.Instance.ConsumeCar(car);
        else car.gameObject.SetActive(false);

        if (MoneySystem.Instance != null) MoneySystem.Instance.Add(MoneySystem.CarSaleReward, "Car sold");
        CarsSold++;
        return true;
    }

    /// <summary>Respray (lose the police) or repair the car stopped in the garage zone.</summary>
    public bool TryGarage(CarController car)
    {
        if (car == null || MoneySystem.Instance == null) return false;
        WantedSystem wanted = WantedSystem.Instance;
        if (wanted != null && wanted.Stars > 0)
        {
            if (!MoneySystem.Instance.Spend(MoneySystem.ResprayCost, "Respray")) return false;
            wanted.Respray();
            RespraysDone++;
            return true;
        }
        if (car.Health < car.MaxHealth - 0.5f)
        {
            if (!MoneySystem.Instance.Spend(MoneySystem.RepairCost, "Repair")) return false;
            car.Repair();
            RepairsDone++;
            return true;
        }
        return false;
    }
}
