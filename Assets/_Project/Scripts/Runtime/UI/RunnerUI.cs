using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Runner
{
    /// <summary>
    /// All menus and the HUD, built in code at startup (no hand-made UI to maintain):
    /// main menu, HUD (score, coin counter top-right, power-up timers, pause button), pause,
    /// game over, settings and credits. Safe-area aware for notched phones; Esc / Android Back
    /// pauses and goes back.
    /// </summary>
    public class RunnerUI : MonoBehaviour
    {
        [Header("Assets")]
        public Font titleFont;
        public Font bodyFont;
        public Sprite panelSprite;
        public Sprite roundSprite;
        public TextAsset creditsText;

        [Header("Scene")]
        public PlayerAppearance appearance;
        public InputReader input;

        public static readonly Color Cyan = new Color(0.15f, 0.9f, 1f);
        public static readonly Color Magenta = new Color(1f, 0.25f, 0.8f);
        public static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
        static readonly Color PanelBg = new Color(0.03f, 0.02f, 0.08f, 0.86f);

        public enum Screen { None, Menu, Hud, Pause, GameOver, Settings, Credits }
        public Screen Current { get; private set; }

        RectTransform safeRoot;
        Rect lastSafe;
        GameObject menu, hud, pause, gameOver, settings, credits;
        Screen settingsReturn = Screen.Menu;

        Text scoreText, bestText, multText, coinText, fpsText, hintText;
        RectTransform coinBadge;
        readonly GameObject[] puRows = new GameObject[3];
        readonly Text[] puLabels = new Text[3];
        readonly Image[] puBars = new Image[3];
        Text goScore, goBest, goCoins, goNewBest, menuStats, skinLabel, qualityLabel, speedFxLabel, fpsLabel;
        GameObject skinRow, musicRow;
        Button pauseMusicButton;

        void NextRunMusic()
        {
            var am = AudioManager.Instance;
            if (am) am.NextRunTrack();
            RefreshPauseMusic();
        }

        void RefreshPauseMusic()
        {
            if (!pauseMusicButton) return;
            var am = AudioManager.Instance;
            pauseMusicButton.gameObject.SetActive(am && am.HasRunChoice);
            if (am) pauseMusicButton.GetComponentInChildren<Text>().text = am.RunTrackLabel;
        }
        Text musicLabel;

        void ToggleMusic()
        {
            var am = AudioManager.Instance;
            if (!am) return;
            am.ToggleMenuMusic();
            RefreshMenu();
        }
        float coinPunch, fps, hintTimer, worldTimer;
        Text worldTitle, worldSub, storyText;
        float storyTimer;
        bool storyDone;
        /// <summary>The story line appears at this distance, stays a few seconds, then fades out (once per run).</summary>
        public float storyAtDistance = 300f;
        public float storySeconds = 4f;
        ChunkSpawner spawner;
        Coroutine gameOverRoutine;

        GameManager gm;
        RunSession session;
        PowerUpController powerUps;

        // =================================================================== lifecycle

        void Awake()
        {
            GameSettings.Load();
            EnsureEventSystem();
            Build();
            ShowOnly(Screen.None);
        }

        void Start()
        {
            gm = GameManager.Instance;
            session = RunSession.Instance;
            powerUps = PowerUpController.Instance;
            if (gm) gm.StateChanged += OnState;
            if (session) session.CoinCollected += OnCoin;
            spawner = FindAnyObjectByType<ChunkSpawner>();
            if (spawner) spawner.PlayerWorldChanged += OnWorldChanged;
            if (gm) gm.SpeedBoosted += OnSpeedBoost;
            if (AudioManager.Instance) AudioManager.Instance.MusicChanged += OnMusicChanged;
            OnState(gm ? gm.State : GameState.Ready);
        }

        void OnDestroy()
        {
            if (gm) gm.StateChanged -= OnState;
            if (session) session.CoinCollected -= OnCoin;
            if (spawner) spawner.PlayerWorldChanged -= OnWorldChanged;
            if (gm) gm.SpeedBoosted -= OnSpeedBoost;
            if (AudioManager.Instance) AudioManager.Instance.MusicChanged -= OnMusicChanged;
        }

        void OnMusicChanged()
        {
            if (Current == Screen.Menu) RefreshMenu();
            if (Current == Screen.Pause) RefreshPauseMusic();
        }

        void OnSpeedBoost(int level)
        {
            ShowBanner("OVERDRIVE SHIELD", "SPEED UP!", Gold);
            // No speed-up sound: the hologram appears with her voice line instead.
        }

        /// <summary>Day 5: big "ENTERING ..." banner when the run crosses into another world.</summary>
        void OnWorldChanged(int world)
        {
            if (!spawner || (gm && gm.State != GameState.Running)) return;
            ShowWorldBanner(spawner.WorldName(world), world);
        }

        public void ShowWorldBanner(string worldName, int world)
        {
            ShowBanner("WELCOME TO", worldName, world == 0 ? Cyan : world == 1 ? Magenta : new Color(1f, 0.3f, 0.45f));
            if (AudioManager.Instance) AudioManager.Instance.WorldEnter();
        }

        /// <summary>Top-of-screen banner (kept clear of the track so it never hides an obstacle).</summary>
        public void ShowBanner(string sub, string title, Color color)
        {
            worldSub.text = sub;
            worldTitle.text = title;
            worldTitle.color = color;
            worldTimer = 2.8f;
        }

        public bool WorldBannerVisible => worldTimer > 0f;

        static void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        void OnState(GameState s)
        {
            if (gameOverRoutine != null) { StopCoroutine(gameOverRoutine); gameOverRoutine = null; }
            if (input) input.inputEnabled = s == GameState.Running;
            switch (s)
            {
                case GameState.Ready: RefreshMenu(); ShowOnly(Screen.Menu); break;
                case GameState.Running:
                    bool fresh = Current != Screen.Pause;
                    ShowOnly(Screen.Hud);
                    if (fresh && spawner) ShowBanner("WELCOME TO", spawner.WorldName(spawner.PlayerWorld), Cyan);
                    if (fresh) { storyDone = false; storyTimer = 0f; }
                    if (session) coinText.text = session.Coins.ToString();
                    break;
                case GameState.Paused: ShowOnly(Screen.Pause); RefreshPauseMusic(); break;
                case GameState.Dead: gameOverRoutine = StartCoroutine(ShowGameOverSoon()); break;
            }
        }

        IEnumerator ShowGameOverSoon()
        {
            yield return new WaitForSecondsRealtime(0.8f);
            RefreshGameOver();
            ShowOnly(Screen.GameOver);
            if (session && session.IsNewBest && AudioManager.Instance) AudioManager.Instance.NewBest();
            gameOverRoutine = null;
        }

        void ShowOnly(Screen s)
        {
            Current = s;
            menu.SetActive(s == Screen.Menu);
            hud.SetActive(s == Screen.Hud || s == Screen.Pause);
            pause.SetActive(s == Screen.Pause);
            gameOver.SetActive(s == Screen.GameOver);
            settings.SetActive(s == Screen.Settings);
            credits.SetActive(s == Screen.Credits);
            if (s == Screen.Credits && creditPages != null) ShowCreditPage(0);
        }

        void Update()
        {
            UpdateSafeArea();
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.08f);
            fpsText.gameObject.SetActive(GameSettings.ShowFps);
            if (GameSettings.ShowFps) fpsText.text = $"{fps:0} FPS";

            HandleBackKey();
            if (Current == Screen.Hud || Current == Screen.Pause) UpdateHud();
        }

        void HandleBackKey()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return; // Escape = Android Back button
            switch (Current)
            {
                case Screen.Hud: if (gm) gm.Pause(); break;
                case Screen.Pause: Resume(); break;
                case Screen.Settings: CloseSettings(); break;
                case Screen.Credits: Back(Screen.Menu); break;
                case Screen.GameOver: GoToMenu(); break;
                case Screen.Menu:
                    if (Application.platform == RuntimePlatform.Android) Application.Quit();
                    break;
            }
        }

        void UpdateSafeArea()
        {
            var sa = UnityEngine.Screen.safeArea;
            if (sa == lastSafe || UnityEngine.Screen.width <= 0 || UnityEngine.Screen.height <= 0) return;
            lastSafe = sa;
            safeRoot.anchorMin = new Vector2(sa.xMin / UnityEngine.Screen.width, sa.yMin / UnityEngine.Screen.height);
            safeRoot.anchorMax = new Vector2(sa.xMax / UnityEngine.Screen.width, sa.yMax / UnityEngine.Screen.height);
        }

        // =================================================================== actions

        void Play()
        {
            if (AudioManager.Instance) AudioManager.Instance.StartRun();
            if (gm) gm.StartRun();
            hintTimer = PlayerPrefs.GetInt("runner.runs", 0) < 3 ? 4.5f : 0f;
            PlayerPrefs.SetInt("runner.runs", PlayerPrefs.GetInt("runner.runs", 0) + 1);
        }

        void Resume() { if (gm) gm.Resume(); }
        void RunAgain() { if (gm) gm.Restart(true); }
        void GoToMenu() { if (gm) gm.Restart(false); }

        void OpenSettings(Screen from)
        {
            settingsReturn = from;
            RefreshSettings();
            ShowOnly(Screen.Settings);
        }

        void CloseSettings()
        {
            GameSettings.Save();
            Back(settingsReturn);
        }

        void Back(Screen s)
        {
            if (AudioManager.Instance) AudioManager.Instance.Back();
            if (s == Screen.Menu) RefreshMenu();
            ShowOnly(s);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void OnCoin(Coin c)
        {
            if (session) coinText.text = session.Coins.ToString();
            coinPunch = 1f;
        }

        // =================================================================== refresh

        void UpdateHud()
        {
            if (!session) return;
            scoreText.text = session.Score.ToString("N0");
            int best = Mathf.Max(session.BestAtStart, session.Score);
            bestText.text = $"BEST {best:N0}";
            bool x2 = session.Multiplier > 1f;
            multText.gameObject.SetActive(x2);
            if (x2) multText.text = $"x{session.Multiplier:0}";

            coinPunch = Mathf.MoveTowards(coinPunch, 0f, Time.unscaledDeltaTime * 5f);
            coinBadge.localScale = Vector3.one * (1f + 0.25f * coinPunch);

            int slot = 0;
            for (int i = 0; i < 3; i++)
            {
                var k = (PowerUpKind)i;
                bool on = powerUps && powerUps.IsActive(k);
                puRows[i].SetActive(on);
                if (!on) continue;
                ((RectTransform)puRows[i].transform).anchoredPosition = new Vector2(-32f, -160f - slot++ * 78f);
                float rem = powerUps.Remaining(k);
                puLabels[i].text = $"{PowerUpPickup.NameOf(k)}  {rem:0.0}";
                puBars[i].fillAmount = rem / powerUps.Duration(k);
            }

            if (hintTimer > 0f)
            {
                hintTimer -= Time.unscaledDeltaTime;
                var c = hintText.color;
                c.a = Mathf.Clamp01(hintTimer);
                hintText.color = c;
            }
            hintText.gameObject.SetActive(hintTimer > 0f);

            if (worldTimer > 0f)
            {
                worldTimer -= Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(worldTimer / 0.6f) * Mathf.Clamp01((2.8f - worldTimer) / 0.25f);
                var tc = worldTitle.color; tc.a = a; worldTitle.color = tc;
                var sc = worldSub.color; sc.a = a; worldSub.color = sc;
                worldTitle.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Clamp01((worldTimer - 2.3f) / 0.5f));
            }
            // Story line: at the 300 m mark it fades in, stays a moment, then fades out (once per run).
            if (!storyDone && gm && gm.Distance >= storyAtDistance && storyTimer <= 0f) storyTimer = storySeconds;
            if (storyTimer > 0f)
            {
                if (Current != Screen.Pause) storyTimer -= Time.unscaledDeltaTime;
                if (storyTimer <= 0f) storyDone = true;
                float a = Mathf.Clamp01((storySeconds - storyTimer) / 0.5f) * Mathf.Clamp01(storyTimer / 1f);
                var sc2 = storyText.color; sc2.a = a; storyText.color = sc2;
            }
            storyText.gameObject.SetActive(storyTimer > 0f && Current != Screen.Pause);

            bool banner = worldTimer > 0f && Current != Screen.Pause; // never under the PAUSED title
            worldTitle.gameObject.SetActive(banner);
            worldSub.gameObject.SetActive(banner);
        }

        void RefreshMenu()
        {
            menuStats.text = $"BEST  {SaveData.HighScore:N0}        COINS  {SaveData.TotalCoins:N0}";
            skinRow.SetActive(appearance && appearance.Count > 1);
            if (appearance && appearance.Count > 0) skinLabel.text = appearance.NameOf(appearance.CurrentIndex);
            var am = AudioManager.Instance;
            musicRow.SetActive(am && am.HasMenuChoice);
            if (am) musicLabel.text = am.MenuMusicLabel;
        }

        void RefreshGameOver()
        {
            if (!session) return;
            goScore.text = session.Score.ToString("N0");
            goNewBest.gameObject.SetActive(session.IsNewBest);
            goBest.text = $"BEST  {SaveData.HighScore:N0}";
            goCoins.text = $"+{session.Coins}     TOTAL {SaveData.TotalCoins:N0}";
        }

        void RefreshSettings()
        {
            qualityLabel.text = GameSettings.QualityName(GameSettings.Quality);
            speedFxLabel.text = GameSettings.SpeedEffects ? "ON" : "OFF";
            fpsLabel.text = GameSettings.ShowFps ? "ON" : "OFF";
        }

        // =================================================================== build

        void Build()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.6f;
            canvasGo.AddComponent<GraphicRaycaster>();

            safeRoot = R("SafeArea", canvasGo.transform);
            Stretch(safeRoot);

            BuildHud();
            BuildMenu();
            BuildPause();
            BuildGameOver();
            BuildSettings();
            BuildCredits();

            // Bottom-left: the top centre belongs to the "WELCOME TO ..." banner.
            fpsText = Label(safeRoot, "", 26, new Color(1f, 1f, 1f, 0.6f), TextAnchor.LowerLeft, false);
            Place(fpsText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 16f), new Vector2(300f, 40f));
        }

        void BuildHud()
        {
            hud = R("HUD", safeRoot).gameObject;
            Stretch((RectTransform)hud.transform);

            // Pause button (top-left)
            var pauseBtn = MakeButton(hud.transform, "II", Cyan, () => { if (gm) gm.Pause(); }, 104f, 104f, 44);
            Place((RectTransform)pauseBtn.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(104f, 104f));

            // Score (top-left, next to pause)
            scoreText = Label(hud.transform, "0", 84, Color.white, TextAnchor.UpperLeft, true);
            Place(scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(164f, -22f), new Vector2(700f, 100f));
            AddGlow(scoreText, Cyan);
            bestText = Label(hud.transform, "BEST 0", 30, new Color(0.7f, 0.85f, 1f, 0.85f), TextAnchor.UpperLeft, false);
            Place(bestText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -118f), new Vector2(600f, 40f));
            multText = Label(hud.transform, "x2", 56, Gold, TextAnchor.UpperLeft, true);
            Place(multText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -160f), new Vector2(300f, 70f));
            AddGlow(multText, Gold);

            // Coin counter (top-right): big coin badge + count
            var coinPanel = Panel(hud.transform, PanelBg, Gold);
            Place(coinPanel.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(330f, 110f));
            coinBadge = CoinIcon(coinPanel.transform, 86f);
            Place(coinBadge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(86f, 86f));
            coinText = Label(coinPanel.transform, "0", 68, Gold, TextAnchor.MiddleRight, true);
            Place(coinText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(210f, 100f));
            AddGlow(coinText, Gold);

            // Power-up timers (under the coins)
            for (int i = 0; i < 3; i++)
            {
                var k = (PowerUpKind)i;
                var color = PowerUpPickup.ColorOf(k);
                var row = Panel(hud.transform, PanelBg, color);
                Place(row.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -160f - i * 78f), new Vector2(330f, 66f));
                var dot = Img(row.transform, roundSprite, color);
                Place(dot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 4f), new Vector2(30f, 30f));
                puLabels[i] = Label(row.transform, PowerUpPickup.NameOf(k), 26, color, TextAnchor.MiddleLeft, true);
                Place(puLabels[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 6f), new Vector2(260f, 40f));
                var barBg = Img(row.transform, panelSprite, new Color(1f, 1f, 1f, 0.12f));
                Place(barBg.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(58f, 10f), new Vector2(255f, 8f));
                puBars[i] = Img(barBg.transform, null, color);
                Stretch(puBars[i].rectTransform);
                puBars[i].type = Image.Type.Filled;
                puBars[i].fillMethod = Image.FillMethod.Horizontal;
                puRows[i] = row.gameObject;
                row.gameObject.SetActive(false);
            }

            hintText = Label(hud.transform, "SWIPE OR ARROW KEYS      LEFT / RIGHT = LANE      UP = JUMP      DOWN = SLIDE", 34, Color.white, TextAnchor.MiddleCenter, true);
            Place(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(1700f, 60f));
            AddGlow(hintText, Cyan);
            hintText.gameObject.SetActive(false);

            worldSub = Label(hud.transform, "WELCOME TO", 28, Color.white, TextAnchor.MiddleCenter, false);
            Place(worldSub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(900f, 44f));
            AddGlow(worldSub, new Color(0f, 0f, 0f, 0.9f));
            worldTitle = Label(hud.transform, "TOKYO", 70, Cyan, TextAnchor.MiddleCenter, true);
            Place(worldTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(900f, 90f));
            AddGlow(worldTitle, new Color(0f, 0f, 0f, 0.95f), 3f);
            worldSub.gameObject.SetActive(false);
            worldTitle.gameObject.SetActive(false);

            storyText = Label(hud.transform, GameInfo.CheckpointLine, 34, Magenta, TextAnchor.MiddleCenter, true);
            storyText.fontStyle = FontStyle.Italic;
            Place(storyText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(1400f, 56f));
            AddGlow(storyText, new Color(0f, 0f, 0f, 0.95f), 2f);
            storyText.gameObject.SetActive(false);
        }

        void BuildMenu()
        {
            menu = R("Menu", safeRoot).gameObject;
            Stretch((RectTransform)menu.transform);
            var shade = Img(menu.transform, null, new Color(0.01f, 0f, 0.04f, 0.35f));
            Stretch(shade.rectTransform);

            var title = Label(menu.transform, GameInfo.Title, 150, Color.white, TextAnchor.MiddleCenter, true);
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1800f, 180f));
            AddGlow(title, Magenta, 4f);
            // Signature in red, bottom right, just above the BEST / COINS line.
            var byline = Label(menu.transform, "BY " + GameInfo.Author, 32, new Color(1f, 0.16f, 0.22f), TextAnchor.MiddleRight, true);
            Place(byline.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 84f), new Vector2(700f, 46f));
            AddGlow(byline, new Color(0f, 0f, 0f, 0.95f), 2f);
            var sub = Label(menu.transform, GameInfo.Subtitle, 30, Cyan, TextAnchor.MiddleCenter, false);
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -275f), new Vector2(1600f, 50f));
            var tag = Label(menu.transform, GameInfo.Tagline, 28, Magenta, TextAnchor.MiddleCenter, true);
            tag.fontStyle = FontStyle.Italic;
            Place(tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -316f), new Vector2(1600f, 44f));
            AddGlow(tag, new Color(0f, 0f, 0f, 0.9f));

            var col = Column(menu.transform, 22f);
            Place((RectTransform)col.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-470f, -95f), new Vector2(600f, 520f));
            MakeButton(col.transform, "PLAY", Cyan, Play, 560f, 120f, 58);
            MakeButton(col.transform, "SETTINGS", Magenta, () => OpenSettings(Screen.Menu));
            MakeButton(col.transform, "CREDITS", Magenta, () => ShowOnly(Screen.Credits));
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                MakeButton(col.transform, "QUIT", new Color(0.6f, 0.6f, 0.8f), Quit);

            // Runner skin selector (only shown with more than one skin)
            skinRow = R("SkinRow", menu.transform).gameObject;
            Place((RectTransform)skinRow.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-470f, 118f), new Vector2(560f, 84f));
            var left = MakeButton(skinRow.transform, "<", Cyan, () => { if (appearance) { appearance.Next(-1); RefreshMenu(); } }, 90f, 90f, 40);
            Place((RectTransform)left.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
            var right = MakeButton(skinRow.transform, ">", Cyan, () => { if (appearance) { appearance.Next(1); RefreshMenu(); } }, 90f, 90f, 40);
            Place((RectTransform)right.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
            skinLabel = Label(skinRow.transform, "RUNNER", 38, Color.white, TextAnchor.MiddleCenter, true);
            Place(skinLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360f, 90f));

            // Music selector under the runner selector: CURRENT (built-in) or NEW (your track).
            musicRow = R("MusicRow", menu.transform).gameObject;
            Place((RectTransform)musicRow.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-470f, 34f), new Vector2(560f, 70f));
            var mLeft = MakeButton(musicRow.transform, "<", Magenta, ToggleMusic, 70f, 70f, 34);
            Place((RectTransform)mLeft.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(70f, 70f));
            var mRight = MakeButton(musicRow.transform, ">", Magenta, ToggleMusic, 70f, 70f, 34);
            Place((RectTransform)mRight.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(70f, 70f));
            musicLabel = Label(musicRow.transform, "MUSIC  NEW", 30, Color.white, TextAnchor.MiddleCenter, true);
            Place(musicLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(380f, 70f));

            menuStats = Label(menu.transform, "", 34, Gold, TextAnchor.MiddleRight, true);
            Place(menuStats.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(1000f, 60f));
        }

        void BuildPause()
        {
            pause = R("Pause", safeRoot).gameObject;
            Stretch((RectTransform)pause.transform);
            Stretch(Img(pause.transform, null, new Color(0f, 0f, 0.02f, 0.6f)).rectTransform);
            var t = Label(pause.transform, "PAUSED", 120, Color.white, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 300f), new Vector2(1200f, 150f));
            AddGlow(t, Cyan, 3f);
            var col = Column(pause.transform, 22f);
            Place((RectTransform)col.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(600f, 600f));
            MakeButton(col.transform, "RESUME", Cyan, Resume, 560f, 110f, 50);
            // Switch the run music (fades to the other track).
            pauseMusicButton = MakeButton(col.transform, "MUSIC  CURRENT", Gold, NextRunMusic);
            MakeButton(col.transform, "RESTART", Magenta, RunAgain);
            MakeButton(col.transform, "SETTINGS", Magenta, () => OpenSettings(Screen.Pause));
            MakeButton(col.transform, "MAIN MENU", new Color(0.6f, 0.6f, 0.8f), GoToMenu);
        }

        void BuildGameOver()
        {
            gameOver = R("GameOver", safeRoot).gameObject;
            Stretch((RectTransform)gameOver.transform);
            Stretch(Img(gameOver.transform, null, new Color(0.05f, 0f, 0.04f, 0.55f)).rectTransform);

            var card = Panel(gameOver.transform, PanelBg, Magenta);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(900f, 620f));
            var t = Label(card.transform, "CRASHED", 96, Magenta, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(860f, 120f));
            AddGlow(t, Magenta, 3f);
            goScore = Label(card.transform, "0", 120, Color.white, TextAnchor.MiddleCenter, true);
            Place(goScore.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -175f), new Vector2(860f, 150f));
            AddGlow(goScore, Cyan, 3f);
            goNewBest = Label(card.transform, "NEW BEST!", 46, Gold, TextAnchor.MiddleCenter, true);
            Place(goNewBest.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(860f, 60f));
            AddGlow(goNewBest, Gold, 2f);
            goBest = Label(card.transform, "", 34, new Color(0.75f, 0.85f, 1f), TextAnchor.MiddleCenter, false);
            Place(goBest.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -385f), new Vector2(860f, 50f));

            var coinRow = R("Coins", card.transform);
            Place(coinRow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -455f), new Vector2(700f, 70f));
            var icon = CoinIcon(coinRow, 56f);
            Place(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(56f, 56f));
            goCoins = Label(coinRow, "", 40, Gold, TextAnchor.MiddleLeft, true);
            Place(goCoins.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(115f, 0f), new Vector2(580f, 60f));

            var row = R("Buttons", gameOver.transform);
            Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -360f), new Vector2(1000f, 120f));
            var again = MakeButton(row, "RUN AGAIN", Cyan, RunAgain, 520f, 116f, 50);
            Place((RectTransform)again.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(520f, 116f));
            var menuBtn = MakeButton(row, "MENU", new Color(0.6f, 0.6f, 0.8f), GoToMenu, 420f, 116f, 46);
            Place((RectTransform)menuBtn.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(420f, 116f));
        }

        void BuildSettings()
        {
            settings = R("Settings", safeRoot).gameObject;
            Stretch((RectTransform)settings.transform);
            Stretch(Img(settings.transform, null, new Color(0f, 0f, 0.03f, 0.75f)).rectTransform);
            var card = Panel(settings.transform, PanelBg, Cyan);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 960f));
            var t = Label(card.transform, "SETTINGS", 80, Color.white, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 100f));
            AddGlow(t, Cyan, 3f);

            float y = -160f;
            SliderRow(card.transform, "MASTER", y, () => GameSettings.Master, v => { GameSettings.Master = v; GameSettings.Apply(); }); y -= 92f;
            SliderRow(card.transform, "MUSIC", y, () => GameSettings.Music, v => GameSettings.Music = v); y -= 92f;
            SliderRow(card.transform, "EFFECTS", y, () => GameSettings.Sfx, v => GameSettings.Sfx = v); y -= 110f;
            qualityLabel = ToggleRow(card.transform, "GRAPHICS", y, () =>
            {
                GameSettings.Quality = GameSettings.Quality <= 0 ? 1 : 0;
                GameSettings.Apply();
                RefreshSettings();
            }); y -= 92f;
            speedFxLabel = ToggleRow(card.transform, "SPEED LINES", y, () => { GameSettings.SpeedEffects = !GameSettings.SpeedEffects; RefreshSettings(); }); y -= 92f;
            fpsLabel = ToggleRow(card.transform, "SHOW FPS", y, () => { GameSettings.ShowFps = !GameSettings.ShowFps; RefreshSettings(); });

            var back = MakeButton(card.transform, "BACK", Magenta, CloseSettings, 420f, 100f, 44);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(420f, 96f));
        }

        // =================================================================== credits (2 pages)

        readonly struct CreditEntry
        {
            public readonly string title, author, licence, use;
            public readonly Color accent;
            public CreditEntry(string title, string author, string licence, string use, Color accent)
            { this.title = title; this.author = author; this.licence = licence; this.use = use; this.accent = accent; }
        }

        static readonly Color Green = new Color(0.35f, 1f, 0.6f);

        /// <summary>Page 1: the maker + the art. Keep in step with CREDITS.md.</summary>
        static readonly CreditEntry[] CreditsArt =
        {
            new CreditEntry("CYBERPUNK GAME KIT", "Quaternius", "CC0", "OSAKA skybridge, neon signs, KAI 3D", Cyan),
            new CreditEntry("CYBERPUNK PIXEL CHARACTERS", "CraftPix.net", "CraftPix free licence", "Biker, Punk, Cyborg, hologram", Magenta),
            new CreditEntry("NIGHT CITY TEXTURES", "ambientCG", "CC0", "Facades, wet asphalt, concrete", Gold),
            new CreditEntry("SHANGHAI BUND HDRI", "Greg Zaal / Poly Haven", "CC0", "Night sky and reflections", Green),
        };

        static readonly Color Coral = new Color(1f, 0.45f, 0.35f);

        /// <summary>Page 2: the music and the voice, under the big MAIN MUSIC card.</summary>
        static readonly CreditEntry[] CreditsMusic =
        {
            new CreditEntry("HOLOGRAM VOICE LINES", "Original voice owner / artist", "All rights theirs", "Her lines when she appears and vanishes", Coral),
            new CreditEntry("VIRTUAL RUSH", "vitalezzz / OpenGameArt", "CC0", "Side music in runs", Cyan),
            new CreditEntry("SPACE CITY", "MintoDog / OpenGameArt", "CC0", "Side music on the menu", Magenta),
            new CreditEntry("SOUND EFFECTS", "Kenney", "CC0", "Interface, Sci-fi, Digital Audio, Impact packs", Gold),
        };

        /// <summary>Page 3: type, tools and thanks.</summary>
        static readonly CreditEntry[] CreditsTools =
        {
            new CreditEntry("ORBITRON FONT", "Matt McInerney", "SIL Open Font License 1.1", "All the text", Green),
            new CreditEntry("MADE WITH UNITY 6", "URP + Input System", "AI-assisted code", "All art and audio made by people", new Color(0.7f, 0.75f, 1f)),
            new CreditEntry("SPECIAL THANKS", "juggsi & kyra", "For the main music", "Go listen: juggsi - Topic on YouTube", Magenta),
            new CreditEntry("AND YOU", "Every free-asset creator", "Thank you", "...and everyone who plays", Cyan),
        };

        public const string MainSongTitle = "NO SIGNAL 2 (SLOWED)";
        public const string MainSongArtists = "JUGGSI & KYRA";
        public const string MainSongUrl = "https://www.youtube.com/results?search_query=juggsi+no+signal+2+slowed";

        public const string GitHubUrl = "https://github.com/ayushpankaj20-tech";

        GameObject[] creditPages;
        Text creditPageLabel;
        int creditPage;

        void BuildCredits()
        {
            credits = R("Credits", safeRoot).gameObject;
            Stretch((RectTransform)credits.transform);
            Stretch(Img(credits.transform, null, new Color(0f, 0f, 0.03f, 0.82f)).rectTransform);
            var card = Panel(credits.transform, PanelBg, Magenta);
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1560f, 960f));
            var t = Label(card.transform, "CREDITS", 76, Color.white, TextAnchor.MiddleCenter, true);
            Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(1400f, 96f));
            AddGlow(t, Magenta, 3f);

            creditPages = new GameObject[3];

            // ---- Page 1: maker + art
            var p1 = R("Page1", card.transform);
            Place(p1, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 660f));
            creditPages[0] = p1.gameObject;

            var hero = Panel(p1, new Color(0.06f, 0.03f, 0.12f, 0.98f), Cyan);
            Place(hero.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1420f, 220f));
            var game = Label(hero.transform, GameInfo.Title, 54, Cyan, TextAnchor.MiddleCenter, true);
            Place(game.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(1380f, 64f));
            AddGlow(game, Cyan, 2f);
            var by = Label(hero.transform, "A GAME BY " + GameInfo.Author, 40, Color.white, TextAnchor.MiddleCenter, true);
            Place(by.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(1380f, 54f));
            var gh = MakeButton(hero.transform, "GITHUB.COM/AYUSHPANKAJ20-TECH", Gold, () => Application.OpenURL(GitHubUrl), 760f, 64f, 30);
            Place((RectTransform)gh.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(760f, 64f));

            var art = Label(p1, "WORLDS  &  ART", 34, Gold, TextAnchor.MiddleLeft, true);
            Place(art.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -236f), new Vector2(800f, 50f));
            for (int i = 0; i < CreditsArt.Length; i++)
                CreditCard(p1, CreditsArt[i], i % 2, i / 2, -292f, 172f);

            // ---- Page 2: music + voice (the main track gets the big card)
            var p2 = R("Page2", card.transform);
            Place(p2, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 660f));
            creditPages[1] = p2.gameObject;

            var song = Panel(p2, new Color(0.1f, 0.02f, 0.1f, 0.98f), Magenta);
            Place(song.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1420f, 220f));
            var tag = Label(song.transform, "MAIN MUSIC", 26, Gold, TextAnchor.MiddleLeft, true);
            Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -16f), new Vector2(600f, 36f));
            var songTitle = Label(song.transform, MainSongTitle, 56, Magenta, TextAnchor.MiddleLeft, true);
            Place(songTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -50f), new Vector2(1000f, 70f));
            AddGlow(songTitle, Magenta, 2f);
            var artists = Label(song.transform, "BY " + MainSongArtists, 44, Color.white, TextAnchor.MiddleLeft, true);
            Place(artists.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -122f), new Vector2(1000f, 56f));
            var rights = Label(song.transform, "ALL RIGHTS BELONG TO THE ARTISTS  -  MENU + RUN MUSIC", 22, new Color(0.75f, 0.8f, 0.95f), TextAnchor.MiddleLeft, true);
            Place(rights.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 12f), new Vector2(1000f, 32f));
            var listen = MakeButton(song.transform, "LISTEN", Gold, () => Application.OpenURL(MainSongUrl), 300f, 80f, 34);
            Place((RectTransform)listen.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-36f, 0f), new Vector2(300f, 80f));

            for (int i = 0; i < CreditsMusic.Length; i++)
                CreditCard(p2, CreditsMusic[i], i % 2, i / 2, -236f, 172f);

            // ---- Page 3: type, tools, thanks
            var p3 = R("Page3", card.transform);
            Place(p3, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(1440f, 660f));
            creditPages[2] = p3.gameObject;
            var tools = Label(p3, "TYPE,  TOOLS  &  THANKS", 34, Gold, TextAnchor.MiddleLeft, true);
            Place(tools.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, 0f), new Vector2(900f, 50f));
            for (int i = 0; i < CreditsTools.Length; i++)
                CreditCard(p3, CreditsTools[i], i % 2, i / 2, -56f, 190f);

            // ---- Pager + back
            var prev = MakeButton(card.transform, "<", Cyan, () => ShowCreditPage(creditPage - 1), 100f, 90f, 44);
            Place((RectTransform)prev.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-470f, 34f), new Vector2(100f, 90f));
            var next = MakeButton(card.transform, ">", Cyan, () => ShowCreditPage(creditPage + 1), 100f, 90f, 44);
            Place((RectTransform)next.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 34f), new Vector2(100f, 90f));
            creditPageLabel = Label(card.transform, "1 / 3", 36, Color.white, TextAnchor.MiddleCenter, true);
            Place(creditPageLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-310f, 34f), new Vector2(200f, 90f));

            var back = MakeButton(card.transform, "BACK", Magenta, () => Back(Screen.Menu), 380f, 90f, 42);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(330f, 34f), new Vector2(380f, 90f));
            ShowCreditPage(0);
        }

        void ShowCreditPage(int page)
        {
            creditPage = ((page % creditPages.Length) + creditPages.Length) % creditPages.Length;
            for (int i = 0; i < creditPages.Length; i++) creditPages[i].SetActive(i == creditPage);
            creditPageLabel.text = $"{creditPage + 1} / {creditPages.Length}";
        }

        /// <summary>One credit as its own card: big title, author, licence badge, what it is used for.</summary>
        void CreditCard(Transform page, CreditEntry e, int col, int row, float top, float rowHeight)
        {
            const float w = 700f;
            float h = rowHeight - 16f;
            var c = Panel(page, new Color(0.04f, 0.03f, 0.09f, 0.98f), e.accent);
            Place(c.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(col == 0 ? -360f : 360f, top - row * rowHeight), new Vector2(w, h));

            var bar = Img(c.transform, null, e.accent);
            Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(8f, h - 26f));

            var title = Label(c.transform, e.title, 32, e.accent, TextAnchor.UpperLeft, true);
            Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -14f), new Vector2(w - 50f, 44f));
            var author = Label(c.transform, e.author, 30, Color.white, TextAnchor.UpperLeft, true);
            Place(author.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -58f), new Vector2(w - 50f, 40f));
            var use = Label(c.transform, e.use, 22, new Color(0.75f, 0.8f, 0.95f), TextAnchor.UpperLeft, false);
            Place(use.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -98f), new Vector2(w - 50f, 32f));
            var lic = Label(c.transform, e.licence.ToUpperInvariant(), 20, Gold, TextAnchor.LowerRight, true);
            Place(lic.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 10f), new Vector2(w - 60f, 30f));
        }

        void SliderRow(Transform parent, string label, float y, Func<float> get, Action<float> set)
        {
            var l = Label(parent, label, 38, Color.white, TextAnchor.MiddleLeft, true);
            Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(80f, y), new Vector2(380f, 70f));

            var root = R("Slider_" + label, parent);
            Place(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(470f, y - 20f), new Vector2(540f, 30f));
            // Decorative images are not clickable by default (Img): the slider's track and knob must be,
            // or the mouse passes straight through and the slider can't be dragged. The hit area is
            // taller than the 30 px track so it is easy to grab.
            var hitArea = Img(root, null, new Color(0f, 0f, 0f, 0f));
            hitArea.raycastTarget = true;
            Place(hitArea.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            hitArea.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            hitArea.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            hitArea.rectTransform.offsetMin = new Vector2(-24f, -36f);
            hitArea.rectTransform.offsetMax = new Vector2(24f, 36f);
            var bg = Img(root, panelSprite, new Color(1f, 1f, 1f, 0.12f));
            Stretch(bg.rectTransform);
            var fillArea = R("Fill Area", root);
            Stretch(fillArea);
            var fill = Img(fillArea, panelSprite, Cyan);
            fill.type = Image.Type.Sliced;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.sizeDelta = Vector2.zero; // the slider drives the anchors; size must not add to them
            var handleArea = R("Handle Area", root);
            Stretch(handleArea);
            var handle = Img(handleArea, roundSprite, Color.white);
            handle.raycastTarget = true;
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);
            handle.rectTransform.sizeDelta = new Vector2(48f, 18f); // 30 px track + 18 = 48 px knob
            AddGlow(handle, Cyan, 2f);

            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = get();
            s.onValueChanged.AddListener(v => set(v));
        }

        Text ToggleRow(Transform parent, string label, float y, Action toggle)
        {
            var l = Label(parent, label, 38, Color.white, TextAnchor.MiddleLeft, true);
            Place(l.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(80f, y), new Vector2(420f, 70f));
            var b = MakeButton(parent, "", Cyan, toggle, 400f, 76f, 34);
            Place((RectTransform)b.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(560f, y + 3f), new Vector2(400f, 76f));
            return b.GetComponentInChildren<Text>();
        }

        // =================================================================== UI helpers

        static RectTransform R(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor;
            r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
        }

        Text Label(Transform parent, string text, int size, Color color, TextAnchor align, bool title)
        {
            var r = R("Text", parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = title ? titleFont : bodyFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Image Img(Transform parent, Sprite sprite, Color color)
        {
            var r = R("Image", parent);
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
            return img;
        }

        Image Panel(Transform parent, Color fill, Color edge)
        {
            fill.a = Mathf.Max(fill.a, 0.97f); // Outline draws copies behind the panel; a see-through fill would show them
            var img = Img(parent, panelSprite, fill);
            var o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(edge.r, edge.g, edge.b, 0.9f);
            o.effectDistance = new Vector2(2.5f, -2.5f);
            return img;
        }

        static void AddGlow(Graphic g, Color c, float size = 2f)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(c.r, c.g, c.b, 0.55f);
            o.effectDistance = new Vector2(size, -size);
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(c.r, c.g, c.b, 0.35f);
            s.effectDistance = new Vector2(-size, size);
        }

        /// <summary>Coin badge drawn from round UI images: gold rim, darker face, inner ring and a shine.</summary>
        RectTransform CoinIcon(Transform parent, float size)
        {
            var root = R("CoinIcon", parent);
            root.sizeDelta = new Vector2(size, size);
            var rim = Img(root, roundSprite, Gold);
            Stretch(rim.rectTransform);
            AddGlow(rim, Gold, 3f);
            var face = Img(root, roundSprite, new Color(0.85f, 0.55f, 0.08f));
            Place(face.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.76f, size * 0.76f));
            var ring = Img(root, roundSprite, new Color(1f, 0.86f, 0.35f));
            Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            var inner = Img(root, roundSprite, new Color(0.9f, 0.62f, 0.12f));
            Place(inner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.36f, size * 0.36f));
            var shine = Img(root, roundSprite, new Color(1f, 1f, 0.9f, 0.9f));
            Place(shine.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-size * 0.2f, size * 0.2f), new Vector2(size * 0.16f, size * 0.16f));
            return root;
        }

        Button MakeButton(Transform parent, string label, Color accent, Action onClick, float w = 520f, float h = 96f, int fontSize = 40)
        {
            var img = Panel(parent, new Color(0.02f + accent.r * 0.1f, 0.02f + accent.g * 0.1f, 0.05f + accent.b * 0.14f, 1f), accent);
            img.raycastTarget = true;
            var r = img.rectTransform;
            r.sizeDelta = new Vector2(w, h);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.9f, 1.9f, 2.1f);
            cb.selectedColor = new Color(1.5f, 1.5f, 1.7f);
            cb.pressedColor = new Color(2.6f, 2.6f, 2.8f);
            cb.colorMultiplier = 1.5f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            var t = Label(r, label, fontSize, Color.Lerp(accent, Color.white, 0.55f), TextAnchor.MiddleCenter, true);
            Stretch(t.rectTransform);
            b.onClick.AddListener(() =>
            {
                if (AudioManager.Instance) AudioManager.Instance.Click();
                onClick();
            });
            return b;
        }

        static VerticalLayoutGroup Column(Transform parent, float spacing)
        {
            var r = R("Column", parent);
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = false;
            v.childControlHeight = false;
            v.childForceExpandWidth = false;
            v.childForceExpandHeight = false;
            return v;
        }
    }
}
