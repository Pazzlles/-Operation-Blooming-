using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

// LiquidPouring runs at 250. Resolve a timeout only after the last pour of this frame.
[DefaultExecutionOrder(500)]
[RequireComponent(typeof(GameResultUI))]
public sealed class GameResultController : MonoBehaviour
{
    public enum Outcome { Playing, Won, LostByRecipe, LostByTimeout }

    [SerializeField] private EmergencyCountdown timer;
    [SerializeField] private SirenSound siren;
    [SerializeField] private ClockTick ticking;
    [SerializeField] private UnityEvent onVictory = new();
    [SerializeField] private UnityEvent onRecipeDefeat = new();
    [SerializeField] private UnityEvent onTimeoutDefeat = new();

    public Outcome Result { get; private set; }
    private float previousTimeScale;
    private bool paused;

    private void LateUpdate()
    {
        if (Result == Outcome.Playing && timer.HasFinished)
            Finish(Outcome.LostByTimeout, onTimeoutDefeat);
    }

    public void Win() => Finish(Outcome.Won, onVictory);
    public void LoseByRecipe() => Finish(Outcome.LostByRecipe, onRecipeDefeat);

    private void Finish(Outcome outcome, UnityEvent notification)
    {
        if (Result != Outcome.Playing) return;
        Result = outcome;
        timer.StopCountdown();
        if (siren != null) FadeTimerSound(siren, siren.audioSource);
        if (ticking != null) FadeTimerSound(ticking, ticking.audioSource);

        // The controller rays update even when the interaction manager is disabled.
        foreach (var rig in FindObjectsByType<XRInputModalityManager>(FindObjectsSortMode.None))
        {
            rig.enabled = false;
            if (rig.leftController) rig.leftController.SetActive(false);
            if (rig.rightController) rig.rightController.SetActive(false);
            if (rig.leftHand) rig.leftHand.SetActive(false);
            if (rig.rightHand) rig.rightHand.SetActive(false);
        }
        foreach (var manager in FindObjectsByType<XRInteractionManager>(FindObjectsSortMode.None))
            manager.enabled = false;
        foreach (var provider in FindObjectsByType<LocomotionProvider>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            provider.enabled = false;

        GetComponent<GameResultUI>().Show(outcome, timer, PauseSimulation);
        notification.Invoke();
    }

    private void FadeTimerSound(MonoBehaviour owner, AudioSource source)
    {
        owner.StopAllCoroutines();
        if (source != null) StartCoroutine(FadeOut(source));
    }

    private static IEnumerator FadeOut(AudioSource source)
    {
        const float duration = 1.2f;
        float volume = source.volume;
        float start = Time.unscaledTime;
        while (Time.unscaledTime - start < duration)
        {
            source.volume = Mathf.SmoothStep(volume, 0f, (Time.unscaledTime - start) / duration);
            yield return null;
        }
        source.volume = 0f;
        source.Stop();
    }

    private void PauseSimulation()
    {
        previousTimeScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0f;
    }

    private void OnDestroy()
    {
        if (paused) Time.timeScale = previousTimeScale;
    }
}
