using UnityEngine;

/// <summary>
/// v0.3.3: keeps the realtime reflection probes on the Ocean Drive / boulevard in step with the
/// day-night sky. Each probe renders one face per frame (time-sliced) so the cost stays small,
/// and only one probe refreshes at a time.
/// </summary>
[DisallowMultipleComponent]
public class ReflectionProbeRefresher : MonoBehaviour
{
    [Tooltip("Seconds before the first render after scene load.")]
    public float startDelay = 1.0f;
    [Tooltip("Seconds between two probe refreshes while playing.")]
    public float refreshInterval = 12f;
    [Tooltip("Hour change that forces a refresh of all probes.")]
    public float hourStep = 0.6f;

    private ReflectionProbe[] probes;
    private int nextProbe;
    private float timer;
    private float lastHour = -99f;
    private bool started;

    private void Start()
    {
        probes = GetComponentsInChildren<ReflectionProbe>(true);
        timer = startDelay;
    }

    private void Update()
    {
        if (probes == null || probes.Length == 0) return;
        timer -= Time.unscaledDeltaTime;
        if (timer > 0f) return;

        WorldAtmosphere atmo = WorldAtmosphere.Instance;
        if (atmo != null)
        {
            float h = atmo.TimeOfDay;
            float d = Mathf.Abs(h - lastHour);
            if (d > 12f) d = 24f - d;
            if (d > hourStep)
            {
                lastHour = h;
                for (int i = 0; i < probes.Length; i++) if (probes[i] != null) probes[i].RenderProbe();
                timer = refreshInterval;
                return;
            }
        }

        ReflectionProbe p = probes[nextProbe % probes.Length];
        nextProbe++;
        if (p != null) p.RenderProbe();
        timer = refreshInterval;
        started = true;
    }
}
