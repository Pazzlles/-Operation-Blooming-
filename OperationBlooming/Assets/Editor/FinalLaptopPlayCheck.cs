using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Object = UnityEngine.Object;

public static class FinalLaptopPlayCheck
{
    const string KeyName = "FinalLaptopPlayCheck";
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Laboratory_Final_Art_Review.unity");
        SessionState.SetBool(KeyName,true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Resume()
    {
        if (SessionState.GetBool(KeyName,false)) EditorApplication.update += Begin;
    }

    static void Begin()
    {
        if (!EditorApplication.isPlaying || !Camera.main) return;
        EditorApplication.update -= Begin;
        SessionState.SetBool(KeyName,false);
        Object.FindFirstObjectByType<EmergencyCountdown>().StartCoroutine(RunCheck());
    }

    static IEnumerator RunCheck()
    {
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        Application.runInBackground = true;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        yield return new WaitForSeconds(1.5f);
        var camera = Camera.main;
        var sim = Object.FindFirstObjectByType<XRInteractionSimulator>();
        var rig = Object.FindFirstObjectByType<XRInputModalityManager>();
        var timer = Object.FindFirstObjectByType<EmergencyCountdown>();
        var flask = Object.FindObjectsByType<LiquidContainer>(FindObjectsSortMode.None)
            .First(x => x.CurrentVolumeMl > 0 && x.GetComponent<Rigidbody>() && x.name.Contains("flask_v2"));
        var body = flask.GetComponent<Rigidbody>();
        body.isKinematic = true;
        var glass = flask.transform.Find("Flask").GetComponent<Renderer>();
        body.position += Vector3.Lerp(camera.transform.position,timer.timeLabel.transform.position,.18f) - glass.bounds.center;
        yield return new WaitForSeconds(.2f);
        EmergencyTimerPlayCheck.CaptureView("flask-timer");
        var hand = rig.rightController.transform;
        var grab = flask.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        body.position += hand.position + hand.forward * .12f - glass.bounds.center;
        yield return new WaitForSeconds(.2f);
        body.isKinematic = false;
        var rotation = hand.rotation;
        var start = camera.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
        yield return new WaitForSeconds(.15f);
        var initialRotation = flask.transform.rotation;
        var initialPosition = flask.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.S,Key.E));
        yield return new WaitForSeconds(.5f);
        var angle = Quaternion.Angle(rotation, hand.rotation);
        var distance = Vector3.Distance(start,camera.transform.position);
        var tilt = Quaternion.Angle(initialRotation, flask.transform.rotation);
        var moved = Vector3.Distance(initialPosition, flask.transform.position);
        var held = sim.gripInput.ReadIsPerformed() && grab.isSelected;
        Debug.Log($"LAPTOP flask selected {grab.isSelected}, tilt {tilt}, moved {moved}");
        Debug.Log($"LAPTOP angle {angle}, distance {distance}, grip {held}, hand {hand.gameObject.activeInHierarchy}");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
        yield return new WaitForSeconds(.15f);
        var released = !sim.gripInput.ReadIsPerformed() && !grab.isSelected;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F8));
        yield return null;
        yield return null;
        bool restored = sim.gripInput.inputSourceMode != UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputButtonReader.InputSourceMode.ManualValue;
        Debug.Log($"LAPTOP release {released}, restored {restored}");
        InputSystem.RemoveDevice(keyboard);
        EditorApplication.Exit(held && released && restored && tilt > 20 && moved > .3f &&
                               angle > 20 && distance > .3f ? 0 : 1);
    }
}
