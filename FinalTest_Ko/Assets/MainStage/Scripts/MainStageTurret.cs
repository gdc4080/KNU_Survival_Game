using UnityEngine;

namespace MainStage
{
    public sealed class MainStageTurret : MonoBehaviour
    {
        internal static readonly System.Collections.Generic.List<MainStageTurret> Deployed = new();
        internal int Pursuers { get; set; }
        int durability = 5;
        internal int Durability => durability;

        internal void TakeStrike(int damage = 1)
        {
            if (durability <= 0) return;
            durability -= damage;
            if (durability > 0) return;
            gameObject.SetActive(false);
            Destroy(gameObject);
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
            interval = rifle.shotInterval * 4f;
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

        internal void Activate(MainStageSidearm rifle, int initialDurability = 5)
        {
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

        void OnDestroy() { if (iron) Destroy(iron); if (olive) Destroy(olive); if (laserMaterial) Destroy(laserMaterial); if (shotMaterial) Destroy(shotMaterial); }
    }
}

