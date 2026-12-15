using System.Linq;
using UnityEngine;

namespace MainStage.Editor
{
    internal static class MainStageGloveCheck
    {
        // During reload the support wrist can travel below the player's camera.
        // Keep a second, editor-only view of the glove and its contact point.
        public static void CaptureWrist(Camera source, Transform pose, Transform palm, string path)
        {
            var cameraObject = new GameObject("Wrist inspection camera");
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.CopyFrom(source);
                camera.enabled = false;
                camera.nearClipPlane = .005f;
                camera.fieldOfView = 46f;
                var target = palm.position;
                camera.transform.position = target + pose.TransformVector(new Vector3(-.24f,.09f,-.16f));
                camera.transform.LookAt(target, pose.up);
                MainStagePistolUpgrade.Capture(camera, path);
            }
            finally { Object.DestroyImmediate(cameraObject); }
        }

        internal static Vector3[] BakePoints(Transform pose, SkinnedMeshRenderer skin)
        {
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked);
                // BakeMesh already accounts for the reflected model. Retain scale magnitude.
                var scale = skin.transform.lossyScale;
                scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                var toPose = pose.worldToLocalMatrix * Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, scale);
                return baked.vertices.Select(toPose.MultiplyPoint3x4).ToArray();
            }
            finally { Object.DestroyImmediate(baked); }
        }

        // Sample the deformed surface as well as the animated transforms driving it.
        public static bool Fits(Transform pose)
        {
            var skins = pose.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(s => s.name.StartsWith("Glove surface ")).ToArray();
            if (skins.Length != 2) return false;
            foreach (var skin in skins)
            {
                if (!skin.enabled || !skin.sharedMaterial || skin.bones.Any(b => !b || b.GetComponent<Renderer>().enabled))
                    return false;
                var points = BakePoints(pose, skin);
                if (points.Length < 100) return false;
                foreach (var joint in skin.bones)
                {
                    Vector3 centre = pose.InverseTransformPoint(joint.position);
                    float distance = points.Min(p => Vector3.Distance(centre,p));
                    if (distance > .035f) {
                        System.IO.File.AppendAllText("Artifacts/glove-fit.log", $"{joint.name} miss={distance:F3} {centre:F3} near={points.OrderBy(p=>(p-centre).sqrMagnitude).First():F3}" + System.Environment.NewLine);
                        return false;
                    }
                }
            }
            return true;
        }
    }
}
