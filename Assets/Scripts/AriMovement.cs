using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class AriMovement : MonoBehaviour
{
    internal const float DefaultMoveSpeed = 3f;

    internal enum Attack
    {
        First,
        Second
    }

    private static readonly int WalkUp = Animator.StringToHash("Base Layer.Walk_Up");
    private static readonly int WalkDown = Animator.StringToHash("Base Layer.Walk_Down");
    private static readonly int WalkLeft = Animator.StringToHash("Base Layer.Walk_Left");
    private static readonly int WalkRight = Animator.StringToHash("Base Layer.Walk_Right");
    private static readonly int AttackUp1 = Animator.StringToHash("Base Layer.Attack_Up_1");
    private static readonly int AttackUp2 = Animator.StringToHash("Base Layer.Attack_Up_2");
    private static readonly int AttackDown1 = Animator.StringToHash("Base Layer.Attack_Down_1");
    private static readonly int AttackDown2 = Animator.StringToHash("Base Layer.Attack_Down_2");
    private static readonly int AttackLeft1 = Animator.StringToHash("Base Layer.Attack_Left_1");
    private static readonly int AttackLeft2 = Animator.StringToHash("Base Layer.Attack_Left_2");
    private static readonly int AttackRight1 = Animator.StringToHash("Base Layer.Attack_Right_1");
    private static readonly int AttackRight2 = Animator.StringToHash("Base Layer.Attack_Right_2");

    [SerializeField] private Animator animator;
    [SerializeField] private AriTouchControls touchControls;
    [SerializeField, Min(0f)] private float moveSpeed = DefaultMoveSpeed;

    private const int MaxHp = 100;
    private const int HitDamage = 10;
    private const float HurtDuration = .5f;
    private const float KnockbackDuration = .12f;
    private const float KnockbackSpeed = 2.5f;
    private const float AttackOffset = .38f;
    private const float AttackRadius = .34f;

    private readonly List<Collider2D> attackContacts = new();
    private readonly List<Collider2D> damageContacts = new();
    // The movement collider sits at the feet. Combat also covers the visible torso.
    private static readonly Vector2 HurtboxSize = new(.52f, 1.12f);
    private static readonly Vector2 TorsoOffset = new(0f, .46f);
    private readonly HashSet<SatanAttack> struckEnemies = new();
    private SpriteRenderer sprite;
    private int hp = MaxHp;
    private float hurtUntil;
    private float knockbackUntil;
    private Vector2 lastDirection = Vector2.down;
    private Vector2 knockback;
    private InputAction moveAction;
    private InputAction firstAttackAction;
    private InputAction secondAttackAction;
    private Rigidbody2D body;
    private Vector2 movement;
    private int facingState;
    private int attackState;
    private bool isMoving;
    private Attack? requestedAttack;

    internal bool BlocksCombat => touchControls && touchControls.BlocksAttack;
    internal float MoveSpeed => moveSpeed;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = animator.GetComponent<SpriteRenderer>();
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        firstAttackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
        secondAttackAction = InputSystem.actions.FindAction("Player/Attack2", throwIfNotFound: true);
        facingState = WalkDown;
    }

    private void Start()
    {
        if (touchControls)
            touchControls.SetHealth(hp, MaxHp);
    }

    private void OnEnable()
    {
        firstAttackAction.performed += RequestFirstAttack;
        secondAttackAction.performed += RequestSecondAttack;
        if (touchControls)
            touchControls.AttackPressed += RequestAttack;
        StopWalking();
    }

    private void OnDisable()
    {
        firstAttackAction.performed -= RequestFirstAttack;
        secondAttackAction.performed -= RequestSecondAttack;
        if (touchControls)
            touchControls.AttackPressed -= RequestAttack;
        sprite.forceRenderingOff = false;
        hurtUntil = knockbackUntil = 0f;
        requestedAttack = null;
        attackState = 0;
        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        sprite.forceRenderingOff = Time.time < hurtUntil && Mathf.CeilToInt((hurtUntil - Time.time) * 12f) % 2 == 0;
        bool modalOpen = touchControls && touchControls.IsModalOpen;
        Vector2 direction = modalOpen ? Vector2.zero : moveAction.ReadValue<Vector2>();
        if (!modalOpen && touchControls && touchControls.Direction.sqrMagnitude >= 0.01f)
            direction = touchControls.Direction;

        bool wasAttacking = attackState != 0;
        if (BlocksCombat)
        {
            requestedAttack = null;
            attackState = 0;
            struckEnemies.Clear();
        }
        else if (wasAttacking)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != attackState || state.normalizedTime < 1f)
                return;

            attackState = 0;
            struckEnemies.Clear();
        }

        bool hasDirection = direction.sqrMagnitude >= 0.01f;
        int nextState = hasDirection ? FacingState(direction) : facingState;

        if (requestedAttack is Attack attack)
        {
            PlayAttack(attack, nextState);
            return;
        }

        if (!hasDirection)
        {
            movement = Vector2.zero;
            if (isMoving || wasAttacking)
                StopWalking();

            return;
        }

        movement = Vector2.ClampMagnitude(direction, 1f);
        lastDirection = movement.normalized;

        if (!isMoving || nextState != facingState)
        {
            facingState = nextState;
            animator.speed = 1f;
            animator.Play(facingState, 0, 0f);
            isMoving = true;
        }
    }

    private void FixedUpdate()
    {
        body.linearVelocity = !BlocksCombat && Time.fixedTime < knockbackUntil ? knockback : movement * moveSpeed;
        if (BlocksCombat)
            return;

        if (attackState != 0)
            ResolveAttack();

        Physics2D.OverlapCapsule(body.position + TorsoOffset, HurtboxSize, CapsuleDirection2D.Vertical, 0f,
            ContactFilter2D.noFilter, damageContacts);
        foreach (var contact in damageContacts)
        {
            if (contact.TryGetComponent<SatanProjectile>(out var shot))
                shot.HitAri(this);
            else
                HandleBodyContact(contact);
        }
    }

    private void ResolveAttack()
    {
        Physics2D.OverlapCircle(AttackCenter, AttackRadius, ContactFilter2D.noFilter, attackContacts);
        foreach (var contact in attackContacts)
        {
            if (contact.TryGetComponent<SatanProjectile>(out var shot))
                shot.Despawn();
            else if (contact.TryGetComponent<SatanAttack>(out var enemy) && struckEnemies.Add(enemy))
                enemy.TakeHit();
        }
    }

    private Vector2 FacingDirection => facingState == WalkUp ? Vector2.up : facingState == WalkDown ? Vector2.down :
        facingState == WalkLeft ? Vector2.left : Vector2.right;

    private Vector2 AttackCenter => body.position + TorsoOffset + FacingDirection * AttackOffset;

    internal bool AttackOverlaps(Collider2D other) => attackState != 0 && !BlocksCombat &&
        (other.ClosestPoint(AttackCenter) - AttackCenter).sqrMagnitude <= AttackRadius * AttackRadius;

    private void OnCollisionEnter2D(Collision2D collision) => HandleBodyContact(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => HandleBodyContact(collision.collider);

    private void HandleBodyContact(Collider2D other)
    {
        if (other.enabled && other.TryGetComponent<SatanAttack>(out var enemy) && !struckEnemies.Contains(enemy))
            TakeHit(other.bounds.center);
    }

    internal void TakeHit(Vector2 source)
    {
        if (!isActiveAndEnabled || BlocksCombat || Time.time < hurtUntil)
            return;

        hp = Mathf.Max(0, hp - HitDamage);
        if (touchControls)
            touchControls.SetHealth(hp, MaxHp);
        hurtUntil = Time.time + HurtDuration;
        knockbackUntil = Time.time + KnockbackDuration;
        var away = body.position + TorsoOffset - source;
        var retreat = movement.sqrMagnitude > .001f || away.sqrMagnitude < .001f ? -lastDirection : away.normalized;
        knockback = retreat * KnockbackSpeed;
        body.linearVelocity = knockback;
        sprite.forceRenderingOff = true;
    }

    private void RequestFirstAttack(InputAction.CallbackContext _) => RequestAttack(Attack.First);
    private void RequestSecondAttack(InputAction.CallbackContext _) => RequestAttack(Attack.Second);

    private void RequestAttack(Attack attack)
    {
        if (!BlocksCombat)
            requestedAttack = attack;
    }

    private void PlayAttack(Attack attack, int directionState)
    {
        requestedAttack = null;
        facingState = directionState;
        lastDirection = FacingDirection;
        struckEnemies.Clear();
        bool second = attack == Attack.Second;
        attackState = facingState switch
        {
            _ when facingState == WalkUp => second ? AttackUp2 : AttackUp1,
            _ when facingState == WalkDown => second ? AttackDown2 : AttackDown1,
            _ when facingState == WalkLeft => second ? AttackLeft2 : AttackLeft1,
            _ => second ? AttackRight2 : AttackRight1
        };

        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
        isMoving = false;
        animator.speed = 1f;
        animator.Play(attackState, 0, 0f);
    }

    private void StopWalking()
    {
        isMoving = false;
        animator.Play(facingState, 0, 0f);
        animator.speed = 0f;
    }

    private static int FacingState(Vector2 direction)
    {
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
            return direction.x < 0f ? WalkLeft : WalkRight;

        return direction.y < 0f ? WalkDown : WalkUp;
    }
}
