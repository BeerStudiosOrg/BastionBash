using UnityEngine;

/// <summary>
/// Lightweight mobile haptic helper (no-op in Editor and desktop builds).
/// Respects a player toggle stored in PlayerPrefs so settings can disable vibration cleanly.
/// </summary>
public static class HapticsHelper {
    private const string PrefKey = "SiegeFront_HapticsEnabled";

    public static bool IsEnabled {
        get => PlayerPrefs.GetInt(PrefKey, 1) != 0;
        set {
            PlayerPrefs.SetInt(PrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static void Toggle() => IsEnabled = !IsEnabled;

    public static void LightImpact() {
        if (!IsEnabled || Application.isEditor) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        TriggerAndroidVibrate(14);
#endif
    }

    public static void MediumImpact() {
        if (!IsEnabled || Application.isEditor) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        TriggerAndroidVibrate(28);
#endif
    }

    public static void VictoryDoublePulse() {
        if (!IsEnabled || Application.isEditor) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        TriggerAndroidPattern(new long[] { 0, 28, 60, 42 });
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void TriggerAndroidVibrate(long ms) {
        try {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (vibrator == null) return;
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            int sdk = version.GetStatic<int>("SDK_INT");
            if (sdk >= 26) {
                using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, -1);
                vibrator.Call("vibrate", effect);
            } else {
                vibrator.Call("vibrate", ms);
            }
        } catch {
            // Silently ignore unsupported devices without vibrator hardware.
        }
    }

    private static void TriggerAndroidPattern(long[] pattern) {
        try {
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (vibrator == null) return;
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            int sdk = version.GetStatic<int>("SDK_INT");
            if (sdk >= 26) {
                using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                using var effect = effectClass.CallStatic<AndroidJavaObject>("createWaveform", pattern, -1);
                vibrator.Call("vibrate", effect);
            } else {
                vibrator.Call("vibrate", pattern, -1);
            }
        } catch {
        }
    }
#endif
}
