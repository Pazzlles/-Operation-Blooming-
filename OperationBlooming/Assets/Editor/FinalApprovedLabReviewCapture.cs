using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

internal static class FinalApprovedLabReviewCapture
{
    [MenuItem("Tools/Operation Blooming/Capture final art review")]
    private static void Capture()
    {
        if (SceneManager.GetActiveScene().name != "Laboratory_Final_Art_Review")
            throw new InvalidOperationException("Open Laboratory_Final_Art_Review first.");
        Camera source = Camera.main;
        if (source == null)
            throw new InvalidOperationException("The review scene has no Main Camera.");

        string output = Path.Combine(Application.dataPath, "..", "FinalLabCaptures");
        Directory.CreateDirectory(output);
        using (var report = new StreamWriter(Path.Combine(output, "ImportCheck.txt")))
        {
            var active = SceneManager.GetActiveScene();
            report.WriteLine($"{active.name}, Unity {Application.unityVersion}, {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            int anchors = 0, checkers = 0, missing = 0;
            foreach (GameObject root in active.GetRootGameObjects())
            {
                if (!root.activeInHierarchy) continue;
                bool first = true;
                Bounds bounds = default;
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "Monitor_03_Timer_Anchor") anchors++;
                    if (child.GetComponent<LiquidMixingChecker>() && child.gameObject.activeInHierarchy) checkers++;
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0) {
                        report.WriteLine($"MISSING SCRIPT {root.name}/{child.name}");
                        missing++;
                    }
                    var mesh = child.GetComponent<MeshFilter>();
                    if (mesh && !mesh.sharedMesh) { report.WriteLine($"MISSING MESH {child.name}"); missing++; }
                    var renderer = child.GetComponent<Renderer>();
                    if (!renderer || !renderer.enabled || !child.gameObject.activeInHierarchy) continue;
                    if (first) { bounds = renderer.bounds; first = false; }
                    else bounds.Encapsulate(renderer.bounds);
                    foreach (var m in renderer.sharedMaterials)
                    {
                        if (!m || !m.shader || !m.shader.isSupported) {
                            report.WriteLine($"MISSING MATERIAL OR SHADER {root.name}/{child.name}");
                            missing++;
                        } else if (m.HasProperty("_BaseColor")) {
                            var map = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                            report.WriteLine($"  {child.name}: {m.name}, {m.GetColor("_BaseColor")}, texture={(map ? map.name : "-")}, emission={m.IsKeywordEnabled("_EMISSION")}");
                        }
                    }
                }
                report.WriteLine($"ROOT {root.name} position={root.transform.position:F4} bounds={bounds.min:F4} .. {bounds.max:F4}");
            }
            report.WriteLine($"Timer anchors={anchors}, active recipe checkers={checkers}, missing={missing}");
            if (anchors != 1 || checkers != 1 || missing != 0) Debug.LogWarning("Check FinalLabCaptures/ImportCheck.txt");
        }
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
            WriteView("00_Overview", new Vector3(.02f, 2.52f, -4.76f), new Vector3(0, 1.45f, 1.7f), 76f);
            WriteView("05_Dome", new Vector3(3.83f,1.6f,.25f),new Vector3(4.05f,1.12f,2.06f),72f);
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
