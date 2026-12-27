using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(LiquidVolumeController), typeof(LiquidAppearance))]
public sealed class LiquidContainer : MonoBehaviour
{
	[Header("Capacity / initial contents (ml)")]
	[Min(0.001f)][SerializeField] private float capacityMl = 500f;
	[SerializeField] private LiquidDefinition initialLiquid;
	[Min(0f)][SerializeField] private float initialVolumeMl = 250f;

	[Header("Visual controllers")]
	[SerializeField] private LiquidVolumeController volumeController;
	[SerializeField] private LiquidAppearance appearance;

	[Header("Runtime diagnostics (do not edit)")]
	[SerializeField] private float currentVolumeReadout;
	[SerializeField] private float spilledVolumeReadout;
	[SerializeField] private float appliedVolumeReadout;
	[SerializeField] private List<LiquidAmount> compositionReadout = new List<LiquidAmount>();
	[SerializeField] private Color mixedColorReadout;
	[SerializeField] private float mixedOpacityReadout;

	private sealed class Portion
	{
		public LiquidDefinition Type;
		public double Ml;
	}

	private readonly List<Portion> portions = new List<Portion>();
	private readonly Dictionary<LiquidDefinition, double> spilledByType = new Dictionary<LiquidDefinition, double>();
	public double CapacityMl => Math.Max(0.001, capacityMl);
	public double CurrentVolumeMl
	{
		get
		{
			double sum = 0;
			foreach (Portion p in portions) sum += p.Ml;
			return sum;
		}
	}
	public double FreeCapacityMl => Math.Max(0, CapacityMl - CurrentVolumeMl);
	public double SpilledMl { get; private set; }
	public double AppliedMl { get; private set; }
	private readonly List<LiquidAmount> appliedSample = new List<LiquidAmount>();
	public Color MixedColor { get; private set; } = Color.clear;
	public float MixedOpacity { get; private set; }
	public LiquidVolumeController VolumeController => volumeController;

	private void Awake()
	{
		if (volumeController == null) volumeController = GetComponent<LiquidVolumeController>();
		if (appearance == null) appearance = GetComponent<LiquidAppearance>();
		portions.Clear();
		spilledByType.Clear();
		SpilledMl = 0;
		AppliedMl = 0;
		if (initialLiquid != null && initialVolumeMl > 0)
			AddPortion(initialLiquid, Math.Min(initialVolumeMl, CapacityMl));
		else if (initialVolumeMl > 0)
			Debug.LogWarning("Initial liquid is not assigned. Container starts empty.", this);
		RefreshVisuals();
	}

	private void AddPortion(LiquidDefinition type, double ml)
	{
		if (ml <= 0) return;
		foreach (Portion p in portions)
		{
			if (p.Type != type) continue;
			p.Ml += ml;
			return;
		}
		portions.Add(new Portion { Type = type, Ml = ml });
	}

	public double GetAmount(LiquidDefinition type)
	{
		foreach (Portion p in portions)
			if (p.Type == type) return p.Ml;
		return 0;
	}

	// A snapshot of the actual contents, not a history of pour attempts.
	[Serializable]
	public struct LiquidAmount
	{
		public LiquidDefinition type;
		public double ml;

		public LiquidAmount(LiquidDefinition type, double ml)
		{
			this.type = type;
			this.ml = ml;
		}
	}

	// Reuses the caller's list; does not expose mutable internal portions.
	public void CopyCompositionTo(List<LiquidAmount> destination)
	{
		if (destination == null)
			throw new ArgumentNullException(nameof(destination));

		destination.Clear();
		foreach (Portion p in portions)
		{
			if (p.Ml > 0)
				destination.Add(new LiquidAmount(p.Type, p.Ml));
		}
	}

	public double GetSpilledAmount(LiquidDefinition type)
	{
		return type != null && spilledByType.TryGetValue(type, out double ml) ? ml : 0;
	}

	// External filling: returns accepted volume. Caller retains any remainder.
	public double AddLiquid(LiquidDefinition type, double requestedMl)
	{
		if (type == null || double.IsNaN(requestedMl) || requestedMl <= 0) return 0;
		double accepted = Math.Min(requestedMl, FreeCapacityMl);
		AddPortion(type, accepted);
		if (accepted > 0) RefreshVisuals();
		return accepted;
	}

