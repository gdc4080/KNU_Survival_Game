using UnityEngine;
using UnityEngine.AI;

namespace MainStage
{
    public sealed class MainStageBoxEnemy : MonoBehaviour
    {
        [SerializeField, Min(1)] int hitsRemaining = 6;
        [SerializeField] bool canPounce;
        public bool IsRunner { get; private set; }
        bool bomber, charging;
        float chargeStart;
        const float FuseTime = SlamImpact * .5f;
        const float BlastRadius = MainStageShockwave.Radius * .5f;
        internal void MakeRunner(bool explosive = false)
        {
            if (IsRunner || canPounce) return;
            IsRunner = true;
            agent.speed = ChaseSpeed;
            agent.acceleration = Mathf.Max(agent.acceleration, 26f);
            bomber = explosive;
            motion.EnableRunner(explosive);
        }
        float ChaseSpeed => IsRunner ? 7.5f : canPounce ? player.runSpeed * .95f : player.walkSpeed * 1.2f;
        int AttackDamage => canPounce ? 2 : 1;
        const float PounceDistance = 16f, PounceSpeed = 36f;
        const float PounceHalfWidth = 1.65f * 1.5f;
        const float Windup = SlamImpact, Landing = .38f;
        bool pouncing, pounceHit, landed;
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
                if (slamming) EndSlam();
                agent.isStopped = true;
                attacking = false;
                if (motion) motion.EndAttack();
                return;
            }
            if (slamming) { AdvanceSlam(); return; }
            if (pouncing) { AdvancePounce(); return; }
            if (!ReferenceEquals(turret, null) && (!turret || !turret.isActiveAndEnabled || turret.Broken))
            {
                ReleaseTurret();
                attacking = false;
                agent.speed = ChaseSpeed;
                if (motion) motion.EndAttack();
                nextPath = 0;
            }
            if (!charging) TrackTarget();
            if (bomber && (charging || (!player.InCutscene && InAttackRange(3f) && ClearStrike())))
            {
                if (!charging)
                {
                    charging = true;
                    chargeStart = Time.time;
                    agent.isStopped = true;
                    agent.ResetPath();
                    slamFloor = transform.position - Vector3.up * agent.baseOffset;
                    warning = MainStageShockwave.Warn(slamFloor, transform, player.transform, BlastRadius);
                    voice.Stop();
                    voice.clip = Resources.Load<AudioClip>("BomberShriek");
                    voice.volume = .52f;
                    voice.pitch = 1;
                    voice.Play();
                }
                float charge = (Time.time - chargeStart) / FuseTime;
                if (warning) warning.SetCharge(charge);
                motion.PulseBomb(charge);
                if (charge >= 1)
                {
                    MainStageShockwave.Emit(slamFloor, transform, player, 2, BlastRadius,
                        player.GetComponent<MainStageTurretInventory>().Shelter, turretDamage: 3);
                    ApplyDamage(int.MaxValue, Vector3.up);
                }
                return;
            }
            agent.isStopped = ShelterTarget ? InAttackRange(1.42f) && ClearStrike() : turret && HoldTurretRange();
            if (!ShelterTarget && canPounce && !attacking && !player.InCutscene && Time.time >= nextAttack)
            {
                if (Time.time >= nextSlam && InAttackRange(7.6f) && ClearStrike())
                {
                    BeginSlam();
                    return;
                }
                if (!ShelterTarget && !turret && Time.time >= nextPounce && !InAttackRange(2f) && TryPounce()) return;
            }

