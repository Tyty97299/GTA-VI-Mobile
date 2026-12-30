using UnityEngine;

/// <summary>What a pedestrian is doing right now. Decided from needs, senses and memory, not a script.</summary>
public enum PedState
{
    Idle,
    Walk,
    Shop,
    Talk,
    Watch,
    Film,
    GoHome,
    Flee,
    Cower,
    RunToPolice,
    Fight,
    Down,
    GetUp
}

/// <summary>Shared low-poly outfit materials for pedestrians and police officers (made once).</summary>
public static class PedPalette
{
    public const int OutfitCount = 8;
    private static Material[][] outfits;
    private static Material[] policeOutfit;

    public static void Reset()
    {
        outfits = null;
        policeOutfit = null;
    }

    public static Material[] Outfit(int index)
    {
        if (outfits == null) Build();
        int i = ((index % OutfitCount) + OutfitCount) % OutfitCount;
        return outfits[i];
    }

    public static Material[] Police()
    {
        if (policeOutfit == null)
        {
            policeOutfit = new[]
            {
                MakeLit("CopShirt", new Color(0.10f, 0.16f, 0.34f), 0.35f),
                MakeLit("CopPants", new Color(0.07f, 0.09f, 0.15f), 0.3f),
                MakeLit("CopSkin", new Color(0.86f, 0.68f, 0.52f), 0.35f),
                MakeLit("CopHair", new Color(0.08f, 0.07f, 0.07f), 0.2f)
            };
        }
        return policeOutfit;
    }

    private static void Build()
    {
        Color[] shirts =
        {
            new Color(0.95f, 0.36f, 0.55f), new Color(0.20f, 0.75f, 0.80f), new Color(0.98f, 0.82f, 0.30f), new Color(0.92f, 0.92f, 0.88f),
            new Color(0.55f, 0.38f, 0.90f), new Color(0.25f, 0.70f, 0.42f), new Color(0.95f, 0.50f, 0.25f), new Color(0.15f, 0.22f, 0.42f)
        };
        Color[] pants =
        {
            new Color(0.16f, 0.18f, 0.26f), new Color(0.30f, 0.26f, 0.20f), new Color(0.12f, 0.12f, 0.14f), new Color(0.24f, 0.32f, 0.46f)
        };
        Color[] skins =
        {
            new Color(0.96f, 0.80f, 0.66f), new Color(0.80f, 0.60f, 0.44f), new Color(0.55f, 0.38f, 0.26f), new Color(0.34f, 0.24f, 0.18f)
        };
        outfits = new Material[OutfitCount][];
        for (int i = 0; i < OutfitCount; i++)
        {
            outfits[i] = new[]
            {
                MakeLit("PedShirt" + i, shirts[i], 0.3f),
                MakeLit("PedPants" + i, pants[i % pants.Length], 0.25f),
                MakeLit("PedSkin" + i, skins[(i * 3) % skins.Length], 0.35f),
                MakeLit("PedHair" + i, new Color(0.12f, 0.09f, 0.07f), 0.2f)
            };
        }
    }

    private static Material MakeLit(string name, Color color, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var m = new Material(shader);
        m.name = name;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }
}

/// <summary>Limb transforms and renderers of a small blocky human, reused by pedestrians and police officers.</summary>
public struct PedVisual
{
    public Transform root, torso, head, armL, armR, legL, legR;
    public Renderer torsoR, headR, hairR, armLR, armRR, legLR, legRR;
    public Vector3 torsoBase;
    public float torsoHeight;

    private static Mesh cubeMesh;

    private static Mesh CubeMesh()
    {
        if (cubeMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cubeMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(tmp);
            if (tmp != null) tmp = null;
        }
        return cubeMesh;
    }

    private static Transform AddPivot(Transform parent, string name, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.layer = 2; // Ignore Raycast
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = Vector3.one;
        return t;
    }

    private static Transform AddBox(Transform parent, string name, Material mat, Vector3 localPos, Vector3 scale, out Renderer renderer, bool shadows = false)
    {
        var go = new GameObject(name);
        go.layer = 2; // Ignore Raycast
        Transform t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        t.localRotation = Quaternion.identity;
        t.localScale = scale;
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = CubeMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        renderer = mr;
        return t;
    }

