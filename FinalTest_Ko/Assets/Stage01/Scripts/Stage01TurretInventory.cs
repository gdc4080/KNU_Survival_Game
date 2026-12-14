using UnityEngine;
using UnityEngine.InputSystem;

namespace Stage01
{
    [DefaultExecutionOrder(-10)]
    public sealed class Stage01TurretInventory : MonoBehaviour
    {
        Stage01Player player;
        Font hintFont;
        Stage01Sidearm rifle;
        enum Phase { Packed, Preview, Building, Suspended }
        const int RequiredBoards = 8, Capacity = 2;
        internal sealed class Checkpoint
        {
            internal int stock, boards;
            internal readonly System.Collections.Generic.List<(Pose pose, int health)> deployed = new();
            internal Pose? construction;
            internal float progress;
        }

        internal Checkpoint CaptureCheckpoint()
        {
            var result = new Checkpoint { stock = stock, boards = completedBoards };
            foreach (var turret in Stage01Turret.Deployed)
                if (turret && turret.gameObject.scene == gameObject.scene)
                    result.deployed.Add((new Pose(turret.transform.position, turret.transform.rotation), turret.Durability));
            if (frame && (Installing || phase == Phase.Suspended))
            {
                result.construction = new Pose(frame.transform.position, frame.transform.rotation);
                result.progress = elapsed;
            }
            return result;
        }

        internal void RestoreCheckpoint(Checkpoint saved)
        {
            stock = saved.stock;
            completedBoards = saved.boards;
            foreach (var entry in saved.deployed)
            {
                var turret = new GameObject("Sentry emplacement").AddComponent<Stage01Turret>();
                turret.transform.SetPositionAndRotation(entry.pose.position, entry.pose.rotation);
                turret.BuildFrame(rifle);
                turret.Activate(rifle, entry.health);
            }
            if (saved.construction.HasValue)
            {
                BeginPreview();
                var pose = saved.construction.Value;
                frame.transform.SetPositionAndRotation(pose.position, pose.rotation);
                elapsed = saved.progress;
                phase = Phase.Suspended;
                Assemble();
            }
        }
        int stock = 1, completedBoards;
        internal void RecordReinforcement()
        {
            if (stock >= Capacity) return;
            if (++completedBoards == RequiredBoards)
            {
                stock++;
                completedBoards = 0;
            }
        }
        Phase phase;
        const float Duration = 5f;
        float elapsed;
        float nextSpark;
        Stage01ImpactSparks assemblySparks;
        Vector3 site;
        Quaternion baseRotation;
        Stage01Turret frame;
        MeshRenderer[] parts;
        Vector3[] positions, scales;
        MaterialPropertyBlock ghost;
        bool valid;
        int consumedFrame = -1;
        internal bool Installing => phase == Phase.Building;
        internal bool HandlesClick => Installing || phase == Phase.Preview || consumedFrame == Time.frameCount;

        internal void Initialize(Stage01Player owner, Stage01Sidearm weapon)
        {
            player = owner;
            hintFont = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR"},16);
            rifle = weapon;
            ghost = new MaterialPropertyBlock();
        }

        bool ClearSite(Vector3 p)
        {
            return !Physics.CheckBox(p + baseRotation * Vector3.up * .70f, new Vector3(.38f,.48f,.38f),
                baseRotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        bool Nearby => frame && Vector3.Distance(transform.position,frame.transform.position) < 3f &&
            CanSeeSite(frame.transform.position);

        bool CanSeeSite(Vector3 point)
        {
            Vector3 eye = player.viewCamera.transform.position;
            Vector3 sight = point + Vector3.up * Stage01Turret.PivotHeight - eye;
            foreach (var hit in Physics.RaycastAll(eye, sight.normalized, sight.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) return false;
            return true;
        }
        void Update()
        {
            if (!player || Stage01Menu.BlocksGameplay) return;
            if (player.Health <= 0 || player.InCutscene || Cursor.lockState != CursorLockMode.Locked)
            {
                Cancel();
                return;
            }
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null) return;
            if (mouse.rightButton.wasPressedThisFrame && HandlesClick) { Cancel(); return; }
            if (keys.fKey.wasPressedThisFrame)
            {
                if (phase == Phase.Packed && stock > 0) BeginPreview();
                else if (phase == Phase.Suspended && Nearby) phase = Phase.Building;
            }
            if (phase == Phase.Preview)
            {
                valid = FindSite();
                if (!valid)
                {
                    site = transform.position + transform.forward * 1.65f;
                    site.y = GetComponent<CharacterController>().bounds.min.y;
                    baseRotation = transform.rotation;
                }
                frame.transform.SetPositionAndRotation(site,baseRotation);
                ghost.SetColor("_BaseColor", valid ? new Color(.23f,.88f,.76f) : new Color(.95f,.25f,.18f));
                foreach (var part in parts) part.SetPropertyBlock(ghost);
                if (valid && mouse.leftButton.wasPressedThisFrame)
                {
                    foreach (var part in parts) part.SetPropertyBlock(null);
                    stock--;
                    phase = Phase.Building;
                    Assemble();
                }
            }
            else if (Installing)
            {
                elapsed = Mathf.Min(Duration, elapsed + Time.deltaTime);
                Assemble();
                if (elapsed >= nextSpark && elapsed < Duration)
                {
                    int index = Mathf.Min((int)(elapsed / Duration * parts.Length), parts.Length - 1);
                    var bounds = parts[index].bounds;
                    assemblySparks.AssemblyBurst(bounds.center + Vector3.up * bounds.extents.y, Vector3.up);
                    nextSpark = elapsed + .21f;
                }
                if (elapsed >= Duration)
                {
                    consumedFrame = Time.frameCount;
                    phase = Phase.Packed;
                    frame.Activate(rifle);
                    frame = null;
                }
            }
        }

        void BeginPreview()
        {
            phase = Phase.Preview;
            elapsed = 0;
            nextSpark = 0;
            frame = new GameObject("Sentry emplacement").AddComponent<Stage01Turret>();
            frame.BuildFrame(rifle);
            assemblySparks = rifle.GetComponent<Stage01ImpactSparks>();
            parts = frame.GetComponentsInChildren<MeshRenderer>();
            positions = new Vector3[parts.Length];
            scales = new Vector3[parts.Length];
            for (int i=0;i<parts.Length;i++)
            {
                positions[i] = parts[i].transform.localPosition;
                scales[i] = parts[i].transform.localScale;
            }
        }

        void Assemble()
        {
            for (int i=0;i<parts.Length;i++)
            {
                float t = Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed / Duration * parts.Length - i + .25f));
                var part = parts[i];
                part.enabled = t > 0;
                part.transform.localScale = scales[i] * Mathf.Lerp(.55f,1,t);
                part.transform.localPosition = positions[i] + Vector3.up * ((i < 6 ? .06f : .14f) * (1-t));
            }
        }