            if (attacking)
            {
                float elapsed = Time.time - attackStarted;
                if (motion) motion.SetAttackPose(elapsed / AttackDuration, AimPoint - transform.position);
                if (!damageApplied && elapsed >= ImpactTime)
                {
                    damageApplied = true;
                    ResolveStrike();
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
            if (!bomber && InAttackRange(turret ? TurretStopDistance + .18f : SwingStartRange) && ClearStrike())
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

        const float SlamImpact = 1.64f;
        MainStageShockwave warning;
        void ClearWarning()
        {
            if (!warning) return;
            warning.gameObject.SetActive(false);
            Destroy(warning.gameObject);
            warning = null;
        }
        bool slamming, slammed;
        float slamStart, nextSlam;
        Vector3 slamFloor;

        void BeginSlam()
        {
            slamming = true;
            slammed = false;
            slamStart = Time.time;
            nextSlam = slamStart + 8f;
            agent.isStopped = true;
            agent.ResetPath();
            heading = Vector3.ProjectOnPlane(AimPoint-transform.position, Vector3.up).normalized;
            if (heading.sqrMagnitude < .01f) heading = motion.visual.forward;
            slamFloor = transform.position - Vector3.up * agent.baseOffset;
            warning = MainStageShockwave.Warn(slamFloor, transform, player.transform);
            voice.PlayOneShot(strain, .55f);
            motion.SetSlam(0, heading, slamFloor);
        }

        void AdvanceSlam()
        {
            float age = Time.time - slamStart;
            motion.SetSlam(age / SlamImpact, heading, slamFloor);
            if (warning) warning.SetCharge(age / SlamImpact);
            if (!slammed && age >= SlamImpact)
            {
                slammed = true;
                ClearWarning();
                MainStageShockwave.Emit(slamFloor, transform, player, AttackDamage, turretDamage: 3);
            }
            if (age >= SlamImpact + .67f) EndSlam();
        }

        void EndSlam()
        {
            slamming = false;
            ClearWarning();
            motion.SetSlam(-1, heading, slamFloor);
            agent.isStopped = false;
            nextPath = 0;
            nextAttack = Time.time + .45f;
        }

        bool TryPounce()
        {
            if (!InAttackRange(12f) || !ClearStrike() || player.InCutscene) return false;
            Vector3 delta = Vector3.ProjectOnPlane(AimPoint - transform.position, Vector3.up);
            if (delta.sqrMagnitude < .01f) return false;
            heading = delta.normalized;
            float approach = Mathf.Max(0f, delta.magnitude - .85f);
            travel = PounceDistance;
            launch = transform.position;
            if (agent.Raycast(launch + heading * travel, out var edge))
                travel = Mathf.Clamp(Vector3.Dot(edge.position - launch, heading), 0f, travel);
            travel = ClearPounceDistance(launch, travel);
            if (travel < approach) return false;
            flightTime = travel / PounceSpeed;
            floorOffset = agent.baseOffset;
            agent.ResetPath();
            agent.isStopped = true;
            pounceStart = Time.time;
            nextPounce = pounceStart + 10f;
            pouncing = true;
            landed = pounceHit = false;
            warning = MainStageShockwave.WarnLane(launch - Vector3.up * floorOffset, heading, travel, PounceHalfWidth);
            voice.PlayOneShot(roar,.3f);
            motion.SetPouncePose(0, heading);
            return true;
        }

        float ClearPounceDistance(Vector3 origin, float distance)
        {
            // Only the torso blocks travel. The outstretched arms still deal damage.
            Vector3 half = hull.size * .45f;
            half.x = Mathf.Min(.18f, half.x * .5f);
            foreach (var hit in Physics.BoxCastAll(origin, half, heading, Quaternion.LookRotation(heading),
                distance + .03f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(player.transform)) continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - .03f));
            }
            return distance;
        }
        void AdvancePounce()
        {
            float age = Time.time - pounceStart;
            if (warning)
            {
                warning.SetCharge(age / Windup);
                if (age >= Windup) ClearWarning();
            }
            float t = Mathf.Clamp01((age - Windup) / flightTime);
            if (t > 0 && !landed)
            {
                landed = t >= 1;
                float previous = Vector3.Dot(transform.position - launch, heading);
                float step = Mathf.Max(0, travel * Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .35f) - previous);
                float clear = step > 0 ? ClearPounceDistance(transform.position, step) : 0;
                if (clear < step)
                {
                    step = clear;
                    travel = Mathf.Max(0, previous + step);
                }
                if (step > 0) agent.Move(heading * step);
                agent.baseOffset = floorOffset + .46f * 4f * t * (1f-t);
                // Sweep the forward contact zone, including the final flight frame.
                Vector3 offset = AimPoint - launch;
                float along = Vector3.Dot(offset, heading);
                float lateral = Vector3.Dot(offset, Vector3.Cross(Vector3.up, heading));
                if (!pounceHit && controller && controller.enabled && Mathf.Abs(AimPoint.y-transform.position.y)<1.2f &&
                    along >= Mathf.Max(0, previous - 1.65f) && along <= Mathf.Min(travel, previous + step + 1.65f) &&
                    Mathf.Abs(lateral) <= PounceHalfWidth && ClearStrike())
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
            ClearWarning();
            pouncing = false;
            agent.baseOffset = floorOffset;
            motion.SetPouncePose(-1, heading);
            nextAttack = Time.time + .35f;
            nextPath = 0;
        }
        internal MainStageShelter AvailableShelter { private get; set; }
        MainStageShelter ShelterTarget;
        const int ShelterWeight = 1, TurretWeight = 3, PlayerWeight = 2;
        bool chosePreference, prefersTurret;
        MainStageShelter fallbackShelter;
        const float BaitRange = 5f, ReturnRange = 8f, CrawlerReturnRange = 12f;
        bool crawlerApproaching, crawlerReachedPlayer;
        bool chasingDefender, returnDecided;

