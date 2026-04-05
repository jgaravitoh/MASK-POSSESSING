using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class PlayerLockOnSystem : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerEnemyDetector detector;
    [SerializeField] private ThirdPersonOrbitCamera orbitCamera;
    [SerializeField] private ThirdPersonPlayerMotor playerMotor;

    [Header("Input")]
    [SerializeField] private InputActionReference targetLockAction;
    [SerializeField] private float holdToUnlockDuration = 0.45f;

    [Header("Optional")]
    [SerializeField] private bool useDetectorCenterForDistance = true;

    private EnemyDetectable currentTarget;

    private bool wasPressedLastFrame;
    private bool holdTriggered;
    private float pressStartTime;

    private readonly List<EnemyDetectable> sortedCandidates = new List<EnemyDetectable>();

    public EnemyDetectable CurrentTarget => currentTarget;
    public bool HasTarget => currentTarget != null;

    public Transform CurrentTargetTransform
    {
        get
        {
            if (currentTarget == null)
                return null;

            return currentTarget.AimTransform;
        }
    }

    private void Reset()
    {
        detector = GetComponent<PlayerEnemyDetector>();
        playerMotor = GetComponent<ThirdPersonPlayerMotor>();
    }

    private void OnEnable()
    {
        if (targetLockAction != null)
            targetLockAction.action.Enable();
    }

    private void OnDisable()
    {
        if (targetLockAction != null)
            targetLockAction.action.Disable();

        ClearLockTarget();
    }

    private void Update()
    {
        ValidateCurrentTarget();
        HandleInput();
    }

    private void HandleInput()
    {
        if (targetLockAction == null)
            return;

        bool isPressed = targetLockAction.action.IsPressed();

        if (isPressed && !wasPressedLastFrame)
        {
            pressStartTime = Time.time;
            holdTriggered = false;
        }

        if (isPressed && !holdTriggered)
        {
            float heldTime = Time.time - pressStartTime;

            if (heldTime >= holdToUnlockDuration)
            {
                ClearLockTarget();
                holdTriggered = true;
            }
        }

        if (!isPressed && wasPressedLastFrame)
        {
            if (!holdTriggered)
            {
                CycleToNextTarget();
            }
        }

        wasPressedLastFrame = isPressed;
    }

    private void ValidateCurrentTarget()
    {
        if (currentTarget == null)
            return;

        if (!currentTarget.IsDetectableNow)
        {
            ClearLockTarget();
            return;
        }

        if (detector == null || !detector.IsEnemyCurrentlyDetected(currentTarget))
        {
            ClearLockTarget();
        }
    }

    public void CycleToNextTarget()
    {
        RebuildSortedCandidates();

        if (sortedCandidates.Count == 0)
        {
            ClearLockTarget();
            return;
        }

        if (currentTarget == null)
        {
            SetLockTarget(sortedCandidates[0]);
            return;
        }

        int currentIndex = sortedCandidates.IndexOf(currentTarget);

        if (currentIndex < 0)
        {
            SetLockTarget(sortedCandidates[0]);
            return;
        }

        int nextIndex = (currentIndex + 1) % sortedCandidates.Count;
        SetLockTarget(sortedCandidates[nextIndex]);
    }

    public void ClearLockTarget()
    {
        if (currentTarget != null)
        {
            currentTarget.SetLockedOn(false);
            currentTarget = null;
        }

        if (orbitCamera != null)
            orbitCamera.SetLockTarget(null);
    }

    public void SetLockTarget(EnemyDetectable newTarget)
    {
        if (newTarget == currentTarget)
            return;

        if (currentTarget != null)
            currentTarget.SetLockedOn(false);

        currentTarget = newTarget;

        if (currentTarget != null)
            currentTarget.SetLockedOn(true);

        if (orbitCamera != null)
            orbitCamera.SetLockTarget(currentTarget != null ? currentTarget.AimTransform : null);
    }

    public Vector3 GetFlatDirectionToCurrentTarget(Vector3 fromPosition)
    {
        if (currentTarget == null)
            return Vector3.zero;

        Vector3 delta = currentTarget.GetDetectionPosition() - fromPosition;
        delta.y = 0f;

        if (delta.sqrMagnitude < 0.0001f)
            return Vector3.zero;

        return delta.normalized;
    }

    private void RebuildSortedCandidates()
    {
        sortedCandidates.Clear();

        if (detector == null)
            return;

        foreach (EnemyDetectable enemy in detector.DetectedEnemies)
        {
            if (enemy == null)
                continue;

            if (!enemy.IsDetectableNow)
                continue;

            sortedCandidates.Add(enemy);
        }

        Vector3 referencePoint = useDetectorCenterForDistance && detector != null
            ? detector.ZoneCenterWorld
            : transform.position;

        sortedCandidates.Sort((a, b) =>
        {
            float da = (a.GetDetectionPosition() - referencePoint).sqrMagnitude;
            float db = (b.GetDetectionPosition() - referencePoint).sqrMagnitude;
            return da.CompareTo(db);
        });
    }
}