using UnityEngine;
using UnityEditor;
using System.IO;

public class PhotoBoothTool : EditorWindow {
    private Camera captureCamera;
    private int resolution = 512;
    private string fileName = "NewTroopPortrait";

    [MenuItem("Tools/Photo Booth")]
    public static void ShowWindow() {
        GetWindow<PhotoBoothTool>("Photo Booth");
    }

    private void OnGUI() {
        GUILayout.Label("UI Portrait Generator", EditorStyles.boldLabel);

        captureCamera = (Camera)EditorGUILayout.ObjectField("Target Camera", captureCamera, typeof(Camera), true);
        resolution = EditorGUILayout.IntSlider("Resolution", resolution, 256, 1024);
        fileName = EditorGUILayout.TextField("File Name", fileName);

        if (GUILayout.Button("Take Transparent Screenshot")) {
            if (captureCamera == null) {
                Debug.LogError("[PhotoBooth] Please assign a camera.");
                return;
            }
            TakeScreenshot();
        }
    }

    private void TakeScreenshot() {
        // Force camera to clear to transparent
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.backgroundColor = new Color(0, 0, 0, 0);

        RenderTexture rt = new RenderTexture(resolution, resolution, 32, RenderTextureFormat.ARGB32);
        captureCamera.targetTexture = rt;

        Texture2D screenShot = new Texture2D(resolution, resolution, TextureFormat.ARGB32, false);

        captureCamera.Render();
        RenderTexture.active = rt;
        screenShot.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        screenShot.Apply();

        captureCamera.targetTexture = null;
        RenderTexture.active = null;
        DestroyImmediate(rt);

        byte[] bytes = screenShot.EncodeToPNG();

        string directory = Path.Combine(Application.dataPath, "_Assets/UI_Portraits");
        if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

        string fullPath = Path.Combine(directory, fileName + ".png");
        File.WriteAllBytes(fullPath, bytes);

        AssetDatabase.Refresh();
        Debug.Log($"[PhotoBooth] Successfully saved portrait to {fullPath}");
    }
}