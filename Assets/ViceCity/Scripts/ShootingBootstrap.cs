using UnityEngine;

/// <summary>
/// Creates the shooting objects after the scene loads, so the Vice City scene needs no rebuild:
/// the weapon system, the shooting HUD and a few target dummies near the player spawn point.
/// Scenes without a player are left alone.
/// </summary>
public static class ShootingBootstrap
{
    // Offsets from the player spawn point (12.3, 0.22, -88). All on the near side of the boulevard,
    // 4-7 m in front of the spawn and well clear of the parked sports car (at x 4.6, z -76).
    // v0.3.0: the four practice targets stand on the beach sand east of the spawn, so the promenade
    // (and the new MISSION BOARD beside the spawn) stays clear.
    private static readonly Vector3[] DummyOffsets =
    {
        new Vector3(10.5f, 0f, 6.0f),
        new Vector3(12.8f, 0f, 2.4f),
        new Vector3(10.0f, 0f, -1.2f),
        new Vector3(14.2f, 0f, -3.6f)
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void OnAfterSceneLoad()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player == null) return;

        if (Object.FindAnyObjectByType<WeaponSystem>() == null)
        {
            var go = new GameObject("Weapon System");
            go.AddComponent<WeaponSystem>();
        }

        // v0.3.1: the reference-style GameHUD now shows weapon, ammo and cash, so the old Shooting HUD is not created.
        // (SimpleHUD stays in the project for reference but is no longer spawned.)

        SpawnDummies(player.transform.position);
    }

    private static void SpawnDummies(Vector3 playerSpawn)
    {
        if (TargetDummy.All.Count > 0) return;

        for (int i = 0; i < DummyOffsets.Length; i++)
        {
            Vector3 p = playerSpawn + DummyOffsets[i];
            p.y = FindGroundY(p.x, playerSpawn.y, p.z);
            var go = new GameObject("Target Dummy " + (i + 1));
            go.transform.position = p;
            var dummy = go.AddComponent<TargetDummy>();
            dummy.FacePoint(playerSpawn);
        }
    }

    private static float FindGroundY(float x, float fallbackY, float z)
    {
        Vector3 origin = new Vector3(x, fallbackY + 2.5f, z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (Mathf.Abs(hit.point.y - fallbackY) < 1.5f) return hit.point.y;
        }
        return fallbackY;
    }
}
