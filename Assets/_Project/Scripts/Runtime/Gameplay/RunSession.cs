using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Runner
{
    /// <summary>
    /// One run: score (distance x multiplier), coins, collisions, crash and restart.
    /// Listens to the player's trigger contacts.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class RunSession : MonoBehaviour
    {
        public static RunSession Instance { get; private set; }

        public PlayerController player;
        public CameraFollow cameraFollow;
        [Tooltip("Seconds after a crash before a key/tap restarts (stops accidental instant restarts).")]
        public float restartDelay = 0.7f;
        public float crashTrauma = 0.9f;
        [Tooltip("Tap/click anywhere restarts after a crash. Off when the game-over screen has buttons.")]
        public bool allowTapRestart = true;

        /// <summary>Score multiplier (2x power-up on Day 3).</summary>
        public float Multiplier { get; set; } = 1f;
        public int Score => Mathf.FloorToInt(score);
        public int Coins { get; private set; }
        public int BestAtStart { get; private set; }
        public bool IsNewBest { get; private set; }
        public Obstacle LastHit { get; private set; }
        public float DeadTime { get; private set; }

        public event Action<Coin> CoinCollected;
        public event Action<PowerUpKind> PowerUpCollected;
        public event Action<Obstacle> Crashed;

        /// <summary>Return true to absorb a hit (shield power-up, Day 3).</summary>
        public Func<Obstacle, bool> HitInterceptor;

        float score;
        PlayerController bound;

        void Awake()
        {
            Instance = this;
            BestAtStart = SaveData.HighScore;
        }

        void Start() => Bind(player);

        void OnDestroy()
        {
            Bind(null);
            if (Instance == this) Instance = null;
        }

        public void Bind(PlayerController p)
        {
            if (bound) bound.Touched -= OnTouched;
            bound = p;
            player = p;
            if (bound) bound.Touched += OnTouched;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (!gm) return;
            if (gm.State == GameState.Running)
            {
                score += gm.Speed * Time.deltaTime * Multiplier;
            }
            else if (gm.State == GameState.Dead)
            {
                DeadTime += Time.unscaledDeltaTime;
                if (DeadTime >= restartDelay && RestartPressed()) gm.Restart();
            }
        }

        static bool RestartPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame))
                return true;
            var p = Pointer.current;
            return Instance && Instance.allowTapRestart && p != null && p.press.wasPressedThisFrame;
        }

        void OnTouched(Collider c)
        {
            var coin = c.GetComponentInParent<Coin>();
            if (coin)
            {
                if (coin.Collect())
                {
                    Coins += coin.value;
                    CoinCollected?.Invoke(coin);
                }
                return;
            }

            var pickup = c.GetComponentInParent<PowerUpPickup>();
            if (pickup)
            {
                if (pickup.Collect()) PowerUpCollected?.Invoke(pickup.kind);
                return;
            }

            var ob = c.GetComponentInParent<Obstacle>();
            if (!ob) return;
            if (HitInterceptor != null && HitInterceptor(ob)) return;
            Crash(ob);
        }

        public void Crash(Obstacle ob)
        {
            if (player && !player.IsAlive) return;
            LastHit = ob;
            if (player) player.Die();
            var gm = GameManager.Instance;
            if (gm) gm.EndRun();
            if (cameraFollow) cameraFollow.AddTrauma(crashTrauma);
            IsNewBest = SaveData.SubmitRun(Score, Coins);
            DeadTime = 0f;
            Crashed?.Invoke(ob);
        }
    }
}
