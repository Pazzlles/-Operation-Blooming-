using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

internal static class ApprovedLabReviewCapture
{
    [MenuItem("Tools/Operation Blooming/Capture approved lab review")]
    private static void Capture()
    {
        if (SceneManager.GetActiveScene().name != "Laboratory_ApprovedProps_Review")
            throw new InvalidOperationException("Open Laboratory_ApprovedProps_Review first.");
        Camera source = Camera.main;
        if (source == null)
            throw new InvalidOperationException("The review scene has no Main Camera.");

        string output = Path.Combine(Application.dataPath, "..", "ApprovedLabCaptures");
        Directory.CreateDirectory(output);
        var holder = new GameObject("Temporary approval camera") { hideFlags = HideFlags.HideAndDontSave };
        Camera camera = holder.AddComponent<Camera>();
        camera.CopyFrom(source);
        camera.enabled = false;
        camera.stereoTargetEye = StereoTargetEyeMask.None;
        var sourceUrp = source.GetUniversalAdditionalCameraData();
        var captureUrp = camera.GetUniversalAdditionalCameraData();
        captureUrp.allowXRRendering = false;
        captureUrp.renderPostProcessing = sourceUrp.renderPostProcessing;
        captureUrp.volumeLayerMask = sourceUrp.volumeLayerMask;
        captureUrp.volumeTrigger = camera.transform;
        var previous = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(1440, 1000, 24, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB);
        var pixels = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        try
        {
            WriteView("01_Main_Table", new Vector3(-.25f, 1.60f, -1.34f), new Vector3(.03f, 1.46f, 2.15f), 55f);
            WriteView("02_Front_Table", new Vector3(.96f, 1.60f, -1.68f), new Vector3(.55f, 1.14f, -3.36f), 52f);
            WriteView("03_Monitor_Wall", new Vector3(.35f, 1.60f, .25f), new Vector3(0, 2.39f, 4.07f), 45f);
            WriteView("04_Service_Wall", new Vector3(1f, 1.60f, -1.52f), new Vector3(-.28f, 2.55f, -5.7f), 60f);
            Debug.Log($"Approval PNGs saved to {Path.GetFullPath(output)}");
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(pixels);
            UnityEngine.Object.DestroyImmediate(holder);
        }

        void WriteView(string name, Vector3 eye, Vector3 target, float fieldOfView)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
            camera.orthographic = false;
            camera.fieldOfView = fieldOfView;
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
                throw new InvalidOperationException("The current render pipeline does not support camera requests.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = rt;
            pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            pixels.Apply(false);
            File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
        }
    }
}
