using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace CommunityNPCs
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class CommunityNpcWander : MonoBehaviour
    {
        private static readonly int IsWalkingHash = Animator.StringToHash("IsWalking");

        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Animator characterAnimator;
        [SerializeField] private Transform wanderCenter;
        [SerializeField, Min(1f)] private float wanderRadius = 18f;
        [SerializeField, Min(0.1f)] private float minimumPause = 0.8f;
        [SerializeField, Min(0.1f)] private float maximumPause = 3.5f;
        [SerializeField, Min(1)] private int destinationAttempts = 24;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponent<NavMeshAgent>();

            if (characterAnimator == null)
                characterAnimator = GetComponentInChildren<Animator>();

            agent.updateRotation = true;
            agent.updatePosition = true;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = Random.Range(10, 90);

            if (characterAnimator != null)
                characterAnimator.applyRootMotion = false;
        }

        private IEnumerator Start()
        {
            // Stagger departures so the whole crowd does not move in lockstep.
            yield return new WaitForSeconds(Random.Range(0f, 5f));

            while (isActiveAndEnabled)
            {
                if (!agent.isOnNavMesh && !PlaceAgentOnNavMesh())
                {
                    yield return new WaitForSeconds(1f);
                    continue;
                }

                if (TryChooseDestination(out Vector3 destination) && agent.SetDestination(destination))
                {
                    agent.isStopped = false;
                    SetWalking(true);

                    float travelDeadline = Time.time + 45f;
                    while (isActiveAndEnabled && Time.time < travelDeadline)
                    {
                        if (!agent.pathPending &&
                            (agent.pathStatus != NavMeshPathStatus.PathComplete ||
                             (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.15f)))
                        {
                            break;
                        }

                        yield return null;
                    }

                    agent.isStopped = true;
                    SetWalking(false);
                }

                yield return new WaitForSeconds(Random.Range(minimumPause, maximumPause));
            }
        }

        public void Configure(Transform center, float radius)
        {
            wanderCenter = center;
            wanderRadius = Mathf.Max(1f, radius);
        }

        private bool PlaceAgentOnNavMesh()
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, agent.areaMask))
                return agent.Warp(hit.position);

            return false;
        }

        private bool TryChooseDestination(out Vector3 destination)
        {
            Vector3 center = wanderCenter != null ? wanderCenter.position : transform.position;

            for (int attempt = 0; attempt < destinationAttempts; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);

                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, agent.areaMask))
                    continue;

                if (Vector3.Distance(center, hit.position) > wanderRadius + 0.5f)
                    continue;

                var path = new NavMeshPath();
                if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                    continue;

                if (Vector3.Distance(transform.position, hit.position) < 2.5f)
                    continue;

                destination = hit.position;
                return true;
            }

            destination = transform.position;
            return false;
        }

        private void SetWalking(bool walking)
        {
            if (characterAnimator != null)
                characterAnimator.SetBool(IsWalkingHash, walking);
        }
    }
}
