using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Giant street hologram (Day 5): a pixel character projected tens of metres tall at the end of the
    /// street. It flickers on with a glitch, idles for a while, then tears up and vanishes.
    /// Main menu: she comes and goes at the far end of the street; her two voice lines play only on her
    /// first visit. During a run: she appears only with each SPEED UP (3000 m, 6000 m, ...), voice and all,
    /// and every speed-up brings her a little closer.
    /// </summary>
    public class Hologram : MonoBehaviour
    {
        public Renderer card;
        public SpriteStrip idle = new SpriteStrip { frames = 4, fps = 4f };
        [Tooltip("Occasional move while shown (optional).")]
        public SpriteStrip flourish = new SpriteStrip { frames = 8, fps = 8f, loop = false };

        [Header("Voice")]
        [Tooltip("Said as she switches on.")]
        public AudioClip appearVoice;
        [Tooltip("Said as she vanishes.")]
        public AudioClip vanishVoice;
        [Tooltip("During a run (speed-ups) she says only this, as she appears.")]
        public AudioClip runVoice;
        [Range(0f, 1f)] public float voiceVolume = 1f;

        [Header("Placement")]
        public Transform player;
        [Tooltip("Main menu: this far behind the runner, at the far end of the street the menu camera looks down.")]
        public float menuDistanceBehind = 140f;
        [Tooltip("Main menu: size multiplier (she towers over the end of the street).")]
        public float menuScale = 1.5f;
        [Tooltip("During a run: this far ahead at the first speed-up...")]
        public float runDistanceAhead = 170f;
        [Tooltip("...and this much closer at each later one...")]
        public float closerPerBoost = 20f;
        [Tooltip("...but never nearer than this.")]
        public float minRunDistance = 90f;
        public float menuFeetHeight = 16f;
        public float runFeetHeight = 4f;

        [Header("Timing (s)")]
        public float appearTime = 1f, vanishTime = 1.4f; // vanish matches the 1.5 s voice line
        public Vector2 showFor = new Vector2(5f, 7f); // fully on screen this long, between her two lines
        public Vector2 menuGap = new Vector2(2f, 4f);

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int GlitchId = Shader.PropertyToID("_Glitch");

        enum Phase { Hidden, Appearing, Showing, Vanishing }
        Phase phase = Phase.Hidden;
        float timer = 1.5f, clock, flourishClock = -1f, spikeTimer;
        MaterialPropertyBlock block;
        GameState lastState = GameState.Ready;
        bool voicedCycle;
        int boostLevel;

        /// <summary>The menu lines are said once per game launch (reset by StaticReset in the editor).</summary>
        public static bool MenuLinesSaid;
        public float CurrentRunDistance => Mathf.Max(minRunDistance, runDistanceAhead - closerPerBoost * Mathf.Max(0, boostLevel - 1));

        public bool Visible => phase != Phase.Hidden;

        Material instance;
        bool menuDraw;
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (card) instance = card.material; // own copy: the depth test changes between menu and run
        }

        /// <summary>Menu: drawn over the buildings (a projection in the sky); run: hidden behind them as normal.</summary>
        void SetMenuDraw(bool on)
        {
            if (menuDraw == on && instance) return;
            menuDraw = on;
            if (instance) instance.SetFloat(ZTestId, on ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
        }

        GameManager boundGm;

        void Start()
        {
            boundGm = GameManager.Instance;
            if (boundGm) boundGm.SpeedBoosted += OnSpeedBoost;
        }

        void OnDestroy()
        {
            if (boundGm) boundGm.SpeedBoosted -= OnSpeedBoost;
        }

        void OnSpeedBoost(int level)
        {
            boostLevel = level;
            ForceAppear();
        }

        /// <summary>Show her now (speed-up banner): switch on if hidden, or stay on longer if already up.</summary>
        public void ForceAppear()
        {
            if (phase == Phase.Hidden || phase == Phase.Vanishing) BeginAppear();
            else if (phase == Phase.Showing) timer = Mathf.Max(timer, Random.Range(showFor.x, showFor.y));
        }

        bool OnMenu => !GameManager.Instance || GameManager.Instance.State == GameState.Ready;

        bool runCycle;

        void BeginAppear()
        {
            runCycle = !OnMenu;
            phase = Phase.Appearing;
            timer = appearTime;
            if (!OnMenu)
            {
                // Play mode: her run line as she appears, the vanish line as she goes.
                voicedCycle = true;
                Say(runVoice ? runVoice : appearVoice);
                return;
            }
            voicedCycle = !MenuLinesSaid;
            if (voicedCycle) MenuLinesSaid = true; // her menu lines are heard once per launch
            if (voicedCycle) Say(appearVoice);
        }

        void BeginVanish()
        {
            phase = Phase.Vanishing;
            timer = vanishTime;
            if (voicedCycle && (OnMenu || runCycle)) Say(vanishVoice);
        }

        void Say(AudioClip clip)
        {
            if (clip && AudioManager.Instance) AudioManager.Instance.PlayVoice(clip, voiceVolume);
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var gm = GameManager.Instance;
            var state = gm ? gm.State : GameState.Ready;
            bool menu = state == GameState.Ready;

            // Leaving the menu: vanish now and come back later during the run.
            if (state != lastState)
            {
                if (lastState == GameState.Ready && (phase == Phase.Appearing || phase == Phase.Showing)) BeginVanish();
                lastState = state;
            }

            var cam = Camera.main;
            if (menu && cam)
            {
                // At the far end of the street behind the runner, facing the menu camera.
                var f = cam.transform.forward;
                f.y = 0f;
                f = f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.back;
                var p = new Vector3(0f, menuFeetHeight, (player ? player.position.z : 0f) - menuDistanceBehind);
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, Vector3.up));
                transform.localScale = Vector3.one * menuScale;
                SetMenuDraw(true);
            }
            else if (player)
            {
                transform.SetPositionAndRotation(new Vector3(0f, runFeetHeight, player.position.z + CurrentRunDistance), Quaternion.identity);
                transform.localScale = Vector3.one;
                SetMenuDraw(false);
            }

            timer -= dt;
            float alpha = 0f, glitch = 0f;
            switch (phase)
            {
                case Phase.Hidden:
                    if (menu && timer <= 0f) BeginAppear(); // in a run only a speed-up calls her
                    break;
                case Phase.Appearing:
                {
                    float k = 1f - Mathf.Clamp01(timer / appearTime);
                    alpha = k * (Random.value < 0.25f ? 0.3f : 1f); // switch-on flicker
                    glitch = 1f - k;
                    if (timer <= 0f) { phase = Phase.Showing; timer = Random.Range(showFor.x, showFor.y); flourishClock = -1f; }
                    break;
                }
                case Phase.Showing:
                    alpha = 1f;
                    spikeTimer -= dt;
                    if (spikeTimer <= 0f) spikeTimer = Random.Range(0.8f, 2.5f);
                    glitch = spikeTimer < 0.12f ? 0.35f : 0f; // a short tear now and then
                    if (flourishClock == -1f && flourish.Valid && Random.value < dt * 0.25f) flourishClock = 0f; // at most once per showing
                    if (timer <= 0f) BeginVanish();
                    break;
                case Phase.Vanishing:
                {
                    float k = Mathf.Clamp01(timer / vanishTime);
                    alpha = k * (Random.value < 0.35f ? 0.2f : 1f);
                    glitch = 1f - k * 0.5f;
                    if (timer <= 0f)
                    {
                        phase = Phase.Hidden;
                        timer = Random.Range(menuGap.x, menuGap.y);
                    }
                    break;
                }
            }

            if (card) card.enabled = phase != Phase.Hidden;
            if (phase == Phase.Hidden || !card) return;

            clock += dt;
            var strip = idle;
            int frame;
            if (flourishClock >= 0f)
            {
                flourishClock += dt;
                frame = Mathf.FloorToInt(flourishClock * flourish.fps);
                if (frame >= flourish.frames) { flourishClock = -2f; frame = 0; }
                else strip = flourish;
            }
            frame = strip == idle ? Mathf.FloorToInt(clock * idle.fps) % Mathf.Max(1, idle.frames) : Mathf.FloorToInt(flourishClock * flourish.fps);
            if (!strip.Valid) return;

            float w = 1f / strip.frames;
            float inset = 0.25f / strip.texture.width;
            card.GetPropertyBlock(block);
            block.SetTexture(BaseMap, strip.texture);
            block.SetVector(BaseMapST, new Vector4(w - inset * 2f, 1f, frame * w + inset, 0f));
            block.SetFloat(AlphaId, alpha);
            block.SetFloat(GlitchId, glitch);
            card.SetPropertyBlock(block);
        }
    }
}
