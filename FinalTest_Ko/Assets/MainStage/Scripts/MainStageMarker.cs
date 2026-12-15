using UnityEngine;
namespace MainStage
{
    public sealed class MainStageMarker : MonoBehaviour
    {
        public enum Kind { ZombieEntry, PlayerSpawn, UpgradeSpace }
        public Kind kind;
        public string description;
        void OnDrawGizmos()
        {
            Gizmos.color = kind == Kind.ZombieEntry ? new Color(1,.35f,.12f) : Color.cyan;
            Gizmos.DrawWireSphere(transform.position + Vector3.up, .65f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 2.5f);
            Gizmos.DrawRay(transform.position + Vector3.up, transform.forward * 2);
        }
    }
}
