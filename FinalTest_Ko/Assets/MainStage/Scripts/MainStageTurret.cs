using UnityEngine;

namespace MainStage
{
    public sealed class MainStageTurret : MonoBehaviour
    {
        internal static readonly System.Collections.Generic.List<MainStageTurret> Deployed = new();
        internal int Pursuers { get; set; }
        internal const int BaseHealth = 5;
        int durability = BaseHealth;
        const float RepairDuration = 15f;
        int maxHealth = BaseHealth;
        internal bool Broken => durability <= 0;
        internal float RepairLeft { get; private set; }
        Transform gauge, fill;
        ParticleSystem smoke;
        Material trackMaterial, fillMaterial, smokeMaterial;
        Quaternion lowered;

        internal void Reinforce(int extra)
        {
            maxHealth += extra;
            if (!Broken) durability += extra;
        }
        internal int Durability => durability;

        internal void TakeStrike(int damage = 1)
        {
            if (durability <= 0) return;
            durability -= damage;
            if (durability > 0) return;
            BeginRepair(RepairDuration);
        }

        void BeginRepair(float seconds)
        {
            durability = 0;
            RepairLeft = seconds;
            target = null;
            laser.enabled = shotTrace.enabled = false;
            laserDot.gameObject.SetActive(false);
            speaker.Stop();
            lowered = Quaternion.Euler(48f, head.localEulerAngles.y, 0);
            if (!gauge) BuildRepairEffects();
            gauge.gameObject.SetActive(true);
            smoke.Play();
            UpdateGauge();
        }