        void UpdateShelterPursuit()
        {
            if (!fallbackShelter || turret || player.InCutscene) return;
            float distanceSq = (controller.transform.TransformPoint(controller.center) - transform.position).sqrMagnitude;
            float returnRange = canPounce ? CrawlerReturnRange : ReturnRange;
            if (crawlerApproaching)
            {
                // Spawn distance alone must never trigger a retreat.
                if (distanceSq >= returnRange * returnRange) return;
                crawlerApproaching = false;
            }
            if (distanceSq <= BaitRange * BaitRange)
            {
                returnDecided = false;
                if (canPounce) crawlerReachedPlayer = true;
                if (!ShelterTarget || !InAttackRange(StrikeReach)) return;
                chasingDefender = true;
                ShelterTarget = null;
                agent.stoppingDistance = playerStopDistance;
                if (attacking)
                {
                    attacking = false;
                    motion.EndAttack();
                    agent.speed = ChaseSpeed;
                    nextAttack = Mathf.Max(nextAttack, Time.time + .25f);
                }
            }
            else if (chasingDefender && !returnDecided && !attacking && distanceSq >= returnRange * returnRange)
            {
                // Decide once per retreat, not on every navigation refresh.
                returnDecided = true;
                if (canPounce || Random.value < .5f)
                {
                    chasingDefender = false;
                    ShelterTarget = fallbackShelter;
                    agent.stoppingDistance = .08f;
                }
            }
        }
        NavMeshPath turretPath;
        MainStageTurret turret;
        Vector3 AimPoint => ShelterTarget ? ShelterTarget.Face : turret ? turret.transform.TransformPoint(Vector3.up * MainStageTurret.PivotHeight) :
            controller.transform.TransformPoint(controller.center);

        void ReleaseTurret()
        {
            if (turret) turret.Pursuers--;
            turret = null;
            if (agent) agent.stoppingDistance = playerStopDistance;
        }

        void OnDisable() { ClearWarning(); ReleaseTurret(); }

