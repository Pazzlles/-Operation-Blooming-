using UnityEngine;

[DisallowMultipleComponent]
public sealed class LiquidReceiver : MonoBehaviour
{
    [SerializeField] private LiquidContainer container;
    [Tooltip("Local +Y must point out of the opening. 0.35 allows roughly 70 degrees of tilt.")]
    [Range(0f, 1f)] [SerializeField] private float minUpDot = 0.35f;

    private void Awake()
    {
        if (container == null) container = GetComponentInParent<LiquidContainer>();
    }

    public LiquidContainer GetReceiver(LiquidContainer source)
    {
        if (!isActiveAndEnabled || container == null || container == source || !container.isActiveAndEnabled)
            return null;
        return Vector3.Dot(transform.up, Vector3.up) >= minUpDot ? container : null;
    }
}
