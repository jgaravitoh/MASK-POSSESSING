using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public class PlayerEnemyDetector : MonoBehaviour
{
    [Header("Auto-created hidden zone")]
    [SerializeField] private string zoneChildName = "Enemy Interaction Zone";
    [SerializeField] private Vector3 zoneLocalPosition = new Vector3(0f, -0.5f, 0f);

    [Header("Gameplay detection")]
    [Min(0.01f)]
    [SerializeField] private float horizontalRadius = 5f;

    [Min(0f)]
    [SerializeField] private float maxHeightDifference = 1.5f;

    [Tooltip("Set this to the biggest extraHeightAllowance used by your enemies.")]
    [Min(0f)]
    [SerializeField] private float maxExpectedEnemyExtraHeight = 0f;

    [Min(0f)]
    [SerializeField] private float broadPhasePadding = 0.25f;

    [SerializeField] private LayerMask candidateLayers = ~0;

    [Header("Optional angle check")]
    [SerializeField] private bool useAngleCheck = false;

    [Range(0f, 360f)]
    [SerializeField] private float maxHorizontalAngle = 180f;

    [Tooltip("If null, the player's transform.forward is used.")]
    [SerializeField] private Transform forwardReference;

    [Header("Debug gizmos")]
    [SerializeField] private bool drawZoneGizmo = true;
    [SerializeField] private bool drawOnlyWhenSelected = true;
    [SerializeField] private bool drawBroadPhaseSphere = false;
    [SerializeField] private Color zoneGizmoColor = new Color(0.35f, 1f, 0.35f, 1f);
    [SerializeField] private Color broadPhaseGizmoColor = new Color(0.2f, 0.8f, 1f, 1f);

    private Transform zoneTransform;
    private SphereCollider zoneCollider;
    private Rigidbody zoneBody;
    private EnemyDetectorTriggerProxy triggerProxy;

    private readonly HashSet<EnemyDetectable> broadPhaseCandidates = new HashSet<EnemyDetectable>();
    private readonly HashSet<EnemyDetectable> detectedEnemies = new HashSet<EnemyDetectable>();
    private readonly Dictionary<EnemyDetectable, int> overlapCounts = new Dictionary<EnemyDetectable, int>();
    private readonly List<EnemyDetectable> tempBuffer = new List<EnemyDetectable>();

    public event Action<EnemyDetectable> EnemyEnteredDetection;
    public event Action<EnemyDetectable> EnemyExitedDetection;

    public IReadOnlyCollection<EnemyDetectable> DetectedEnemies => detectedEnemies;

    public Vector3 ZoneCenterWorld
    {
        get
        {
            if (zoneTransform != null)
            {
                return zoneTransform.position;
            }

            return transform.TransformPoint(zoneLocalPosition);
        }
    }

    public float HorizontalRadius => horizontalRadius;
    public float MaxHeightDifference => maxHeightDifference;

    public float BroadPhaseRadius
    {
        get
        {
            float verticalReach = maxHeightDifference + maxExpectedEnemyExtraHeight;
            return Mathf.Sqrt(horizontalRadius * horizontalRadius + verticalReach * verticalReach) + broadPhasePadding;
        }
    }

    private void Reset()
    {
        EnsureZoneExists();
        ApplyZoneSettings();
    }

    private void Awake()
    {
        EnsureZoneExists();
        ApplyZoneSettings();
        RefreshDetections();
    }

    private void LateUpdate()
    {
        RefreshDetections();
    }

    private void OnDisable()
    {
        ClearAllDetections();
    }

    private void OnValidate()
    {
        horizontalRadius = Mathf.Max(0.01f, horizontalRadius);
        maxHeightDifference = Mathf.Max(0f, maxHeightDifference);
        maxExpectedEnemyExtraHeight = Mathf.Max(0f, maxExpectedEnemyExtraHeight);
        broadPhasePadding = Mathf.Max(0f, broadPhasePadding);

        if (!Application.isPlaying)
        {
            EnsureZoneExists();
        }

        ApplyZoneSettings();
    }

    [ContextMenu("Rebuild Hidden Enemy Zone")]
    private void RebuildHiddenEnemyZone()
    {
        EnsureZoneExists();
        ApplyZoneSettings();
        RefreshDetections();
    }

    internal void NotifyBroadPhaseEnter(Collider other)
    {
        EnemyDetectable enemy = GetEnemyFromCollider(other);
        if (enemy == null)
        {
            return;
        }

        overlapCounts.TryGetValue(enemy, out int count);
        overlapCounts[enemy] = count + 1;
        broadPhaseCandidates.Add(enemy);

        EvaluateEnemy(enemy);
    }

    internal void NotifyBroadPhaseExit(Collider other)
    {
        EnemyDetectable enemy = GetEnemyFromCollider(other);
        if (enemy == null)
        {
            return;
        }

        if (!overlapCounts.TryGetValue(enemy, out int count))
        {
            return;
        }

        count--;

        if (count <= 0)
        {
            overlapCounts.Remove(enemy);
            broadPhaseCandidates.Remove(enemy);

            if (detectedEnemies.Remove(enemy))
            {
                EnemyExitedDetection?.Invoke(enemy);
            }
        }
        else
        {
            overlapCounts[enemy] = count;
        }
    }

    public bool IsEnemyCurrentlyDetected(EnemyDetectable enemy)
    {
        return enemy != null && detectedEnemies.Contains(enemy);
    }

    public EnemyDetectable GetClosestDetectedEnemy()
    {
        EnemyDetectable closest = null;
        float bestSqrDistance = float.PositiveInfinity;
        Vector3 center = ZoneCenterWorld;

        foreach (EnemyDetectable enemy in detectedEnemies)
        {
            if (enemy == null)
            {
                continue;
            }

            float sqrDistance = (enemy.GetDetectionPosition() - center).sqrMagnitude;
            if (sqrDistance < bestSqrDistance)
            {
                bestSqrDistance = sqrDistance;
                closest = enemy;
            }
        }

        return closest;
    }

    private void EnsureZoneExists()
    {
        if (zoneTransform == null)
        {
            Transform existing = transform.Find(zoneChildName);

            if (existing != null)
            {
                zoneTransform = existing;
            }
            else
            {
                GameObject zoneObject = new GameObject(zoneChildName);
                zoneTransform = zoneObject.transform;
                zoneTransform.SetParent(transform, false);
            }
        }

        zoneTransform.name = zoneChildName;
        zoneTransform.SetParent(transform, false);
        zoneTransform.localRotation = Quaternion.identity;
        zoneTransform.localScale = Vector3.one;

        RemoveVisualComponents(zoneTransform.gameObject);

        zoneCollider = zoneTransform.GetComponent<SphereCollider>();
        if (zoneCollider == null)
        {
            zoneCollider = zoneTransform.gameObject.AddComponent<SphereCollider>();
        }

        Collider[] allColliders = zoneTransform.GetComponents<Collider>();
        for (int i = 0; i < allColliders.Length; i++)
        {
            if (allColliders[i] != zoneCollider)
            {
                SafeDestroy(allColliders[i]);
            }
        }

        zoneCollider.isTrigger = true;
        zoneCollider.center = Vector3.zero;

        zoneBody = zoneTransform.GetComponent<Rigidbody>();
        if (zoneBody == null)
        {
            zoneBody = zoneTransform.gameObject.AddComponent<Rigidbody>();
        }

        zoneBody.isKinematic = true;
        zoneBody.useGravity = false;
        zoneBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        zoneBody.interpolation = RigidbodyInterpolation.Interpolate;

        triggerProxy = zoneTransform.GetComponent<EnemyDetectorTriggerProxy>();
        if (triggerProxy == null)
        {
            triggerProxy = zoneTransform.gameObject.AddComponent<EnemyDetectorTriggerProxy>();
        }

        triggerProxy.Initialize(this);
    }

    private void ApplyZoneSettings()
    {
        if (zoneTransform == null)
        {
            return;
        }

        zoneTransform.localPosition = zoneLocalPosition;
        zoneTransform.localRotation = Quaternion.identity;
        zoneTransform.localScale = Vector3.one;

        if (zoneCollider != null)
        {
            zoneCollider.center = Vector3.zero;
            zoneCollider.radius = BroadPhaseRadius;
        }
    }

    private void RefreshDetections()
    {
        tempBuffer.Clear();

        foreach (EnemyDetectable enemy in broadPhaseCandidates)
        {
            if (enemy == null || !enemy.gameObject.activeInHierarchy)
            {
                tempBuffer.Add(enemy);
                continue;
            }

            EvaluateEnemy(enemy);
        }

        for (int i = 0; i < tempBuffer.Count; i++)
        {
            ForceRemoveEnemy(tempBuffer[i]);
        }

        tempBuffer.Clear();
    }

    private void EvaluateEnemy(EnemyDetectable enemy)
    {
        bool shouldBeDetected = PassesFinalFilters(enemy);
        bool isCurrentlyDetected = detectedEnemies.Contains(enemy);

        if (shouldBeDetected && !isCurrentlyDetected)
        {
            detectedEnemies.Add(enemy);
            EnemyEnteredDetection?.Invoke(enemy);
        }
        else if (!shouldBeDetected && isCurrentlyDetected)
        {
            detectedEnemies.Remove(enemy);
            EnemyExitedDetection?.Invoke(enemy);
        }
    }

    private bool PassesFinalFilters(EnemyDetectable enemy)
    {
        if (enemy == null || !enemy.IsDetectableNow)
        {
            return false;
        }

        Vector3 center = ZoneCenterWorld;
        Vector3 target = enemy.GetDetectionPosition();
        Vector3 delta = target - center;

        Vector2 flatDelta = new Vector2(delta.x, delta.z);
        if (flatDelta.sqrMagnitude > horizontalRadius * horizontalRadius)
        {
            return false;
        }

        float allowedHeight = maxHeightDifference + enemy.ExtraHeightAllowance;
        if (Mathf.Abs(delta.y) > allowedHeight)
        {
            return false;
        }

        if (useAngleCheck)
        {
            Transform reference = forwardReference != null ? forwardReference : transform;

            Vector3 flatForward = reference.forward;
            flatForward.y = 0f;

            Vector3 flatToTarget = new Vector3(delta.x, 0f, delta.z);

            if (flatForward.sqrMagnitude > 0.0001f && flatToTarget.sqrMagnitude > 0.0001f)
            {
                float angle = Vector3.Angle(flatForward.normalized, flatToTarget.normalized);
                if (angle > maxHorizontalAngle * 0.5f)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private EnemyDetectable GetEnemyFromCollider(Collider other)
    {
        if (other == null)
        {
            return null;
        }

        EnemyDetectable enemy = other.GetComponentInParent<EnemyDetectable>();
        if (enemy == null)
        {
            return null;
        }

        if (enemy.transform == transform || enemy.transform.IsChildOf(transform))
        {
            return null;
        }

        bool allowedLayer = (candidateLayers.value & (1 << enemy.gameObject.layer)) != 0;
        if (!allowedLayer)
        {
            return null;
        }

        return enemy;
    }

    private void ForceRemoveEnemy(EnemyDetectable enemy)
    {
        broadPhaseCandidates.Remove(enemy);
        overlapCounts.Remove(enemy);

        if (detectedEnemies.Remove(enemy))
        {
            EnemyExitedDetection?.Invoke(enemy);
        }
    }

    private void ClearAllDetections()
    {
        tempBuffer.Clear();

        foreach (EnemyDetectable enemy in detectedEnemies)
        {
            tempBuffer.Add(enemy);
        }

        detectedEnemies.Clear();
        broadPhaseCandidates.Clear();
        overlapCounts.Clear();

        for (int i = 0; i < tempBuffer.Count; i++)
        {
            if (tempBuffer[i] != null)
            {
                EnemyExitedDetection?.Invoke(tempBuffer[i]);
            }
        }

        tempBuffer.Clear();
    }

    private void RemoveVisualComponents(GameObject target)
    {
        MeshRenderer meshRenderer = target.GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            SafeDestroy(meshRenderer);
        }

        MeshFilter meshFilter = target.GetComponent<MeshFilter>();
        if (meshFilter != null)
        {
            SafeDestroy(meshFilter);
        }
    }

    private static void SafeDestroy(UnityEngine.Object obj)
    {
        if (obj == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Destroy(obj);
        }
        else
        {
            DestroyImmediate(obj);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!drawZoneGizmo || drawOnlyWhenSelected)
        {
            return;
        }

        DrawDebugGizmos();
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawZoneGizmo || !drawOnlyWhenSelected)
        {
            return;
        }

        DrawDebugGizmos();
    }

    private void DrawDebugGizmos()
    {
        Vector3 center = ZoneCenterWorld;
        DrawWireCylinder(center, horizontalRadius, maxHeightDifference, zoneGizmoColor);

        if (drawBroadPhaseSphere)
        {
            Gizmos.color = broadPhaseGizmoColor;
            Gizmos.DrawWireSphere(center, BroadPhaseRadius);
        }
    }

    private static void DrawWireCylinder(Vector3 center, float radius, float halfHeight, Color color)
    {
        using (new Handles.DrawingScope(color))
        {
            Vector3 top = center + Vector3.up * halfHeight;
            Vector3 bottom = center - Vector3.up * halfHeight;

            Handles.DrawWireDisc(top, Vector3.up, radius);
            Handles.DrawWireDisc(bottom, Vector3.up, radius);

            Handles.DrawLine(top + Vector3.forward * radius, bottom + Vector3.forward * radius);
            Handles.DrawLine(top - Vector3.forward * radius, bottom - Vector3.forward * radius);
            Handles.DrawLine(top + Vector3.right * radius, bottom + Vector3.right * radius);
            Handles.DrawLine(top - Vector3.right * radius, bottom - Vector3.right * radius);
        }
    }
#endif
}