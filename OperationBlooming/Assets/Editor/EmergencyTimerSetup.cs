using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EmergencyTimerSetup
{
    public static void Revise()
    {
        const string path = "Assets/Prefabs/EmergencyTimerDisplay.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            foreach (string name in new[] { "Brand", "Footer" })
            {
                var child = root.transform.Find(name);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            var timer = root.GetComponent<EmergencyCountdown>();
            var title = root.transform.Find("Protocol").GetComponent<TMP_Text>();
            title.text = "BIOHAZARD ALERT";
            Layout(title, .05f, .78f, .95f, .91f, 62);
            title.fontStyle = FontStyles.Bold;
            Layout(timer.timeLabel, .035f, .22f, .965f, .78f, 280);
            timer.timeLabel.characterSpacing = 0;
            timer.timeLabel.color = Color.white;
            timer.timeLabel.text = "00:30";
            Layout(timer.statusLabel, .05f, .12f, .95f, .25f, 48);
            timer.statusLabel.text = "TIME REMAINING";
            var track = root.transform.Find("Progress track").GetComponent<RectTransform>();
            track.anchorMin = new Vector2(.06f, .065f);
            track.anchorMax = new Vector2(.94f, .095f);
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Laboratory_ApprovedProps_Review.unity");
        var display = Object.FindFirstObjectByType<EmergencyCountdown>();
        PrefabUtility.RecordPrefabInstancePropertyModifications(display.transform.parent);
        EditorSceneManager.SaveScene(scene);
        CaptureViews("ready");
    }

    private static void Layout(TMP_Text label, float left, float bottom, float right, float top, float size)
    {
        label.rectTransform.anchorMin = new Vector2(left, bottom);
        label.rectTransform.anchorMax = new Vector2(right, top);
        label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
        label.fontSize = size;
        label.extraPadding = true;
    }

    public static void CaptureViews(string state)
    {
        var timer = Object.FindFirstObjectByType<EmergencyCountdown>();
        Canvas.ForceUpdateCanvases();
        foreach (var label in timer.GetComponentsInChildren<TMP_Text>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing) throw new Exception("Text overflow: " + label.name);
        }
        Vector3 target = timer.transform.position;
        Capture(state + "_near", target + new Vector3(0, 0, -3.2f), target, 50);
        Capture(state + "_table", new Vector3(0, 1.65f, .1f), target, 60);
        Capture(state + "_far", new Vector3(0, 1.65f, -3.5f), target, 60);
        Capture(state + "_angle", new Vector3(2.5f, 1.65f, -.7f), target, 60);
    }

    private static void Capture(string name, Vector3 eye, Vector3 target, float fov)
    {
        string output = Environment.GetEnvironmentVariable("BLOOMING_TIMER_OUTPUT") ?? Path.GetFullPath("TimerCaptures");
        Directory.CreateDirectory(output);
        var holder = new GameObject("Timer validation camera");
        var camera = holder.AddComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.enabled = false;
        camera.stereoTargetEye = StereoTargetEyeMask.None;
        camera.GetUniversalAdditionalCameraData().allowXRRendering = false;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        camera.transform.position = eye;
        camera.transform.LookAt(target);
        camera.fieldOfView = fov;
        var texture = RenderTexture.GetTemporary(1280, 800, 24, RenderTextureFormat.ARGB32);
        var old = RenderTexture.active;
        var pixels = new Texture2D(1280, 800, TextureFormat.RGB24, false);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = texture });
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(texture);
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(holder);
        }
    }
}
