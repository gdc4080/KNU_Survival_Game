using System;
using System.Collections.Generic;
using UnityEngine;

namespace MainStage
{
    public static class MainStageZombieRagdoll
    {
        [Serializable] class Skeleton { public Segment[] bones; }
        [Serializable] class Segment { public string name, parent; public float length; }

        public static void Release(Transform visual, Transform corpse, Vector3 impactDirection = default, float pushScale = 1f)
        {
            var skeleton = JsonUtility.FromJson<Skeleton>(Resources.Load<TextAsset>("ZombieSkeleton").text);
            var bones = new Dictionary<string, Transform>();
            foreach (var t in visual.GetComponentsInChildren<Transform>()) bones[t.name] = t;
            var bodies = new Dictionary<string, Rigidbody>();
            var colliders = new List<Collider>();
            var push = Vector3.ProjectOnPlane(impactDirection, Vector3.up);
            push = push.sqrMagnitude > .001f ? push.normalized : -visual.forward;
            // Build in world units so Blender's imported armature scale never scales PhysX joints.
            foreach (var segment in skeleton.bones)
            {
                Transform bone = bones[segment.name];
                bool torso = segment.name == "Spine" || segment.name == "Hips";
                bool head = segment.name == "Head";
                Vector3 axis = head ? visual.up : bone.position - bone.parent.position;
                foreach (var child in skeleton.bones)
                    if (child.parent == segment.name) { axis = bones[child.name].position - bone.position; break; }
                if (torso) axis = bones[segment.name == "Spine" ? "Head" : "Spine"].position - bone.position;
                Transform proxy = new GameObject(segment.name + " physics").transform;
                proxy.SetParent(corpse, false);
                proxy.SetPositionAndRotation(bone.position, Quaternion.FromToRotation(Vector3.up, axis.normalized));
                var shape = proxy.gameObject.AddComponent<CapsuleCollider>();
                shape.radius = torso ? .15f : head ? .125f : segment.name.EndsWith("Thigh") ? .095f : .065f;
                shape.height = Mathf.Max(2 * shape.radius, segment.length);
                shape.center = Vector3.up * segment.length * .5f;
                foreach (var other in colliders) Physics.IgnoreCollision(other, shape);
                colliders.Add(shape);
                var body = proxy.gameObject.AddComponent<Rigidbody>();
                body.mass = torso ? 10 : head ? 3 : 2;
                body.solverIterations = 12;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                bodies.Add(segment.name, body);
                if (bodies.TryGetValue(segment.parent, out var parentBody))
                {
                    var joint = proxy.gameObject.AddComponent<CharacterJoint>();
                    joint.connectedBody = parentBody;
                    joint.enableProjection = true;
                    float swing = torso || head ? 25 : 50;
                    joint.swing1Limit = new SoftJointLimit { limit = swing };
                    joint.swing2Limit = new SoftJointLimit { limit = swing * .65f };
                    joint.lowTwistLimit = new SoftJointLimit { limit = -25 };
                    joint.highTwistLimit = new SoftJointLimit { limit = 25 };
                }
                bone.SetParent(proxy, true);
                // Let the upper body lead; the slower legs stay near the last footfall.
                float speed = segment.name == "Spine" || head ? 2.2f :
                    segment.name == "Hips" ? .95f : segment.name.Contains("Arm") || segment.name.Contains("Forearm") ? 1.4f : .22f;
                body.linearVelocity = push * (speed * pushScale);
                if (segment.name == "Spine")
                    body.angularVelocity = Vector3.Cross(Vector3.up, push) * 2.1f;
            }
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
        }
    }
}

