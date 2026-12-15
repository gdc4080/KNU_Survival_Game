using System.Collections.Generic;
using UnityEngine;

namespace MainStage
{
    // Recover the glove's animation joints from its Blender pose guides.
    sealed class MainStageReloadFingers
    {
        sealed class Digit
        {
            public Transform[] parts;
            public Vector3[] joints;
            public bool thumb;
            public Vector3[] solved;
        }
        readonly Transform pose, palm;
        readonly Vector3 palmRest;
        readonly Dictionary<Transform, Quaternion> rotations = new Dictionary<Transform, Quaternion>();
        readonly Matrix4x4 rotationAxes;
        readonly List<Digit> digits = new List<Digit>();
        readonly Transform[] palmAttachments;
        readonly Vector3[] attachmentOffsets;
        public MainStageReloadFingers(Transform weapon)
        {
            pose = weapon;
            var named = new Dictionary<string, Transform>();
            foreach (var part in pose.GetComponentsInChildren<Transform>(true))
                named[part.name] = part;
            palm = named["Left support palm"];
            palmRest = pose.InverseTransformPoint(palm.position);
            var toParent = palm.parent.worldToLocalMatrix * pose.localToWorldMatrix;
            float sign = Mathf.Sign(toParent.determinant);
            rotationAxes = Matrix4x4.identity;
            for (int i = 0; i < 3; i++)
                rotationAxes.SetColumn(i, ((Vector3)toParent.GetColumn(i)).normalized * sign);
            palmAttachments = new[] { named["Left support knuckle pad"], named["Left support wrist"], named["Left support cuff"] };
            attachmentOffsets = new Vector3[palmAttachments.Length];
            Remember(palm);
            for (int i = 0; i < palmAttachments.Length; i++)
            {
                var attachment = palmAttachments[i];
                attachmentOffsets[i] = pose.InverseTransformPoint(attachment.position) - palmRest;
                Remember(attachment);
            }
            for (int i = 0; i < 5; i++)
            {
                bool thumb = i == 4;
                string suffix = i == 0 || thumb ? "" : "." + i.ToString("000");
                string[] names = thumb ? new[]{"thumb base","thumb","thumb end"} :
                    new[]{"finger base","finger under","fingertip","finger end"};
                var digit = new Digit {parts = new Transform[names.Length], joints = new Vector3[names.Length], solved = new Vector3[names.Length], thumb = thumb};
                for (int j = names.Length-1; j >= 0; j--)
                {
                    var part = named["Left support " + names[j] + suffix];
                    digit.parts[j] = part;
                    Remember(part);
                    var point = pose.InverseTransformPoint(part.position) - palmRest;
                    digit.joints[j] = j == names.Length-1 ? point : 2*point-digit.joints[j+1];
                }
                digits.Add(digit);
            }
        }
        void Remember(Transform part) => rotations[part] = part.localRotation;
        void Rotate(Transform part, Quaternion turn)
        {
            // A rotation axis reverses sign in a reflected coordinate frame.
            // Unity's Transform.rotation alone discards the mirrored FBX scale.
            var v = rotationAxes.MultiplyVector(new Vector3(turn.x, turn.y, turn.z));
            part.localRotation = new Quaternion(v.x, v.y, v.z, turn.w) * rotations[part];
        }
        void Place(Transform part, Vector3 point, Quaternion turn)
        {
            part.position = pose.TransformPoint(point);
            Rotate(part, turn);
        }
        public void Apply(float open, float grasp, float wristRoll, bool shell, Renderer magazine = null, float magazineReach = 0)
        {
            Quaternion wrist = Quaternion.AngleAxis(wristRoll, Vector3.forward);
            if (magazine)
                wrist = Quaternion.Slerp(Quaternion.identity, Quaternion.LookRotation(Vector3.up, Vector3.right), magazineReach);
            Vector3 origin = pose.InverseTransformPoint(palm.position);
            Rotate(palm,wrist);
            for (int i = 0; i < palmAttachments.Length; i++)
            {
                var attachment = palmAttachments[i];
                Place(attachment,origin+wrist*attachmentOffsets[i],wrist);
            }
            for (int finger = 0; finger < digits.Count; finger++)
            {
                var d = digits[finger];
                var q = wrist;
                Vector3 joint = origin+wrist*d.joints[0];
                for (int j=0; j<d.parts.Length-1; j++)
                {
                    float curl = shell ? (finger < 2 ? 28 : 42) : 24;
                    float angle = d.thumb ? 22*open-32*grasp : -22*open+curl*grasp;
                    q *= Quaternion.AngleAxis(angle,Vector3.forward);
                    Vector3 span = q*(d.joints[j+1]-d.joints[j]);
                    d.solved[j] = joint;
                    Place(d.parts[j],joint+span*.5f,q);
                    joint += span;
                }
                if (magazine && grasp > 0)
                {
                    d.solved[d.solved.Length-1] = joint;
                    // Use the imported magazine surface, including its rotation, for contact.
                    Vector3 centre = pose.InverseTransformPoint(magazine.bounds.center);
                    var probe = pose.TransformPoint(new Vector3(centre.x-.008f,
                        origin.y+(d.thumb ? .021f : .029f-.014f*finger), centre.z+(d.thumb ? -.12f : .12f)));
                    var local = magazine.transform.InverseTransformPoint(probe);
                    var surface = magazine.transform.TransformPoint(magazine.localBounds.ClosestPoint(local));
                    var target = pose.InverseTransformPoint(surface + (probe-surface).normalized*.006f);
                    var root = d.solved[0];
                    for (int iteration=0; iteration<6; iteration++)
                    {
                        var chain = d.solved;
                        chain[chain.Length-1] = Vector3.Lerp(joint,target,grasp);
                        for (int j=chain.Length-2;j>=0;j--)
                            chain[j]=chain[j+1]+(chain[j]-chain[j+1]).normalized*Vector3.Distance(d.joints[j],d.joints[j+1]);
                        chain[0]=root;
                        for (int j=1;j<chain.Length;j++)
                            chain[j]=chain[j-1]+(chain[j]-chain[j-1]).normalized*Vector3.Distance(d.joints[j],d.joints[j-1]);
                    }
                    for (int j=0;j<d.parts.Length-1;j++)
                    {
                        var aim=Quaternion.FromToRotation(d.joints[j+1]-d.joints[j],d.solved[j+1]-d.solved[j]);
                        Place(d.parts[j],(d.solved[j]+d.solved[j+1])*.5f,aim);
                    }
                    joint=d.solved[d.solved.Length-1];
                }
                var tip = d.parts[d.parts.Length-1];
                Place(tip,joint,q);
            }
        }
        public void ResetRotation()
        {
            foreach (var entry in rotations) entry.Key.localRotation=entry.Value;
        }
    }
}
