using UnityEngine;

namespace Runner
{
    /// <summary>One horizontal strip of equal, square frames (CraftPix sheets: 48x48 per frame).</summary>
    [System.Serializable]
    public class SpriteStrip
    {
        public Texture2D texture;
        [Min(1)] public int frames = 1;
        public float fps = 10f;
        public bool loop = true;

        public bool Valid => texture;
    }

    /// <summary>
    /// Pixel-art runner skin (Day 5). A camera-facing card under Player/Visual flips through sprite-strip
    /// frames chosen from the PlayerController's state: idle on the menu (with an occasional combo flourish),
    /// run (frame rate follows speed), jump or a somersault, a lean-back slide, a hurt flash when the
    /// shield breaks, a fist-pump on power-ups and the death fall. The card pivots at the feet, so the
    /// slide tilt and the lane-change lean rotate around the ground contact.
    /// Frames are picked with a property block on one material, so the sheets need no slicing.
    /// </summary>
    public class PixelSpriteSkin : MonoBehaviour
    {
        [Header("Strips")]
        public SpriteStrip idle = new SpriteStrip { fps = 6f };
        public SpriteStrip run = new SpriteStrip { frames = 6, fps = 12f };
        public SpriteStrip jump = new SpriteStrip { frames = 4, fps = 6f, loop = false };
        [Tooltip("Somersault, used for some jumps.")]
        public SpriteStrip flip = new SpriteStrip { frames = 6, fps = 9f, loop = false };
        public SpriteStrip death = new SpriteStrip { frames = 6, fps = 10f, loop = false };
        public SpriteStrip hurt = new SpriteStrip { frames = 2, fps = 8f, loop = false };
        [Tooltip("Played once when a power-up is collected (run + punch).")]
        public SpriteStrip cheer = new SpriteStrip { frames = 6, fps = 14f, loop = false };
        [Tooltip("Played now and then while waiting on the main menu.")]
        public SpriteStrip flourish = new SpriteStrip { frames = 8, fps = 12f, loop = false };

        [Header("Card")]
        public Transform pivot;
        public Renderer card;

        [Header("Feel")]
        [Range(0f, 1f)] public float flipChance = 0.35f;
        public Vector2 runFps = new Vector2(11f, 19f);
        [Tooltip("Height scale while sliding (folds down like the orb). The run frames keep playing.")]
        public float slideSquash = 0.45f;
        [Tooltip("Optional lean-back while sliding (degrees). 0 = just fold down.")]
        public float slideTilt = 0f;
        public float leanAngle = 7f;
        [Tooltip("Extra yaw of the card (degrees). 0 = faces the camera.")]
        public float yawOffset = 0f;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");

        PlayerController player;
        RunSession session;
        PowerUpController powerUps;
        MaterialPropertyBlock block;
        SpriteStrip current, oneShot;
        float clock, oneShotClock, tilt, roll, lastX, flourishTimer;
        int shownFrame = -1;
        Texture shownTexture;
        bool flipping, dead;

        public string CurrentStrip => current == null ? "" :
            current == idle ? "idle" : current == run ? "run" : current == jump ? "jump" : current == flip ? "flip" :
            current == death ? "death" : current == hurt ? "hurt" : current == cheer ? "cheer" : current == flourish ? "flourish" : "?";
        public int CurrentFrame => shownFrame;
        public float Tilt => tilt;
        public float Squash => squash;
        float squash = 1f;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            flourishTimer = Random.Range(3f, 6f);
        }

        void OnEnable()
        {
            player = GetComponentInParent<PlayerController>();
            if (player)
            {
                player.Jumped += OnJumped;
                player.Died += OnDied;
                lastX = player.transform.position.x;
            }
        }

        void Start()
        {
            session = RunSession.Instance;
            powerUps = PowerUpController.Instance;
            if (session) session.PowerUpCollected += OnPowerUp;
            if (powerUps) powerUps.ShieldBroke += OnShieldBroke;
            Show(idle, 0);
        }

        void OnDisable()
        {
            if (player)
            {
                player.Jumped -= OnJumped;
                player.Died -= OnDied;
            }
            if (session) session.PowerUpCollected -= OnPowerUp;
            if (powerUps) powerUps.ShieldBroke -= OnShieldBroke;
        }

        void OnJumped()
        {
            flipping = flip.Valid && Random.value < flipChance;
            clock = 0f;
            oneShot = null;
        }

        void OnDied()
        {
            dead = true;
            clock = 0f;
            oneShot = null;
        }

