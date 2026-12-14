using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace TomorinTrial
{
    public sealed partial class InkMainMenu : MonoBehaviour
    {
        [SerializeField] Font inkFont;
        [SerializeField] Font uiFont;
        [SerializeField] RectTransform root, home, network;
        [SerializeField] UnityEngine.UI.RawImage backdrop;
        [SerializeField] UnityEngine.UI.InputField address, port, nickname;
        [SerializeField] UnityEngine.UI.Text status, members;
        [SerializeField] UnityEngine.UI.Button solo, multiplayer, options, quit, host, join, begin, leave, back;
        TrialSettingsPanel settingsView;
        RectTransform settings;
        [SerializeField] CanvasGroup fade;
        InkWeather weather;
        CanvasGroup entries;
        TrialNetworkManager manager;
        bool loading;
        AsyncOperation worldLoad;
        [SerializeField] UnityEngine.UI.Button loadGame;
        UnityEngine.UI.Button resumeGame;
        TrialSaveSlots slots;
        public static bool AutoStartTrial;
        public static bool ReducedMotion { get; private set; }
        public static void SetReducedMotion(bool value) { ReducedMotion = value; TrialSave.SetInt("Ink.ReducedMotion", value ? 1 : 0); }
        public static bool NavigationActive { get; private set; }
        static readonly Color Ink = new Color(.065f, .08f, .08f), Red = new Color(.61f, .18f, .13f), Grey = new Color(.25f, .28f, .27f), Paper = new Color(.98f, .965f, .925f);

        void Start()
        {
            var previous = SceneManager.GetActiveScene();
            if (previous.path == TrialNetworkManager.GameScene && previous != gameObject.scene)
            {
                SceneManager.SetActiveScene(gameObject.scene);
                foreach (var item in previous.GetRootGameObjects()) item.SetActive(false);
                SceneManager.UnloadSceneAsync(previous);
            }
            Time.timeScale = 1; Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            manager = TrialNetworkManager.Current;
            if (!root) BuildVisuals();
            var latest = WorldSave.Latest();
            if (latest != null) resumeGame = HomeButton("ContinueGameButton", "继续游戏");
            LayoutHome();
            loading = false; fade.blocksRaycasts = true;
            InstallSettings();
            NavigationActive = false;
            var chime = CyberMenu.NavigationSound(home.gameObject, "HomeChime");
            foreach (var motion in home.GetComponentsInChildren<InkButtonMotion>())
                motion.BindTitle(chime);
            weather = Camera.main.GetComponent<InkWeather>();
            ReducedMotion = TrialSave.GetInt("Ink.ReducedMotion", 0) == 1;
            AudioListener.volume = TrialSave.GetFloat("Ink.Volume", .7f);
            solo.onClick.AddListener(() => EnterWorld(solo, null));
            loadGame.onClick.AddListener(() => OpenFromHome(loadGame, () =>
                slots = TrialSaveSlots.Open(root, uiFont ? uiFont : inkFont, LoadWorld, () => Show(home))));
            if (resumeGame) resumeGame.onClick.AddListener(() => EnterWorld(resumeGame, latest));
            multiplayer.onClick.AddListener(() => OpenFromHome(multiplayer, () => Show(network)));
            options.onClick.AddListener(() => OpenFromHome(options, () => Show(settings)));
            wardrobeButton.onClick.AddListener(() => OpenFromHome(wardrobeButton, OpenWardrobe));
            quit.onClick.AddListener(() => OpenFromHome(quit, () => StartCoroutine(LeaveMenu(true))));
            bool reopenNetwork = TrialNetworkManager.ConsumeMultiplayerMenuRequest();
            Show(reopenNetwork || manager.Busy || manager.Status.Contains("断开") || manager.Status.Contains("失败") ? network : home);
            if (Camera.main) Camera.main.backgroundColor = Color.black;
            // Begin loading before the title animates. Activation waits for a new game or a save.
            if (home.gameObject.activeSelf && !manager.Busy)
                worldLoad = Preload(TrialNetworkManager.GameScene);
            StartCoroutine(Reveal());
        }
        UnityEngine.UI.Button HomeButton(string name, string caption)
        {
            var button = Instantiate(solo, home);
            button.name = name;
            button.GetComponentInChildren<UnityEngine.UI.Text>().text = caption;
            return button;
        }

        void EnterWorld(UnityEngine.UI.Button button, WorldSave save)
        {
            if (!fade.interactable || loading) return;
            CyberMenu.Click(button, home.GetComponent<AudioSource>());
            LoadWorld(save);
        }

        void LoadWorld(WorldSave save)
        {
            WorldSave.Pending = save;
            StartCoroutine(LeaveMenu(false));
        }

        public void LayoutHome()
        {
            if (!loadGame) loadGame = HomeButton("LoadGameButton", "加载游戏");
            Stretch(home);
            home.pivot=new Vector2(.5f,.5f);
            multiplayer.gameObject.SetActive(false);
            wardrobeButton.gameObject.SetActive(false);
            solo.GetComponentInChildren<UnityEngine.UI.Text>(true).text="新游戏";
            var column=resumeGame ? new[]{resumeGame,solo,loadGame,options,quit}
                : new[]{solo,loadGame,options,quit};
            var topLeft=new Vector2(0,1);
            for(int i=0;i<column.Length;i++)
            {
                var control=column[i];
                var rect=(RectTransform)control.transform;
                rect.pivot=new Vector2(.5f,.5f);
                rect.anchorMin=rect.anchorMax=Vector2.zero;
                rect.sizeDelta=new Vector2(304,72);
                rect.anchoredPosition=new Vector2(215,122+(column.Length-1-i)*78);
                var motion=control.GetComponent<InkButtonMotion>();
                motion.TitleEntry=true;
                motion.EntryDelay=i*.065f;
                motion.Restyle(uiFont ? uiFont : inkFont);
                SetDirectionalNavigation(control,up:column[(i+column.Length-1)%column.Length],down:column[(i+1)%column.Length]);
            }
            var title=home.Find("GameTitle") as RectTransform;
            if(title)
            {
                title.anchorMin=title.anchorMax=topLeft;
                title.pivot=new Vector2(.5f,.5f);
                title.anchoredPosition=new Vector2(211,-175);
                title.sizeDelta=new Vector2(342,228);
                title.GetComponent<UnityEngine.UI.RawImage>().material=Resources.Load<Material>("UI/BellLettering");
            }
            var line=home.Find("TitleDivider");
            if(line)line.gameObject.SetActive(false);
            foreach(Transform child in home)if(child.name.StartsWith("BrassStud", System.StringComparison.Ordinal))child.gameObject.SetActive(false);
        }

        void InstallSettings()
        {
            foreach (var label in options.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                if (label.text == "声音与动效") label.text = "设置";
            settingsView = TrialSettingsPanel.Create(root, uiFont ? uiFont : inkFont, () => Show(home));
            settings = (RectTransform)settingsView.transform;
        }
        void OpenFromHome(UnityEngine.UI.Button button, System.Action open)
        {
            if (!fade.interactable) return;
            fade.interactable = false;
            ClearSelection();
            CyberMenu.Click(button, home.GetComponent<AudioSource>(), () =>
            {
                home.gameObject.SetActive(false);
                fade.interactable = true;
                open();
            });
        }

        IEnumerator Reveal()
        {
            entries = home.gameObject.AddComponent<CanvasGroup>();
            if (ReducedMotion) { fade.alpha = 1; yield break; }
            fade.interactable = fade.blocksRaycasts = false;
            fade.alpha = 1;
            weather.Fade = weather.Continuing ? 0 : 1;
            entries.alpha = 0;
            home.anchoredPosition = Vector2.left * (weather.Continuing ? 110 : 34);
            yield return null;
            yield return null;
            var reveal = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            if (!weather.Continuing)
                reveal.Append(DOVirtual.Float(1, 0, .78f, v => weather.Fade = v).SetEase(Ease.InOutSine));
            reveal.Insert(weather.Continuing ? 0 : .24f, DOVirtual.Float(0, 1, .56f, v => entries.alpha = v).SetEase(Ease.OutSine))
                .Join(home.DOLocalMoveX(0, .64f).SetEase(Ease.OutCubic))
                .OnComplete(() => fade.interactable = fade.blocksRaycasts = true);
        }

        IEnumerator LeaveMenu(bool quitGame)
        {
            if (loading) yield break;
            loading = true;
            fade.interactable = fade.blocksRaycasts = false;
            ClearSelection();
            if (!quitGame)
            {
                if (home.gameObject.activeSelf && !ReducedMotion)
                {
                    yield return DOTween.Sequence().SetUpdate(true).SetLink(gameObject)
                        .Append(home.DOLocalMoveX(-110, .38f).SetEase(Ease.InCubic))
                        .Join(DOVirtual.Float(1, 0, .36f, v => entries.alpha = v).SetEase(Ease.InOutSine))
                        .WaitForCompletion();
                }
                home.gameObject.SetActive(false);
                yield return LoadWithValley(worldLoad ?? Preload(TrialNetworkManager.GameScene), root, weather, false);
                yield break;
            }
            yield return DOVirtual.Float(0, 1, ReducedMotion ? .12f : .46f, v => weather.Fade = v)
                .SetEase(Ease.InOutSine).SetUpdate(true).SetLink(gameObject).WaitForCompletion();
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        internal static IEnumerator ReturnToMenu(TrialHud hud, Camera camera)
        {
            var stage = Resources.LoadAsync<GameObject>("UI/ValleyStage");
            var rain = Resources.LoadAsync<Material>("UI/RainCurtain");
            var music = Resources.LoadAsync<AudioClip>("UI/AfterRain");
            yield return hud.FadeOut();
            yield return stage;
            yield return rain;
            yield return music;
            var root = hud.PrepareTransition();
            var valley = InkWeather.ReturnBackdrop(camera, (GameObject)stage.asset);
            var curtain = Rect("RainOverlay", root, Vector2.zero, Vector2.zero);
            Stretch(curtain);
            curtain.gameObject.AddComponent<UnityEngine.UI.RawImage>().material = (Material)rain.asset;
            valley.Fade = 1;
            yield return null;
            yield return null;
            yield return LoadWithValley(Preload(TrialNetworkManager.MenuScene, LoadSceneMode.Additive), root, valley, true);
        }

        static AsyncOperation Preload(string scene, LoadSceneMode mode = LoadSceneMode.Single)
        {
            var load = SceneManager.LoadSceneAsync(scene, mode);
            load.allowSceneActivation = false;
            return load;
        }

        static IEnumerator LoadWithValley(AsyncOperation load, RectTransform root, InkWeather valley, bool returning)
        {
            var overlay = Rect("LoadingOverlay", root, Vector2.zero, Vector2.zero);
            Stretch(overlay);
            var progress = overlay.gameObject.AddComponent<CanvasGroup>();
            LoadingTip(overlay);
            var fill = LoadingBar(overlay);
            progress.alpha = returning ? 0 : 1;
            const float minimumReadingTime = 1f;
            double readableSince = Time.unscaledTimeAsDouble;
            yield return null;
            float shown = 0;
            while (shown < 1)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 1f/30);
                if (returning && valley.Fade > 0)
                {
                    valley.Fade = Mathf.MoveTowards(valley.Fade, 0, dt * (ReducedMotion ? 10 : 4));
                    progress.alpha = 1 - valley.Fade;
                    readableSince = Time.unscaledTimeAsDouble;
                }
                float readingProgress = (float)((Time.unscaledTimeAsDouble - readableSince) / minimumReadingTime);
                float target = Mathf.Min(Mathf.Clamp01(load.progress / .9f), readingProgress);
                shown = Mathf.MoveTowards(shown, target, dt * 1.8f);
                fill.sizeDelta = new Vector2(360 * shown, 4);
                yield return null;
            }
            yield return DOVirtual.Float(0, 1, ReducedMotion ? .12f : .28f, v =>
            {
                if (!returning) valley.Fade = v;
                progress.alpha = 1 - v;
            }).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(root.gameObject).WaitForCompletion();
            AutoStartTrial = !returning;
            load.allowSceneActivation = true;
        }

        internal static CanvasGroup WorldCurtain()
        {
            var overlay = new GameObject("World fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            Stretch(Panel("Black", overlay.transform, 0, 0, 0, 0, Color.black));
            return overlay.GetComponent<CanvasGroup>();
        }

        static void LoadingTip(RectTransform root)
        {
            var tip = Rect("LoadingTip", root, new Vector2(64, 104), new Vector2(360, 160));
            // Include any new characters in the font subset when changing the tip.
            var font = Resources.Load<Font>("UI/ValleyBody");
            string[] tips =
            {
                "群友最频繁的语句是——看看腿",
                "六重天开播了?真的假的?",
                "八重天开播了!",
                "你可以不扎人，但身上必须有刺",
                "你必须玩完这个游戏，否则奶龙和凑企鹅会配了你"
            };
            TextLine("Title", "你知道吗?", 0, 32);
            Panel("Divider", tip, 0, 52, 360, 2, Color.white);
            TextLine("Body", tips[UnityEngine.Random.Range(0, tips.Length)], 68, 22);

            void TextLine(string name, string content, float y, int size)
            {
                var rect = Rect(name, tip, new Vector2(0, y), new Vector2(360, 160 - y));
                var label = rect.gameObject.AddComponent<UnityEngine.UI.Text>();
                label.font = font;
                label.fontSize = size;
                label.alignment = TextAnchor.UpperLeft;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.raycastTarget = false;
                label.text = content;
                rect.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(1, -1);
            }
        }

        static RectTransform LoadingBar(RectTransform root)
        {
            var track = Panel("Loading", root, 0, 0, 360, 4, new Color(1,1,1,.22f));
            track.anchorMin = track.anchorMax = Vector2.zero;
            track.anchoredPosition = new Vector2(64, 62);
            return Panel("Progress", track, 0, 0, 0, 4, Color.white);
        }

        void Show(RectTransform panel)
        {
            if (panel == network && !networkTitle)
            {
                InstallNetworkLayout();
                foreach (var motion in network.GetComponentsInChildren<InkButtonMotion>(true))
                    motion.Restyle(uiFont ? uiFont : inkFont);
                FitLobbyCard(network, new Vector2(.035f, .04f), new Vector2(.965f, .96f));
                network.gameObject.AddComponent<TrialMobileKeyboardAvoidance>().Configure(network);
                manager.Changed += RefreshNetwork;
                RefreshNetwork();
            }
            if (panel != network)
            {
                CloseRoomBrowser();
                CloseNetworkLevels();
            }
            home.gameObject.SetActive(panel == home); network.gameObject.SetActive(panel == network);
            SetManualNetworkNavigation(panel==network);
            if (panel == settings) settingsView.Show(); else settingsView.Hide();
            if (wardrobePanel)
            {
                bool open = panel == wardrobePanel;
                wardrobePanel.gameObject.SetActive(open);
                if (wardrobeStage) wardrobeStage.SetActive(open);
            }
            ClearSelection();
            if (panel == network)
            {
                if (!manager.Busy) OpenRoomBrowser();
                ClearSelection();
            }
        }
        static void ClearSelection()
        {
            NavigationActive=false;
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
        }
        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
        void Update()
        {
            if (!fade.interactable || loading) return;
            if (Mouse.current != null && (Mouse.current.delta.ReadValue().sqrMagnitude > .1f || Mouse.current.leftButton.wasPressedThisFrame)) NavigationActive = false;
            var keys = Keyboard.current; var pad = Gamepad.current;
            if (keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame || keys.tabKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)) NavigationActive = true;
            var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            var focusedField = selected ? selected.GetComponent<UnityEngine.UI.InputField>() : null;
            if (keys != null && !(focusedField && focusedField.isFocused) &&
                (keys.wKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame)) NavigationActive = true;
            if (pad != null && (pad.dpad.ReadValue().sqrMagnitude > .1f || pad.leftStick.ReadValue().sqrMagnitude > .25f ||
                pad.rightStick.ReadValue().sqrMagnitude > .25f || pad.buttonSouth.wasPressedThisFrame)) NavigationActive = true;
            if(NavigationActive && !selected && !TrialSettingsPanel.InputBlocked && !slots)
            {
                if(home.gameObject.activeSelf)(resumeGame ? resumeGame : solo).Select();
                else if(wardrobePanel && wardrobePanel.gameObject.activeSelf)wardrobeFirst.Select();
            }
            if (UpdateNetworkNavigation(focusedField, pad, keys)) return;
            if (slots) return;
            if (TrialSettingsPanel.InputBlocked) return;
            if (wardrobePanel && wardrobePanel.gameObject.activeSelf &&
                (keys != null && keys.escapeKey.wasPressedThisFrame || pad != null && pad.buttonEast.wasPressedThisFrame))
            { CloseWardrobe(); return; }
            if (keys != null && keys.escapeKey.wasPressedThisFrame && focusedField &&
                (focusedField.isFocused || networkEditEndedFrame == Time.frameCount))
            { focusedField.DeactivateInputField(); return; }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            { if (settings.gameObject.activeSelf) Show(home); else if (network.gameObject.activeSelf && !manager.Busy) { if(roomFormOpen)OpenRoomBrowser();else Show(home); } }
        }
        void OnDestroy()
        {
            SetManualNetworkNavigation(false);
            if (manager) manager.Changed -= RefreshNetwork;
            ReleaseWardrobePreview();
            TrialSave.Save();
        }

        // Called by the Editor builder too: the saved scene contains a fully inspectable Canvas.
        public void InstallTitleArtwork()
        {
            if (!home) return;
            var texture = Resources.Load<Texture2D>("UI/CraneScript");
            if (!texture)
            {
                if (!home.Find("只鹅")) Label(home, "只鹅", -7, 166, 600, 135, 112, Ink);
                if (!home.Find("_智械危机")) Label(home, "_智械危机", 0, 294, 650, 90, 65, Ink);
                return;
            }
            var existing = home.Find("GameTitle");
            var rect = existing ? (RectTransform)existing : Rect("GameTitle", home, new Vector2(-12, 98), new Vector2(620, 310));
            var image = rect.GetComponent<UnityEngine.UI.RawImage>(); if (!image) image = rect.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            image.texture = texture; image.raycastTarget = false;
        }

        public void BuildVisuals()
        {
            var canvas = new GameObject("Ink Start · Canvas", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvas.transform.SetParent(transform, false); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1600, 900); scaler.matchWidthOrHeight = 1;
            root = canvas.GetComponent<RectTransform>(); fade = canvas.AddComponent<CanvasGroup>();
            var bg = Rect("RainOverlay", root, Vector2.zero, Vector2.zero);
            Stretch(bg);
            backdrop = bg.gameObject.AddComponent<UnityEngine.UI.RawImage>();
            backdrop.material = Resources.Load<Material>("UI/RainCurtain");
            backdrop.raycastTarget = false;
            home = Rect("HomePanel", root, new Vector2(110, 0), new Vector2(650, 900));
            solo = Button(home, "单人游玩", 0, 486, 430, 61, "");
            multiplayer = Button(home, "局域网联机", 0, 559, 430, 61, "");
            options = Button(home, "设置", 0, 632, 430, 61, "");
            quit = Button(home, "离开", 0, 705, 430, 61, "");
            InstallWardrobeEntry();
            network = Panel("NetworkPanel", root, 76, 77, 670, 745, new Color(.96f, .945f, .90f, .98f));
            Line(network, 0, 0, 3, 745, Red);
            Label(network, "局域网联机", 33, 76, 590, 68, 48, Ink);
            nickname = Field(network, "你的名字", 38, 208, 590, TrialSave.GetString("Ink.Name", "旅人")); nickname.characterLimit = 12;
            address = Field(network, "房主 IP / 穿透域名", 38, 290, 300, "127.0.0.1"); address.characterLimit = 253;
            port = Field(network, "TCP 端口", 352, 290, 120, "7777"); port.characterLimit = 5; port.contentType = UnityEngine.UI.InputField.ContentType.IntegerNumber;
            host = Button(network, "创建房间", 38, 383, 280, 50, "+"); join = Button(network, "加入房间", 338, 383, 290, 50, "→");
            status = Label(network, "尚未连接", 38, 451, 590, 45, 19, Red);
            members = Label(network, "尚无同伴入庭", 38, 502, 590, 95, 19, Ink);
            begin = Button(network, "共同启程", 38, 607, 280, 50, "▶"); leave = Button(network, "离开房间", 338, 607, 290, 50, "×");
            back = Button(network, "返回", 38, 704, 180, 32, "←");
            network.gameObject.SetActive(false);
            InstallTitleArtwork();
            if (!FindAnyObjectByType<EventSystem>()) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
        static RectTransform Rect(string name, Transform parent, Vector2 point, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform)); var r = obj.GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(point.x, -point.y); r.sizeDelta = size; return r;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }
        static RectTransform Panel(string name, Transform parent, float x, float y, float w, float h, Color tint)
        { var r = Rect(name, parent, new Vector2(x, y), new Vector2(w, h)); var image = r.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = tint; image.raycastTarget = false; return r; }
        void Line(Transform p, float x, float y, float w, float h, Color tint) => Panel("InkRule", p, x, y, w, h, tint);
        UnityEngine.UI.Text Label(Transform p, string text, float x, float y, float w, float h, int size, Color tint, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var r = Rect(text, p, new Vector2(x, y), new Vector2(w, h)); var label = r.gameObject.AddComponent<UnityEngine.UI.Text>(); label.font = size >= 45 ? inkFont : (uiFont ? uiFont : inkFont); label.fontSize = size; label.text = text; label.color = tint; label.alignment = align; label.raycastTarget = false; label.supportRichText = false; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Overflow; return label;
        }
        UnityEngine.UI.Button Button(Transform p, string text, float x, float y, float w, float h, string number)
        {
            var r = Panel(text, p, x, y, w, h, Color.clear); var image = r.GetComponent<UnityEngine.UI.Image>(); image.raycastTarget = true;
            var button = r.gameObject.AddComponent<UnityEngine.UI.Button>(); button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
            var colors = button.colors; colors.disabledColor = new Color(.6f, .6f, .6f, .4f); button.colors = colors;
            var caption = Label(r, text, 44, 0, w - 60, h, 24, Ink);
            if (!string.IsNullOrEmpty(number)) Label(r, number, 10, 0, 30, h, 12, Grey);
            r.gameObject.AddComponent<InkButtonMotion>().Configure(caption.rectTransform, null, image); return button;
        }
        public void RefreshButtonStyles()
        { foreach (var button in GetComponentsInChildren<InkButtonMotion>(true)) button.Restyle(uiFont ? uiFont : inkFont); }
        UnityEngine.UI.InputField Field(Transform p, string title, float x, float y, float w, string value)
        {
            Label(p, title, x, y - 28, title == "你的名字" ? 120 : w, 27, 16, Grey);
            var r = Panel(title, p, x, y, w, 48, new Color(.13f, .14f, .13f, .045f)); var image = r.GetComponent<UnityEngine.UI.Image>(); image.raycastTarget = true;
            var input = r.gameObject.AddComponent<UnityEngine.UI.InputField>(); var text = Label(r, value, 13, 0, w - 26, 48, 22, Ink); input.textComponent = text; input.text = value; input.lineType = UnityEngine.UI.InputField.LineType.SingleLine; input.targetGraphic = image;
            Line(r, 0, 47, w, 1, new Color(.13f, .14f, .13f, .24f)); return input;
        }
    }
}
