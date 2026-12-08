using UnityEngine;
using UnityEngine.AI;

namespace Stage01
{
    [DefaultExecutionOrder(-200)]
    public sealed class Stage01Navigation : MonoBehaviour
    {
        public NavMeshData data;
        NavMeshDataInstance instance;
        void OnEnable() { if (data) instance = NavMesh.AddNavMeshData(data); }
        void OnDisable() { if (instance.valid) instance.Remove(); }
    }
}