    public static PedVisual Build(Transform parent, Material[] outfit)
    {
        var v = new PedVisual();
        var rootGo = new GameObject("Visual");
        rootGo.layer = 2;
        v.root = rootGo.transform;
        v.root.SetParent(parent, false);

        v.torso = AddPivot(v.root, "TorsoPivot", new Vector3(0f, 1.22f, 0f));
        v.torsoBase = v.torso.localPosition;
        AddBox(v.torso, "Torso", outfit[0], Vector3.zero, new Vector3(0.44f, 0.60f, 0.26f), out v.torsoR, true);
        AddBox(v.torso, "Hips", outfit[1], new Vector3(0f, -0.34f, 0f), new Vector3(0.40f, 0.20f, 0.25f), out _, false);

        v.head = AddPivot(v.root, "HeadPivot", new Vector3(0f, 1.63f, 0f));
        AddBox(v.head, "Head", outfit[2], new Vector3(0f, 0.02f, 0f), new Vector3(0.24f, 0.28f, 0.24f), out v.headR, true);
        AddBox(v.head, "Hair", outfit[3], new Vector3(0f, 0.17f, -0.01f), new Vector3(0.26f, 0.08f, 0.26f), out v.hairR, false);

        v.armL = AddPivot(v.root, "ArmLPivot", new Vector3(-0.30f, 1.48f, 0f));
        AddBox(v.armL, "ArmL", outfit[0], new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.56f, 0.14f), out v.armLR, false);
        v.armR = AddPivot(v.root, "ArmRPivot", new Vector3(0.30f, 1.48f, 0f));
        AddBox(v.armR, "ArmR", outfit[0], new Vector3(0f, -0.26f, 0f), new Vector3(0.12f, 0.56f, 0.14f), out v.armRR, false);

        v.legL = AddPivot(v.root, "LegLPivot", new Vector3(-0.11f, 0.84f, 0f));
        AddBox(v.legL, "LegL", outfit[1], new Vector3(0f, -0.42f, 0f), new Vector3(0.16f, 0.84f, 0.19f), out v.legLR, false);
        v.legR = AddPivot(v.root, "LegRPivot", new Vector3(0.11f, 0.84f, 0f));
        AddBox(v.legR, "LegR", outfit[1], new Vector3(0f, -0.42f, 0f), new Vector3(0.16f, 0.84f, 0.19f), out v.legRR, false);

        v.torsoHeight = 1.22f;
        return v;
    }

    /// <summary>Switches the outfit materials on an already-built visual (pool reuse, no new objects).</summary>
    public void ApplyOutfit(Material[] outfit)
    {
        if (torsoR != null) torsoR.sharedMaterial = outfit[0];
        if (armLR != null) armLR.sharedMaterial = outfit[0];
        if (armRR != null) armRR.sharedMaterial = outfit[0];
        if (legLR != null) legLR.sharedMaterial = outfit[1];
        if (legRR != null) legRR.sharedMaterial = outfit[1];
        if (headR != null) headR.sharedMaterial = outfit[2];
        if (hairR != null) hairR.sharedMaterial = outfit[3];
    }
}

/// <summary>
/// One pedestrian agent. Needs (energy, social, curiosity) and personality (bravery, curiosity,
/// sociability) pick a goal; senses (sight cone, hearing gunshots / crashes / alarms) update a
/// threat memory; reactions (flee, cower, film, watch, run to police, fight) follow from that.
/// Pooled by PedestrianSpawner, no per-frame allocation, no network.
/// </summary>
[DisallowMultipleComponent]
public class Pedestrian : MonoBehaviour
{
    public PedState State { get; private set; }
    public int Index { get; private set; }
    public float StateTime { get; private set; }
    public float Speed { get; private set; }
    public Vector3 ThreatPos { get; private set; }
    public float LastFleeTime { get; private set; } = -100f;
    public float LastThreatTime { get; private set; } = -100f;
    public int Reactions { get; private set; }
    public Vector3 WatchPos { get; private set; }

    private const float LegLength = 0.84f;

    private PedestrianSpawner spawner;
    private SidewalkGraph graph;
    private PedVisual visual;
    private Transform tr;

    // personality (0..1) and needs
    private float bravery, curiosity, sociability;
    private float energy, socialNeed, curiosityNeed;

    // navigation
    private int node, prevNode, targetNode;
    private float lateral;
    private Vector3 moveTarget;
    private float stateDuration;
    private bool leaving;

    // senses and memory
    private float senseTimer;
    private float groundTimer;
    private float groundY;
    private int lastEventId;
    private bool partner;

    // animation and actions
    private float animPhase;
    private float attackCooldown;
    private float downTimer;
    private float cowerBlend;
    private float lieBlend;
    private int poseMode = -1;

