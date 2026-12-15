using System.Collections.Generic;
using UnityEngine;

namespace MainStage
{
    [DefaultExecutionOrder(100)]
    public sealed class MainStageShotgunReload : MonoBehaviour
    {
        struct Part { public Transform transform; public Vector3 rest; }
        readonly List<Part> hand = new List<Part>();
        readonly List<Part> pump = new List<Part>();
        bool pumping;
        float pumpStarted;
        MainStageReloadFingers fingers;
        MainStageSidearm gun;
        Transform shell;
        Vector3 palmRest;
        Material casing, brass, portMaterial;

        public void Initialize(MainStageSidearm owner)
        {
            gun = owner;
            fingers = new MainStageReloadFingers(gun.weaponPose);
            string prefix = "Left support";
            float leftmost = float.PositiveInfinity;
            foreach (var t in gun.weaponPose.GetComponentsInChildren<Transform>(true))
                if (t.name == "Right palm" || t.name == "Left support palm")
                {
                    var p = gun.weaponPose.InverseTransformPoint(t.position);
                    if (p.x < leftmost) { leftmost = p.x; palmRest = p; prefix = t.name.Replace(" palm", ""); }
                }
            foreach (var t in gun.weaponPose.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith(prefix)) hand.Add(new Part { transform = t, rest = t.localPosition });
                if (t.name == "Pump" || t.name.StartsWith("Pump groove") || t.name.StartsWith("Action bar"))
                    pump.Add(new Part { transform = t, rest = t.localPosition });
            }
            casing = Surface(new Color(.55f,.045f,.025f), .05f);
            brass = Surface(new Color(.65f,.43f,.13f), .75f);
            portMaterial = Surface(new Color(.015f,.018f,.02f), .2f);
            shell = new GameObject("Reload shell").transform;
            shell.SetParent(gun.weaponPose, false);
            Make("Red hull", PrimitiveType.Cylinder, shell, Vector3.zero, new Vector3(.018f,.024f,.018f), casing).localRotation = Quaternion.Euler(90,0,0);
            Make("Brass head", PrimitiveType.Cylinder, shell, new Vector3(0,0,-.022f), new Vector3(.020f,.005f,.020f), brass).localRotation = Quaternion.Euler(90,0,0);
            Make("Shell loading port", PrimitiveType.Cube, gun.weaponPose, new Vector3(0,-.029f,.025f), new Vector3(.034f,.002f,.065f), portMaterial);
            shell.gameObject.SetActive(false);
        }
        static Material Surface(Color color, float metallic)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", .35f); return m;
        }
        static Transform Make(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent,false);
            var collider = go.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            go.transform.localPosition = position; go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        public void BeginPump()
        {
            ResetPose();
            pumping = true;
            pumpStarted = Time.time;
        }
        void MoveParts(List<Part> parts, Vector3 offset)
        {
            Vector3 worldOffset = gun.weaponPose.TransformVector(offset);
            foreach (var part in parts)
                if (part.transform) part.transform.localPosition = part.rest + part.transform.parent.InverseTransformVector(worldOffset);
        }
        void LateUpdate()
        {
            if (!gun) return;
            if (!gun.weaponPose.gameObject.activeInHierarchy) { ResetPose(); return; }
            if (!gun.Reloading)
            {
                if (!pumping) { ResetPose(); return; }
                float elapsed = (Time.time - pumpStarted) * (.66667f / gun.shotInterval);
                // Let the recoil settle, pull back 9 cm, then firmly close the action.
                float pull = Ease(elapsed, .08f, .28f) * (1f - Ease(elapsed, .34f, .56f));
                Vector3 pumpOffset = Vector3.back * (.09f * pull);
                MoveParts(pump, pumpOffset);
                MoveParts(hand, pumpOffset);
                if (elapsed >= .56f) ResetPose();
                return;
            }
            pumping = false;
            MoveParts(pump, Vector3.zero);
            float t = gun.ReloadProgress;
            var low = new Vector3(-.12f,-.19f,-.02f);
            var ready = new Vector3(-.012f,-.075f,.005f);
            var inserted = new Vector3(0,-.025f,.045f);
            Vector3 shellPosition = t < .5f ? Vector3.Lerp(low,ready,Ease(t,.2f,.5f)) : Vector3.Lerp(ready,inserted,Ease(t,.5f,.8f));
            shell.localPosition = shellPosition;
            shell.gameObject.SetActive(t >= .2f && t < .8f);
            Vector3 targetPalm = shellPosition + new Vector3(-.032f,-.015f,-.01f);
            if (t < .2f) targetPalm = Vector3.Lerp(palmRest,low + new Vector3(-.032f,-.015f,-.01f),Ease(t,0,.2f));
            if (t > .8f) targetPalm = Vector3.Lerp(targetPalm,palmRest,Ease(t,.8f,1));
            Vector3 offset = gun.weaponPose.TransformVector(targetPalm-palmRest);
            foreach (var part in hand) if (part.transform) part.transform.localPosition = part.rest + part.transform.parent.InverseTransformVector(offset);
            float pinch = Ease(t,.12f,.23f)*(1-Ease(t,.73f,.82f));
            float open = Ease(t,0,.11f)*(1-Ease(t,.12f,.23f)) + Ease(t,.73f,.82f)*(1-Ease(t,.84f,1));
            fingers.Apply(open,pinch,-24*pinch,true);
        }
        public void ResetPose()
        {
            pumping = false;
            fingers?.ResetRotation();
            if (shell) shell.gameObject.SetActive(false);
            foreach (var part in hand) if (part.transform) part.transform.localPosition = part.rest;
            foreach (var part in pump) if (part.transform) part.transform.localPosition = part.rest;
        }
        void OnDisable() => ResetPose();
        void OnDestroy() { if(casing)Destroy(casing); if(brass)Destroy(brass); if(portMaterial)Destroy(portMaterial); }
    }
}
