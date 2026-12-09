using UnityEngine;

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
    [SerializeField, Min(0.01f)] private float hitRadius = 0.13f;

    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private ContactFilter2D solidColliders;
    private AriMovement target;
    private Vector2 direction;
    private float remainingLife;

    internal void Launch(Kind kind, Vector2 heading, AriMovement ari)
    {
        target = ari;
        direction = heading;
        remainingLife = lifetime;
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;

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

    private void Update()
    {
        if (!target)
        {
            Destroy(gameObject);
            return;
        }

        bool paused = target.BlocksCombat;
        animator.speed = paused ? 0f : 1f;
        if (paused)
            return;

        float elapsed = Mathf.Min(Time.deltaTime, remainingLife);
        float distance = speed * elapsed;
        if (Physics2D.CircleCast(transform.position, hitRadius, direction, solidColliders, hits, distance) > 0)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += (Vector3)(direction * distance);
        remainingLife -= elapsed;
        if (remainingLife <= 0f)
            Destroy(gameObject);
    }
}
