using UnityEngine;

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
