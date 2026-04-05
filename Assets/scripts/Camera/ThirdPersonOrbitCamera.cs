using UnityEngine;
using UnityEngine.InputSystem;

public class ThirdPersonOrbitCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);

    [Header("Distance")]
    [SerializeField] private float distance = 5f;
    [SerializeField] private float lockDistance = 3.5f;
    [SerializeField] private float minDistance = 1.25f;

    [Header("Input Actions")]
    [SerializeField] private InputActionReference lookAction;
    [SerializeField] private InputActionReference orbitHoldAction;

    [Header("Orbit")]
    [SerializeField] private float mouseSensitivity = 0.2f;
    [SerializeField] private float gamepadTurnSpeed = 180f;
    [SerializeField] private float minPitch = -25f;
    [SerializeField] private float maxPitch = 70f;
    [SerializeField] private bool orbitOnlyWhileRightMouseHeld = true;
    [SerializeField] private bool allowGamepadOrbitWithoutHold = true;

    [Header("Smoothing")]
    [SerializeField] private float yawSharpness = 18f;
    [SerializeField] private float pitchSharpness = 55f;
    [SerializeField] private float followSharpness = 35f;

    [Header("Lock-On Shoulder Camera")]
    [SerializeField] private bool useShoulderOffsetOnLock = true;
    [SerializeField] private float shoulderHorizontalOffset = 1.4f;
    [SerializeField] private float shoulderVerticalOffset = 0.2f;
    [SerializeField] private bool shoulderOnRightSide = true;
    [SerializeField] private float lockLookAheadToTarget = 0.3f;

    [Header("Lock Transition")]
    [SerializeField] private float lockBlendSharpness = 8f;

    [Header("Collision")]
    [SerializeField] private bool useCameraCollision = true;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField] private float collisionBuffer = 0.05f;
    [SerializeField] private LayerMask collisionMask = ~0;

    private Transform lockTarget;

    private float targetYaw;
    private float targetPitch;
    private float currentYaw;
    private float currentPitch;

    private float currentLockBlend;
    private Vector3 lastKnownLockLookPoint;

    public bool HasLockTarget => lockTarget != null;

    public void SetLockTarget(Transform newLockTarget)
    {
        lockTarget = newLockTarget;

        if (lockTarget != null)
            lastKnownLockLookPoint = lockTarget.position;
    }

    private void OnEnable()
    {
        if (lookAction != null)
            lookAction.action.Enable();

        if (orbitHoldAction != null)
            orbitHoldAction.action.Enable();
    }

    private void OnDisable()
    {
        if (lookAction != null)
            lookAction.action.Disable();

        if (orbitHoldAction != null)
            orbitHoldAction.action.Disable();
    }

    private void Start()
    {
        if (target == null)
            return;

        Vector3 focusPoint = target.position + pivotOffset;
        Vector3 toCamera = transform.position - focusPoint;

        if (toCamera.sqrMagnitude > 0.001f)
        {
            Quaternion startRotation = Quaternion.LookRotation(-toCamera.normalized, Vector3.up);
            Vector3 euler = startRotation.eulerAngles;

            targetYaw = euler.y;
            targetPitch = NormalizeAngle(euler.x);
        }
        else
        {
            targetYaw = target.eulerAngles.y;
            targetPitch = 15f;
        }

        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        currentYaw = targetYaw;
        currentPitch = targetPitch;
        currentLockBlend = 0f;
        lastKnownLockLookPoint = focusPoint + target.forward * 3f;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        Vector3 baseFocusPoint = target.position + pivotOffset;

        if (lockTarget != null)
        {
            HandleLockAim(baseFocusPoint);
            lastKnownLockLookPoint = GetLockLookPoint(baseFocusPoint);
        }
        else
        {
            HandleOrbitInput();
        }

        float yawT = 1f - Mathf.Exp(-yawSharpness * Time.deltaTime);
        float pitchT = 1f - Mathf.Exp(-pitchSharpness * Time.deltaTime);

        currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, yawT);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, pitchT);

        float targetLockBlend = lockTarget != null ? 1f : 0f;
        float lockBlendT = 1f - Mathf.Exp(-lockBlendSharpness * Time.deltaTime);
        currentLockBlend = Mathf.Lerp(currentLockBlend, targetLockBlend, lockBlendT);

        Quaternion orbitRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

        float blendedDistance = Mathf.Lerp(distance, lockDistance, currentLockBlend);
        Vector3 desiredPosition = baseFocusPoint - orbitRotation * Vector3.forward * blendedDistance;

        if (useShoulderOffsetOnLock)
        {
            float side = shoulderOnRightSide ? 1f : -1f;
            Vector3 localShoulderOffset =
                Vector3.right * (shoulderHorizontalOffset * side) +
                Vector3.up * shoulderVerticalOffset;

            desiredPosition += orbitRotation * localShoulderOffset * currentLockBlend;
        }

        if (useCameraCollision)
            desiredPosition = ResolveCameraCollision(baseFocusPoint, desiredPosition);

        float posT = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPosition, posT);

        Quaternion desiredRotation = orbitRotation;

        if (currentLockBlend > 0.001f)
        {
            Vector3 lookDirection = lastKnownLockLookPoint - transform.position;

            if (lookDirection.sqrMagnitude > 0.0001f)
            {
                Quaternion lockRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);
                desiredRotation = Quaternion.Slerp(orbitRotation, lockRotation, currentLockBlend);
            }
        }

        transform.rotation = desiredRotation;
    }

    private void HandleLockAim(Vector3 focusPoint)
    {
        if (lockTarget == null)
            return;

        Vector3 toLock = lockTarget.position - focusPoint;

        if (toLock.sqrMagnitude < 0.0001f)
            return;

        Vector3 flat = new Vector3(toLock.x, 0f, toLock.z);
        float flatMagnitude = flat.magnitude;

        targetYaw = Mathf.Atan2(toLock.x, toLock.z) * Mathf.Rad2Deg;
        targetPitch = Mathf.Atan2(toLock.y, Mathf.Max(0.0001f, flatMagnitude)) * Mathf.Rad2Deg;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
    }

    private void HandleOrbitInput()
    {
        if (lookAction == null)
            return;

        Vector2 lookInput = lookAction.action.ReadValue<Vector2>();
        if (lookInput.sqrMagnitude < 0.0001f)
            return;

        InputDevice activeDevice = lookAction.action.activeControl?.device;
        bool usingMouse = activeDevice is Mouse;
        bool usingGamepad = activeDevice is Gamepad;

        if (usingMouse)
        {
            if (orbitOnlyWhileRightMouseHeld && !IsMouseOrbitHeld())
                return;

            targetYaw += lookInput.x * mouseSensitivity;
            targetPitch -= lookInput.y * mouseSensitivity;
        }
        else if (usingGamepad)
        {
            if (!allowGamepadOrbitWithoutHold && orbitOnlyWhileRightMouseHeld && !IsOrbitHeld())
                return;

            targetYaw += lookInput.x * gamepadTurnSpeed * Time.deltaTime;
            targetPitch -= lookInput.y * gamepadTurnSpeed * Time.deltaTime;
        }
        else
        {
            targetYaw += lookInput.x * mouseSensitivity;
            targetPitch -= lookInput.y * mouseSensitivity;
        }

        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
    }

    private Vector3 GetLockLookPoint(Vector3 playerFocusPoint)
    {
        if (lockTarget == null)
            return playerFocusPoint;

        Vector3 targetPoint = lockTarget.position;
        return Vector3.Lerp(playerFocusPoint, targetPoint, Mathf.Clamp01(lockLookAheadToTarget));
    }

    private bool IsMouseOrbitHeld()
    {
        return Mouse.current != null && Mouse.current.rightButton.isPressed;
    }

    private bool IsOrbitHeld()
    {
        if (orbitHoldAction != null)
            return orbitHoldAction.action.IsPressed();

        return false;
    }

    private Vector3 ResolveCameraCollision(Vector3 focusPoint, Vector3 desiredPosition)
    {
        Vector3 direction = desiredPosition - focusPoint;
        float desiredDistance = direction.magnitude;

        if (desiredDistance <= 0.001f)
            return desiredPosition;

        direction /= desiredDistance;

        if (Physics.SphereCast(
            focusPoint,
            collisionRadius,
            direction,
            out RaycastHit hit,
            desiredDistance,
            collisionMask,
            QueryTriggerInteraction.Ignore))
        {
            float correctedDistance = Mathf.Max(minDistance, hit.distance - collisionBuffer);
            return focusPoint + direction * correctedDistance;
        }

        return desiredPosition;
    }

    private float NormalizeAngle(float angle)
    {
        while (angle > 180f) angle -= 360f;
        while (angle < -180f) angle += 360f;
        return angle;
    }
}