using UnityEngine;
using UnityEngine.InputSystem;

public sealed class AriMovement : MonoBehaviour
{
    private static readonly int WalkUp = Animator.StringToHash("Base Layer.Walk_Up");
    private static readonly int WalkDown = Animator.StringToHash("Base Layer.Walk_Down");
    private static readonly int WalkLeft = Animator.StringToHash("Base Layer.Walk_Left");
    private static readonly int WalkRight = Animator.StringToHash("Base Layer.Walk_Right");

    [SerializeField] private Animator animator;
    [SerializeField, Min(0f)] private float moveSpeed = 3f;

    private InputAction moveAction;
    private int facingState;
    private bool isMoving;

    private void Awake()
    {
        moveAction = InputSystem.actions.FindAction("Player/Move", throwIfNotFound: true);
        facingState = WalkDown;
    }

    private void OnEnable()
    {
        StopWalking();
    }

    private void Update()
    {
        Vector2 direction = moveAction.ReadValue<Vector2>();
        if (direction.sqrMagnitude < 0.01f)
        {
            if (isMoving)
                StopWalking();

            return;
        }

        Vector2 movement = Vector2.ClampMagnitude(direction, 1f);
        transform.position += (Vector3)(movement * (moveSpeed * Time.deltaTime));

        int nextState = FacingState(direction);
        if (!isMoving || nextState != facingState)
        {
            facingState = nextState;
            animator.speed = 1f;
            animator.Play(facingState, 0, 0f);
            isMoving = true;
        }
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
