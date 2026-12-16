using System;
using UnityEngine;
using UnityEngine.AI;

namespace CommunityNPCs
{
    [DisallowMultipleComponent]
    public sealed class CommunityNavMesh : MonoBehaviour
    {
        [Serializable]
        public struct RoamArea
        {
            public Vector3 center;
            public float radius;

            public RoamArea(Vector3 center, float radius)
            {
                this.center = center;
                this.radius = radius;
            }
        }

        [Serializable]
        public struct Connection
        {
            public Vector3 start;
            public Vector3 end;

            public Connection(Vector3 start, Vector3 end)
            {
                this.start = start;
                this.end = end;
            }
        }

        [SerializeField] private NavMeshData data;
        [SerializeField] private RoamArea[] areas = Array.Empty<RoamArea>();
        [SerializeField] private Connection[] connections = Array.Empty<Connection>();
        [SerializeField] private GameObject villageLeader;
        [SerializeField, Min(8f)] private float leaderRoamRadius = 28f;
        private Transform leaderPosition;
        private NavMeshDataInstance instance;
        private NavMeshLinkInstance[] links;
        public static CommunityNavMesh Active { get; private set; }

        private void OnEnable()
        {
            if (data == null) return;
            instance = NavMesh.AddNavMeshData(data);
            Active = this;
            Animator leaderAnimator = villageLeader != null ? villageLeader.GetComponentInChildren<Animator>(true) : null;
            leaderPosition = leaderAnimator != null ? leaderAnimator.transform : null;
            links = new NavMeshLinkInstance[connections.Length];
            for (int i = 0; i < connections.Length; i++)
                links[i] = NavMesh.AddLink(CreateLink(connections[i]));
        }

        private void OnDisable()
        {
            if (links != null)
                foreach (NavMeshLinkInstance link in links)
                    if (link.valid) link.Remove();
            if (instance.valid) instance.Remove();
            if (Active == this) Active = null;
        }

        public static NavMeshLinkData CreateLink(Connection connection)
        {
            return new NavMeshLinkData {
                startPosition = connection.start, endPosition = connection.end,
                width = 3f, bidirectional = true, area = 0, agentTypeID = 0, costModifier = -1f
            };
        }

        public void Configure(NavMeshData navigationData, RoamArea[] roamAreas, Connection[] linksToAdd)
        {
            data = navigationData;
            areas = roamAreas ?? Array.Empty<RoamArea>();
            connections = linksToAdd ?? Array.Empty<Connection>();
        }

        public bool TryChooseDestination(NavMeshAgent agent, int previousArea, out Vector3 destination, out int chosenArea)
        {
            destination = agent.transform.position;
            chosenArea = -1;
            bool nearLeader = leaderPosition != null &&
                HorizontalDistance(agent.transform.position, leaderPosition.position) <= leaderRoamRadius * 2f;
            if (nearLeader && UnityEngine.Random.value < 0.85f && TryChooseLeaderDestination(agent, out destination))
            {
                chosenArea = -2;
                return true;
            }
            if (areas.Length == 0) return false;
            int first = UnityEngine.Random.Range(0, areas.Length);
            for (int pass = 0; pass < 2; pass++)
            for (int step = 0; step < areas.Length; step++)
            {
                int index = (first + step) % areas.Length;
                if ((pass == 0 && index == previousArea && areas.Length > 1) ||
                    (pass == 1 && index != previousArea)) continue;
                RoamArea area = areas[index];
                var areaPath = new NavMeshPath();
                if (!agent.CalculatePath(area.center, areaPath) || areaPath.status != NavMeshPathStatus.PathComplete) continue;
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    float scale = attempt < 8 ? 1f : attempt < 16 ? 0.5f : attempt < 24 ? 0.25f : 0.125f;
                    Vector2 offset = UnityEngine.Random.insideUnitCircle * area.radius * scale;
                    Vector3 candidate = area.center + new Vector3(offset.x, 0f, offset.y);
                    if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 12f, agent.areaMask)) continue;
                    Vector2 error = new Vector2(hit.position.x - candidate.x, hit.position.z - candidate.z);
                    if (error.sqrMagnitude > 9f || Mathf.Abs(hit.position.y - area.center.y) > 8f ||
                        Vector3.Distance(agent.transform.position, hit.position) < 4f) continue;
                    var path = new NavMeshPath();
                    if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    destination = hit.position;
                    chosenArea = index;
                    return true;
                }
            }
            if (nearLeader && TryChooseLeaderDestination(agent, out destination))
            {
                chosenArea = -2;
                return true;
            }
            return false;
        }

        private bool TryChooseLeaderDestination(NavMeshAgent agent, out Vector3 destination)
        {
            destination = agent.transform.position;
            Vector3 center = leaderPosition.position;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float radius = UnityEngine.Random.Range(7f, leaderRoamRadius);
                Vector3 candidate = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 5f, agent.areaMask) ||
                    HorizontalDistance(candidate, hit.position) > 2.5f ||
                    Mathf.Abs(hit.position.y - center.y) > 4f ||
                    HorizontalDistance(center, hit.position) < 5f ||
                    Vector3.Distance(agent.transform.position, hit.position) < 4f) continue;
                var path = new NavMeshPath();
                if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                Vector3[] corners = path.corners;
                bool crossesLeader = false;
                for (int i = 1; i < corners.Length; i++)
                    if (DistanceToSegmentXZ(center, corners[i - 1], corners[i]) < 3f &&
                        HorizontalDistance(center, corners[i - 1]) >= 3f) crossesLeader = true;
                if (crossesLeader) continue;
                destination = hit.position;
                return true;
            }
            return false;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        private static float DistanceToSegmentXZ(Vector3 point, Vector3 start, Vector3 end)
        {
            Vector2 p = new Vector2(point.x, point.z);
            Vector2 a = new Vector2(start.x, start.z);
            Vector2 delta = new Vector2(end.x - start.x, end.z - start.z);
            float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, delta) / delta.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + t * delta);
        }
    }
}
