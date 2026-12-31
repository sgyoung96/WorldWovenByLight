using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class LightFragmentPickup : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D other) => TryCollect(other);
    private void OnTriggerStay2D(Collider2D other) => TryCollect(other);

    private void TryCollect(Collider2D other)
    {
        if (!isActiveAndEnabled || !other.attachedRigidbody ||
            !other.attachedRigidbody.TryGetComponent<AriMovement>(out var ari) ||
            !ari.TryCollectDroppedLightFragment())
            return;

        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