    public void Init(PedestrianSpawner owner, int index, SidewalkGraph g)
    {
        spawner = owner;
        Index = index;
        graph = g;
        tr = transform;
        visual = PedVisual.Build(tr, PedPalette.Outfit(index));
        State = PedState.Idle;
        gameObject.SetActive(false);
    }

    /// <summary>Wakes this pooled pedestrian at a graph node, with fresh personality and needs.</summary>
    public void Activate(int startNode, int outfitIndex)
    {
        visual.ApplyOutfit(PedPalette.Outfit(outfitIndex));
        node = startNode;
        prevNode = -1;
        targetNode = startNode;
        lateral = (Random.value - 0.5f) * 1.1f;
        Vector3 p = graph.nodes[startNode];
        p.y = graph.nodes[startNode].y + 0.02f;
        tr.position = p;
        groundY = graph.nodes[startNode].y;
        groundTimer = Random.value * 0.3f;
        Speed = 0f;
        StateTime = 0f;
        leaving = false;
        partner = false;
        threatKind = 0;
        LastThreatTime = -100f;
        LastFleeTime = -100f;
        WatchPos = p;
        ThreatPos = p;
        downTimer = 0f;
        cowerBlend = 0f;
        lieBlend = 0f;
        poseMode = -1;
        attackCooldown = 0f;

        bravery = Random.value;
        curiosity = Random.value;
        sociability = Random.value;
        energy = 0.55f + Random.value * 0.45f;
        socialNeed = Random.value * 0.7f;
        curiosityNeed = Random.value * 0.6f;
        lastEventId = WorldEvents.LatestId;

        PickNextNode(2, 5);
        SetState(PedState.Walk, 0f);
        visual.root.localRotation = Quaternion.identity;
        visual.root.localPosition = Vector3.zero;
        gameObject.SetActive(true);
    }

    private int threatKind;

    private void SetState(PedState s, float duration)
    {
        State = s;
        StateTime = 0f;
        stateDuration = duration;
    }

    private Vector3 NodeTarget(int target)
    {
        Vector3 a = graph.nodes[node];
        Vector3 b = graph.nodes[target];
        Vector3 dir = b - a;
        dir.y = 0f;
        float len = dir.magnitude;
        if (len < 0.01f) return b;
        dir /= len;
        Vector3 side = new Vector3(-dir.z, 0f, dir.x);
        return new Vector3(b.x, 0f, b.z) + side * lateral;
    }

    private void PickNextNode(int minHops, int maxHops)
    {
        int cur = node;
        int prev = prevNode;
        int hops = Random.Range(minHops, maxHops + 1);
        for (int h = 0; h < hops; h++)
        {
            int next = graph.NextNode(cur, prev);
            if (next < 0 || next == cur) break;
            prev = cur;
            cur = next;
        }
        targetNode = cur;
        moveTarget = NodeTarget(cur);
        moveTarget.y = graph.nodes[cur].y;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0.0005f) return;
        StateTime += dt;
        socialNeed = Mathf.Min(1f, socialNeed + dt * 0.018f);
        curiosityNeed = Mathf.Min(1f, curiosityNeed + dt * 0.025f);
        energy = Mathf.Max(0f, energy - dt * 0.012f);

        senseTimer -= dt;
        if (senseTimer <= 0f)
        {
            senseTimer = 0.24f + (Index % 5) * 0.03f;
            Sense();
        }

        groundTimer -= dt;
        if (groundTimer <= 0f)
        {
            groundTimer = 0.3f + (Index % 7) * 0.025f;
            groundY = GameUtil.GroundY(tr.position.x, tr.position.z, groundY, 2.5f, 8f);
        }
        if (attackCooldown > 0f) attackCooldown -= dt;

        switch (State)
        {
            case PedState.Idle: TickIdle(dt); break;
            case PedState.Walk: TickWalk(dt); break;
            case PedState.Shop: TickShop(dt); break;
            case PedState.Talk: TickTalk(dt); break;
            case PedState.Watch: TickWatch(dt); break;
            case PedState.Film: TickFilm(dt); break;
            case PedState.GoHome: TickGoHome(dt); break;
            case PedState.Flee: TickFlee(dt); break;
            case PedState.Cower: TickCower(dt); break;
            case PedState.RunToPolice: TickRunToPolice(dt); break;
            case PedState.Fight: TickFight(dt); break;
            case PedState.Down: TickDown(dt); break;
            case PedState.GetUp: TickGetUp(dt); break;
        }

