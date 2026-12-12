using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class SatanAttack : MonoBehaviour
{
    [SerializeField] private SatanProjectile projectile;
    [SerializeField] private SatanProjectile.Kind attackKind = SatanProjectile.Kind.Fireball;
    [SerializeField, Min(0.1f)] private float detectionRadius = 3.2f;
    [SerializeField, Min(0.1f)] private float attackInterval = 2f;

    private readonly List<RaycastHit2D> hits = new();
    private ContactFilter2D solidColliders;
    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private AriMovement ari;
    private Rigidbody2D ariBody;
    private float nextAttackTime;
    private int remainingHits = 3;
    private float defeatTime;
    private SpriteRenderer sprite;

    internal void TakeHit()
    {
        if (remainingHits == 0)
            return;

        remainingHits--;
        if (remainingHits > 0)
            return;

        GetComponent<CircleCollider2D>().enabled = false;
        GetComponent<CapsuleCollider2D>().enabled = false;
        GetComponent<SatanMovement>().enabled = false;
        sprite = GetComponent<SpriteRenderer>();
        defeatTime = Time.time + .5f;
        sprite.forceRenderingOff = true;
    }

    private void Start()
    {
        bodyCollider = GetComponent<CircleCollider2D>();
        body = bodyCollider.attachedRigidbody;
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
        ari = FindAnyObjectByType<AriMovement>();
        if (ari)
            ariBody = ari.GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (remainingHits == 0)
        {
            if (Time.time >= defeatTime)
                Destroy(gameObject);
            else
                sprite.forceRenderingOff = Mathf.CeilToInt((defeatTime - Time.time) * 12f) % 2 == 0;
            return;
        }

        if (!ari || !ari.isActiveAndEnabled || ari.BlocksCombat || Time.time < nextAttackTime)
            return;

        Vector2 origin = body ? body.position : (Vector2)transform.position;
        Vector2 target = ariBody.position;
        Vector2 offset = target - origin;
        float distanceSquared = offset.sqrMagnitude;
        if (distanceSquared < 0.0001f || distanceSquared > detectionRadius * detectionRadius)
            return;

        Physics2D.Linecast(origin, target, solidColliders, hits);
        foreach (var hit in hits)
        {
            if (hit.collider == bodyCollider)
                continue;
            if (hit.rigidbody != ariBody)
                return;
            break;
        }

        var shot = Instantiate(projectile, new Vector3(origin.x, origin.y, transform.position.z), Quaternion.identity);
        shot.Launch(attackKind, offset.normalized, ari, bodyCollider);
        nextAttackTime = Time.time + attackInterval;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.25f, 0.55f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
