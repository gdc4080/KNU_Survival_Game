using UnityEngine;
using UnityEngine.AI;

namespace MainStage
{
    public sealed class MainStageBoxEnemy : MonoBehaviour
    {
        [SerializeField, Min(1)] int hitsRemaining = 6;
        [SerializeField] bool canPounce;
        public bool IsRunner { get; private set; }
        internal void MakeRunner()
        {
            if (IsRunner || canPounce) return;
            IsRunner = true;
            agent.speed = ChaseSpeed;
            agent.acceleration = Mathf.Max(agent.acceleration, 26f);
            motion.EnableRunner();
        }
        float ChaseSpeed => IsRunner ? 7.5f : player.walkSpeed * (canPounce ? 1.44f : 1.2f);
        int AttackDamage => canPounce ? 2 : 1;
        const float Windup = .42f, Landing = .38f;
        bool pouncing, pounceHit;
        float flightTime, nextPounce, pounceStart, floorOffset, travel;
        Vector3 launch, heading;
        MainStagePlayer player;
        CharacterController controller;
        BoxCollider hull;
        MainStageZombieMotion motion;
        bool attacking, damageApplied;
        float attackStarted, nextAttack;
        const float AttackDuration = .82f;
        const float ImpactTime = AttackDuration * .50f;
        const float SwingStartRange = 1.8f;
        const float StrikeReach = 2.38f;
        const float SwingSpeedFraction = .68f;
        NavMeshAgent agent;
        float nextPath, strideDistance, playerStopDistance;
        float TurretStopDistance => canPounce ? 1.98f : 1.35f;
        AudioSource voice, footsteps;
        AudioClip moanLow, moanRasp, roar, deathGroan, strain;
        float nextMoan;
        AudioClip leftStep, rightStep, lunge;
        bool leftFoot;

        void Awake()
        {
            player = FindAnyObjectByType<MainStagePlayer>();
            if (player) controller = player.GetComponent<CharacterController>();
            hull = GetComponent<BoxCollider>();
            agent = GetComponent<NavMeshAgent>();
            if (agent) playerStopDistance = agent.stoppingDistance;
            if (agent && player) agent.speed = ChaseSpeed;
            motion = GetComponent<MainStageZombieMotion>();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.dopplerLevel = 0f;
            voice.minDistance = 1.5f;
            voice.maxDistance = 24f;
            footsteps = gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake = false;
            footsteps.volume = .4f;
            footsteps.spatialBlend = voice.spatialBlend;
            footsteps.dopplerLevel = voice.dopplerLevel;
            footsteps.minDistance = voice.minDistance;
            footsteps.maxDistance = voice.maxDistance;
            moanLow = Resources.Load<AudioClip>("ZombieMoanLow");
            moanRasp = Resources.Load<AudioClip>("ZombieMoanRasp");
            roar = Resources.Load<AudioClip>("ZombieRoar");
            strain = Resources.Load<AudioClip>("ZombieStrain");
            deathGroan = Resources.Load<AudioClip>("ZombieDeath");
            nextMoan = Time.time + Random.Range(.8f, 4.2f);
            leftStep = Resources.Load<AudioClip>("ZombieShuffle1");
            rightStep = Resources.Load<AudioClip>("ZombieShuffle2");
            lunge = Resources.Load<AudioClip>("ZombieLunge");
            strideDistance = Random.Range(0f, 1.2f);
        }

        internal void StrainAtBoard()
        {
            voice.clip = strain;
            voice.pitch = Random.Range(.92f, 1.01f);
            voice.volume = .32f;
            voice.Play();
        }

