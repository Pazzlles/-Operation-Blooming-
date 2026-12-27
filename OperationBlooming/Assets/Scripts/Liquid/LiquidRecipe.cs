using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewLiquidRecipe", menuName = "Liquids/Liquid Recipe")]
public sealed class LiquidRecipe : ScriptableObject
{
	// Keep the original field name so already-created recipe assets retain their list.
	[SerializeField]
	private List<LiquidDefinition> requiredLiquids =
		new List<LiquidDefinition>();

	public IReadOnlyList<LiquidDefinition> RequiredLiquids => requiredLiquids;

	public bool IsValid()
	{
		if (requiredLiquids == null || requiredLiquids.Count == 0) return false;
		for (int i = 0; i < requiredLiquids.Count; i++)
		{
			if (requiredLiquids[i] == null) return false;
			for (int j = 0; j < i; j++)
				if (requiredLiquids[i] == requiredLiquids[j]) return false;
		}
		return true;
	}

	public bool Contains(LiquidDefinition liquid)
	{
		return liquid != null && requiredLiquids != null &&
			requiredLiquids.Contains(liquid);
	}
}
