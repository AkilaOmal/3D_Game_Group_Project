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
        private NavMeshDataInstance instance;
        private NavMeshLinkInstance[] links;
        public static CommunityNavMesh Active { get; private set; }

        private void OnEnable()
        {
            if (data == null) return;
            instance = NavMesh.AddNavMeshData(data);
            Active = this;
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
            return false;
        }
    }
}
