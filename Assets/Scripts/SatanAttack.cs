using UnityEngine;

public sealed class SatanAttack : MonoBehaviour
{
    [SerializeField] private SatanProjectile projectile;
    [SerializeField, Min(0.1f)] private float detectionRadius = 3.2f;
    [SerializeField, Min(0.1f)] private float attackInterval = 2f;

    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private ContactFilter2D solidColliders;
    private AriMovement ari;
    private Rigidbody2D ariBody;
    private float nextAttackTime;
    private SatanProjectile.Kind nextAttack;

    private void Start()
    {
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
        ari = FindAnyObjectByType<AriMovement>();
        if (ari)
            ariBody = ari.GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (!ari || !ari.isActiveAndEnabled || ari.BlocksCombat || Time.time < nextAttackTime)
            return;

        Vector2 origin = transform.position;
        Vector2 target = ariBody.position;
        Vector2 offset = target - origin;
        float distanceSquared = offset.sqrMagnitude;
        if (distanceSquared < 0.0001f || distanceSquared > detectionRadius * detectionRadius)
            return;

        if (Physics2D.Linecast(origin, target, solidColliders, hits) > 0 && hits[0].rigidbody != ariBody)
            return;

        var shot = Instantiate(projectile, transform.position, Quaternion.identity);
        shot.Launch(nextAttack, offset.normalized, ari);
        nextAttack = nextAttack == SatanProjectile.Kind.Crystal ? SatanProjectile.Kind.Fireball : nextAttack + 1;
        nextAttackTime = Time.time + attackInterval;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.25f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
