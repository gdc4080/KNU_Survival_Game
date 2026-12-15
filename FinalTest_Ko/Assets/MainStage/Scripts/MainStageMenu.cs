using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Item = MainStage.MainStageTurretInventory.Item;

namespace MainStage
{
    [DefaultExecutionOrder(-80)]
    public sealed class MainStageMenu : MonoBehaviour
    {
        enum Page { Playing, Title, Shop, Briefing, ConfirmSkip, Pause, Controls, Guide, Breach, Falling, GameOver, Victory, Restarting }
        Page page, controlsOrigin;
        static MainStageMenu active;
        internal static bool BlocksGameplay => active && active.page != Page.Playing;
        static readonly Color Brass = new Color(.92f,.73f,.39f);
        MainStagePlayer player;
        Canvas canvas;
        Font font;
        ScrollRect controlsScroll;
        GameObject shop, confirmSkip, briefing;
        bool skipFromShop;
        MainStageTurretInventory supplies;
        Text shopStatus;
        readonly Button[] offers = new Button[6];
        GameObject title, pause, controls, gameOver, victory;
        static bool restarting;
        Volume titleBlur;
        Camera titleCamera;
        readonly System.Collections.Generic.List<Camera> hiddenCameras = new();
        Page returnFrom;
        Text confirmPrompt;
        bool confirmingNewGame;
        Button initialStart, continueGame, newGame;
        Volume deathVolume;
        AudioSource menuAudio;
        float savedTime, elapsed;
        bool savedAudio;
        Vector3 eyeStart, eyeEnd;
        Quaternion startRotation, endRotation;

