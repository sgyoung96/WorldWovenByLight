using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(Animator))]
public sealed class SatanMovement : MonoBehaviour
{
    private const float AriSpeedRatio = 0.05f;
    private const float MinimumRouteLength = 0.25f;
    private const float CollisionClearance = 0.025f;
    private const float KnockbackDistance = 0.24f;
    private const float KnockbackSpeed = 2.4f;

    private static readonly (Vector2 Direction, int State)[] Routes =
    {
        (Vector2.down, Animator.StringToHash("Base Layer.Walk_Down")),
        (Vector2.up, Animator.StringToHash("Base Layer.Walk_Up")),
        (Vector2.left, Animator.StringToHash("Base Layer.Walk_Left")),
        (Vector2.right, Animator.StringToHash("Base Layer.Walk_Right"))
    };

    [SerializeField, Min(MinimumRouteLength)] private float roamRadius = 1.2f;
    [SerializeField, Min(0f)] private float pauseDuration = 0.3f;

    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private Rigidbody2D body;
    private CircleCollider2D bodyCollider;
    private Animator animator;
    private ContactFilter2D solidColliders;
    private AriMovement ari;
    private SatanAttack combat;
    private Vector2 home;
    private Vector2 destination;
    private Vector2 knockbackDirection;
    private float knockbackRemaining;
    private float nextMoveTime;
    private int routeState;
    private int playingState;
    private bool hasDestination;
    private bool isWalking;

    private void Start()
    {
        body = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<CircleCollider2D>();
        animator = GetComponent<Animator>();
        animator.speed = 0f;
        solidColliders = ContactFilter2D.noFilter;
        solidColliders.useTriggers = false;
        ari = FindAnyObjectByType<AriMovement>();
        combat = GetComponent<SatanAttack>();
        home = body.position;
    }

    private void OnDisable() => StopWalking(resetPose: false);

    internal void BeginKnockback(Vector2 direction)
    {
        knockbackDirection = direction;
        knockbackRemaining = KnockbackDistance;
        hasDestination = false;
        StopWalking(resetPose: false);
        // Replace any walking movement queued earlier in this physics step.
        body.MovePosition(body.position);
    }

    private void FixedUpdate()
    {
        if (combat && combat.IsStaggered)
        {
            if (!ari || !ari.BlocksCombat)
                MoveKnockback();
            return;
        }

        float speed = (ari ? ari.MoveSpeed : AriMovement.DefaultMoveSpeed) * AriSpeedRatio;
        if ((ari && ari.BlocksCombat) || Time.fixedTime < nextMoveTime || speed <= 0f)
        {
            StopWalking();
            return;
        }

        Vector2 position = body.position;
        if (!hasDestination && !TryChooseDestination(position))
        {
            PauseMovement();
            StopWalking();
            return;
        }

        Vector2 delta = destination - position;
        float distance = delta.magnitude;
        float step = Mathf.Min(distance, speed * Time.fixedDeltaTime);
        Vector2 direction = delta.normalized;
        if (step == 0f || IsBlocked(direction, step))
        {
            PauseMovement();
            StopWalking();
            return;
        }

        if (!isWalking || playingState != routeState)
        {
            animator.Play(routeState, 0, 0f);
            animator.speed = 1f;
            playingState = routeState;
            isWalking = true;
        }

        body.MovePosition(step >= distance ? destination : position + direction * step);
        if (step >= distance)
            PauseMovement();
    }

    private void MoveKnockback()
    {
        if (knockbackRemaining <= 0f)
            return;

        float step = Mathf.Min(knockbackRemaining, KnockbackSpeed * Time.fixedDeltaTime);
        if (IsBlocked(knockbackDirection, step))
        {
            knockbackRemaining = 0f;
            return;
        }

        body.MovePosition(body.position + knockbackDirection * step);
        knockbackRemaining -= step;
    }

    private bool TryChooseDestination(Vector2 position)
    {
        Vector2 offset = position - home;
        int firstRoute = Random.Range(0, Routes.Length);
        for (int i = 0; i < Routes.Length; i++)
        {
            var (direction, state) = Routes[(firstRoute + i) % Routes.Length];
            float projection = Vector2.Dot(offset, direction);
            // Distance from the current position to the perimeter along this route.
            float distance = Mathf.Sqrt(Mathf.Max(0f,
                roamRadius * roamRadius - offset.sqrMagnitude + projection * projection)) - projection;
            if (distance < MinimumRouteLength)
                continue;

            if (bodyCollider.Cast(direction, solidColliders, hits, distance + CollisionClearance) > 0)
                distance = Mathf.Min(distance, hits[0].distance - CollisionClearance);
            if (distance < MinimumRouteLength)
                continue;

            destination = position + direction * Random.Range(MinimumRouteLength, distance);
            routeState = state;
            hasDestination = true;
            return true;
        }

        return false;
    }

    private bool IsBlocked(Vector2 direction, float distance) =>
        bodyCollider.Cast(direction, solidColliders, hits, distance + CollisionClearance) > 0;

    private void PauseMovement()
    {
        hasDestination = false;
        nextMoveTime = Time.fixedTime + pauseDuration;
    }

    private void StopWalking(bool resetPose = true)
    {
        if (!isWalking)
            return;

        if (resetPose)
            animator.Play(playingState, 0, 0f);
        animator.speed = 0f;
        isWalking = false;
    }
}
