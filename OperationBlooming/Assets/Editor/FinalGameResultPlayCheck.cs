using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using Object = UnityEngine.Object;
using Outcome = GameResultController.Outcome;

// Unity -batchmode -projectPath ... -executeMethod FinalGameResultPlayCheck.Run
public static class FinalGameResultPlayCheck
{
    private const string Scene = "Assets/Scenes/Laboratory_Final_Art_Review.unity";
    private const string Key = "FinalGameResultPlayCheck";
    private enum Case { Pour, Extra, LastFrame, Missing, Interrupted }
    private static Case scenario;
    private static float interruptedAt;
    private static double started;
    private static GameResultController controller;
    private static EmergencyCountdown timer;
    private static LiquidContainer bowl;
    private static LiquidMixingChecker pot;
    private static float resultAt;
    private static float remaining;
    private static bool loading;

    public static void Run()
    {
        EditorSceneManager.OpenScene(Scene);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetBool(Key, false))
            EditorApplication.update += Tick;
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling || loading) return;
        try
        {
            if (controller == null)
            {
                controller = Object.FindFirstObjectByType<GameResultController>();
                timer = Object.FindFirstObjectByType<EmergencyCountdown>();
                pot = Object.FindFirstObjectByType<LiquidMixingChecker>();
                Check(controller && timer && pot && Camera.main, "Incomplete scene");
                started = EditorApplication.timeSinceStartup;
                resultAt = -1;
                Prepare();
            }
            if (EditorApplication.timeSinceStartup - started > 15)
                throw new Exception($"No result in case {scenario}: {pot.Status}, {pot.ReceivedVolumeMl} ml, " +
                    $"remaining {bowl.CurrentVolumeMl} ml, spilled {bowl.SpilledMl} ml");
            if (scenario == Case.Interrupted && Time.time - interruptedAt > .45f)
            {
                interruptedAt = float.PositiveInfinity;
                bowl.PourToTarget(pot, 2, out _);
                Check(controller.Result == Outcome.Playing && pot.ReceivedVolumeMl < 3,
                    "Old sample counted after pause");
                ExpireNextFrame();
            }
            if (controller.Result == Outcome.Playing) return;
            var expected = scenario switch
            {
                Case.Missing or Case.Extra => Outcome.LostByRecipe,
                Case.Interrupted => Outcome.LostByTimeout,
                _ => Outcome.Won
            };
            Check(controller.Result == expected, $"Unexpected result {controller.Result} in case {scenario}");
            if (resultAt < 0)
            {
                resultAt = Time.unscaledTime;
                remaining = timer.RemainingSeconds;
                Check((scenario is Case.LastFrame or Case.Interrupted) == timer.HasFinished, "Wrong deadline");
                Check(!Object.FindObjectsByType<XRInteractionManager>(FindObjectsSortMode.None).Any(x => x.enabled) &&
                    !Object.FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None).Any(x => x.enabled),
                    "XR still active");
                controller.Win();
                controller.LoseByRecipe();
            }
            Check(timer.RemainingSeconds == remaining && controller.Result == expected, "Result changed");
            if (Time.unscaledTime - resultAt < 1.5f) return;
            var hud = Camera.main.transform.Find("Emergency Player HUD");
            var title = hud.Find("Message").GetComponent<TMP_Text>();
            var caption = hud.Find("Result caption").GetComponent<TMP_Text>();
            Check(Time.timeScale == 0 && hud.gameObject.activeInHierarchy && hud.GetComponent<CanvasGroup>().alpha == 1,
                "Result screen not held");
            string reason = expected switch
            {
                Outcome.LostByRecipe => "Incorrect mixture",
                Outcome.LostByTimeout => "Time has run out",
                _ => "The flower has been saved"
            };
            Check(title.text == (expected == Outcome.Won ? "MISSION COMPLETE" : "MISSION FAILED") &&
                caption.text == reason,
                "Wrong result message");
            EmergencyTimerPlayCheck.CaptureHud("result-" + scenario, title);
            Debug.Log($"RESULT_PASS {scenario}: {expected}, {pot.ReceivedVolumeMl} ml, time {remaining}");
            if (scenario == Case.Interrupted) { Finish(0); return; }
            scenario++;
            loading = true;
            EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single))
                .completed += _ => loading = false;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(1);
        }
    }

    private static void Prepare()
    {
        var containers = Object.FindObjectsByType<LiquidContainer>(FindObjectsSortMode.None);
        bowl = containers.Single(pot.CanReceiveFrom);
        var flask = containers.First(x => x != bowl && x.CapacityMl >= 100);
        Check(Time.timeScale == 1 && bowl.CurrentVolumeMl == 0 && controller.Result == Outcome.Playing,
            "Level did not start cleanly");
        var recipe = AssetDatabase.LoadAssetAtPath<LiquidRecipe>("Assets/Liquids/RightRecipe.asset");
        flask.Empty();
        flask.AddLiquid(recipe.RequiredLiquids[0], 40);
        flask.PourToTarget(pot, 35, out var applied);
        Check(applied == 0 && pot.ReceivedVolumeMl == 0, "Direct flask accepted");
        flask.Empty();
        foreach (var ingredient in recipe.RequiredLiquids.Skip(scenario == Case.Missing ? 1 : 0))
        {
            flask.AddLiquid(ingredient, 80);
            flask.PourTo(bowl, 80, out var received);
            Check(received == 80, "Flask transfer failed");
        }
        if (scenario == Case.Pour) bowl.AddLiquid(recipe.RequiredLiquids[0], 100);
        if (scenario == Case.Extra)
            bowl.AddLiquid(AssetDatabase.LoadAssetAtPath<LiquidDefinition>("Assets/Liquids/Yellow.asset"), 80);
        Check(pot.Status == LiquidMixingChecker.MixStatus.Idle && controller.Result == Outcome.Playing,
            "Checked contents before pouring");
        bowl.PourTo(null, 10, out _);
        Check(pot.ReceivedVolumeMl == 0, "Spill counted");
        if (scenario != Case.Pour)
        {
            bowl.PourToTarget(pot, 29, out _);
            Check(controller.Result == Outcome.Playing && pot.Status == LiquidMixingChecker.MixStatus.Receiving,
                "Sub-threshold sample triggered result");
        }
        if (scenario == Case.Interrupted)
        {
            interruptedAt = Time.time;
            return;
        }
        if (scenario is Case.Extra or Case.Missing)
        {
            bowl.PourToTarget(pot, 1, out _);
            Check(controller.Result == Outcome.LostByRecipe, "Wrong recipe at 30 ml");
            return;
        }

        // Exercise the actual LateUpdate, raycast, trigger and scene event wiring.
        var mouth = bowl.GetComponentsInChildren<Transform>().First(t => t.name == "PourMouth");
        bowl.GetComponent<Rigidbody>().isKinematic = true;
        bowl.transform.rotation = Quaternion.FromToRotation(mouth.up, Vector3.down) * bowl.transform.rotation;
        var bounds = pot.GetComponent<BoxCollider>().bounds;
        bowl.transform.position += bounds.center + Vector3.up * (bounds.extents.y + .35f) - mouth.position;
        if (scenario == Case.LastFrame)
        {
            // A small remaining fraction so the first pouring frame also reaches zero.
            bowl.PourToTarget(pot, .99999, out _);
            ExpireNextFrame();
        }
    }

    private static void ExpireNextFrame() =>
        typeof(EmergencyCountdown).GetProperty("RemainingSeconds").SetValue(timer, .000001f);

    private static void Finish(int code)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }
}
