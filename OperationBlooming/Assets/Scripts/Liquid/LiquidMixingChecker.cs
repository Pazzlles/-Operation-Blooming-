using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Attach to the special object, NOT to the mixing bowl.
[DisallowMultipleComponent]
public sealed class LiquidMixingChecker : MonoBehaviour
{
	public enum MixStatus { Idle, Receiving, Correct, Incorrect, NotConfigured }

	[Header("Special target")]
	[SerializeField] private LiquidContainer mixingBowl;
	[SerializeField] private LiquidRecipe recipe;
	[Tooltip("Minimum applied volume before checking. Does not specify ingredient ratios.")]
	[Min(0.000001f)][SerializeField] private float minSampleMl = 1f;
	[Tooltip("A pause this long starts a new attempt on the next hit.")]
	[Min(0.01f)][SerializeField] private float newAttemptDelay = 0.4f;

	[Header("Result events")]
	[SerializeField] private UnityEvent onCorrect = new UnityEvent();
	[SerializeField] private UnityEvent onIncorrect = new UnityEvent();

	[Header("Runtime diagnostics")]
	[SerializeField] private MixStatus status;
	[SerializeField] private double receivedVolumeMl;
	[SerializeField]
	private List<LiquidContainer.LiquidAmount> receivedComposition =
		new List<LiquidContainer.LiquidAmount>();
	[SerializeField]
	private List<LiquidDefinition> missingIngredients =
		new List<LiquidDefinition>();
	[SerializeField]
	private List<LiquidDefinition> unexpectedIngredients =
		new List<LiquidDefinition>();

	private bool attemptStarted;
	private bool resultReported;
	private float lastHitTime;

	public MixStatus Status => status;
	public bool IsCorrect => status == MixStatus.Correct;
	public double ReceivedVolumeMl => receivedVolumeMl;
	public IReadOnlyList<LiquidContainer.LiquidAmount> ReceivedComposition => receivedComposition;
	public IReadOnlyList<LiquidDefinition> MissingIngredients => missingIngredients;
	public IReadOnlyList<LiquidDefinition> UnexpectedIngredients => unexpectedIngredients;

	private void OnEnable()
	{
		ResetAttempt();
	}

	// Only the assigned mixing bowl is accepted. A normal flask cannot submit.
	public bool CanReceiveFrom(LiquidContainer source)
	{
		return isActiveAndEnabled && mixingBowl != null && source == mixingBowl;
	}

	public void SetRecipe(LiquidRecipe newRecipe)
	{
		recipe = newRecipe;
		ResetAttempt();
	}

	// Called synchronously by the physical transfer, with the actual applied
	// volume of each ingredient. Never hold the sender's reusable list.
	public void ReceivePour(LiquidContainer source,
		IReadOnlyList<LiquidContainer.LiquidAmount> sample)
	{
		if (!CanReceiveFrom(source) || sample == null || sample.Count == 0) return;

		double addedMl = 0;
		foreach (LiquidContainer.LiquidAmount part in sample)
			if (part.ml > 0 && !double.IsInfinity(part.ml)) addedMl += part.ml;
		if (addedMl <= 0) return;

		float now = Time.time;
		// A different mixture is a new submission, even without a pause.
		if (!attemptStarted || now - lastHitTime >= Mathf.Max(0.01f, newAttemptDelay) ||
			!SameIngredientSet(sample))
		{
			ResetAttempt();
			attemptStarted = true;
		}

		lastHitTime = now;
		foreach (LiquidContainer.LiquidAmount part in sample)
		{
			if (part.ml > 0 && !double.IsInfinity(part.ml))
				AddReceived(part);
		}
		receivedVolumeMl += addedMl;

		// Once per continuous pour of the same mixture; not once per frame.
		if (resultReported) return;
		status = MixStatus.Receiving;
		if (receivedVolumeMl < Math.Max(0.000001, minSampleMl)) return;

		if (recipe == null || !recipe.IsValid())
		{
			status = MixStatus.NotConfigured;
			resultReported = true;
			Debug.LogWarning("Liquid recipe is missing or invalid.", this);
			return;
		}

		foreach (LiquidDefinition required in recipe.RequiredLiquids)
			if (!HasReceived(required))
				missingIngredients.Add(required);

		foreach (LiquidContainer.LiquidAmount part in receivedComposition)
			if (!recipe.Contains(part.type))
				unexpectedIngredients.Add(part.type);

		resultReported = true;
		if (missingIngredients.Count == 0 && unexpectedIngredients.Count == 0)
		{
			status = MixStatus.Correct;
			onCorrect.Invoke();
		}
		else
		{
			status = MixStatus.Incorrect;
			onIncorrect.Invoke();
		}
	}

	private bool HasReceived(LiquidDefinition type)
	{
		foreach (LiquidContainer.LiquidAmount part in receivedComposition)
			if (part.type == type) return true;
		return false;
	}

	private bool SameIngredientSet(IReadOnlyList<LiquidContainer.LiquidAmount> sample)
	{
		// The sender supplies at most one entry per ingredient.
		if (sample.Count != receivedComposition.Count) return false;
		foreach (LiquidContainer.LiquidAmount part in sample)
			if (!HasReceived(part.type)) return false;
		return true;
	}

	private void AddReceived(LiquidContainer.LiquidAmount part)
	{
		for (int i = 0; i < receivedComposition.Count; i++)
		{
			LiquidContainer.LiquidAmount existing = receivedComposition[i];
			if (existing.type != part.type) continue;
			existing.ml += part.ml;
			receivedComposition[i] = existing;
			return;
		}
		receivedComposition.Add(part);
	}

	// Use this for a manual reset or when beginning the next task.
	public void ResetAttempt()
	{
		attemptStarted = false;
		resultReported = false;
		lastHitTime = 0f;
		receivedVolumeMl = 0;
		receivedComposition.Clear();
		missingIngredients.Clear();
		unexpectedIngredients.Clear();
		status = MixStatus.Idle;
	}
}
