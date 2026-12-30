using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// v0.4.0: keeps the realtime reflection probes on the Ocean Drive / boulevard in step with the
/// day-night sky, strictly time-sliced:
///  * exactly ONE probe is refreshed per refreshInterval (round robin), never all probes in one frame;
///  * each refresh uses IndividualFaces time slicing, so the 6 cube faces spread over separate frames;
///  * an hour change only resets the round-robin cursor (marks every probe due in turn) - it never
///    triggers a multi-probe frame spike.
/// </summary>
[DisallowMultipleComponent]
public class ReflectionProbeRefresher : MonoBehaviour
{
    [Tooltip("Seconds before the first render after scene load.")]
    public float startDelay = 1.0f;
    [Tooltip("Seconds between two probe refreshes while playing (one probe per interval).")]
    public float refreshInterval = 12f;
    [Tooltip("Hour change that marks every probe due again (still one probe per interval).")]
    public float hourStep = 0.6f;

    private ReflectionProbe[] probes;
    private int nextProbe;
    private float timer;
    private float lastHour = -99f;
    private bool cycling;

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
        timer = Mathf.Max(0.25f, refreshInterval);

        WorldAtmosphere atmo = WorldAtmosphere.Instance;
        if (atmo != null)
        {
            float h = atmo.TimeOfDay;
            float d = Mathf.Abs(h - lastHour);
            if (d > 12f) d = 24f - d;
            if (lastHour < -90f || d > hourStep)
            {
                // Do NOT refresh everything here: restart the round robin so each probe gets its own
                // interval slot over the next cycles (1 probe per refresh interval, always).
                lastHour = h;
                nextProbe = 0;
                cycling = true;
            }
        }

        // Skip disabled / inactive probes without ever rendering more than one in a frame.
        for (int tries = 0; tries < probes.Length; tries++)
        {
            ReflectionProbe p = probes[nextProbe % probes.Length];
            nextProbe++;
            if (p == null || !p.enabled || !p.gameObject.activeInHierarchy) continue;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            p.RenderProbe();
            break;
        }
        if (nextProbe >= probes.Length && cycling) cycling = false;
    }
}
