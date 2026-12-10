using System;
using System.Collections.Generic;
using UnityEngine;

// Replacement for the previous sampled volume controller.
[DefaultExecutionOrder(200)]
public class LiquidVolumeController : MonoBehaviour
{
	[Header("Liquid Object")]
	[SerializeField] private MeshFilter liquidMesh;
	[SerializeField] private Renderer liquidRenderer;
	[Header("Volume (driven by LiquidContainer if present)")]
	[Range(0f, 100f)][SerializeField] private float fillPercent = 50f;
	[Header("Calculation")]
	[Range(8, 48)][SerializeField] private int resolution = 24;
	[SerializeField] private bool useWobble = true;

	private Vector3[] samplePoints;
	private Vector3[] meshVertices;
	private float[] heights;
	private double[] prefix;
	private Vector3 cellSize;
	private Vector3 lastGradient;
	private bool ready;
	private float minHeight, maxHeight, halfWidth;
	private MaterialPropertyBlock propertyBlock;
	private static readonly int FillLevelId = Shader.PropertyToID("_FillLevel");
	private static readonly int WobbleXId = Shader.PropertyToID("_WobbleX");
	private static readonly int WobbleZId = Shader.PropertyToID("_WobbleZ");

	public float CurrentFillLevel { get; private set; }
	public float CurrentWobbleX { get; private set; }
	public float CurrentWobbleZ { get; private set; }
	public Transform LiquidTransform => liquidMesh != null ? liquidMesh.transform : null;
	public Mesh LiquidMesh => liquidMesh != null ? liquidMesh.sharedMesh : null;
	public bool IsReady => ready && isActiveAndEnabled;
	public float FillFraction => Mathf.Clamp01(fillPercent / 100f);

	private void Start()
	{
		propertyBlock = new MaterialPropertyBlock();
		if (liquidMesh == null || liquidRenderer == null || LiquidMesh == null || !LiquidMesh.isReadable)
		{
			Debug.LogError("Assign readable Liquid mesh and renderer.", this);
			enabled = false;
			return;
		}
		try
		{
			GenerateSamplePoints();
			if (samplePoints.Length == 0) throw new Exception("No interior points. Check closed cavity mesh.");
			heights = new float[samplePoints.Length];
			prefix = new double[samplePoints.Length + 1];
			Debug.Log("Liquid samples: " + samplePoints.Length, this);
		}
		catch (Exception e)
		{
			Debug.LogError("Liquid sampling failed: " + e.Message, this);
			enabled = false;
		}
	}

	private void LateUpdate()
	{
		if (heights == null) return;
		liquidRenderer.GetPropertyBlock(propertyBlock);
		CurrentWobbleX = useWobble ? propertyBlock.GetFloat(WobbleXId) : 0f;
		CurrentWobbleZ = useWobble ? propertyBlock.GetFloat(WobbleZId) : 0f;
		if (!useWobble)
		{
			propertyBlock.SetFloat(WobbleXId, 0f);
			propertyBlock.SetFloat(WobbleZId, 0f);
			liquidRenderer.SetPropertyBlock(propertyBlock);
		}
		Vector3 normal = new Vector3(CurrentWobbleX, 1f, CurrentWobbleZ);
		// Pull the world-space plane gradient back to local coordinates.
		Vector3 gradient = LiquidTransform.localToWorldMatrix.transpose.MultiplyVector(normal);
		if (!ready || (gradient - lastGradient).sqrMagnitude > 1e-14f)
		{
			RecalculateHeights(gradient);
			lastGradient = gradient;
			ready = true;
		}
		ApplyFillLevel();
	}

	private void RecalculateHeights(Vector3 gradient)
	{
		minHeight = float.PositiveInfinity;
		maxHeight = float.NegativeInfinity;
		foreach (Vector3 v in meshVertices)
		{
			float h = Vector3.Dot(v, gradient);
			minHeight = Mathf.Min(minHeight, h);
			maxHeight = Mathf.Max(maxHeight, h);
		}
		halfWidth = Mathf.Max(1e-8f, 0.5f * (Mathf.Abs(gradient.x) * cellSize.x +
					Mathf.Abs(gradient.y) * cellSize.y + Mathf.Abs(gradient.z) * cellSize.z));
		for (int i = 0; i < samplePoints.Length; i++) heights[i] = Vector3.Dot(samplePoints[i], gradient);
		Array.Sort(heights);
		prefix[0] = 0;
		for (int i = 0; i < heights.Length; i++) prefix[i + 1] = prefix[i] + heights[i];
	}

	// Approximate each occupied cell as a continuous slab along the plane normal.
	// Prefix sums permit fast CDF evaluation without stepping through all cells.
	private double RawFraction(float h)
	{
		int full = Bound(h - halfWidth, true);
		int partialEnd = Math.Max(full, Bound(h + halfWidth, false));
		int partialCount = partialEnd - full;
		double partial = (partialCount * ((double)h + halfWidth) - (prefix[partialEnd] - prefix[full])) / (2.0 * halfWidth);
		return Math.Max(0, Math.Min(1, (full + partial) / heights.Length));
	}

