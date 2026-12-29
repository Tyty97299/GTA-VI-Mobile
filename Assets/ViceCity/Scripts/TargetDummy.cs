using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simple shooting target: a box figure with health. It wobbles when hit and falls over when
/// health reaches zero, then stands back up after a short delay so the player can test again.
/// </summary>
[DisallowMultipleComponent]
public class TargetDummy : MonoBehaviour
{
    /// <summary>All active dummies. WeaponSystem reads this list for auto-aim.</summary>
    public static readonly List<TargetDummy> All = new List<TargetDummy>(8);

    public float maxHealth = 100f;
    public float fallDuration = 0.45f;
    public float respawnDelay = 4f;

    private float health;
    private bool dead;
    private float deadTime;
    private float fallT;
    private float hitWobble;
    private BoxCollider body;
    private Transform visual;
    private Quaternion uprightRot;

    public bool IsAlive => !dead;
    public Collider BodyCollider => body;
    /// <summary>World point to aim at (chest height).</summary>
    public Vector3 AimPoint => transform.position + Vector3.up * 1.05f;

    // Shared materials so several dummies cost one material each.
    private static Material bodyMat;
    private static Material headMat;
    private static Material baseMat;

    private void Awake()
    {
        health = maxHealth;
        visual = transform.Find("Visual");

        if (visual == null)
        {
            var vgo = new GameObject("Visual");
            visual = vgo.transform;
            visual.SetParent(transform, false);
            uprightRot = Quaternion.identity;

            if (body == null) body = gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.95f, 0f);
            body.size = new Vector3(0.72f, 1.9f, 0.42f);

            EnsureMaterials();
            AddBox(visual, "Body", new Vector3(0f, 1.08f, 0f), new Vector3(0.66f, 1.15f, 0.32f), bodyMat);
            AddBox(visual, "Head", new Vector3(0f, 1.84f, 0f), new Vector3(0.36f, 0.34f, 0.34f), headMat);
            AddBox(visual, "Base", new Vector3(0f, 0.16f, 0f), new Vector3(0.56f, 0.32f, 0.42f), baseMat);
        }

        if (body == null) body = GetComponent<BoxCollider>();
        if (body == null) body = gameObject.AddComponent<BoxCollider>();
        uprightRot = visual.localRotation;
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>Call after moving the dummy to its spawn point (faces the given world point).</summary>
    public void FacePoint(Vector3 worldPoint)
    {
        Vector3 dir = worldPoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    /// <summary>v0.3.0 missions: sets health, body colour and respawn delay of a runtime-created target.</summary>
    public void Configure(float hp, Color bodyColor, float respawnDelaySeconds)
    {
        maxHealth = Mathf.Max(1f, hp);
        health = maxHealth;
        respawnDelay = respawnDelaySeconds;
        dead = false;
        if (visual != null)
        {
            Transform bodyT = visual.Find("Body");
            if (bodyT != null)
            {
                var r = bodyT.GetComponent<Renderer>();
                if (r != null)
                {
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", bodyColor);
                    block.SetColor("_EmissionColor", bodyColor * 0.18f);
                    r.SetPropertyBlock(block);
                }
            }
        }
    }

    public void ApplyDamage(float amount)
    {
        if (dead || amount <= 0f) return;
        health -= amount;
        hitWobble = 1f;
        if (health <= 0f)
        {
            health = 0f;
            dead = true;
            deadTime = Time.time;
            fallT = 0f;
            if (body != null) body.enabled = false;
        }
    }

    private void Update()
    {
        if (visual == null) return;
        float dt = Time.deltaTime;

        if (dead)
        {
            if (fallT < 1f)
            {
                fallT = Mathf.Min(1f, fallT + dt / Mathf.Max(0.01f, fallDuration));
                float eased = fallT * fallT;
                visual.localRotation = uprightRot * Quaternion.Euler(eased * 88f, 0f, 0f);
            }
            if (Time.time - deadTime >= respawnDelay)
            {
                dead = false;
                health = maxHealth;
                hitWobble = 0f;
                visual.localRotation = uprightRot;
                visual.localScale = Vector3.one;
                if (body != null) body.enabled = true;
            }
            return;
        }

        if (hitWobble > 0f)
        {
            hitWobble = Mathf.Max(0f, hitWobble - dt * 5f);
            float w = Mathf.Sin(hitWobble * Mathf.PI) * 0.06f;
            visual.localRotation = uprightRot * Quaternion.Euler(-hitWobble * 9f, 0f, w * 60f);
            float s = 1f + hitWobble * 0.05f;
            visual.localScale = new Vector3(s, 1f - hitWobble * 0.04f, s);
        }
        else if (visual.localRotation != uprightRot)
        {
            visual.localRotation = uprightRot;
            visual.localScale = Vector3.one;
        }
    }

    private void OnDestroy()
    {
        All.Remove(this);
    }

    // ---------------------------------------------------------------- visual build

    private static void EnsureMaterials()
    {
        if (bodyMat != null) return;
        bodyMat = MakeLitMaterial("DummyBody", new Color(0.95f, 0.36f, 0.14f), 0.05f, 0.35f);
        headMat = MakeLitMaterial("DummyHead", new Color(0.96f, 0.90f, 0.80f), 0.0f, 0.25f);
        baseMat = MakeLitMaterial("DummyBase", new Color(0.16f, 0.17f, 0.21f), 0.2f, 0.4f);
    }

    private static Material MakeLitMaterial(string name, Color color, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
        m.name = name;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    private static void AddBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.layer = 2; // Ignore Raycast
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        mr.receiveShadows = true;
    }
}
