using UnityEngine;

namespace MainStage
{
    public sealed class MainStageRollerDoor : MonoBehaviour
    {
        public Transform[] slats;
        public BoxCollider curtain;
        readonly Collider[] nearby = new Collider[64];
        const float Height = 3.18f;
        float lift;
        float holdUntil;

        void FixedUpdate()
        {
            var count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(0, 1.4f, 0),
                new Vector3(2.5f, 1.5f, 3.8f), nearby, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            bool occupied = count == nearby.Length;
            for (int i = 0; i < count && !occupied; i++)
                occupied = nearby[i].GetComponentInParent<MainStagePlayer>() ||
                           nearby[i].GetComponentInParent<MainStageZombieMotion>();
            if (occupied) holdUntil = Time.time + .9f;
            bool opening = occupied || Time.time < holdUntil;
            float next = Mathf.MoveTowards(lift, opening ? Height : 0f,
                (opening ? 3.8f : 1.65f) * Time.fixedDeltaTime);
            SetLift(next);
        }

        public void SetRoundOpening(float fraction) => SetLift(Height * Mathf.Clamp01(fraction));

        void SetLift(float next)
        {
            if (next == lift) return;
            lift = next;
            float pitch = Height / slats.Length;
            for (int i = 0; i < slats.Length; i++)
            {
                var slat = slats[i];
                float bottom = lift + i * pitch;
                slat.gameObject.SetActive(bottom < Height);
                slat.localPosition = new Vector3(0, bottom + pitch * .5f, -.16f);
            }
            float remaining = Height - lift;
            curtain.enabled = remaining > .001f;
            curtain.center = new Vector3(0, lift + remaining * .5f, -.16f);
            curtain.size = new Vector3(4.16f, Mathf.Max(.001f, remaining), .13f);
        }
    }
}
