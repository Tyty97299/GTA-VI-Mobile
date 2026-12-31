using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// v0.3.0 living world: a full day / night cycle (sun, moon, sky, fog, ambient, water, post
/// exposure, neon bloom), three weather states (clear, cloudy, rain with wet roads and lightning),
/// the rain particle system, and district / clock / weather names for the HUD.
/// Everything is additive: it tweaks the existing sun, skybox, fog, volume profile and materials at
/// runtime, so the scene file does not change.
/// </summary>
[DefaultExecutionOrder(-40)]
[DisallowMultipleComponent]
public class WorldAtmosphere : MonoBehaviour
{
    public static WorldAtmosphere Instance { get; private set; }

    public const float DayLengthSeconds = 780f;     // one full day = 13 minutes of play
    public const float StartHour = 18.15f;   // v0.3.2: start at blue-hour dusk (purple sky, pink horizon, teal water, sun still low), not the red golden hour

    public static readonly string[] WeatherNames = { "CLEAR", "CLOUDY", "RAIN" };

    private struct Key
    {
        public float hour;
        public Color sun, top, mid, horizon, ground, fog;
        public float sunIntensity, fogDensity, bloom, exposure, saturation, temp;
    }

    private static Color C(float r, float g, float b) { return new Color(r / 255f, g / 255f, b / 255f).linear; }
    private static Color Raw(float r, float g, float b) { return new Color(r / 255f, g / 255f, b / 255f); }

    // v0.3.3 realistic Miami/Vice City palette: clear blue day sky, warm golden-hour sun key, natural
    // orange-to-blue sunset, cool blue hour and navy night. Fog is low saturation (haze, not neon).
    private static readonly Key[] Keys =
    {
        new Key { hour = 0.0f,  sun = C(150, 172, 240), sunIntensity = 0.34f, top = C(5, 10, 26), mid = C(12, 22, 48), horizon = C(26, 40, 72), ground = C(8, 10, 20), fog = C(14, 22, 42), fogDensity = 0.0021f, bloom = 0.55f, exposure = 0.66f, saturation = 3f, temp = -14f },
        new Key { hour = 4.8f,  sun = C(160, 178, 240), sunIntensity = 0.36f, top = C(9, 16, 38), mid = C(24, 36, 70), horizon = C(74, 74, 104), ground = C(10, 12, 26), fog = C(22, 30, 56), fogDensity = 0.0021f, bloom = 0.55f, exposure = 0.64f, saturation = 4f, temp = -8f },
        new Key { hour = 6.4f,  sun = C(255, 184, 130), sunIntensity = 1.50f, top = C(44, 74, 132), mid = C(138, 142, 176), horizon = C(244, 192, 152), ground = C(58, 54, 62), fog = C(212, 182, 168), fogDensity = 0.0020f, bloom = 0.45f, exposure = 0.48f, saturation = 4f, temp = 4f },
        new Key { hour = 9.0f,  sun = C(255, 236, 214), sunIntensity = 2.6f, top = C(46, 108, 194), mid = C(110, 164, 224), horizon = C(218, 230, 236), ground = C(86, 98, 106), fog = C(186, 208, 230), fogDensity = 0.0009f, bloom = 0.30f, exposure = 0.40f, saturation = 3f, temp = -2f },
        new Key { hour = 12.5f, sun = C(255, 248, 236), sunIntensity = 3.2f, top = C(30, 98, 196), mid = C(80, 152, 222), horizon = C(196, 226, 248), ground = C(92, 102, 106), fog = C(196, 218, 240), fogDensity = 0.0008f, bloom = 0.25f, exposure = 0.28f, saturation = 2f, temp = -3f },
        new Key { hour = 16.3f, sun = C(255, 228, 190), sunIntensity = 3.0f, top = C(56, 108, 178), mid = C(138, 168, 204), horizon = C(248, 224, 198), ground = C(84, 84, 86), fog = C(206, 198, 186), fogDensity = 0.0010f, bloom = 0.34f, exposure = 0.40f, saturation = 4f, temp = 2f },
        new Key { hour = 17.6f, sun = C(255, 208, 154), sunIntensity = 2.6f, top = C(46, 94, 170), mid = C(144, 162, 194), horizon = C(252, 208, 170), ground = C(74, 72, 84), fog = C(196, 180, 168), fogDensity = 0.0010f, bloom = 0.36f, exposure = 0.42f, saturation = 4f, temp = 6f },
        new Key { hour = 18.7f, sun = C(255, 172, 118), sunIntensity = 1.80f, top = C(32, 70, 144), mid = C(116, 140, 186), horizon = C(246, 170, 134), ground = C(56, 56, 78), fog = C(170, 156, 160), fogDensity = 0.0012f, bloom = 0.42f, exposure = 0.50f, saturation = 4f, temp = 4f },
        new Key { hour = 19.8f, sun = C(180, 180, 222), sunIntensity = 0.70f, top = C(12, 24, 58), mid = C(44, 66, 110), horizon = C(120, 104, 132), ground = C(16, 18, 36), fog = C(42, 54, 86), fogDensity = 0.0016f, bloom = 0.52f, exposure = 0.62f, saturation = 5f, temp = -12f },
        new Key { hour = 21.2f, sun = C(150, 172, 240), sunIntensity = 0.34f, top = C(5, 10, 26), mid = C(12, 22, 48), horizon = C(26, 40, 72), ground = C(8, 10, 20), fog = C(14, 22, 42), fogDensity = 0.0021f, bloom = 0.55f, exposure = 0.66f, saturation = 3f, temp = -14f },
    };

