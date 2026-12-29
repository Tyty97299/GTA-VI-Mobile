using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// v0.3.0 sound: two procedural synthwave radio stations, a menu theme, engine loop, police siren,
/// rain loop and short one-shot effects (gunshots, pickups, mission jingles, UI clicks, thunder).
/// Every clip is generated in code at startup, so the game needs no audio files.
/// </summary>
[DisallowMultipleComponent]
public class AudioDirector : MonoBehaviour
{
    public static AudioDirector Instance { get; private set; }

    public static readonly string[] StationNames = { "NEON FM 98.6", "WAVE 105" };
    public string StationName => GameSettings.RadioOn ? StationNames[station] : "OFF";
    public int StationIndex => station;

    private const int MusicRate = 32000;
    private const int FxRate = 22050;

    private AudioClip[] stations;
    private AudioClip menuTheme, engineClip, sirenClip, rainClip, gunClip, gunHeavyClip, pickupClip, missionWinClip, missionFailClip, clickClip, thunderClip, splashClip, hornClip;

    private AudioSource menuSource, radioSource, engineSource, sirenSource, rainSource, hornSource;
    private AudioSource[] pool;
    private int poolHead;
    private int station;
    private float engineLevel, sirenLevel, rainLevel, radioLevel, menuLevel, hornLevel;
    private PlayerController player;

    private void Awake()
    {
        Instance = this;
        BuildClips();
        BuildSources();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ---------------------------------------------------------------- sources

    private void BuildSources()
    {
        menuSource = MakeSource("Menu Music", true, true);
        radioSource = MakeSource("Radio", true, false);
        engineSource = MakeSource("Engine", true, false);
        sirenSource = MakeSource("Siren", true, false);
        rainSource = MakeSource("Rain", true, false);
        hornSource = MakeSource("Horn", true, false);

        menuSource.clip = menuTheme;
        engineSource.clip = engineClip;
        sirenSource.clip = sirenClip;
        rainSource.clip = rainClip;
        hornSource.clip = hornClip;

        pool = new AudioSource[8];
        for (int i = 0; i < pool.Length; i++) pool[i] = MakeSource("OneShot" + i, false, false);
    }

    private AudioSource MakeSource(string name, bool loop, bool ignorePause)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.ignoreListenerPause = ignorePause;
        s.priority = name == "Radio" || name == "Menu Music" ? 32 : 128;
        return s;
    }

    private void PlayOne(AudioClip clip, float volume, float pitch = 1f)
    {
        if (clip == null || pool == null) return;
        AudioSource s = pool[poolHead];
        poolHead = (poolHead + 1) % pool.Length;
        s.pitch = pitch;
        s.PlayOneShot(clip, Mathf.Clamp01(volume) * Mathf.Clamp01(GameSettings.SfxVolume));
    }

    public void PlayUiClick() { PlayOne(clickClip, 0.5f); }
    public void PlayShot(bool heavy) { PlayOne(heavy ? gunHeavyClip : gunClip, 0.85f, Random.Range(0.94f, 1.06f)); }
    public void PlayPickup() { PlayOne(pickupClip, 0.7f); }
    public void PlayMission(bool success) { PlayOne(success ? missionWinClip : missionFailClip, 0.8f); }
    public void PlayThunder() { PlayOne(thunderClip, 0.9f, Random.Range(0.85f, 1.05f)); }
    public void PlaySplash() { PlayOne(splashClip, 0.6f, Random.Range(0.9f, 1.1f)); }

    /// <summary>Cycles the radio station (M key in a car or the PHONE radio row).</summary>
    public void NextStation()
    {
        station = (station + 1) % StationNames.Length;
        if (!GameSettings.RadioOn) GameSettings.SetRadioOn(true);
        if (radioSource != null && stations != null)
        {
            radioSource.clip = stations[station];
            if (GameFlow.Playing) radioSource.Play();
        }
        HudNotify.Show("RADIO  " + StationNames[station], new Color(1f, 0.48f, 0.74f), 2.2f);
    }

    // ---------------------------------------------------------------- update

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerController>();
        float dt = Time.unscaledDeltaTime;
        float mu = Mathf.Clamp01(GameSettings.MusicVolume);
        float fx = Mathf.Clamp01(GameSettings.SfxVolume);

