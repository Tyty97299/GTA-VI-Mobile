using UnityEngine;

/// <summary>Slow constant rotation around a local axis (the pier Ferris wheel).</summary>
[DisallowMultipleComponent]
public class WorldSpinner : MonoBehaviour
{
    public Vector3 axis = Vector3.forward;
    public float degreesPerSecond = 7f;

    private void Update()
    {
        transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
