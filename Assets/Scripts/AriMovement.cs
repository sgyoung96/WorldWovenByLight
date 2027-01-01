using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class AriMovement : MonoBehaviour
{
    internal const float DefaultMoveSpeed = 3f;

    private static readonly int WalkUp = Animator.StringToHash("Base Layer.Walk_Up");
    private static readonly int WalkDown = Animator.StringToHash("Base Layer.Walk_Down");
    private static readonly int WalkLeft = Animator.StringToHash("Base Layer.Walk_Left");
    private static readonly int WalkRight = Animator.StringToHash("Base Layer.Walk_Right");
    private static readonly int AttackUp = Animator.StringToHash("Base Layer.Attack_Up");
    private static readonly int AttackDown = Animator.StringToHash("Base Layer.Attack_Down");
    private static readonly int AttackLeft = Animator.StringToHash("Base Layer.Attack_Left");
    private static readonly int AttackRight = Animator.StringToHash("Base Layer.Attack_Right");

    [SerializeField] private Animator animator;
    [SerializeField] private AriTouchControls touchControls;
    [SerializeField, Min(0f)] private float moveSpeed = DefaultMoveSpeed;

    private const int BaseHealth = 100;
    private const int BaseMana = 50;
    private const int HitDamage = 10;
    private const int BaseAttack = 10;
    private const float HurtDuration = .5f;
    private const float KnockbackDuration = .12f;
    private const float KnockbackSpeed = 2.5f;
    private const float AttackOffset = .48f;
    private const float AttackRadius = .55f;

    private readonly List<Collider2D> attackContacts = new();
    private readonly List<Collider2D> damageContacts = new();
    // The movement collider sits at the feet. Combat also covers the visible torso.
    private static readonly Vector2 HurtboxSize = new(.52f, 1.12f);
    private static readonly Vector2 TorsoOffset = new(0f, .46f);
    private readonly HashSet<SatanAttack> struckEnemies = new();
    private AriProgression Progression => touchControls ? touchControls.Progression : null;
    private int maxHealth = BaseHealth;
    private int maxMana = BaseMana;
    private int hp = BaseHealth;
    private int mana = BaseMana;
    private int requestedSkill = -1;
    private int activeDamage = BaseAttack;
    private float activeRadius = AttackRadius;
    private double nextManaRecoveryTime;
    private double nextRecoveryTime;
    private float hurtUntil;
    private float knockbackUntil;
    private Vector2 lastDirection = Vector2.down;
    private Vector2 knockback;
    private InputAction moveAction;
    private InputAction attackAction;
    private Rigidbody2D body;
    private Vector2 movement;
    private int facingState;
    private int attackState;
    private bool isMoving;
    private bool attackRequested;

    internal bool BlocksCombat => touchControls && touchControls.BlocksAttack;
    internal float MoveSpeed => moveSpeed;

    internal bool TryCollectDroppedLightFragment()
    {
        if (!isActiveAndEnabled || BlocksCombat)
            return false;

        MissionRepository.CollectDroppedLightFragment();
        if (touchControls)
            touchControls.ShowLightFragmentCollected();
        return true;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
        facingState = WalkDown;
    }

    private void Start() => ApplyGrowth();

    private void ApplyGrowth()
    {
        int healthCapacity = Progression?.MaxHealth ?? BaseHealth;
        int manaCapacity = Progression?.MaxMana ?? BaseMana;
        hp += healthCapacity - maxHealth;
        mana += manaCapacity - maxMana;
        maxHealth = healthCapacity;
        maxMana = manaCapacity;
        PublishVitals();
    }

    private void OnEnable()
    {
        attackAction.performed += OnAttackPerformed;
        if (touchControls)
        {
            touchControls.AttackPressed += RequestAttack;
            touchControls.SkillPressed += RequestSkill;
            Progression.Changed += ApplyGrowth;
        }
        StopWalking();
    }

    private void OnDisable()
    {
        attackAction.performed -= OnAttackPerformed;
        if (touchControls)
        {
            touchControls.AttackPressed -= RequestAttack;
            touchControls.SkillPressed -= RequestSkill;
            Progression.Changed -= ApplyGrowth;
        }
        hurtUntil = knockbackUntil = 0f;
        attackRequested = false;
        requestedSkill = -1;
        attackState = 0;
        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        if (touchControls && touchControls.IsStatusOpen)
            return;

        RecoverVitals();
        bool modalOpen = touchControls && touchControls.IsModalOpen;
        Vector2 direction = modalOpen ? Vector2.zero : moveAction.ReadValue<Vector2>();
        if (!modalOpen && touchControls && touchControls.Direction.sqrMagnitude >= 0.01f)
            direction = touchControls.Direction;

        bool wasAttacking = attackState != 0;
        if (BlocksCombat)
        {
            attackRequested = false;
            requestedSkill = -1;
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

        if (attackRequested)
        {
            PlayAttack(nextState, requestedSkill);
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
        Physics2D.OverlapCircle(AttackCenter, activeRadius, ContactFilter2D.noFilter, attackContacts);
        foreach (var contact in attackContacts)
        {
            if (contact.TryGetComponent<SatanProjectile>(out var shot))
                shot.Despawn();
            else if (contact.TryGetComponent<SatanAttack>(out var enemy) && struckEnemies.Add(enemy))
            {
                Vector3 hitPosition = enemy.transform.position;
                if (enemy.TryTakeDamage(activeDamage, FacingDirection) && touchControls)
                {
                    touchControls.ShowDamageNumber(activeDamage, hitPosition);
                    if (!enemy.isActiveAndEnabled)
                        touchControls.OnEnemyDefeated(enemy);
                }
            }
        }
    }

    private Vector2 FacingDirection => facingState == WalkUp ? Vector2.up : facingState == WalkDown ? Vector2.down :
        facingState == WalkLeft ? Vector2.left : Vector2.right;

    private Vector2 AttackCenter => body.position + TorsoOffset + FacingDirection * AttackOffset;

    internal bool AttackOverlaps(Collider2D other) => attackState != 0 && !BlocksCombat &&
        (other.ClosestPoint(AttackCenter) - AttackCenter).sqrMagnitude <= activeRadius * activeRadius;

    private void OnCollisionEnter2D(Collision2D collision) => HandleBodyContact(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => HandleBodyContact(collision.collider);

    private void HandleBodyContact(Collider2D other)
    {
        if (other.enabled && other.TryGetComponent<SatanAttack>(out var enemy) &&
            enemy.isActiveAndEnabled && !enemy.IsStaggered && !struckEnemies.Contains(enemy))
            TakeHit(other.bounds.center);
    }

    internal void TakeHit(Vector2 source)
    {
        if (!isActiveAndEnabled || BlocksCombat || Time.time < hurtUntil)
            return;

        if (hp == maxHealth)
            nextRecoveryTime = Time.timeAsDouble + 1d;
        hp = Mathf.Max(0, hp - HitDamage);
        PublishVitals();
        hurtUntil = Time.time + HurtDuration;
        knockbackUntil = Time.time + KnockbackDuration;
        var away = body.position + TorsoOffset - source;
        var retreat = movement.sqrMagnitude > .001f || away.sqrMagnitude < .001f ? -lastDirection : away.normalized;
        knockback = retreat * KnockbackSpeed;
        body.linearVelocity = knockback;
    }

    private void RecoverVitals()
    {
        double now = Time.timeAsDouble;
        int healthRecovered = Recover(hp, maxHealth, now, ref nextRecoveryTime);
        int manaRecovered = Recover(mana, maxMana, now, ref nextManaRecoveryTime);
        if (healthRecovered == 0 && manaRecovered == 0)
            return;

        hp += healthRecovered;
        mana += manaRecovered;
        PublishVitals();
    }

    private static int Recover(int current, int maximum, double now, ref double nextRecovery)
    {
        if (current >= maximum || now < nextRecovery)
            return 0;

        int recovered = (int)System.Math.Min(maximum - current, now - nextRecovery + 1d);
        nextRecovery += recovered;
        return recovered;
    }

    private void PublishVitals()
    {
        if (touchControls)
            touchControls.SetVitals(hp, maxHealth, mana, maxMana);
    }

    private void OnAttackPerformed(InputAction.CallbackContext _) => RequestAttack();

    private void RequestAttack()
    {
        if (BlocksCombat)
            return;

        requestedSkill = -1;
        attackRequested = true;
    }

    private void RequestSkill(int slot)
    {
        if (BlocksCombat || mana < AriProgression.SkillManaCost)
            return;

        int skill = Progression.Equipped(slot);
        if (skill < 0)
            return;

        requestedSkill = skill;
        attackRequested = true;
    }

    private void PlayAttack(int directionState, int skill)
    {
        attackRequested = false;
        requestedSkill = -1;
        bool useSkill = skill >= 0 && mana >= AriProgression.SkillManaCost;
        activeDamage = useSkill ? Progression.SkillDamage(skill) : Progression?.Attack ?? BaseAttack;
        activeRadius = useSkill ? .95f : AttackRadius;
        facingState = directionState;
        lastDirection = FacingDirection;
        struckEnemies.Clear();
        attackState = facingState switch
        {
            _ when facingState == WalkUp => AttackUp,
            _ when facingState == WalkDown => AttackDown,
            _ when facingState == WalkLeft => AttackLeft,
            _ => AttackRight
        };

        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
        isMoving = false;
        animator.speed = 1f;
        animator.Play(attackState, 0, 0f);

        if (!useSkill)
            return;

        if (mana == maxMana)
            nextManaRecoveryTime = Time.timeAsDouble + 1d;
        mana -= AriProgression.SkillManaCost;
        PublishVitals();
        touchControls.ShowSkillEffect(skill, AttackCenter);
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
