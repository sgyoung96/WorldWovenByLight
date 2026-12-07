using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class AriMovement : MonoBehaviour
{
    private static readonly int WalkUp = Animator.StringToHash("Base Layer.Walk_Up");
    private static readonly int WalkDown = Animator.StringToHash("Base Layer.Walk_Down");
    private static readonly int WalkLeft = Animator.StringToHash("Base Layer.Walk_Left");
    private static readonly int WalkRight = Animator.StringToHash("Base Layer.Walk_Right");

    [SerializeField] private Animator animator;
    [SerializeField] private AriTouchControls touchControls;
    [SerializeField, Min(0f)] private float moveSpeed = 3f;

    private InputAction moveAction;
    private Rigidbody2D body;
    private Vector2 movement;
    private int facingState;
    private bool isMoving;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        facingState = WalkDown;
    }

    private void OnEnable()
    {
        StopWalking();
    }

    private void OnDisable()
    {
        movement = Vector2.zero;
        body.linearVelocity = Vector2.zero;
    }

    private void Update()
    {
        bool settingsOpen = touchControls && touchControls.IsSettingsOpen;
        Vector2 direction = settingsOpen ? Vector2.zero : moveAction.ReadValue<Vector2>();
        if (!settingsOpen && touchControls && touchControls.Direction.sqrMagnitude >= 0.01f)
            direction = touchControls.Direction;
        if (direction.sqrMagnitude < 0.01f)
        {
            movement = Vector2.zero;
            if (isMoving)
                StopWalking();

            return;
        }

        movement = Vector2.ClampMagnitude(direction, 1f);

        int nextState = FacingState(direction);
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