        void Cancel()
        {
            if (Installing) phase = Phase.Suspended;
            else if (phase == Phase.Preview)
            {
                Destroy(frame.gameObject);
                phase = Phase.Packed;
            }
        }
        static readonly Vector2[] offsets = {
            new Vector2(0,1.65f), new Vector2(0,1.25f), new Vector2(-.4f,1.5f),
            new Vector2(.4f,1.5f), new Vector2(0,2f), new Vector2(-.6f,1.2f), new Vector2(.6f,1.2f)
        };

        bool FindSite()
        {
            Vector3 eye = player.viewCamera.transform.position;
            foreach (var offset in offsets)
            {
                Vector3 origin = transform.position + transform.forward * offset.y + transform.right * offset.x;
                origin.y = eye.y;
                if (!Physics.Raycast(origin, Vector3.down, out var floor, 3.5f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || floor.normal.y < .8f ||
                    floor.collider.GetComponentInParent<Stage01BoxEnemy>() ||
                    floor.point.y > GetComponent<CharacterController>().bounds.min.y + .55f) continue;
                if (!CanSeeSite(floor.point)) continue;
                baseRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, floor.normal), floor.normal);
                if (!ClearSite(floor.point)) continue;
                site = floor.point;
                return true;
            }
            return false;
        }

        void OnGUI()
        {
            if (Stage01Menu.BlocksGameplay || (player && player.InCutscene)) return;
            if (Installing || (phase == Phase.Suspended && Nearby))
            {
                float width = Mathf.Clamp(Screen.width * .25f, 150f, 300f);
                var track = new Rect((Screen.width - width) * .5f, Screen.height * .76f, width, 12);
                Color previous = GUI.color;
                GUI.color = new Color(.04f,.055f,.05f,.9f);
                GUI.DrawTexture(track, Texture2D.whiteTexture);
                GUI.color = Installing ? new Color(.32f,.85f,.72f) : new Color(.85f,.74f,.48f);
                GUI.DrawTexture(new Rect(track.x+2, track.y+2, (width-4)*elapsed/Duration, 8), Texture2D.whiteTexture);
                GUI.color = previous;
            }
            float y = Screen.height - 100;
            for (int slot = 0; slot < Capacity; slot++)
                GUI.Box(new Rect(24 + 56*slot, y, 52, 52), "");
            string hint = phase switch
            {
                Phase.Packed when stock == 0 => $"포탑 획득   ·   보강판 {completedBoards}/{RequiredBoards}",
                Phase.Packed when stock < Capacity => $"F   포탑 배치   ·   다음 포탑 {completedBoards}/{RequiredBoards}",
                Phase.Packed when stock > 0 => "F   포탑 배치",
                Phase.Preview => (valid ? "좌클릭   설치" : "설치할 바닥을 선택하세요") + "     우클릭   취소",
                Phase.Building => $"설치 중   {Duration-elapsed:0.0}초     우클릭   중단",
                Phase.Suspended when Nearby => $"F   설치 재개   ·   {Duration-elapsed:0.0}초 남음",
                _ => ""
            };
            if (hint.Length > 0)
            {
                var rect = new Rect(24,y-36,310,32);
                GUI.Box(rect,"");
                var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = hintFont, fontSize = 16 };
                style.normal.textColor = Color.white;
                GUI.Label(rect,hint,style);
            }
            if (stock == 0) return;
            // Side profile of the tripod and receiver in the occupied slot.
            var tint = GUI.color;
            GUI.color = new Color(.84f,.78f,.56f);
            for (int slot = 0; slot < stock; slot++)
                foreach (var part in icon)
                    GUI.DrawTexture(new Rect(24+56*slot+part.x, y+part.y, part.width, part.height), Texture2D.whiteTexture);
            GUI.color = tint;

        }

        void OnDestroy() { if (hintFont) Destroy(hintFont); }

        static readonly Rect[] icon = { new Rect(9,13,21,10),new Rect(30,15,14,4),
            new Rect(17,23,6,8),new Rect(12,31,16,3),new Rect(9,34,6,3),new Rect(26,34,6,3) };
    }
}

