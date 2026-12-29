using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.3.0 missions: five jobs started from the PHONE or from the gold MISSION BOARD beside the
/// safehouse. Each job has a world marker with a light beam, an objective line on the HUD, a time
/// limit, and a cash reward. Progress is saved in save.json.
/// </summary>
[DisallowMultipleComponent]
public class MissionSystem : MonoBehaviour
{
    public static MissionSystem Instance { get; private set; }

    public const int Count = 5;
    public static readonly Vector3 BoardPos = new Vector3(13.4f, 0.18f, -82f);
    public const float BoardRadius = 2.3f;
    private const float CheckpointRadius = 11f;
    private const float EnemyAreaRadius = 3.6f;

    private enum Kind { Delivery, Cleanup, Repo, RingRush, Showdown }

    private class MissionDef
    {
        public Kind kind;
        public string name, brief;
        public int reward;
        public float time;
        public Vector3[] points;
        public int enemies;
        public float enemyHp;
    }

    private static readonly Color Gold = new Color(1f, 0.82f, 0.28f, 1f);
    private static readonly Color Coral = new Color(1f, 0.42f, 0.36f, 1f);
    private static readonly Color Cyan = new Color(0.42f, 0.88f, 1f, 1f);

    private static readonly MissionDef[] Defs =
    {
        new MissionDef
        {
            kind = Kind.Delivery, name = "SUNSET DELIVERY", brief = "Drive 3 checkpoints across the city", reward = 400, time = 135f,
            points = new[] { new Vector3(1.85f, 0.03f, 44f), new Vector3(-70f, 0.03f, 629.375f), new Vector3(-265.375f, 0.03f, 380f) }
        },
        new MissionDef
        {
            kind = Kind.Cleanup, name = "BEACH CLEANUP", brief = "Take out 3 troublemakers on the sand", reward = 350, time = 95f, enemies = 3, enemyHp = 70f,
            points = new[] { new Vector3(27f, 0.15f, -64f), new Vector3(31f, 0.15f, -86f), new Vector3(25f, 0.15f, -104f) }
        },
        new MissionDef
        {
            kind = Kind.Repo, name = "REPO RUN", brief = "Jack a traffic car, then lose the cops", reward = 500, time = 220f
        },
        new MissionDef
        {
            kind = Kind.RingRush, name = "RING ROAD RUSH", brief = "Blast through 6 gates on the ring road", reward = 600, time = 190f,
            points = new[]
            {
                new Vector3(-120f, 0.03f, -489.375f), new Vector3(-265.375f, 0.03f, -300f), new Vector3(-265.375f, 0.03f, 80f),
                new Vector3(-265.375f, 0.03f, 470f), new Vector3(-130f, 0.03f, 629.375f), new Vector3(1.85f, 0.03f, 470f)
            }
        },
        new MissionDef
        {
            kind = Kind.Showdown, name = "DOCKS SHOWDOWN", brief = "Clear 4 gang members at the docks", reward = 700, time = 115f, enemies = 4, enemyHp = 85f,
            points = new[] { new Vector3(-289f, 0.03f, 148f), new Vector3(-296f, 0.03f, 154f), new Vector3(-285f, 0.03f, 160f), new Vector3(-292f, 0.03f, 168f) }
        },
    };

    // ---- public state for the HUD, phone and minimap
    public bool HasActive => active >= 0;
    public int ActiveIndex => active;
    public int CompletedCount { get; private set; }
    public string ObjectiveText { get; private set; } = "";
    public float TimeLeft { get; private set; } = -1f;
    public string CurrentPrompt { get; private set; } = "";
    public string BannerText { get; private set; } = "";
    public Color BannerColor { get; private set; } = Color.white;
    public float BannerUntil { get; private set; } = -1f;
    public int LastReward { get; private set; }

    private readonly bool[] done = new bool[Count];
    private int active = -1;
    private int stage;              // checkpoint index or repo phase
    private float deadline;
    private bool repoHadWanted;
    private float bannerUntil;
    private readonly List<TargetDummy> enemies = new List<TargetDummy>(4);
    private PlayerController player;
    private Camera cam;

