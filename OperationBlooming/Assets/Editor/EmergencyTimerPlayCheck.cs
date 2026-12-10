using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EmergencyTimerPlayCheck
{
    private static EmergencyCountdown timer;
    private static int stage;
    private static double started;
    private static double finished;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Laboratory_ApprovedProps_Review.unity");
        SessionState.SetBool("EmergencyTimerPlayCheck", true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void ResumeCheck()
    {
        if (SessionState.GetBool("EmergencyTimerPlayCheck", false))
            EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (stage == 0)
            {
                timer = UnityEngine.Object.FindFirstObjectByType<EmergencyCountdown>();
                if (timer == null || timer.HasFinished || timer.RemainingSeconds < 29)
                    throw new Exception("Autostart failed");
                started = EditorApplication.timeSinceStartup;
                EmergencyTimerSetup.CaptureViews("start");
                stage = 1;
            }
            else if (stage == 1 && timer.RemainingSeconds <= 9.9f)
            {
                EmergencyTimerSetup.CaptureViews("critical");
                stage = 2;
            }
            else if (stage == 2 && timer.HasFinished)
            {
                if (timer.timeLabel.text != "00:00") throw new Exception("Wrong final text");
                Debug.Log("TIMER_FINISHED elapsed=" + (EditorApplication.timeSinceStartup - started));
                EmergencyTimerSetup.CaptureViews("expired");
                finished = EditorApplication.timeSinceStartup;
                timer.enabled = false;
                timer.enabled = true;
                stage = 3;
            }
            else if (stage == 3 && EditorApplication.timeSinceStartup - finished > 3)
            {
                if (timer.RemainingSeconds != 0 || timer.timeLabel.text != "00:00" || timer.statusLabel.text != "TIME EXPIRED")
                    throw new Exception("Timer restarted or changed after zero");
                Debug.Log("TIMER_PASS: countdown, critical phase, zero held for 3 seconds, disable/enable does not restart");
                SessionState.SetBool("EmergencyTimerPlayCheck", false);
                EditorApplication.Exit(0);
            }
            if (stage > 0 && EditorApplication.timeSinceStartup - started > 120) throw new Exception("Timeout");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            SessionState.SetBool("EmergencyTimerPlayCheck", false);
            EditorApplication.Exit(1);
        }
    }
}
