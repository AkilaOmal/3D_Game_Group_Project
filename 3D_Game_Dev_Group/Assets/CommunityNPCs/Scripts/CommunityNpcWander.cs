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
        [SerializeField, Min(1f)] private float wanderRadius = 60f;
        [SerializeField, Min(0.1f)] private float minimumPause = 0.8f;
        [SerializeField, Min(0.1f)] private float maximumPause = 3.5f;
        [SerializeField, Min(1)] private int destinationAttempts = 24;

        private Vector3 homePosition;
        private int previousArea = -1;

        private void Awake()
        {
            homePosition = transform.position;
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
            yield return new WaitForSeconds(Random.Range(0f, 5f));
            while (isActiveAndEnabled)
            {
                if (!agent.isOnNavMesh && !PlaceAgentOnNavMesh())
                {
                    yield return new WaitForSeconds(1f);
                    continue;
                }

                CommunityNavMesh navigation = CommunityNavMesh.Active;
                bool found;
                Vector3 destination;
                if (navigation != null)
                {
                    found = navigation.TryChooseDestination(agent, previousArea, out destination, out int area);
                    if (found) previousArea = area;
                }
                else
                {
                    found = TryChooseDestination(out destination);
                }

                if (found && agent.SetDestination(destination))
                {
                    agent.isStopped = false;
                    SetWalking(true);
                    Vector3 lastPosition = transform.position;
                    float stoppedTime = 0f;
                    while (isActiveAndEnabled && agent.isOnNavMesh)
                    {
                        if (!agent.pathPending &&
                            (agent.pathStatus != NavMeshPathStatus.PathComplete ||
                             !agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.15f))
                            break;
                        if (Vector3.Distance(transform.position, lastPosition) > 0.2f)
                        {
                            lastPosition = transform.position;
                            stoppedTime = 0f;
                        }
                        else if ((stoppedTime += Time.deltaTime) > 10f)
                        {
                            break;
                        }
                        yield return null;
                    }
                    if (agent.isOnNavMesh)
                    {
                        agent.isStopped = true;
                        agent.ResetPath();
                    }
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
            return NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, agent.areaMask)
                && agent.Warp(hit.position);
        }

        private bool TryChooseDestination(out Vector3 destination)
        {
            Vector3 center = wanderCenter != null ? wanderCenter.position : homePosition;
            for (int attempt = 0; attempt < destinationAttempts; attempt++)
            {
                Vector2 offset = Random.insideUnitCircle * wanderRadius;
                Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 50f, agent.areaMask))
                    continue;

                // Reject nearby floors and distant edges found by the vertical search.
                Vector2 horizontalError = new Vector2(hit.position.x - candidate.x, hit.position.z - candidate.z);
                if (horizontalError.sqrMagnitude > 16f ||
                    Vector2.Distance(new Vector2(hit.position.x, hit.position.z), new Vector2(center.x, center.z)) > wanderRadius + 0.5f ||
                    Vector3.Distance(transform.position, hit.position) < 6f)
                    continue;

                var path = new NavMeshPath();
                if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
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
