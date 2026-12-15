using UnityEngine;

namespace MainStage
{
    public sealed class MainStageSidearm : MonoBehaviour
    {
        public Camera aimCamera;
        public Transform weaponPose;
        public Transform slide;
        public Transform muzzle;
        public GameObject muzzleFlash;
        public LineRenderer tracer;
        public GameObject impactTemplate;
        public AudioSource speaker;
        public AudioClip shotSound;
        public bool automatic;
        public bool shotgun;
        [Min(1)] public int pellets = 1;
        [Range(0, 15)] public float spreadAngle;
        LineRenderer[] pelletTraces;
        const float CloseShotgunRange = 5f;
        readonly System.Collections.Generic.Dictionary<MainStageBoxEnemy, (int damage, int closeHits, Vector3 direction)> pelletHits = new();
        public float SprintPose { get; set; }
        public bool IsSprinting { get; set; }
        public float StrideSway { get; set; }
        [Min(1)] public int magazineSize = 12;
        [Min(.05f)] public float shotInterval = .17f;
        [Min(.1f)] public float reloadSeconds = 1.15f;
        [Min(.3f)] public float shellReloadSeconds = .613276f;
        [Min(1)] public float range = 90f;

        public int Rounds { get; private set; }
        public bool Reloading { get; private set; }
        public float ReloadProgress => Reloading ? Mathf.Clamp01(1f - (reloadEnd - Time.time) / (shotgun ? shellReloadSeconds : reloadSeconds)) : 0f;
        bool shellInserted;
        AudioSource reloadAudio;
        AudioClip releaseClip, seatClip;
        int reloadSoundStage;
        public Collider LastHit { get; private set; }

        float reloadEnd, nextShot, flashEnd, kick;
        const float RifleFlashSeconds = .035f;
        float rifleFiredAt;
        bool captureRiflePose, rifleFlashFinished;
        float rifleTravel, rifleTravelVelocity;
        Vector3 flashMountPosition, flashRestScale, shotFlashPosition;
        Vector3 shotMuzzlePosition, strafeAtShot;
        Quaternion flashMountRotation, shotFlashRotation;
        float reloadPose, reloadPoseVelocity;
        Vector3 restPosition, slideRest;
        Quaternion restRotation, alignedRotation;
        Vector3 sightFront, sightRear;
        MainStageImpactSparks impactSparks;
        Transform ownerRoot;
        MainStagePlayer owner;
        readonly RaycastHit[] shotHits = new RaycastHit[32];

        Texture2D hudIcons;

        void Awake()
        {
            hudIcons = Resources.Load<Texture2D>("WeaponHudIcons");
            Rounds = magazineSize;
            reloadAudio = gameObject.AddComponent<AudioSource>();
            reloadAudio.playOnAwake = false;
            reloadAudio.volume = .275f;
            if (!shotgun) releaseClip = Resources.Load<AudioClip>(automatic ? "RifleRelease" : "PistolRelease");
            seatClip = Resources.Load<AudioClip>(shotgun ? "ShellSeat" : automatic ? "RifleSeat" : "PistolSeat");
            owner = GetComponentInParent<MainStagePlayer>();
            if (!owner && aimCamera) owner = aimCamera.GetComponentInParent<MainStagePlayer>();
            if (owner) ownerRoot = owner.transform;
            impactSparks = gameObject.AddComponent<MainStageImpactSparks>();
            restPosition = weaponPose.localPosition;
            restRotation = weaponPose.localRotation;
            alignedRotation = restRotation;
            // Viewmodel imports can have their own rotation, offset and scale.
            foreach (var part in weaponPose.GetComponentsInChildren<MeshRenderer>(true))
                if (part.name == "Bore")
                {
                    muzzle.position = part.bounds.center + weaponPose.forward * .002f;
                    break;
                }
            if (automatic || shotgun)
            {
                int rearCount = 0;
                foreach (var t in weaponPose.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Front sight") sightFront = weaponPose.InverseTransformPoint(t.position);
                    if (t.name.StartsWith("Rear aperture")) { sightRear += weaponPose.InverseTransformPoint(t.position); rearCount++; }
                }
                if (rearCount > 0) sightRear /= rearCount;
            }
            if (!shotgun) gameObject.AddComponent<MainStageRifleReload>().Initialize(this);
            else gameObject.AddComponent<MainStageShotgunReload>().Initialize(this);
            pelletTraces = new LineRenderer[Mathf.Max(1, pellets)];
            pelletTraces[0] = tracer;
            for (int i = 1; i < pelletTraces.Length; i++) pelletTraces[i] = Instantiate(tracer, weaponPose);
            foreach (var line in pelletTraces)
            {
                line.useWorldSpace = true;
                line.enabled = false;
            }
            if (slide) slideRest = slide.localPosition;
            if (automatic)
            {
                flashMountPosition = muzzle.InverseTransformPoint(muzzleFlash.transform.position);
                flashMountRotation = Quaternion.Inverse(muzzle.rotation) * muzzleFlash.transform.rotation;
                flashRestScale = muzzleFlash.transform.localScale;
            }
            muzzleFlash.SetActive(false);
            tracer.enabled = false;
        }

