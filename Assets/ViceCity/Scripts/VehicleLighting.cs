using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.3.4 contact/headlight realism. CarController adds this at runtime.
/// At dusk/night it lights two realtime spot lights (player-driven car only) and two additive
/// fake light cones on every car, and fades them out in full day. No per-frame allocations.
/// </summary>
public class VehicleLighting : MonoBehaviour
{
    public float lampHeight = 0.62f;
    public float lampForward = 2.1f;
    public float lampSide = 0.62f;
    public float spotRange = 38f;
    public float spotAngle = 52f;
    public float spotInnerAngle = 26f;
    public float spotIntensity = 5f;
    public Color lampColor = new Color(1f, 0.93f, 0.82f, 1f);
    public float coneLength = 7f;
    public float coneEndRadius = 1.9f;
    public float coneAlpha = 0.16f;
    public Texture2D coneTexture;

    private CarController car;
    private Light[] spotLights;
    private Renderer[] cones;
    private MaterialPropertyBlock coneBlock;
    private bool spotsBuilt;
    private float night;

    private void Awake()
    {
        car = GetComponent<CarController>();
        if (coneTexture == null) coneTexture = Resources.Load<Texture2D>("V034/T_HeadlightCone");
        BuildCones();
    }

    private static Mesh BuildConeMesh(float length, float endRadius)
    {
        const int sides = 14;
        var verts = new Vector3[sides * 2 + 1];
        var uvs = new Vector2[verts.Length];
        var tris = new int[sides * 6];
        verts[0] = new Vector3(0f, 0f, 0f);
        uvs[0] = new Vector2(0.5f, 0f);
        for (int i = 0; i < sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            float cx = Mathf.Cos(a), sy = Mathf.Sin(a);
            verts[1 + i] = new Vector3(cx * 0.09f, sy * 0.09f, 0.05f);
            uvs[1 + i] = new Vector2(i / (float)sides, 0.05f);
            verts[1 + sides + i] = new Vector3(cx * endRadius, sy * (endRadius * 0.62f), length);
            uvs[1 + sides + i] = new Vector2(i / (float)sides, 1f);
        }
        int t = 0;
        for (int i = 0; i < sides; i++)
        {
            int n = (i + 1) % sides;
            int a0 = 1 + i, a1 = 1 + n;
            int b0 = 1 + sides + i, b1 = 1 + sides + n;
            tris[t++] = a0; tris[t++] = b0; tris[t++] = b1;
            tris[t++] = a0; tris[t++] = b1; tris[t++] = a1;
        }
        var m = new Mesh();
        m.name = "HeadlightCone";
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private void BuildCones()
    {
        Shader sh = Shader.Find("ViceCity/HeadlightCone");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) return;
        var mat = new Material(sh);
        mat.name = "RT_HeadlightConeMat";
        if (coneTexture != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", coneTexture);
        mat.renderQueue = 3005;
        Mesh mesh = BuildConeMesh(coneLength, coneEndRadius);
        cones = new Renderer[2];
        coneBlock = new MaterialPropertyBlock();
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("HeadlightCone" + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(i == 0 ? -lampSide : lampSide, lampHeight, lampForward);
            go.transform.localRotation = Quaternion.Euler(7f, i == 0 ? -2f : 2f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;
            cones[i] = mr;
        }
    }

    private void BuildSpots()
    {
        spotsBuilt = true;
        spotLights = new Light[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("HeadlightSpot" + i);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(i == 0 ? -lampSide : lampSide, lampHeight, lampForward);
            go.transform.localRotation = Quaternion.Euler(6f, i == 0 ? -2f : 2f, 0f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = spotRange;
            l.spotAngle = spotAngle;
            l.innerSpotAngle = spotInnerAngle;
            l.color = lampColor;
            l.intensity = spotIntensity;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
#if UNITY_EDITOR
            l.lightmapBakeType = LightmapBakeType.Realtime;
#endif
            l.enabled = false;
            spotLights[i] = l;
        }
    }

    private static float NightFactor(float hour)
    {
        // 0 in full day, 1 from 19:24 to 05:48, ramps dusk (18:18..19:24) and dawn (05:48..06:48).
        if (hour >= 18.3f && hour < 19.4f) return Mathf.SmoothStep(0f, 1f, (hour - 18.3f) / 1.1f);
        if (hour >= 19.4f || hour < 5.8f) return 1f;
        if (hour >= 5.8f && hour < 6.8f) return 1f - Mathf.SmoothStep(0f, 1f, (hour - 5.8f) / 1f);
        return 0f;
    }

    private void OnDisable()
    {
        if (spotLights != null)
            for (int i = 0; i < spotLights.Length; i++)
                if (spotLights[i] != null) spotLights[i].enabled = false;
        if (cones != null)
            for (int i = 0; i < cones.Length; i++)
                if (cones[i] != null) cones[i].enabled = false;
    }

    private void Update()
    {
        if (car == null) return;
        var atmo = WorldAtmosphere.Instance;
        float hour = atmo != null ? atmo.TimeOfDay : 12f;
        float targetNight = NightFactor(hour);
        night = Mathf.MoveTowards(night, targetNight, Time.deltaTime * 2.5f);
        bool on = night > 0.05f;

        if (on && !spotsBuilt && car.DrivenByPlayer) BuildSpots();

        if (spotLights != null)
        {
            bool spotsOn = on && car.DrivenByPlayer && !car.Wrecked;
            float intensity = spotIntensity * night;
            for (int i = 0; i < spotLights.Length; i++)
            {
                Light l = spotLights[i];
                if (l == null) continue;
                if (l.enabled != spotsOn) l.enabled = spotsOn;
                if (spotsOn) l.intensity = intensity;
            }
        }

        if (cones != null && coneBlock != null)
        {
            Color c = lampColor;
            c.a = coneAlpha * night;
            coneBlock.SetColor("_Color", c);
            for (int i = 0; i < cones.Length; i++)
            {
                Renderer r = cones[i];
                if (r == null) continue;
                if (r.enabled != on) r.enabled = on;
                if (on) r.SetPropertyBlock(coneBlock);
            }
        }
    }
}
