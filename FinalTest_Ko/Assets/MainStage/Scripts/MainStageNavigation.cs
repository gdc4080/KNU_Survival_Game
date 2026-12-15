using UnityEngine;
using UnityEngine.AI;

namespace MainStage
{
    [DefaultExecutionOrder(-200)]
    public sealed class MainStageNavigation : MonoBehaviour
    {
        public NavMeshData data;
        NavMeshDataInstance instance;
        void OnEnable() { if (data) instance = NavMesh.AddNavMeshData(data); }
        void OnDisable() { if (instance.valid) instance.Remove(); }
    }
}
