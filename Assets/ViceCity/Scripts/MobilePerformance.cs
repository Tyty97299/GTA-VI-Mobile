using UnityEngine;

/// <summary>
/// Phone frame-rate target: 60 fps with vSync off.
/// Runs once before the first scene loads, on device builds only.
/// Desktop builds and the Editor play mode keep their own settings.
/// </summary>
public static class MobilePerformance
{
    public const int TargetFrameRate = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyOnDevice()
    {
        if (!Application.isMobilePlatform) return;

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFrameRate;
    }
}
