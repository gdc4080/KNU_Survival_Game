using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MainStage
{
    public sealed class MainStagePreview : MonoBehaviour
    {
        MainStageSidearm source;
        bool turret;
        Transform pivot;
        GameObject studio;
        RenderTexture target;
        float yaw;

        internal void Setup(MainStagePlayer player, MainStageTurretInventory.Item item)
        {
            turret = item == MainStageTurretInventory.Item.Turret;
            bool shotgun = item == MainStageTurretInventory.Item.Shotgun;
            foreach (var gun in player.GetComponentsInChildren<MainStageSidearm>(true))
                if (shotgun ? gun.shotgun : gun.automatic && !gun.shotgun) source = gun;
        }

        void OnEnable()
        {
            if (source) Show();
        }

        void Start()
        {
            if (source && !studio) Show();
        }

        void Show()
        {
            yaw = 72;
            if (studio) { studio.SetActive(true); return; }
            var model = turret ? null : source.weaponPose.Find(source.shotgun ? "S8Shotgun" : "F30");
            if (!turret && !model) return;
            const int layer = 31;
            studio = new GameObject("Workshop display");
            studio.transform.position = new Vector3(turret ? 20 : source.shotgun ? 10 : 0, -250, 0);
            pivot = new GameObject("Turntable").transform;
            pivot.SetParent(studio.transform,false);
            Transform copy;
            if (turret)
            {
                // Only build the display geometry. Never register it as a deployed turret.
                copy = new GameObject("Workshop turret").transform;
                copy.SetParent(pivot,false);
                var display = copy.gameObject.AddComponent<MainStageTurret>();
                display.enabled = false;
                display.BuildFrame(source);
            }
            else copy = Instantiate(model,pivot,false);
            copy.gameObject.SetActive(true);
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            var bounds = new Bounds();
            bool first = true;
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (first) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
                first = false;
            }
            copy.position += pivot.position - bounds.center;
            float length = Mathf.Max(bounds.size.z,bounds.size.x,.01f);
            pivot.localScale = Vector3.one / length;
            target = new RenderTexture(810,252,24,RenderTextureFormat.ARGB32);
            target.Create();
            GetComponent<RawImage>().texture = target;
            var cam = studio.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(.18f,bounds.size.y / length * .63f);
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 4;
            cam.cullingMask = 1 << layer;
            cam.useOcclusionCulling = false;
            cam.allowHDR = false;
            cam.GetUniversalAdditionalCameraData().renderShadows = false;
            pivot.localPosition = Vector3.forward * 2;
            void Lamp(Vector3 pos, Color color, float brightness)
            {
                var light = new GameObject("Studio light").AddComponent<Light>();
                light.transform.SetParent(studio.transform,false);
                light.transform.localPosition = pos;
                light.type = LightType.Point;
                light.range = 2.5f;
                light.cullingMask = 1 << layer;
                light.color = color;
                light.intensity = brightness;
            }
            Lamp(new Vector3(-.48f,.65f,1.25f),new Color(1,.89f,.75f),3);
            Lamp(new Vector3(.4f,.45f,2.48f),new Color(.56f,.85f,1),4);
            Update();
        }

        void Update()
        {
            if (!pivot) return;
            yaw += Time.unscaledDeltaTime * 24;
            pivot.localRotation = turret
                ? Quaternion.Euler(9,yaw,0)
                : Quaternion.Euler(0,yaw,0) * Quaternion.Euler(0,0,12);
        }

        void OnDisable() { if (studio) studio.SetActive(false); }
        void OnDestroy()
        {
            if (studio) Destroy(studio);
            if (target) { target.Release(); Destroy(target); }
        }
    }
}
