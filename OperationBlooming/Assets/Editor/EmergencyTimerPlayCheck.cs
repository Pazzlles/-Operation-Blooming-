using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class EmergencyTimerPlayCheck
{
    private const string SessionKey = "EmergencyTimerPlayCheck";
    private static EmergencyCountdown timer;
    private static bool sawHurry;
    private static bool sawAlmostOut;
    private static float hurryFirst = -1f;
    private static float hurryLast;
    private static float almostOutFirst = -1f;
    private static float almostOutLast;
    private static bool sawFade;
    private static bool sawBlur;
    private static bool sawAudioFade;
    private static AudioSource siren;
    private static AudioSource ticking;
    private static GameObject leftController;
    private static GameObject rightController;
    private static float resultVisibleAt = -1f;
    private static double started;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Laboratory_ApprovedProps_Review.unity");
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void ResumeCheck()
    {
        if (SessionState.GetBool(SessionKey, false))
            EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
            return;

        try
        {
            if (timer == null)
            {
                timer = UnityEngine.Object.FindFirstObjectByType<EmergencyCountdown>();
                if (timer == null || timer.durationSeconds != 90f || timer.timeLabel.text != "01:30")
                    throw new Exception("Scene countdown did not start at 01:30.");
                if (Camera.main == null)
                    throw new Exception("No tagged player camera for the HUD.");
                started = EditorApplication.timeSinceStartup;
                siren = UnityEngine.Object.FindFirstObjectByType<SirenSound>().audioSource;
                ticking = UnityEngine.Object.FindFirstObjectByType<ClockTick>().audioSource;
                var rig = UnityEngine.Object.FindFirstObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>();
                leftController = rig.leftController;
                rightController = rig.rightController;
                if (!leftController || !rightController) throw new Exception("Missing controllers");
                Time.timeScale = 6f;
            }

            if (timer.HasFinished && siren.volume is > .05f and < .95f && ticking.volume is > 0f and < .5f)
                sawAudioFade = true;
            var blur = Camera.main.transform.Find("Result blur");
            if (blur != null && blur.GetComponent<UnityEngine.UI.RawImage>().color.a >= 1f)
                sawBlur = true;
            var hud = Camera.main.transform.Find("Emergency Player HUD");
            var message = hud == null ? null : hud.GetComponentInChildren<TMP_Text>();
            if (message != null && hud.gameObject.activeInHierarchy)
            {
                if (message.text == "HURRY UP")
                {
                    if (hurryFirst < 0f) hurryFirst = timer.RemainingSeconds;
                    hurryLast = timer.RemainingSeconds;
                    if (!sawHurry) CaptureHud("hurry", message);
                    sawHurry = message.color.b > .9f && message.color.r < .6f && hud.localPosition.y > 0 && message.fontSize == 102f;
                }
                else if (message.text == "TIME IS ALMOST UP")
                {
                    if (almostOutFirst < 0f) almostOutFirst = timer.RemainingSeconds;
                    almostOutLast = timer.RemainingSeconds;
                    if (!sawAlmostOut) CaptureHud("almost-out", message);
                    sawAlmostOut = message.color.g > .7f && message.color.b < .45f && hud.localPosition.y > 0 && message.fontSize == 102f;
                }
                else if (message.text == "MISSION FAILED")
                {
                    var caption = hud.Find("Result caption").GetComponent<TMP_Text>();
                    if (!timer.HasFinished || hud.localPosition.y != 0f || message.color.r < .95f ||
                        message.color.g >= .35f || message.color.b >= .35f || caption.color != message.color ||
                        caption.text != "Time has run out" || !caption.gameObject.activeSelf ||
                        message.fontSize != 168f || caption.fontSize != 92f)
                        throw new Exception("Wrong result timing, layout or color.");
                    if (resultVisibleAt < 0f)
                    {
                        resultVisibleAt = Time.unscaledTime;
                    }
                    float alpha = hud.GetComponent<CanvasGroup>().alpha;
                    if (alpha is > 0f and < .95f)
                        sawFade = true;
                }
            }

            if (timer.HasFinished && resultVisibleAt >= 0f && Time.unscaledTime - resultVisibleAt > 6.2f)
            {
                if (!sawHurry || !sawAlmostOut || !sawFade || !sawBlur || !hud.gameObject.activeSelf ||
                    timer.timeLabel.text != "00:00" || timer.RemainingSeconds != 0f || Time.timeScale != 0f)
                    throw new Exception("Warning colors, fade, final zero or paused result failed.");
                if (!sawAudioFade || siren.isPlaying || ticking.isPlaying || siren.volume != 0 || ticking.volume != 0)
                    throw new Exception("Timer audio failed to fade and stop.");
                if (leftController.activeInHierarchy || rightController.activeInHierarchy)
                    throw new Exception("Controller visuals still active.");
                CaptureHud("expired", message);
                CaptureHud("expired-angled-view", message, 36f);
                CheckWarningWindow("HURRY UP", hurryFirst, hurryLast, 30f);
                CheckWarningWindow("TIME IS ALMOST UP", almostOutFirst, almostOutLast, 15f);
                Debug.Log($"TIMER91_PASS: 01:30; warnings observed from {hurryFirst:F2} to {hurryLast:F2} and {almostOutFirst:F2} to {almostOutLast:F2}; blur, zero held, persistent result.");
                Finish(0);
            }
            else if (EditorApplication.timeSinceStartup - started > 65)
            {
                throw new Exception("Timer HUD check timed out.");
            }
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    private static void CheckWarningWindow(string message, float start, float end, float threshold)
    {
        // The accelerated editor check can only sample once per frame.
        if (start > threshold || start < threshold - .6f || end <= threshold - 6f ||
            end > threshold - 5.4f || start - end < 5f)
            throw new Exception($"Unexpected warning timing for {message}: {start:F2} to {end:F2}.");
    }

    internal static void CaptureHud(string state, TMP_Text message, float cameraYaw = 0f)
    {
        Canvas.ForceUpdateCanvases();
        var hud = message.GetComponentInParent<Canvas>();
        if (hud.GetComponentInChildren<UnityEngine.UI.Image>(true) != null)
            throw new Exception("The HUD still has a background panel.");
        Camera camera = Camera.main;
        var corners = new Vector3[4];
        foreach (var label in hud.GetComponentsInChildren<TMP_Text>())
        {
            label.ForceMeshUpdate();
            if (label.isTextOverflowing || label.fontSharedMaterial.GetFloat(ShaderUtilities.ID_OutlineWidth) < .37f)
                throw new Exception("HUD overflow or missing outline: " + state);
            label.rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                Vector3 viewport = camera.WorldToViewportPoint(corner);
                if (viewport.z <= 0f || viewport.x < .01f || viewport.x > .99f || viewport.y < .01f || viewport.y > .99f)
                    throw new Exception("HUD text exceeds the player viewport: " + state);
            }
        }

        CaptureView(state, cameraYaw);
    }

    internal static void CaptureView(string state, float cameraYaw = 0f)
    {
        var camera = Camera.main;
        string output = Environment.GetEnvironmentVariable("BLOOMING_TIMER_OUTPUT");
        if (string.IsNullOrEmpty(output) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            return;

        var cameraData = camera.GetUniversalAdditionalCameraData();
        bool oldXR = cameraData.allowXRRendering;
        Quaternion previousRotation = camera.transform.rotation;
        var previous = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 800, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            cameraData.allowXRRendering = false;
            camera.transform.rotation = Quaternion.AngleAxis(cameraYaw, Vector3.up) * previousRotation;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            pixels.Apply();
            Directory.CreateDirectory(output);
            File.WriteAllBytes(Path.Combine(output, state + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.transform.rotation = previousRotation;
            cameraData.allowXRRendering = oldXR;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }

    private static void Finish(int exitCode)
    {
        Time.timeScale = 1f;
        SessionState.SetBool(SessionKey, false);
        EditorApplication.Exit(exitCode);
    }
}
