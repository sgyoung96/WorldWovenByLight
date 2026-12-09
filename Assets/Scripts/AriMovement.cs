using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class AriMovement : MonoBehaviour
{
    private static readonly int WalkUp = Animator.StringToHash("Base Layer.Walk_Up");
    private static readonly int WalkDown = Animator.StringToHash("Base Layer.Walk_Down");
    private static readonly int WalkLeft = Animator.StringToHash("Base Layer.Walk_Left");
    private static readonly int WalkRight = Animator.StringToHash("Base Layer.Walk_Right");
    private static readonly int AttackLeft1 = Animator.StringToHash("Base Layer.Attack_Left_1");
    private static readonly int AttackLeft2 = Animator.StringToHash("Base Layer.Attack_Left_2");
    private static readonly int AttackRight1 = Animator.StringToHash("Base Layer.Attack_Right_1");
    private static readonly int AttackRight2 = Animator.StringToHash("Base Layer.Attack_Right_2");

    [SerializeField] private Animator animator;
    [SerializeField] private AriTouchControls touchControls;
    [SerializeField, Min(0f)] private float moveSpeed = 3f;

    private readonly List<RaycastResult> uiHits = new();
    private InputAction moveAction;
    private InputAction attackAction;
    private Rigidbody2D body;
    private Vector2 movement;
    private int facingState;
    private int attackState;
    private bool isMoving;
    private bool facesLeft;
    private bool attackRequested;
    private bool nextAttackIsSecond;

    internal bool BlocksCombat => touchControls && touchControls.BlocksAttack;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        attackAction = InputSystem.actions.FindAction("Player/Attack", throwIfNotFound: true);
        facingState = WalkDown;
    }

    private void OnEnable()
    {
        attackAction.performed += RequestAttack;
        StopWalking();
    }

    private void OnDisable()
    {
        attackAction.performed -= RequestAttack;
        attackRequested = false;
        attackState = 0;
        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        bool modalOpen = touchControls && touchControls.IsModalOpen;
        Vector2 direction = modalOpen ? Vector2.zero : moveAction.ReadValue<Vector2>();
        if (!modalOpen && touchControls && touchControls.Direction.sqrMagnitude >= 0.01f)
            direction = touchControls.Direction;

        bool wasAttacking = attackState != 0;
        if (BlocksCombat)
        {
            attackRequested = false;
            attackState = 0;
        }
        else if (wasAttacking)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != attackState || state.normalizedTime < 1f)
                return;

            attackState = 0;
        }

        bool hasDirection = direction.sqrMagnitude >= 0.01f;
        int nextState = hasDirection ? FacingState(direction) : facingState;
        if (nextState == WalkLeft || nextState == WalkRight)
            facesLeft = nextState == WalkLeft;

        if (attackRequested)
        {
            PlayAttack();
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
        body.linearVelocity = movement * moveSpeed;
    }

    private void RequestAttack(InputAction.CallbackContext context)
    {
        if (BlocksCombat)
            return;

        // Check the current pointer position because the UI processes input after the action callback.
        switch (context.control)
        {
            case { device: Mouse mouse } when IsOverUi(mouse.position.ReadValue()):
            case { parent: TouchControl touch } when IsOverUi(touch.position.ReadValue()):
                return;
        }

        attackRequested = true;
    }

    private bool IsOverUi(Vector2 position)
    {
        var eventSystem = EventSystem.current;
        if (!eventSystem)
            return false;

        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = position }, uiHits);
        bool hitUi = uiHits.Count > 0;
        uiHits.Clear();
        return hitUi;
    }

    private void PlayAttack()
    {
        attackRequested = false;
        facingState = facesLeft ? WalkLeft : WalkRight;
        attackState = nextAttackIsSecond
            ? (facesLeft ? AttackLeft2 : AttackRight2)
            : (facesLeft ? AttackLeft1 : AttackRight1);
        nextAttackIsSecond = !nextAttackIsSecond;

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
