using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(SpriteRenderer))]
public sealed class SatanMovement : MonoBehaviour
{
    private const int DestinationAttempts = 12;
    private const float MinimumRouteLength = 0.25f;
    private const float CollisionClearance = 0.025f;

    [SerializeField, Min(MinimumRouteLength)] private float roamRadius = 1.2f;
    [SerializeField, Min(0f)] private float pauseDuration = 0.3f;

    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private SpriteRenderer sprite;
    private ContactFilter2D solidColliders;
    private AriMovement ari;
    private Vector2 home;
    private Vector2 destination;
    private float nextMoveTime;

    private void Start()
    {
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<CircleCollider2D>();
        sprite = GetComponent<SpriteRenderer>();
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
        ari = FindAnyObjectByType<AriMovement>();
        home = destination = body.position;
    }

    private void FixedUpdate()
    {
        if ((ari && ari.BlocksCombat) || Time.fixedTime < nextMoveTime)
            return;

        float speed = (ari ? ari.MoveSpeed : AriMovement.DefaultMoveSpeed) / 3f;
        if (speed <= 0f)
            return;

        Vector2 position = body.position;
        if (position == destination && !TryChooseDestination(position))
        {
            PauseAt(position);
            return;
        }

        Vector2 delta = destination - position;
        float distance = delta.magnitude;
        Vector2 direction = delta / distance;
        float step = Mathf.Min(distance, speed * Time.fixedDeltaTime);
        if (IsBlocked(direction, step))
        {
            PauseAt(position);
            return;
        }

        if (Mathf.Abs(direction.x) > 0.001f)
            sprite.flipX = direction.x < 0f;

        Vector2 nextPosition = step >= distance ? destination : position + direction * step;
        body.MovePosition(nextPosition);
        if (step >= distance)
            PauseAt(nextPosition);
    }

    private bool TryChooseDestination(Vector2 position)
    {
        for (int attempt = 0; attempt < DestinationAttempts; attempt++)
        {
            Vector2 candidate = home + Random.insideUnitCircle * roamRadius;
            Vector2 delta = candidate - position;
            float distance = delta.magnitude;
            if (distance < MinimumRouteLength || IsBlocked(delta / distance, distance))
                continue;

            destination = candidate;
            return true;
        }

        return false;
    }

    private bool IsBlocked(Vector2 direction, float distance) =>
        bodyCollider.Cast(direction, solidColliders, hits, distance + CollisionClearance) > 0;

    private void PauseAt(Vector2 position)
    {
        destination = position;
        nextMoveTime = Time.fixedTime + pauseDuration;
    }
}