    private static readonly Color CloudColor = new Color(0.52f, 0.54f, 0.58f).linear;

    // ---- public state
    public float TimeOfDay { get; private set; } = StartHour;
    public int Weather { get; private set; }
    private float weatherTimer = 120f;
    private float wetness;              // 0 dry .. 1 soaked
    private float flash;                // lightning flash 1 -> 0
    private float nextLightning = 8f;

    public string ClockText
    {
        get
        {
            int h = Mathf.FloorToInt(TimeOfDay) % 24;
            int m = Mathf.FloorToInt((TimeOfDay - Mathf.Floor(TimeOfDay)) * 60f);
            return h.ToString("00") + ":" + m.ToString("00");
        }
    }
    public string WeatherText => WeatherNames[Mathf.Clamp(Weather, 0, 2)];
    public bool IsNight => TimeOfDay < 5.9f || TimeOfDay > 19.3f;

    // ---- runtime references
    private Light sun;
    private Material skyMat;
    private Vector3 baseSunDir;
    private Volume volume;
    private VolumeProfile profile;
    private ColorAdjustments colorAdj;
    private WhiteBalance whiteBalance;
    private Bloom bloom;
    private Vignette vignette;
    private Material waterMat;
    private Renderer ridgeRenderer;
    private Material[] ridgeMats;
    private Color waterDeep, waterShallow, waterSky;
    private Material[] wetMats;
    private Color[] wetBase;
    private float[] wetWetSmooth;
    private float[] wetDrySmooth;
    private ParticleSystem rain;
    private ParticleSystem.EmissionModule rainEmission;
    private ParticleSystemRenderer rainRenderer;
    private Transform camTransform;
    private PlayerController player;
    private bool ready;
    private static readonly int VcWindId = Shader.PropertyToID("_VCWind");

    // ---- v0.4.0 real 360 skies: four CC0 Poly Haven panoramas (Resources/Sky), crossfaded by hour.
    private struct SkyPhase { public float hour; public Texture2D tex; public float rot; public float exp; public Color tint; public float gamma; public float haze; }
    private SkyPhase[] skyPhases;
    private bool skyReady;
    private Texture2D texNight, texGolden, texDay, texDusk;