        if (State != PedState.Down && State != PedState.GetUp && State != PedState.Fight)
            CheckCarHit();

        Vector3 p = tr.position;
        p.y = Mathf.Lerp(p.y, groundY + 0.02f, 1f - Mathf.Exp(-12f * dt));
        tr.position = p;

        Animate(dt);
    }

    private void OnDisable()
    {
        if (spawner != null) spawner.NotifyDisabled(this);
    }

    // ---------------------------------------------------------------- movement

    /// <summary>Moves along the graph lane toward the current target node with sideways lane offset.</summary>
    private void StepAlongGraph(float wantSpeed, float dt)
    {
        Vector3 target = NodeTarget(targetNode);
        target.y = 0f;
        StepToward(target, wantSpeed, dt, true, false);
        if (GameUtil.FlatDist(tr.position, graph.nodes[targetNode]) < 0.75f)
        {
            prevNode = node;
            node = targetNode;
            ArriveAtNode();
        }
    }

    private void StepToward(Vector3 target, float wantSpeed, float dt, bool avoidObstacles, bool away)
    {
        Vector3 pos = tr.position;
        Vector3 to = target - pos;
        to.y = 0f;
        float dist = to.magnitude;
        Vector3 dir;
        if (away) dir = dist > 0.01f ? -to / dist : -tr.forward;
        else dir = dist > 0.05f ? to / dist : Vector3.zero;

        if (dir.sqrMagnitude > 0.0001f)
        {
            if (avoidObstacles)
            {
                Vector3 origin = pos + Vector3.up * 0.9f;
                if (Physics.SphereCast(origin, 0.26f, dir, out RaycastHit hit, 1.7f, GameUtil.GroundMask, QueryTriggerInteraction.Ignore) && hit.distance > 0.02f)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up, hit.normal);
                    tangent.y = 0f;
                    if (tangent.sqrMagnitude > 0.001f)
                    {
                        tangent.Normalize();
                        if (Vector3.Dot(tangent, dir) < 0f) tangent = -tangent;
                        dir = (tangent + dir * 0.3f).normalized;
                    }
                }
            }
            Speed = Mathf.MoveTowards(Speed, wantSpeed, 16f * dt);
            float yawTarget = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float yaw = Mathf.MoveTowardsAngle(tr.eulerAngles.y, yawTarget, 600f * dt);
            tr.rotation = Quaternion.Euler(0f, yaw, 0f);
            pos += dir * (Speed * dt);
        }
        else
        {
            Speed = Mathf.MoveTowards(Speed, 0f, 24f * dt);
        }

        if (spawner != null) pos += spawner.Separation(this, pos) * dt;
        tr.position = pos;
    }

    private void FacePoint(Vector3 point, float dt)
    {
        Vector3 to = point - tr.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0004f) return;
        float yawTarget = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        tr.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(tr.eulerAngles.y, yawTarget, 480f * dt), 0f);
        Speed = Mathf.MoveTowards(Speed, 0f, 24f * dt);
    }

    // ---------------------------------------------------------------- states

    private void ArriveAtNode()
    {
        float r = Random.value;
        if (leaving || energy < 0.22f && r < 0.5f)
        {
            PickNextNode(1, 3);
            SetState(PedState.GoHome, 0f);
            return;
        }
        if (socialNeed > 0.62f && r < 0.75f && spawner != null && spawner.TryStartTalk(this))
        {
            return;
        }
        if (r < 0.24f)
        {
            // Stop at a storefront window and look at it.
            SetState(PedState.Shop, 3f + Random.value * 3.5f);
            socialNeed = Mathf.Max(0f, socialNeed - 0.25f);
            WatchPos = tr.position + tr.right * 4f;
            return;
        }
        if (r < 0.36f)
        {
            SetState(PedState.Idle, 1.5f + Random.value * 2.5f);
            return;
        }
        if (curiosityNeed > 0.7f && r < 0.55f)
        {
            curiosityNeed = 0.2f;
            SetState(PedState.Watch, 2.5f + Random.value * 2.5f);
            WatchPos = tr.position + tr.forward * 10f;
            return;
        }
        PickNextNode(1, 3);
        SetState(PedState.Walk, 0f);
    }

    private void ResumeWalk(int maxHops = 3)
    {
        Speed = 0f;
        node = graph.NearestNode(tr.position, 40f);
        if (node < 0) node = Random.Range(0, graph.count);
        prevNode = -1;
        PickNextNode(1, maxHops);
        partner = false;
        SetState(PedState.Walk, 0f);
    }

    private void TickIdle(float dt)
    {
        Speed = Mathf.MoveTowards(Speed, 0f, 24f * dt);
        if (StateTime >= stateDuration) ResumeWalk(2);
    }

    private void TickWalk(float dt)
    {
        energy -= dt * 0.016f;
        StepAlongGraph(1.45f, dt);
        if (StateTime > 45f) ResumeWalk(2);
    }

    private void TickShop(float dt)
    {
        FacePoint(WatchPos, dt);
        energy = Mathf.Min(1f, energy + dt * 0.03f);
        if (StateTime >= stateDuration) ResumeWalk(2);
    }

    private void TickTalk(float dt)
    {
        Pedestrian other = spawner != null ? spawner.PedByIndex(partnerIndex) : null;
        if (other == null || other.State != PedState.Talk || other.partnerIndex != Index)
        {
            partner = false;
            ResumeWalk(2);
            return;
        }
        FacePoint(other.transform.position, dt);
        socialNeed = Mathf.Max(0f, socialNeed - dt * 0.12f);
        if (StateTime >= stateDuration)
        {
            partner = false;
            ResumeWalk(2);
        }
    }

    private void TickWatch(float dt)
    {
        FacePoint(WatchPos, dt);
        curiosityNeed = Mathf.Max(0f, curiosityNeed - dt * 0.15f);
        if (StateTime >= stateDuration)
        {
            if (threatKind == WorldEvents.Gunshot && Time.time - LastThreatTime < 6f && bravery < 0.5f) FleeFrom(ThreatPos, 5f);
            else ResumeWalk(2);
        }
    }

    private void TickFilm(float dt)
    {
        FacePoint(WatchPos, dt);
        curiosityNeed = Mathf.Max(0f, curiosityNeed - dt * 0.1f);
        if (StateTime >= stateDuration)
        {
            if (threatKind == WorldEvents.Gunshot && Time.time - LastThreatTime < 8f && bravery < 0.55f) FleeFrom(ThreatPos, 5f);
            else ResumeWalk(2);
        }
    }

    private void TickGoHome(float dt)
    {
        StepAlongGraph(1.55f, dt);
        if (gameObject.activeSelf && GameUtil.FlatDist(tr.position, graph.nodes[targetNode]) < 0.75f)
        {
            // Reached home: the spawner recycles this ped and later reuses the slot elsewhere.
            leaving = true;
            if (spawner != null) spawner.Recycle(this);
        }
        if (StateTime > 45f && spawner != null) spawner.Recycle(this);
    }

    private void TickFlee(float dt)
    {
        StepToward(ThreatPos, 5.0f, dt, true, true);
        if (StateTime >= stateDuration)
        {
            SetState(PedState.Idle, 1.0f + Random.value * 1.2f);
            threatKind = 0;
        }
    }

    private void TickCower(float dt)
    {
        FacePoint(ThreatPos, dt);
        if (StateTime >= stateDuration)
        {
            FleeFrom(ThreatPos, 4f + Random.value * 3f);
        }
    }

    private void TickRunToPolice(float dt)
    {
        Vector3 policePos;
        if (PoliceSpawner.Instance == null || !PoliceSpawner.Instance.NearestUnitPos(tr.position, out policePos))
        {
            FleeFrom(ThreatPos, 5f);
            return;
        }
        float d = GameUtil.FlatDist(tr.position, policePos);
        if (d < 5.5f)
        {
            FacePoint(policePos, dt);
            if (StateTime > 1.2f && stateDuration <= 0f)
            {
                stateDuration = StateTime + 3f;
            }
            if (stateDuration > 0f && StateTime >= stateDuration) ResumeWalk(2);
            return;
        }
        StepToward(policePos, 4.3f, dt, true, false);
        if (StateTime > 14f) ResumeWalk(2);
    }

    private void TickFight(float dt)
    {
        PlayerController player = spawner != null ? spawner.Player : null;
        if (player == null || player.InCar || StateTime > 9f || GameUtil.FlatDist(tr.position, player.transform.position) > 26f)
        {
            ResumeWalk(2);
            return;
        }
        Vector3 ppos = player.transform.position;
        float d = GameUtil.FlatDist(tr.position, ppos);
        if (d > 1.7f) StepToward(ppos, 2.7f, dt, true, false);
        else FacePoint(ppos, dt);
        if (d < 2.0f && attackCooldown <= 0f)
        {
            attackCooldown = 0.95f;
            player.TakeDamage(5f);
            WorldEvents.RaiseFight(tr.position, true);
        }
    }

    private void TickDown(float dt)
    {
        Speed = 0f;
        downTimer -= dt;
        if (downTimer <= 0f)
        {
            SetState(PedState.GetUp, 0.9f);
        }
    }

    private void TickGetUp(float dt)
    {
        Speed = 0f;
        if (StateTime >= stateDuration)
        {
            if (bravery > 0.62f && Time.time - LastThreatTime < 6f)
            {
                StartFight();
            }
            else
            {
                FleeFrom(ThreatPos, 6f);
            }
        }
    }

    // ---------------------------------------------------------------- reactions

    public void FleeFrom(Vector3 threat, float duration)
    {
        if (State == PedState.Down || State == PedState.GetUp || leaving) return;
        if (State == PedState.Talk) partner = false;
        ThreatPos = threat;
        LastThreatTime = Time.time;
        LastFleeTime = Time.time;
        Reactions++;
        threatKind = WorldEvents.Gunshot;
        Speed = Mathf.Max(Speed, 3.2f);
        SetState(PedState.Flee, duration);
    }

    public void CowerAt(Vector3 threat, float duration)
    {
        if (State == PedState.Down || State == PedState.GetUp || leaving) return;
        if (State == PedState.Talk) partner = false;
        ThreatPos = threat;
        LastThreatTime = Time.time;
        LastFleeTime = Time.time;
        Reactions++;
        threatKind = WorldEvents.Gunshot;
        Speed = 0f;
        SetState(PedState.Cower, duration);
    }

    public void FilmAt(Vector3 point, float duration)
    {
        if (State == PedState.Down || State == PedState.GetUp || leaving) return;
        if (State == PedState.Talk) partner = false;
        WatchPos = point;
        ThreatPos = point;
        LastThreatTime = Time.time;
        Reactions++;
        threatKind = WorldEvents.Gunshot;
        Speed = 0f;
        SetState(PedState.Film, duration);
    }

    public void WatchAt(Vector3 point, float duration, int eventKind)
    {
        if (State == PedState.Down || State == PedState.GetUp || State == PedState.Flee || State == PedState.Cower || State == PedState.Film || leaving) return;
        if (State == PedState.Talk) partner = false;
        WatchPos = point;
        Reactions++;
        threatKind = eventKind;
        Speed = 0f;
        SetState(PedState.Watch, duration);
    }

    public void GoToPoliceAt(Vector3 threat)
    {
        if (State == PedState.Down || State == PedState.GetUp || State == PedState.Flee || leaving) return;
        if (State == PedState.Talk) partner = false;
        ThreatPos = threat;
        LastThreatTime = Time.time;
        Reactions++;
        threatKind = WorldEvents.Gunshot;
        SetState(PedState.RunToPolice, 0f);
    }

    public void StartFight()
    {
        if (State == PedState.Down || State == PedState.GetUp || leaving) return;
        if (State == PedState.Talk) partner = false;
        Reactions++;
        SetState(PedState.Fight, 0f);
    }

    private void KnockDown(Vector3 from, float carSpeed)
    {
        if (State == PedState.Down || State == PedState.GetUp) return;
        if (State == PedState.Talk) partner = false;
        ThreatPos = from;
        LastThreatTime = Time.time;
        LastFleeTime = Time.time;
        Reactions++;
        downTimer = 3.0f + Mathf.Min(1.5f, carSpeed * 0.03f);
        Speed = 0f;
        SetState(PedState.Down, downTimer);
    }

    private int partnerIndex = -1;

    public void SetTalkPartner(int otherIndex, float duration)
    {
        partnerIndex = otherIndex;
        SetState(PedState.Talk, duration);
    }

    public bool IsAvailableForTalk => (State == PedState.Walk || State == PedState.Idle || State == PedState.Shop || State == PedState.Watch) && !leaving;

    // ---------------------------------------------------------------- senses

    private void Sense()
    {
        Vector3 pos = tr.position;
        int latest = WorldEvents.LatestId;
        if (latest > lastEventId)
        {
            int from = Mathf.Max(lastEventId + 1, latest - 31);
            for (int id = from; id <= latest; id++)
            {
                if (!WorldEvents.TryGet(id, out WorldEvents.Event ev)) continue;
                float d = GameUtil.FlatDist(pos, ev.pos);
                if (d > ev.radius) continue;
                HearEvent(ev, d);
            }
            lastEventId = latest;
        }

        if (State == PedState.Down || State == PedState.GetUp || State == PedState.Fight) return;
        PedestrianSpawner sp = spawner;
        if (sp == null) return;
        PlayerController player = sp.Player;
        if (player == null) return;

        Vector3 ppos = player.transform.position;
        float pd = GameUtil.FlatDist(pos, ppos);
        if (pd > 0.6f && pd < 20f)
        {
            Vector3 to = ppos - pos;
            to.y = 0f;
            to /= pd;
            float facing = Vector3.Dot(tr.forward, to);
            bool inCar = player.InCar && player.car != null;
            Vector3 lookTarget = inCar ? player.car.transform.position + Vector3.up * 1.0f : ppos + Vector3.up * 1.4f;
            if (facing > 0.42f && GameUtil.HasClearLine(pos + Vector3.up * 1.5f, lookTarget, sp.PlayerCollider, sp.PlayerCarCollider))
            {
                if (player.aimPose)
                {
                    // A gun pointed at the ped: react to the threat, remember the player.
                    if (Time.time - LastThreatTime > 2.5f)
                    {
                        ThreatPos = ppos;
                        if (bravery > 0.7f && curiosity > 0.5f) FilmAt(ppos, 5f);
                        else if (bravery > 0.72f) StartFight();
                        else if (bravery < 0.4f) FleeFrom(ppos, 7f);
                        else if (pd < 12f) CowerAt(ppos, 3f + Random.value * 2f);
                        else FleeFrom(ppos, 6f);
                    }
                }
                else if (player.InCar && player.car != null && player.car.DrivenByPlayer)
                {
                    Rigidbody crb = player.car.rb;
                    Vector3 cv = crb != null ? crb.linearVelocity : Vector3.zero;
                    float toward = cv.x * to.x + cv.z * to.z;
                    if (player.car.SpeedKmh > 20f && toward > 4f && pd < 14f && State != PedState.Flee)
                        FleeFrom(ppos, 4f);
                }
            }
        }

        // Contagion: see another ped fleeing nearby and react too.
        if (State == PedState.Walk || State == PedState.Idle || State == PedState.Shop || State == PedState.Watch)
        {
            Pedestrian other = sp.FindFleeingNear(pos, 9f, this);
            if (other != null && Time.time - other.LastFleeTime < 2.5f && Random.value < 0.25f + bravery * 0.8f)
            {
                if (bravery < 0.45f) FleeFrom(other.ThreatPos, 5f + Random.value * 3f);
                else if (Random.value < 0.3f) GoToPoliceAt(other.ThreatPos);
                else CowerAt(other.ThreatPos, 2.5f + Random.value * 2f);
            }
        }
    }

    private void HearEvent(WorldEvents.Event ev, float dist)
    {
        if (State == PedState.Down || State == PedState.GetUp) return;
        switch (ev.kind)
        {
            case WorldEvents.Gunshot:
                if (State == PedState.Flee && Time.time - LastFleeTime < 2f) { ThreatPos = ev.pos; return; }
                ThreatPos = ev.pos;
                LastThreatTime = Time.time;
                if (bravery > 0.68f && curiosity > 0.5f && dist > 9f)
                {
                    FilmAt(ev.pos, 5f + Random.value * 3f);
                }
                else if (bravery > 0.55f && Random.value < 0.35f)
                {
                    GoToPoliceAt(ev.pos);
                }
                else if (bravery < 0.38f || dist > 16f)
                {
                    FleeFrom(ev.pos, 5f + Random.value * 4f);
                }
                else
                {
                    CowerAt(ev.pos, 2.2f + Random.value * 2.5f);
                }
                break;

            case WorldEvents.Crash:
                if (dist < 9f && bravery < 0.35f) FleeFrom(ev.pos, 4f);
                else if (curiosity > 0.35f) WatchAt(ev.pos, 3.5f + Random.value * 3f, WorldEvents.Crash);
                break;

            case WorldEvents.Alarm:
            case WorldEvents.Carjack:
                ThreatPos = ev.pos;
                LastThreatTime = Time.time;
                if (bravery > 0.6f && Random.value < 0.5f) GoToPoliceAt(ev.pos);
                else if (bravery > 0.55f && curiosity > 0.5f) FilmAt(ev.pos, 4f + Random.value * 2f);
                else if (dist < 12f) CowerAt(ev.pos, 2.5f + Random.value * 2f);
                else FleeFrom(ev.pos, 5f + Random.value * 3f);
                break;

            case WorldEvents.Fight:
                if (ev.byPlayer && bravery > 0.7f && dist < 9f) StartFight();
                else if (curiosity > 0.4f) WatchAt(ev.pos, 3f + Random.value * 2f, WorldEvents.Fight);
                else if (dist < 6f) FleeFrom(ev.pos, 4f);
                break;
        }
    }

    private void CheckCarHit()
    {
        PedestrianSpawner sp = spawner;
        if (sp == null) return;
        PlayerController player = sp.Player;
        if (player == null || !player.InCar || player.car == null) return;
        CarController c = player.car;
        if (!c.DrivenByPlayer) return;
        float speed = Mathf.Abs(c.SpeedKmh);
        if (speed < 12f) return;
        if (GameUtil.FlatDistSq(tr.position, c.transform.position) > 3.0f) return;

        KnockDown(c.transform.position, speed);
        WorldEvents.Raise(WorldEvents.Crash, tr.position, 22f, true);
        if (WantedSystem.Instance != null)
            WantedSystem.Instance.ReportCrime(CrimeType.HitPedestrian, c.transform.position, true);
    }

    // ---------------------------------------------------------------- animation

    private void Animate(float dt)
    {
        float runBlend = Mathf.Clamp01(Speed / 4.6f);
        float moveBlend = Mathf.Clamp01(Speed / 1.1f);
        // v0.3.6: stride-matched cadence. One leg cycle covers 4 * leg * sin(swing) metres, so the
        // step rate follows the real speed and the feet do not slide on the pavement.
        float swingAngle = Mathf.Lerp(22f, 46f, runBlend) * moveBlend;
        float stride = 4f * LegLength * Mathf.Sin(swingAngle * Mathf.Deg2Rad);
        animPhase += dt * (stride > 0.05f ? (Mathf.PI * 2f * Speed) / stride : 0f);
        float swing = Mathf.Sin(animPhase) * swingAngle;

        float targetCower = State == PedState.Cower ? 1f : 0f;
        cowerBlend = Mathf.MoveTowards(cowerBlend, targetCower, dt * 5f);
        // Lying flat while down, then standing back up over the GetUp state time (0.9 s).
        float targetLie = State == PedState.Down ? 1f : 0f;
        lieBlend = Mathf.MoveTowards(lieBlend, targetLie, dt * (State == PedState.GetUp ? 1.15f : 6f));

        int mode = (int)State;
        poseMode = mode;

        // Limbs: walking swing by default.
        float legSwing = swing;
        float armSwing = -swing * 0.85f;
        float armRaise = 0f;
        float armOut = 0f;
        float torsoDrop = cowerBlend * 0.30f;
        float torsoLean = 0f;

        if (State == PedState.Film)
        {
            armRaise = -152f;
            armOut = -12f;
            legSwing = 0f;
        }
        else if (State == PedState.Cower)
        {
            armRaise = -150f;
            armOut = 18f;
            legSwing = 0f;
        }
        else if (State == PedState.Fight)
        {
            armRaise = attackCooldown > 0.55f ? -105f : -55f;
            armSwing = attackCooldown > 0.55f ? -20f : 10f;
        }
        else if (State == PedState.Shop || State == PedState.Watch || State == PedState.Idle)
        {
            legSwing = 0f;
            armSwing = 0f;
        }

        if (visual.legL != null) visual.legL.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
        if (visual.legR != null) visual.legR.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
        if (visual.armL != null) visual.armL.localRotation = Quaternion.Euler(armSwing + armRaise, 0f, armOut);
        if (visual.armR != null) visual.armR.localRotation = Quaternion.Euler(-armSwing + armRaise, 0f, -armOut);
        if (visual.torso != null)
        {
            float bob = Mathf.Abs(Mathf.Sin(animPhase)) * 0.035f * moveBlend;
            visual.torso.localPosition = visual.torsoBase + new Vector3(0f, bob - torsoDrop, 0f);
            visual.torso.localRotation = Quaternion.Euler(torsoLean, 0f, 0f);
        }
        if (visual.head != null)
            visual.head.localPosition = new Vector3(0f, 1.63f - torsoDrop, 0f);

        if (visual.root != null)
        {
            // v0.3.6: 84 deg lays the body down; the lift is half the lying body depth so it rests on
            // the ground (the old 0.22 m lift left downed peds floating, no lift sank them 5 cm).
            visual.root.localRotation = Quaternion.Euler(lieBlend * 84f, 0f, 0f);
            visual.root.localPosition = new Vector3(0f, lieBlend * 0.075f, 0f);
        }
    }
}
