using UnityEngine;

public class FaceCameraBillboard : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera targetCamera;

    [Header("Behavior")]
    [SerializeField] private bool onlyYaw = false;
    [SerializeField] private bool invertForward = false;
    [SerializeField] private bool preserveInitialLocalZRotation = true;

    private float initialLocalZRotation;

    private void Awake()
    {
        if (targetCamera == null && Camera.main != null)
            targetCamera = Camera.main;

        initialLocalZRotation = transform.localEulerAngles.z;
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            if (Camera.main != null)
                targetCamera = Camera.main;
            else
                return;
        }

        Vector3 direction;

        if (onlyYaw)
        {
            direction = targetCamera.transform.position - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
                return;
        }
        else
        {
            direction = transform.position - targetCamera.transform.position;

            if (direction.sqrMagnitude < 0.0001f)
                return;
        }

        if (invertForward)
            direction = -direction;

        Quaternion lookRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

        if (preserveInitialLocalZRotation)
        {
            lookRotation *= Quaternion.AngleAxis(initialLocalZRotation, Vector3.forward);
        }

        transform.rotation = lookRotation;
    }
}