        // Called after the player's mouse look, so the ray uses the visible reticle direction.
        public void Equip(bool selected)
        {
            weaponPose.gameObject.SetActive(selected);
            if (selected) return;
            CancelReload();
            kick = flashEnd = 0;
            rifleTravel = rifleTravelVelocity = 0f;
            muzzleFlash.SetActive(false);
            tracer.enabled = false;
            if (pelletTraces != null) foreach (var line in pelletTraces) line.enabled = false;
        }

        public void TickWeapon(float now, bool triggerPressed, bool reloadPressed)
        {
            // Cancellation takes priority even on the frame the reload would finish.
            if (IsSprinting) CancelReload();
            if (shotgun && Reloading && triggerPressed && Rounds > 0) CancelReload();
            if (!shotgun && Reloading)
            {
                float progress = 1f - (reloadEnd - now) / reloadSeconds;
                if (reloadSoundStage == 0 && progress >= .18f)
                {
                    reloadAudio.PlayOneShot(releaseClip);
                    reloadSoundStage = 1;
                }
                if (reloadSoundStage == 1 && progress >= (automatic ? .78f : .82f))
                {
                    reloadAudio.PlayOneShot(seatClip);
                    reloadSoundStage = 2;
                }
            }
            if (shotgun && Reloading && !shellInserted && now >= reloadEnd - shellReloadSeconds * .2f)
            {
                Rounds = Mathf.Min(Rounds + 1, magazineSize);
                shellInserted = true;
                reloadAudio.PlayOneShot(seatClip);
            }
            if (Reloading && now >= reloadEnd)
            {
                if (shotgun && Rounds < magazineSize)
                {
                    reloadEnd = now + shellReloadSeconds;
                    shellInserted = false;
                }
                else
                {
                    if (!shotgun) Rounds = magazineSize;
                    Reloading = false;
                }
            }
            if (reloadPressed && !IsSprinting && Rounds < magazineSize && !Reloading)
            {
                reloadEnd = now + (shotgun ? shellReloadSeconds : reloadSeconds);
                shellInserted = false;
                reloadSoundStage = 0;
                Reloading = true;
            }
            if (triggerPressed && SprintPose == 0 && !Reloading && Rounds > 0 && now >= nextShot)
            {
                --Rounds;
                nextShot = now + shotInterval;
                flashEnd = now + .055f;
                if (automatic)
                {
                    rifleTravelVelocity += 4.5f;
                    rifleFiredAt = now;
                    captureRiflePose = true;
                    rifleFlashFinished = false;
                }
                kick = 1f;
                if (shotgun && TryGetComponent<MainStageShotgunReload>(out var pumpMotion)) pumpMotion.BeginPump();
                LastHit = null;
                pelletHits.Clear();
                for (int pellet = 0; pellet < pelletTraces.Length; pellet++)
                {
                var ray = aimCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
                if (spreadAngle > 0)
                {
                    Vector2 offset = Random.insideUnitCircle * Mathf.Tan(spreadAngle * Mathf.Deg2Rad);
                    ray.direction = (ray.direction + aimCamera.transform.right * offset.x + aimCamera.transform.up * offset.y).normalized;
                }
                Vector3 end = ray.GetPoint(range);
                if (RaycastTarget(ray, out var hit))
                {
                    LastHit = hit.collider;
                    var enemy = hit.collider.GetComponentInParent<MainStageBoxEnemy>();
                    if (enemy)
                    {
                        impactSparks.BloodBurst(hit.point, hit.normal);
                        if (shotgun)
                        {
                            pelletHits.TryGetValue(enemy, out var group);
                            group.damage += enemy.ShotDamage(ray);
                            if ((hit.point - muzzle.position).sqrMagnitude <= CloseShotgunRange * CloseShotgunRange)
                                group.closeHits++;
                            group.direction += ray.direction;
                            pelletHits[enemy] = group;
                        }
                        else enemy.Hit(ray);
                    }
                    else impactSparks.Burst(hit.point, hit.normal);
                    end = hit.point;
                    // Sparks expire on their own; do not leave a world-space hit marker
                    // behind when a target moves, falls over, or disappears.
                }
                pelletTraces[pellet].SetPosition(1, end);
                if (automatic)
                {
                    Vector3 origin = muzzle.position;
                    pelletTraces[pellet].SetPosition(0, origin);
                    pelletTraces[pellet].enabled = Vector3.Dot(end - origin, weaponPose.forward) > 0f;
                }
                }
                foreach (var entry in pelletHits)
                    entry.Key.ApplyDamage(entry.Value.damage, entry.Value.direction.normalized,
                        entry.Value.closeHits >= 4 ? 4f : 1f);
                if (owner) owner.AddViewRecoil(shotgun ? 3f : .5f, automatic ? shotInterval : 0f);
                speaker.PlayOneShot(shotSound);
            }
            bool flash = now < flashEnd;
            muzzleFlash.SetActive(flash);
            if (!flash) foreach (var line in pelletTraces) line.enabled = false;
        }

