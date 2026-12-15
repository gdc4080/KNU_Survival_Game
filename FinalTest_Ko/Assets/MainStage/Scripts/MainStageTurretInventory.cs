using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MainStage
{
    [DefaultExecutionOrder(-10)]
    public sealed class MainStageTurretInventory : MonoBehaviour
    {
        MainStagePlayer player;
        Font hintFont;
        internal Font HudFont => hintFont;
        MainStageSidearm rifle;
        enum Phase { Packed, Preview, Building, Suspended }
        const int Capacity = 4;
        const float SlotLeft = 24f, SlotSize = 52f, SlotGap = 4f;
        const float SlotPitch = SlotSize + SlotGap;
        const float RowWidth = Capacity * SlotPitch - SlotGap;
        internal sealed class Checkpoint
        {
            internal int stock, points, shelterHealth;
            internal bool rifle, shotgun, upgraded, vitality, armor;
            internal readonly Dictionary<Vector3, bool[]> barricades = new();
            internal readonly System.Collections.Generic.List<(Pose pose, int health, float repairLeft)> deployed = new();
            internal Pose? construction;
            internal float progress;
        }

        internal MainStageShelter Shelter { get; set; }
        internal Checkpoint CaptureCheckpoint()
        {
            var result = new Checkpoint { shelterHealth = Shelter ? Shelter.Health : MainStageShelter.Maximum, stock = stock, points = Points, rifle = HasRifle,
                shotgun = HasShotgun, upgraded = upgraded, vitality = vitality, armor = armor };
            foreach (var door in FindObjectsByType<MainStageWindowWave>())
                result.barricades[door.transform.position] = System.Array.ConvertAll(door.boards, b => b.gameObject.activeSelf);
            foreach (var turret in MainStageTurret.Deployed)
                if (turret && turret.gameObject.scene == gameObject.scene)
                    result.deployed.Add((new Pose(turret.transform.position, turret.transform.rotation), turret.Durability, turret.RepairLeft));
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
            Points = saved.points;
            displayedPoints = Points;
            HasRifle = saved.rifle;
            HasShotgun = saved.shotgun;
            upgraded = saved.upgraded;
            vitality = saved.vitality;
            armor = saved.armor;
            if (vitality) player.UpgradeHealth();
            if (upgraded) player.UpgradeReload();
            foreach (var door in FindObjectsByType<MainStageWindowWave>())
                if (saved.barricades.TryGetValue(door.transform.position, out var states))
                    for (int i = 0; i < states.Length; i++) door.boards[i].gameObject.SetActive(states[i]);
            foreach (var entry in saved.deployed)
            {
                var turret = new GameObject("Sentry emplacement").AddComponent<MainStageTurret>();
                turret.transform.SetPositionAndRotation(entry.pose.position, entry.pose.rotation);
                turret.BuildFrame(rifle);
                turret.Activate(rifle, entry.health, entry.repairLeft, MainStageTurret.BaseHealth + (armor ? ArmorBonus : 0));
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
        int stock = 0;
        int Installed => MainStageTurret.Deployed.Count;
        int Reserved => Installed + (Installing || phase == Phase.Suspended ? 1 : 0);
        bool upgraded, vitality, armor;
        internal const int ArmorBonus = 2;
        Transform workshop;
        float deadline;
        Canvas workshopMarker, shelterMarker;
        internal bool Preparing => Time.time < deadline;
        internal int Points { get; private set; }
        internal int Boards { get; private set; }
        internal bool HasRifle { get; private set; }
        internal bool HasShotgun { get; private set; }

        internal int SecondsLeft => MainStageRounds.RemainingSeconds(deadline);
        internal bool CanShop => Time.time < deadline && workshop && !HandlesClick &&
            (transform.position - workshop.TransformPoint(0, 1, .5f)).sqrMagnitude < 6.25f &&
            workshop.InverseTransformPoint(transform.position).z > .35f;

        internal bool CanOpenShop
        {
            get
            {
                if (!CanShop || Cursor.lockState != CursorLockMode.Locked) return false;
                var ray = player.viewCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
                return Physics.Raycast(ray, out var hit, 3f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) && hit.transform.IsChildOf(workshop);
            }
        }

        Canvas CreateMarker(Transform anchor, string title, Vector3 offset, float width, float scale)
        {
            var marker = new GameObject(title + " marker",typeof(Canvas));
            var canvas = marker.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)marker.transform;
            rect.SetParent(anchor,false);
            rect.localPosition = offset;
            rect.localScale = Vector3.one * scale;
            rect.sizeDelta = new Vector2(width+26,132);

            var plate = new GameObject("Sign",typeof(Image)).GetComponent<Image>();
            plate.rectTransform.SetParent(rect,false);
            plate.rectTransform.sizeDelta = new Vector2(width,76);
            plate.rectTransform.anchoredPosition = Vector2.up * 27;
            plate.color = new Color(.035f,.05f,.05f,.92f);
            var label = new GameObject(title,typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(plate.transform,false);
            label.rectTransform.sizeDelta = plate.rectTransform.sizeDelta;
            label.font = hintFont;
            label.fontSize = 48;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.text = title;
            foreach (int side in new[]{-1,1})
            {
                var arm = new GameObject("Chevron",typeof(Image)).GetComponent<Image>();
                arm.rectTransform.SetParent(rect,false);
                arm.rectTransform.sizeDelta = new Vector2(49,13);
                arm.rectTransform.anchoredPosition = new Vector2(side * 17,-40);
                arm.rectTransform.localRotation = Quaternion.Euler(0,0,side * 40);
                arm.color = new Color(1f,.77f,.32f);
            }
            return canvas;
        }

        void UpdateMarker(Canvas marker, bool visible)
        {
            if (!marker) return;
            marker.enabled = visible;
            if (!visible) return;
            Vector3 forward = marker.transform.position - player.viewCamera.transform.position;
            forward.y = 0;
            if (forward.sqrMagnitude > .0001f)
                marker.transform.rotation = Quaternion.LookRotation(forward,Vector3.up);
        }

        void LateUpdate()
        {
            bool visible = Preparing && !MainStageMenu.BlocksGameplay && !player.InCutscene;
            UpdateMarker(workshopMarker, visible);
            UpdateMarker(shelterMarker, visible && Shelter && Shelter.Revealed);
        }

        internal void BeginPreparation(int round, float end)
        {
            deadline = end;
            if (workshop && !workshopMarker)
                workshopMarker = CreateMarker(workshop, "작업대", new Vector3(0,2.85f,0), 210, .005f);
            if (Shelter && Shelter.Revealed && !shelterMarker)
                shelterMarker = CreateMarker(Shelter.transform, "생존자 대피소 방어", new Vector3(0,4.32f,-1.9f), 420, .0085f);
            Boards = round == 1 ? 4 : 8;
        }

        internal void EndPreparation() => deadline = 0;
        internal void RewardKill() => Award(100);

        float displayedPoints, countFrom, awardTime;
        int lastAward;
        const float CountDuration = .42f;
        const float NoticeDuration = 1.15f;

        void Award(int amount)
        {
            lastAward = Time.time - awardTime < .35f ? lastAward + amount : amount;
            countFrom = displayedPoints;
            awardTime = Time.time;
            Points += amount;
        }

        void UpdateScore()
        {
            if (displayedPoints >= Points) return;
            float t = Mathf.Clamp01((Time.time - awardTime) / CountDuration);
            displayedPoints = Mathf.Lerp(countFrom, Points, 1f - (1f-t)*(1f-t));
        }
        internal bool ReserveBoard()
        {
            if (Boards <= 0 || Time.time >= deadline) return false;
            Boards--;
            return true;
        }
        internal void RecordReinforcement() => Award(25);

        internal enum Item { Rifle, Shotgun, Turret, Reload, Vitality, Armor }
        internal static int Price(Item item) => item switch
        {
            Item.Rifle => 900, Item.Shotgun => 1700, Item.Turret => 700, Item.Reload => 500,
            Item.Vitality => 1200, Item.Armor => 900,
            _ => throw new System.ArgumentOutOfRangeException(nameof(item))
        };

        internal bool SoldOut(Item item) => item switch
        {
            Item.Rifle => HasRifle, Item.Shotgun => HasShotgun,
            Item.Turret => stock + Reserved >= Capacity, Item.Reload => upgraded,
            Item.Vitality => vitality, Item.Armor => armor, _ => true
        };

        internal void Buy(Item item)
        {
            if (!CanShop || SoldOut(item) || Points < Price(item)) return;
            Points -= Price(item);
            displayedPoints = Points;
            lastAward = 0;
            switch (item)
            {
                case Item.Rifle: HasRifle = true; player.EquipPurchase(false); break;
                case Item.Shotgun: HasShotgun = true; player.EquipPurchase(true); break;
                case Item.Turret: stock++; break;
                case Item.Reload: upgraded = true; player.UpgradeReload(); break;
                case Item.Vitality: vitality = true; player.UpgradeHealth(); break;
                case Item.Armor:
                    armor = true;
                    foreach (var turret in MainStageTurret.Deployed)
                        if (turret && turret.gameObject.scene == gameObject.scene)
                            turret.Reinforce(ArmorBonus);
                    break;
            }
        }
        Phase phase;
        const float Duration = 3f;
        float elapsed;
        float nextSpark;
        MainStageImpactSparks assemblySparks;
        Vector3 site;
        Quaternion baseRotation;
        MainStageTurret frame;
        MeshRenderer[] parts;
        Vector3[] positions, scales;
        MaterialPropertyBlock ghost;
        bool valid;
        int consumedFrame = -1;
        internal bool Installing => phase == Phase.Building;
        internal bool HandlesClick => Installing || phase == Phase.Preview || consumedFrame == Time.frameCount;

        internal void Initialize(MainStagePlayer owner, MainStageSidearm weapon)
        {
            player = owner;
            workshop = GameObject.Find("Equipment workshop")?.transform;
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
            Vector3 sight = point + Vector3.up * MainStageTurret.PivotHeight - eye;
            foreach (var hit in Physics.RaycastAll(eye, sight.normalized, sight.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) return false;
            return true;
        }
        void Update()
        {
            if (!player || MainStageMenu.BlocksGameplay) return;
            UpdateScore();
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
                if (phase == Phase.Packed && stock > 0 && Installed < Capacity) BeginPreview();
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
                    frame.Activate(rifle, MainStageTurret.BaseHealth + (armor ? ArmorBonus : 0));
                    frame = null;
                }
            }
        }

        void BeginPreview()
        {
            phase = Phase.Preview;
            elapsed = 0;
            nextSpark = 0;
            frame = new GameObject("Sentry emplacement").AddComponent<MainStageTurret>();
            frame.BuildFrame(rifle);
            assemblySparks = rifle.GetComponent<MainStageImpactSparks>();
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
                    floor.collider.GetComponentInParent<MainStageBoxEnemy>() ||
                    floor.point.y > GetComponent<CharacterController>().bounds.min.y + .55f) continue;
                if (!CanSeeSite(floor.point)) continue;
                baseRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, floor.normal), floor.normal);
                if (!ClearSite(floor.point)) continue;
                site = floor.point;
                return true;
            }
            return false;
        }

        void DrawScore()
        {
            float scale = Mathf.Clamp(Screen.height / 900f, .75f, 1.6f);
            var previousMatrix = GUI.matrix;
            var previousColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            var style = new GUIStyle(GUI.skin.label)
            {
                font = hintFont, fontSize = 36, fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight, padding = new RectOffset(), wordWrap = false
            };
            style.normal.textColor = Color.white;
            GUI.color = new Color(.025f,.035f,.04f,.82f);
            GUI.DrawTexture(new Rect(24,24,258,62),Texture2D.whiteTexture);
            var gold = new Color(.97f,.77f,.41f);
            GUI.color = gold;
            GUI.DrawTexture(new Rect(24,24,4,62),Texture2D.whiteTexture);
            GUI.color = Color.white;
            int whole = Mathf.FloorToInt(displayedPoints);
            float offset = (displayedPoints - whole) * 46f;
            GUI.BeginGroup(new Rect(35,32,154,46));
            GUI.Label(new Rect(0,-offset,154,46),whole.ToString("N0"),style);
            if (offset > 0)
                GUI.Label(new Rect(0,46-offset,154,46),(whole+1).ToString("N0"),style);
            GUI.EndGroup();
            style.fontSize = 20;
            style.normal.textColor = gold;
            GUI.Label(new Rect(191,36,74,46),"포인트",style);
            float age = (Time.time - awardTime) / NoticeDuration;
            if (lastAward > 0 && age < 1)
            {
                style.fontSize = 26;
                var rect = new Rect(26,89-6*age,240,38);
                GUI.color = new Color(1,1,1,Mathf.Clamp01((1-age)*3));
                style.normal.textColor = Color.black;
                GUI.Label(rect,$"+{lastAward:N0}",style);
                rect.position -= Vector2.one * 2;
                style.normal.textColor = gold;
                GUI.Label(rect,$"+{lastAward:N0}",style);
            }
            if (Shelter && Shelter.Revealed)
            {
                style.fontSize = 23;
                style.alignment = TextAnchor.MiddleCenter;
                style.normal.textColor = Color.white;
                const float inset = 14f;
                int maximum = MainStageShelter.Maximum;
                var label = new GUIContent($"생존자 대피소   {Shelter.Health} / {maximum}");
                var full = new GUIContent($"생존자 대피소   {maximum} / {maximum}");
                float barWidth = Mathf.Ceil(Mathf.Max(260f, Mathf.Max(style.CalcSize(full).x, style.CalcSize(label).x)));
                float panelWidth = barWidth + 2 * inset;
                float x = Screen.width / scale - 24f - panelWidth;
                float y = Preparing ? 94 : 24;
                float fraction = Shelter.Health / (float)maximum;
                GUI.color = new Color(.025f,.035f,.04f,.88f);
                GUI.DrawTexture(new Rect(x,y,panelWidth,68), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x+inset,y,barWidth,48),label,style);
                GUI.color = Color.gray;
                GUI.DrawTexture(new Rect(x+inset,y+49,barWidth,8),Texture2D.whiteTexture);
                GUI.color = Color.Lerp(fraction <= .3f ? Color.red : gold, Color.red, Shelter.Flash);
                GUI.DrawTexture(new Rect(x+inset,y+49,barWidth*fraction,8),Texture2D.whiteTexture);
            }
            if (Preparing) DrawBoardCount(Screen.width / scale - 24f, style, gold);
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        void DrawBoardCount(float right, GUIStyle style, Color gold)
        {
            float left = right - 212f;
            GUI.color = new Color(.025f,.035f,.04f,.82f);
            GUI.DrawTexture(new Rect(left,24,212,62),Texture2D.whiteTexture);
            GUI.color = gold;
            GUI.DrawTexture(new Rect(right-4,24,4,62),Texture2D.whiteTexture);
            GUI.color = Color.white;
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 22;
            style.normal.textColor = gold;
            GUI.Label(new Rect(left+73,24,73,62),"보강판",style);
            style.fontSize = 38;
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(left+148,24,50,62),Boards.ToString(),style);

            var matrix = GUI.matrix;
            GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(left+41,55,0),
                Quaternion.Euler(0,0,-13),Vector3.one);
            DrawPlank(-2,-9);
            DrawPlank(2,8);
            GUI.matrix = matrix;
        }

        static void DrawPlank(float x, float y)
        {
            void Paint(float dx, float dy, float width, float height, Color color)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(x+dx,y+dy,width,height),Texture2D.whiteTexture);
            }
            var grain = new Color(.52f,.29f,.13f);
            Paint(-26,-7,52,15,new Color(.29f,.16f,.08f));
            Paint(-25,-6,50,12,new Color(.82f,.56f,.30f));
            Paint(-25,-6,50,2,new Color(.98f,.78f,.49f));
            Paint(-13,-2,17,1,grain);
            Paint(-5,2,19,1,grain);
            for (int side = -1; side <= 1; side += 2)
            {
                Paint(side*20-2,-2,4,4,new Color(.18f,.17f,.15f));
                Paint(side*20-1,-2,2,2,new Color(.81f,.83f,.78f));
            }
        }

        void OnGUI()
        {
            if (MainStageMenu.BlocksGameplay || (player && player.InCutscene)) return;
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
                GUI.Box(new Rect(SlotLeft + SlotPitch * slot, y, SlotSize, SlotSize), "");
            bool showWorkshopHint = CanOpenShop;
            string hint = phase switch
            {
                Phase.Packed when showWorkshopHint => "B   작업대 이용",
                Phase.Suspended when showWorkshopHint => "B   작업대 이용",
                Phase.Packed when stock > 0 => "F   포탑 배치",
                Phase.Preview => (valid ? "좌클릭   설치" : "설치할 바닥을 선택하세요") + "     우클릭   취소",
                Phase.Building => $"설치 중   {Duration-elapsed:0.0}초     우클릭   중단",
                Phase.Suspended when Nearby => $"F   설치 재개   ·   {Duration-elapsed:0.0}초 남음",
                _ => ""
            };
            if (hint.Length > 0)
            {
                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter, font = hintFont, fontSize = showWorkshopHint ? 32 : 16, wordWrap = true
                };
                if (!showWorkshopHint && style.CalcSize(new GUIContent(hint)).x > RowWidth - 8f)
                    hint = hint.Replace("     ", "\n");
                float hintHeight = Mathf.Max(32f, style.CalcHeight(new GUIContent(hint), RowWidth - 8f) + 8f);
                var rect = showWorkshopHint
                    ? new Rect((Screen.width - 440f) * .5f, Screen.height * .5f + 38f, 440f, 80f)
                    : new Rect(SlotLeft, y - SlotGap - hintHeight, RowWidth, hintHeight);
                GUI.Box(rect,"");
                style.normal.textColor = Color.white;
                GUI.Label(rect,hint,style);
            }
            DrawScore();
            int installed = Installed;
            int occupied = Mathf.Min(Capacity, Reserved + stock);
            if (occupied == 0) return;
            // Side profile of the tripod and receiver in the occupied slot.
            var tint = GUI.color;
            for (int slot = 0; slot < occupied; slot++)
            {
                float x = SlotLeft + SlotPitch * slot;
                GUI.color = slot < installed ? new Color(.48f,.54f,.5f) : new Color(.84f,.78f,.56f);
                foreach (var part in icon)
                    GUI.DrawTexture(new Rect(x + part.x, y+part.y, part.width, part.height), Texture2D.whiteTexture);
                if (slot >= installed) continue;
                var matrix = GUI.matrix;
                GUI.color = new Color(.24f,1f,.65f);
                GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(x+34,y+44,0),Quaternion.Euler(0,0,45),Vector3.one);
                GUI.DrawTexture(new Rect(-10,-2,12,4),Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(-2,-18,4,20),Texture2D.whiteTexture);
                GUI.matrix = matrix;
            }
            GUI.color = tint;

        }

        void OnDestroy() { if (hintFont) Destroy(hintFont); }

        static readonly Rect[] icon = { new Rect(9,13,21,10),new Rect(30,15,14,4),
            new Rect(17,23,6,8),new Rect(12,31,16,3),new Rect(9,34,6,3),new Rect(26,34,6,3) };
    }
}