        void Update()
        {
            if (hitsRemaining <= 0 || !agent || !agent.enabled || !agent.isOnNavMesh) return;
            if (!player || player.Health == 0)
            {
                if (pouncing) FinishPounce();
                agent.isStopped = true;
                attacking = false;
                if (motion) motion.EndAttack();
                return;
            }
            if (pouncing) { AdvancePounce(); return; }
            if (!ReferenceEquals(turret, null) && (!turret || !turret.isActiveAndEnabled))
            {
                ReleaseTurret();
                attacking = false;
                agent.speed = ChaseSpeed;
                if (motion) motion.EndAttack();
                nextPath = 0;
            }
            TrackTarget();
            agent.isStopped = turret && HoldTurretRange();
            if (canPounce && !attacking && !turret && Time.time >= nextPounce && TryPounce()) return;

            if (attacking)
            {
                float elapsed = Time.time - attackStarted;
                if (motion) motion.SetAttackPose(elapsed / AttackDuration, AimPoint - transform.position);
                if (!damageApplied && elapsed >= ImpactTime)
                {
                    damageApplied = true;
                    if (InAttackRange(StrikeReach) && ClearStrike())
                    {
                        if (turret) turret.TakeStrike(AttackDamage);
                        else player.TakeContactDamage(AttackDamage, transform.position);
                    }
                }
                if (elapsed >= AttackDuration)
                {
                    agent.speed = ChaseSpeed;
                    attacking = false;
                    nextAttack = Time.time + .25f;
                    if (motion) motion.EndAttack();
                }
                return;
            }
            if (InAttackRange(turret ? TurretStopDistance + .18f : SwingStartRange) && ClearStrike())
            {
                if (Time.time >= nextAttack)
                {
                    agent.speed = ChaseSpeed * SwingSpeedFraction;
                    attacking = true;
                    damageApplied = false;
                    attackStarted = Time.time;
                    voice.pitch = Random.Range(.92f, 1.06f);
                    voice.Stop();
                    voice.clip = roar;
                    voice.volume = .30f;
                    voice.Play();
                    footsteps.PlayOneShot(lunge, .18f);
                    nextMoan = Time.time + Random.Range(4f, 8f);
                    if (motion) motion.SetAttackPose(0, AimPoint - transform.position);
                }
                return;
            }
            if (Time.time >= nextMoan && !voice.isPlaying)
            {
                voice.pitch = Random.Range(.88f, 1.07f);
                voice.clip = Random.value < .5f ? moanLow : moanRasp;
                voice.volume = .18f;
                voice.Play();
                nextMoan = Time.time + Random.Range(4f, 8f);
            }
            strideDistance += agent.velocity.magnitude * Time.deltaTime;
            if (strideDistance >= 1.25f)
            {
                strideDistance %= 1.25f;
                leftFoot = !leftFoot;
                footsteps.pitch = Random.Range(.91f, 1.08f);
                footsteps.PlayOneShot(leftFoot ? leftStep : rightStep, .42f);
            }
        }

        bool TryPounce()
        {
            if (!InAttackRange(12f) || !ClearStrike() || player.InCutscene) return false;
            Vector3 delta = Vector3.ProjectOnPlane(AimPoint - transform.position, Vector3.up);
            if (delta.sqrMagnitude < .01f) return false;
            heading = delta.normalized;
            float approach = Mathf.Max(0f, delta.magnitude - .85f);
            travel = approach * 2f;
            launch = transform.position;
            if (agent.Raycast(launch + heading * approach, out _) || ObstacleAhead(approach)) return false;
            if (agent.Raycast(launch + heading * travel, out var edge))
                travel = Mathf.Clamp(Vector3.Dot(edge.position - launch, heading), 0f, travel);
            flightTime = Mathf.Clamp(travel / 16f, .68f, 1.18f);
            floorOffset = agent.baseOffset;
            agent.ResetPath();
            agent.isStopped = true;
            pounceStart = Time.time;
            nextPounce = pounceStart + 10f;
            pouncing = true;
            pounceHit = false;
            voice.PlayOneShot(roar,.3f);
            motion.SetPouncePose(0, heading);
            return true;
        }

        bool ObstacleAhead(float distance)
        {
            if (distance <= .001f) return false;
            foreach (var hit in Physics.BoxCastAll(transform.position, hull.size * .45f, heading,
                transform.rotation, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(player.transform)) return true;
            return false;
        }

        void AdvancePounce()
        {
            float age = Time.time - pounceStart;
            float t = Mathf.Clamp01((age - Windup) / flightTime);
            if (t > 0)
            {
                float step = Mathf.Max(0, travel * Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .35f) - Vector3.Dot(transform.position - launch, heading));
                if (ObstacleAhead(step)) travel = Mathf.Max(0,Vector3.Dot(transform.position-launch,heading));
                else if (step > 0) agent.Move(heading * step);
                agent.baseOffset = floorOffset + .46f * 4f * t * (1f-t);
                if (!pounceHit && age <= Windup + flightTime + .05f && InAttackRange(1.65f) && ClearStrike())
                {
                    player.TakeContactDamage(AttackDamage, transform.position);
                    pounceHit = true;
                }
            }
            float poseTime = age < Windup ? .36f * age / Windup :
                .36f + .46f * t + .30f * Mathf.Clamp01((age-Windup-flightTime)/Landing);
            motion.SetPouncePose(poseTime, heading);
            if (age >= Windup + flightTime + Landing) FinishPounce();
        }

