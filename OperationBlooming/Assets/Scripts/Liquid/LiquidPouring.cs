using System;
using UnityEngine;

[DefaultExecutionOrder(250)]
[DisallowMultipleComponent]
[RequireComponent(typeof(LiquidContainer))]
public sealed class LiquidPouring : MonoBehaviour
{
	[Range(0f, 1f)]
	[SerializeField] private float particleOpacityMultiplier = 0.2f;

	[Header("Source")]
	[SerializeField] private LiquidContainer container;
	[SerializeField] private Transform pourMouth;
	[Tooltip("Radius of the INNER opening in PourMouth local units, including its inherited scale.")]
	[Min(0.00001f)][SerializeField] private float mouthRadius = 0.03f;

	[Header("Flow")]
	[Min(0f)][SerializeField] private float maxFlowMlPerSecond = 120f;
	[Tooltip("World-space depth of liquid over the lip for maximum flow (meters).")]
	[Min(0.0001f)][SerializeField] private float fullFlowHead = 0.04f;
	[Min(0f)][SerializeField] private float startHead = 0.0001f;
	[Min(0f)][SerializeField] private float emptyToleranceMl = 0.01f;

	[Header("Receiving / collisions")]
	[SerializeField] private LayerMask hitMask;
	[Min(0.01f)][SerializeField] private float maxPourDistance = 1.2f;
	[SerializeField] private bool syncPhysicsTransforms = true;

	[Header("Optional particle stream")]
	[SerializeField] private ParticleSystem streamParticles;
	[Tooltip("Maximum particle diameter in world meters.")]
	[Min(0.0001f)][SerializeField] private float streamWidth = 0.006f;
	[Tooltip("Particles emitted per second at maximum flow.")]
	[Min(1f)][SerializeField] private float particlesPerSecond = 400f;
	[Tooltip("Visual travel speed in world meters per second.")]
	[Min(0.01f)][SerializeField] private float particleSpeed = 1.5f;

	private float particleCarry;

	[Header("Runtime diagnostics")]
	[SerializeField] private bool isPouring;
	[SerializeField] private float flowReadoutMlPerSecond;

	private void Awake()
	{
		if (container == null) container = GetComponent<LiquidContainer>();
		ConfigureParticles();
		ResetFlowReadout();
	}

	private void LateUpdate()
	{
		ResetFlowReadout();
		UpdatePouring();
		if (!isPouring) particleCarry = 0f;
	}

	private void UpdatePouring()
	{
		if (container == null || pourMouth == null || container.CurrentVolumeMl <= 0 || Time.deltaTime <= 0)
			return;
		LiquidVolumeController volume = container.VolumeController;
		if (volume == null || !volume.IsReady) return;

		// Same plane as SG_Liquid: relativeY + relativeX*Wx + relativeZ*Wz.
		Vector3 normal = new Vector3(volume.CurrentWobbleX, 1f, volume.CurrentWobbleZ);
		Vector3 lip = GetLowestLip(normal);
		float head = (volume.CurrentFillLevel - volume.GetPlaneValue(lip)) / normal.magnitude;
		// Never drain more than the amount above this lip.
		double retained = container.CapacityMl * volume.GetFractionBelowWorldPoint(lip);
		double total = container.CurrentVolumeMl;
		double drainable = Math.Max(0, total - retained);
		bool lastDrop = total <= emptyToleranceMl && retained <= 1e-9 &&
						Vector3.Dot(pourMouth.up, Vector3.up) < 0 && head >= 0;
		if (head <= startHead && !lastDrop) return;
		double flow = maxFlowMlPerSecond * Mathf.Sqrt(Mathf.Clamp01(head / fullFlowHead));
		double requested = lastDrop && maxFlowMlPerSecond > 0 ? total : Math.Min(drainable, flow * Time.deltaTime);
		if (requested <= 0) return;

		if (syncPhysicsTransforms) Physics.SyncTransforms();
		LiquidContainer receiver = FindReceiver(lip, out Vector3 end, out LiquidMixingChecker target);
		Color color = container.MixedColor;
		float opacity = container.MixedOpacity;
		double removed = target != null
			? container.PourToTarget(target, requested, out _)
			: container.PourTo(receiver, requested, out _);
		if (removed <= 0) return;

		isPouring = true;
		flowReadoutMlPerSecond = (float)(removed / Time.deltaTime);
		EmitStream(lip, end, color, opacity);
	}

	private Vector3 GetLowestLip(Vector3 planeNormal)
	{
		Vector3 right = pourMouth.TransformVector(Vector3.right * mouthRadius);
		Vector3 forward = pourMouth.TransformVector(Vector3.forward * mouthRadius);
		float a = Vector3.Dot(planeNormal, right);
		float b = Vector3.Dot(planeNormal, forward);
		float length = Mathf.Sqrt(a * a + b * b);
		if (length < 0.0000001f) return pourMouth.position + right;
		return pourMouth.position - (right * a + forward * b) / length;
	}

