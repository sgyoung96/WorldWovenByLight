using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
public sealed class SatanProjectile : MonoBehaviour
{
    internal enum Kind
    {
        Fireball,
        Crescent,
        Crystal
    }

    private static readonly int Fireball = Animator.StringToHash("Base Layer.Fireball");
    private static readonly int Crescent = Animator.StringToHash("Base Layer.Crescent");
    private static readonly int Crystal = Animator.StringToHash("Base Layer.Crystal");

    [SerializeField] private Animator animator;
    [SerializeField, Min(0.1f)] private float speed = 4.2f;
    [SerializeField, Min(0.1f)] private float lifetime = 1.4f;

    private readonly List<RaycastHit2D> hits = new();
    private ContactFilter2D solidColliders;
    private Rigidbody2D body;
    private CircleCollider2D hitbox;
    private Collider2D caster;
    private AriMovement target;
    private Vector2 direction;
    private float remainingLife;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<CircleCollider2D>();
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
    }

    internal void Launch(Kind kind, Vector2 heading, AriMovement ari, Collider2D owner)
    {
        caster = owner;
        target = ari;
        direction = heading;
        remainingLife = lifetime;
        Physics2D.IgnoreCollision(hitbox, caster);

        Transform visual = animator.transform;
        if (kind == Kind.Crystal)
            visual.localPosition = Vector3.zero;
        else
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg);

        int state = kind switch
        {
            Kind.Fireball => Fireball,
            Kind.Crescent => Crescent,
            _ => Crystal
        };
        animator.Play(state, 0, 0f);
    }

    private void FixedUpdate()
    {
        if (!target || !caster || !caster.isActiveAndEnabled)
        {
            Destroy(gameObject);
            return;
        }

        bool paused = target.BlocksCombat;
        animator.speed = paused ? 0f : 1f;
        if (paused)
            return;

        float elapsed = Mathf.Min(Time.fixedDeltaTime, remainingLife);
        float distance = speed * elapsed;
        // Sweep the hitbox as well so thin walls are detected between physics steps.
        hitbox.Cast(direction, solidColliders, hits, distance);
        foreach (var hit in hits)
        {
            if (!CanHit(hit.collider))
                continue;

            ResolveHit(hit.collider);
            return;
        }

        body.MovePosition(body.position + direction * distance);
        remainingLife -= elapsed;
        if (remainingLife <= 0f)
            Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isActiveAndEnabled && target && !target.BlocksCombat && CanHit(other))
            ResolveHit(other);
    }

    private void ResolveHit(Collider2D other)
    {
        if (other.attachedRigidbody && other.attachedRigidbody.gameObject == target.gameObject)
        {
            HitAri(target);
            return;
        }

        Despawn();
    }

    internal void HitAri(AriMovement ari)
    {
        if (!isActiveAndEnabled || ari != target)
            return;

        if (!ari.AttackOverlaps(hitbox))
            ari.TakeHit(body.position);

        Despawn();
    }

    internal void Despawn()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private bool CanHit(Collider2D other) => other != hitbox && other != caster && !other.isTrigger;
}