        void FinishPounce()
        {
            pouncing = false;
            agent.baseOffset = floorOffset;
            motion.SetPouncePose(-1, heading);
            nextAttack = Time.time + .35f;
            nextPath = 0;
        }
        MainStageTurret turret;
        Vector3 AimPoint => turret ? turret.transform.TransformPoint(Vector3.up * MainStageTurret.PivotHeight) :
            controller.transform.TransformPoint(controller.center);

        void ReleaseTurret()
        {
            if (turret) turret.Pursuers--;
            turret = null;
            if (agent) agent.stoppingDistance = playerStopDistance;
        }

        void OnDisable() => ReleaseTurret();

        void TrackTarget()
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + (attacking ? .08f : .15f);
            if (!attacking && !turret)
            {
                foreach (var deployed in MainStageTurret.Deployed)
                {
                    if (deployed.Pursuers >= 2 || (deployed.transform.position - transform.position).sqrMagnitude > 225f) continue;
                    var path = new NavMeshPath();
                    if (!agent.CalculatePath(deployed.transform.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    agent.stoppingDistance = .05f;
                    turret = deployed;
                    turret.Pursuers++;
                    break;
                }
            }
            Vector3 destination = turret ? turret.transform.position : player.transform.position;
            if (turret)
            {
                Vector3 approach = Vector3.ProjectOnPlane(transform.position - destination, Vector3.up);
                if (!agent.Raycast(destination, out _))
                    destination += approach.normalized * TurretStopDistance;
            }
            if (NavMesh.SamplePosition(destination, out var target, 2f, agent.areaMask))
                agent.SetDestination(target.position);
        }

        internal int ShotDamage(Ray ray) => motion && motion.HeadIntersects(ray) ? 2 : 1;
        public void Hit(Ray ray) => ApplyDamage(ShotDamage(ray), ray.direction);

        public void Hit() => ApplyDamage(1, Vector3.zero);

        internal void ApplyDamage(int amount, Vector3 impactDirection, float pushScale = 1f)
        {
            if (hitsRemaining <= 0) return;
            hitsRemaining -= amount;
            if (hitsRemaining > 0) return;
            ReleaseTurret();
            if (player && amount != int.MaxValue)
                player.GetComponent<MainStageTurretInventory>()?.RewardKill();
            // Disable gameplay immediately; keep the visual alive for its death sequence.
            if (agent)
            {
                if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
                agent.enabled = false;
            }
            voice.Stop();
            footsteps.Stop();
            voice.clip = deathGroan;
            voice.volume = .36f;
            voice.pitch = Random.Range(.94f, 1.04f);
            voice.Play();
            if (hull) hull.enabled = false;
            if (motion) motion.Die(impactDirection, pushScale);
            else Destroy(gameObject);
        }

        bool HoldTurretRange()
        {
            if (!InAttackRange(TurretStopDistance + .08f) || !ClearStrike()) return false;
            Vector3 away = Vector3.ProjectOnPlane(transform.position - turret.transform.position, Vector3.up);
            float correction = TurretStopDistance - away.magnitude;
            if (correction > .001f)
            {
                Vector3 direction = away.sqrMagnitude > .0001f ? away.normalized : -transform.forward;
                agent.Move(direction * correction);
            }
            return true;
        }

        bool InAttackRange(float range)
        {
            if (!turret && (!controller || !controller.enabled || !player || player.Health == 0)) return false;
            Vector3 center = AimPoint;
            Vector3 delta = center - transform.position;
            return Mathf.Abs(delta.y) < 1.2f && new Vector2(delta.x, delta.z).sqrMagnitude <= range * range;
        }

        bool ClearStrike()
        {
            Vector3 origin = transform.position + Vector3.up * .35f;
            Vector3 delta = AimPoint - origin;
            // Do not hit through walls or props; ignore our own hull and the target.
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(turret ? turret.transform : player.transform)) continue;
                return false;
            }
            if (attacking && motion && motion.visual)
            {
                delta.y = 0;
                return Vector3.Dot(motion.visual.forward, delta.normalized) > .45f;
            }
            return true;
        }
    }
}