	private float FractionAt(float h)
	{
		if (h <= minHeight) return 0;
		if (h >= maxHeight) return 1;
		// Normalize to the actual mesh extrema to avoid tiny endpoint jumps.
		double low = RawFraction(minHeight), high = RawFraction(maxHeight);
		if (high - low < 1e-12) return 0;
		return (float)Math.Max(0, Math.Min(1, (RawFraction(h) - low) / (high - low)));
	}

	private int Bound(float value, bool upper)
	{
		int lo = 0, hi = heights.Length;
		while (lo < hi)
		{
			int m = lo + (hi - lo) / 2;
			if (heights[m] < value || (upper && heights[m] == value)) lo = m + 1;
			else hi = m;
		}
		return lo;
	}

	private void ApplyFillLevel()
	{
		if (!ready) return;
		float fraction = FillFraction;
		float epsilon = Mathf.Max(1e-7f, (maxHeight - minHeight) * 0.00001f);
		if (fraction <= 0) CurrentFillLevel = minHeight - epsilon;
		else if (fraction >= 1) CurrentFillLevel = maxHeight + epsilon;
		else
		{
			float lo = minHeight, hi = maxHeight;
			for (int i = 0; i < 20; i++)
			{
				float mid = (lo + hi) * 0.5f;
				if (FractionAt(mid) < fraction) lo = mid;
				else hi = mid;
			}
			CurrentFillLevel = (lo + hi) * 0.5f;
		}
		liquidRenderer.GetPropertyBlock(propertyBlock);
		propertyBlock.SetFloat(FillLevelId, CurrentFillLevel);
		liquidRenderer.SetPropertyBlock(propertyBlock);
	}

	public float GetPlaneValue(Vector3 worldPoint)
	{
		Vector3 p = worldPoint - LiquidTransform.position;
		return p.y + p.x * CurrentWobbleX + p.z * CurrentWobbleZ;
	}

	public float GetFractionBelowWorldPoint(Vector3 worldPoint)
	{
		return IsReady ? FractionAt(GetPlaneValue(worldPoint)) : 0;
	}

	public void SetFillPercent(float percent)
	{
		fillPercent = Mathf.Clamp(percent, 0f, 100f);
		// Re-use cached orientation. Pouring runs after all volume LateUpdates.
		if (IsReady) ApplyFillLevel();
	}
	public float GetFillPercent() => fillPercent;

	private void GenerateSamplePoints()
	{
		Mesh mesh = LiquidMesh;
		meshVertices = mesh.vertices;
		int[] triangles = mesh.triangles;
		Bounds bounds = mesh.bounds;
		if (bounds.size.x <= 0 || bounds.size.y <= 0 || bounds.size.z <= 0)
			throw new Exception("Degenerate cavity bounds.");
		int res = Mathf.Clamp(resolution, 8, 48);
		cellSize = bounds.size / res;
		var points = new List<Vector3>();
		var intersections = new List<float>();
		float mergeTolerance = Mathf.Max(1e-10f, bounds.size.x * 1e-7f);
		for (int iy = 0; iy < res; iy++)
			for (int iz = 0; iz < res; iz++)
			{
				// Small deterministic jitter avoids rays exactly on shared triangle edges.
				float y = bounds.min.y + (iy + 0.5f + 0.00031f) * cellSize.y;
				float z = bounds.min.z + (iz + 0.5f + 0.00073f) * cellSize.z;
				intersections.Clear();
				for (int t = 0; t < triangles.Length; t += 3)
					if (TryIntersectX(y, z, meshVertices[triangles[t]], meshVertices[triangles[t + 1]],
						meshVertices[triangles[t + 2]], out float x)) intersections.Add(x);
				intersections.Sort();
				int count = 0;
				for (int i = 0; i < intersections.Count; i++)
					if (count == 0 || Mathf.Abs(intersections[i] - intersections[count - 1]) > mergeTolerance)
						intersections[count++] = intersections[i];
				// An odd number of intersections is not a valid closed scanline.
				if ((count & 1) != 0) continue;
				int crossing = 0;
				for (int ix = 0; ix < res; ix++)
				{
					float x = bounds.min.x + (ix + 0.5f) * cellSize.x;
					while (crossing < count && intersections[crossing] < x) crossing++;
					if ((crossing & 1) != 0) points.Add(new Vector3(x, y, z));
				}
			}
		samplePoints = points.ToArray();
	}

	private static bool TryIntersectX(float y, float z, Vector3 a, Vector3 b, Vector3 c, out float x)
	{
		x = 0;
		double by = (double)b.y - a.y, bz = (double)b.z - a.z;
		double cy = (double)c.y - a.y, cz = (double)c.z - a.z;
		double det = by * cz - cy * bz;
		if (Math.Abs(det) < 1e-20) return false;
		double py = (double)y - a.y, pz = (double)z - a.z;
		double u = (py * cz - cy * pz) / det, v = (by * pz - py * bz) / det;
		if (u < -1e-9 || v < -1e-9 || u + v > 1.0 + 1e-9) return false;
		x = (float)(a.x + u * ((double)b.x - a.x) + v * ((double)c.x - a.x));
		return true;
	}
}