    private void LoadSkies()
    {
        texNight = Resources.Load<Texture2D>("Sky/vc_sky_night");
        texGolden = Resources.Load<Texture2D>("Sky/vc_sky_golden");
        texDay = Resources.Load<Texture2D>("Sky/vc_sky_day");
        texDusk = Resources.Load<Texture2D>("Sky/vc_sky_dusk");
        if (texDay == null && texGolden == null && texDusk == null && texNight == null) return;
        // Texture fallbacks keep every phase valid even if one HDRI is missing.
        Texture2D fb = texDay ?? texGolden ?? texDusk ?? texNight;
        if (texNight == null) texNight = fb; if (texGolden == null) texGolden = fb; if (texDay == null) texDay = fb; if (texDusk == null) texDusk = fb;
        // rot: panorama rotation (deg) that puts each HDRI's baked sun / afterglow on the directional
        // sun azimuth for that hour. Measured from the HDR files in the shader's own equirect space
        // (Temp/hdr_probe.py): bright spot azimuth 39.5 (day, elev 47.7; golden, elev 5.5), 36.7 (dusk,
        // elev 25), 47.9 (night moon glow, elev 8.3). rot = P - (180 - compassAzimuthOfSun(hour)). At night the panorama glow (compass ~20, the causeway / downtown direction) is tinted deep navy and dimmed so it reads as distant city glow, not a cyan block.
        // exp: HDRI exposure. tint: per-phase colour grade (night is pulled to deep navy, dusk to warm).
        // gamma: cloud contrast (>1 deepens dusk / night so they keep colour instead of washing out).
        // haze: horizon haze band strength.
        skyPhases = new[]
        {
            new SkyPhase { hour = 4.0f,  tex = texNight,  rot = 248f, exp = 0.038f, tint = new Color(0.42f, 0.46f, 0.90f), gamma = 1.00f, haze = 0.12f },
            new SkyPhase { hour = 6.4f,  tex = texGolden, rot = 97f,  exp = 0.52f,  tint = new Color(1.00f, 0.95f, 0.90f), gamma = 1.00f, haze = 0.34f },
            new SkyPhase { hour = 9.0f,  tex = texDay,    rot = 133f, exp = 0.85f,  tint = new Color(1.00f, 1.00f, 1.00f), gamma = 1.00f, haze = 0.28f },
            new SkyPhase { hour = 12.5f, tex = texDay,    rot = 182f, exp = 0.85f,  tint = new Color(1.00f, 1.00f, 1.00f), gamma = 1.00f, haze = 0.24f },
            new SkyPhase { hour = 16.0f, tex = texDay,    rot = 231f, exp = 0.85f,  tint = new Color(1.00f, 0.99f, 0.97f), gamma = 1.00f, haze = 0.26f },
            new SkyPhase { hour = 17.9f, tex = texGolden, rot = 258f, exp = 0.52f,  tint = new Color(1.00f, 0.96f, 0.90f), gamma = 1.00f, haze = 0.32f },
            new SkyPhase { hour = 19.5f, tex = texDusk,   rot = 277f, exp = 0.22f,  tint = new Color(1.00f, 0.86f, 0.78f), gamma = 1.32f, haze = 0.32f },
            new SkyPhase { hour = 21.6f, tex = texNight,  rot = 248f, exp = 0.038f, tint = new Color(0.42f, 0.46f, 0.90f), gamma = 1.00f, haze = 0.12f },
        };
        skyReady = true;
    }

    private void SampleSky(float hour, out Texture2D a, out Texture2D b, out float blend, out float rot, out float exp, out Color tint, out float gamma, out float haze)
    {
        int n = skyPhases.Length;
        int ia = n - 1;
        for (int i = 0; i < n; i++) if (skyPhases[i].hour <= hour) ia = i;
        int ib = (ia + 1) % n;
        float h0 = skyPhases[ia].hour;
        float h1 = skyPhases[ib].hour + (ib == 0 ? 24f : 0f);
        float h = hour < h0 ? hour + 24f : hour;
        float t = Mathf.Clamp01((h - h0) / Mathf.Max(0.0001f, h1 - h0));
        t = t * t * (3f - 2f * t);
        a = skyPhases[ia].tex;
        b = skyPhases[ib].tex;
        blend = t;
        rot = Mathf.LerpAngle(skyPhases[ia].rot, skyPhases[ib].rot + (ib == 0 ? 360f : 0f), t);
        // Exposure is interpolated in log space so the day -> dusk -> night drop stays smooth.
        exp = skyPhases[ia].exp * Mathf.Pow(Mathf.Max(0.001f, skyPhases[ib].exp) / Mathf.Max(0.001f, skyPhases[ia].exp), t);
        tint = Color.Lerp(skyPhases[ia].tint, skyPhases[ib].tint, t);
        gamma = Mathf.Lerp(skyPhases[ia].gamma, skyPhases[ib].gamma, t);
        haze = Mathf.Lerp(skyPhases[ia].haze, skyPhases[ib].haze, t);
    }