        public void CancelReload()
        {
            if (Reloading && reloadAudio) reloadAudio.Stop();
            Reloading = false;
            reloadEnd = 0;
            shellInserted = false;
            if (TryGetComponent<MainStageRifleReload>(out var motion)) motion.ResetPose();
            if (TryGetComponent<MainStageShotgunReload>(out var shellMotion)) shellMotion.ResetPose();
        }

        bool RaycastTarget(Ray ray, out RaycastHit nearest)
        {
            // Filter all self hits, then choose the nearest remaining surface.
            // Moving the ray origin forward would incorrectly skip nearby walls/enemies.
            int count = Physics.RaycastNonAlloc(ray, shotHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = shotHits;
            if (count == shotHits.Length)
            {
                // NonAlloc results are unordered; a full buffer may omit the closest hit.
                hits = Physics.RaycastAll(ray, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            nearest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Transform target = hits[i].collider.transform;
                if (ownerRoot && target.IsChildOf(ownerRoot)) continue;
                if (weaponPose && target.IsChildOf(weaponPose)) continue;
                if (hits[i].distance >= distance) continue;
                distance = hits[i].distance;
                nearest = hits[i];
            }
            return nearest.collider != null;
        }

        void Update()
        {
            // TickWeapon may stop on player death or a weapon switch. Visuals must
            // still expire without requiring another shot/input tick.
            if (Time.time < flashEnd) return;
            if (muzzleFlash) muzzleFlash.SetActive(false);
            if (pelletTraces != null)
                foreach (var line in pelletTraces) if (line) line.enabled = false;
        }

        void LateUpdate()
        {
            kick = Mathf.MoveTowards(kick, 0, 9f * Time.deltaTime);
            float reloadTarget = Reloading ? (shotgun ? .65f : Mathf.Sin(Mathf.PI * ReloadProgress)) : 0;
            // Ease both translation and rotation into/out of the reload hold.
            // Shotgun shell cycles retain the hold instead of dropping again per shell.
            reloadPose = Mathf.SmoothDamp(reloadPose, reloadTarget, ref reloadPoseVelocity,
                .16f, Mathf.Infinity, Time.deltaTime);
            float dip = reloadPose;
            float carry = Mathf.SmoothStep(0, 1, SprintPose);
            float swing = StrideSway * carry;
            float readyPullback = shotgun ? -.07f : -.09f;
            float weaponPullback = (automatic || shotgun) ? Mathf.Lerp(readyPullback, -.16f, carry) : -.08f * carry;
            float rifleRight = (automatic || shotgun) ? .02f * (1f - carry) : 0f;
            float recoilTravel = .035f * kick;
            if (automatic)
            {
                // Exact damped spring step keeps continuous travel between automatic shots.
                const float springRate = 30f;
                float dt = Time.deltaTime;
                float decay = Mathf.Exp(-springRate * dt);
                float slope = rifleTravelVelocity + springRate * rifleTravel;
                rifleTravel = (rifleTravel + slope * dt) * decay;
                rifleTravelVelocity = (rifleTravelVelocity - springRate * slope * dt) * decay;
                recoilTravel = rifleTravel;
            }
            weaponPose.localPosition = restPosition + new Vector3(rifleRight - .145f * carry + .042f * swing, (automatic || shotgun ? -.09f : .025f) * dip - .045f * carry, weaponPullback - recoilTravel);
            float carryYaw = (automatic || shotgun) ? -32f : -20f;
            float carryRoll = (automatic || shotgun) ? 36f : 20f;
            float carryPitch = (automatic || shotgun) ? 18f : 10f;
            Quaternion holdingRotation = restRotation;
            if (automatic || shotgun)
            {
                var ray = aimCamera.ViewportPointToRay(new Vector3(.5f, .5f, 0));
                float distance = range;
                if (RaycastTarget(ray, out var aimHit))
                    distance = Mathf.Max(3f, aimHit.distance);
                Vector3 target = ray.GetPoint(distance);
                // Align the actual imported sight line, including its model-space offset.
                weaponPose.localRotation = alignedRotation;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 front = weaponPose.TransformPoint(sightFront);
                    Vector3 axis = front - weaponPose.TransformPoint(sightRear);
                    weaponPose.rotation = Quaternion.FromToRotation(axis, target - front) * weaponPose.rotation;
                }
                alignedRotation = Quaternion.Slerp(alignedRotation, weaponPose.localRotation, 1f - Mathf.Exp(-14f * Time.deltaTime));
                holdingRotation = Quaternion.Slerp(alignedRotation, restRotation, Mathf.Max(carry, dip));
            }
            float muzzleRise = automatic ? rifleTravel * 36f : 8f * kick;
            weaponPose.localRotation = holdingRotation * Quaternion.Euler(-muzzleRise + (automatic || shotgun ? 27f : -10f)*dip + carryPitch*carry, carryYaw*carry + 5f*swing, carryRoll*carry - 13f*dip + 4f*swing);
            if (slide) slide.localPosition = slideRest - Vector3.forward * .026f * (Rounds == 0 ? 1 : kick);
            if (automatic && Time.time < flashEnd && weaponPose.gameObject.activeInHierarchy)
            {
                if (captureRiflePose)
                {
                    // Take the snapshot once, after recoil and aim alignment for the firing frame.
                    shotMuzzlePosition = muzzle.position;
                    shotFlashPosition = muzzle.TransformPoint(flashMountPosition);
                    shotFlashRotation = muzzle.rotation * flashMountRotation;
                    strafeAtShot = owner ? owner.StrafeTravel : Vector3.zero;
                    captureRiflePose = false;
                }
                Vector3 strafeOffset = owner ? owner.StrafeTravel - strafeAtShot : Vector3.zero;
                Vector3 start = shotMuzzlePosition + strafeOffset;
                if (tracer.enabled)
                {
                    tracer.SetPosition(0, start);
                    tracer.enabled = NearMuzzleOnScreen(start, muzzle.position);
                }
                Vector3 burst = shotFlashPosition + strafeOffset;
                float age = Mathf.Clamp01((Time.time - rifleFiredAt) / RifleFlashSeconds);
                rifleFlashFinished |= age >= 1f || !NearMuzzleOnScreen(burst, muzzle.TransformPoint(flashMountPosition));
                muzzleFlash.SetActive(!rifleFlashFinished);
                muzzleFlash.transform.SetPositionAndRotation(burst, shotFlashRotation);
                muzzleFlash.transform.localScale = flashRestScale * (1f - age * age);
            }
            if (!automatic && Time.time < flashEnd && weaponPose.gameObject.activeInHierarchy)
            {
                // Keep the impact in world space, but draw from the final animated
                // muzzle each frame. A hit behind the muzzle has no visible tracer.
                Vector3 start = muzzle.position;
                foreach (var line in pelletTraces)
                {
                    line.SetPosition(0, start);
                    line.enabled = Vector3.Dot(line.GetPosition(1) - start, weaponPose.forward) > 0f;
                }
            }
        }

        bool NearMuzzleOnScreen(Vector3 effect, Vector3 mount)
        {
            Vector3 a = aimCamera.WorldToViewportPoint(effect);
            Vector3 b = aimCamera.WorldToViewportPoint(mount);
            Vector2 gap = new Vector2((a.x - b.x) * aimCamera.aspect, a.y - b.y);
            return a.z > 0f && b.z > 0f && gap.sqrMagnitude <= .006f * .006f;
        }

        public void DrawAmmo(float width, float height, Font hudFont = null)
        {
            var countStyle = new GUIStyle(GUI.skin.label) { fontSize = 27, fontStyle = FontStyle.Bold };
            string count = Rounds.ToString("00")+"  /  "+magazineSize;
            const float panelWidth = 224;
            const float countWidth = panelWidth - 14 - 14 - 72 - 8;
            var panel = new Rect(width - 24 - panelWidth, height - 104, panelWidth, 78);
            GUI.color = new Color(.04f,.055f,.05f,.89f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(.89f,.77f,.49f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 3, panel.height), Texture2D.whiteTexture);
            var nameStyle = new GUIStyle(GUI.skin.label) { font = hudFont, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            nameStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.x+15,panel.y+3,130,24), shotgun ? "샷건" : automatic ? "소총" : "권총", nameStyle);
            if (hudIcons)
            {
                int icon = shotgun ? 2 : automatic ? 1 : 0;
                GUI.DrawTextureWithTexCoords(new Rect(panel.xMax-80, panel.y+26, 72, 36),
                    hudIcons, new Rect(icon / 3f, 0, 1f / 3f, 1));
            }
            GUI.color = Rounds == 0 ? new Color(1,.55f,.38f) : Color.white;
            GUI.Label(new Rect(panel.x+14,panel.y+25,countWidth,39), count, countStyle);
            GUI.color = new Color(.88f,.85f,.76f);
            GUI.Label(new Rect(panel.x+15,panel.y+59,175,19), Reloading ? "RELOADING..." : "R   RELOAD");
            GUI.color = Color.white;
        }

    }
}


