using UnityEngine;

[DisallowMultipleComponent]
public class EnemyDetectorTriggerProxy : MonoBehaviour
{
    private PlayerEnemyDetector owner;

    public void Initialize(PlayerEnemyDetector detector)
    {
        owner = detector;
    }

    private void Awake()
    {
        if (owner == null)
        {
            owner = GetComponentInParent<PlayerEnemyDetector>();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        owner?.NotifyBroadPhaseEnter(other);
    }

    private void OnTriggerExit(Collider other)
    {
        owner?.NotifyBroadPhaseExit(other);
    }
}