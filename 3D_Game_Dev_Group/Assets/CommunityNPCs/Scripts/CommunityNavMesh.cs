using UnityEngine;
using UnityEngine.AI;

namespace CommunityNPCs
{
    [DisallowMultipleComponent]
    public sealed class CommunityNavMesh : MonoBehaviour
    {
        [SerializeField] private NavMeshData data;
        private NavMeshDataInstance instance;

        private void OnEnable()
        {
            if (data != null && !instance.valid)
                instance = NavMesh.AddNavMeshData(data);
        }

        private void OnDisable()
        {
            if (instance.valid)
                instance.Remove();
        }

        public void Configure(NavMeshData navigationData)
        {
            data = navigationData;
        }
    }
}
