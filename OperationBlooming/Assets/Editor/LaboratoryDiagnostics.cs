#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace OperationBlooming.Diagnostics
{
    internal static class LaboratoryDiagnostics
    {
        private const string SceneName = "Laboratory_Art";
        private const string BaselineRevision = "FBX axis and material recovery v2";
        private const int ImageWidth = 1920;
        private const int ImageHeight = 1200;
        private const float BoundsTolerance = 0.035f;
        private const float BelowFloorTolerance = 0.045f;
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
        private static readonly string[] Furniture = { "table1_final", "table2_final", "rear_cabinet_final" };

        // Expected poses/AABBs derived from the corrected layout and imported FBX axis convention.
        // They are a comparison baseline, not measurements from Unity.
        private const string Baseline = @"LaboratoryRoom_URP|@|-0.12027,0.01118,-1.14047,0.91380,0.54828,0.67397
LaboratoryRoom_URP|Cube|-5.12270,1.47077,3.49495,5.27730,3.51077,4.38000
LaboratoryRoom_URP|Cube.001|-6.39129,0.00366,-6.27972,6.40872,3.84366,4.69031
LaboratoryRoom_URP|Cube.004|-6.40000,-0.00000,-6.29502,6.40000,3.60000,4.67502
LaboratoryRoom_URP|Plane|-6.00000,-0.00000,-6.00000,6.00000,0.00000,4.38000
LaboratoryRoom_URP|*|-6.40000,-0.00000,-6.29502,6.40872,3.84366,4.69031
ExistingBook_URP|@|-1.25977,1.23213,1.72855,0.14604,0.14604,0.14604
ExistingBook_URP|*|-1.60000,1.09375,1.71354,-0.94000,1.38016,2.19086
table1_final|@|0.95000,0.00000,-0.25000,1.00000,1.00000,1.00000
table1_final|UB_table1_Part_000|-2.89185,0.98328,0.71162,2.94125,1.10000,2.49080
table1_final|UB_table1_Part_001|-2.77940,0.29662,0.72912,2.82713,0.98698,2.44566
table1_final|UB_table1_Part_002|-2.67537,-0.00000,0.78942,2.74105,1.11460,2.42681
table1_final|UB_table1_Part_003|-1.89038,0.32662,0.87658,2.17092,0.79187,1.44437
table1_final|UB_table1_Part_004|-1.94687,0.89417,0.68544,2.22930,0.91757,1.38739
table1_final|UB_table1_Part_005|-1.41910,0.88876,0.73840,1.61959,0.92298,1.29833
table1_final|UB_table1_Part_006|-2.87465,0.88876,0.67128,2.92310,0.92298,2.51719
table1_final|UB_table1_Part_007|-2.22996,0.26821,0.85638,2.49616,0.36554,2.35099
table1_final|UB_table1_Part_008|-0.13990,0.26821,1.36471,0.42724,0.30404,1.41694
table1_final|UB_table1_Part_009|-1.70144,0.88876,0.68047,1.91383,0.92298,0.87325
table1_final|UB_table1_Part_010|-2.86510,0.26407,0.68083,2.91355,0.92634,2.50764
table1_final|*|-2.89185,-0.00000,0.67128,2.94125,1.11460,2.51719
table2_final|@|0.65000,0.00000,-1.61000,1.00000,1.00000,1.00000
table2_final|UB_table2_Part_000|-2.53803,0.00000,-4.11942,2.01411,1.64484,-2.70271
table2_final|UB_table2_Part_001|-1.85163,1.09734,-4.11949,-1.80442,1.72261,-3.86511
table2_final|UB_table2_Part_002|-1.84305,1.34023,-4.11942,-0.92448,1.40042,-3.88214
table2_final|UB_table2_Part_003|-1.84305,1.09597,-4.11942,-0.92448,1.15616,-3.88214
table2_final|UB_table2_Part_004|-0.94649,1.09734,-4.11834,-0.89928,1.72261,-3.88224
table2_final|UB_table2_Part_005|-1.85013,1.09734,-4.12036,-0.90757,1.72269,-4.07315
table2_final|UB_table2_Part_006|-2.55930,0.00000,-2.83394,-1.57228,1.03108,-2.70272
table2_final|UB_table2_Part_007|1.01346,0.99170,-2.84660,1.17134,1.03694,-2.68872
table2_final|UB_table2_Part_008|1.01346,0.00005,-2.84660,1.17134,0.04530,-2.68872
table2_final|UB_table2_Part_009|1.86722,0.00005,-2.84660,2.02510,0.04530,-2.68872
table2_final|UB_table2_Part_010|1.86722,0.99170,-2.84660,2.02510,1.03694,-2.68872
table2_final|UB_table2_Part_011|-2.55993,0.00000,-4.12428,2.01411,1.03108,-3.99305
table2_final|UB_table2_Part_012|1.86722,0.99170,-4.13694,2.02510,1.03694,-3.97906
table2_final|UB_table2_Part_013|1.86722,0.00005,-4.13694,2.02510,0.04530,-3.97906
table2_final|UB_table2_Part_014|-2.57356,0.00005,-4.13694,-2.41568,0.04530,-3.97906
table2_final|UB_table2_Part_015|-2.57356,0.99170,-4.13694,-2.41568,1.03694,-3.97906
table2_final|UB_table2_Part_016|-1.71917,0.99170,-2.84660,-1.56129,1.03694,-2.68872
table2_final|UB_table2_Part_017|-1.71917,0.00005,-2.84660,-1.56129,0.04530,-2.68872
table2_final|UB_table2_Part_018|-2.57293,0.00005,-2.84660,-2.41505,0.04530,-2.68872
table2_final|UB_table2_Part_019|-2.57293,0.99170,-2.84660,-2.41505,1.03694,-2.68872
table2_final|UB_table2_Part_020|-0.76591,0.44554,-3.27163,-0.62244,0.64554,-3.24976
table2_final|UB_table2_Part_021|-2.51595,0.12500,-3.29350,1.96753,0.96608,-2.73419
table2_final|UB_table2_Part_022|-2.57490,1.03108,-4.12458,2.02220,1.10000,-2.70299
table2_final|UB_table2_Part_023|-2.52688,0.05000,-4.08084,1.97846,1.03108,-2.74673
table2_final|UB_table2_Part_024|-1.90337,1.09734,-4.10001,-1.85616,1.57704,-3.88224
table2_final|UB_table2_Part_025|-2.52982,1.09762,-4.10001,-1.85616,1.14176,-3.88224
table2_final|UB_table2_Part_026|-2.52982,1.27675,-4.10001,-1.85616,1.32089,-3.88224
table2_final|UB_table2_Part_027|-2.52982,1.45601,-4.10001,-1.85616,1.50015,-3.88224
table2_final|UB_table2_Part_028|-2.53106,1.09734,-4.11897,-1.85623,1.57704,-4.07176
table2_final|UB_table2_Part_029|-2.52986,1.09734,-4.10001,-2.48264,1.57704,-3.88224
table2_final|UB_table2_Part_030|1.89375,1.09734,-4.10001,1.94096,1.73146,-3.88224
table2_final|UB_table2_Part_031|1.01056,1.09734,-4.10001,1.05777,1.73146,-3.88224
table2_final|UB_table2_Part_032|1.01060,1.56197,-4.10001,1.94097,1.60611,-3.88224
table2_final|UB_table2_Part_033|1.01060,1.38271,-4.10001,1.94097,1.42686,-3.88224
table2_final|UB_table2_Part_034|1.01060,1.20358,-4.10001,1.94097,1.24772,-3.88224
table2_final|UB_table2_Part_035|-2.53883,0.06100,-4.08421,1.88138,0.08900,-2.76535
table2_final|UB_table2_Part_036|-2.57570,0.06100,-4.12538,2.02300,1.07308,-2.70219
table2_final|UB_table2_Part_037|-1.91796,1.04108,-2.77685,1.36956,1.07308,-2.70252
table2_final|UB_table2_Part_038|-2.57515,0.05882,-4.12483,2.02245,1.07533,-2.70274
table2_final|*|-2.57570,0.00000,-4.13694,2.02510,1.73146,-2.68872
pot_final|@|0.88000,0.00000,0.75000,1.00000,1.00000,1.00000
pot_final|*|3.47764,-0.00000,1.56535,4.63236,1.27554,2.53465
lotus_final|@|0.88000,0.00000,0.75000,1.00000,1.00000,1.00000
lotus_final|*|3.36861,0.87491,1.28378,4.93932,2.51492,2.88190
microscope_final|@|0.95000,0.00000,-0.25000,1.00000,1.00000,1.00000
microscope_final|*|-0.84479,1.10040,2.06034,-0.45521,1.57040,2.37966
flasks_final|@|0.65000,0.00000,-1.61000,1.00000,1.00000,1.00000
flasks_final|*|-1.78800,1.40082,-4.05771,-0.96300,1.54199,-3.94389
note_01_final|@|0.95000,0.00000,-0.25000,1.00000,1.00000,1.00000
note_01_final|*|-0.82750,1.10040,1.85551,-0.63250,1.13301,2.04449
note_02_final|@|0.65000,0.00000,-1.61000,1.00000,1.00000,1.00000
note_02_final|*|-0.91206,1.10040,-3.55500,-0.74794,1.12920,-3.36500
note_03_final|@|0.95000,0.00000,-0.25000,1.00000,1.00000,1.00000
note_03_final|*|0.96053,0.55615,1.21000,1.13947,0.58470,1.39000
note_04_final|@|-1.88000,0.00000,-0.43000,1.00000,1.00000,1.00000
note_04_final|*|-4.02471,1.17427,2.58000,-3.85529,1.20272,2.76000
test_tube_rack_final|@|0.95000,0.00000,-0.25000,1.00000,1.00000,1.00000
test_tube_rack_final|*|1.56000,1.10040,2.01377,2.14000,1.43181,2.14623
square_flask|@|0.54000,1.10040,-3.69000,1.00000,1.00000,1.00000
square_flask|*|0.44163,1.10040,-3.78837,0.63837,1.41040,-3.59163
flasks_set_2|@|-0.14000,1.10040,-3.69000,1.00000,1.00000,1.00000
flasks_set_2|*|-0.56194,1.10040,-3.78591,0.28194,1.39040,-3.59409
rear_cabinet_final|@|-1.88000,0.00000,-0.43000,1.00000,1.00000,1.00000
rear_cabinet_final|UB_rear_cabinet_Part_000|-4.90943,-0.00000,2.30025,-3.68943,2.97887,3.00800
rear_cabinet_final|UB_rear_cabinet_Part_001|-4.89593,1.15587,2.36600,-3.70293,2.94487,2.98000
rear_cabinet_final|UB_rear_cabinet_Part_002|-4.90943,0.21662,2.36000,-3.68943,3.01387,3.00800
rear_cabinet_final|UB_rear_cabinet_Part_003|-4.86943,0.22662,2.36300,-3.72943,1.13587,2.38500
rear_cabinet_final|UB_rear_cabinet_Part_004|-4.81420,1.19635,2.44039,-4.51756,2.58370,2.74514
rear_cabinet_final|UB_rear_cabinet_Part_005|-4.81943,1.17487,2.41500,-4.71702,1.42315,2.76177
rear_cabinet_final|UB_rear_cabinet_Part_006|-4.81943,1.17487,2.41500,-4.59661,2.59696,2.76177
rear_cabinet_final|UB_rear_cabinet_Part_007|-4.69902,1.73487,2.41500,-4.51233,2.58315,2.76177
rear_cabinet_final|UB_rear_cabinet_Part_008|-4.89876,1.15263,2.32800,-3.70011,2.94387,2.37125
rear_cabinet_final|*|-4.90943,-0.00000,2.30025,-3.68943,3.01387,3.00800
NeonFloorReflection|@|0.00000,0.00400,0.00000,1.00000,1.00000,1.00000
NeonFloorReflection|*|-6.00000,0.00580,-6.00000,6.00000,0.00580,4.38000";

        [MenuItem("Tools/Operation Blooming/Diagnose Laboratory and Capture Overview")]
        private static void RunOverview()
        {
            Run(useSceneView: false);
        }

        [MenuItem("Tools/Operation Blooming/Diagnose Laboratory from Scene View")]
        private static void RunFromSceneView()
        {
            Run(useSceneView: true);
        }

        private static void Run(bool useSceneView)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.name != SceneName || EditorApplication.isCompiling)
            {
                EditorUtility.DisplayDialog("Operation Blooming Diagnostics",
                    "Open Laboratory_Art.unity, make it the active scene and wait for compilation to finish.", "OK");
                return;
            }

            Camera sceneViewCamera = SceneView.lastActiveSceneView != null
                ? SceneView.lastActiveSceneView.camera
                : null;
            if (useSceneView && sceneViewCamera == null)
            {
                EditorUtility.DisplayDialog("Operation Blooming Diagnostics", "Open the Scene view and set its viewpoint first.", "OK");
                return;
            }

            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string parent = EditorUtility.SaveFolderPanel("Select a folder outside the Unity project", documents, "");
            if (string.IsNullOrEmpty(parent))
                return;
            string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string output = Path.GetFullPath(Path.Combine(parent, "OperationBlooming-Diagnostics-" +
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", Culture)));
            string relative = Path.GetRelativePath(projectPath, output);
            if (!Path.IsPathRooted(relative) && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                EditorUtility.DisplayDialog("Operation Blooming Diagnostics", "Choose a folder outside the Unity project, e.g. Documents.", "OK");
                return;
            }

            bool wasDirty = scene.isDirty;
            var report = new StringBuilder(160000);
            var messages = new List<string>();
            void OnLog(string text, string stack, LogType type)
            {
                if ((type == LogType.Warning || type == LogType.Error || type == LogType.Exception || type == LogType.Assert) &&
                    messages.Count < 120)
                    messages.Add(type + ": " + text + (type == LogType.Exception ? "\n" + stack : ""));
            }

            Directory.CreateDirectory(output);
            Application.logMessageReceived += OnLog;
            bool screenshot = false;
            try
            {
                report.AppendLine("Operation Blooming | Unity scene diagnosis")
                    .AppendLine("UTC " + DateTime.UtcNow.ToString("O", Culture))
                    .AppendLine($"Unity {Application.unityVersion} | {SystemInfo.operatingSystem} | {SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceName}")
                    .AppendLine($"Scene: {scene.path} | state: {(EditorApplication.isPlaying ? "Play Mode" : "Edit Mode")} | unsaved: {wasDirty}")
                    .AppendLine($"Loaded scenes: {SceneManager.sceneCount} | Color space: {QualitySettings.activeColorSpace}")
                    .AppendLine($"Baseline {BaselineRevision} | actual bounds below are measured by Unity in world units. Reference values are expected FBX bounds.")
                    .AppendLine("CHECK is a diagnostic hint. Gaps are axis-aligned; support checks are approximate in Edit Mode.")
                    .AppendLine();

                List<Model> models = InspectScene(scene, report);
                Bounds? floor = FindFloor(models, report);
                Camera gameCamera = FindGameCamera(scene);
                WriteLighting(scene, gameCamera, report);
                WriteDistances(models, floor, report);
                InspectGeometry(models, floor, report);
                WriteConsoleCounts(report);

                report.AppendLine("\n=== UNITY OVERVIEW CAPTURE ===");
                try
                {
                    Capture(scene, gameCamera, useSceneView ? sceneViewCamera : null, models, floor,
                        Path.Combine(output, "Laboratory_Overview.png"), report);
                    screenshot = true;
                }
                catch (Exception ex)
                {
                    report.AppendLine("CAPTURE FAILED: " + ex);
                }
            }
            catch (Exception ex)
            {
                report.AppendLine("\nDIAGNOSTIC ERROR: " + ex);
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                EditorUtility.ClearProgressBar();
                report.AppendLine("\n=== LOG MESSAGES DURING DIAGNOSIS ===");
                if (messages.Count == 0) report.AppendLine("No warnings/errors received during this run.");
                else foreach (string message in messages) report.AppendLine(message);
                report.AppendLine($"Source scene unsaved flag before/after: {wasDirty}/{scene.isDirty}. No scene or asset save was requested.");
                File.WriteAllText(Path.Combine(output, "Laboratory_Diagnostics.txt"), report.ToString(), new UTF8Encoding(false));
            }

            EditorUtility.RevealInFinder(output);
            EditorUtility.DisplayDialog("Operation Blooming Diagnostics",
                screenshot ? "Saved the text report and Unity overview PNG." :
                    "Saved the text report. See CAPTURE FAILED or DIAGNOSTIC ERROR for details.", "OK");
        }

        private sealed class Model
        {
            internal string Key;
            internal GameObject Root;
            internal Renderer[] Renderers;
            internal Bounds? VisibleBounds;
        }

        private static List<Model> InspectScene(Scene scene, StringBuilder report)
        {
            var results = new List<Model>();
            var materials = new HashSet<Material>();
            var importers = new HashSet<string>();
            var expected = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in Baseline.Split('\n'))
            {
                string[] fields = line.Trim().Split('|');
                if (fields.Length != 3) continue;
                expected[fields[0] + "|" + fields[1]] = fields[2].Split(',')
                    .Select(n => float.Parse(n, NumberStyles.Float, Culture)).ToArray();
            }

            report.AppendLine("=== ROOTS, TRANSFORMS, IMPORTS AND MATERIAL SLOTS ===");
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                string asset = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) ?? "";
                string key = string.IsNullOrEmpty(asset) ? root.name : Path.GetFileNameWithoutExtension(asset);
                Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
                var model = new Model { Key = key, Root = root, Renderers = renderers };
                results.Add(model);
                foreach (Renderer renderer in renderers.Where(IsVisible))
                    model.VisibleBounds = Union(model.VisibleBounds, renderer.bounds);

                report.AppendLine($"\nROOT {root.name} | key={key} | prefab={asset} | active={root.activeInHierarchy} | bounds={Format(model.VisibleBounds)}");
                if (expected.TryGetValue(key + "|@", out var pose))
                {
                    var p = new Vector3(pose[0], pose[1], pose[2]);
                    var scale = new Vector3(pose[3], pose[4], pose[5]);
                    if ((root.transform.position - p).magnitude > 0.01f ||
                        (root.transform.lossyScale - scale).magnitude > 0.01f ||
                        Quaternion.Angle(root.transform.rotation, Quaternion.Euler(0, 180, 0)) > 0.5f)
                        report.AppendLine($"  CHECK root pose expected worldPosition={V(p)}, worldScale={V(scale)}, worldRotation=180┬░ about Y");
                }
                CompareBounds(expected, key + "|*", model.VisibleBounds, report);
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    report.AppendLine($"  TRANSFORM {Hierarchy(child)} enabled={child.gameObject.activeInHierarchy}" +
                        $" local pos={V(child.localPosition)} quat={Q(child.localRotation)} scale={V(child.localScale)}" +
                        $" | world pos={V(child.position)} quat={Q(child.rotation)} scale={V(child.lossyScale)}");
                    int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject);
                    if (missing > 0) report.AppendLine($"    CHECK missing MonoBehaviour count: {missing}");
                }

                foreach (Renderer r in renderers)
                {
                    Mesh mesh = GetMesh(r);
                    string meshPath = mesh ? AssetDatabase.GetAssetPath(mesh) : "";
                    bool imported = meshPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
                    if (imported) importers.Add(meshPath);
                    report.AppendLine($"  RENDERER {Hierarchy(r.transform)} | {r.GetType().Name} enabled={r.enabled}, forceOff={r.forceRenderingOff}" +
                        $" | mesh={(mesh ? mesh.name : "(none)")} from={meshPath} | world {Format(r.bounds)}");
                    report.AppendLine($"    layer={r.gameObject.layer} shadows={r.shadowCastingMode}/{r.receiveShadows} probes={r.reflectionProbeUsage}" +
                        $" batching={r.isPartOfStaticBatch}; mesh vertices={(mesh ? mesh.vertexCount : 0)}, submeshes={(mesh ? mesh.subMeshCount : 0)}");
                    if ((r is MeshRenderer || r is SkinnedMeshRenderer) && !mesh)
                        report.AppendLine("    CHECK missing mesh (some runtime procedural renderers may be empty in Edit Mode).");
                    CompareBounds(expected, key + "|" + r.gameObject.name, r.bounds, report);
                    Material[] slots = r.sharedMaterials;
                    if (mesh && slots.Length != mesh.subMeshCount)
                        report.AppendLine($"    CHECK material slot count {slots.Length} differs from submesh count {mesh.subMeshCount}.");
                    for (int i = 0; i < slots.Length; i++)
                    {
                        Material material = slots[i];
                        report.AppendLine($"    Slot {i}: {(material ? material.name + " " + AssetDatabase.GetAssetPath(material) : "CHECK missing material")}");
                        if (material) materials.Add(material);
                    }
                }

                foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                {
                    string mesh = c is MeshCollider mc
                        ? $" mesh={(mc.sharedMesh ? mc.sharedMesh.name : "(none)")} convex={mc.convex}"
                        : "";
                    report.AppendLine($"  COLLIDER {Hierarchy(c.transform)} | {c.GetType().Name} active={c.gameObject.activeInHierarchy} enabled={c.enabled} trigger={c.isTrigger} {Format(c.bounds)}{mesh}");
                }
                foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
                    report.AppendLine($"  RIGIDBODY {Hierarchy(rb.transform)} kinematic={rb.isKinematic}, gravity={rb.useGravity}, mass={N(rb.mass)}, collision={rb.collisionDetectionMode}");
                if (Furniture.Contains(key) && !root.GetComponentsInChildren<Collider>(true).Any(c => c.enabled && !c.isTrigger))
                    report.AppendLine("  CHECK furniture has no enabled solid collider.");
                if (asset.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) importers.Add(asset);
            }
            foreach (string key in expected.Keys.Where(k => k.EndsWith("|@", StringComparison.Ordinal)).Select(k => k.Split('|')[0]))
            {
                List<Model> found = results.Where(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).ToList();
                if (found.Count != 1) report.AppendLine($"CHECK model {key}: scene has {found.Count} matching root(s); reference has one.");
            }

            report.AppendLine("\n=== FBX IMPORT SETTINGS AND EXTERNAL MATERIAL REMAPS ===");
            foreach (string path in importers.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
                report.AppendLine(path);
                WriteSerialized(report, importer, "m_GlobalScale", "m_UseFileScale", "m_UseFileUnits", "m_BakeAxisConversion",
                    "m_FileScale", "m_AddColliders", "m_MaterialImportMode", "m_MaterialLocation", "m_PreserveHierarchy");
                foreach (var remap in importer.GetExternalObjectMap().OrderBy(x => x.Key.name, StringComparer.Ordinal))
                    report.AppendLine($"  remap {remap.Key.name}: {(remap.Value ? AssetDatabase.GetAssetPath(remap.Value) : "CHECK missing target")}");
            }

            report.AppendLine("\n=== MATERIALS AND TEXTURES ===");
            foreach (Material m in materials.OrderBy(x => x.name, StringComparer.Ordinal))
            {
                Shader shader = m.shader;
                report.AppendLine($"{m.name} | {AssetDatabase.GetAssetPath(m)} | shader={(shader ? shader.name : "(none)")}" +
                    $" supported={(shader && shader.isSupported)} queue={m.renderQueue} GI={m.globalIlluminationFlags}");
                if (!shader || !shader.isSupported || shader.name.Contains("InternalErrorShader"))
                    report.AppendLine("  CHECK missing, unsupported or error shader.");
                report.AppendLine("  keywords: " + string.Join(", ", m.shaderKeywords));
                if (m.HasProperty("_BaseColor") && m.GetColor("_BaseColor").a <= .001f)
                    report.AppendLine("  CHECK Unity read zero Base Color alpha. Verify the material import and serialized color.");
                foreach (string k in new[] { "_BaseColor", "_Color", "_EmissionColor", "_SpecColor" })
                    if (m.HasProperty(k)) report.AppendLine($"  {k}={C(m.GetColor(k))}");
                foreach (string k in new[] { "_Metallic", "_Smoothness", "_Surface", "_Blend", "_SrcBlend", "_DstBlend", "_Cull", "_ZWrite",
                                             "_AlphaClip", "_EnvironmentReflections", "_SpecularHighlights", "_SmoothnessTextureChannel" })
                    if (m.HasProperty(k)) report.AppendLine($"  {k}={N(m.GetFloat(k))}");
                foreach (string k in m.GetTexturePropertyNames())
                {
                    Texture t = m.GetTexture(k);
                    report.AppendLine($"  {k}: {(t ? t.name + " " + t.width + "x" + t.height + " " + AssetDatabase.GetAssetPath(t) : "(unassigned / shader default)")}" +
                        $" scale={m.GetTextureScale(k)} offset={m.GetTextureOffset(k)}");
                }
                var materialData = new SerializedObject(m);
                SerializedProperty savedTextures = materialData.FindProperty("m_SavedProperties.m_TexEnvs");
                if (savedTextures != null && savedTextures.isArray)
                    for (int i = 0; i < savedTextures.arraySize; i++)
                    {
                        SerializedProperty map = savedTextures.GetArrayElementAtIndex(i);
                        SerializedProperty texture = map.FindPropertyRelative("second.m_Texture");
                        if (texture != null && !texture.objectReferenceValue && texture.objectReferenceInstanceIDValue != 0)
                            report.AppendLine("  CHECK broken texture reference: " + map.FindPropertyRelative("first")?.stringValue);
                    }
            }
            return results;
        }

        private static void WriteLighting(Scene scene, Camera camera, StringBuilder report)
        {
            report.AppendLine("\n=== PIPELINE, LIGHTS, VOLUMES, PROBES AND PLAYER CAMERA ===");
            RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
            report.AppendLine($"Quality: {QualitySettings.names[QualitySettings.GetQualityLevel()]} | pipeline: {(asset ? AssetDatabase.GetAssetPath(asset) : "(built-in)")}");
            if (asset) WriteSerialized(report, asset, "m_SupportsHDR", "m_HDRColorBufferPrecision", "m_RenderScale",
                "m_MSAA", "m_AdditionalLightsRenderingMode", "m_AdditionalLightsPerObjectLimit", "m_ReflectionProbeBlending",
                "m_ReflectionProbeBoxProjection", "m_ReflectionProbeAtlas");
            Texture reflection = RenderSettings.customReflectionTexture;
            report.AppendLine($"Ambient mode={RenderSettings.ambientMode} intensity={N(RenderSettings.ambientIntensity)}" +
                $" sky/equator/ground={C(RenderSettings.ambientSkyColor)}/{C(RenderSettings.ambientEquatorColor)}/{C(RenderSettings.ambientGroundColor)}");
            report.AppendLine($"Reflection: {RenderSettings.defaultReflectionMode} | intensity={N(RenderSettings.reflectionIntensity)}" +
                $" texture={(reflection ? reflection.name + " " + AssetDatabase.GetAssetPath(reflection) : "(none)")}" +
                $" skybox={(RenderSettings.skybox ? RenderSettings.skybox.name : "(none)")} fog={RenderSettings.fog}");
            if (reflection)
                report.AppendLine($"  Reflection texture: {reflection.dimension}, {reflection.width}x{reflection.height}, {reflection.graphicsFormat}");
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Light light in root.GetComponentsInChildren<Light>(true))
                    report.AppendLine($"LIGHT {Hierarchy(light.transform)} active={light.isActiveAndEnabled} type={light.type} pos={V(light.transform.position)}" +
                        $" color={C(light.color)} intensity={N(light.intensity)} range={N(light.range)} shadows={light.shadows} mode={light.lightmapBakeType} mask={light.cullingMask}");
                foreach (ReflectionProbe p in root.GetComponentsInChildren<ReflectionProbe>(true))
                    report.AppendLine($"PROBE {Hierarchy(p.transform)} active={p.isActiveAndEnabled} mode={p.mode} refresh={p.refreshMode}" +
                        $" bounds={Format(p.bounds)} intensity={N(p.intensity)} HDR={p.hdr} boxProjection={p.boxProjection}" +
                        $" texture={(p.texture ? p.texture.name + " " + AssetDatabase.GetAssetPath(p.texture) : "(none)")}");
                foreach (Volume volume in root.GetComponentsInChildren<Volume>(true))
                {
                    VolumeProfile profile = volume.sharedProfile;
                    report.AppendLine($"VOLUME {Hierarchy(volume.transform)} active={volume.isActiveAndEnabled} layer={volume.gameObject.layer}" +
                        $" global={volume.isGlobal} weight={N(volume.weight)} priority={N(volume.priority)}" +
                        $" profile={(profile ? AssetDatabase.GetAssetPath(profile) : "(none)")} instantiated={volume.HasInstantiatedProfile()}");
                    if (!profile) continue;
                    report.AppendLine($"  Profile components: {profile.components.Count}, loaded: {profile.components.Count(c => c)}");
                    if (volume.name == "Laboratory Bloom" && !profile.components.Any(c => c is Bloom))
                        report.AppendLine("  CHECK assigned profile did not load a Bloom component.");
                    foreach (VolumeComponent c in profile.components)
                    {
                        if (!c) continue;
                        report.AppendLine($"  {c.GetType().Name} active={c.active}");
                        if (c is Bloom)
                            WriteSerialized(report, c, "threshold.m_Value", "intensity.m_Value", "scatter.m_Value", "clamp.m_Value",
                                "maxIterations.m_Value", "threshold.m_OverrideState", "intensity.m_OverrideState",
                                "scatter.m_OverrideState", "clamp.m_OverrideState", "maxIterations.m_OverrideState");
                    }
                }
            }
            report.AppendLine($"Physics gravity={V(Physics.gravity)} | fixed timestep={N(Time.fixedDeltaTime)} | XR enabled={XRSettings.enabled}");
            if (!camera)
            {
                report.AppendLine("CHECK no scene camera found.");
                return;
            }
            report.AppendLine($"GAME CAMERA {Hierarchy(camera.transform)} active={camera.isActiveAndEnabled} pos={V(camera.transform.position)}" +
                $" euler={V(camera.transform.eulerAngles)} HDR={camera.allowHDR} MSAA={camera.allowMSAA}" +
                $" clipping={N(camera.nearClipPlane)}..{N(camera.farClipPlane)} visibleLayers=0x{camera.cullingMask:X}");
            if (camera.TryGetComponent(out UniversalAdditionalCameraData urp))
                report.AppendLine($"  URP post-processing={urp.renderPostProcessing}, shadows={urp.renderShadows}, volumeMask=0x{urp.volumeLayerMask.value:X}" +
                    $" volumeTrigger={(urp.volumeTrigger ? Hierarchy(urp.volumeTrigger) : "(camera)")} XR={urp.allowXRRendering}");
        }

        private static void WriteSerialized(StringBuilder report, Object target, params string[] paths)
        {
            var so = new SerializedObject(target);
            foreach (string path in paths)
            {
                SerializedProperty p = so.FindProperty(path);
                if (p == null) continue;
                string value;
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Boolean: value = p.boolValue.ToString(); break;
                    case SerializedPropertyType.Float: value = N(p.floatValue); break;
                    case SerializedPropertyType.Integer: value = p.intValue.ToString(Culture); break;
                    case SerializedPropertyType.Enum: value = p.enumValueIndex.ToString(Culture); break;
                    default: continue;
                }
                report.AppendLine($"  {path}={value}");
            }
        }

        private static Bounds? FindFloor(IEnumerable<Model> models, StringBuilder report)
        {
            Model room = FindModel(models, "LaboratoryRoom_URP");
            if (room != null)
            {
                Renderer floor = room.Renderers.FirstOrDefault(r =>
                    r.sharedMaterials.Any(m => m && (m.name == "RoomFloor_Light" || m.name == "floor")));
                if (!floor)
                    floor = room.Renderers.FirstOrDefault(r => r.gameObject.name == "Plane" && r is MeshRenderer);
                if (floor)
                {
                    report.AppendLine($"\nARTIST FLOOR {Hierarchy(floor.transform)} | {Format(floor.bounds)}");
                    if (floor.bounds.size.y > 0.25f)
                        report.AppendLine("CHECK floor is unusually tall in world Y. Verify FBX axis conversion.");
                    return floor.bounds;
                }
            }
            report.AppendLine("\nCHECK could not identify the artistтАЩs floor by its material. Clearances and capture use fallback where necessary.");
            return null;
        }

        private static void WriteDistances(List<Model> models, Bounds? floor, StringBuilder report)
        {
            report.AppendLine("\n=== ROOM DIMENSIONS, FLOOR AND CLEARANCES (world metres) ===");
            Bounds? room = FindModel(models, "LaboratoryRoom_URP")?.VisibleBounds;
            report.AppendLine("Room exterior/renderers: " + Format(room));
            report.AppendLine("Interior floor envelope: " + Format(floor));
            if (floor.HasValue)
            {
                if (Mathf.Abs(floor.Value.size.x - 12) > 0.10f || Mathf.Abs(floor.Value.size.z - 10.38f) > 0.10f)
                    report.AppendLine("CHECK floor extent differs from expected 12.00 x 10.38 m (X x Z).");
                Model roomModel = FindModel(models, "LaboratoryRoom_URP");
                Renderer wall = roomModel?.Renderers.FirstOrDefault(r => r.sharedMaterials.Any(m => m &&
                    (m.name == "RoomWall_Light" || m.name == "wall")));
                if (wall) report.AppendLine("Wall height above floor (AABB): " + N(wall.bounds.max.y - floor.Value.max.y));
            }

            foreach (string key in Furniture.Concat(new[] { "pot_final", "lotus_final" }))
            {
                Bounds? box = FindModel(models, key)?.VisibleBounds;
                if (!box.HasValue || !floor.HasValue) continue;
                Bounds v = box.Value;
                Bounds f = floor.Value;
                report.AppendLine($"{key}: floor clearance={N(v.min.y - f.max.y)} | room edge clearances" +
                    $" left={N(v.min.x - f.min.x)}, right={N(f.max.x - v.max.x)}, front={N(v.min.z - f.min.z)}, rear={N(f.max.z - v.max.z)}");
                if (Furniture.Contains(key) && Mathf.Abs(v.min.y - f.max.y) > BelowFloorTolerance)
                    report.AppendLine("  CHECK furniture assembly does not meet the floor.");
                if (key == "table1_final" || key == "table2_final")
                    WriteWorktopHeight(FindModel(models, key), f.max.y, report);
            }
            Gap(models, "table2_final", "table1_final", 2, "Aisle Z (front table тЖТ main table)", report);
            Gap(models, "rear_cabinet_final", "table1_final", 0, "Cabinet тЖТ main table X", report);
            Gap(models, "table1_final", "lotus_final", 0, "Main table тЖТ lotus X", report);

            Camera game = FindGameCamera(SceneManager.GetActiveScene());
            if (game && floor.HasValue)
                report.AppendLine($"Game camera height over artist floor: {N(game.transform.position.y - floor.Value.max.y)} m (current mode only)");
        }

        private static void WriteWorktopHeight(Model model, float floor, StringBuilder report)
        {
            string targetName = model.Key == "table1_final" ? "Furniture_04_Stainless_Worktop" : "Top";
            var surfaces = model.Renderers.Where(IsVisible).Where(r => r.sharedMaterials.Any(m => m && m.name == targetName)).ToList();
            if (surfaces.Count == 0)
            {
                report.AppendLine($"  CHECK could not find worktop material {targetName} on {model.Key}.");
                return;
            }
            float height = surfaces.Max(r => r.bounds.max.y) - floor;
            report.AppendLine($"  worktop height from {targetName} renderers: {N(height)} m" +
                (Mathf.Abs(height - 1.10f) > .035f ? " CHECK expected 1.10 m" : ""));

            // Raycast directly against the worktop collider. Runtime physics is not advanced.
            Renderer surface = surfaces.OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).First();
            if (surface.TryGetComponent(out MeshCollider collider) && collider.enabled)
            {
                Bounds b = collider.bounds;
                var origin = new Vector3(b.center.x, b.max.y + .15f, b.center.z);
                bool hit = collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit result, b.size.y + .30f);
                report.AppendLine(hit ? $"  worktop collider hit y={N(result.point.y)}, normal={V(result.normal)}" :
                    "  worktop collider: center ray missed (a curved worktop may have a cutout here).");
            }
        }

        private static void Gap(List<Model> models, string one, string two, int axis, string label, StringBuilder report)
        {
            Bounds? a = FindModel(models, one)?.VisibleBounds;
            Bounds? b = FindModel(models, two)?.VisibleBounds;
            if (a.HasValue && b.HasValue)
                report.AppendLine($"{label}: {N(b.Value.min[axis] - a.Value.max[axis])} m (signed AABB gap)");
        }

        private static void InspectGeometry(List<Model> models, Bounds? floor, StringBuilder report)
        {
            report.AppendLine("\n=== GEOMETRY FLAGS ===");
            var participants = models.Where(m => !m.Key.Contains("LaboratoryRoom") &&
                !m.Key.Contains("NeonFloorReflection") && m.Key != "Plane" && m.VisibleBounds.HasValue).ToArray();
            float floorY = floor?.max.y ?? 0;
            foreach (Model model in participants)
            {
                Renderer[] renderers = model.Renderers.Where(IsVisible).Where(r => GetMesh(r)).ToArray();
                bool isFurniture = Furniture.Contains(model.Key);
                var pieces = new List<Piece>();
                foreach (Renderer r in renderers)
                {
                    if (floor.HasValue && r.bounds.min.y < floorY - BelowFloorTolerance)
                        report.AppendLine($"CHECK below floor by {N(floorY - r.bounds.min.y)} m: {Hierarchy(r.transform)} ({Format(r.bounds)})");
                    if (!isFurniture) continue;
                    try
                    {
                        pieces.AddRange(GetPieces(r));
                    }
                    catch (Exception ex)
                    {
                        report.AppendLine($"CHECK component analysis unavailable for {Hierarchy(r.transform)}: {ex.Message}");
                    }
                }
                if (!isFurniture) continue;
                List<Piece> analysis = pieces.OrderByDescending(p => p.IndexCount).Take(2500).ToList();
                report.AppendLine($"{model.Key}: {pieces.Count} components with triangles after welding at 0.1 mm; testing {analysis.Count} largest.");
                int flags = 0;
                foreach (Piece piece in analysis)
                {
                    Bounds bounds = piece.Bounds;
                    if (bounds.size.magnitude < .015f || piece.IndexCount < 9) continue;
                    float gap = float.PositiveInfinity;
                    foreach (Piece neighbour in analysis)
                    {
                        if (ReferenceEquals(piece, neighbour)) continue;
                        gap = Mathf.Min(gap, BoxDistance(bounds, neighbour.Bounds));
                        if (gap <= .006f) break;
                    }
                    bool underground = floor.HasValue && bounds.min.y < floorY - BelowFloorTolerance;
                    bool likelyDetached = gap > .10f && bounds.min.y > floorY + .045f && !float.IsPositiveInfinity(gap);
                    bool isolatedOnFloor = gap > .10f && bounds.min.y <= floorY + .045f && !float.IsPositiveInfinity(gap);
                    if (!underground && !likelyDetached && !isolatedOnFloor) continue;
                    flags++;
                    if (flags <= 80)
                        report.AppendLine($"  CHECK {(underground ? "below floor" : likelyDetached ? "elevated and isolated" : "isolated near floor")}" +
                            $" | {Hierarchy(piece.Renderer.transform)} component={piece.Number} indices={piece.IndexCount}" +
                            $" nearestGap={N(gap)} | {Format(bounds)}");
                }
                if (flags > 80) report.AppendLine($"  Additional flagged components: {flags - 80}.");
            }

            WritePropSupport(participants, floorY, report);
        }

        private static void WritePropSupport(Model[] participants, float floorY, StringBuilder report)
        {
            report.AppendLine("Support rays near base (furniture MeshColliders only, Edit Mode):");
            Model[] furniture = participants.Where(m => Furniture.Contains(m.Key)).ToArray();
            Collider[] colliders = furniture.SelectMany(m => m.Root.GetComponentsInChildren<MeshCollider>(true))
                .Where(c => c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger).Cast<Collider>().ToArray();
            foreach (Model prop in participants.Where(m => m.Key == "ExistingBook_URP" || m.Key == "BasicFlask" ||
                m.Key == "microscope_final" || m.Key == "test_tube_rack_final" || m.Key == "square_flask" ||
                m.Key == "flasks_final" || m.Key == "flasks_set_2" || m.Key.StartsWith("note_", StringComparison.Ordinal)))
            {
                Bounds bounds = prop.VisibleBounds.Value;
                float highest = float.NegativeInfinity;
                string surface = "";
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3 point = new Vector3(bounds.center.x + x * bounds.extents.x * .66f,
                            bounds.min.y + .035f, bounds.center.z + z * bounds.extents.z * .66f);
                        foreach (Collider collider in colliders)
                        {
                            if (!collider.Raycast(new Ray(point, Vector3.down), out RaycastHit hit, .105f) ||
                                hit.normal.y < .5f || hit.point.y <= highest) continue;
                            highest = hit.point.y;
                            surface = Hierarchy(collider.transform);
                        }
                    }
                report.AppendLine(float.IsNegativeInfinity(highest)
                    ? $"  CHECK no nearby tabletop/shelf collider hit for {prop.Root.name}, base={N(bounds.min.y - floorY)} m above floor"
                    : $"  {prop.Root.name}: {surface}, Y={N(highest)} m, AABB base gap={N(bounds.min.y - highest)} m");
            }
        }

        private sealed class Piece
        {
            internal Renderer Renderer;
            internal Bounds Bounds;
            internal int Number;
            internal int IndexCount;
        }

        private static List<Piece> GetPieces(Renderer renderer)
        {
            Mesh mesh = GetMesh(renderer);
            var result = new List<Piece>();
            using (Mesh.MeshDataArray snapshot = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                Mesh.MeshData data = snapshot[0];
                if (data.vertexCount == 0) return result;
                using (var verts = new NativeArray<Vector3>(data.vertexCount, Allocator.TempJob))
                {
                    data.GetVertices(verts);
                    var union = new UnionFind(verts.Length);
                    var weld = new Dictionary<Vector3Int, int>(verts.Length);
                    var counts = new int[verts.Length];
                    var points = new Vector3[verts.Length];
                    Matrix4x4 toWorld = renderer.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 point = toWorld.MultiplyPoint3x4(verts[i]);
                        points[i] = point;
                        const float quantization = 10000;
                        var key = new Vector3Int(Mathf.RoundToInt(point.x * quantization),
                            Mathf.RoundToInt(point.y * quantization), Mathf.RoundToInt(point.z * quantization));
                        if (weld.TryGetValue(key, out int first)) union.Join(i, first);
                        else weld.Add(key, i);
                    }
                    for (int sub = 0; sub < data.subMeshCount; sub++)
                    {
                        SubMeshDescriptor descriptor = data.GetSubMesh(sub);
                        if (descriptor.topology != MeshTopology.Triangles) continue;
                        using (var indices = new NativeArray<int>(descriptor.indexCount, Allocator.TempJob))
                        {
                            data.GetIndices(indices, sub, true);
                            for (int i = 0; i + 2 < indices.Length; i += 3)
                            {
                                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                                union.Join(a, b);
                                union.Join(a, c);
                                counts[a]++; counts[b]++; counts[c]++;
                            }
                        }
                    }
                    var groups = new Dictionary<int, Piece>();
                    for (int i = 0; i < verts.Length; i++)
                    {
                        if (counts[i] == 0) continue;
                        int key = union.Root(i);
                        if (!groups.TryGetValue(key, out Piece piece))
                        {
                            piece = new Piece { Renderer = renderer, Bounds = new Bounds(points[i], Vector3.zero), Number = groups.Count + 1 };
                            groups.Add(key, piece);
                        }
                        piece.Bounds.Encapsulate(points[i]);
                        piece.IndexCount += counts[i];
                    }
                    result.AddRange(groups.Values);
                }
            }
            return result;
        }

        private sealed class UnionFind
        {
            private readonly int[] parent;
            private readonly byte[] rank;

            internal UnionFind(int size)
            {
                parent = new int[size];
                rank = new byte[size];
                for (int i = 0; i < size; i++) parent[i] = i;
            }

            internal int Root(int a)
            {
                while (parent[a] != a)
                {
                    parent[a] = parent[parent[a]];
                    a = parent[a];
                }
                return a;
            }

            internal void Join(int a, int b)
            {
                a = Root(a);
                b = Root(b);
                if (a == b) return;
                if (rank[a] < rank[b]) parent[a] = b;
                else
                {
                    parent[b] = a;
                    if (rank[a] == rank[b]) rank[a]++;
                }
            }
        }

        private static void WriteConsoleCounts(StringBuilder report)
        {
            report.AppendLine("\n=== CONSOLE BEFORE CAPTURE ===");
            try
            {
                // Optional, since the Console API is internal. Collection of new messages uses the public log event.
                Type logEntries = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries") ??
                    typeof(Editor).Assembly.GetType("UnityEditorInternal.LogEntries");
                var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                var method = logEntries?.GetMethod("GetCountsByType", flags);
                if (method == null)
                {
                    report.AppendLine("Counts unavailable; inspect the Unity Console.");
                    return;
                }
                object[] values = { 0, 0, 0 };
                method.Invoke(null, values);
                report.AppendLine($"Errors={values[0]}, warnings={values[1]}, messages={values[2]} (includes earlier Editor activity).");
            }
            catch (Exception ex)
            {
                report.AppendLine("Console counts unavailable: " + ex.Message);
            }
        }

        private static void Capture(Scene scene, Camera source, Camera view, List<Model> models, Bounds? floor,
            string output, StringBuilder report)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            RenderTexture target = null;
            Texture2D image = null;
            RenderTexture original = RenderTexture.active;
            try
            {
                GameObject go = EditorUtility.CreateGameObjectWithHideFlags("Laboratory Diagnostic Camera",
                    HideFlags.HideAndDontSave, typeof(Camera));
                SceneManager.MoveGameObjectToScene(go, preview);
                Camera cam = go.GetComponent<Camera>();
                if (source) cam.CopyFrom(source);
                cam.enabled = false;
                cam.cameraType = CameraType.Game;
                cam.scene = scene;
                cam.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                cam.targetTexture = null;
                cam.rect = new Rect(0, 0, 1, 1);
                cam.usePhysicalProperties = false;
                cam.aspect = (float)ImageWidth / ImageHeight;
                cam.nearClipPlane = .035f;
                cam.farClipPlane = 80;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.depthTextureMode = DepthTextureMode.None;
                cam.ResetProjectionMatrix();
                var urp = go.AddComponent<UniversalAdditionalCameraData>();
                if (source && source.TryGetComponent(out UniversalAdditionalCameraData game))
                {
                    urp.renderPostProcessing = game.renderPostProcessing;
                    urp.renderShadows = game.renderShadows;
                    urp.volumeLayerMask = game.volumeLayerMask;
                    var settings = new SerializedObject(game);
                    SerializedProperty rendererIndex = settings.FindProperty("m_RendererIndex");
                    if (rendererIndex != null) urp.SetRenderer(rendererIndex.intValue);
                    if (game.renderType == CameraRenderType.Overlay)
                        report.AppendLine("Source is an overlay camera. Diagnostic camera renders as a Base camera.");
                }
                urp.allowXRRendering = false;
                urp.volumeTrigger = cam.transform;
                if (view)
                {
                    cam.transform.SetPositionAndRotation(view.transform.position, view.transform.rotation);
                    cam.orthographic = view.orthographic;
                    cam.orthographicSize = view.orthographicSize;
                    cam.fieldOfView = view.fieldOfView;
                    cam.nearClipPlane = Mathf.Max(view.nearClipPlane, .025f);
                }
                else FrameOverview(cam, models, floor);

                report.AppendLine($"Temporary Unity Game camera | mode={(view ? "Scene View pose" : "auto interior overview")}" +
                    $" position={V(cam.transform.position)} rotation={Q(cam.transform.rotation)} FOV={N(cam.fieldOfView)}" +
                    $" HDR={cam.allowHDR} post={urp.renderPostProcessing} culling=0x{cam.cullingMask:X}");
                report.AppendLine("Room geometry, lighting, volume settings and materials are rendered by Unity. This camera is not the tracked player viewpoint.");
                target = RenderTexture.GetTemporary(ImageWidth, ImageHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var request = new RenderPipeline.StandardRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(cam, request))
                    throw new InvalidOperationException("The active render pipeline does not support a StandardRequest.");
                RenderPipeline.SubmitRenderRequest(cam, request);
                RenderTexture.active = target;
                image = new Texture2D(ImageWidth, ImageHeight, TextureFormat.RGBA32, false, false);
                image.ReadPixels(new Rect(0, 0, ImageWidth, ImageHeight), 0, 0, false);
                image.Apply(false, false);
                File.WriteAllBytes(output, ImageConversion.EncodeToPNG(image));
                Color32[] pixels = image.GetPixels32();
                int bright = 0, sampled = 0;
                for (int i = 0; i < pixels.Length; i += 251)
                {
                    Color32 c = pixels[i];
                    if (Mathf.Max(c.r, c.g, c.b) > 18) bright++;
                    sampled++;
                }
                if (bright < sampled / 100)
                    report.AppendLine("CHECK overview is nearly black. Try the Scene View pose or provide a screenshot from the Game view.");
                report.AppendLine($"Wrote Laboratory_Overview.png ({ImageWidth}x{ImageHeight}).");
            }
            finally
            {
                RenderTexture.active = original;
                if (image) Object.DestroyImmediate(image);
                if (target) RenderTexture.ReleaseTemporary(target);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void FrameOverview(Camera camera, List<Model> models, Bounds? floor)
        {
            Bounds room = floor.HasValue && floor.Value.size.y < .25f && floor.Value.size.x > 3 && floor.Value.size.z > 3
                ? floor.Value
                : new Bounds(new Vector3(0, 0, -.81f), new Vector3(12, .02f, 10.38f));
            float floorY = room.max.y;
            Model main = FindModel(models, "table1_final");
            Model front = FindModel(models, "table2_final");
            Vector3 direction = Vector3.forward;
            if (main?.VisibleBounds != null && front?.VisibleBounds != null)
            {
                Vector3 delta = main.VisibleBounds.Value.center - front.VisibleBounds.Value.center;
                delta.y = 0;
                if (delta.sqrMagnitude > .7f) direction = delta.normalized;
            }
            Bounds? furniture = null;
            foreach (Model model in models.Where(m => Furniture.Contains(m.Key) || m.Key == "lotus_final" || m.Key == "pot_final"))
                if (model.VisibleBounds.HasValue) furniture = Union(furniture, model.VisibleBounds.Value);
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            float depth = Mathf.Min(room.extents.x / Mathf.Max(Mathf.Abs(direction.x), .0001f),
                room.extents.z / Mathf.Max(Mathf.Abs(direction.z), .0001f));
            Vector3 eye = room.center - direction * Mathf.Max(depth - .22f, 1f);
            eye.y = floorY + 3.32f;
            Vector3 unshifted = eye;
            if (furniture.HasValue)
                eye += right * Mathf.Clamp(Vector3.Dot(furniture.Value.center - unshifted, right) * .28f, -.8f, .8f);
            eye.x = Mathf.Clamp(eye.x, room.min.x + .22f, room.max.x - .22f);
            eye.z = Mathf.Clamp(eye.z, room.min.z + .22f, room.max.z - .22f);
            Vector3 interest = room.center + direction * .7f;
            interest.y = floorY + .86f;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(interest - eye));
            camera.orthographic = false;
            camera.fieldOfView = 70;
            if (furniture.HasValue)
            {
                float slope = 0;
                foreach (Vector3 v in Corners(furniture.Value))
                {
                    Vector3 local = camera.transform.InverseTransformPoint(v);
                    if (local.z <= .1f) continue;
                    slope = Mathf.Max(slope, Mathf.Abs(local.y / local.z), Mathf.Abs(local.x / local.z) / camera.aspect);
                }
                camera.fieldOfView = Mathf.Clamp(Mathf.Atan(slope * 1.10f) * 2 * Mathf.Rad2Deg, 59, 95);
            }
        }

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                    (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        private static void CompareBounds(Dictionary<string, float[]> expected, string key, Bounds? actual, StringBuilder report)
        {
            if (!actual.HasValue || !expected.TryGetValue(key, out float[] v)) return;
            var b = new Bounds();
            b.SetMinMax(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
            Vector3 deviation = actual.Value.center - b.center;
            Vector3 sizeDelta = actual.Value.size - b.size;
            if (deviation.magnitude > BoundsTolerance || sizeDelta.magnitude > BoundsTolerance)
                report.AppendLine($"    CHECK expected {key} {Format(b)}, center error={V(deviation)} m, size error={V(sizeDelta)} m");
        }

        private static Camera FindGameCamera(Scene scene)
        {
            Camera[] all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).ToArray();
            return all.FirstOrDefault(c => c.isActiveAndEnabled && c.CompareTag("MainCamera")) ??
                all.FirstOrDefault(c => c.isActiveAndEnabled) ?? all.FirstOrDefault();
        }

        private static Model FindModel(IEnumerable<Model> models, string key)
            => models.FirstOrDefault(x => x.Key.Equals(key, StringComparison.OrdinalIgnoreCase));

        private static Mesh GetMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned) return skinned.sharedMesh;
            return renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        }

        private static bool IsVisible(Renderer r) => r.enabled && r.gameObject.activeInHierarchy && !r.forceRenderingOff;

        private static Bounds Union(Bounds? a, Bounds b)
        {
            if (!a.HasValue) return b;
            Bounds result = a.Value;
            result.Encapsulate(b);
            return result;
        }

        private static float BoxDistance(Bounds a, Bounds b)
        {
            Vector3 gap = Vector3.Max(Vector3.zero, Vector3.Max(a.min - b.max, b.min - a.max));
            return gap.magnitude;
        }

        private static string Hierarchy(Transform t)
        {
            var path = new Stack<string>();
            for (; t != null; t = t.parent) path.Push(t.name);
            return string.Join("/", path);
        }

        private static string N(float x) => x.ToString("0.#####", Culture);
        private static string V(Vector3 v) => $"({N(v.x)}, {N(v.y)}, {N(v.z)})";
        private static string Q(Quaternion q) => $"({N(q.x)}, {N(q.y)}, {N(q.z)}, {N(q.w)})";
        private static string C(Color c) => $"({N(c.r)}, {N(c.g)}, {N(c.b)}, {N(c.a)})";
        private static string Format(Bounds? v) => v.HasValue
            ? $"min={V(v.Value.min)} max={V(v.Value.max)} size={V(v.Value.size)}"
            : "(no visible renderers)";
    }
}
#endif
