using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Stage01
{
    [DefaultExecutionOrder(-80)]
    public sealed class Stage01Menu : MonoBehaviour
    {
        enum Page { Playing, Pause, Controls, Falling, GameOver, Restarting }
        Page page;
        static Stage01Menu active;
        internal static bool BlocksGameplay => active && active.page != Page.Playing;
        static readonly Color Brass = new Color(.92f,.73f,.39f);
        Stage01Player player;
        Canvas canvas;
        Font font;
        GameObject pause, controls, gameOver;
        Volume deathVolume;
        AudioSource deathImpact;
        float savedTime, elapsed;
        bool savedAudio;
        Vector3 eyeStart, eyeEnd;
        Quaternion startRotation, endRotation;

        internal void Initialize(Stage01Player owner)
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

        void Update()
        {
            if (!player) return;
            if (page == Page.Falling) { Fall(); return; }
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            switch (page)
            {
                case Page.Playing: Freeze(); Show(Page.Pause); break;
                case Page.Controls: Show(Page.Pause); break;
                case Page.Pause: Resume(); break;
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

        void Show(Page next)
        {
            if (!canvas) Build();
            page = next;
            canvas.enabled = next != Page.Playing;
            pause.SetActive(next == Page.Pause);
            controls.SetActive(next == Page.Controls);
            gameOver.SetActive(next == Page.GameOver);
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

            pause = Panel("Pause",.78f);
            Label(pause,"일시정지",68,130);
            Action(pause,"계속하기",30,Resume);
            Action(pause,"조작법",-38,()=>Show(Page.Controls));
            Action(pause,"게임 종료",-106,Quit);
            controls = Panel("Controls",.88f);
            Label(controls,"조작법",55,184);
            Label(controls,"WASD   이동       Shift   달리기       Space   점프",28,86);
            Label(controls,"마우스 왼쪽   발사       R   재장전       1 / 2 / 3   무기 선택",26,27);
            Label(controls,"L   손전등       F   포탑 배치 / 재개       E 길게   문 보강",26,-32);
            Action(controls,"돌아가기",-141,()=>Show(Page.Pause));
            gameOver = Panel("Game over",.46f);
            Label(gameOver,"게임오버",90,90);
            Action(gameOver,"재시작하기",-30,Restart);
            Action(gameOver,"게임 종료",-98,Quit);
        }

        GameObject Panel(string name,float opacity)
        {
            var bg = new GameObject(name,typeof(Image)).GetComponent<Image>();
            bg.transform.SetParent(canvas.transform,false);
            var r = bg.rectTransform;
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.sizeDelta = Vector2.zero;
            bg.color = new Color(.027f,.034f,.035f,opacity);
            var accent = new GameObject("Accent",typeof(Image)).GetComponent<Image>();
            Place(accent.rectTransform,bg.transform,60,3,name=="Controls"?135:name=="Pause"?82:23);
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

        void Action(GameObject parent,string title,float y,UnityEngine.Events.UnityAction callback)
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
        }

        void Restart()
        {
            if (page != Page.GameOver) return;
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
            if (font) Destroy(font);
            if (deathVolume && deathVolume.HasInstantiatedProfile()) Destroy(deathVolume.profile);
        }
    }
}
