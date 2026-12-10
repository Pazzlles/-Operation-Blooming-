using UnityEngine;

[CreateAssetMenu(fileName = "NewLiquid", menuName = "Liquids/Liquid Definition")]
public sealed class LiquidDefinition : ScriptableObject
{
    public string displayName = "Liquid";
    public Color color = Color.white;
    // This is alpha: 0 = invisible, 1 = opaque.
    [Range(0f, 1f)] public float opacity = 0.8f;
}