    // board marker
    private Transform boardPad, boardBeam;
    private TextMesh boardText;
    private Material boardPadMat, boardBeamMat;
    // active mission target marker
    private Transform targetPad, targetBeam;
    private TextMesh targetText;
    private Material targetPadMat, targetBeamMat;
    private float targetRadius = 4f;

    public static string MissionName(int i) { return Defs[i].name; }
    /// <summary>World point shown as the mission pin on the map (first objective, or the mission board for the repo run).</summary>
    public static Vector3 MissionPinPosition(int i)
    {
        if (i < 0 || i >= Count) return BoardPos;
        Vector3[] pts = Defs[i].points;
        return pts != null && pts.Length > 0 ? pts[0] : BoardPos;
    }
    public static string MissionBrief(int i) { return Defs[i].brief; }
    public int MissionReward(int i) { return done[i] ? Mathf.RoundToInt(Defs[i].reward * 0.25f) : Defs[i].reward; }
    public bool IsDone(int i) { return i >= 0 && i < Count && done[i]; }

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

    private void RebuildCamera() { cam = Camera.main; }

    // ---------------------------------------------------------------- markers

    private void BuildMarkers()
    {
        float y = GameUtil.GroundY(BoardPos.x, BoardPos.z, BoardPos.y, 2.5f, 6f);
        Vector3 bp = new Vector3(BoardPos.x, y, BoardPos.z);
        boardPadMat = MakeGlowMaterial(Gold, 1.1f);
        boardBeamMat = MakeBeamMaterial(Gold);
        boardPad = MakePad("MissionBoardPad", bp, 1.5f, boardPadMat);
        boardBeam = MakeBeam("MissionBoardBeam", bp, 1.1f, 7.5f, boardBeamMat);
        boardText = MakeLabel("MissionBoardLabel", bp + Vector3.up * 3.0f, 0.085f, Gold);
        boardText.text = "MISSIONS";

        Vector3 tp = new Vector3(0f, -100f, 0f);
        targetPadMat = MakeGlowMaterial(Cyan, 1.2f);
        targetBeamMat = MakeBeamMaterial(Cyan);
        targetPad = MakePad("MissionTargetPad", tp, 2.2f, targetPadMat);
        targetBeam = MakeBeam("MissionTargetBeam", tp, 1.0f, 26f, targetBeamMat);
        targetText = MakeLabel("MissionTargetLabel", tp + Vector3.up * 6.5f, 0.095f, Cyan);
        SetTargetMarker(tp, 4f, Cyan, false);
    }

    private Transform MakePad(string name, Vector3 pos, float radius, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(transform, false);
        go.transform.position = pos + Vector3.up * 0.07f;
        go.transform.localScale = new Vector3(radius * 2f, 0.025f, radius * 2f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.layer = 2;
        return go.transform;
    }

    private Transform MakeBeam(string name, Vector3 pos, float radius, float height, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(transform, false);
        go.transform.position = pos + Vector3.up * (height * 0.5f + 0.1f);
        go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        go.layer = 2;
        return go.transform;
    }

    private static Material MakeGlowMaterial(Color color, float emission)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        Color dark = color * 0.3f; dark.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", dark);
        if (m.HasProperty("_EmissionColor")) { m.SetColor("_EmissionColor", color * emission); m.EnableKeyword("_EMISSION"); }
        return m;
    }

