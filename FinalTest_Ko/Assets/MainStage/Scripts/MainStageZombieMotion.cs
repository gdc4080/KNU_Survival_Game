using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace MainStage
{
    public sealed class MainStageZombieMotion : MonoBehaviour
    {
        public Transform visual;
        public Animation walk;
        NavMeshAgent agent;
        AnimationState cycle;
        bool dying;
        Transform attackArm, attackForearm;
        Transform headBone;
        Matrix4x4 skullInBone;

        internal Vector3 ChestPoint(BoxCollider hull)
        {
            if (attackBones.TryGetValue("Spine", out var spine) &&
                attackBones.TryGetValue("LArm", out var left) && attackBones.TryGetValue("RArm", out var right))
                return Vector3.Lerp(spine.position, (left.position + right.position) * .5f, .76f);
            return hull.bounds.center + Vector3.up * hull.bounds.extents.y * .48f;
        }

        public bool HeadIntersects(Ray ray)
        {
            if (!headBone) return false;
            var toSkull = (headBone.localToWorldMatrix * skullInBone).inverse;
            Vector3 origin = toSkull.MultiplyPoint3x4(ray.origin);
            Vector3 direction = toSkull.MultiplyVector(ray.direction).normalized;
            float distance = Mathf.Max(0f, -Vector3.Dot(origin, direction));
            return (origin + direction * distance).sqrMagnitude <= 1f;
        }
        readonly Dictionary<string, Transform> attackBones = new Dictionary<string, Transform>();
        readonly Dictionary<string, Quaternion> baseRotations = new Dictionary<string, Quaternion>();
        static readonly string[] PoseBones = { "Hips", "Spine", "Head", "LThigh", "RThigh", "LShin", "RShin", "LArm", "LForearm", "RArm", "RForearm" };
        Vector3 hipBase;
        bool attackPoseApplied, attacking;
        float attackProgress;
        Vector3 attackDirection;
        float windowPose = -1f;
        Transform grippedBoard;
        float pryTime, prySide;
        readonly Dictionary<Transform, Vector3[]> handSurface = new();
        readonly Dictionary<Transform, Vector3> shoulderRest = new();

        void CacheHandSurface()
        {
            var skin = visual.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh) return;
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var bind = mesh.bindposes;
            foreach (string side in WindowSides)
            {
                var elbow = attackBones[side+"Forearm"];
                int index = System.Array.IndexOf(skin.bones, elbow);
                if (index < 0) continue;
                var points = new List<Vector3>();
                for (int i = 0; i < vertices.Length; i++)
                    if (weights[i].boneIndex0 == index)
                    {
                        var point = bind[index].MultiplyPoint3x4(vertices[i]);
                        if (elbow.TransformVector(point).magnitude > .30f) points.Add(point);
                    }
                handSurface[elbow] = points.ToArray();
            }
        }
        public void SetPassageWalking(bool moving)
        {
            if (cycle != null) cycle.speed = moving ? 1f : 0f;
        }
        public void SetBoardPose(Transform board, float progress, float side)
        {
            grippedBoard = board;
            pryTime = progress;
            prySide = side;
            if (board) SetPassageWalking(false);
        }
        Vector3 sillTop;
        readonly Dictionary<string, Vector3> tips = new Dictionary<string, Vector3>();
        public static float Phase(float t, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));
        public void SetWindowPose(float progress, Vector3 sill)
        {
            windowPose = progress;
            sillTop = sill;
            if (cycle != null && progress >= 0) cycle.speed = 0;
        }
        readonly List<Material> corpseMaterials = new List<Material>();
        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (visual)
                foreach (var bone in visual.GetComponentsInChildren<Transform>())
                {
                    if (System.Array.IndexOf(PoseBones, bone.name) >= 0) attackBones[bone.name] = bone;
                    if (bone.name == "RArm") attackArm = bone;
                    if (bone.name == "RForearm") attackForearm = bone;
                    if (bone.name == "Head")
                    {
                        headBone = bone;
                        // Skull centre and radii from the authored zombie, in metres.
                        Vector3 center = bone.position + visual.up * .25f + visual.forward * .095f;
                        skullInBone = bone.worldToLocalMatrix * Matrix4x4.TRS(center, visual.rotation,
                            new Vector3(.155f, .205f, .15f));
                    }
                }
            // These mesh landmarks are relative to the elbow and knee in the authored rest pose.
            foreach (var side in new[] { "L", "R" })
            {
                float sign = side == "L" ? -1 : 1;
                if (attackBones.TryGetValue(side + "Forearm", out var elbow))
                {
                    sign = Mathf.Sign(Vector3.Dot(elbow.position - visual.position, visual.right));
                    tips[side + "Forearm"] = elbow.InverseTransformVector(visual.rotation * new Vector3(sign*.02f,-.23f,.23f));
                }
                if (attackBones.TryGetValue(side + "Shin", out var knee))
                    tips[side + "Shin"] = knee.InverseTransformVector(visual.rotation * new Vector3(sign*.01f,-.40f,-.045f));
            }
            if (visual && attackBones.ContainsKey("LForearm") && attackBones.ContainsKey("RForearm")) CacheHandSurface();
            if (walk && walk.clip)
            {
                walk.Play(walk.clip.name);
                cycle = walk[walk.clip.name];
            }
        }
        [SerializeField] float crawlerWalkLift;
        float slam = -1;
        Vector3 slamDirection, slamFloor;
        internal void SetSlam(float progress, Vector3 direction, Vector3 floor)
        {
            slam = progress;
            slamDirection = direction;
            slamFloor = floor;
        }

        void ApplySlam()
        {
            if (cycle != null) cycle.speed = 0;
            var hips = attackBones["Hips"];
            foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
            hipBase = hips.localPosition;
            attackPoseApplied = true;
            visual.rotation = Quaternion.RotateTowards(visual.rotation, Quaternion.LookRotation(slamDirection), 650 * Time.deltaTime);
            float coil = Phase(slam,0,.13f) * (1-Phase(slam,.13f,.33f));
            float up = Phase(slam, .12f, .58f);
            float strike = Mathf.Clamp01((slam - .865f) / .135f);
            strike *= strike;
            float settle = 1 - Phase(slam, 1.10f, 1.40f);
            float rise = up * (1 - strike);
            float land = strike * settle;
            var right = visual.right;
            var forward = visual.forward;
            hips.position += Vector3.up * (.20f * rise - .15f * land - .10f * coil) + forward * (.13f * land - .10f * rise);
            TurnBone("Spine", right, -65 * rise + 22 * land + 14 * coil);
            TurnBone("Head", right, 45 * rise - 13 * land);
            foreach (var side in WindowSides)
            {
                var arm = attackBones[side+"Arm"];
                var elbow = attackBones[side+"Forearm"];
                float sign = Mathf.Sign(Vector3.Dot(arm.position - hips.position, right));
                Vector3 pad = tips[side+"Forearm"];
                handSurface.TryGetValue(elbow,out var pads);
                if (pads != null)
                    foreach (var v in pads) if (v.sqrMagnitude > pad.sqrMagnitude) pad = v;
                float stretch = Phase(slam,.55f,.865f);
                var raised = arm.position + forward * (.24f - .38f * stretch)
                    + right * (sign * (.25f - .40f * stretch)) + Vector3.up * (1.32f + .29f * stretch);
                var ground = slamFloor + forward * 1.08f + right * (sign*.48f) + Vector3.up * .03f;
                var goal = Vector3.Lerp(raised, ground, strike) + forward * (.93f * Mathf.Sin(strike * Mathf.PI));
                PoseLimb(arm,elbow,pad,goal,right*sign - forward*.35f,up*settle);
                if (land > 0 && pads != null && pads.Length > 0)
                {
                    float low = float.PositiveInfinity;
                    foreach (var v in pads) low = Mathf.Min(low,elbow.TransformPoint(v).y);
                    shoulderRest[arm] = arm.localPosition;
                    arm.position += Vector3.up * Mathf.Clamp(slamFloor.y + .02f - low,-.2f,.25f) * land;
                }
            }
        }

        float pounceAge = -1;
        Vector3 pounceDirection;
        internal void SetPouncePose(float age, Vector3 direction)
        {
            pounceAge = age;
            pounceDirection = direction;
        }

        void ApplyPouncePose()
        {
            if (cycle != null) cycle.speed = 0;
            var hips = attackBones["Hips"];
            foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
            hipBase = hips.localPosition;
            attackPoseApplied = true;
            visual.rotation = Quaternion.RotateTowards(visual.rotation,Quaternion.LookRotation(pounceDirection),720f*Time.deltaTime);
            float coil = Phase(pounceAge,0,.32f)*(1-Phase(pounceAge,.36f,.46f));
            float reach = Phase(pounceAge,.30f,.41f)*(1-Phase(pounceAge,.72f,.90f));
            float brace = Phase(pounceAge,.72f,.84f)*(1-Phase(pounceAge,.85f,1.12f));
            Vector3 right = visual.right;
            hips.position += Vector3.down * (.16f*coil+.13f*brace) + visual.forward*(.15f*reach-.08f*coil);
            TurnBone("Spine",right,18*coil-14*reach+12*brace);
            TurnBone("Head",right,-12*coil+8*brace);
            foreach (var side in new[]{"L","R"})
            {
                TurnBone(side+"Thigh",right,-35*coil+32*reach-26*brace);
                TurnBone(side+"Shin",right,47*coil-25*reach+30*brace);
                var arm = attackBones[side+"Arm"];
                var elbow = attackBones[side+"Forearm"];
                float outward = Mathf.Sign(Vector3.Dot(arm.position - hips.position, right));
                Vector3 direction = (right * outward + visual.forward * .08f + Vector3.up * .06f).normalized;
                arm.rotation = Quaternion.Slerp(arm.rotation,Quaternion.FromToRotation(elbow.position-arm.position,direction)*arm.rotation,reach);
                TurnBone(side+"Forearm",right,32*coil+30*brace);
                Vector3 forearm = elbow.TransformVector(tips[side+"Forearm"]);
                Vector3 spread = right * outward + visual.forward * .24f - Vector3.up * .07f;
                elbow.rotation = Quaternion.Slerp(elbow.rotation,
                    Quaternion.FromToRotation(forearm, spread) * elbow.rotation, reach);
            }
        }

        Material eyeGlow, eyeTrail;
        GameObject runnerEyes;

        Material shell;
        internal void PulseBomb(float t)
        {
            float flash = Mathf.Pow(Mathf.Sin(t * 18f), 4);
            eyeGlow.SetColor("_BaseColor", new Color(.1f, 5 + flash * 5, .12f));
            shell.SetColor("_BaseColor",Color.Lerp(new Color(.13f,.14f,.15f), Color.red, flash * .8f));
        }

        void BombHelmet()
        {
            shell = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            shell.SetColor("_BaseColor", new Color(.13f,.14f,.15f));
            void Part(PrimitiveType type, Vector3 offset, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(type);
                part.name = "Bomber helmet";
                var collider = part.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                part.transform.SetPositionAndRotation(headBone.position + visual.rotation * offset, visual.rotation);
                part.transform.localScale = size;
                part.transform.SetParent(runnerEyes.transform,true);
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
            Part(PrimitiveType.Sphere,new Vector3(0,.48f,.06f),new Vector3(.47f,.35f,.46f),shell);
            Part(PrimitiveType.Cylinder,new Vector3(0,.39f,.06f),new Vector3(.49f,.018f,.49f),shell);
            Part(PrimitiveType.Cylinder,new Vector3(0,.418f,.06f),new Vector3(.47f,.009f,.47f),eyeTrail);
            Part(PrimitiveType.Cylinder,new Vector3(0,.65f,.06f),new Vector3(.135f,.044f,.135f),shell);
            Part(PrimitiveType.Cylinder,new Vector3(0,.725f,.06f),new Vector3(.042f,.04f,.042f),eyeGlow);
        }

        internal void EnableRunner(bool explosive = false)
        {
            runnerEyes = new GameObject("Runner eyes");
            runnerEyes.transform.SetParent(headBone, false);
            eyeGlow = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            eyeGlow.SetColor("_BaseColor",new Color(6f,.18f,.025f,1));
            eyeTrail = new Material(eyeGlow);
            eyeTrail.SetColor("_BaseColor",new Color(1.55f,.035f,.01f,1));
            if (explosive)
            {
                eyeGlow.SetColor("_BaseColor", new Color(.04f,6,.1f));
                eyeTrail.SetColor("_BaseColor", new Color(.015f,1.7f,.05f));
                BombHelmet();
            }
            foreach (int sign in new[] {-1,1})
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                var col = eye.GetComponent<Collider>();
                col.enabled = false;
                Destroy(col);
                eye.transform.position = headBone.position + visual.rotation * new Vector3(.075f*sign,.287f,.244f);
                eye.transform.localScale = new Vector3(.069f,.047f,.047f);
                eye.transform.rotation = visual.rotation;
                eye.transform.SetParent(runnerEyes.transform,true);
                eye.GetComponent<MeshRenderer>().sharedMaterial = eyeGlow;
                var trail = eye.AddComponent<TrailRenderer>();
                trail.sharedMaterial = eyeTrail;
                trail.time = .145f;
                trail.minVertexDistance = .018f;
                trail.widthCurve = AnimationCurve.EaseInOut(0,.038f,1,0);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.Clear();
            }
        }

        void RunPose(float speed)
        {
            float weight = Mathf.Clamp01(speed / 4f);
            if (cycle != null) cycle.speed = Mathf.Lerp(.6f, 2.45f, Mathf.Clamp01(speed / 7.5f));
            float phase = (cycle != null ? cycle.normalizedTime : Time.time * 2.4f) * Mathf.PI * 2;
            var pelvis = attackBones["Hips"];
            foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
            hipBase = pelvis.localPosition;
            attackPoseApplied = true;
            pelvis.position += Vector3.up * (.045f * Mathf.Abs(Mathf.Sin(phase)) * weight);
            TurnBone("Spine",visual.right,21f * weight);
            TurnBone("Head",visual.right,-15f * weight);
            foreach (var side in WindowSides)
            {
                float sign = side == "L" ? -1 : 1;
                float swing = sign * Mathf.Sin(phase);
                TurnBone(side+"Thigh", visual.right, swing * 17f * weight);
                TurnBone(side+"Shin", visual.right, Mathf.Max(0,sign*Mathf.Cos(phase))*32f*weight);
                var arm = attackBones[side+"Arm"];
                var elbow = attackBones[side+"Forearm"];
                var tip = tips[side+"Forearm"];
                float outward = Mathf.Sign(Vector3.Dot(arm.position - pelvis.position, visual.right));
                float length = Vector3.Distance(arm.position, elbow.position) + elbow.TransformVector(tip).magnitude;
                var reach = visual.rotation * new Vector3(outward * (.36f + .055f * swing), .08f + .16f * swing, 1f);
                var target = arm.position + reach.normalized * (length * (.987f + .007f * swing));
                PoseLimb(arm, elbow, tip, target, visual.right * outward * .3f - Vector3.up, weight);
            }
        }

        void LateUpdate()
        {
            if (dying || !agent || !visual) return;
            if ((crawlerSill || grippedBoard || windowPose >= 0f) && attackBones.TryGetValue("Hips", out var hips))
            {
                foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
                hipBase = hips.localPosition;
                attackPoseApplied = true;
                if (crawlerSill) ApplyCrawlerClimb();
                else if (grippedBoard) ApplyBoardPose();
                else ApplyWindowPose();
                return;
            }
            if (!agent.enabled) return;
            if (slam >= 0) { ApplySlam(); return; }
            if (pounceAge >= 0) { ApplyPouncePose(); return; }
            if (attacking)
            {
                if (cycle != null) cycle.speed = Mathf.Clamp(agent.velocity.magnitude / 1.7f, 0f, 1.6f);
                if (attackProgress < .38f && attackDirection.sqrMagnitude > .001f)
                    visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(attackDirection), 1 - Mathf.Exp(-18 * Time.deltaTime));
                ApplyAttackPose();
                return;
            }
            Vector3 velocity = agent.velocity;
            velocity.y = 0;
            float speed = velocity.magnitude;
            if (cycle != null) cycle.speed = speed < .06f ? 0 : Mathf.Clamp(speed / 1.7f, .35f, 1.8f);
            if (speed > .06f)
                visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(velocity), 1 - Mathf.Exp(-9 * Time.deltaTime));
            if (runnerEyes && speed > .06f) RunPose(speed);
            else if (crawlerWalkLift > 0 && speed > .06f)
            {
                var pelvis = attackBones["Hips"];
                foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
                hipBase = pelvis.localPosition;
                attackPoseApplied = true;
                Vector3 rise = Vector3.up * (crawlerWalkLift * Mathf.Clamp01(speed / 1.5f));
                pelvis.position += rise;
                ExtendWalkingLimb("LArm","LForearm",rise);
                ExtendWalkingLimb("RArm","RForearm",rise);
                ExtendWalkingLimb("LThigh","LShin",rise);
                ExtendWalkingLimb("RThigh","RShin",rise);
                TurnBone("Spine",visual.right,-7f * Mathf.Clamp01(speed / 1.5f));
            }
        }

        void ExtendWalkingLimb(string upperName, string lowerName, Vector3 rise)
        {
            var upper = attackBones[upperName];
            var lower = attackBones[lowerName];
            Vector3 tip = tips[lowerName];
            PoseLimb(upper, lower, tip, lower.TransformPoint(tip) - rise, lower.position-upper.position, 1f);
        }

        void Update() { RestoreAttackPose(); }

        public void SetAttackPose(float progress, Vector3 direction)
        {
            if (dying) return;
            attacking = true;
            attackProgress = Mathf.Clamp01(progress);
            direction.y = 0;
            attackDirection = direction;
        }

        public void EndAttack() { attacking = false; RestoreAttackPose(); }

        void RestoreAttackPose()
        {
            if (!attackPoseApplied) return;
            foreach (var entry in attackBones) entry.Value.localRotation = baseRotations[entry.Key];
            if (attackBones.TryGetValue("Hips", out var hips)) hips.localPosition = hipBase;
            foreach (var shoulder in shoulderRest) shoulder.Key.localPosition = shoulder.Value;
            shoulderRest.Clear();
            attackPoseApplied = false;
        }

        void TurnBone(string name, Vector3 axis, float degrees)
        {
            if (attackBones.TryGetValue(name, out var bone))
                bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        void ApplyBoardPose()
        {
            float grip = Phase(pryTime,0,.35f) * (1-Phase(pryTime,1,2));
            float pull = Phase(pryTime,.38f,.96f);
            float height = grippedBoard.position.y - visual.position.y;
            float reachUp = Mathf.InverseLerp(1.65f,2.23f,height);
            var hips = attackBones["Hips"];
            // Keep the planted legs behind the sill while the shoulders reach over it.
            hips.position += (-visual.forward*(.025f*pull + .09f*reachUp) + Vector3.up*(.19f*reachUp))*grip;
            TurnBone("Spine",visual.right,(Mathf.Lerp(26,14,reachUp)-10*pull)*grip);
            TurnBone("Head",visual.right,-15f*grip);
            TurnBone("Spine",Vector3.up,prySide*5*pull*grip);
            foreach (var side in WindowSides)
            {
                var arm = attackBones[side+"Arm"];
                float sign = Mathf.Sign(Vector3.Dot(arm.position-visual.position,visual.right));
                // The IK endpoint is inside the palm; leave room for the projecting fingers.
                shoulderRest[arm] = arm.localPosition;
                arm.position += visual.forward * (.10f*reachUp*grip);
                var target = grippedBoard.TransformPoint(sign*.115f+prySide*.024f,.08f,-.50f)
                    - grippedBoard.forward * (.145f - .028f*Mathf.Abs(grippedBoard.right.y));
                PoseLimb(arm,attackBones[side+"Forearm"],tips[side+"Forearm"],target,
                    visual.right*sign - Vector3.up*.45f,grip);
                var elbow = attackBones[side+"Forearm"];
                if (handSurface.TryGetValue(elbow, out var surface))
                {
                    // Seat the nearest fingertip on the actual moving plank, including its slope.
                    Vector3 correction = Vector3.zero;
                    float best = float.PositiveInfinity;
                    var toBoard = grippedBoard.worldToLocalMatrix * elbow.localToWorldMatrix;
                    foreach (var point in surface)
                    {
                        var p = toBoard.MultiplyPoint3x4(point);
                        var contact = new Vector3(Mathf.Clamp(p.x,-.48f,.48f),Mathf.Clamp(p.y,-.46f,.46f),-.51f);
                        var offset = grippedBoard.TransformVector(contact-p);
                        if (offset.sqrMagnitude < best) { best = offset.sqrMagnitude; correction = offset; }
                    }
                    arm.position += correction * grip;
                }
            }
        }

        Transform crawlerSill;
        float climbTime;

        Vector3 climbLanding;
        internal void SetCrawlerClimb(float t, Transform sill, Vector3 landing = default)
        {
            // Freeze the looping stride while the limbs carry weight over the ledge.
            if (cycle != null && sill)
                cycle.speed = 1f - Phase(t,.06f,.18f) + Phase(t,.83f,.95f);
            climbLanding = landing;
            crawlerSill = sill;
            climbTime = t;
        }

        void ApplyCrawlerClimb()
        {
            float t = climbTime;
            Vector3 right = crawlerSill.right, forward = crawlerSill.forward;
            float load = Phase(t,.21f,.32f) - Phase(t,.34f,.56f);
            TurnBone("Spine", right, 15f * load - 9f * (Phase(t,.34f,.49f)-Phase(t,.62f,.75f)));
            TurnBone("Head", right, -12f * load);
            foreach (var side in WindowSides)
            {
                bool first = side == "L";
                float delay = first ? 0 : .065f;
                float grip = Phase(t,.09f+delay,.23f+delay) - Phase(t,.51f+delay,.64f+delay);
                var arm = attackBones[side+"Arm"];
                var elbow = attackBones[side+"Forearm"];
                float sign = Mathf.Sign(Vector3.Dot(arm.position-visual.position,right));
                if (grip > 0 && handSurface.TryGetValue(elbow,out var points) && points.Length > 0)
                {
                    // Use the actual crawler fingertips, rather than the upright rig wrist offset.
                    Vector3 tip = points[0];
                    foreach (Vector3 v in points)
                        if (v.sqrMagnitude > tip.sqrMagnitude) tip = v;
                    Vector3 gripPoint = crawlerSill.TransformPoint(sign*.25f,.5f,first?.12f:-.12f);
                    Vector3 goal = gripPoint + Vector3.up*(.014f+.21f*(1-grip));
                    PoseLimb(arm,elbow,tip,goal,right*sign*.6f+Vector3.up,grip);
                    // Seat the lowest fingertip on the lip and keep the palm stationary under load.
                    Vector3 lowest = elbow.TransformPoint(tip);
                    foreach (var v in points)
                    {
                        var p = elbow.TransformPoint(v);
                        if (p.y < lowest.y) lowest = p;
                    }
                    shoulderRest[arm] = arm.localPosition;
                    arm.position += Vector3.ClampMagnitude(goal-lowest,.32f)*grip;
                }
                if (t < .67f && handSurface.TryGetValue(elbow,out var fingertips))
                {
                    // Sweep the hand over the back edge before lowering it onto the sill.
                    float lift = 0, retreat = 0;
                    Vector3 lip = crawlerSill.TransformPoint(0,.5f,0);
                    foreach (var v in fingertips)
                    {
                        Vector3 d = elbow.TransformPoint(v) - lip;
                        float depth = Vector3.Dot(d, forward);
                        if (depth <= -.19f || d.y >= .006f) continue;
                        lift = Mathf.Max(lift,.006f-d.y);
                        retreat = Mathf.Max(retreat,depth+.19f);
                    }
                    if (lift > 0)
                    {
                        if (!shoulderRest.ContainsKey(arm)) shoulderRest[arm] = arm.localPosition;
                        arm.position += t < .24f && retreat < lift ? -forward*retreat : Vector3.up*lift;
                    }
                }
                float brace = Phase(t,.52f+delay,.64f+delay) - Phase(t,.78f+delay,.88f+delay);
                if (brace > 0 && handSurface.TryGetValue(elbow,out var pads) && pads.Length > 0)
                {
                    Vector3 pad = pads[0];
                    foreach (var v in pads)
                        if (v.sqrMagnitude > pad.sqrMagnitude) pad = v;
                    Vector3 ground = crawlerSill.position + right*(sign*.42f) + forward*(first?1.72f:1.98f);
                    ground.y = climbLanding.y + .016f;
                    PoseLimb(arm,elbow,pad,ground,right*sign + Vector3.up*.25f,brace);
                    Vector3 bottom = elbow.TransformPoint(pad);
                    foreach (var v in pads)
                    {
                        Vector3 p = elbow.TransformPoint(v);
                        if (p.y < bottom.y) bottom = p;
                    }
                    if (!shoulderRest.ContainsKey(arm)) shoulderRest[arm] = arm.localPosition;
                    arm.position += Vector3.ClampMagnitude(ground-bottom,.22f)*brace;
                }
                float step = Phase(t,.48f+delay,.59f+delay) - Phase(t,.65f+delay,.79f+delay);
                TurnBone(side+"Thigh",right,-27f*step);
                TurnBone(side+"Shin",right,43f*step);
            }
        }

        void ApplyWindowPose()
        {
            float t = windowPose;
            float lean = Phase(t,.08f,.32f) - Phase(t,.59f,.89f);
            TurnBone("Spine", visual.right, 76 * lean);
            TurnBone("Head", visual.right, -24 * lean);
            foreach (var side in WindowSides)
            {
                bool lead = side == "L";
                var arm = attackBones[side + "Arm"];
                float sign = Mathf.Sign(Vector3.Dot(arm.position - visual.position, visual.right));
                Vector3 palm = sillTop + visual.right * (.38f * sign) + Vector3.up * (.14f + .21f*(1-Phase(t,.18f,.25f)));
                float plant = Phase(t,.065f,.22f) - Phase(t,lead?.43f:.49f,lead?.55f:.62f);
                PoseLimb(arm,attackBones[side+"Forearm"],tips[side+"Forearm"],palm,
                    visual.right * sign - visual.forward, plant);
                float start = lead ? .27f : .47f;
                float rise = lead ? Phase(t,start,start+.17f) : Phase(t,.33f,.48f);
                float cross = Phase(t,start+.10f,start+.39f);
                float drop = Phase(t,start+.34f,start+.49f);
                Vector3 foot = sillTop + visual.right * (.16f*sign)
                    + visual.forward * Mathf.Lerp(lead?-.49f:-.67f,lead?.81f:.95f,cross)
                    + Vector3.up * (-.72f + 1.12f*(rise-drop));
                PoseLimb(attackBones[side+"Thigh"],attackBones[side+"Shin"],tips[side+"Shin"],
                    foot,Vector3.Lerp(-visual.forward,visual.forward,cross) + .44f*sign*visual.right,
                    Phase(t,.15f,.29f) - Phase(t,lead?.79f:.91f,lead?.95f:1f));
            }
        }

        static readonly string[] WindowSides = { "L", "R" };
        static void PoseLimb(Transform upper, Transform lower, Vector3 tipLocal, Vector3 goal, Vector3 pole, float weight)
        {
            if (weight <= 0) return;
            Vector3 end = lower.TransformPoint(tipLocal);
            Vector3 delta = Vector3.Lerp(end,goal,weight) - upper.position;
            float a = Vector3.Distance(upper.position,lower.position), b = Vector3.Distance(lower.position,end);
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a-b)+.0001f, a+b-.0001f);
            Vector3 axis = delta.normalized;
            float along = (a*a-b*b+d*d)/(2*d);
            Vector3 bend = Vector3.ProjectOnPlane(pole,axis).normalized;
            Vector3 joint = upper.position + axis*along + bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation = Quaternion.FromToRotation(lower.position-upper.position,joint-upper.position)*upper.rotation;
            lower.rotation = Quaternion.FromToRotation(lower.TransformVector(tipLocal),upper.position+axis*d-lower.position)*lower.rotation;
        }

        void ApplyAttackPose()
        {
            if (!attackArm || !attackForearm || !attackBones.TryGetValue("Hips", out var hips)) return;
            foreach (var entry in attackBones) baseRotations[entry.Key] = entry.Value.localRotation;
            hipBase = hips.localPosition;
            attackPoseApplied = true;
            float p = attackProgress;
            float raise = Mathf.SmoothStep(0, 1, p / .37f);
            float swing = Mathf.SmoothStep(0, 1, (p - .37f) / .15f);
            float recover = 1 - Mathf.SmoothStep(0, 1, (p - .60f) / .40f);
            float load = raise * (1 - swing);
            float lunge = swing * recover;
            Vector3 forward = visual.forward, right = visual.right, up = Vector3.up;
            float armSide = Mathf.Sign(Vector3.Dot(attackArm.position - hips.position, right));
            hips.position += forward * (.39f * lunge - .07f * load) - up * (.12f * load + .075f * lunge);
            TurnBone("Hips", up, armSide * (20 * load - 24 * lunge));
            TurnBone("Spine", up, armSide * (33 * load - 40 * lunge));
            TurnBone("Spine", right, -19 * load + 39 * lunge);
            TurnBone("Head", right, 8 * load - 13 * lunge);
            TurnBone("LThigh", right, -12 * load - 23 * lunge);
            TurnBone("RThigh", right, -10 * load + 16 * lunge);
            TurnBone("LShin", right, 39 * load + 21 * lunge);
            TurnBone("RShin", right, 35 * load + 9 * lunge);
            TurnBone("LArm", right, -47 * load + 42 * lunge);
            TurnBone("LForearm", right, -18 * load);
            // Aim using joint positions so FBX bone-axis conversion does not reverse the swing.
            Vector3 windup = -forward * .65f + right * armSide * .8f + up * 1.1f;
            Vector3 strike = forward * 1.2f - right * armSide * .70f - up * .42f;
            Vector3 direction = Vector3.Slerp(windup.normalized, strike.normalized, swing);
            Quaternion aimed = Quaternion.FromToRotation(attackForearm.position - attackArm.position, direction) * attackArm.rotation;
            attackArm.rotation = Quaternion.Slerp(attackArm.rotation, aimed, raise * recover);
            attackForearm.rotation = Quaternion.AngleAxis(-35 * raise * (1 - swing) * recover, visual.right) * attackForearm.rotation;
        }

        public void Die(Vector3 impactDirection = default, float pushScale = 1f)
        {
            if (dying) return;
            EndAttack();
            dying = true;
            if (runnerEyes) runnerEyes.SetActive(false);
            if (walk) walk.enabled = false; // Freeze the current stride before toppling.
            if (!visual) { Destroy(gameObject); return; }
            StartCoroutine(FallAndFade(impactDirection, pushScale));
        }

        IEnumerator FallAndFade(Vector3 impactDirection, float pushScale)
        {
            MainStageZombieRagdoll.Release(visual, transform, impactDirection, pushScale);
            // Start the five-second hold after the initial fall has settled.
            var bodies = GetComponentsInChildren<Rigidbody>();
            float quietTime = 0f;
            for (float elapsed = 0f; elapsed < 2.5f && quietTime < .15f; elapsed += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                bool quiet = System.Array.TrueForAll(bodies, body => body.linearVelocity.sqrMagnitude < .04f);
                quietTime = quiet ? quietTime + Time.fixedDeltaTime : 0f;
            }
            yield return new WaitForSeconds(5f);

            // Instance materials only on this corpse; living zombies retain opaque materials.
            foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                foreach (var mat in renderer.materials)
                {
                    mat.SetFloat("_Surface", 1);
                    mat.SetFloat("_Blend", 0);
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.SetShaderPassEnabled("DepthOnly", false);
                    mat.renderQueue = (int)RenderQueue.Transparent;
                    corpseMaterials.Add(mat);
                }
            }
            const float fadeSeconds = 1.5f;
            for (float elapsed = 0; elapsed < fadeSeconds; elapsed += Time.deltaTime)
            {
                float alpha = 1 - Mathf.SmoothStep(0, 1, elapsed / fadeSeconds);
                foreach (var mat in corpseMaterials)
                {
                    Color color = mat.GetColor("_BaseColor");
                    color.a = alpha;
                    mat.SetColor("_BaseColor", color);
                    if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (shell) Destroy(shell);
            if (eyeGlow) Destroy(eyeGlow);
            if (eyeTrail) Destroy(eyeTrail);
            foreach (var mat in corpseMaterials) if (mat) Destroy(mat);
        }
    }
}