	// Physical pour: what leaves the source is either received or spilled.
	// A null receiver means the entire removed amount is spilled.
	public double PourTo(LiquidContainer receiver, double requestedMl, out double receivedMl)
	{
		return Transfer(receiver, null, requestedMl, out receivedMl);
	}

	// Applies liquid to a non-container target. Applied volume is not spill.
	public double PourToTarget(LiquidMixingChecker target, double requestedMl, out double appliedMl)
	{
		return Transfer(null, target, requestedMl, out appliedMl);
	}

	private double Transfer(LiquidContainer receiver, LiquidMixingChecker target,
		double requestedMl, out double receivedMl)
	{
		receivedMl = 0;
		appliedSample.Clear();
		bool applying = target != null && target.CanReceiveFrom(this);
		if (receiver == this || double.IsNaN(requestedMl) || requestedMl <= 0) return 0;
		double total = CurrentVolumeMl;
		if (total <= 0) return 0;

		double requested = Math.Min(requestedMl, total);
		double takeFraction = requested / total;
		double accepted = applying ? requested : (receiver != null ? Math.Min(requested, receiver.FreeCapacityMl) : 0);
		double receiveFraction = accepted / requested;
		double removed = 0;

		// The mixture is homogeneous. Take the same fraction of each ingredient.
		for (int i = portions.Count - 1; i >= 0; i--)
		{
			Portion p = portions[i];
			double taken = Math.Min(p.Ml, p.Ml * takeFraction);
			double given = Math.Min(taken, taken * receiveFraction);
			p.Ml -= taken;
			removed += taken;
			if (receiver != null && given > 0)
			{
				receiver.AddPortion(p.Type, given);
				receivedMl += given;
			}
			else if (applying && given > 0)
			{
				appliedSample.Add(new LiquidAmount(p.Type, given));
				receivedMl += given;
			}
			double lost = taken - given;
			if (lost > 0)
			{
				spilledByType.TryGetValue(p.Type, out double oldSpill);
				spilledByType[p.Type] = oldSpill + lost;
			}
			if (p.Ml <= 0) portions.RemoveAt(i);
		}

		SpilledMl += Math.Max(0, removed - receivedMl);
		if (applying) AppliedMl += receivedMl;
		RefreshVisuals();
		if (receiver != null && receivedMl > 0) receiver.RefreshVisuals();
		if (applying && receivedMl > 0)
			target.ReceivePour(this, appliedSample);
		return removed;
	}

	// Explicit discard, counted in spilled volume.
	public double Empty()
	{
		return PourTo(null, CurrentVolumeMl, out _);
	}

	private void RefreshVisuals()
	{
		double total = CurrentVolumeMl;
		float r = 0, g = 0, b = 0, opacity = 0;
		if (total > 0)
		{
			foreach (Portion p in portions)
			{
				float w = (float)(p.Ml / total);
				r += p.Type.color.r * w;
				g += p.Type.color.g * w;
				b += p.Type.color.b * w;
				opacity += p.Type.opacity * w;
			}
			MixedColor = new Color(r, g, b, 1f);
			MixedOpacity = Mathf.Clamp01(opacity);
		}
		else
		{
			MixedColor = Color.clear;
			MixedOpacity = 0;
		}
		currentVolumeReadout = (float)total;
		spilledVolumeReadout = (float)SpilledMl;
		appliedVolumeReadout = (float)AppliedMl;
		CopyCompositionTo(compositionReadout);
		mixedColorReadout = MixedColor;
		mixedOpacityReadout = MixedOpacity;
		if (volumeController != null)
			volumeController.SetFillPercent((float)(100.0 * total / CapacityMl));
		if (appearance != null)
			appearance.SetAppearance(MixedColor, MixedOpacity);
	}

	[ContextMenu("Test / Add 50 ml of initial liquid")]
	private void TestAdd()
	{
		if (Application.isPlaying) AddLiquid(initialLiquid, 50);
	}

	[ContextMenu("Test / Empty and record spill")]
	private void TestEmpty()
	{
		if (Application.isPlaying) Empty();
	}
}