        void OnShieldBroke(Obstacle _) => PlayOnce(hurt);
        void OnPowerUp(PowerUpKind _) => PlayOnce(cheer);

        public void PlayOnce(SpriteStrip s)
        {
            if (s == null || !s.Valid || dead) return;
            oneShot = s;
            oneShotClock = 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Choose(dt, out var strip, out int frame);
            Show(strip, frame);
            Orient(dt);
        }

        void Choose(float dt, out SpriteStrip strip, out int frame)
        {
            clock += dt;
            var gm = GameManager.Instance;

            if (dead || (player && !player.IsAlive))
            {
                strip = death.Valid ? death : idle;
                frame = FrameAt(strip, clock);
                return;
            }

            bool grounded = !player || player.IsGrounded;
            bool sliding = player && player.IsSliding;
            bool ready = gm && gm.State == GameState.Ready;

            if (oneShot != null && grounded && !sliding)
            {
                oneShotClock += dt;
                if (oneShotClock < oneShot.frames / Mathf.Max(1f, oneShot.fps))
                {
                    strip = oneShot;
                    frame = FrameAt(oneShot, oneShotClock);
                    return;
                }
                oneShot = null;
            }

            if (ready)
            {
                flourishTimer -= dt;
                if (flourishTimer <= 0f && flourish.Valid)
                {
                    flourishTimer = Random.Range(4f, 7f);
                    PlayOnce(flourish);
                }
                strip = idle;
                frame = FrameAt(idle, clock);
                return;
            }

            if (!grounded)
            {
                if (flipping)
                {
                    // Spread the somersault over the airtime of a normal jump.
                    float air = player ? player.jumpDuration : 0.72f;
                    strip = flip;
                    frame = Mathf.Min(flip.frames - 1, Mathf.FloorToInt(clock / Mathf.Max(0.05f, air) * flip.frames));
                }
                else
                {
                    strip = jump.Valid ? jump : run;
                    frame = FrameAt(strip, clock);
                }
                return;
            }

            // Run: frame rate follows forward speed.
            float speed01 = 0f;
            if (gm && gm.maxSpeed > gm.startSpeed)
                speed01 = Mathf.InverseLerp(gm.startSpeed, gm.maxSpeed, gm.Speed);
            float fps = Mathf.Lerp(runFps.x, runFps.y, speed01);
            runClock += dt * fps;
            strip = run;
            frame = Mathf.FloorToInt(runClock) % Mathf.Max(1, run.frames);
        }

        float runClock;

        static int FrameAt(SpriteStrip s, float t)
        {
            int f = Mathf.FloorToInt(t * Mathf.Max(0.01f, s.fps));
            return s.loop ? f % Mathf.Max(1, s.frames) : Mathf.Min(f, s.frames - 1);
        }

        void Show(SpriteStrip s, int frame)
        {
            if (s == null || !s.Valid || !card) return;
            if (s == current && frame == shownFrame && shownTexture == s.texture) return;
            current = s;
            shownFrame = frame;
            shownTexture = s.texture;

            // Inset by a hair so point sampling never bleeds a column of the neighbouring frame.
            float w = 1f / s.frames;
            float inset = 0.25f / s.texture.width;
            card.GetPropertyBlock(block);
            block.SetTexture(BaseMap, s.texture);
            block.SetTexture(EmissionMap, s.texture);
            block.SetVector(BaseMapST, new Vector4(w - inset * 2f, 1f, frame * w + inset, 0f));
            card.SetPropertyBlock(block);
        }

        void Orient(float dt)
        {
            if (!pivot) return;
            var cam = Camera.main;
            Vector3 fwd = cam ? cam.transform.forward : Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;

            bool sliding = player && player.IsSliding && player.IsAlive;
            float k = 1f - Mathf.Exp(-22f * dt);
            tilt = Mathf.Lerp(tilt, sliding ? slideTilt : 0f, k);
            squash = Mathf.Lerp(squash, sliding ? slideSquash : 1f, k);
            pivot.localScale = new Vector3(1f + (1f - squash) * 0.25f, squash, 1f);

            float x = player ? player.transform.position.x : 0f;
            float vx = dt > 0f ? (x - lastX) / dt : 0f;
            lastX = x;
            float laneSpeed = player ? player.laneWidth / Mathf.Max(0.01f, player.laneChangeDuration) : 20f;
            roll = Mathf.Lerp(roll, -Mathf.Clamp(vx / laneSpeed, -1f, 1f) * leanAngle, 1f - Mathf.Exp(-14f * dt));

            pivot.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up)
                             * Quaternion.Euler(0f, yawOffset, tilt + roll);
        }
    }
}