    /// <summary>v0.4.0: one global wind vector per frame for all palm shaders (xy = direction XZ, z = strength, w = valid).</summary>
    private void PushWind(float t)
    {
        float storm = Weather == 2 ? 1.55f : (Weather == 1 ? 1.18f : 1f);
        float ang = 0.52f + 0.16f * Mathf.Sin(t * 0.043f) + 0.05f * Mathf.Sin(t * 0.17f);
        float gust = (0.86f + 0.16f * Mathf.Sin(t * 0.23f) + 0.09f * Mathf.Sin(t * 0.61f + 1.7f)) * storm;
        Shader.SetGlobalVector(VcWindId, new Vector4(Mathf.Cos(ang), Mathf.Sin(ang), gust, 1f));
    }

    private void Awake()
    {
        Instance = this;
        Capture();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Capture()
    {
        sun = RenderSettings.sun;
        if (sun == null)
        {
            var sunGo = GameObject.Find("Golden Hour Sun");
            if (sunGo != null) sun = sunGo.GetComponent<Light>();
        }

        if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_TopColor"))
        {
            skyMat = new Material(RenderSettings.skybox);
            skyMat.name = "RT_Sky";
            RenderSettings.skybox = skyMat;
            LoadSkies();
            if (skyReady && skyMat.HasProperty("_TexA"))
            {
                skyMat.SetFloat("_UseTex", 1f);
                skyMat.SetFloat("_Haze", 0.34f);
                skyMat.SetColor("_TexTint", Color.white);
            }
        }

        volume = FindAnyObjectByType<Volume>();
        if (volume != null && volume.sharedProfile != null)
        {
            profile = Instantiate(volume.sharedProfile);
            profile.name = "RT_PostProfile";
            volume.sharedProfile = profile;
            profile.TryGet(out colorAdj);
            profile.TryGet(out whiteBalance);
            profile.TryGet(out bloom);
            profile.TryGet(out vignette);
        }

        var ocean = GameObject.Find("Ocean");
        if (ocean != null)
        {
            var r = ocean.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "ViceCity/Water")
            {
                // v0.3.1: runtime copy so the day/night tint never edits the shared M_Water asset in the Editor.
                waterMat = new Material(r.sharedMaterial);
                waterMat.name = "RT_Water";
                r.sharedMaterial = waterMat;
                waterDeep = waterMat.HasProperty("_DeepColor") ? waterMat.GetColor("_DeepColor") : new Color(0.01f, 0.04f, 0.1f);
                waterShallow = waterMat.HasProperty("_ShallowColor") ? waterMat.GetColor("_ShallowColor") : new Color(0.03f, 0.3f, 0.3f);
                waterSky = waterMat.HasProperty("_SkyTint") ? waterMat.GetColor("_SkyTint") : new Color(1f, 0.5f, 0.25f);
            }
        }

        SetupWetMaterials();
        BuildRain();
        PushWind(0f);

        Apply(TimeOfDay, true);
        ready = true;
    }

    private void SetupWetMaterials()
    {
        var all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
        var mats = new System.Collections.Generic.List<Material>();
        var bases = new System.Collections.Generic.List<Color>();
        var dry = new System.Collections.Generic.List<float>();
        var wet = new System.Collections.Generic.List<float>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            Material[] sm = r.sharedMaterials;
            for (int m = 0; m < sm.Length; m++)
            {
                Material mat = sm[m];
                if (mat == null) continue;
                bool asphalt = mat.name == "M_Asphalt";
                bool concrete = mat.name == "M_Concrete";
                if (!asphalt && !concrete) continue;
                // Share one runtime copy per source material.
                Material copy = null;
                for (int k = 0; k < mats.Count; k++) if (mats[k].name == "RT_Wet_" + mat.name) { copy = mats[k]; break; }
                if (copy == null)
                {
                    copy = new Material(mat);
                    copy.name = "RT_Wet_" + mat.name;
                    mats.Add(copy);
                    bases.Add(copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor") : Color.white);
                    dry.Add(copy.HasProperty("_Smoothness") ? copy.GetFloat("_Smoothness") : 0.3f);
                    wet.Add(asphalt ? 0.80f : 0.62f);
                }
                sm[m] = copy;
            }
            r.sharedMaterials = sm;
        }
        wetMats = mats.ToArray();
        wetBase = bases.ToArray();
        wetDrySmooth = dry.ToArray();
        wetWetSmooth = wet.ToArray();
    }

