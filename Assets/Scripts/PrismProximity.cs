using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class PrismProximity : MonoBehaviour
{
    [SerializeField] private string proximityText;

    public string ProximityText => proximityText;
}
