using UnityEngine;

namespace MainStage
{
    public sealed class MainStageSurvivorIdle : MonoBehaviour
    {
        public Transform body, head, leftArm, rightArm;
        public int variant;
        Quaternion torsoRest, headRest, leftRest, rightRest;
        Vector3 up, right, forward, headUp, headRight;
        float clock;

        void Awake()
        {
            torsoRest = body.localRotation;
            headRest = head.localRotation;
            leftRest = leftArm.localRotation;
            rightRest = rightArm.localRotation;
            up = body.parent.InverseTransformDirection(Vector3.up);
            var facing = Vector3.ProjectOnPlane(head.position-body.position,Vector3.up).normalized;
            forward = body.parent.InverseTransformDirection(facing);
            right = Vector3.Cross(up,forward);
            headUp = Quaternion.Inverse(torsoRest)*up;
            headRight = Quaternion.Inverse(torsoRest)*right;
            clock = variant * 4.137f;
        }

        void LateUpdate()
        {
            clock += Time.deltaTime * (.88f + .047f * variant);
            float breath = Mathf.Sin(clock*1.87f);
            float sway = Mathf.Sin(clock*.83f + variant);
            float glance = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.13f,.86f,Mathf.Sin(clock*.96f)));
            float look = glance * Mathf.Sin(clock*.42f + variant*2.3f);
            body.localRotation = Quaternion.AngleAxis(2.4f*sway,forward)
                * Quaternion.AngleAxis(1.65f*breath+1.3f,right)
                * Quaternion.AngleAxis(4f*look,up) * torsoRest;
            head.localRotation = Quaternion.AngleAxis(25f*look + 3f*sway,headUp)
                * Quaternion.AngleAxis(6f*glance-1.1f*breath,headRight) * headRest;
            float ease = Mathf.Sin(clock*1.19f);
            leftArm.localRotation = Quaternion.AngleAxis(-2f*breath+2.3f*ease,headRight)*leftRest;
            rightArm.localRotation = Quaternion.AngleAxis(-2f*breath-2.3f*ease,headRight)*rightRest;
        }
    }
}