        // Menu theme plays in the start menu and pause menu (unscaled, unaffected by AudioListener.pause).
        bool inMenu = GameFlow.State == GameState.Menu;
        float menuTarget = inMenu ? mu * 0.62f : (GameFlow.State == GameState.Paused ? mu * 0.34f : 0f);
        menuLevel = Mathf.MoveTowards(menuLevel, menuTarget, dt * 1.6f);
        menuSource.volume = menuLevel;
        if (menuLevel > 0.005f && !menuSource.isPlaying) menuSource.Play();
        else if (menuLevel <= 0.005f && menuSource.isPlaying) menuSource.Stop();

        bool playing = GameFlow.Playing;
        bool inCar = playing && player != null && player.InCar && player.car != null;
        CarController car = inCar ? player.car : null;

        // Radio: only in a car, when the radio setting is on.
        bool radioOn = inCar && GameSettings.RadioOn && stations != null;
        float radioTarget = radioOn ? mu * 0.52f : 0f;
        radioLevel = Mathf.MoveTowards(radioLevel, radioTarget, dt * 2.2f);
        if (radioSource != null)
        {
            if (radioOn && radioSource.clip != stations[station]) radioSource.clip = stations[station];
            radioSource.volume = radioLevel;
            if (radioOn && !radioSource.isPlaying) radioSource.Play();
            else if (!radioOn && radioSource.isPlaying && radioLevel <= 0.005f) radioSource.Stop();
            if (radioOn) radioSource.pitch = car.Wrecked ? 0.82f : 1f;
        }

        // Engine loop.
        float engTarget = 0f;
        float load = 0f;
        if (inCar)
        {
            load = Mathf.Clamp01(car.EngineLoad);
            engTarget = fx * (0.10f + 0.16f * load + 0.06f * car.SpeedRatio) * (car.Wrecked ? 0.25f : 1f);
        }
        engineLevel = Mathf.MoveTowards(engineLevel, engTarget, dt * 0.9f);
        if (engineSource != null)
        {
            engineSource.volume = Mathf.Min(engineLevel, 0.34f);
            if (inCar) engineSource.pitch = 0.58f + car.SpeedRatio * 1.25f + load * 0.12f;
            if (engineLevel > 0.004f && !engineSource.isPlaying) engineSource.Play();
            else if (engineLevel <= 0.004f && engineSource.isPlaying) engineSource.Stop();
        }

        // Siren: loudest police car close to the player.
        float nearest = 999f;
        if (playing && WantedSystem.Instance != null && WantedSystem.Instance.Stars > 0) nearest = WantedSystem.Instance.NearestUnitDistance;
        float sirenTarget = playing && nearest < 95f ? fx * Mathf.Clamp01(1f - nearest / 95f) * 0.42f : 0f;
        sirenLevel = Mathf.MoveTowards(sirenLevel, sirenTarget, dt * 1.4f);
        if (sirenSource != null)
        {
            sirenSource.volume = sirenLevel;
            if (sirenLevel > 0.004f && !sirenSource.isPlaying) sirenSource.Play();
            else if (sirenLevel <= 0.004f && sirenSource.isPlaying) sirenSource.Stop();
        }

        // Horn: held with the HORN button while driving.
        bool hornOn = inCar && MobileTouchInput.Horn && GameFlow.GameplayInput;
        if (hornOn && hornSource != null && !hornSource.isPlaying) hornSource.Play();
        float hornTarget = hornOn ? fx * 0.30f : 0f;
        hornLevel = Mathf.MoveTowards(hornLevel, hornTarget, dt * 10f);
        if (hornSource != null)
        {
            hornSource.volume = hornLevel;
            if (hornLevel <= 0.004f && hornSource.isPlaying) hornSource.Stop();
        }

        // Rain loop.
        int weather = WorldAtmosphere.Instance != null ? WorldAtmosphere.Instance.Weather : 0;
        float rainTarget = playing && weather == 2 ? fx * 0.34f : 0f;
        rainLevel = Mathf.MoveTowards(rainLevel, rainTarget, dt * 0.8f);
        if (rainSource != null)
        {
            rainSource.volume = rainLevel;
            if (rainLevel > 0.004f && !rainSource.isPlaying) rainSource.Play();
            else if (rainLevel <= 0.004f && rainSource.isPlaying) rainSource.Stop();
        }

