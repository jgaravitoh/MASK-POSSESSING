using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class ThirdPersonPlayerMotor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Transform visuals;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private PlayerLockOnSystem lockOnSystem;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 6.5f;
    [SerializeField] private float acceleration = 22f;
    [SerializeField] private float deceleration = 28f;

    [Header("Visual Rotation")]
    [SerializeField] private float rotationSharpness = 14f;
    [SerializeField] private float modelYawOffset = 0f;
    [SerializeField] private bool keepVisualsUpright = true;

    private Vector2 moveInput;
    private Vector3 desiredMoveDirection;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
        lockOnSystem = GetComponent<PlayerLockOnSystem>();
    }

    private void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.action.Enable();
    }

    private void OnDisable()
    {
        if (moveAction != null)
            moveAction.action.Disable();
    }

    private void Update()
    {
        ReadInput();
        UpdateDesiredMoveDirection();
    }

    private void FixedUpdate()
    {
        ApplyMovement();
        ApplyVisualRotation();
    }

    private void ReadInput()
    {
        if (moveAction == null)
        {
            moveInput = Vector2.zero;
            return;
        }

        moveInput = moveAction.action.ReadValue<Vector2>();
        moveInput = Vector2.ClampMagnitude(moveInput, 1f);
    }

    private void UpdateDesiredMoveDirection()
    {
        if (cameraTransform == null)
        {
            desiredMoveDirection = new Vector3(moveInput.x, 0f, moveInput.y).normalized;
            return;
        }

        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;

        camForward.y = 0f;
        camRight.y = 0f;

        camForward.Normalize();
        camRight.Normalize();

        desiredMoveDirection = (camForward * moveInput.y + camRight * moveInput.x).normalized;
    }

    private void ApplyMovement()
    {
        Vector3 currentVelocity = rb.linearVelocity;
        Vector3 currentHorizontalVelocity = new Vector3(currentVelocity.x, 0f, currentVelocity.z);

        Vector3 targetHorizontalVelocity = desiredMoveDirection * moveSpeed;
        float rate = desiredMoveDirection.sqrMagnitude > 0.0001f ? acceleration : deceleration;

        Vector3 newHorizontalVelocity = Vector3.MoveTowards(
            currentHorizontalVelocity,
            targetHorizontalVelocity,
            rate * Time.fixedDeltaTime
        );

        rb.linearVelocity = new Vector3(
            newHorizontalVelocity.x,
            currentVelocity.y,
            newHorizontalVelocity.z
        );
    }

    private void ApplyVisualRotation()
    {
        if (visuals == null)
            return;

        Vector3 flatLookDirection = Vector3.zero;

        if (lockOnSystem != null && lockOnSystem.HasTarget)
        {
            flatLookDirection = lockOnSystem.GetFlatDirectionToCurrentTarget(transform.position);
        }
        else if (desiredMoveDirection.sqrMagnitude > 0.0001f)
        {
            flatLookDirection = desiredMoveDirection;
        }

        if (flatLookDirection.sqrMagnitude < 0.0001f)
        {
            if (keepVisualsUpright)
            {
                Vector3 euler = visuals.localEulerAngles;
                visuals.localRotation = Quaternion.Euler(0f, euler.y, 0f);
            }

            return;
        }

        flatLookDirection.y = 0f;
        flatLookDirection.Normalize();

        Quaternion targetLocalRotation =
            Quaternion.LookRotation(flatLookDirection, Vector3.up) *
            Quaternion.Euler(0f, modelYawOffset, 0f);

        float t = 1f - Mathf.Exp(-rotationSharpness * Time.fixedDeltaTime);

        visuals.localRotation = Quaternion.Slerp(
            visuals.localRotation,
            targetLocalRotation,
            t
        );

        if (keepVisualsUpright)
        {
            Vector3 euler = visuals.localEulerAngles;
            visuals.localRotation = Quaternion.Euler(0f, euler.y, 0f);
        }
    }
}