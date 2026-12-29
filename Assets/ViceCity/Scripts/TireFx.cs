using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.3.4 tyre contact FX. CarController adds this at runtime.
/// Pooled skid marks (96 flat quads, no Instantiate in play), pooled tyre smoke and pooled
/// sand/dust particles from the rear wheels. No per-frame allocations after Awake.
/// </summary>
public class TireFx : MonoBehaviour
{
    public int markCount = 96;
    public float markWidth = 0.28f;
    public float markSegment = 0.35f;
    public float markLife = 14f;
    public float markAlpha = 0.72f;
    public Texture2D skidTexture;
    public Texture2D smokeTexture;
    public Texture2D dustTexture;

    private const float SmokeInterval = 0.05f;
    private const float DustInterval = 0.05f;

    private CarController car;
    private Transform[] rear;
    private Renderer[] marks;
    private float[] markBorn;
    private bool[] markActive;
    private MaterialPropertyBlock markBlock;
    private int markHead;
    private Vector3[] lastGround;
    private bool[] hasLast;
    private float smokeTimer;
    private float dustTimer;
    private ParticleSystem smoke;
    private ParticleSystem dust;

    private void Awake()
    {
        car = GetComponent<CarController>();
        rear = car != null ? car.rearWheels : null;
        if (skidTexture == null) skidTexture = Resources.Load<Texture2D>("V034/T_SkidMark");
        if (smokeTexture == null) smokeTexture = Resources.Load<Texture2D>("V034/T_SmokePuff");
        if (dustTexture == null) dustTexture = Resources.Load<Texture2D>("V034/T_SmokePuff");
        BuildMarks();
        smoke = BuildParticles("TyreSmoke", new Color(0.78f, 0.78f, 0.80f, 0.34f), 0.35f, 0.95f, 0.5f, 1.6f, 0.3f, -0.05f, smokeTexture);
        dust = BuildParticles("SandDust", new Color(0.85f, 0.74f, 0.56f, 0.42f), 0.45f, 1.35f, 0.7f, 2.2f, 0.25f, -0.08f, dustTexture);
        lastGround = new Vector3[2];
        hasLast = new bool[2];
    }

