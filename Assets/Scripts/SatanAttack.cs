using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
public sealed class SatanAttack : MonoBehaviour
{
    private const int MaxHp = 30;
    private const float StaggerDuration = .3f;

    [SerializeField] private SatanProjectile projectile;
    [SerializeField] private LightFragmentPickup lightFragmentDrop;
    [SerializeField] private SatanProjectile.Kind attackKind = SatanProjectile.Kind.Fireball;
    [SerializeField, Min(0.1f)] private float detectionRadius = 3.2f;
    [SerializeField, Min(0.1f)] private float attackInterval = 2f;

    private readonly List<RaycastHit2D> hits = new();
    private ContactFilter2D solidColliders;
    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private SatanMovement movement;
    private AriMovement ari;
    private Rigidbody2D ariBody;
    private float nextAttackTime;
    private float staggerUntil;
    private int hp = MaxHp;

    internal bool IsStaggered => Time.time < staggerUntil;

    internal bool TryTakeDamage(int damage, Vector2 hitDirection)
    {
        if (!isActiveAndEnabled || hp == 0)
            return false;

        hp = Mathf.Max(0, hp - damage);
        if (hp > 0)
        {
            staggerUntil = Time.time + StaggerDuration;
            if (movement && movement.isActiveAndEnabled)
                movement.BeginKnockback(hitDirection);
        }
        else
        {
            if (lightFragmentDrop)
                Instantiate(lightFragmentDrop, transform.position, Quaternion.identity);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
        return true;
    }

    private void Start()
    {
        bodyCollider = GetComponent<CircleCollider2D>();
        body = bodyCollider.attachedRigidbody;
        movement = GetComponent<SatanMovement>();
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
        ari = FindAnyObjectByType<AriMovement>();
        if (ari)
            ariBody = ari.GetComponent<Rigidbody2D>();
    }

    private void Update()
    {
        if (IsStaggered || !ari || !ari.isActiveAndEnabled || ari.BlocksCombat || Time.time < nextAttackTime)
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
