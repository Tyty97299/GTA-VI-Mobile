using UnityEngine;

/// <summary>
/// One traffic light head. Cycles red / amber / green from the TrafficSignalNetwork phase that
/// belongs to its junction and travel axis (0 = east-west, 1 = north-south). No allocation:
/// lamp colours are written through one shared MaterialPropertyBlock.
/// </summary>
[DisallowMultipleComponent]
public class TrafficSignal : MonoBehaviour
{
    public int junction;
    [Tooltip("Travel axis this head serves: 0 = east-west, 1 = north-south.")]
    public int axis;
    public Renderer redLamp;
    public Renderer amberLamp;
    public Renderer greenLamp;

    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private void Update()
    {
        int phase = TrafficSignals.Phase(junction, axis);
        SetLamp(redLamp, new Color(1f, 0.12f, 0.08f), phase == 2);
        SetLamp(amberLamp, new Color(1f, 0.62f, 0.10f), phase == 1);
        SetLamp(greenLamp, new Color(0.12f, 1f, 0.45f), phase == 0);
    }

    private void SetLamp(Renderer lamp, Color color, bool lit)
    {
        if (lamp == null) return;
        if (block == null) block = new MaterialPropertyBlock();
        Color baseColor = lit ? color : color * 0.14f;
        baseColor.a = 1f;
        Color emission = lit ? color * 4.2f : color * 0.02f;
        emission.a = 1f;
        block.SetColor(BaseColorId, baseColor);
        block.SetColor(EmissionColorId, emission);
        lamp.SetPropertyBlock(block);
    }
}

/// <summary>Holds every signalised junction of the city. Built by ViceCityBuilder into the scene.</summary>
[DisallowMultipleComponent]
public class TrafficSignalNetwork : MonoBehaviour
{
    [System.Serializable]
    public struct JunctionDef
    {
        public float x;
        public float z;
        public float halfX;
        public float halfZ;
        [Tooltip("0 = four-way, 1 = ring runs north-south (side street east-west), 2 = ring runs east-west (side street north-south).")]
        public int kind;
    }

    public JunctionDef[] junctions = new JunctionDef[0];
    public static TrafficSignalNetwork Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}

/// <summary>Signal phases and the "must I stop at a red light?" query used by traffic cars.</summary>
public static class TrafficSignals
{
    public const float Green4 = 8f, Amber4 = 1.6f, AllRed4 = 0.6f;
    public const float MainGreenT = 10f, MainAmberT = 1.6f, SideGreenT = 4f, SideAmberT = 1.4f;
    public const float Stagger = 3.7f;

    /// <summary>0 = green, 1 = amber, 2 = red for the given junction index and travel axis.</summary>
    public static int Phase(int junction, int axis)
    {
        TrafficSignalNetwork net = TrafficSignalNetwork.Instance;
        if (net == null || net.junctions == null || junction < 0 || junction >= net.junctions.Length) return 0;
        TrafficSignalNetwork.JunctionDef d = net.junctions[junction];
        if (d.kind == 0)
        {
            float t = Mathf.Repeat(Time.time + junction * Stagger, 2f * (Green4 + Amber4 + AllRed4));
            if (t < Green4) return axis == 1 ? 0 : 2;
            if (t < Green4 + Amber4) return axis == 1 ? 1 : 2;
            if (t < Green4 + Amber4 + AllRed4) return 2;
            float u = t - (Green4 + Amber4 + AllRed4);
            if (u < Green4) return axis == 0 ? 0 : 2;
            if (u < Green4 + Amber4) return axis == 0 ? 1 : 2;
            return 2;
        }
        bool mainNS = d.kind == 1;
        int mainAxis = mainNS ? 1 : 0;
        float ta = Mathf.Repeat(Time.time + junction * Stagger, MainGreenT + MainAmberT + SideGreenT + SideAmberT);
        if (ta < MainGreenT) return axis == mainAxis ? 0 : 2;
        if (ta < MainGreenT + MainAmberT) return axis == mainAxis ? 1 : 2;
        if (ta < MainGreenT + MainAmberT + SideGreenT) return axis == mainAxis ? 2 : 0;
        return axis == mainAxis ? 2 : 1;
    }

    /// <summary>
    /// True when the car at pos, heading fwd at the given speed, must stop before the signalised
    /// junction ahead. distance is the gap to the stop line (box edge) in metres.
    /// </summary>
    public static bool StopAhead(Vector3 pos, Vector3 fwd, float speed, out float distance)
    {
        distance = 0f;
        TrafficSignalNetwork net = TrafficSignalNetwork.Instance;
        if (net == null || net.junctions == null) return false;
        bool alongX = Mathf.Abs(fwd.x) > Mathf.Abs(fwd.z);
        int axis = alongX ? 0 : 1;
        float dir = alongX ? Mathf.Sign(fwd.x) : Mathf.Sign(fwd.z);
        if (Mathf.Abs(dir) < 0.5f) return false;
        float travel = alongX ? Mathf.Abs(fwd.x) : Mathf.Abs(fwd.z);
        if (travel < 0.6f) return false;

        bool found = false;
        for (int i = 0; i < net.junctions.Length; i++)
        {
            TrafficSignalNetwork.JunctionDef j = net.junctions[i];
            float lateral = alongX ? Mathf.Abs(pos.z - j.z) : Mathf.Abs(pos.x - j.x);
            float halfLateral = alongX ? j.halfZ : j.halfX;
            if (lateral > halfLateral + 1.5f) continue;
            float center = alongX ? j.x : j.z;
            float halfAlong = alongX ? j.halfX : j.halfZ;
            float d = dir > 0f ? (center - halfAlong) - (alongX ? pos.x : pos.z)
                               : (alongX ? pos.x : pos.z) - (center + halfAlong);
            if (d < 0.15f || d > 26f) continue;
            int phase = Phase(i, axis);
            if (phase == 0) continue;
            if (phase == 1 && d < speed * 1.25f + 1.2f) continue;   // amber and too close to stop safely
            if (!found || d < distance)
            {
                distance = d;
                found = true;
            }
        }
        return found;
    }
}
