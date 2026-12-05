using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class PrismProximity : MonoBehaviour
{
    [SerializeField] private string proximityTextKey;
    [SerializeField, HideInInspector] private string proximityText;

    public string ProximityText =>
        string.IsNullOrEmpty(proximityTextKey) ? proximityText : SystemText.Get(proximityTextKey);
}
