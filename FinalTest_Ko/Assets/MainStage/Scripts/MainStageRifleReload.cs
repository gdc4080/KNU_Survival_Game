using System.Collections.Generic;
using UnityEngine;

namespace MainStage
{
    // Animate the separate Blender mesh parts without altering their import or bind pose.
    [DefaultExecutionOrder(100)]
    public sealed class MainStageRifleReload : MonoBehaviour
    {
        struct Part { public Transform transform; public Vector3 rest; }
        readonly List<Part> magazine = new List<Part>();
        readonly List<Part> supportHand = new List<Part>();
        MainStageReloadFingers fingers;
        Renderer lowerMagazine, upperMagazine;
        MainStageSidearm gun;
        Vector3 gripOffset;
        Transform discardedMagazine;
        bool magazineReleased;
        Vector3 previousExit;
        bool hasPreviousExit;


        public void Initialize(MainStageSidearm owner)
        {
            gun = owner;
            if (gun.automatic) fingers = new MainStageReloadFingers(gun.weaponPose);
            Vector3 palm = Vector3.zero;
            // The pistol FBX has a mirrored lateral axis; choose the visible left palm.
            string handPrefix = "Left support";
            float leftmost = float.PositiveInfinity;
            foreach (var t in gun.weaponPose.GetComponentsInChildren<Transform>(true))
                if (t.name == "Left support palm" || t.name == "Right palm")
                {
                    float x = gun.weaponPose.InverseTransformPoint(t.position).x;
                    if (x < leftmost) { leftmost = x; handPrefix = t.name.Replace(" palm", ""); }
                }
            foreach (var t in gun.weaponPose.GetComponentsInChildren<Transform>(true))
            {
                var part = new Part { transform = t, rest = t.localPosition };
                if ((gun.automatic && (t.name == "Magazine upper" || t.name == "Magazine lower" || t.name.StartsWith("Magazine rib"))) ||
                    (!gun.automatic && (t.name == "Pistol magazine body" || t.name == "Flared magazine shoe")))
                    magazine.Add(part);
                if (gun.automatic && t.name == "Magazine upper") upperMagazine = t.GetComponent<Renderer>();
                if (gun.automatic && t.name == "Magazine lower") lowerMagazine = t.GetComponent<Renderer>();
                if (t.name.StartsWith(handPrefix)) supportHand.Add(part);
                if (t.name == handPrefix + " palm") palm = gun.weaponPose.InverseTransformPoint(t.position);
            }
            gripOffset = (gun.automatic ? gun.weaponPose.InverseTransformPoint(lowerMagazine.bounds.center) + new Vector3(-.038f,.032f,0) : new Vector3(palm.x, -.119f, -.016f)) - palm;
        }
        static float Ease(float t, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));
        void LateUpdate()
        {
            if (!gun) return;
            if (!gun.Reloading || !gun.weaponPose.gameObject.activeInHierarchy) { ResetPose(); return; }
            float t = gun.ReloadProgress;
            if (!gun.automatic) { AnimatePistol(t); return; }
            // Reach, extract, pause below the receiver, insert, then return to the fore-end.
            float reach = Ease(t, 0, .18f) * (1f - Ease(t, .80f, 1f));
            float extract = Ease(t, .18f, .43f) * (1f - Ease(t, .57f, .78f));
            Vector3 removed = new Vector3(-.035f, -.24f, -.055f) * extract;
            Apply(magazine, removed);
            Apply(supportHand, gripOffset * reach + removed);
            float clasp = Ease(t,.10f,.18f) * (1-Ease(t,.78f,.84f));
            float open = Ease(t,0,.09f)*(1-Ease(t,.10f,.20f)) + Ease(t,.76f,.84f)*(1-Ease(t,.85f,1));
            fingers.Apply(open,clasp,0,false,upperMagazine,reach);
        }
        void AnimatePistol(float t)
        {
            // Magazine travels along the grip's axis, never through its side wall.
            // The P9 grip is raked 14 degrees in the Blender model.
            Vector3 insertionAxis = Quaternion.AngleAxis(14f, Vector3.right) * Vector3.down;
            Vector3 belowGrip = insertionAxis * .22f;
            const float startDrop = .18f, clearGrip = .32f, exitDistance = .13f;
            float drop = Mathf.InverseLerp(startDrop, clearGrip, t);
            Vector3 exitOffset = insertionAxis * exitDistance;
            Vector3 oldOffset = exitOffset * (drop * drop);
            if (!magazineReleased && magazine.Count > 0)
            {
                Apply(magazine, oldOffset);
                var anchor = magazine[0];
                Vector3 exit = anchor.transform.parent.TransformPoint(anchor.rest) + gun.weaponPose.TransformVector(exitOffset);
                if (t >= clearGrip)
                {
                    magazineReleased = true;
                    discardedMagazine = new GameObject("Discarded pistol magazine").transform;
                    discardedMagazine.SetPositionAndRotation(exit, gun.weaponPose.rotation);
                    foreach (var part in magazine)
                        Instantiate(part.transform.gameObject, discardedMagazine, true);
                    var body = discardedMagazine.gameObject.AddComponent<Rigidbody>();
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                    Vector3 carry = hasPreviousExit && Time.deltaTime > 0f ? (exit - previousExit) / Time.deltaTime : Vector3.zero;
                    float duration = (clearGrip - startDrop) * gun.reloadSeconds;
                    body.linearVelocity = carry + gun.weaponPose.TransformVector(exitOffset) * (2f / duration);
                }
                previousExit = exit;
                hasPreviousExit = true;
            }
            bool newMagazineVisible = !magazineReleased || t >= .52f;
            foreach (var part in magazine)
                if (part.transform && part.transform.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = newMagazineVisible;
            float insert = Ease(t, .55f, .82f);
            Vector3 newOffset = t < .18f ? Vector3.zero : belowGrip * (1 - insert);
            if (magazineReleased) Apply(magazine, newOffset);
            Vector3 handOffset;
            if (t < .55f)
            {
                // One curved reach, from the grip down-left and around to the fresh magazine.
                float u = Ease(t, 0, .55f);
                float v = 1f - u;
                Vector3 outwards = new Vector3(-.17f, -.17f, -.025f);
                Vector3 scoop = new Vector3(-.28f, -.34f, -.06f);
                handOffset = 3f * v * v * u * outwards + 3f * v * u * u * scoop
                    + u * u * u * (gripOffset + belowGrip);
            }
            else if (t < .86f) handOffset = gripOffset + newOffset;
            else handOffset = Vector3.Lerp(gripOffset, Vector3.zero, Ease(t, .86f, 1));
            Apply(supportHand, handOffset);
        }
        void Apply(List<Part> parts, Vector3 offset)
        {
            Vector3 worldOffset = gun.weaponPose.TransformVector(offset);
            foreach (var part in parts)
                if (part.transform) part.transform.localPosition = part.rest + part.transform.parent.InverseTransformVector(worldOffset);
        }
        public void ResetPose()
        {
            fingers?.ResetRotation();
            if (discardedMagazine) { discardedMagazine.gameObject.SetActive(false); Destroy(discardedMagazine.gameObject); }
            discardedMagazine = null; magazineReleased = false; hasPreviousExit = false;
            foreach (var part in magazine) if (part.transform)
            {
                part.transform.localPosition = part.rest;
                if (part.transform.TryGetComponent<Renderer>(out var renderer)) renderer.enabled = true;
            }
            foreach (var part in supportHand) if (part.transform) part.transform.localPosition = part.rest;
        }
        void OnDisable() => ResetPose();
    }
}