    private void BuildRain()
    {
        var go = new GameObject("RainSystem");
        go.transform.SetParent(transform, false);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 5f;
        main.maxParticles = 1400;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.56f;
        main.startSpeed = 26f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.013f);
        main.gravityModifier = 1.1f;
        main.startColor = new Color(0.74f, 0.82f, 0.96f, 0.30f);
        var em = rain.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        rainEmission = em;
        var shape = rain.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(42f, 0.5f, 42f);
        shape.rotation = new Vector3(90f, 0f, 0f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.name = "RT_RainMat";
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.78f, 0.85f, 1f, 0.30f));
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.78f, 0.85f, 1f, 0.30f));
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f); // alpha blend (soft streaks)
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 1.35f;
        r.velocityScale = 0.026f;
        r.cameraVelocityScale = 0f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.alignment = ParticleSystemRenderSpace.World;
        rainRenderer = r;
    }

    // ---------------------------------------------------------------- public control

    public void SetTime(float hour) { ApplyState(hour, Weather); }

    public void SetWeather(int weather)
    {
        Weather = Mathf.Clamp(weather, 0, 2);
        weatherTimer = 90f;
        Apply(TimeOfDay, true);
    }

    public void ApplyState(float hour, int weather)
    {
        TimeOfDay = Mathf.Repeat(hour, 24f);
        Weather = Mathf.Clamp(weather, 0, 2);
        weatherTimer = 90f;
        if (ready) Apply(TimeOfDay, true);
    }

    public string DistrictName(Vector3 pos)
    {
        float x = pos.x, z = pos.z;
        if (x > 16f && z > -520f && z < 660f) return "VICE BEACH";
        if (x < -262f) return "THE DOCKS";
        if (z < -486f) return "THE SUBURBS";
        if (z > 626f) return "DOWNTOWN";
        if (x < -1.5f)
        {
            if (z > 150f) return "DOWNTOWN";
            if (z < -150f) return "PALM HEIGHTS";
            return "MIDTOWN";
        }
        return "VICE BEACH";
    }

    // ---------------------------------------------------------------- update

    private void Update()
    {
        if (!ready) return;
        float dt = Time.deltaTime;
        PushWind(Time.time);
        if (GameFlow.Playing)
        {
            TimeOfDay = Mathf.Repeat(TimeOfDay + dt * (24f / DayLengthSeconds), 24f);
            // Automatic weather cycle: clear -> cloudy -> rain -> cloudy -> clear.
            weatherTimer -= dt;
            if (weatherTimer <= 0f)
            {
                if (Weather == 0) { Weather = 1; weatherTimer = Random.Range(42f, 62f); }
                else if (Weather == 1) { Weather = 2; weatherTimer = Random.Range(48f, 70f); }
                else { Weather = 1; weatherTimer = Random.Range(16f, 24f); }
                if (Weather == 1 && Random.value < 0.45f) Weather = 0;
            }
        }
        Apply(TimeOfDay, false, dt);
    }

    private static void Sample(float hour, out Key k)
    {
        int n = Keys.Length;
        int a = n - 1, b = 0;
        for (int i = 0; i < n; i++)
        {
            if (Keys[i].hour <= hour) a = i;
        }
        b = (a + 1) % n;
        float h0 = Keys[a].hour;
        float h1 = Keys[b].hour;
        if (b == 0) h1 += 24f;
        float h = hour < h0 ? hour + 24f : hour;
        float t = Mathf.Clamp01((h - h0) / Mathf.Max(0.0001f, h1 - h0));
        t = t * t * (3f - 2f * t);
        Key A = Keys[a], B = Keys[b];
        k = new Key
        {
            hour = hour,
            sun = Color.Lerp(A.sun, B.sun, t),
            top = Color.Lerp(A.top, B.top, t),
            mid = Color.Lerp(A.mid, B.mid, t),
            horizon = Color.Lerp(A.horizon, B.horizon, t),
            ground = Color.Lerp(A.ground, B.ground, t),
            fog = Color.Lerp(A.fog, B.fog, t),
            sunIntensity = Mathf.Lerp(A.sunIntensity, B.sunIntensity, t),
            fogDensity = Mathf.Lerp(A.fogDensity, B.fogDensity, t),
            bloom = Mathf.Lerp(A.bloom, B.bloom, t),
            exposure = Mathf.Lerp(A.exposure, B.exposure, t),
            saturation = Mathf.Lerp(A.saturation, B.saturation, t),
            temp = Mathf.Lerp(A.temp, B.temp, t),
        };
    }

    private void Apply(float hour, bool snap, float dt = 0f)
    {
        Sample(hour, out Key k);

        // Sun path: rises 6:00, sets 18:48 (sunset over the sea to the north-east). v0.4.0: the warm sun
        // light stays on until the sun really touches the horizon (18:30 is still golden light with long
        // shadows) and cross-fades to the moon over the last 1.5 degrees of sun elevation.
        float dayT = (hour - 6.0f) / 12.8f;
        float elev = Mathf.Sin(dayT * Mathf.PI) * 56f;
        bool sunInSky = hour > 6.0f && hour < 18.8f && elev > 0.05f;
        float sunW = sunInSky ? Mathf.Clamp01(elev / 1.5f) : 0f;
        sunW = sunW * sunW * (3f - 2f * sunW);
        bool night = !sunInSky || sunW < 0.02f;
        Vector3 sunDir;
        if (sunInSky)
        {
            float az = (34f + (hour - 17.6f) * 14f) * Mathf.Deg2Rad;
            float el = Mathf.Max(elev, 0.25f) * Mathf.Deg2Rad;
            sunDir = new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az)).normalized;
        }
        else
        {
            sunDir = new Vector3(0.28f, 0.58f, 0.76f).normalized;
        }

        // ---- weather blending
        float overcast = 0f, rainAmt = 0f;
        if (Weather == 1) overcast = 0.5f;
        else if (Weather == 2) { overcast = 0.9f; rainAmt = 1f; }
        Color gray = CloudColor * Mathf.Lerp(0.35f, 1.0f, Mathf.Clamp01(k.horizon.maxColorComponent * 1.1f));
        Color top = Color.Lerp(k.top, gray * 0.70f, overcast);
        Color mid = Color.Lerp(k.mid, gray, overcast);
        Color horizon = Color.Lerp(k.horizon, gray * 1.05f, overcast);
        Color fog = Color.Lerp(k.fog, gray, overcast * 0.9f);
        float sunIntensity = k.sunIntensity * (1f - overcast * 0.68f);
        float fogDensity = k.fogDensity * (1f + overcast * 2.4f);
        float exposure = k.exposure - overcast * 0.10f;
        float saturation = k.saturation - overcast * 26f;
        float bloomAmt = k.bloom + rainAmt * 0.12f;

        // ---- lightning
        if (rainAmt > 0.5f && GameFlow.Playing)
        {
            nextLightning -= dt;
            if (nextLightning <= 0f)
            {
                nextLightning = Random.Range(5f, 13f);
                flash = 1f;
                if (AudioDirector.Instance != null) AudioDirector.Instance.PlayThunder();
            }
        }
        flash = Mathf.MoveTowards(flash, 0f, dt * 5.5f);

        // ---- sun / moon light
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
            Color sunCol = Color.Lerp(k.sun, new Color(k.sun.r * 0.86f, k.sun.g * 0.92f, k.sun.b * 1.0f), overcast);
            Color moonCol = new Color(0.56f, 0.68f, 1.0f);
            sun.color = Color.Lerp(moonCol, sunCol, sunW);
            sun.intensity = Mathf.Lerp(0.34f * (1f - overcast * 0.25f), sunIntensity, sunW) + flash * 1.8f;
            sun.shadowStrength = Mathf.Lerp(0.68f, 0.90f, sunW);
        }

        // ---- skybox
        if (skyMat != null)
        {
            skyMat.SetColor("_TopColor", top + Color.white * flash * 0.08f);
            skyMat.SetColor("_MidColor", mid + Color.white * flash * 0.14f);
            skyMat.SetColor("_HorizonColor", horizon + Color.white * flash * 0.2f);
            skyMat.SetColor("_GroundColor", Color.Lerp(k.ground, gray * 0.4f, overcast));
            skyMat.SetColor("_SunColor", night ? new Color(0.72f, 0.82f, 1f) * 0.85f : Color.Lerp(k.sun, new Color(0.75f, 0.8f, 0.9f), overcast) * (1f - overcast * 0.55f));
            skyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            skyMat.SetFloat("_SunSize", night ? 0.02f : Mathf.Lerp(0.026f, 0.036f, Mathf.Clamp01(1f - elev / 50f)));
            skyMat.SetFloat("_Exposure", Mathf.Lerp(0.95f, 0.6f, overcast) + (night ? 0.05f : 0f));
            if (skyReady && skyMat.HasProperty("_TexA"))
            {
                // v0.4.0: crossfade the real 360 panoramas across the day and keep the haze tint in step.
                SampleSky(hour, out Texture2D sA, out Texture2D sB, out float sBlend, out float sRot, out float sExp, out Color sTint, out float sGamma, out float sHaze);
                skyMat.SetTexture("_TexA", sA);
                skyMat.SetTexture("_TexB", sB);
                skyMat.SetFloat("_Blend", sBlend);
                skyMat.SetFloat("_Rotation", sRot);
                skyMat.SetFloat("_UseTex", 1f);
                skyMat.SetColor("_TexTint", sTint);
                skyMat.SetFloat("_Gamma", sGamma);
                skyMat.SetFloat("_Overcast", Mathf.Clamp01(overcast * 0.85f));
                skyMat.SetFloat("_Haze", Mathf.Lerp(sHaze, 0.55f, overcast));
                skyMat.SetColor("_HorizonColor", Color.Lerp(horizon, fog, 0.45f) + Color.white * flash * 0.15f);
                skyMat.SetFloat("_SunDisc", night ? 0.9f : Mathf.Lerp(2.0f, 2.6f, Mathf.Clamp01(1f - elev / 40f)));
                // Per-phase panorama exposure (day 0.85 .. dusk 0.26 .. night 0.05), dimmed further when overcast.
                skyMat.SetFloat("_Exposure", sExp * Mathf.Lerp(1f, 0.66f, overcast));
            }
        }

        // ---- fog + ambient
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = fog;
        RenderSettings.fogDensity = fogDensity;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        float ambBoost = night ? 1.45f : 1.6f;
        // v0.3.2: ambient leans blue/violet (not the orange horizon), so walls read cool at dusk instead of red.
        RenderSettings.ambientSkyColor = Color.Lerp(top, mid, 0.35f) * (1.0f * ambBoost) + Color.white * flash * 0.2f;
        RenderSettings.ambientEquatorColor = Color.Lerp(mid, horizon, 0.25f) * (0.9f * ambBoost);
        RenderSettings.ambientGroundColor = Color.Lerp(k.ground, mid, 0.20f) * (1.0f * ambBoost);
        RenderSettings.reflectionIntensity = Mathf.Clamp01(0.85f + overcast * 0.15f - (night ? 0.25f : 0f));

        // ---- post processing
        if (colorAdj != null)
        {
            colorAdj.postExposure.Override(exposure);
            colorAdj.saturation.Override(saturation);
            colorAdj.contrast.Override(10f);
            // v0.3.3: clean natural grade (near-white filter) instead of the v0.3.2 violet cast.
            Color tint = night ? new Color(0.93f, 0.96f, 1.0f) : Color.Lerp(new Color(0.98f, 0.985f, 1.0f), new Color(0.90f, 0.93f, 0.98f), overcast);
            colorAdj.colorFilter.Override(tint);
        }
        if (whiteBalance != null) whiteBalance.temperature.Override(k.temp - overcast * 10f);
        if (bloom != null) bloom.intensity.Override(bloomAmt + flash * 0.5f);
        if (vignette != null) vignette.intensity.Override(night ? 0.28f : 0.20f);

        // ---- water tint
        if (waterMat != null)
        {
            // v0.3.3: natural water (teal shallows, deep blue, sky-coloured fresnel reflection).
            float tb = night ? 0.32f : Mathf.Clamp01(0.40f + (1f - overcast) * 0.60f) * Mathf.Lerp(1f, 0.76f, Mathf.Clamp01((k.sunIntensity - 0.5f) / 3f));
            if (skyReady && skyMat != null)
            {
                // v0.4.0: the water's sky reflection follows the active panorama's horizon colour.
                tb *= 1.08f;
            }
            Color wm = night ? new Color(0.40f, 0.48f, 0.74f) : Color.white;
            Color shallow = Color.Lerp(waterShallow, new Color(0.05f, 0.36f, 0.38f), 0.35f);
            waterMat.SetColor("_DeepColor", waterDeep * (tb * 1.10f) * wm);
            waterMat.SetColor("_ShallowColor", shallow * (tb * 1.20f) * wm);
            waterMat.SetColor("_SkyTint", Color.Lerp(Color.white, k.horizon, 0.35f) * Mathf.Lerp(0.55f, 1f, tb) * wm);
            // v0.4.0: distant water fades into the sky's own horizon haze (sea and sky meet without a seam).
            Color hazeCol = Color.Lerp(horizon, fog, 0.5f);
            waterMat.SetColor("_HazeColor", hazeCol * (night ? 0.50f : 1.0f) * (1f - overcast * 0.25f));
        }

        // ---- v0.4.1 coastal ridge distance haze: follows the fog / horizon colour of the time of day.
        if (ridgeRenderer == null)
        {
            var ridgeGo = GameObject.Find("Coastal Ridge (v0.4.1)");
            if (ridgeGo != null)
            {
                ridgeRenderer = ridgeGo.GetComponent<Renderer>();
                ridgeMats = ridgeRenderer != null ? ridgeRenderer.materials : null;   // runtime instances: never write into the material asset
            }
        }
        if (ridgeMats != null)
        {
            Color ridgeHaze = Color.Lerp(horizon, fog, 0.55f);
            ridgeHaze *= night ? 0.42f : (1f - overcast * 0.22f);
            ridgeHaze.a = 1f;
            float hazeMax = Mathf.Lerp(0.60f, 0.82f, overcast) * (night ? 0.80f : 1f);
            Color ridgeAmb = night ? new Color(0.24f, 0.28f, 0.40f) : new Color(0.52f, 0.60f, 0.72f);
            ridgeAmb = Color.Lerp(ridgeAmb, ridgeAmb * 1.15f, overcast);
            for (int ri = 0; ri < ridgeMats.Length; ri++)
            {
                Material rm = ridgeMats[ri];
                if (rm == null) continue;
                rm.SetColor("_HazeColor", ridgeHaze);
                rm.SetFloat("_HazeMax", hazeMax);
                rm.SetColor("_Ambient", ridgeAmb);
            }
        }

        // ---- wet roads
        float wetTarget = Weather == 2 ? 1f : (Weather == 1 ? 0.15f : 0f);
        wetness = snap ? wetTarget : Mathf.MoveTowards(wetness, wetTarget, dt * 0.22f);
        // v0.3.2: at dusk the streets carry a light rain sheen, so neon and lamps reflect off the asphalt.
        float duskSheen = Mathf.Clamp01(1f - Mathf.Abs(hour - 19.0f) / 1.5f) * (1f - overcast * 0.5f) * 0.30f;
        float sheen = Mathf.Clamp01(wetness + duskSheen);
        if (wetMats != null)
        {
            for (int i = 0; i < wetMats.Length; i++)
            {
                Material m = wetMats[i];
                if (m == null) continue;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Lerp(wetDrySmooth[i], wetWetSmooth[i], sheen));
                if (m.HasProperty("_BaseColor"))
                {
                    Color b = wetBase[i] * Mathf.Lerp(1f, 0.62f, sheen);
                    b.a = 1f;
                    m.SetColor("_BaseColor", b);
                }
            }
        }

        // ---- rain particles follow the camera
        if (rain != null)
        {
            if (camTransform == null && Camera.main != null) camTransform = Camera.main.transform;
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            bool wantRain = Weather == 2 && (GameFlow.Playing);
            if (wantRain)
            {
                if (camTransform != null)
                {
                    Vector3 fwd = camTransform.forward; fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 centre = camTransform.position + fwd * 10f + Vector3.up * 10f;
                    // keep the emitter above the player's ground so rain is visible in front of the camera
                    if (player != null) centre.y = Mathf.Max(centre.y, player.transform.position.y + 10.5f);
                    rain.transform.position = centre;
                }
                float targetRate = Mathf.Lerp(0f, 1250f, Mathf.Clamp01(rainAmt));
                rainEmission.rateOverTime = Mathf.MoveTowards(rainEmission.rateOverTime.constant, targetRate, 4000f * Mathf.Max(dt, 0.016f));
                if (!rain.isPlaying) rain.Play(true);
                rainRenderer.enabled = true;
            }
            else if (rain.isPlaying)
            {
                rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                rainEmission.rateOverTime = 0f;
            }
        }
    }
}
