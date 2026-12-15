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
        enum Page { Playing, Title, Shop, ConfirmSkip, Pause, Controls, Falling, GameOver, Victory, Restarting }
        Page page, controlsOrigin;
        static MainStageMenu active;
        internal static bool BlocksGameplay => active && active.page != Page.Playing;
        static readonly Color Brass = new Color(.92f,.73f,.39f);
        MainStagePlayer player;
        Canvas canvas;
        Font font;
        ScrollRect controlsScroll;
        GameObject shop, confirmSkip;
        bool skipFromShop;
        MainStageTurretInventory supplies;
        Text shopStatus;
        readonly Button[] offers = new Button[4];
        GameObject title, pause, controls, gameOver, victory;
        static bool restarting;
        Volume titleBlur;
        bool previousPostProcessing;
        LayerMask previousVolumeMask;
        Volume deathVolume;
        AudioSource deathImpact;
        float savedTime, elapsed;
        bool savedAudio;
        Vector3 eyeStart, eyeEnd;
        Quaternion startRotation, endRotation;

        internal void Initialize(MainStagePlayer owner)
        {
            active = this;
            player = owner;
            deathImpact = gameObject.AddComponent<AudioSource>();
            deathImpact.playOnAwake = false;
            deathImpact.ignoreListenerPause = true;
            deathImpact.spatialBlend = 0;
            deathImpact.volume = .78f;
            deathImpact.clip = Resources.Load<AudioClip>("DeathImpact");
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
            var cameraData = player.viewCamera.GetUniversalAdditionalCameraData();
            previousPostProcessing = cameraData.renderPostProcessing;
            previousVolumeMask = cameraData.volumeLayerMask;
            cameraData.renderPostProcessing = true;
            var backdrop = new GameObject("Title background blur");
            backdrop.transform.SetParent(transform,false);
            cameraData.volumeLayerMask |= 1 << backdrop.layer;
            titleBlur = backdrop.AddComponent<Volume>();
            titleBlur.isGlobal = true;
            titleBlur.priority = 1000;
            var blur = titleBlur.profile.Add<DepthOfField>();
            blur.mode.Override(DepthOfFieldMode.Gaussian);
            blur.gaussianStart.Override(.1f);
            blur.gaussianEnd.Override(3f);
            blur.gaussianMaxRadius.Override(.95f);
            blur.highQualitySampling.Override(true);
            Show(Page.Title);
        }

        void StartGame()
        {
            if (page != Page.Title) return;
            titleBlur.enabled = false;
            var cameraData = player.viewCamera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = previousPostProcessing;
            cameraData.volumeLayerMask = previousVolumeMask;
            player.SetTitleView(false);
            Resume();
        }

        void Update()
        {
            if (!player) return;
            if (page == Page.Falling) { Fall(); return; }
            var keys = Keyboard.current;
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
                label.color = offers[i].interactable ? Brass : Color.white;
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
            deathImpact.Play();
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

        internal void ShowVictory()
        {
            if (page != Page.Playing || player.Health <= 0) return;
            Freeze();
            Show(Page.Victory);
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
            confirmSkip.SetActive(next == Page.ConfirmSkip);
            shop.SetActive(next == Page.Shop);
            title.SetActive(next == Page.Title);
            pause.SetActive(next == Page.Pause);
            controls.SetActive(next == Page.Controls);
            gameOver.SetActive(next == Page.GameOver);
            victory.SetActive(next == Page.Victory);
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

            title = Panel("Title",.42f);
            Label(title,"서바이벌게임",76,132);
            Action(title,"게임시작",19,StartGame);
            Action(title,"조작법",-49,OpenControls);
            Action(title,"게임종료",-117,Quit);
            confirmSkip = Panel("Confirm skip",.82f);
            Label(confirmSkip,"보강 시간을 끝내고 전투를 시작할까요?",36,86);
            Action(confirmSkip,"네 (Enter)",-25,()=>ResolveSkip(true));
            Action(confirmSkip,"아니오 (Esc)",-93,()=>ResolveSkip(false));
            shop = Panel("Workshop",.89f);
            Label(shop,"장비 정비대",48,234);
            shopStatus = Label(shop,"잔액",25,161);
            shopStatus.color = Brass;
            string[] names = { "소총   [2]", "샷건   [3]", "포탑 1개", "모든 무기 재장전 시간 −20%" };
            for (int i = 0; i < offers.Length; i++)
            {
                var item = (Item)i;
                float y = 92 - 63*i;
                var nameLabel = Label(shop,names[i],24,y);
                nameLabel.alignment = TextAnchor.MiddleLeft;
                nameLabel.rectTransform.sizeDelta = new Vector2(360,50);
                nameLabel.rectTransform.anchoredPosition = new Vector2(-95,y);
                var offer = Action(shop,"구매",y,()=> { supplies.Buy(item); RefreshShop(); });
                var rect = (RectTransform)offer.transform;
                rect.sizeDelta = new Vector2(175,49);
                rect.anchoredPosition = new Vector2(185,y);
                offers[i] = offer;
            }
            Label(shop,"T   보강 시간 건너뛰기",19,-151);
            Action(shop,"돌아가기",-205,CloseShop);
            pause = Panel("Pause",.78f);
            Label(pause,"일시정지",68,130);
            Action(pause,"계속하기",30,Resume);
            Action(pause,"조작법",-38,OpenControls);
            Action(pause,"게임 종료",-106,Quit);
            controls = Panel("Controls",.88f);
            Label(controls,"조작법",55,184);
            BuildControlsList();
            Action(controls,"돌아가기",-202,()=>Show(controlsOrigin));
            gameOver = Panel("Game over",.46f);
            Label(gameOver,"게임오버",90,90);
            Action(gameOver,"현재 라운드부터 재시작",-30,()=>Restart(true));
            Action(gameOver,"처음부터",-98,()=>Restart(false));
            Action(gameOver,"조작법",-166,OpenControls);
            Action(gameOver,"게임 종료",-234,Quit);
            victory = Panel("Victory",.70f);
            Label(victory,"게임 클리어!!",82,90);
            Action(victory,"재시작",-30,()=>Restart(false));
            Action(victory,"조작법",-98,OpenControls);
            Action(victory,"게임 종료",-166,Quit);
            CenterContents(gameOver);
            CenterContents(victory);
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
                ("포탑 설치 취소","마우스 오른쪽"), ("문 보강","E 길게 누르기"), ("정비대를 바라보고 이용","B"), ("보강 시간 건너뛰기","T"), ("일시정지","Esc")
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
            Place(accent.rectTransform,bg.transform,60,3,name=="Workshop"?198:name=="Controls"?135:name=="Title"?73:name=="Pause"?82:23);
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

        void Restart(bool currentRound)
        {
            if (page != Page.GameOver && page != Page.Victory) return;
            FindAnyObjectByType<MainStageRounds>().QueueRestart(currentRound);
            restarting = true;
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
