using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace MainStage
{
    public sealed class MainStageWindowWave : MonoBehaviour
    {
        public MainStageBoxEnemy template;
        public Transform sill;
        public Transform sideEntrance;

        public Transform[] boards;
        public int firstRound;
        public Transform signalLamp;
        const int MaxWaiting = 2;
        Renderer lens;
        Material litLens, darkLens;
        Light signalLight;
        bool showRound, victory;
        int round;
        const float SpawnDepth = 3.32f, VaultStart = 1.55f, WalkSpeed = 1.55f;
        readonly List<MainStageBoxEnemy> waiting = new List<MainStageBoxEnemy>();
        MainStageBoxEnemy leader;

        static bool Alive(MainStageBoxEnemy zombie) => zombie && zombie.GetComponent<BoxCollider>().enabled;

        const float ReinforcementSpeed = 1.3f;
        const float HoldSeconds = .65f / ReinforcementSpeed, InstallSeconds = .36f / ReinforcementSpeed;
        float deadline, hold, installStart;
        bool preparing, nearDoor, installing;
        int installed;
        MainStageTurretInventory builder;
        Vector3[] mounts;
        Quaternion[] angles;
        Canvas preparationHud;
        Text countdown, roundLabel, skipLabel, prompt;
        Image progressBar;
        Font promptFont;
        AudioSource woodSource;
        AudioClip creak, crack, boardSeat;
        bool seatPlayed;

        void Awake()
        {
            lens = signalLamp.Find("Amber lamp").GetComponent<Renderer>();
            litLens = lens.sharedMaterial;
            darkLens = signalLamp.Find("Dark iron").GetComponent<Renderer>().sharedMaterial;
            signalLight = signalLamp.GetComponentInChildren<Light>();
            SetSignal(firstRound == 1);
            var emitter = new GameObject("Barricade wood audio");
            emitter.transform.SetParent(transform, false);
            woodSource = emitter.AddComponent<AudioSource>();
            woodSource.playOnAwake = false;
            woodSource.spatialBlend = 1f;
            woodSource.minDistance = 2f;
            woodSource.dopplerLevel = 0f;
            boardSeat = Resources.Load<AudioClip>("BoardSeat");
            creak = Resources.Load<AudioClip>("BoardCreak");
            crack = Resources.Load<AudioClip>("BoardCrack");
            mounts = new Vector3[boards.Length];
            angles = new Quaternion[boards.Length];
            for (int i = 0; i < boards.Length; i++)
            {
                mounts[i] = boards[i].localPosition;
                angles[i] = boards[i].localRotation;
                boards[i].gameObject.SetActive(false);
            }
        }

        internal bool CanReinforce(MainStagePlayer player) => preparing && installed < boards.Length && InReach(player) && player.GetComponent<MainStageTurretInventory>().Boards > 0;

        bool InReach(MainStagePlayer player)
        {
            Vector3 local = transform.InverseTransformPoint(player.transform.position);
            return player.Health > 0 && local.z >= 0 && local.z <= 3f &&
                Mathf.Abs(local.x) <= 1.45f && local.y < 2.4f;
        }
        
        internal void PrepareFrame(MainStagePlayer player)
        {
            nearDoor = installing || CanReinforce(player);
            if (installed == boards.Length) return;
            Transform plank = boards[installed];
            if (!installing)
            {
                bool pressing = nearDoor && Cursor.lockState == CursorLockMode.Locked &&
                    Keyboard.current != null && Keyboard.current.eKey.isPressed;
                hold = pressing ? hold + Time.deltaTime : 0;
                if (hold < HoldSeconds || Time.time + InstallSeconds > deadline) return;
                hold = 0;
                builder = player.GetComponent<MainStageTurretInventory>();
                if (!builder || !builder.ReserveBoard()) return;
                installing = true;
                seatPlayed = false;
                installStart = Time.time;
            }
            float elapsed = Time.time - installStart;
            float animationTime = elapsed * ReinforcementSpeed;
            float drive = Mathf.Clamp01((animationTime - .14f) / .14f);
            float settle = Mathf.Clamp01((animationTime - .28f) / .08f);
            float gap = Mathf.Lerp(.34f, -.012f, drive * drive) + .012f * settle;
            plank.localPosition = mounts[installed] + Vector3.forward * gap +
                Vector3.up * (.05f * (1-drive));
            plank.localRotation = angles[installed] * Quaternion.Euler(0, 0, 5f*(1-drive));
            plank.gameObject.SetActive(true);
            if (drive >= 1f) PlayBoardSeat();
            if (elapsed >= InstallSeconds) FinishInstall();
        }

        void PlayBoardSeat()
        {
            if (seatPlayed) return;
            seatPlayed = true;
            woodSource.transform.position = boards[installed].position;
            woodSource.volume = .52f;
            woodSource.PlayOneShot(boardSeat, .7f);
        }

        void FinishInstall()
        {
            boards[installed].SetLocalPositionAndRotation(mounts[installed], angles[installed]);
            PlayBoardSeat();
            installed = NextMissingBoard();
            if (builder) builder.RecordReinforcement();
            builder = null;
            installing = false;
        }

        int NextMissingBoard()
        {
            int next = System.Array.FindIndex(boards, b => !b.gameObject.activeSelf);
            return next < 0 ? boards.Length : next;
        }

        internal void SetSignal(bool active)
        {
            lens.sharedMaterial = active ? litLens : darkLens;
            if (signalLight) signalLight.enabled = active;
        }

        internal void BeginPreparation(int number, float end)
        {
            round = number;
            deadline = end;
            installed = NextMissingBoard();
            nearDoor = false;
            hold = 0;
            preparing = true;
            showRound = firstRound == 1;
            SetSignal(firstRound <= number);
        }

        internal void EndPreparation()
        {
            if (installing) FinishInstall();
            preparing = false;
        }

        internal void CompleteRounds()
        {
            victory = true;
            SetSignal(false);
        }

        void LateUpdate()
        {
            if (MainStageMenu.BlocksGameplay || (!showRound && !(preparing && nearDoor && installed < boards.Length)))
            {
                if (preparationHud) preparationHud.enabled = false;
                return;
            }
            if (!preparationHud)
            {
                var root = new GameObject("Preparation HUD", typeof(Canvas), typeof(CanvasScaler));
                root.transform.SetParent(transform, false);
                preparationHud = root.GetComponent<Canvas>();
                preparationHud.renderMode = RenderMode.ScreenSpaceOverlay;
                preparationHud.sortingOrder = 100;
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920,1080);
                scaler.matchWidthOrHeight = .5f;
                promptFont = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR"},36);
                countdown = MakeLabel("Countdown", 1f, 975, 42);
                countdown.alignByGeometry = true;
                var banner = (RectTransform)countdown.transform.parent;
                banner.pivot = new Vector2(.5f, 1f);
                banner.sizeDelta = new Vector2(975, 78);
                banner.anchoredPosition = new Vector2(0, -8f);
                roundLabel = MakeBannerSide(banner, "Round", 0f);
                skipLabel = MakeBannerSide(banner, "Skip", 2f / 3f);
                skipLabel.text = "T  건너뛰기";
                prompt = MakeLabel("Reinforce", .38f, 350, 30);
                prompt.text = "E키를 꾹 눌러 보강하기";
                progressBar = new GameObject("Hold progress",typeof(Image)).GetComponent<Image>();
                var bar = progressBar.rectTransform;
                bar.SetParent(prompt.transform.parent,false);
                bar.anchorMin = Vector2.zero;
                bar.anchorMax = Vector2.right;
                bar.pivot = Vector2.zero;
                bar.sizeDelta = new Vector2(0,4);
                progressBar.color = new Color(1f,.82f,.38f);
            }
            preparationHud.enabled = true;
            countdown.transform.parent.gameObject.SetActive(showRound);
            if (showRound)
            {
                bool split = preparing && !victory;
                roundLabel.gameObject.SetActive(split);
                skipLabel.gameObject.SetActive(split);
                string roundText = $"라운드 {round}/{MainStageRounds.RoundCount}";
                roundLabel.text = roundText;
                countdown.text = victory ? $"{MainStageRounds.RoundCount}라운드 생존 완료" : split
                    ? $"준비 시간  {MainStageRounds.RemainingSeconds(deadline):00}초"
                    : roundText;
                var panel = (RectTransform)countdown.transform.parent;
                float width = split ? 975f : Mathf.Ceil(countdown.preferredWidth) + 56f;
                panel.sizeDelta = new Vector2(width, split ? 78f : 66f);
            }
            prompt.transform.parent.gameObject.SetActive(preparing && nearDoor && installed < boards.Length);
            progressBar.rectTransform.localScale = new Vector3(installing ? 1 : Mathf.Clamp01(hold/HoldSeconds),1,1);
        }

        Text MakeBannerSide(RectTransform banner, string title, float start)
        {
            var label = Instantiate(countdown, banner, false);
            label.name = title;
            label.rectTransform.anchorMin = new Vector2(start, 0);
            label.rectTransform.anchorMax = new Vector2(start + 1f / 3f, 1);
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        Text MakeLabel(string title, float height, float width, int size)
        {
            var panel = new GameObject(title,typeof(Image)).GetComponent<Image>();
            panel.rectTransform.SetParent(preparationHud.transform,false);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(.5f,height);
            panel.rectTransform.sizeDelta = new Vector2(width,60);
            panel.color = new Color(.035f,.045f,.05f,.84f);
            var label = new GameObject("Text",typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(panel.transform,false);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            label.font = promptFont;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            return label;
        }
        void OnDestroy() { if (promptFont) Destroy(promptFont); }

        internal IEnumerator SpawnWave(int quota, List<MainStageBoxEnemy> roundEnemies, int runners = 0, bool includeBomber = false,
            MainStageShelter shelter = null)
        {
            Vector3 floor = sill.position - Vector3.up * .82f;
            Vector3 spawn = floor - transform.forward * SpawnDepth + Vector3.up;
            int spawned = 0;
            MainStageBoxEnemy arriving = null;
            while (spawned < quota || waiting.Count > 0 || leader || Alive(arriving))
            {
                waiting.RemoveAll(z => !Alive(z));
                if (!leader && waiting.Count > 0)
                {
                    leader = waiting[0];
                    waiting.RemoveAt(0);
                    StartCoroutine(Lead(leader, floor));
                }
                Vector3 ahead = leader ? leader.transform.position : floor + Vector3.up;
                foreach (var zombie in waiting)
                {
                    Vector3 target = floor + Vector3.up - transform.forward * 1.75f;
                    float depthLimit = Vector3.Dot(target - ahead, transform.forward) + 1.38f;
                    target -= transform.forward * Mathf.Max(0, depthLimit);
                    var next = Vector3.MoveTowards(zombie.transform.position, target, WalkSpeed * Time.deltaTime);
                    zombie.GetComponent<MainStageZombieMotion>().SetPassageWalking((next-zombie.transform.position).sqrMagnitude > .000001f);
                    zombie.transform.position = next;
                    ahead = next;
                }
                if (Alive(arriving))
                {
                    var actor = arriving.transform;
                    actor.position = Vector3.MoveTowards(actor.position, spawn, WalkSpeed * Time.deltaTime);
                    float turn = 1f - Mathf.Clamp01(Vector3.Distance(actor.position, spawn) / .85f);
                    var facing = Quaternion.Slerp(sideEntrance.rotation, transform.rotation, turn);
                    actor.rotation = facing;
                    arriving.GetComponent<MainStageZombieMotion>().visual.rotation = facing;
                    if (actor.position == spawn)
                    {
                        waiting.Add(arriving);
                        arriving = null;
                        ahead = spawn;
                    }
                }
                if (!Alive(arriving) && spawned < quota && waiting.Count < MaxWaiting &&
                    Vector3.Dot(ahead - spawn, transform.forward) >= 1.38f)
                {
                    var heading = sideEntrance ? sideEntrance.rotation : transform.rotation;
                    var zombie = Instantiate(template, sideEntrance ? sideEntrance.position : spawn, heading);
                    zombie.GetComponent<NavMeshAgent>().enabled = false;
                    zombie.gameObject.SetActive(true);
                    var motion = zombie.GetComponent<MainStageZombieMotion>();
                    motion.visual.rotation = heading;
                    // Spread the runners across the queue, between regular enemies.
                    if ((spawned * runners + quota / 2) / quota != ((spawned + 1) * runners + quota / 2) / quota)
                        zombie.MakeRunner();
                    else if (includeBomber && spawned >= 1)
                    {
                        zombie.MakeRunner(true);
                        includeBomber = false;
                    }
                    if (sideEntrance)
                    {
                        arriving = zombie;
                        motion.SetPassageWalking(true);
                    }
                    else waiting.Add(zombie);
                    zombie.AvailableShelter = shelter;
                    roundEnemies.Add(zombie);
                    spawned++;
                }
                yield return null;
            }
        }

        IEnumerator Lead(MainStageBoxEnemy zombie, Vector3 floor)
        {
            yield return Enter(zombie, floor);
            leader = null;
        }

        IEnumerator Enter(MainStageBoxEnemy zombie, Vector3 floor)
        {
            Vector3 entry = sill.position, forward = transform.forward;
            var motion = zombie.GetComponent<MainStageZombieMotion>();
            var bounds = zombie.GetComponent<BoxCollider>();
            var agent = zombie.GetComponent<NavMeshAgent>();
            Vector3 hullSize = bounds.size;
            Vector3 hullCenter = bounds.center;
            bounds.center += Vector3.up * .23f;
            bounds.size = new Vector3(.68f, .55f, .44f);
            bool barricaded = System.Array.Exists(boards, board => board && board.gameObject.activeSelf);
            Vector3 approachEnd = floor - forward * (barricaded ? .74f : VaultStart) + Vector3.up;
            motion.SetPassageWalking(true);
            while (zombie.transform.position != approachEnd)
            {
                zombie.transform.position = Vector3.MoveTowards(zombie.transform.position, approachEnd, WalkSpeed * Time.deltaTime);
                yield return null;
                if (!Alive(zombie)) yield break;
            }
            foreach (var board in boards)
            {
                if (!board || !board.gameObject.activeSelf) continue;
                yield return Pry(zombie, motion, board);
                if (!Alive(zombie)) yield break;
            }
            Vector3 landing = floor + forward * 1.65f;
            float duration = zombie.IsRunner ? 3.15f / 2f : 3.15f;
            for (float elapsed = barricaded ? duration * .23f : 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                if (!zombie || !bounds.enabled) yield break;
                float t = elapsed / duration;
                float u = Mathf.Clamp01(t / .23f);
                float approach = u + u * u * (1f - u);
                float pull = MainStageZombieMotion.Phase(t, .25f, .68f);
                float clear = MainStageZombieMotion.Phase(t, .65f, 1);
                float travel = -VaultStart + 1.13f * approach + .82f * pull + 1.25f * clear;
                if (barricaded) travel -= .32f * (1f - MainStageZombieMotion.Phase(t,.23f,.49f));
                float lift = MainStageZombieMotion.Phase(t, .29f, .55f) - MainStageZombieMotion.Phase(t, .70f, .91f);
                zombie.transform.position = floor + forward * travel + Vector3.up * (1 + .42f * lift);
                motion.SetWindowPose(t, entry + Vector3.up * .04f);
                yield return null;
            }
            if (!zombie || !bounds.enabled) yield break;
            motion.SetWindowPose(-1f, Vector3.zero);
            bounds.size = hullSize;
            bounds.center = hullCenter;
            NavMeshHit hit;
            while (!NavMesh.SamplePosition(landing, out hit, 1.5f, agent.areaMask))
            {
                if (!zombie || !bounds.enabled) yield break;
                yield return new WaitForSeconds(.2f);
            }
            zombie.transform.position = hit.position + Vector3.up * agent.baseOffset;
            agent.enabled = true;
        }

        IEnumerator Pry(MainStageBoxEnemy zombie, MainStageZombieMotion motion, Transform board)
        {
            var rest = board.position;
            var rotation = board.rotation;
            float side = Vector3.Dot(board.right, Vector3.up) > 0 ? 1f : -1f;
            var axis = transform.forward;
            bool pulling = false;
            woodSource.transform.position = rest;
            for (float elapsed = 0; elapsed < 1.25f; elapsed += Time.deltaTime)
            {
                if (!Alive(zombie))
                {
                    board.SetPositionAndRotation(rest, rotation);
                    woodSource.Stop();
                    yield break;
                }
                float t = elapsed / 1.25f;
                float pull = MainStageZombieMotion.Phase(t,.38f,.95f);
                if (!pulling && pull > 0f)
                {
                    pulling = true;
                    zombie.StrainAtBoard();
                    woodSource.clip = creak;
                    woodSource.volume = .43f;
                    woodSource.Play();
                }
                float strain = MainStageZombieMotion.Phase(t,.42f,.86f);
                float tremor = Mathf.Sin(elapsed*55f + 2f*t*t) * strain;
                // Rock in the plane of the wall so overhanging ends cannot swing through the masonry.
                var twist = Quaternion.AngleAxis(side*(.16f*pull + .34f*tremor),axis);
                var shift = board.up * (.002f*tremor) - axis*(.005f*pull);
                board.SetPositionAndRotation(rest + shift,twist*rotation);
                motion.SetBoardPose(board,t,side);
                yield return null;
            }
            woodSource.Stop();
            if (!Alive(zombie)) { board.SetPositionAndRotation(rest,rotation); yield break; }
            board.gameObject.SetActive(false);
            woodSource.clip = crack;
            woodSource.volume = .62f;
            woodSource.Play();
            StartCoroutine(Splinter(board,side));
            for (float t=0; t<.22f; t+=Time.deltaTime)
            {
                if (!Alive(zombie)) yield break;
                motion.SetBoardPose(board,1f+t/.22f,side);
                yield return null;
            }
            motion.SetBoardPose(null,0,0);
        }

        internal void BreakRemainingBoards()
        {
            bool cracked = false;
            foreach (var board in boards)
            {
                if (!board || !board.gameObject.activeSelf) continue;
                board.gameObject.SetActive(false);
                StartCoroutine(Splinter(board, Mathf.Sign(Vector3.Dot(board.right, Vector3.up))));
                cracked = true;
            }
            if (cracked)
            {
                woodSource.transform.position = sill.position;
                woodSource.PlayOneShot(crack, .74f);
            }
        }

        IEnumerator Splinter(Transform board, float side)
        {
            var material = board.GetComponent<MeshRenderer>().sharedMaterial;
            var chips = new Transform[10];
            var origins = new Vector3[chips.Length];
            var speeds = new Vector3[chips.Length];
            for (int i=0; i<chips.Length; i++)
            {
                var chip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chip.name = "Broken barricade timber";
                chip.transform.SetParent(transform, true);
                chip.GetComponent<Collider>().enabled = false;
                chip.GetComponent<MeshRenderer>().sharedMaterial = material;
                chips[i] = chip.transform;
                float x = i<2 ? (i==0 ? -.27f : .23f) : Random.Range(-.26f,.26f);
                chips[i].SetPositionAndRotation(board.TransformPoint(x,0,0),board.rotation);
                origins[i] = chips[i].position;
                chips[i].localScale = i<2 ? new Vector3(.83f,.15f,.05f) :
                    new Vector3(Random.Range(.07f,.26f),Random.Range(.016f,.05f),.025f);
                speeds[i] = board.right*(x*2.7f) + transform.forward*Random.Range(1.25f,1.65f) + Vector3.up*Random.Range(.3f,1.25f);
            }
            float floorY = sill.position.y-.82f;
            for(float t=0;t<1.1f;t+=Time.deltaTime)
            {
                for(int i=0;i<chips.Length;i++)
                {
                    var pos = origins[i]+speeds[i]*t+Physics.gravity*(.5f*t*t);
                    if(pos.y<floorY+.09f) { chips[i].gameObject.SetActive(false); continue; }
                    chips[i].position=pos;
                    chips[i].Rotate(135f*Time.deltaTime,side*65f*Time.deltaTime,(i%2==0?1:-1)*120f*Time.deltaTime);
                }
                yield return null;
            }
            foreach(var chip in chips) Destroy(chip.gameObject);
        }
    }
}
