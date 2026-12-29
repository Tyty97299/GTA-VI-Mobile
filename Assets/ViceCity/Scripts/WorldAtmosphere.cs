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

    // Keyed by hour of day. The 17.6 entry matches the original golden hour scene.
    private static readonly Key[] Keys =
    {
        new Key { hour = 0.0f,  sun = C(150, 172, 255), sunIntensity = 0.40f, top = C(6, 9, 28), mid = C(20, 18, 58), horizon = C(92, 44, 104), ground = C(10, 10, 24), fog = C(22, 20, 52), fogDensity = 0.0027f, bloom = 0.82f, exposure = 0.72f, saturation = 14f, temp = -16f },
        new Key { hour = 4.8f,  sun = C(160, 176, 255), sunIntensity = 0.42f, top = C(12, 16, 42), mid = C(36, 28, 78), horizon = C(132, 58, 112), ground = C(14, 14, 30), fog = C(34, 28, 66), fogDensity = 0.0026f, bloom = 0.80f, exposure = 0.68f, saturation = 14f, temp = -10f },
        new Key { hour = 6.4f,  sun = C(255, 158, 108), sunIntensity = 1.65f, top = C(64, 72, 132), mid = C(196, 112, 118), horizon = C(255, 176, 112), ground = C(60, 48, 56), fog = C(236, 158, 132), fogDensity = 0.0026f, bloom = 0.70f, exposure = 0.50f, saturation = 12f, temp = 6f },
        new Key { hour = 9.0f, sun = C(255, 232, 206), sunIntensity = 2.8f, top = C(52, 116, 200), mid = C(118, 170, 228), horizon = C(236, 232, 214), ground = C(84, 96, 104), fog = C(190, 214, 238), fogDensity = 0.0010f, bloom = 0.44f, exposure = 0.42f, saturation = 6f, temp = -2f },
        new Key { hour = 12.5f, sun = C(255, 246, 228), sunIntensity = 3.4f, top = C(36, 104, 204), mid = C(86, 158, 228), horizon = C(204, 232, 252), ground = C(90, 100, 104), fog = C(200, 222, 244), fogDensity = 0.0009f, bloom = 0.36f, exposure = 0.30f, saturation = 6f, temp = -4f },
        new Key { hour = 16.3f, sun = C(255, 226, 190), sunIntensity = 3.1f, top = C(86, 104, 158), mid = C(176, 144, 136), horizon = C(255, 214, 176), ground = C(80, 76, 76), fog = C(210, 180, 168), fogDensity = 0.0012f, bloom = 0.50f, exposure = 0.46f, saturation = 8f, temp = 0f },
        new Key { hour = 17.6f, sun = C(255, 214, 206), sunIntensity = 2.3f, top = C(60, 84, 170), mid = C(132, 124, 196), horizon = C(255, 178, 190), ground = C(64, 64, 92), fog = C(140, 136, 196), fogDensity = 0.0009f, bloom = 0.62f, exposure = 0.50f, saturation = 7f, temp = -10f },
        new Key { hour = 18.7f, sun = C(255, 196, 190), sunIntensity = 1.7f, top = C(44, 64, 156), mid = C(112, 110, 196), horizon = C(255, 150, 180), ground = C(46, 48, 86), fog = C(110, 106, 180), fogDensity = 0.0011f, bloom = 0.88f, exposure = 0.58f, saturation = 9f, temp = -12f },
        new Key { hour = 19.8f, sun = C(190, 168, 255), sunIntensity = 0.85f, top = C(14, 22, 66), mid = C(64, 52, 126), horizon = C(190, 90, 150), ground = C(18, 16, 38), fog = C(52, 42, 92), fogDensity = 0.0017f, bloom = 0.95f, exposure = 0.68f, saturation = 16f, temp = -16f },
        new Key { hour = 21.2f, sun = C(150, 172, 255), sunIntensity = 0.42f, top = C(6, 9, 28), mid = C(20, 18, 58), horizon = C(92, 44, 104), ground = C(10, 10, 24), fog = C(22, 20, 52), fogDensity = 0.0027f, bloom = 0.82f, exposure = 0.72f, saturation = 14f, temp = -16f },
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

        // Day sun path: rises in the east at 6:00, sets in the west at 18:30.
        float dayT = (hour - 6.0f) / 12.5f;
        float elev = Mathf.Sin(dayT * Mathf.PI) * 56f;
        bool night = elev < 3.5f;
        Vector3 sunDir;
        if (!night)
        {
            float az = (34f + (hour - 17.6f) * 14f) * Mathf.Deg2Rad;
            float el = elev * Mathf.Deg2Rad;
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
            sun.color = night ? new Color(0.58f, 0.70f, 1.0f) : Color.Lerp(k.sun, new Color(k.sun.r * 0.8f, k.sun.g * 0.9f, k.sun.b * 1.0f), overcast);
            sun.intensity = (night ? 0.42f * (1f - overcast * 0.25f) : sunIntensity) + flash * 1.8f;
            sun.shadowStrength = night ? 0.72f : 0.92f;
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
            skyMat.SetFloat("_SunSize", night ? 0.02f : Mathf.Lerp(0.028f, 0.05f, Mathf.Clamp01(1f - elev / 50f)));
            skyMat.SetFloat("_Exposure", Mathf.Lerp(0.95f, 0.6f, overcast) + (night ? 0.05f : 0f));        }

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
            colorAdj.contrast.Override(12f);
            // v0.3.2: neutral-cool grade (the old warm filter washed the whole city red at sunset).
            Color tint = night ? new Color(0.86f, 0.90f, 1.0f) : Color.Lerp(new Color(0.90f, 0.93f, 1.0f), new Color(0.80f, 0.87f, 1.0f), overcast);
            colorAdj.colorFilter.Override(tint);
        }
        if (whiteBalance != null) whiteBalance.temperature.Override(k.temp - overcast * 10f);
        if (bloom != null) bloom.intensity.Override(bloomAmt + flash * 0.5f);
        if (vignette != null) vignette.intensity.Override(night ? 0.34f : 0.26f);

        // ---- water tint
        if (waterMat != null)
        {
            float tb = night ? 0.34f : Mathf.Clamp01(0.35f + (1f - overcast) * 0.65f) * Mathf.Lerp(1f, 0.72f, Mathf.Clamp01((k.sunIntensity - 0.5f) / 3f));
            Color wm = night ? new Color(0.35f, 0.42f, 0.75f) : Color.white;
            // v0.3.2: keep the sea teal at dusk like the reference, instead of dark blue-grey.
            float duskTeal = Mathf.Clamp01(1f - Mathf.Abs(hour - 19.3f) / 2.0f) * (1f - overcast * 0.7f);
            tb = Mathf.Max(tb, 0.62f * duskTeal + (night ? 0f : 0f));
            Color shallow = Color.Lerp(waterShallow, new Color(0.05f, 0.55f, 0.52f), duskTeal * 0.75f);
            wm = Color.Lerp(wm, new Color(0.60f, 0.86f, 0.95f), duskTeal * 0.6f);
            waterMat.SetColor("_DeepColor", waterDeep * (tb * 1.15f) * wm);
            waterMat.SetColor("_ShallowColor", shallow * (tb * 1.3f) * wm);
            waterMat.SetColor("_SkyTint", Color.Lerp(waterSky, new Color(0.55f, 0.85f, 0.95f), duskTeal * 0.7f) * Mathf.Lerp(0.55f, 1f, tb) * wm);
        }

        // ---- wet roads
        float wetTarget = Weather == 2 ? 1f : (Weather == 1 ? 0.15f : 0f);
        wetness = snap ? wetTarget : Mathf.MoveTowards(wetness, wetTarget, dt * 0.22f);
        // v0.3.2: at dusk the streets carry a light rain sheen, so neon and lamps reflect off the asphalt.
        float duskSheen = Mathf.Clamp01(1f - Mathf.Abs(hour - 19.6f) / 1.5f) * (1f - overcast * 0.5f) * 0.42f;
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