    private void BuildMarks()
    {
        var quad = new Mesh();
        quad.name = "SkidQuad";
        float hw = markWidth * 0.5f;
        quad.SetVertices(new[]
        {
            new Vector3(-hw, 0f, -0.5f), new Vector3(hw, 0f, -0.5f),
            new Vector3(hw, 0f, 0.5f), new Vector3(-hw, 0f, 0.5f)
        });
        quad.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
        quad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        quad.RecalculateBounds();

        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(sh);
        mat.name = "RT_SkidMarkMat";
        if (skidTexture != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", skidTexture);
        mat.renderQueue = 2950;

        marks = new Renderer[markCount];
        markBorn = new float[markCount];
        markActive = new bool[markCount];
        markBlock = new MaterialPropertyBlock();
        var root = new GameObject("SkidMarks");
        root.transform.SetParent(transform.parent != null ? transform.parent : transform, false);
        for (int i = 0; i < markCount; i++)
        {
            var go = new GameObject("Mark" + i);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            marks[i] = mr;
        }
    }

    private static ParticleSystem BuildParticles(string name, Color color, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float speed, float gravity, Texture2D tex)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var mat = new Material(sh);
        mat.name = "RT_" + name + "Mat";
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3050;

        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.maxParticles = 180;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.enabled = false;
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.08f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(grad);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.9f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static bool IsRoad(Collider c)
    {
        if (c == null) return false;
        string n = c.name;
        if (n.IndexOf("sand", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("beach", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (n.IndexOf("ocean", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
        return true;
    }

    private void EmitMark(int side, Vector3 ground, Vector3 travelDir, float now)
    {
        int i = markHead;
        markHead = (markHead + 1) % markCount;
        Renderer r = marks[i];
        if (r == null) return;
        Vector3 d = new Vector3(travelDir.x, 0f, travelDir.z);
        if (d.sqrMagnitude < 0.0001f) return;
        d.Normalize();
        r.transform.position = ground + Vector3.up * 0.03f;
        r.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        float len = Mathf.Max(travelDir.magnitude, 0.2f);
        r.transform.localScale = new Vector3(1f, 1f, len + 0.06f);
        markBorn[i] = now;
        markActive[i] = true;
        if (!r.enabled) r.enabled = true;
    }

    private void Update()
    {
        if (car == null || marks == null) return;
        float now = Time.time;
        float dt = Time.deltaTime;

        // ---- fade and retire marks
        for (int i = 0; i < markCount; i++)
        {
            if (!markActive[i]) continue;
            float age = now - markBorn[i];
            float a = markLife > 0.001f ? 1f - age / markLife : 0f;
            Renderer r = marks[i];
            if (a <= 0f || r == null)
            {
                markActive[i] = false;
                if (r != null && r.enabled) r.enabled = false;
                continue;
            }
            Color c = new Color(0.045f, 0.042f, 0.040f, markAlpha * Mathf.Clamp01(a * 1.6f));
            markBlock.SetColor("_Color", c);
            r.SetPropertyBlock(markBlock);
        }

        bool driving = car.Driven && !car.Wrecked;
        if (!driving || rear == null || rear.Length < 2 || rear[0] == null || rear[1] == null)
        {
            hasLast[0] = hasLast[1] = false;
            return;
        }

        float speed = car.SpeedKmh / 3.6f;
        float lateral = car.rb != null ? Mathf.Abs(Vector3.Dot(car.rb.linearVelocity, car.transform.right)) : 0f;
        bool sliding = car.IsDrifting || (car.Braking && speed > 6f) || lateral > 2.2f;

        bool onRoad0 = false, onSand = false;
        for (int s = 0; s < 2; s++)
        {
            Vector3 src = rear[s].position;
            if (!Physics.Raycast(src + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore) || hit.collider == null || hit.collider.isTrigger || hit.collider.transform.IsChildOf(car.transform))
            {
                hasLast[s] = false;
                continue;
            }
            bool road = IsRoad(hit.collider);
            if (road) onRoad0 = true; else onSand = true;
            Vector3 ground = hit.point;

            // ---- skid marks on road / paving only
            if (sliding && speed > 2f && road)
            {
                if (!hasLast[s]) { lastGround[s] = ground; hasLast[s] = true; }
                else
                {
                    float dist = Vector3.Distance(lastGround[s], ground);
                    if (dist >= markSegment)
                    {
                        Vector3 mid = (lastGround[s] + ground) * 0.5f;
                        Vector3 dir = ground - lastGround[s];
                        EmitMark(s, mid, dir, now);
                        lastGround[s] = ground;
                    }
                }
            }
            else hasLast[s] = false;
        }

        // ---- particle systems (tyre smoke on road, sand dust on sand)
        if (sliding && speed > 5f && onRoad0 && smoke != null)
        {
            smokeTimer -= dt;
            if (smokeTimer <= 0f)
            {
                smokeTimer = SmokeInterval;
                for (int s = 0; s < 2; s++)
                {
                    smoke.transform.position = rear[s].position - Vector3.up * (0.34f - 0.06f) + car.transform.up * 0.05f;
                    if (!smoke.isPlaying) smoke.Play(true);
                    smoke.Emit(1);
                }
            }
        }
        else smokeTimer = 0f;

        if (((lateral > 2.2f || car.IsDrifting || (car.Braking && speed > 8f)) && speed > 6f) && onSand && dust != null)
        {
            dustTimer -= dt;
            if (dustTimer <= 0f)
            {
                dustTimer = DustInterval;
                for (int s = 0; s < 2; s++)
                {
                    dust.transform.position = rear[s].position - Vector3.up * 0.3f;
                    if (!dust.isPlaying) dust.Play(true);
                    dust.Emit(1);
                }
            }
        }
        else dustTimer = 0f;
    }
}
