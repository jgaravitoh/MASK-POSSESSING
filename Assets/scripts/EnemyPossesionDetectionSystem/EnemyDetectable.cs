using System;
using UnityEngine;

[DisallowMultipleComponent]
public class EnemyDetectable : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private bool detectable = true;

    [Min(0f)]
    [SerializeField] private float extraHeightAllowance = 0f;

    [Tooltip("Optional point used for detection and lock-on instead of transform.position.")]
    [SerializeField] private Transform detectionPoint;

    [Header("Lock-On Visual")]
    [Tooltip("Optional object to show when this enemy is currently selected.")]
    [SerializeField] private GameObject lockOnIndicator;

    private bool isLockedOn;

    public event Action<EnemyDetectable, bool> LockOnStateChanged;

    public bool Detectable
    {
        get => detectable;
        set => detectable = value;
    }

    public float ExtraHeightAllowance => extraHeightAllowance;

    public bool IsDetectableNow => detectable && enabled && gameObject.activeInHierarchy;

    public bool IsLockedOn => isLockedOn;

    public Transform AimTransform => detectionPoint != null ? detectionPoint : transform;

    private void Awake()
    {
        if (lockOnIndicator != null)
            lockOnIndicator.SetActive(false);
    }

    private void OnDisable()
    {
        if (isLockedOn)
        {
            isLockedOn = false;

            if (lockOnIndicator != null)
                lockOnIndicator.SetActive(false);

            LockOnStateChanged?.Invoke(this, false);
        }
    }

    public Vector3 GetDetectionPosition()
    {
        return AimTransform.position;
    }

    public void SetLockedOn(bool value)
    {
        if (isLockedOn == value)
            return;

        isLockedOn = value;

        if (lockOnIndicator != null)
            lockOnIndicator.SetActive(value);

        LockOnStateChanged?.Invoke(this, value);
    }
}