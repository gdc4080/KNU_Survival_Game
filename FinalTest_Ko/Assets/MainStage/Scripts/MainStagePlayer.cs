using UnityEngine;
using UnityEngine.InputSystem;

namespace MainStage
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class MainStagePlayer : MonoBehaviour
    {
        public Camera viewCamera;
        [Min(1)] public float walkSpeed = 3.5f;
        [Min(1)] public float runSpeed = 7f;
        [Min(0)] public float jumpHeight = 1.15f;
        public float gravity = -24f;
        [Range(.02f, .5f)] public float mouseSensitivity = .095f;
        [Range(40, 89)] public float pitchLimit = 82f;
        CharacterController controller;
        float verticalSpeed, pitch;
        [Range(0, .06f)] public float walkingBob = .030f;
        [Range(0, .09f)] public float runningBob = .0585f;
        [Range(0, 1)] public float lateralBobRatio = .80f;
        Vector3 eyeRest, bobOffset;
        float stridePhase;
        AudioSource footsteps;
        readonly AudioClip[] walkSteps = new AudioClip[3];
        readonly AudioClip[] runSteps = new AudioClip[3];
        int stepIndex;
        float weaponStride;
        Vector3 spawn;
        Light flashlight;
        MainStageSidearm pistol, rifle, shotgun, sidearm;

        bool waitForRelease = true;
        bool sprintCancelled, queuedShot;
        float sprintPose;
        public int Health { get; private set; } = 5;
        internal int MaxHealth { get; private set; } = 5;
        internal void UpgradeHealth()
        {
            if (MaxHealth > 5) return;
            MaxHealth++;
            Health++;
            UpdateHeartbeat();
        }
        float nextHeal, lastHit, wound;
        Texture2D edgeFade;
        AudioSource heartbeat, recoverySound, hitImpact;
        AudioClip recoveryCue, hurtSound;

        void UpdateHeartbeat()
        {
            if (Health == 1 || Health == 2)
            {
                heartbeat.volume = Health == 1 ? .55f : .38f;
                if (!heartbeat.isPlaying) heartbeat.Play();
            }
            else heartbeat.Stop();
        }
        public void TakeContactDamage() => TakeContactDamage(1);
        internal void TakeContactDamage(int damage, Vector3? source = null)
        {
            if (Health == 0 || MainStageMenu.BlocksGameplay) return;
            lastHit = Time.time;
            if (source.HasValue)
            {
                Vector3 direction = Vector3.ProjectOnPlane(source.Value - transform.position, Vector3.up);
                if (direction.sqrMagnitude > .0001f)
                {
                    hitDirections[nextDirection] = (direction.normalized, lastHit + 1.1f);
                    nextDirection = (nextDirection + 1) % hitDirections.Length;
                }
            }
            nextHeal = lastHit + 5f;
            Health = Mathf.Max(0, Health - damage);
            recoverySound.Stop();
            hitImpact.ignoreListenerPause = Health == 0;
            hitImpact.PlayOneShot(hurtSound);
            UpdateHeartbeat();
            if (Health == 0)
            {
                foreach (var gun in GetComponentsInChildren<MainStageSidearm>(true)) gun.Equip(false);
                menu.BeginDeath();
                LockCursor(false);
            }
        }
        MainStageTurretInventory turretInventory;
        MainStageMenu menu;
        void GuardWorkshopProps()
        {
            // Keep the passage between machines open, including under the overhead pipe.
            foreach (var source in FindObjectsByType<BoxCollider>())
            {
                if (!source.enabled || source.isTrigger) continue;
                Vector3 c = source.bounds.center;
                if (c.x < 4 || c.x > 14 || c.z < 3 || c.z > 11 || c.y < 0 || c.y > 2) continue;
                switch (source.name)
                {
                    case "Equipment workshop":
                    case "CentrifugalPump":
                    case "DieselGenerator":
                    case "LoadedPallet":
                    case "ControlConsole":
                    case "Supply crate":
                        Guard(source.transform, source.center, source.size);
                        break;
                }
            }

            var pipe = GameObject.Find("TransferRiser");
            if (pipe)
            {
                Guard(pipe.transform, new Vector3(-1.4f,.08f,0), new Vector3(1.08f,.16f,.47f));
                Guard(pipe.transform, new Vector3(1.45f,.08f,0), new Vector3(.43f,.16f,.47f));
            }

            void Guard(Transform parent, Vector3 center, Vector3 size)
            {
                var guard = new GameObject("Workshop climb guard") { layer = 2 };
                guard.transform.SetParent(parent, false);
                var box = guard.AddComponent<BoxCollider>();
                box.excludeLayers = ~(1 << gameObject.layer);
                float extension = 3f / Mathf.Abs(parent.lossyScale.y);
                box.center = center + Vector3.up * (.5f * extension);
                box.size = size + Vector3.up * extension;
            }
        }

        void Awake()
        {
            menu = gameObject.AddComponent<MainStageMenu>();
            menu.Initialize(this);
            footsteps = gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake = false;
            footsteps.spatialBlend = 0;
            for (int i = 0; i < walkSteps.Length; i++)
            {
                walkSteps[i] = Resources.Load<AudioClip>($"PlayerWalk{i + 1}");
                runSteps[i] = Resources.Load<AudioClip>($"PlayerRun{i + 1}");
            }
            heartbeat = gameObject.AddComponent<AudioSource>();
            heartbeat.playOnAwake = false;
            heartbeat.loop = true;
            heartbeat.clip = Resources.Load<AudioClip>("CriticalPulse");
            recoverySound = gameObject.AddComponent<AudioSource>();
            recoverySound.playOnAwake = false;
            recoverySound.volume = .55f;
            hitImpact = gameObject.AddComponent<AudioSource>();
            hitImpact.playOnAwake = false;
            hitImpact.volume = .92f;
            hitImpact.priority = 48;
            hurtSound = Resources.Load<AudioClip>("PlayerHurt");
            recoveryCue = Resources.Load<AudioClip>("RecoveryCue");
            controller = GetComponent<CharacterController>();
            GuardWorkshopProps();
            // Use the chassis footprint, since the visible sedan has a separate pivot.
            var vehicles = GameObject.Find("Vehicles");
            if (vehicles)
            {
                foreach (Transform car in vehicles.transform)
                {
                    var chassis = car.Find("Car chassis");
                    if (!chassis || chassis.Find("Player climb guard")) continue;
                    var guard = new GameObject("Player climb guard") { layer = 2 }; // Ignore Raycast
                    guard.transform.SetParent(chassis, false);
                    var box = guard.AddComponent<BoxCollider>();
                    box.excludeLayers = ~(1 << gameObject.layer);
                    float height = 5f / chassis.lossyScale.y;
                    box.size = new Vector3(1.03f, height, 1.01f);
                    box.center = Vector3.up * ((height - 1f) * .5f);
                }
            }
            spawn = transform.position;
            weaponIcons = Resources.Load<Texture2D>("WeaponHudIcons");
            eyeRest = viewCamera.transform.localPosition;
            flashlight = viewCamera.GetComponentInChildren<Light>();
            pistol = GetComponent<MainStageSidearm>();
            foreach (var gun in GetComponentsInChildren<MainStageSidearm>())
                if (gun.shotgun) shotgun = gun; else if (gun.automatic) rifle = gun;
            foreach (var gun in GetComponentsInChildren<MainStageSidearm>()) gun.Equip(false);
            SelectWeapon(pistol);
            if (rifle)
            {
                turretInventory = gameObject.AddComponent<MainStageTurretInventory>();
                turretInventory.Initialize(this, rifle);
            }
        }
        void Start() => LockCursor(!MainStageMenu.BlocksGameplay);

        internal void SetTitleView(bool visible)
        {
            if (sidearm) sidearm.weaponPose.gameObject.SetActive(!visible);
        }
        internal void EquipPurchase(bool isShotgun) => SelectWeapon(isShotgun ? shotgun : rifle);

        internal void UpgradeReload()
        {
            foreach (var gun in new[] { pistol, rifle, shotgun })
            {
                gun.reloadSeconds *= .8f;
                gun.shellReloadSeconds *= .8f;
            }
        }

        void SelectWeapon(MainStageSidearm selected)
        {
            if (!selected || selected == sidearm) return;
            if ((selected == rifle && !turretInventory.HasRifle) || (selected == shotgun && !turretInventory.HasShotgun)) return;
            if (sidearm) sidearm.Equip(false);
            sidearm = selected;
            queuedShot = false;
            if (pistol && pistol != selected) pistol.Equip(false);
            selected.Equip(true);
        }
        void OnDisable() => LockCursor(false);
        void OnApplicationFocus(bool focus) { if (!focus) LockCursor(false); }
        internal void ResumeInput()
        {
            waitForRelease = true;
            queuedShot = false;
            LockCursor(true);
        }
        void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
        float viewRecoil;
        const float RecoilRise = .12f;
        readonly System.Collections.Generic.List<(float time, float degrees, float recoverAt, bool rifle)> recoilShots = new();

        public void AddViewRecoil(float degrees, float burstInterval = 0f)
        {
            float now = Time.time;
            bool rifle = burstInterval > 0f;
            float recoverAt = now + Mathf.Max(RecoilRise, burstInterval + Time.deltaTime);
            if (rifle)
            {
                for (int i = 0; i < recoilShots.Count; i++)
                {
                    var shot = recoilShots[i];
                    if (shot.rifle && shot.recoverAt >= now - Time.deltaTime)
                        recoilShots[i] = (shot.time, shot.degrees, recoverAt, true);
                }
            }
            recoilShots.Add((now, degrees, rifle ? recoverAt : now + RecoilRise, rifle));
        }

        void ApplyViewPitch()
        {
            viewCamera.transform.localRotation = Quaternion.Euler(Mathf.Max(-pitchLimit, pitch - viewRecoil), 0, 0);
        }

        internal bool InCutscene { get; set; }
        void Update()
        {
            if (InCutscene || MainStageMenu.BlocksGameplay) return;
            if (recoilShots.Count > 0)
            {
                const float recovery = .30f;
                viewRecoil = 0f;
                for (int i = recoilShots.Count - 1; i >= 0; i--)
                {
                    var shot = recoilShots[i];
                    float age = Time.time - shot.time;
                    float releaseAge = Time.time - shot.recoverAt;
                    if (releaseAge >= recovery)
                    {
                        recoilShots.RemoveAt(i);
                        continue;
                    }
                    float strength = age < RecoilRise
                        ? Mathf.SmoothStep(0f, 1f, age / RecoilRise)
                        : Mathf.SmoothStep(1f, 0f, releaseAge / recovery);
                    viewRecoil += shot.degrees * strength;
                }
                ApplyViewPitch();
            }
            if (Health > 0 && Health < MaxHealth && Time.time >= nextHeal)
            {
                if (Health == 1) recoverySound.PlayOneShot(recoveryCue);
                Health++;
                UpdateHeartbeat();
                nextHeal = Time.time + .5f;
            }
            wound = Mathf.MoveTowards(wound, (MaxHealth - Health) / (float)MaxHealth, Time.deltaTime * 2f);
            if (Health == 0)
            {
                if (sidearm) sidearm.TickWeapon(Time.time, false, false);
                return;
            }
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null || mouse == null) return;
            bool alreadyAiming = Cursor.lockState == CursorLockMode.Locked;
            if (mouse.leftButton.wasPressedThisFrame) LockCursor(true);
            bool acceptsWeaponInput = alreadyAiming && Cursor.lockState == CursorLockMode.Locked;
            if (!alreadyAiming && mouse.leftButton.wasPressedThisFrame) waitForRelease = true;
            if (!mouse.leftButton.isPressed) waitForRelease = false;
            if (turretInventory && turretInventory.HandlesClick)
            {
                acceptsWeaponInput = false;
                if (mouse.leftButton.isPressed) waitForRelease = true;
            }
            if (acceptsWeaponInput && keyboard.digit1Key.wasPressedThisFrame) SelectWeapon(pistol);
            if (acceptsWeaponInput && keyboard.digit2Key.wasPressedThisFrame) SelectWeapon(rifle);
            if (acceptsWeaponInput && keyboard.digit3Key.wasPressedThisFrame) SelectWeapon(shotgun);
            bool pressed = acceptsWeaponInput && !waitForRelease && mouse.leftButton.wasPressedThisFrame;
            bool held = acceptsWeaponInput && !waitForRelease && mouse.leftButton.isPressed;
            bool shift = keyboard.leftShiftKey.isPressed;
            if (!shift) sprintCancelled = false;
            bool sprint = false;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0, look.x, 0);
                pitch = Mathf.Clamp(pitch - look.y, -pitchLimit, pitchLimit);
                ApplyViewPitch();
                Vector2 move = new Vector2((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                bool building = turretInventory && turretInventory.Installing;
                if (building) move = Vector2.zero;
                bool wantsSprint = shift && move.sqrMagnitude > 0;
                if (wantsSprint && (pressed || held)) sprintCancelled = true;
                sprint = wantsSprint && !sprintCancelled && !queuedShot;
                SimulateMovement(move, sprint, !building && keyboard.spaceKey.wasPressedThisFrame, Time.deltaTime);
                if (keyboard.lKey.wasPressedThisFrame && flashlight) flashlight.enabled = !flashlight.enabled;
            }
            else SimulateMovement(Vector2.zero, false, false, Time.deltaTime);
            bool reload = acceptsWeaponInput && keyboard.rKey.wasPressedThisFrame;
            if (!acceptsWeaponInput || reload) queuedShot = false;
            else if (pressed && sprintPose > 0 && sidearm && !sidearm.Reloading) queuedShot = true;
            sprintPose = Mathf.MoveTowards(sprintPose, sprint ? 1f : 0f, Time.deltaTime / .18f);
            if (sidearm)
            {
                sidearm.SprintPose = sprintPose;
                sidearm.IsSprinting = sprint;
                sidearm.StrideSway = weaponStride;
                bool ready = !sprint && sprintPose == 0;
                sidearm.TickWeapon(Time.time, ready && (queuedShot || pressed || (sidearm.automatic && held)), reload);
                if (ready) queuedShot = false;
            }
            if (transform.position.y < -12) { controller.enabled = false; transform.position = spawn; controller.enabled = true; verticalSpeed = 0; }
        }
        Vector3 knockback;
        internal void TakeShockwave(Vector3 source, int damage)
        {
            if (Health <= 0 || InCutscene || MainStageMenu.BlocksGameplay) return;
            TakeContactDamage(damage, source);
            if (Health <= 0) return;
            var away = Vector3.ProjectOnPlane(transform.position - source, Vector3.up);
            knockback = (away.sqrMagnitude > .001f ? away.normalized : -transform.forward) * 1.5f;
            verticalSpeed = Mathf.Max(verticalSpeed, 3.2f);
        }

        public Vector3 StrafeTravel { get; private set; }

        public void SimulateMovement(Vector2 input, bool sprint, bool jump, float dt)
        {
            if (controller.isGrounded && verticalSpeed < 0) verticalSpeed = -2;
            if (jump && controller.isGrounded) verticalSpeed = Mathf.Sqrt(jumpHeight * -2 * gravity);
            verticalSpeed += gravity * dt;
            Vector3 direction = transform.TransformDirection(new Vector3(input.x, 0, input.y).normalized);
            Vector3 before = transform.position;
            var push = knockback * (1f - Mathf.Exp(-9f * dt));
            knockback -= push;
            controller.Move((direction * (sprint ? runSpeed : walkSpeed) + Vector3.up * verticalSpeed) * dt + push);
            Vector3 travel = transform.position - before;
            travel.y = 0;
            if (input.x != 0f) StrafeTravel += Vector3.Project(travel, transform.right);
            Vector3 target = Vector3.zero;
            float swayTarget = 0f;
            if (controller.isGrounded && input.sqrMagnitude > 0 && travel.sqrMagnitude > .000001f)
            {
                float advance = travel.magnitude * Mathf.PI / (sprint ? 2.05f : 1.65f);
                // The camera reaches its lowest point at three quarters of each step.
                float nextContact = Mathf.Repeat(.75f * Mathf.PI - stridePhase, Mathf.PI);
                if (nextContact > 0 && advance >= nextContact)
                {
                    var clips = sprint ? runSteps : walkSteps;
                    footsteps.PlayOneShot(clips[stepIndex], sprint ? .2368f : .1664f);
                    stepIndex = (stepIndex + 1) % clips.Length;
                }
                stridePhase = Mathf.Repeat(stridePhase + advance, Mathf.PI * 2);
                if (sprint) swayTarget = Mathf.Sin(stridePhase);
                float amplitude = sprint ? runningBob : walkingBob;
                target = new Vector3(Mathf.Sin(stridePhase) * lateralBobRatio, Mathf.Sin(2 * stridePhase), 0) * amplitude;
            }
            float blend = 1 - Mathf.Exp(-14 * dt);
            weaponStride = Mathf.Lerp(weaponStride, swayTarget, blend);
            bobOffset = Vector3.Lerp(bobOffset, target, blend);
            viewCamera.transform.localPosition = eyeRest + bobOffset;
        }
        Texture2D shotgunReticle;
        Texture2D ShotgunReticle()
        {
            if (shotgunReticle) return shotgunReticle;
            const int size = 128;
            shotgunReticle = new Texture2D(size, size, TextureFormat.RGBA32, false);
            shotgunReticle.name = "Hollow shotgun reticle";
            shotgunReticle.wrapMode = TextureWrapMode.Clamp;
            shotgunReticle.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(64, 64));
                    float alpha = Mathf.Clamp01(60f - distance) * Mathf.Clamp01(distance - 56f);
                    pixels[y * size + x] = new Color(1, 1, 1, alpha);
                }
            shotgunReticle.SetPixels(pixels);
            shotgunReticle.Apply(false, true);
            return shotgunReticle;
        }
        void DrawDamageEdges(float width, float height)
        {
            if (Health == MaxHealth && wound <= 0f) return;
            if (!edgeFade)
            {
                edgeFade = new Texture2D(128, 1, TextureFormat.RGBA32, false);
                edgeFade.wrapMode = TextureWrapMode.Clamp;
                for (int x = 0; x < 128; x++)
                    edgeFade.SetPixel(x, 0, new Color(1, 1, 1, Mathf.Pow(1f - x / 127f, 2)));
                edgeFade.Apply(false, true);
            }
            float flash = Mathf.Clamp01(1f - (Time.time - lastHit) / .42f);
            float extent = height * (.06f + .285f * wound);
            var previousColor = GUI.color;
            var previousMatrix = GUI.matrix;
            float pulse = 0f;
            if ((Health == 1 || Health == 2) && heartbeat.isPlaying)
            {
                float phase = Mathf.Repeat(heartbeat.time - .025f, .5f);
                pulse = (Health == 1 ? .065f : .04f) * (.5f + .5f * Mathf.Cos(phase * 4f * Mathf.PI));
            }
            GUI.color = new Color(.82f, .025f, .025f, .38f * wound + .24f * flash + pulse);
            GUI.DrawTexture(new Rect(0, 0, extent, height), edgeFade);
            GUI.DrawTextureWithTexCoords(new Rect(width - extent, 0, extent, height), edgeFade, new Rect(1, 0, -1, 1));
            GUIUtility.RotateAroundPivot(90, Vector2.zero);
            GUI.DrawTexture(new Rect(0, -width, extent, width), edgeFade);
            GUI.DrawTextureWithTexCoords(new Rect(height - extent, -width, extent, width), edgeFade, new Rect(1, 0, -1, 1));
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        readonly (Vector3 direction, float until)[] hitDirections = new (Vector3, float)[5];
        int nextDirection;
        Texture2D damageArrow;

        static Texture2D BuildDamageArrow()
        {
            // The arc and its outward tip share a pivot 125.7 UI units below the image.
            var image = new Texture2D(320, 112, TextureFormat.RGBA32, false);
            image.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < image.height; y++)
            for (int x = 0; x < image.width; x++)
            {
                float dx = Mathf.Abs((x + .5f) * .5f - 80f);
                float radius = new Vector2(dx, 125.7f + (y + .5f) * .5f).magnitude;
                float arc = 4f * (1f - dx / 78f) - Mathf.Abs(radius - 154.7f);
                float tip = Mathf.Min(radius - 153.7f, 174.7f - radius - dx * 1.05f);
                float edge = Mathf.Max(arc, tip);
                var color = Color.Lerp(new Color(.23f,.01f,.01f), new Color(.94f,.24f,.19f),
                    Mathf.SmoothStep(0, 1, edge + .5f));
                color.a = Mathf.Clamp01(edge + 1.6f) * Mathf.Clamp01((80f - dx) / 18f);
                image.SetPixel(x,y,color);
            }
            image.Apply(false,true);
            return image;
        }

        // Map the shared local pivot directly to screen pixels, independent of HUD scaling.
        static Matrix4x4 DamageMatrix(Vector2 screen, float angle)
        {
            float scale = Mathf.Min(screen.x, screen.y) * .2795f / 154.7f;
            return Matrix4x4.TRS(screen * .5f, Quaternion.Euler(0, 0, angle), new Vector3(scale, scale, 1));
        }

        void DrawHitDirections()
        {
            if (Health == 0 || Event.current.type != EventType.Repaint) return;
            var matrix = GUI.matrix;
            var color = GUI.color;
            foreach (var hit in hitDirections)
            {
                float remaining = hit.until - Time.time;
                if (remaining <= 0) continue;
                if (!damageArrow) damageArrow = BuildDamageArrow();
                float angle = Vector3.SignedAngle(transform.forward, hit.direction, Vector3.up);
                GUI.matrix = DamageMatrix(new Vector2(Screen.width, Screen.height), angle);
                GUI.color = new Color(1,1,1,.65f * Mathf.SmoothStep(0,1,remaining / .65f));
                GUI.DrawTexture(new Rect(-80, -181.7f, 160, 56), damageArrow);
                GUI.matrix = matrix;
            }
            GUI.color = color;
        }

        void OnDestroy() { if (damageArrow) Destroy(damageArrow); if (shotgunReticle) Destroy(shotgunReticle); if (edgeFade) Destroy(edgeFade); }
        Texture2D weaponIcons;
        [System.NonSerialized] GUIStyle weaponKeyStyle;

        void DrawWeaponBar(float width, float height, float scale)
        {
            if (!weaponIcons || !turretInventory || !sidearm || Event.current.type != EventType.Repaint) return;
            bool hasRifle = turretInventory.HasRifle;
            bool hasShotgun = turretInventory.HasShotgun;
            int count = 1 + (hasRifle ? 1 : 0) + (hasShotgun ? 1 : 0);
            const float slotWidth = 100, slotHeight = 60, gap = 8;
            float rowWidth = count * (slotWidth + gap) - gap;
            float x = (width - rowWidth) * .5f;
            // The turret slots use physical pixels, while ammo uses scaled coordinates.
            float y = height - slotHeight - 9;
            if (x < Mathf.Max(260, 272 / scale)) y = height - slotHeight - Mathf.Max(112f, 108f / scale);
            if (weaponKeyStyle == null || weaponKeyStyle.fontSize != 20)
            {
                weaponKeyStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 20, fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter, padding = new RectOffset()
                };
                weaponKeyStyle.normal.textColor = Color.white;
            }
            var previous = GUI.color;
            for (int i = 0; i < 3; i++)
            {
                if ((i == 1 && !hasRifle) || (i == 2 && !hasShotgun)) continue;
                bool selected = sidearm == (i == 0 ? pistol : i == 1 ? rifle : shotgun);
                GUI.color = selected ? new Color(.15f,.14f,.10f,.93f) : new Color(.04f,.055f,.05f,.76f);
                GUI.DrawTexture(new Rect(x,y,slotWidth,slotHeight), Texture2D.whiteTexture);
                if (selected)
                {
                    GUI.color = new Color(1f,.8f,.39f);
                    GUI.DrawTexture(new Rect(x,y+slotHeight-2,slotWidth,2), Texture2D.whiteTexture);
                }
                GUI.color = selected ? new Color(1f,.84f,.5f) : new Color(.84f,.86f,.86f);
                GUI.Label(new Rect(x,y,slotWidth,24), i == 0 ? "1" : i == 1 ? "2" : "3", weaponKeyStyle);
                GUI.color = selected ? Color.white : new Color(.56f,.59f,.59f,.9f);
                GUI.DrawTextureWithTexCoords(new Rect(x+10,y+22,80,35), weaponIcons,
                    new Rect(i/3f,0,1f/3f,1));
                x += slotWidth + gap;
            }
            GUI.color = previous;
        }

        void OnGUI()
        {
            if (InCutscene || MainStageMenu.BlocksGameplay) return;
            float scale = Mathf.Clamp(Screen.height / 900f, .7f, 1.5f);
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            float w = Screen.width / scale, h = Screen.height / scale;
            DrawDamageEdges(w, h);
            DrawHitDirections();
            GUI.color = new Color(1, 1, .9f, .65f);
            if (sidearm && sidearm.shotgun)
            {
                float radius = 36f * Mathf.Tan(sidearm.spreadAngle * Mathf.Deg2Rad) / Mathf.Tan(4f * Mathf.Deg2Rad);
                GUI.DrawTexture(new Rect(w / 2 - radius, h / 2 - radius, radius * 2, radius * 2), ShotgunReticle());
            }
            else
                GUI.DrawTexture(new Rect(w / 2 - 2, h / 2 - 2, 4, 4), Texture2D.whiteTexture);
            GUI.color = Color.white;
            DrawWeaponBar(w, h, scale);
            if (sidearm) sidearm.DrawAmmo(w, h, turretInventory ? turretInventory.HudFont : null);
        }
    }
}