        // M cycles the station while in a car.
        var kb = Keyboard.current;
        if (inCar && kb != null && kb.mKey.wasPressedThisFrame && GameFlow.GameplayInput && !ShopMenuUI.IsOpen) NextStation();
    }

    // ---------------------------------------------------------------- clip generation

    private void BuildClips()
    {
        stations = new AudioClip[] { SynthTrack("NeonFM", 112f, 8, 1), SynthTrack("Wave105", 100f, 8, 2) };
        menuTheme = SynthTrack("MenuTheme", 86f, 4, 3);

        engineClip = BuildEngine();
        sirenClip = BuildSiren();
        rainClip = BuildRain();
        gunClip = BuildGun(false);
        gunHeavyClip = BuildGun(true);
        pickupClip = BuildPickup();
        missionWinClip = BuildJingle(true);
        missionFailClip = BuildJingle(false);
        clickClip = BuildClick();
        thunderClip = BuildThunder();
        splashClip = BuildSplash();
        hornClip = BuildHorn();
    }

    private static AudioClip BuildHorn()
    {
        int rate = FxRate;
        float dur = 0.5f;
        int n = Mathf.RoundToInt(rate * dur);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((dur - t) * 20f);
            float s = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 392f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 494f * t) * 0.5f;
            data[i] = s * env * 0.35f;
        }
        return Make("Horn", data, rate);
    }

    private static AudioClip Make(string name, float[] data, int rate)
    {
        var clip = AudioClip.Create(name, data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static float Tanh(float x) { return (float)System.Math.Tanh(x); }

    private static float Osc(int wave, float phase)
    {
        phase -= Mathf.Floor(phase);
        switch (wave)
        {
            case 0: return Mathf.Sin(phase * 6.2831853f);
            case 1: return phase < 0.5f ? 1f : -1f;
            case 2: return 2f * phase - 1f;
            default: return 4f * Mathf.Abs(phase - 0.5f) - 1f;
        }
    }

    private static void Note(float[] buf, int sr, float start, float dur, float f0, float f1, float amp, int wave, float attack, float release, float decayPow)
    {
        int s0 = (int)(start * sr);
        int n = (int)(dur * sr);
        if (s0 < 0) s0 = 0;
        if (s0 >= buf.Length || n <= 0) return;
        if (s0 + n > buf.Length) n = buf.Length - s0;
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sr;
            float k = (float)i / n;
            float f = f0 + (f1 - f0) * k;
            phase += f / sr;
            float env = 1f;
            if (t < attack) env = t / Mathf.Max(attack, 0.0001f);
            else env *= Mathf.Pow(1f - k, decayPow);
            float r = dur - t;
            if (r < release) env *= r / Mathf.Max(release, 0.0001f);
            buf[s0 + i] += Osc(wave, phase) * amp * env;
        }
    }

    private static void Noise(float[] buf, int sr, float start, float dur, float amp, float decayPow, bool highPass, System.Random rng)
    {
        int s0 = (int)(start * sr);
        int n = (int)(dur * sr);
        if (s0 < 0) s0 = 0;
        if (s0 >= buf.Length || n <= 0) return;
        if (s0 + n > buf.Length) n = buf.Length - s0;
        float lp = 0f, prevRaw = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = (float)i / n;
            float env = Mathf.Pow(1f - k, decayPow);
            float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
            float v;
            if (highPass) { v = (raw - prevRaw) * 0.5f; prevRaw = raw; }
            else { lp += (raw - lp) * 0.22f; v = lp * 1.6f; }
            buf[s0 + i] += v * env * amp;
        }
    }

    /// <summary>Writes one synthesized track: drums, bass, pad chord and arpeggio on a 16th-note grid.</summary>
    private static AudioClip SynthTrack(string name, float bpm, int bars, int style)
    {
        int sr = MusicRate;
        float step = 60f / bpm / 4f;
        float barLen = step * 16f;
        float total = barLen * bars;
        int len = Mathf.CeilToInt(total * sr);
        var buf = new float[len + 1];
        var rng = new System.Random(1337 + style * 17);

        // Chord roots (bass octave) and chord tones for a 4-bar loop.
        float[][] bassRoots;
        float[][] chords;
        if (style == 3)
        {
            bassRoots = new[] { new[] { 65.41f, 65.41f, 65.41f, 65.41f }, new[] { 49.0f, 49.0f, 49.0f, 49.0f }, new[] { 55.0f, 55.0f, 55.0f, 55.0f }, new[] { 43.65f, 43.65f, 43.65f, 43.65f } };
            chords = new[]
            {
                new[] { 261.63f, 329.63f, 392.0f, 493.88f }, new[] { 196.0f, 246.94f, 293.66f, 392.0f },
                new[] { 220.0f, 261.63f, 329.63f, 440.0f }, new[] { 174.61f, 220.0f, 261.63f, 349.23f }
            };
        }
        else if (style == 2)
        {
            bassRoots = new[] { new[] { 55.0f, 55.0f, 55.0f, 41.2f }, new[] { 43.65f, 43.65f, 43.65f, 32.7f }, new[] { 65.41f, 65.41f, 65.41f, 49.0f }, new[] { 61.74f, 61.74f, 61.74f, 46.25f } };
            chords = new[]
            {
                new[] { 220.0f, 261.63f, 329.63f, 392.0f }, new[] { 174.61f, 220.0f, 261.63f, 349.23f },
                new[] { 261.63f, 329.63f, 392.0f, 440.0f }, new[] { 246.94f, 293.66f, 369.99f, 493.88f }
            };
        }
        else
        {
            bassRoots = new[] { new[] { 55.0f, 55.0f, 82.41f, 55.0f }, new[] { 43.65f, 43.65f, 65.41f, 43.65f }, new[] { 65.41f, 65.41f, 98.0f, 65.41f }, new[] { 49.0f, 49.0f, 73.42f, 49.0f } };
            chords = new[]
            {
                new[] { 220.0f, 261.63f, 329.63f, 440.0f }, new[] { 174.61f, 220.0f, 261.63f, 349.23f },
                new[] { 261.63f, 329.63f, 392.0f, 523.25f }, new[] { 196.0f, 246.94f, 293.66f, 392.0f }
            };
        }

        for (int bar = 0; bar < bars; bar++)
        {
            int ci = bar % 4;
            float barT = bar * barLen;
            float[] root = bassRoots[ci];
            float[] chord = chords[ci];

            // Pad chord: three detuned saws, soft attack, long release. Changes every half bar on style 3.
            int slices = style == 3 ? 1 : 2;
            for (int sl = 0; sl < slices; sl++)
            {
                float t0 = barT + sl * barLen / slices;
                float dur = barLen / slices;
                float amp = style == 3 ? 0.085f : 0.06f;
                foreach (float f in chord)
                {
                    Note(buf, sr, t0, dur * 0.98f, f * 0.995f, f * 0.995f, amp, 2, 0.35f, 0.45f, 0.25f);
                    Note(buf, sr, t0, dur * 0.98f, f * 1.004f, f * 1.004f, amp, 2, 0.4f, 0.5f, 0.25f);
                }
            }

            // Drums.
            if (style != 3)
            {
                for (int s = 0; s < 16; s++)
                {
                    float t = barT + s * step;
                    if (s % 4 == 0) Note(buf, sr, t, 0.24f, 140f, 42f, 0.85f, 0, 0.002f, 0.05f, 0.55f);
                    if (style == 1 && s == 10) Note(buf, sr, t, 0.2f, 130f, 45f, 0.55f, 0, 0.002f, 0.04f, 0.6f);
                    if (s == 4 || s == 12) { Noise(buf, sr, t, 0.19f, 0.5f, 1.6f, true, rng); Note(buf, sr, t, 0.11f, 190f, 150f, 0.28f, 0, 0.001f, 0.03f, 0.8f); }
                    if (s % 2 == 0) Noise(buf, sr, t, 0.045f, s % 4 == 2 ? 0.26f : 0.15f, 2.6f, true, rng);
                    else if (style == 1) Noise(buf, sr, t, 0.03f, 0.075f, 3f, true, rng);
                }
            }
            else
            {
                // Soft pulse on the menu theme.
                for (int s = 0; s < 16; s += 8)
                    Note(buf, sr, barT + s * step, 0.3f, 100f, 44f, 0.4f, 0, 0.004f, 0.08f, 0.6f);
            }

            // Bass: driving 8ths (16ths with an octave pop on the radio stations).
            for (int s = 0; s < 16; s++)
            {
                bool play = style == 3 ? (s % 4 == 0) : (style == 1 ? (s % 2 == 0 || s == 7 || s == 15) : (s % 4 == 0 || s == 3 || s == 10));
                if (!play) continue;
                float f = root[s % 4];
                float dur = style == 3 ? step * 3.6f : step * (s % 2 == 0 ? 1.7f : 0.9f);
                Note(buf, sr, barT + s * step, dur, f, f, style == 3 ? 0.30f : 0.34f, 2, 0.004f, 0.04f, 1.3f);
                Note(buf, sr, barT + s * step, dur, f, f, style == 3 ? 0.16f : 0.20f, 0, 0.004f, 0.04f, 1.0f);
            }

            // Arpeggio: 16th notes across the chord tones with an accent contour.
            int[] order = { 0, 1, 2, 3, 2, 1, 0, 2, 1, 3, 2, 0, 3, 2, 1, 2 };
            for (int s = 0; s < 16; s++)
            {
                if (style == 2 && s % 2 == 1 && bar % 2 == 0) continue;
                if (style == 3 && s % 4 != 0 && s % 4 != 2) continue;
                float f = chord[order[s]] * (s % 8 >= 6 ? 2f : 1f);
                float amp = (s % 4 == 0 ? 0.14f : 0.10f) * (style == 3 ? 0.85f : 1f);
                int wave = style == 1 ? 3 : 0;
                Note(buf, sr, barT + s * step, step * 1.6f, f, f, amp, wave, 0.004f, 0.02f, 1.9f);
                // Echo a 16th later, quieter.
                Note(buf, sr, barT + (s + 2) * step, step * 1.4f, f, f, amp * 0.35f, wave, 0.004f, 0.02f, 2.2f);
            }

            // Lead melody on the menu theme.
            if (style == 3)
            {
                float[] mel = { 329.63f, -1f, 392f, -1f, 440f, 493.88f, 440f, -1f, 349.23f, -1f, 392f, -1f, 440f, -1f, 392f, -1f };
                for (int s = 0; s < 16; s++)
                {
                    if (bar % 2 == 1) continue;
                    if (mel[s] < 0f) continue;
                    Note(buf, sr, barT + s * step, step * 1.9f, mel[s], mel[s], 0.13f, 0, 0.03f, 0.15f, 0.9f);
                }
            }
        }

        // Normalize and soft-clip; fade the very end so the loop point never clicks.
        float peak = 0.001f;
        for (int i = 0; i < len; i++) peak = Mathf.Max(peak, Mathf.Abs(buf[i]));
        float gain = 0.86f / peak;
        int fade = Mathf.Min(len / 8, sr / 30);
        for (int i = 0; i < len; i++)
        {
            float v = buf[i] * gain;
            if (i < fade) v *= i / (float)fade;
            if (i > len - fade) v *= (len - i) / (float)fade;
            buf[i] = Tanh(v * 1.15f) * 0.9f;
        }
        return Make(name, buf, sr);
    }

    private static AudioClip BuildEngine()
    {
        int sr = FxRate, len = sr; // 1.0 s loop, whole-number frequencies keep the loop seamless
        var buf = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float v = 0.42f * Mathf.Sin(2f * Mathf.PI * 50f * t)
                    + 0.26f * Mathf.Sin(2f * Mathf.PI * 100f * t + 0.4f)
                    + 0.16f * Mathf.Sin(2f * Mathf.PI * 150f * t)
                    + 0.10f * Mathf.Sin(2f * Mathf.PI * 200f * t + 1.1f)
                    + 0.08f * Mathf.Sin(2f * Mathf.PI * 25f * t) * Mathf.Sin(2f * Mathf.PI * 12f * t);
            buf[i] = Tanh(v * 1.4f) * 0.8f;
        }
        return Make("EngineLoop", buf, sr);
    }

    private static AudioClip BuildSiren()
    {
        int sr = FxRate;
        float dur = 1.6f;
        int len = Mathf.RoundToInt(sr * dur);
        var buf = new float[len];
        float phase = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)sr;
            float f = 960f + 360f * Mathf.Sin(2f * Mathf.PI * t / dur);
            phase += f / sr;
            float v = Osc(0, phase) * 0.72f + Osc(2, phase * 0.5f) * 0.16f;
            buf[i] = Tanh(v * 1.2f) * 0.62f;
        }
        return Make("SirenLoop", buf, sr);
    }

    private static AudioClip BuildRain()
    {
        int sr = FxRate, len = sr * 2;
        var buf = new float[len];
        var rng = new System.Random(4242);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < len; i++)
        {
            float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp += (raw - lp) * 0.34f;
            lp2 += (lp - lp2) * 0.05f;
            float v = (lp - lp2) * 0.5f + (raw - lp) * 0.12f;
            float fade = Mathf.Min(1f, Mathf.Min(i, len - 1 - i) / 600f);
            buf[i] = v * fade * 0.7f;
        }
        return Make("RainLoop", buf, sr);
    }

    private static AudioClip BuildGun(bool heavy)
    {
        int sr = FxRate;
        float dur = heavy ? 0.5f : 0.34f;
        var buf = new float[(int)(sr * dur)];
        var rng = new System.Random(heavy ? 77 : 55);
        Noise(buf, sr, 0f, dur * 0.75f, heavy ? 0.95f : 0.8f, 2.6f, false, rng);
        Noise(buf, sr, 0f, dur * 0.35f, heavy ? 0.7f : 0.55f, 3.5f, true, rng);
        Note(buf, sr, 0f, heavy ? 0.3f : 0.2f, heavy ? 120f : 160f, heavy ? 38f : 52f, 0.95f, 0, 0.001f, 0.04f, 0.8f);
        for (int i = 0; i < buf.Length; i++) buf[i] = Tanh(buf[i] * 1.5f) * 0.85f;
        return Make(heavy ? "Shotgun" : "Gunshot", buf, sr);
    }

    private static AudioClip BuildPickup()
    {
        int sr = FxRate;
        var buf = new float[(int)(sr * 0.42f)];
        Note(buf, sr, 0.0f, 0.11f, 659.25f, 659.25f, 0.5f, 0, 0.004f, 0.03f, 1.2f);
        Note(buf, sr, 0.09f, 0.14f, 987.77f, 987.77f, 0.5f, 0, 0.004f, 0.04f, 1.2f);
        Note(buf, sr, 0.18f, 0.2f, 1318.5f, 1318.5f, 0.42f, 0, 0.004f, 0.08f, 1.4f);
        return Make("Pickup", buf, sr);
    }

    private static AudioClip BuildJingle(bool win)
    {
        int sr = FxRate;
        var buf = new float[(int)(sr * (win ? 1.1f : 0.7f))];
        if (win)
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.12f;
                Note(buf, sr, t, 0.5f, notes[i], notes[i], 0.32f, 0, 0.006f, 0.1f, 1.3f);
                Note(buf, sr, t, 0.5f, notes[i] * 2f, notes[i] * 2f, 0.10f, 0, 0.006f, 0.1f, 1.8f);
            }
            Note(buf, sr, 0.6f, 0.45f, 1046.5f, 1046.5f, 0.22f, 3, 0.01f, 0.2f, 1f);
        }
        else
        {
            Note(buf, sr, 0.0f, 0.24f, 392f, 370f, 0.34f, 2, 0.01f, 0.06f, 0.8f);
            Note(buf, sr, 0.22f, 0.42f, 293.66f, 246.94f, 0.34f, 2, 0.01f, 0.2f, 1.1f);
        }
        return Make(win ? "MissionWin" : "MissionFail", buf, sr);
    }

    private static AudioClip BuildClick()
    {
        int sr = FxRate;
        var buf = new float[(int)(sr * 0.06f)];
        Note(buf, sr, 0f, 0.055f, 1250f, 900f, 0.5f, 0, 0.001f, 0.02f, 1.6f);
        Noise(buf, sr, 0f, 0.02f, 0.2f, 3f, true, new System.Random(3));
        return Make("UiClick", buf, sr);
    }

    private static AudioClip BuildThunder()
    {
        int sr = FxRate;
        int len = (int)(sr * 2.4f);
        var buf = new float[len];
        var rng = new System.Random(909);
        Noise(buf, sr, 0f, 0.3f, 0.8f, 2f, true, rng);
        Noise(buf, sr, 0.05f, 2.2f, 0.9f, 1.4f, false, rng);
        Noise(buf, sr, 0.5f, 1.6f, 0.5f, 1.8f, false, rng);
        for (int i = 0; i < len; i++) buf[i] = Tanh(buf[i] * 1.3f) * 0.85f;
        return Make("Thunder", buf, sr);
    }

    private static AudioClip BuildSplash()
    {
        int sr = FxRate;
        var buf = new float[(int)(sr * 0.45f)];
        var rng = new System.Random(1212);
        Noise(buf, sr, 0f, 0.4f, 0.7f, 2.2f, false, rng);
        Noise(buf, sr, 0f, 0.18f, 0.5f, 3f, true, rng);
        return Make("Splash", buf, sr);
    }
}