	private LiquidContainer FindReceiver(Vector3 lip, out Vector3 end, out LiquidMixingChecker target)
	{
		target = null;
		Vector3 start = lip + Vector3.down * 0.0001f;
		end = lip + Vector3.down * maxPourDistance;
		RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, maxPourDistance,
			hitMask, QueryTriggerInteraction.Collide);
		float closest = float.PositiveInfinity;
		Collider nearest = null;
		foreach (RaycastHit hit in hits)
		{
			if (hit.collider.transform.IsChildOf(container.transform)) continue;
			if (hit.distance >= closest) continue;
			closest = hit.distance;
			nearest = hit.collider;
			end = hit.point;
		}
		if (nearest == null) return null;
		// The closest collider blocks the stream, as before. A special target
		// does not need a LiquidContainer or LiquidReceiver.
		LiquidMixingChecker candidate = nearest.GetComponentInParent<LiquidMixingChecker>();
		if (candidate != null)
		{
			if (candidate.CanReceiveFrom(container)) target = candidate;
			return null;
		}
		LiquidReceiver receiver = nearest.GetComponent<LiquidReceiver>();
		return receiver != null ? receiver.GetReceiver(container) : null;
	}

	private void ConfigureParticles()
	{
		if (streamParticles == null) return;

		streamParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = streamParticles.main;
		main.playOnAwake = false;
		main.loop = true;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.scalingMode = ParticleSystemScalingMode.Shape;
		main.gravityModifier = 0f;
		main.simulationSpeed = 1f;
		main.startSize3D = false;
		main.stopAction = ParticleSystemStopAction.None;
		main.maxParticles = Mathf.Max(main.maxParticles, 2048);

		// The script is the only emitter. The gameplay ray is the
		// only source of information about hits and receivers.
		var emission = streamParticles.emission;
		emission.enabled = false;
		var shape = streamParticles.shape;
		shape.enabled = false;
		var collision = streamParticles.collision;
		collision.enabled = false;
	}

	private void EmitStream(Vector3 start, Vector3 end, Color color, float opacity)
	{
		if (streamParticles == null || !streamParticles.gameObject.activeInHierarchy)
			return;

		Vector3 delta = end - start;
		float distance = delta.magnitude;
		if (distance < 0.00001f) return;

		float dt = Time.deltaTime;
		float speed = Mathf.Max(0.01f, particleSpeed);
		float travelTime = distance / speed;
		Vector3 direction = delta / distance;
		float fraction = Mathf.Clamp01(flowReadoutMlPerSecond /
			Mathf.Max(0.001f, maxFlowMlPerSecond));
		float strength = Mathf.Sqrt(fraction);
		float rate = Mathf.Max(1f, particlesPerSecond) * strength;
		if (rate <= 0f) return;

		if (!streamParticles.isPlaying) streamParticles.Play(false);

		// Preserve fractional emission between frames.
		float previousCarry = particleCarry;
		float budget = previousCarry + rate * dt;
		int due = Mathf.FloorToInt(budget);
		particleCarry = budget - due;
		if (due <= 0) return;

		// Limit catch-up work after an unusually long frame.
		int first = Mathf.Max(0, due - 512);
		float diameter = Mathf.Max(0.0001f, streamWidth * strength);
		color.a = Mathf.Clamp01(
			opacity * particleOpacityMultiplier
		);

		for (int i = first; i < due; i++)
		{
			// Approximate sub-frame emission along the current path,
			// so several particles emitted in one frame do not clump.
			float age = Mathf.Max(0f, dt - (i + 1f - previousCarry) / rate);
			float remaining = travelTime - age;
			if (remaining <= 0f) continue;

			var particle = new ParticleSystem.EmitParams
			{
				position = start + direction * (speed * age),
				velocity = direction * speed,
				startLifetime = remaining,
				startSize = diameter,
				startColor = (Color32)color,
				applyShapeToPosition = false
			};
			streamParticles.Emit(particle, 1);
		}
	}

	private void ResetFlowReadout()
	{
		isPouring = false;
		flowReadoutMlPerSecond = 0f;
	}

	private void OnDisable()
	{
		ResetFlowReadout();
		particleCarry = 0f;
		if (streamParticles != null)
			streamParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
	}

	private void OnDrawGizmosSelected()
	{
		if (pourMouth == null) return;
		Gizmos.color = Color.cyan;
		Vector3 prev = pourMouth.TransformPoint(Vector3.right * mouthRadius);
		for (int i = 1; i <= 48; i++)
		{
			float angle = 2f * Mathf.PI * i / 48;
			Vector3 next = pourMouth.TransformPoint(new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * mouthRadius);
			Gizmos.DrawLine(prev, next);
			prev = next;
		}
		Vector3 lip = GetLowestLip(Vector3.up);
		Gizmos.color = Color.yellow;
		Gizmos.DrawLine(lip, lip + Vector3.down * maxPourDistance);
	}
}