        void BuildRepairEffects()
        {
            gauge = new GameObject("Repair progress").transform;
            gauge.SetParent(transform, false);
            gauge.localPosition = Vector3.up * .22f;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            trackMaterial = new Material(shader);
            fillMaterial = new Material(shader);
            trackMaterial.SetColor("_BaseColor", new Color(.025f,.034f,.04f));
            fillMaterial.SetColor("_BaseColor", new Color(.22f,1f,.72f));
            Part("Track", gauge, Vector3.zero, new Vector3(1.04f,.106f,.012f), trackMaterial);
            fill = Part("Repair", gauge, Vector3.zero, Vector3.one, fillMaterial);
            foreach (var r in gauge.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var plume = new GameObject("Breakdown smoke");
            plume.transform.SetParent(transform,false);
            plume.transform.localPosition = Vector3.up * (PivotHeight + .08f);
            smoke = plume.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f,1.65f);
            main.startSpeed = 0;
            main.startColor = new Color(.36f,.37f,.39f,.72f);
            var shape = smoke.shape;
            shape.enabled = false;
            var emission = smoke.emission;
            emission.rateOverTime = 14;
            var velocity = smoke.velocityOverLifetime;
            velocity.enabled = true;
            velocity.x = new ParticleSystem.MinMaxCurve(-.31f,-.08f);
            velocity.y = new ParticleSystem.MinMaxCurve(.68f,.97f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.14f,.14f);
            var size = smoke.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(.83f, AnimationCurve.Linear(0,.24f,1,1));
            var fade = smoke.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.gray,0), new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0), new GradientAlphaKey(.55f,.45f), new GradientAlphaKey(0,1)});
            fade.color = gradient;
            var renderer = smoke.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            smokeMaterial = new Material(Resources.Load<Shader>("SlamDust"));
            renderer.sharedMaterial = smokeMaterial;
        }

        void UpdateGauge()
        {
            var camera = Camera.main;
            if (camera)
            {
                var away = Vector3.ProjectOnPlane(transform.position - camera.transform.position, Vector3.up);
                if (away.sqrMagnitude > .0001f) gauge.rotation = Quaternion.LookRotation(away);
                gauge.position = transform.position + Vector3.up * .22f - gauge.forward * Mathf.Min(.62f, away.magnitude * .7f);
            }
            float progress = Mathf.Clamp01(1 - RepairLeft / RepairDuration);
            fill.localScale = new Vector3(progress,.066f,.01f);
            fill.localPosition = new Vector3((progress-1)*.5f,0,-.014f);
        }

        void Repair()
        {
            RepairLeft = Mathf.Max(0, RepairLeft - Time.deltaTime);
            head.localRotation = Quaternion.RotateTowards(head.localRotation,lowered,150f*Time.deltaTime);
            if (RepairLeft <= 0) FinishRepair();
        }

        internal static void RestoreAllTurrets()
        {
            foreach (var turret in Deployed)
            {
                if (!turret) continue;
                if (turret.Broken) turret.FinishRepair();
                else turret.durability = turret.maxHealth;
            }
        }

        void FinishRepair()
        {
            RepairLeft = 0;
            durability = maxHealth;
            gauge.gameObject.SetActive(false);
            smoke.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            laser.enabled = true;
            nextScan = 0;
        }

        void OnDisable()
        {
            Deployed.Remove(this);
        }

        Transform head, barrel;
        LineRenderer shotTrace;
        Vector3 shotOrigin, shotDirection;
        float shotLength, shotTravel;
        const float TraceSpeed = 140f;
        const float TraceLength = 1.8f;
        AudioSource speaker;
        float interval, nextShot, flashEnd;
        Material iron, olive, laserMaterial, shotMaterial;
        RaycastHit lastImpact;
        LineRenderer laser;
        Transform laserDot;
        const float LaserRange = 15f;

        internal const float PivotHeight = .977f;
        internal void BuildFrame(MainStageSidearm rifle)
        {
            interval = rifle.shotInterval * 16f;
            var source = rifle.weaponPose.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            iron = new Material(source);
            olive = new Material(source);
            iron.color = new Color(.19f,.21f,.21f);
            olive.color = new Color(.34f,.35f,.23f);
            for (int i = 0; i < 3; i++)
            {
                var yaw = Quaternion.Euler(0,120*i,0);
                var foot = Part("Foot",transform,yaw * new Vector3(0,.045f,.46f),
                    new Vector3(.19f,.09f,.21f),iron);
                foot.localRotation = yaw;
                var leg = Part("Outrigger",transform,yaw * new Vector3(0,.205f,.255f),
                    new Vector3(.13f,.13f,.54f),olive);
                leg.localRotation = yaw * Quaternion.Euler(34,0,0);
            }
            Part("Tripod hub",transform,Vector3.up*.34f,new Vector3(.36f,.16f,.36f),iron);
            Part("Mast sleeve",transform,Vector3.up*.51f,new Vector3(.25f,.30f,.25f),olive);
            Part("Lock collar",transform,Vector3.up*.635f,new Vector3(.29f,.075f,.29f),iron);
            Part("Lift column",transform,Vector3.up*.745f,new Vector3(.175f,.22f,.175f),iron);
            Part("Turntable",transform,Vector3.up*.835f,new Vector3(.32f,.075f,.32f),olive);
            head = new GameObject("Swivel").transform;
            head.SetParent(transform,false);
            head.localPosition = Vector3.up * PivotHeight;
            Part("Receiver",head,Vector3.zero,new Vector3(.36f,.27f,.52f),olive);
            Part("Feed box",head,new Vector3(-.23f,-.035f,0),new Vector3(.15f,.22f,.29f),iron);
            Part("Barrel shroud",head,Vector3.forward*.30f,new Vector3(.17f,.17f,.31f),iron);
            laserMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            laserMaterial.SetColor("_BaseColor", new Color(1.8f,.009f,.012f));
            Part("Laser clamp", head, new Vector3(.10f,.015f,.32f), new Vector3(.19f,.07f,.08f), iron);
            Part("Laser housing", head, new Vector3(.17f,.015f,.34f), new Vector3(.10f,.10f,.23f), olive);
            Part("Laser aperture", head, new Vector3(.17f,.015f,.46f), new Vector3(.035f,.035f,.012f), laserMaterial);
            barrel = Part("Muzzle",head,Vector3.forward*.51f,new Vector3(.10f,.10f,.22f),iron);
        }

        internal void Activate(MainStageSidearm rifle, int initialDurability = BaseHealth, float repairLeft = 0, int restoredMax = 0)
        {
            maxHealth = restoredMax > 0 ? restoredMax : initialDurability;
            durability = initialDurability;
            BuildLaser();
            shotTrace = gameObject.AddComponent<LineRenderer>();
            shotMaterial = new Material(laserMaterial);
            shotMaterial.SetColor("_BaseColor", new Color(6f, 3.6f, .85f));
            shotTrace.sharedMaterial = shotMaterial;
            shotTrace.startWidth = .045f;
            shotTrace.endWidth = .095f;
            shotTrace.numCapVertices = 3;
            shotTrace.useWorldSpace = true;
            shotTrace.positionCount = 2;
            shotTrace.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shotTrace.receiveShadows = false;
            shotTrace.enabled = false;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.spatialBlend = 1; speaker.volume = .45f; speaker.clip = rifle.shotSound;
            Deployed.Add(this);
            if (Broken) BeginRepair(repairLeft);
        }

        void BuildLaser()
        {
            laser = new GameObject("Red aiming laser").AddComponent<LineRenderer>();
            laser.transform.SetParent(head, false);
            laser.transform.localPosition = new Vector3(.17f,.015f,.47f);
            laser.sharedMaterial = laserMaterial;
            laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            laser.receiveShadows = false;
            laser.useWorldSpace = false;
            laser.positionCount = 2;
            laser.startWidth = laser.endWidth = .012f;
            laser.SetPosition(0, Vector3.zero);
            laser.SetPosition(1, Vector3.forward * LaserRange);

            var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dot.name = "Laser contact dot";
            var collider = dot.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            laserDot = dot.transform;
            laserDot.SetParent(transform, false);
            laserDot.localScale = new Vector3(.048f,.048f,.006f);
            var renderer = dot.GetComponent<Renderer>();
            renderer.sharedMaterial = laserMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dot.SetActive(false);
        }

        void LateUpdate()
        {
            if (!laser) return;
            if (Broken) { UpdateGauge(); return; }
            var emitter = laser.transform;
            RaycastHit hit = lastImpact;
            bool contact = Time.time < flashEnd || Physics.Raycast(head.position, head.forward, out hit, LaserRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Vector3 end = contact ? hit.point : head.position + head.forward * LaserRange;
            laser.SetPosition(1, emitter.InverseTransformPoint(end));
            laserDot.gameObject.SetActive(contact);
            if (contact)
                laserDot.SetPositionAndRotation(hit.point + hit.normal * .003f, Quaternion.FromToRotation(Vector3.forward, hit.normal));
        }

        static Transform Part(string label, Transform parent, Vector3 offset, Vector3 size, Material mat)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = label;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(parent,false);
            part.transform.localPosition = offset;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            return part.transform;
        }

        BoxCollider target;
        float nextScan;

        static Vector3 ChestPoint(BoxCollider hull)
        {
            return hull.TryGetComponent<MainStageZombieMotion>(out var motion) ? motion.ChestPoint(hull) :
                hull.bounds.center + Vector3.up * hull.bounds.extents.y * .48f;
        }

        BoxCollider FindTarget()
        {
            BoxCollider closest = null;
            float nearest = 15f;
            foreach (var enemy in FindObjectsByType<MainStageBoxEnemy>())
            {
                var hull = enemy.GetComponent<BoxCollider>();
                if (!hull || !hull.enabled) continue;
                Vector3 delta = ChestPoint(hull) - head.position;
                float distance = delta.magnitude;
                if (distance > nearest || !Physics.Raycast(head.position, delta, out var hit, distance + .01f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider != hull) continue;
                nearest = distance;
                closest = hull;
            }
            return closest;
        }

        void Update()
        {
            if (!shotTrace) return;
            if (Broken) { Repair(); return; }
            if (shotTrace.enabled)
            {
                shotTravel += TraceSpeed * Time.deltaTime;
                DrawShotTrace();
            }
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .15f;
                target = FindTarget();
            }
            if (!target || !target.enabled || !target.gameObject.activeInHierarchy)
            {
                const float scanSpeed = 18f;
                Vector3 level = Vector3.ProjectOnPlane(head.localRotation * Vector3.forward, Vector3.up);
                if (level.sqrMagnitude < .0001f) level = Vector3.forward;
                Quaternion leveled = Quaternion.RotateTowards(head.localRotation, Quaternion.LookRotation(level),
                    45f * Time.deltaTime);
                head.localRotation = Quaternion.AngleAxis(scanSpeed * Time.deltaTime, Vector3.up) * leveled;
                return;
            }
            Vector3 delta = ChestPoint(target) - head.position;
            if (delta.sqrMagnitude < .0001f || delta.sqrMagnitude > 225f) return;
            var aim = Quaternion.LookRotation(delta);
            head.rotation = Quaternion.RotateTowards(head.rotation, aim, 200f * Time.deltaTime);
            if (Time.time < nextShot || Quaternion.Angle(head.rotation, aim) > .4f) return;
            var ray = new Ray(head.position, head.forward);
            if (!Physics.Raycast(ray, out var hit, 15f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.collider != target) return;
            nextShot = Time.time + interval;
            lastImpact = hit;
            target.GetComponent<MainStageBoxEnemy>().Hit(ray);
            Vector3 start = barrel.position + head.forward * .11f;
            Vector3 path = hit.point - start;
            shotLength = path.magnitude;
            shotDirection = path.normalized;
            shotOrigin = start;
            shotTravel = Mathf.Min(TraceLength * .5f, shotLength);
            DrawShotTrace();
            flashEnd = Time.time + .075f;
            if (speaker.clip) speaker.PlayOneShot(speaker.clip);
        }

        void DrawShotTrace()
        {
            float tail = Mathf.Max(0, shotTravel - TraceLength);
            shotTrace.enabled = tail < shotLength;
            if (!shotTrace.enabled) return;
            shotTrace.SetPosition(0, shotOrigin + shotDirection * tail);
            shotTrace.SetPosition(1, shotOrigin + shotDirection * Mathf.Min(shotTravel, shotLength));
        }

        void OnDestroy() {
            if (trackMaterial) Destroy(trackMaterial);
            if (fillMaterial) Destroy(fillMaterial);
            if (smokeMaterial) Destroy(smokeMaterial);
            if (iron) Destroy(iron); if (olive) Destroy(olive); if (laserMaterial) Destroy(laserMaterial); if (shotMaterial) Destroy(shotMaterial); }
    }
}