        internal void Initialize(MainStagePlayer owner)
        {
            active = this;
            player = owner;
            menuAudio = gameObject.AddComponent<AudioSource>();
            menuAudio.playOnAwake = false;
            menuAudio.ignoreListenerPause = true;
            menuAudio.spatialBlend = 0;
            menuAudio.volume = .78f;
            menuAudio.clip = Resources.Load<AudioClip>("DeathImpact");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => restarting = false;

        void Start()
        {
            if (restarting)
            {
                restarting = false;
                return;
            }
            Freeze();
            player.SetTitleView(true);
            OpenTitle(Page.Playing);
        }

        void OpenTitle(Page origin)
        {
            returnFrom = origin;
            if (deathVolume) deathVolume.enabled = false;
            foreach (var cam in Camera.allCameras)
            {
                if (cam.targetTexture || cam.gameObject.scene != gameObject.scene) continue;
                hiddenCameras.Add(cam);
                cam.enabled = false;
            }
            titleCamera = new GameObject("Title camera").AddComponent<Camera>();
            titleCamera.CopyFrom(player.viewCamera);
            titleCamera.enabled = true;
            titleCamera.clearFlags = CameraClearFlags.Skybox;
            SetUpTitleShot();
            var cameraData = titleCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            var backdrop = new GameObject("Title background blur");
            backdrop.transform.SetParent(titleCamera.transform,false);
            cameraData.volumeLayerMask |= 1 << backdrop.layer;
            titleBlur = backdrop.AddComponent<Volume>();
            titleBlur.isGlobal = true;
            titleBlur.priority = 1000;
            var blur = titleBlur.profile.Add<DepthOfField>();
            blur.mode.Override(DepthOfFieldMode.Gaussian);
            blur.gaussianStart.Override(3.2f);
            blur.gaussianEnd.Override(15f);
            blur.gaussianMaxRadius.Override(.95f);
            blur.highQualitySampling.Override(true);
            Show(Page.Title);
        }

        Transform titleActor;
        Light titleLight;
        void SetUpTitleShot()
        {
            var cam = titleCamera;
            cam.transform.SetPositionAndRotation(new Vector3(21.4f,.54f,23.7f),Quaternion.Euler(-15,-119,0));
            cam.fieldOfView = 60;

            foreach (var door in FindObjectsByType<MainStageWindowWave>(FindObjectsInactive.Include))
            {
                if (!door.template || !door.template.TryGetComponent<MainStageZombieMotion>(out var motion) || !motion.visual) continue;
                // Only copy the skin and skeleton. No agent, combat or wave registration.
                titleActor = Instantiate(motion.visual,cam.transform);
                titleActor.name = "Title idle zombie";
                foreach (var anim in titleActor.GetComponentsInChildren<Animation>(true)) anim.enabled = false;
                titleActor.gameObject.SetActive(true);
                titleLight = new GameObject("Title portrait light").AddComponent<Light>();
                titleLight.transform.SetParent(cam.transform,false);
                titleLight.transform.localPosition = new Vector3(-.45f,.58f,.7f);
                titleLight.range = 3.2f;
                titleLight.intensity = 2.6f;
                titleLight.color = new Color(1f,.81f,.59f);
                StartCoroutine(TitleIdle(cam));
                break;
            }
        }

        IEnumerator TitleIdle(Camera cam)
        {
            var bones = titleActor.GetComponentsInChildren<Transform>(true);
            var rest = System.Array.ConvertAll(bones,b => b.localRotation);
            float t = 0;
            while (titleActor)
            {
                var pos = cam.ViewportToWorldPoint(new Vector3(.265f,.5f,2.18f));
                pos.y = .01f;
                var facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.transform.position-pos,Vector3.up));
                titleActor.SetPositionAndRotation(pos,facing*Quaternion.Euler(0,-12,0));
                float breath = Mathf.Sin(t*2.35f), sway = Mathf.Sin(t*1.13f);
                float twitch = Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*1.61f)),16)*Mathf.Sin(t*19);
                for (int i=0; i<bones.Length; i++)
                {
                    Vector3 angles;
                    switch (bones[i].name)
                    {
                        case "Spine": angles = new Vector3(8+3*breath,6*sway,4*Mathf.Sin(t*1.4f)); break;
                        case "Head": angles = new Vector3(5+5*Mathf.Sin(t*2.35f-.6f),12*Mathf.Sin(t*.84f)+6*twitch,-9+5*sway); break;
                        case "LArm": angles = new Vector3(-11+6*sway,0,-5+3*breath); break;
                        case "RArm": angles = new Vector3(-18+7*Mathf.Cos(t*1.3f),0,7-3*breath); break;
                        case "LForearm": angles = new Vector3(-5+5*breath,0,0); break;
                        case "RForearm": angles = new Vector3(-9+5*sway+4*twitch,0,0); break;
                        default: continue;
                    }
                    var basis = Quaternion.Inverse(bones[i].parent.rotation)*titleActor.rotation;
                    bones[i].localRotation = basis*Quaternion.Euler(angles)*Quaternion.Inverse(basis)*rest[i];
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        void StartGame()
        {
            if (page != Page.Title) return;
            if (returnFrom == Page.GameOver)
            {
                Restart(true);
                return;
            }
            titleActor = null;
            titleCamera.gameObject.SetActive(false);
            if (titleBlur.HasInstantiatedProfile()) Destroy(titleBlur.profile);
            titleBlur = null;
            Destroy(titleCamera.gameObject);
            foreach (var cam in hiddenCameras) if (cam) cam.enabled = true;
            hiddenCameras.Clear();
            if (returnFrom == Page.Playing) player.SetTitleView(false);
            Resume();
        }

        void AskNewGame()
        {
            confirmingNewGame = true;
            Show(Page.ConfirmSkip);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void Update()
        {
            if (!player) return;
            if (page == Page.Breach) return;
            if (page == Page.Falling) { Fall(); return; }
            var keys = Keyboard.current;
            if (page == Page.Guide)
            {
                if (keys == null) return;
                if (keys.escapeKey.wasPressedThisFrame) Show(guideOrigin);
                else if (keys.leftArrowKey.wasPressedThisFrame) SetGuidePage(guidePage-1);
                else if (keys.rightArrowKey.wasPressedThisFrame) SetGuidePage(guidePage+1);
                return;
            }
            if (page == Page.Briefing)
            {
                if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)) Resume();
                return;
            }
            if (page == Page.ConfirmSkip)
            {
                if (keys != null && keys.escapeKey.wasPressedThisFrame) ResolveSkip(false);
                else if (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame))
                    ResolveSkip(true);
                return;
            }
            if ((page == Page.Playing || page == Page.Shop) && keys != null && keys.tKey.wasPressedThisFrame)
            {
                supplies = player.GetComponent<MainStageTurretInventory>();
                if (supplies && supplies.Preparing && !player.InCutscene)
                {
                    confirmingNewGame = false;
                    skipFromShop = page == Page.Shop;
                    Freeze();
                    Show(Page.ConfirmSkip);
                    EventSystem.current?.SetSelectedGameObject(null);
                    return;
                }
            }
            if (page == Page.Shop)
            {
                if (!supplies.CanShop || (keys != null && (keys.escapeKey.wasPressedThisFrame || keys.bKey.wasPressedThisFrame)))
                    CloseShop();
                else RefreshShop();
                return;
            }
            if (keys == null) return;
            if (page == Page.Playing && keys.bKey.wasPressedThisFrame && !player.InCutscene)
            {
                supplies = player.GetComponent<MainStageTurretInventory>();
                if (supplies && supplies.CanOpenShop)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    Show(Page.Shop);
                    RefreshShop();
                    return;
                }
            }
            if (!keys.escapeKey.wasPressedThisFrame) return;
            switch (page)
            {
                case Page.Playing: Freeze(); Show(Page.Pause); break;
                case Page.Controls: Show(controlsOrigin); break;
                case Page.Pause: Resume(); break;
            }
        }

        void ResolveSkip(bool confirmed)
        {
            if (page != Page.ConfirmSkip) return;
            if (confirmingNewGame)
            {
                confirmingNewGame = false;
                if (confirmed) Restart(false);
                else Show(Page.Title);
                return;
            }
            if (confirmed) supplies.EndPreparation();
            if (!confirmed && skipFromShop)
            {
                Time.timeScale = savedTime;
                AudioListener.pause = savedAudio;
                Show(Page.Shop);
                RefreshShop();
                return;
            }
            Resume();
        }

        void CloseShop()
        {
            Show(Page.Playing);
            player.ResumeInput();
        }

        void RefreshShop()
        {
            shopStatus.text = $"보유 {supplies.Points:N0} 포인트    ·    남은 시간 {supplies.SecondsLeft}초";
            for (int i = 0; i < offers.Length; i++)
            {
                var item = (Item)i;
                int cost = MainStageTurretInventory.Price(item);
                bool full = supplies.SoldOut(item);
                offers[i].interactable = !full && supplies.Points >= cost;
                var label = offers[i].GetComponentInChildren<Text>();
                label.text = full ? (item == Item.Turret ? "보유 한도" : "구매 완료") : $"{cost:N0} 포인트";
                label.color = full ? new Color(.69f,.75f,.74f) : !offers[i].interactable
                    ? new Color(.97f,.63f,.49f) : i < 3 ? Brass : new Color(.50f,.86f,.78f);
            }
        }

        void Freeze()
        {
            savedTime = Time.timeScale;
            savedAudio = AudioListener.pause;
            Time.timeScale = 0;
            AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Resume()
        {
            Show(Page.Playing);
            Time.timeScale = savedTime;
            AudioListener.pause = savedAudio;
            player.ResumeInput();
        }

        internal void BeginDeath()
        {
            Freeze();
            page = Page.Falling;
            menuAudio.Play();
            var cam = player.viewCamera;
            var eye = cam.transform;
            eyeStart = eye.position;
            startRotation = eye.rotation;
            Vector3 side = transform.right * .34f;
            if (Physics.SphereCast(eyeStart,.13f,side.normalized,out var wall,side.magnitude,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                side = side.normalized * Mathf.Max(0,wall.distance-.02f);
            eyeEnd = eyeStart + side;
            float drop = 4f;
            foreach (var hit in Physics.RaycastAll(eyeEnd,Vector3.down,8f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform)) drop = Mathf.Min(drop,hit.distance-.18f);
            eyeEnd += Vector3.down*Mathf.Max(0,drop);
            endRotation = transform.rotation * Quaternion.Euler(8,7,-78);

            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var fx = new GameObject("Death desaturation and defocus");
            fx.transform.SetParent(transform,false);
            data.volumeLayerMask |= 1 << fx.layer;
            deathVolume = fx.AddComponent<Volume>();
            deathVolume.isGlobal = true;
            deathVolume.priority = 1000;
            deathVolume.weight = 0;
            var profile = deathVolume.profile;
            profile.Add<ColorAdjustments>().saturation.Override(-100f);
            var blur = profile.Add<DepthOfField>();
            blur.mode.Override(DepthOfFieldMode.Gaussian);
            blur.gaussianStart.Override(0);
            blur.gaussianEnd.Override(.25f);
            blur.gaussianMaxRadius.Override(1.5f);
            blur.highQualitySampling.Override(true);
        }

        Text defeatTitle;
        internal void ShelterLost(MainStageShelter shelter)
        {
            if (page != Page.Playing) return;
            page = Page.Breach;
            Freeze();
            player.InCutscene = true;
            StartCoroutine(BreachShot(shelter));
        }

        IEnumerator BreachShot(MainStageShelter shelter)
        {
            var shot = new GameObject("Shelter breach").AddComponent<Camera>();
            shot.CopyFrom(player.viewCamera);
            shot.nearClipPlane = .06f;
            shot.fieldOfView = 49;
            player.viewCamera.gameObject.SetActive(false);
            shot.gameObject.AddComponent<AudioListener>();
            var data = shot.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.volumeLayerMask |= 1 << shot.gameObject.layer;
            deathVolume = shot.gameObject.AddComponent<Volume>();
            deathVolume.isGlobal = true;
            deathVolume.priority = 1000;
            deathVolume.weight = 0;
            deathVolume.profile.Add<ColorAdjustments>().saturation.Override(-100f);

            var boards = new System.Collections.Generic.List<Transform>();
            foreach (Transform part in shelter.transform)
                if (part.name == "Salvaged timber" && Mathf.Abs(part.localPosition.x) < 1)
                    boards.Add(part);
            var crack = Resources.Load<AudioClip>("BoardCrack");
            var center = shelter.transform.position;
            bool broken = false;
            // Gameplay is frozen. Only the camera and debris advance in real time.
            for (float t = 0; t < 1.85f; t += Time.unscaledDeltaTime)
            {
                float push = Mathf.SmoothStep(0,1,t/1.55f);
                float shake = Mathf.Clamp01(1 - Mathf.Abs(t-.46f)*5);
                shot.transform.position = center + Vector3.Lerp(new Vector3(-1.1f,3.4f,-6.8f),
                    new Vector3(.26f,2.65f,-5.3f),push) + Vector3.up * (.07f*shake*Mathf.Sin(t*88));
                shot.transform.LookAt(center + Vector3.up*1.62f);
                if (!broken && t >= .36f)
                {
                    broken = true;
                    menuAudio.Play();
                    if (crack) menuAudio.PlayOneShot(crack,.9f);
                }
                for (int i=0; i<boards.Count; i++)
                {
                    var board = boards[i];
                    if (!board.gameObject.activeSelf || t < .36f + .105f*Mathf.Abs(board.localPosition.y-1.55f)) continue;
                    SplitBoard(board,center.y,i);
                    board.gameObject.SetActive(false);
                }
                deathVolume.weight = Mathf.SmoothStep(0,1,(t-.52f)/1.1f);
                yield return null;
            }
            deathVolume.weight = 1;
            defeatTitle.rectTransform.anchoredPosition += Vector2.up*24;
            Label(gameOver,"생존자 대피소가 뚫렸습니다!!",32,defeatTitle.rectTransform.anchoredPosition.y-78);
            CenterContents(gameOver);
            Show(Page.GameOver);
        }

        void SplitBoard(Transform board,float floor,int index)
        {
            var size = board.lossyScale;
            float split = .26f + .06f*(index%3);
            for (int j=0; j<10; j++)
            {
                bool chip = j>=3;
                float left = j==0 ? 0 : j==1 ? split : .67f;
                float right = j==0 ? split : j==1 ? .67f : 1;
                float x = chip ? .23f*Mathf.Sin(j*13+index) : (left+right-1)*.5f;
                var piece = Instantiate(board,board.position + board.right*(x*size.x),board.rotation);
                piece.localScale = chip ? new Vector3(.08f+.017f*j,.035f,.04f)
                    : new Vector3(size.x*(right-left),size.y,size.z);
                float seed = index*17+j*5;
                var velocity = new Vector3(x*4+Mathf.Sin(seed),1.5f+Mathf.Cos(seed),-2+.85f*Mathf.Sin(seed*3));
                StartCoroutine(FallFragment(piece,floor,velocity*(chip ? 1.65f : 1),seed));
            }
        }

        IEnumerator FallFragment(Transform piece,float floor,Vector3 velocity,float seed)
        {
            var origin = piece.position;
            var rotation = piece.rotation;
            var spin = new Vector3(280,160*Mathf.Sin(seed),350*Mathf.Cos(seed));
            for (float t=0; t<1.2f; t+=Time.unscaledDeltaTime)
            {
                var pos = origin + velocity*t + Vector3.down*(5.6f*t*t);
                if (pos.y <= floor+.06f)
                {
                    pos.y = floor+.06f;
                    piece.SetPositionAndRotation(pos,Quaternion.Euler(0,spin.y*t,0));
                    yield break;
                }
                piece.SetPositionAndRotation(pos,Quaternion.Euler(spin*t)*rotation);
                yield return null;
            }
        }

        internal void ShowShelter()
        {
            Freeze();
            Show(Page.Briefing);
        }

        internal void ShowVictory()
        {
            if (page != Page.Playing || player.Health <= 0) return;
            Freeze();
            Show(Page.Victory);
            var chime = Resources.Load<AudioClip>("VictoryChime");
            if (chime) menuAudio.PlayOneShot(chime, .8f);
        }

        void Fall()
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / 1.05f);
            var eye = player.viewCamera.transform;
            float descent = Mathf.Min(1f,t*t*1.45f);
            eye.SetPositionAndRotation(Vector3.Lerp(eyeStart,eyeEnd,descent),
                Quaternion.Slerp(startRotation,endRotation,Mathf.SmoothStep(0,1,t)));
            deathVolume.weight = Mathf.SmoothStep(0,1,t);
            if (t >= 1) Show(Page.GameOver);
        }

        GameObject guide;
        Page guideOrigin;
        int guidePage;
        Text guideCounter, guideTitle, guideBody;
        Button guidePrev, guideNext;
        RawImage guideLeft, guideRight;
        readonly string[] guideTitles = { "게임 목표", "준비 시간", "라운드 시작", "생존자 대피소", "포탑" };
        readonly string[] guideDescriptions =
        {
            "총 5라운드 동안 좀비들의 공세에서 살아남고\n생존자들이 숨어 있는 대피소를 지켜야 합니다.",
            "매 라운드 시작 전에는 60초의 준비 시간이 주어집니다.\n이때 좀비가 들어오는 입구에 보강판을 설치할 수 있습니다.\n좀비 처치와 입구 보강으로 얻은 포인트로 작업대에서 장비를 구매하고 업그레이드할 수 있습니다.",
            "라운드가 시작되면 정해진 입구에서 좀비들이 몰려옵니다.\n좀비들은 플레이어와 생존자 대피소를 공격합니다.\n다음 라운드로 진출하려면 모든 좀비를 처치해야 합니다.",
            "3라운드부터 생존자 대피소가 등장합니다.\n좀비들이 대피소를 뚫지 못하도록 막아 안에 있는 생존자들을 지켜야 합니다.",
            "포탑은 작업대에서 제작할 수 있으며 최대 4개까지 설치할 수 있습니다.\n주변 좀비를 자동으로 공격하고 적의 시선을 끄는 중요한 방어 시설입니다.\n공격을 받아 고장 나면 15초 뒤에 자동으로 복구됩니다."
        };
        readonly string[] guidePhotos = { null, "GuideBench", "GuideWave", "GuideShelter", "GuideTurret" };

        void OpenGuide()
        {
            guideOrigin = page;
            Show(Page.Guide);
            SetGuidePage(0);
        }

        void SetGuidePage(int index)
        {
            guidePage = Mathf.Clamp(index,0,guideTitles.Length-1);
            guidePrev.interactable = guidePage > 0;
            guideNext.interactable = guidePage < guideTitles.Length-1;
            guideCounter.text = $"{guidePage+1} / {guideTitles.Length}";
            guideTitle.text = guideTitles[guidePage];
            guideBody.text = guideDescriptions[guidePage];
            bool intro = guidePage == 0, pair = guidePage == 1;
            guideTitle.rectTransform.anchoredPosition = new Vector2(0,intro ? 85 : 235);
            guideBody.rectTransform.anchoredPosition = new Vector2(0,intro ? -24 : -164);
            guideBody.fontSize = intro ? 32 : pair ? 20 : 23;
            guideLeft.gameObject.SetActive(!intro);
            guideRight.gameObject.SetActive(pair);
            if (!intro)
            {
                guideLeft.texture = Resources.Load<Texture2D>(guidePhotos[guidePage]);
                guideLeft.rectTransform.sizeDelta = pair ? new Vector2(460,258.75f) : new Vector2(528,297);
                guideLeft.rectTransform.anchoredPosition = new Vector2(pair ? -238 : 0,46);
                if (pair) guideRight.texture = Resources.Load<Texture2D>("GuideBoards");
            }
        }

        void BuildGuide()
        {
            guide = Panel("Game guide",.94f);
            var accent = (RectTransform)guide.transform.GetChild(0);
            accent.anchoredPosition = new Vector2(0,-228);
            guideCounter = Label(guide,"",24,295);
            guideCounter.color = Brass;
            guideTitle = Label(guide,"",44,235);
            guideBody = Label(guide,"",23,-164);
            guideBody.rectTransform.sizeDelta = new Vector2(1000,124);
            guideBody.lineSpacing = 1.12f;
            RawImage Photo(string id, float x)
            {
                var photo = new GameObject(id,typeof(RawImage)).GetComponent<RawImage>();
                Place(photo.rectTransform,guide.transform,460,258.75f,46);
                photo.rectTransform.anchoredPosition = new Vector2(x,46);
                photo.raycastTarget = false;
                return photo;
            }
            guideLeft = Photo("Guide picture",0);
            guideRight = Photo("Reinforced entrance",238);
            Button Arrow(string symbol, int direction)
            {
                var button = Action(guide,symbol,0,()=>SetGuidePage(guidePage+direction));
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(64,90);
                rect.anchoredPosition = new Vector2(direction*530,0);
                var text = button.GetComponentInChildren<Text>();
                text.rectTransform.sizeDelta = rect.sizeDelta;
                text.fontSize = 40;
                text.color = Brass;
                return button;
            }
            guidePrev = Arrow("◀",-1);
            guideNext = Arrow("▶",1);
            Action(guide,"메뉴로 돌아가기",-280,()=>Show(guideOrigin));
        }

        void OpenControls()
        {
            controlsOrigin = page;
            Show(Page.Controls);
            controlsScroll.StopMovement();
            controlsScroll.verticalNormalizedPosition = 1f;
        }

        void Show(Page next)
        {
            if (!canvas) Build();
            page = next;
            canvas.enabled = next != Page.Playing;
            briefing.SetActive(next == Page.Briefing);
            if (next == Page.ConfirmSkip)
                confirmPrompt.text = confirmingNewGame ? "처음부터 하시겠습니까?" : "준비 시간을 끝내고 전투를 시작할까요?";
            confirmSkip.SetActive(next == Page.ConfirmSkip);
            shop.SetActive(next == Page.Shop);
            initialStart.gameObject.SetActive(returnFrom == Page.Playing);
            continueGame.gameObject.SetActive(returnFrom != Page.Playing);
            newGame.gameObject.SetActive(returnFrom != Page.Playing);
            if (next == Page.Title) LayoutTitle();
            title.SetActive(next == Page.Title);
            pause.SetActive(next == Page.Pause);
            controls.SetActive(next == Page.Controls);
            guide.SetActive(next == Page.Guide);
            gameOver.SetActive(next == Page.GameOver);
            victory.SetActive(next == Page.Victory);
        }

        void LayoutTitle()
        {
            const float scale = 1.5f;
            const float gap = 36f;
            float height = -gap;
            foreach (RectTransform item in title.transform)
                if (item.gameObject.activeSelf) height += item.sizeDelta.y * scale + gap;

            float top = height * .5f;
            foreach (RectTransform item in title.transform)
            {
                if (!item.gameObject.activeSelf) continue;
                item.localScale = new Vector3(scale,scale,1f);
                item.anchorMin = item.anchorMax = new Vector2(.75f,.5f);
                item.anchoredPosition = new Vector2(0, top - item.sizeDelta.y * scale * .5f);
                top -= item.sizeDelta.y * scale + gap;
            }
        }

        void Build()
        {
            if (!EventSystem.current)
            {
                var events = new GameObject("Menu input", typeof(EventSystem),typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform,false);
            }
            font = Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR"},48);
            var root = new GameObject("Stage01 menu",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.matchWidthOrHeight = .5f;

            title = Panel("Title",0f);
            title.transform.GetChild(0).gameObject.SetActive(false);
            var heading = Label(title,"서바이벌게임",55,0);
            heading.verticalOverflow = VerticalWrapMode.Overflow;
            heading.rectTransform.sizeDelta = new Vector2(410,60);
            initialStart = Action(title,"게임시작",0,StartGame);
            continueGame = Action(title,"이어하기",0,StartGame);
            newGame = Action(title,"처음부터",0,AskNewGame);
            Action(title,"게임 가이드",0,OpenGuide);
            Action(title,"조작법",0,OpenControls);
            Action(title,"게임종료",0,Quit);
            briefing = Panel("Shelter briefing",.76f);
            var divider = (RectTransform)briefing.transform.GetChild(0);
            divider.anchoredPosition = new Vector2(0,224);
            Label(briefing,"생존자들을 지켜 주세요",48,273);
            var attackPhoto = new GameObject("Shelter under attack",typeof(RawImage)).GetComponent<RawImage>();
            Place(attackPhoto.rectTransform,briefing.transform,608,342,30);
            attackPhoto.texture = Resources.Load<Texture2D>("ShelterUnderAttack");
            attackPhoto.raycastTarget = false;
            Label(briefing,"이 건물에 생존자들이 숨어 있습니다.",26,-180);
            Label(briefing,"좀비의 공격으로 대피소가 뚫리면 게임 오버입니다.",26,-218).color = Brass;
            Action(briefing,"확인 (Enter)",-286,Resume);
            confirmSkip = Panel("Confirm skip",.82f);
            confirmPrompt = Label(confirmSkip,"",36,86);
            Action(confirmSkip,"네 (Enter)",-25,()=>ResolveSkip(true));
            Action(confirmSkip,"아니오 (Esc)",-93,()=>ResolveSkip(false));
            BuildWorkshop();
            pause = Panel("Pause",.78f);
            BuildGuide();
            Label(pause,"일시정지",68,161);
            Action(pause,"계속하기",30,Resume);
            Action(pause,"게임 가이드",-38,OpenGuide);
            Action(pause,"조작법",-106,OpenControls);
            Action(pause,"메뉴로 돌아가기",-174,()=>OpenTitle(Page.Pause));
            controls = Panel("Controls",.88f);
            Label(controls,"조작법",55,184);
            BuildControlsList();
            Action(controls,"돌아가기",-202,()=>Show(controlsOrigin));
            gameOver = Panel("Game over",.46f);
            defeatTitle = Label(gameOver,"게임오버",90,90);
            Action(gameOver,"현재 라운드부터 재시작",-30,()=>Restart(true));
            Action(gameOver,"처음부터",-98,()=>Restart(false));
            Action(gameOver,"조작법",-166,OpenControls);
            Action(gameOver,"메뉴로 돌아가기",-234,()=>OpenTitle(Page.GameOver));
            victory = Panel("Victory",.70f);
            Label(victory,"게임 클리어!!",82,90);
            Action(victory,"재시작",-30,()=>Restart(false));
            Action(victory,"조작법",-98,OpenControls);
            Action(victory,"메뉴로 돌아가기",-166,()=>Restart(false, showTitle: true));
            CenterContents(gameOver);
            CenterContents(victory);
        }

        void BuildWorkshop()
        {
            shop = Panel("Workshop", .90f);
            shop.transform.Find("Accent").gameObject.SetActive(false);
            var mint = new Color(.50f,.86f,.78f);
            void Caption(string title, float y, Color color)
            {
                var t = Label(shop,title,20,y);
                t.rectTransform.sizeDelta = new Vector2(942,32);
                t.alignment = TextAnchor.MiddleLeft;
                t.color = color;
                var rule = new GameObject("Divider",typeof(Image)).GetComponent<Image>();
                Place(rule.rectTransform,shop.transform,834,1,y);
                rule.rectTransform.anchoredPosition = new Vector2(54,y);
                rule.color = new Color(color.r,color.g,color.b,.34f);
            }
            var heading = Label(shop,"작업대",40,282);
            heading.rectTransform.sizeDelta = new Vector2(942,64);
            heading.alignment = TextAnchor.MiddleLeft;
            shopStatus = Label(shop,"잔액",22,282);
            shopStatus.rectTransform.sizeDelta = new Vector2(942,42);
            shopStatus.alignment = TextAnchor.MiddleRight;
            shopStatus.color = Brass;
            Caption("장비 구매",225,Brass);
            Caption("업그레이드",-20,mint);
            string[] names = { "소총", "샷건", "포탑 1개", "무기 재장전 시간 −20%", "최대 체력 +1", $"포탑 체력 +{MainStageTurretInventory.ArmorBonus}" };
            for (int i = 0; i < offers.Length; i++)
            {
                var item = (Item)i;
                float y = i < 3 ? 107 : -138;
                var card = new GameObject(names[i],typeof(Image)).GetComponent<Image>();
                Place(card.rectTransform,shop.transform,302,190,y);
                card.rectTransform.anchoredPosition = new Vector2((i%3-1)*320,y);
                card.color = new Color(.105f,.135f,.14f,.98f);
                var titleLabel = Label(card.gameObject,names[i],22,-12);
                titleLabel.rectTransform.sizeDelta = new Vector2(296,36);
                if (i < 3)
                {
                    var image = new GameObject("Model",typeof(RawImage)).GetComponent<RawImage>();
                    Place(image.rectTransform,card.transform,270,84,49);
                    image.raycastTarget = false;
                    image.gameObject.AddComponent<MainStagePreview>().Setup(player,item);
                }
                else
                {
                    var icon = new GameObject("Icon",typeof(MainStageShopIcon)).GetComponent<MainStageShopIcon>();
                    Place(icon.rectTransform,card.transform,128,84,49);
                    icon.Configure(item,mint);
                }
                var button = Action(card.gameObject,"구매",-60,()=>{supplies.Buy(item);RefreshShop();});
                ((RectTransform)button.transform).sizeDelta = new Vector2(272,46);
                var price = button.GetComponentInChildren<Text>(true);
                price.fontSize = 20;
                price.rectTransform.sizeDelta = new Vector2(272,44);
                offers[i] = button;
            }
            var back = Action(shop,"돌아가기",-282,CloseShop);
            ((RectTransform)back.transform).anchoredPosition = new Vector2(316,-282);
            var hint = Label(shop,"T   준비 시간 건너뛰기",19,-282);
            hint.rectTransform.sizeDelta = new Vector2(942,38);
            hint.alignment = TextAnchor.MiddleLeft;
        }

        void BuildControlsList()
        {
            var viewport = new GameObject("Controls viewport",typeof(Image),typeof(RectMask2D),typeof(ScrollRect));
            var rect = (RectTransform)viewport.transform;
            Place(rect,controls.transform,0,276,-17);
            rect.anchorMin = new Vector2(.24f,.5f);
            rect.anchorMax = new Vector2(.76f,.5f);
            viewport.GetComponent<Image>().color = new Color(.09f,.11f,.11f,.95f);
            controlsScroll = viewport.GetComponent<ScrollRect>();
            controlsScroll.viewport = rect;
            controlsScroll.horizontal = false;
            controlsScroll.movementType = ScrollRect.MovementType.Clamped;
            controlsScroll.scrollSensitivity = 30;

            (string action,string key)[] bindings = {
                ("이동","W / A / S / D"), ("달리기","Shift"), ("점프","Space"),
                ("발사","마우스 왼쪽"), ("재장전","R"), ("무기 선택","1 / 2 / 3"),
                ("손전등","L"), ("포탑 배치 / 설치 재개","F"), ("포탑 설치 확정","마우스 왼쪽"),
                ("포탑 설치 취소","마우스 오른쪽"), ("문 보강","E 길게 누르기"), ("정비대를 바라보고 이용","B"), ("준비 시간 건너뛰기","T"), ("일시정지","Esc")
            };
            const float rowHeight = 52;
            var content = new GameObject("Bindings",typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(rect,false);
            content.anchorMin = new Vector2(0,1);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f,1);
            content.sizeDelta = new Vector2(0,bindings.Length * rowHeight);
            controlsScroll.content = content;
            for (int i=0;i<bindings.Length;i++)
            {
                float y = -(i+.5f)*rowHeight;
                var action = Label(content.gameObject,bindings[i].action,24,0);
                var key = Label(content.gameObject,bindings[i].key,24,0);
                SetCell(action,0,.57f,y,TextAnchor.MiddleLeft);
                SetCell(key,.57f,1,y,TextAnchor.MiddleRight);
                key.color = Brass;
                var line = new GameObject("Divider",typeof(Image)).GetComponent<Image>();
                line.transform.SetParent(content,false);
                line.rectTransform.anchorMin = new Vector2(0,1);
                line.rectTransform.anchorMax = Vector2.one;
                line.rectTransform.sizeDelta = new Vector2(-32,3);
                line.rectTransform.anchoredPosition = new Vector2(0,-(i+1)*rowHeight+1.5f);
                line.color = new Color(.72f,.72f,.65f,.75f);
                line.raycastTarget = false;
            }
        }

        static void SetCell(Text cell,float left,float right,float y,TextAnchor alignment)
        {
            var rect = cell.rectTransform;
            rect.anchorMin = new Vector2(left,1);
            rect.anchorMax = new Vector2(right,1);
            rect.sizeDelta = new Vector2(-32,50);
            rect.anchoredPosition = new Vector2(0,y);
            cell.alignment = alignment;
            cell.resizeTextForBestFit = true;
            cell.resizeTextMinSize = 14;
            cell.resizeTextMaxSize = 24;
        }

        static void CenterContents(GameObject panel)
        {
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            foreach (RectTransform item in panel.transform)
            {
                bottom = Mathf.Min(bottom, item.anchoredPosition.y + item.rect.yMin);
                top = Mathf.Max(top, item.anchoredPosition.y + item.rect.yMax);
            }
            Vector2 offset = Vector2.down * ((bottom + top) * .5f);
            foreach (RectTransform item in panel.transform) item.anchoredPosition += offset;
        }

        GameObject Panel(string name,float opacity)
        {
            var bg = new GameObject(name,typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(canvas.transform,false);
            var r = bg.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero;
            bg.color = new Color(.027f,.034f,.035f,opacity);
            var accent = new GameObject("Accent",typeof(Image)).GetComponent<Image>();
            Place(accent.rectTransform,bg.transform,60,3,name=="Workshop"?0:name=="Controls"?135:name=="Title"?73:name=="Pause"?82:23);
            accent.color = Brass;
            return bg.gameObject;
        }

        static void Place(RectTransform rect,Transform parent,float width,float height,float y)
        {
            rect.SetParent(parent,false);
            rect.sizeDelta = new Vector2(width,height);
            rect.anchoredPosition = new Vector2(0,y);
        }

        Text Label(GameObject parent,string value,int size,float y)
        {
            var label = new GameObject(value,typeof(Text)).GetComponent<Text>();
            Place(label.rectTransform,parent.transform,1050,size*1.55f,y);
            label.font = font; label.text = value; label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.97f,.96f,.91f);
            label.raycastTarget = false;
            return label;
        }

        Button Action(GameObject parent,string title,float y,UnityEngine.Events.UnityAction callback)
        {
            var button = new GameObject(title,typeof(Image),typeof(Button)).GetComponent<Button>();
            Place((RectTransform)button.transform,parent.transform,310,53,y);
            button.targetGraphic = button.GetComponent<Image>();
            var colors = button.colors;
            colors.normalColor = new Color(.17f,.19f,.19f);
            colors.highlightedColor = new Color(.37f,.31f,.20f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.51f,.39f,.20f);
            button.colors = colors;
            Label(button.gameObject,title,26,0);
            button.onClick.AddListener(callback);
            return button;
        }

        void Restart(bool currentRound, bool showTitle = false)
        {
            if (page != Page.GameOver && page != Page.Victory &&
                page != Page.Title && page != Page.ConfirmSkip) return;
            FindAnyObjectByType<MainStageRounds>().QueueRestart(currentRound);
            restarting = !showTitle;
            page = Page.Restarting;
            StartCoroutine(ReloadSilently());
        }

        IEnumerator ReloadSilently()
        {
            Scene outgoing = gameObject.scene;
            float volume = AudioListener.volume;
            AudioListener.volume = 0f;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                if (source.gameObject.scene == outgoing)
                {
                    source.mute = true;
                    source.Stop();
                    source.enabled = false;
                }

            float timeScale = savedTime;
            bool paused = savedAudio;
            void RestoreAfterUnload(Scene unloaded)
            {
                if (unloaded != outgoing) return;
                SceneManager.sceneUnloaded -= RestoreAfterUnload;
                Time.timeScale = timeScale;
                AudioListener.pause = paused;
                AudioListener.volume = volume;
            }
            SceneManager.sceneUnloaded += RestoreAfterUnload;
            // Drain buffered output with the listener muted, including pause-exempt one-shots.
            AudioSettings.GetDSPBufferSize(out int samples, out int buffers);
            float drain = samples * (buffers + 1f) / Mathf.Max(1, AudioSettings.outputSampleRate);
            yield return new WaitForSecondsRealtime(Mathf.Clamp(drain,.05f,.35f));
            SceneManager.LoadSceneAsync(outgoing.buildIndex);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnDestroy()
        {
            if (active == this)
            {
                if (page != Page.Playing && page != Page.Restarting) { Time.timeScale = savedTime; AudioListener.pause = savedAudio; }
                active = null;
            }
            if (titleBlur && titleBlur.HasInstantiatedProfile()) Destroy(titleBlur.profile);
            if (font) Destroy(font);
            if (deathVolume && deathVolume.HasInstantiatedProfile()) Destroy(deathVolume.profile);
        }
    }
}
