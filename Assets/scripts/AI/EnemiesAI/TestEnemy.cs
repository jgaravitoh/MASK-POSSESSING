using UnityEngine;
using UnityEngine.AI;

public class TestEnemyAgent : MonoBehaviour
{
    public Transform pointA;
    public Transform pointB;
    public Transform player;

    public float detectionRange = 5f;

    private NavMeshAgent agent;
    private Node root;

    private bool goingToA = true;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        BuildDecisionTree();
    }

    void Update()
    {
        root.Execute();
    }

    void BuildDecisionTree()
    {
        ActionNode patrol = new ActionNode(Patrol);
        ActionNode chase = new ActionNode(ChasePlayer);

        root = new DecisionNode(
            PlayerInRange,
            chase,
            patrol
        );
    }

    bool PlayerInRange()
    {
        float dist = Vector3.Distance(transform.position, player.position);
        return dist < detectionRange;
    }

    void Patrol()
    {
        if (goingToA)
        {
            agent.SetDestination(pointA.position);

            if (Vector3.Distance(transform.position, pointA.position) < 1f)
                goingToA = false;
        }
        else
        {
            agent.SetDestination(pointB.position);

            if (Vector3.Distance(transform.position, pointB.position) < 1f)
                goingToA = true;
        }
    }

    void ChasePlayer()
    {
        agent.SetDestination(player.position);
    }
}