        void TrackTarget()
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + (attacking ? .08f : .15f);
            // Roll once per enemy, so path refreshes do not constantly switch targets.
            if (!chosePreference)
            {
                chosePreference = true;
                int otherWeight = PlayerWeight + (AvailableShelter ? ShelterWeight : 0);
                prefersTurret = Random.Range(0, TurretWeight + otherWeight) < TurretWeight;
                if (canPounce && AvailableShelter)
                {
                    fallbackShelter = AvailableShelter;
                    crawlerApproaching = true;
                    chasingDefender = true;
                    agent.stoppingDistance = playerStopDistance;
                }
                else if (AvailableShelter && Random.Range(0, otherWeight) < ShelterWeight)
                    fallbackShelter = AvailableShelter;
            }
            UpdateShelterPursuit();
            if (!attacking && !turret && (!chasingDefender || (crawlerReachedPlayer && prefersTurret)) && !returnDecided)
            {
                if (!chasingDefender) ShelterTarget = fallbackShelter;
                if (prefersTurret)
                {
                    float best = float.PositiveInfinity;
                    foreach (var candidate in MainStageTurret.Deployed)
                    {
                        if (!candidate || candidate.Broken) continue;
                        float distance = (candidate.transform.position - transform.position).sqrMagnitude;
                        if (distance > 225f) continue;
                        float score = distance + candidate.Pursuers * 225f;
                        if (score >= best) continue;
                        turretPath ??= new NavMeshPath();
                        if (!agent.CalculatePath(candidate.transform.position, turretPath) ||
                            turretPath.status != NavMeshPathStatus.PathComplete) continue;
                        best = score;
                        turret = candidate;
                    }
                    if (turret)
                    {
                        ShelterTarget = null;
                        turret.Pursuers++;
                    }
                }
                agent.stoppingDistance = turret ? .05f : ShelterTarget ? .08f : playerStopDistance;
            }
            Vector3 destination = ShelterTarget ? ShelterTarget.Face + Vector3.back * 1.18f - Vector3.up * 1.1f : turret ? turret.transform.position : player.transform.position;
            if (turret)
            {
                Vector3 approach = Vector3.ProjectOnPlane(transform.position - destination, Vector3.up);
                if (!agent.Raycast(destination, out _))
                    destination += TurretApproach(approach) * TurretStopDistance;
            }
            if (NavMesh.SamplePosition(destination, out var target, 2f, agent.areaMask))
                agent.SetDestination(target.position);
        }

        internal int ShotDamage(Ray ray) => motion && motion.HeadIntersects(ray) ? 2 : 1;
        public void Hit(Ray ray) => ApplyDamage(ShotDamage(ray), ray.direction);

        public void Hit() => ApplyDamage(1, Vector3.zero);

        internal System.Action<MainStageBoxEnemy> OnCrawlerDeath;
        internal void ApplyDamage(int amount, Vector3 impactDirection, float pushScale = 1f)
        {
            if (hitsRemaining <= 0) return;
            hitsRemaining -= amount;
            if (hitsRemaining > 0) return;
            ClearWarning();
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
            if (bomber && charging && amount == int.MaxValue)
            {
                hull.enabled = false;
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            voice.clip = deathGroan;
            voice.volume = .36f;
            voice.pitch = Random.Range(.94f, 1.04f);
            voice.Play();
            if (hull) hull.enabled = false;
            OnCrawlerDeath?.Invoke(this);
            OnCrawlerDeath = null;
            if (motion) motion.Die(impactDirection, pushScale);
            else Destroy(gameObject);
        }

        Vector3 TurretApproach(Vector3 approach)
        {
            Vector3 direction = approach.sqrMagnitude > .0001f ? approach.normalized : -transform.forward;
            if (!canPounce || turret.Pursuers < 2) return direction;
            foreach (var other in FindObjectsByType<MainStageBoxEnemy>())
            {
                if (other == this || !other.canPounce || other.turret != turret) continue;
                Vector3 offset = Vector3.ProjectOnPlane(other.transform.position - turret.transform.position, Vector3.up);
                if (offset.magnitude > approach.magnitude + .1f) continue;
                if (Mathf.Abs(offset.magnitude - approach.magnitude) <= .1f && GetEntityId().GetHashCode() < other.GetEntityId().GetHashCode()) continue;
                if (Vector3.Angle(direction, offset) >= 58f) continue;
                float side = Vector3.Cross(offset, direction).y >= 0 ? 1f : -1f;
                for (int i = 0; i < 2; i++)
                {
                    Vector3 slot = Quaternion.AngleAxis((i == 0 ? side : -side) * 65f, Vector3.up) * offset.normalized;
                    Vector3 point = turret.transform.position + slot * TurretStopDistance;
                    if (NavMesh.SamplePosition(point, out var sample, .35f, agent.areaMask) && !agent.Raycast(sample.position, out _))
                        return slot;
                }
            }
            return direction;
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

        void ResolveStrike()
        {
            if (InAttackRange(StrikeReach) && ClearStrike())
            {
                if (ShelterTarget) ShelterTarget.Damage(AttackDamage);
                else if (turret) turret.TakeStrike(AttackDamage);
                else player.TakeContactDamage(AttackDamage, transform.position);
            }
        }

        bool ClearStrike()
        {
            Vector3 origin = transform.position + Vector3.up * .35f;
            Vector3 delta = AimPoint - origin;
            // A second crawler crowding the same turret is not cover.
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (canPounce && turret && hit.collider.GetComponentInParent<MainStageBoxEnemy>() is MainStageBoxEnemy ally &&
                    ally.canPounce && ally.turret == turret) continue;
                if (hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(ShelterTarget ? ShelterTarget.transform : turret ? turret.transform : player.transform)) continue;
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
