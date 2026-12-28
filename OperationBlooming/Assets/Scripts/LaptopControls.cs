using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// Feed the simulator before it updates the virtual devices. XRI still handles the grab.
[DefaultExecutionOrder(-30000)]
[RequireComponent(typeof(GameResultController))]
public sealed class LaptopControls : MonoBehaviour
{
    [SerializeField] private CharacterController body;
#if UNITY_EDITOR || UNITY_STANDALONE
    private XRInteractionSimulator sim;
    private GameResultController level;
    private Action restore;
    private bool holding;

    private void Start()
    {
        sim = FindFirstObjectByType<XRInteractionSimulator>();
        level = GetComponent<GameResultController>();
        if (sim && body && !XRSettings.isDeviceActive)
            EnableControls();
    }

    private void EnableControls()
    {
        var target = sim.targetedDeviceInput;
        bool point = sim.usePointAndClick;
        restore = () =>
        {
            sim.targetedDeviceInput = target;
            sim.usePointAndClick = point;
        };
        sim.usePointAndClick = false;
        foreach (var reader in new XRInputValueReader[] { sim.translateXInput, sim.translateYInput,
                     sim.translateZInput, sim.keyboardRotationDeltaInput, sim.mouseRotationDeltaInput })
        {
            var original = reader.inputSourceMode;
            restore += () => reader.inputSourceMode = original;
            reader.inputSourceMode = XRInputValueReader.InputSourceMode.ManualValue;
        }
        foreach (var reader in new[] { sim.gripInput, sim.zConstraintInput, sim.leftDeviceActionsInput })
        {
            var original = reader.inputSourceMode;
            restore += () => reader.inputSourceMode = original;
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
        }
    }

    private void OnDisable() => RestoreControls();

    private void RestoreControls()
    {
        if (sim) restore?.Invoke();
        restore = null;
    }

    private void Update()
    {
        var keys = Keyboard.current;
        if (!sim || !sim.isActiveAndEnabled || XRSettings.isDeviceActive ||
            level.Result != GameResultController.Outcome.Playing)
        {
            enabled = false;
            return;
        }
        if (keys == null) return;
        if (keys.f8Key.wasPressedThisFrame && !holding)
        {
            if (restore == null) EnableControls();
            else RestoreControls();
        }
        if (restore == null) return;

        var mouse = Mouse.current;
        bool look = keys.leftAltKey.isPressed;
        sim.targetedDeviceInput = look ? TargetedDevices.FPS | TargetedDevices.RightDevice : TargetedDevices.RightDevice;
        if (keys.gKey.wasPressedThisFrame)
        {
            holding = !holding;
            if (!holding) sim.gripInput.manualFrameCompleted = Time.frameCount;
        }
        sim.gripInput.manualPerformed = holding;

        var camera = Camera.main;
        if (camera && body.enabled && body.gameObject.activeInHierarchy)
        {
            var walk = new Vector3(keys.dKey.ReadValue() - keys.aKey.ReadValue(), 0,
                keys.wKey.ReadValue() - keys.sKey.ReadValue());
            if (walk.sqrMagnitude > 0)
                body.Move(Quaternion.Euler(0, camera.transform.eulerAngles.y, 0) *
                          walk.normalized * (1.6f * Time.deltaTime));
        }

        sim.translateXInput.manualValue = look ? 0 : .5f * (keys.rightArrowKey.ReadValue() - keys.leftArrowKey.ReadValue());
        sim.translateYInput.manualValue = look ? 0 : .5f * (keys.upArrowKey.ReadValue() - keys.downArrowKey.ReadValue());
        sim.translateZInput.manualValue = look ? 0 : .5f * (keys.pageUpKey.ReadValue() - keys.pageDownKey.ReadValue());

        float roll = look ? 0 : keys.eKey.ReadValue() - keys.qKey.ReadValue();
        sim.zConstraintInput.manualPerformed = roll != 0;
        sim.keyboardRotationDeltaInput.manualValue = Vector2.right *
            (roll * 90f * Time.deltaTime / Mathf.Max(.01f, sim.rotateXSensitivity));
        sim.mouseRotationDeltaInput.manualValue = roll == 0 && mouse != null
            ? mouse.delta.ReadValue() : Vector2.zero;
    }
#endif
}