    private static Material MakeBeamMaterial(Color color)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var m = new Material(sh);
        Color c = new Color(color.r, color.g, color.b, 0.28f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);   // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3100;
        }
        return m;
    }

    private TextMesh MakeLabel(string name, Vector3 pos, float charSize, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = pos;
        var t = go.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.font = font;
        t.fontSize = 64;
        t.characterSize = charSize;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.color = color;
        t.fontStyle = FontStyle.Bold;
        var tr = go.GetComponent<MeshRenderer>();
        if (font != null) tr.sharedMaterial = font.material;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        go.layer = 2;
        return t;
    }

    private void SetTargetMarker(Vector3 pos, float radius, Color color, bool show)
    {
        targetRadius = radius;
        if (targetPad == null) return;
        float y = GameUtil.GroundY(pos.x, pos.z, pos.y, 2.5f, 8f);
        Vector3 p = new Vector3(pos.x, y, pos.z);
        targetPad.position = p + Vector3.up * 0.07f;
        float d = radius * 2f;
        targetPad.localScale = new Vector3(d, 0.025f, d);
        targetBeam.position = p + Vector3.up * 13.1f;
        targetText.transform.position = p + Vector3.up * (radius < 5f ? 4.2f : 7.5f);
        if (targetPadMat != null) { targetPadMat.SetColor("_EmissionColor", color * 1.2f); targetPadMat.SetColor("_BaseColor", color * 0.3f); }
        if (targetBeamMat != null)
        {
            Color c = new Color(color.r, color.g, color.b, 0.28f);
            if (targetBeamMat.HasProperty("_BaseColor")) targetBeamMat.SetColor("_BaseColor", c);
            if (targetBeamMat.HasProperty("_Color")) targetBeamMat.SetColor("_Color", c);
        }
        if (targetText != null) targetText.color = color;
        if (targetPad.gameObject.activeSelf != show) targetPad.gameObject.SetActive(show);
        if (targetBeam.gameObject.activeSelf != show) targetBeam.gameObject.SetActive(show);
        if (targetText.gameObject.activeSelf != show) targetText.gameObject.SetActive(show);
    }

    // ---------------------------------------------------------------- start / stop

    /// <summary>Starts mission i. Returns false when another mission is running.</summary>
    public bool StartMission(int i, bool announce = true)
    {
        if (i < 0 || i >= Count || HasActive) return false;
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        if (player == null) return false;

        ClearEnemies();
        active = i;
        stage = 0;
        repoHadWanted = false;
        deadline = Time.time + Defs[i].time;
        TimeLeft = Defs[i].time;
        MissionDef d = Defs[i];

        if (d.kind == Kind.Cleanup || d.kind == Kind.Showdown)
        {
            for (int e = 0; e < d.enemies; e++)
            {
                Vector3 p = d.points[e];
                float y = GameUtil.GroundY(p.x, p.z, p.y, 2.5f, 8f);
                var go = new GameObject("MissionTarget_" + i + "_" + e);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(p.x, y + 0.02f, p.z);
                TargetDummy td = go.AddComponent<TargetDummy>();
                Color tint = d.kind == Kind.Showdown ? new Color(0.72f, 0.22f, 0.9f) : new Color(0.95f, 0.36f, 0.14f);
                td.Configure(d.enemyHp, tint, 99999f);
                td.FacePoint(Vector3.Lerp(p, new Vector3(-125f, p.y, 0f), 0.1f));
                enemies.Add(td);
            }
        }

        if (announce)
        {
            ShowBanner("MISSION STARTED  -  " + d.name, Gold, 2.4f);
            HudNotify.Show(d.brief, Color.white, 4f);
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayMission(true);
        }
        if (boardPad != null) boardPad.gameObject.SetActive(false);
        if (boardBeam != null) boardBeam.gameObject.SetActive(false);
        if (boardText != null) boardText.gameObject.SetActive(false);
        return true;
    }

    private void ShowBanner(string text, Color color, float seconds)
    {
        BannerText = text;
        BannerColor = color;
        BannerUntil = Time.unscaledTime + seconds;
    }

    private void ClearEnemies()
    {
        for (int e = 0; e < enemies.Count; e++)
            if (enemies[e] != null) Destroy(enemies[e].gameObject);
        enemies.Clear();
    }

    private void Finish()
    {
        ClearEnemies();
        active = -1;
        stage = 0;
        TimeLeft = -1f;
        ObjectiveText = "";
        if (targetPad != null) SetTargetMarker(targetPad.position, 4f, Cyan, false);
        if (boardPad != null) boardPad.gameObject.SetActive(true);
        if (boardBeam != null) boardBeam.gameObject.SetActive(true);
        if (boardText != null) boardText.gameObject.SetActive(true);
    }

    private void Complete()
    {
        MissionDef d = Defs[active];
        bool first = !done[active];
        done[active] = true;
        RecomputeCompleted();
        int reward = first ? d.reward : Mathf.RoundToInt(d.reward * 0.25f);
        LastReward = reward;
        if (MoneySystem.Instance != null) MoneySystem.Instance.Add(reward, "Mission: " + d.name);
        ShowBanner("MISSION COMPLETE  +$" + reward, Gold, 3f);
        HudNotify.Show(d.name + " COMPLETE" + (first ? "" : "  (REPLAY)"), Gold, 3.5f);
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayMission(true);
        Finish();
        SaveSystem.Save();
    }

    private void Fail(string why)
    {
        ShowBanner("MISSION FAILED  -  " + why, Coral, 2.8f);
        if (AudioDirector.Instance != null) AudioDirector.Instance.PlayMission(false);
        Finish();
    }

    private void RecomputeCompleted()
    {
        int c = 0;
        for (int i = 0; i < Count; i++) if (done[i]) c++;
        CompletedCount = c;
    }

    public void ResetProgress()
    {
        if (HasActive) Finish();
        for (int i = 0; i < Count; i++) done[i] = false;
        CompletedCount = 0;
        BannerUntil = -1f;
    }

    public bool[] ExportDone()
    {
        bool[] copy = new bool[Count];
        for (int i = 0; i < Count; i++) copy[i] = done[i];
        return copy;
    }

    public void ImportDone(bool[] source)
    {
        if (HasActive) Finish();
        for (int i = 0; i < Count; i++) done[i] = source != null && i < source.Length && source[i];
        RecomputeCompleted();
    }

    // ---------------------------------------------------------------- interact

    /// <summary>E / ENTER on foot at the mission board opens the phone mission list.</summary>
    public bool TryInteract(PlayerController p)
    {
        if (p == null || p.InCar || HasActive) return false;
        if (GameUtil.FlatDist(p.transform.position, BoardPos) > BoardRadius) return false;
        if (MenuSystem.Instance != null) MenuSystem.Instance.OpenPhoneMenu();
        return true;
    }

    // ---------------------------------------------------------------- objective marker info

    public bool TryGetObjective(out Vector3 pos, out float radius, out Color color)
    {
        pos = BoardPos; radius = BoardRadius; color = Gold;
        if (active >= 0)
        {
            MissionDef d = Defs[active];
            switch (d.kind)
            {
                case Kind.Delivery:
                case Kind.RingRush:
                    pos = d.points[Mathf.Clamp(stage, 0, d.points.Length - 1)];
                    radius = CheckpointRadius;
                    color = Gold;
                    return true;
                case Kind.Cleanup:
                case Kind.Showdown:
                    TargetDummy near = NearestEnemy(player != null ? player.transform.position : Vector3.zero);
                    if (near != null) { pos = near.transform.position; radius = 4f; color = Coral; return true; }
                    break;
                case Kind.Repo:
                    if (stage >= 1 && stage <= 2)
                    {
                        pos = Vector3.zero;
                        if (PoliceSpawner.Instance != null && PoliceSpawner.Instance.NearestChaserPos(player != null ? player.transform.position : Vector3.zero, out pos))
                        { radius = 6f; color = Coral; return true; }
                        pos = Vector3.zero;
                        return false;
                    }
                    break;
            }
        }
        pos = BoardPos; radius = BoardRadius; color = Gold;
        return true;
    }

    private TargetDummy NearestEnemy(Vector3 from)
    {
        TargetDummy best = null;
        float bestSq = float.MaxValue;
        for (int i = 0; i < enemies.Count; i++)
        {
            TargetDummy e = enemies[i];
            if (e == null || !e.IsAlive) continue;
            float d = GameUtil.FlatDistSq(from, e.transform.position);
            if (d < bestSq) { bestSq = d; best = e; }
        }
        return best;
    }

    private int AliveEnemies()
    {
        int n = 0;
        for (int i = 0; i < enemies.Count; i++) if (enemies[i] != null && enemies[i].IsAlive) n++;
        return n;
    }

    // ---------------------------------------------------------------- update

    private void Update()
    {
        if (player == null) { player = FindAnyObjectByType<PlayerController>(); if (player == null) return; }
        if (cam == null) cam = Camera.main;

        float now = Time.unscaledTime;
        float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3.2f);
        if (boardPad != null && boardPad.gameObject.activeSelf && cam != null)
        {
            if (boardPadMat != null) boardPadMat.SetColor("_EmissionColor", Gold * (0.75f + 0.7f * pulse));
            if (boardText != null) boardText.transform.rotation = cam.transform.rotation;
            float s = 1f + 0.06f * pulse;
            if (boardBeam != null) boardBeam.localScale = new Vector3(2.2f * s, 3.75f, 2.2f * s);
        }
        if (targetPad != null && targetPad.gameObject.activeSelf)
        {
            if (targetPadMat != null)
            {
                Color c = targetText != null ? targetText.color : Cyan;
                targetPadMat.SetColor("_EmissionColor", c * (0.85f + 0.8f * pulse));
            }
            if (targetBeam != null) targetBeam.localScale = new Vector3(2.0f * (1f + 0.07f * pulse), 13f, 2.0f * (1f + 0.07f * pulse));
            if (targetText != null && cam != null) targetText.transform.rotation = cam.transform.rotation;
        }

        UpdatePrompt();

        if (!HasActive) { ObjectiveText = ""; TimeLeft = -1f; return; }
        if (!GameFlow.Playing) return;

        MissionDef d = Defs[active];
        TimeLeft = Mathf.Max(0f, deadline - Time.time);
        if (TimeLeft <= 0f) { Fail("OUT OF TIME"); return; }
        if (player.Health <= 0.01f) { Fail("WASTED"); return; }

        Vector3 ppos = player.transform.position;
        switch (d.kind)
        {
            case Kind.Delivery: UpdateCheckpoints(d, ppos); break;
            case Kind.RingRush: UpdateCheckpoints(d, ppos); break;
            case Kind.Cleanup:
            case Kind.Showdown: UpdateEnemies(d, ppos); break;
            case Kind.Repo: UpdateRepo(ppos); break;
        }
    }

    private void UpdatePrompt()
    {
        if (!GameFlow.Playing || HasActive || player == null || player.InCar || player.Health <= 0f || MenuSystem.Instance == null || MenuSystem.Instance.CurrentView != MenuSystem.View.None)
        {
            CurrentPrompt = "";
            return;
        }
        CurrentPrompt = GameUtil.FlatDist(player.transform.position, BoardPos) <= BoardRadius ? "MISSION BOARD  [E] OPEN MISSIONS" : "";
    }

    private void UpdateCheckpoints(MissionDef d, Vector3 ppos)
    {
        int n = d.points.Length;
        Vector3 goal = d.points[Mathf.Clamp(stage, 0, n - 1)];
        float dist = GameUtil.FlatDist(ppos, goal);
        string where = GameUtil.FlatDist(ppos, goal).ToString("0");
        bool needCar = d.kind == Kind.Delivery || d.kind == Kind.RingRush;
        string action = d.kind == Kind.Delivery ? "DELIVER THE PACKAGE" : "RING ROAD RUSH";

        if (needCar && !player.InCar)
        {
            ObjectiveText = action + "  -  GET IN A CAR";
            SetTargetMarker(goal, CheckpointRadius, Gold, true);
            if (targetText != null) targetText.text = d.name + "\nGET A CAR";
            return;
        }

        float radius = CheckpointRadius + (player.InCar ? 2.5f : 0f);
        if (dist < radius)
        {
            stage++;
            if (AudioDirector.Instance != null) AudioDirector.Instance.PlayUiClick();
            if (stage >= n) { Complete(); return; }
            goal = d.points[stage];
            dist = GameUtil.FlatDist(ppos, goal);
            HudNotify.Show("CHECKPOINT " + stage + " / " + n, Gold, 1.6f);
        }
        ObjectiveText = action + "  -  CHECKPOINT " + (stage + 1) + " / " + n + "  -  " + dist.ToString("0") + "m";
        SetTargetMarker(goal, CheckpointRadius, d.kind == Kind.Delivery ? Gold : Cyan, true);
        if (targetText != null) targetText.text = d.name + "\nCHECKPOINT " + (stage + 1) + " / " + n;
    }

    private void UpdateEnemies(MissionDef d, Vector3 ppos)
    {
        int alive = AliveEnemies();
        if (alive <= 0) { Complete(); return; }
        TargetDummy near = NearestEnemy(ppos);
        string action = d.kind == Kind.Showdown ? "TAKE OUT THE DOCK GANG" : "CLEAN UP THE BEACH";
        float nd = near != null ? GameUtil.FlatDist(ppos, near.transform.position) : 0f;
        ObjectiveText = action + "  -  " + alive + " LEFT" + (near != null ? "  -  " + nd.ToString("0") + "m" : "");
        if (near != null)
        {
            SetTargetMarker(near.transform.position, EnemyAreaRadius, Coral, true);
            if (targetText != null) targetText.text = alive + " LEFT";
        }
        else SetTargetMarker(Vector3.zero, 4f, Coral, false);
    }

    private void UpdateRepo(Vector3 ppos)
    {
        WantedSystem wanted = WantedSystem.Instance;
        int stars = wanted != null ? wanted.Stars : 0;
        if (stage == 0)
        {
            bool stolenCar = player.InCar && player.car != null && player.car != player.OwnedCar && player.car.stolen;
            if (stolenCar)
            {
                stage = 1;
                repoHadWanted = stars > 0;
                if (!repoHadWanted && wanted != null) wanted.ReportCrime(CrimeType.CarTheft, ppos, true);
                HudNotify.Show("NOW LOSE THE COPS", Coral, 2.2f);
            }
        }
        if (stage == 1)
        {
            if (stars > 0) { repoHadWanted = true; }
            else if (repoHadWanted) { Complete(); return; }
            else if (Time.time > deadline - Defs[active].time + 6f && wanted != null)
            {
                wanted.ReportCrime(CrimeType.CarTheft, ppos, true);
            }
        }

        if (stage == 0)
        {
            ObjectiveText = "REPO RUN  -  JACK ANY TRAFFIC CAR (PRESS ENTER / EXIT BUTTON)";
            Vector3 tp = Vector3.zero;
            if (PoliceSpawner.Instance != null && PoliceSpawner.Instance.NearestChaserPos(ppos, out tp))
                SetTargetMarker(tp, 6f, Coral, true);
            else SetTargetMarker(Vector3.zero, 4f, Coral, false);
            if (targetText != null) targetText.text = "STEAL A CAR";
        }
        else
        {
            ObjectiveText = "REPO RUN  -  LOSE THE COPS  -  " + (stars > 0 ? new string('*', stars) + " STARS" : "BREAK LINE OF SIGHT");
            Vector3 tp = Vector3.zero;
            if (stars > 0 && wanted != null && wanted.PoliceSight && PoliceSpawner.Instance != null && PoliceSpawner.Instance.NearestChaserPos(ppos, out tp))
                SetTargetMarker(tp, 6f, Coral, true);
            else
            {
                // Guide to the safehouse when the player is clean enough to hide.
                SetTargetMarker(BoardPos, 8f, Cyan, true);
                if (targetText != null) targetText.text = "HIDE HERE";
            }
            if (stars > 0 && targetText != null && targetPad.gameObject.activeSelf && targetText.text == "HIDE HERE")
                targetText.text = "SHAKE THE COPS";
        }
    }
}
