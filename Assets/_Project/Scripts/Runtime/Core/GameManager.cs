using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Runner
{
    public enum GameState { Ready, Running, Paused, Dead }

    /// <summary>
    /// Owns the run: state, forward speed (with ramp) and distance travelled.
    /// Distance is tracked here, not from the player's Z, because the floating origin
    /// periodically shifts the world back towards zero.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Speed ramp")]
        [Tooltip("Forward speed at the start of a run (m/s).")]
        public float startSpeed = 14f;
        [Tooltip("Speed cap (m/s).")]
        public float maxSpeed = 30f;
        [Tooltip("Speed gained per second of running (m/s per s).")]
        public float acceleration = 0.15f;

        [Header("Speed boosts (Day 5)")]
        [Tooltip("At every multiple of this distance the speed jumps up and the runner gets an overdrive shield (0 = off).")]
        public float boostEvery = 3000f;
        [Tooltip("Instant speed gained at each boost (m/s).")]
        public float boostAmount = 1.5f;
        [Tooltip("Seconds over which a speed-up eases in.")]
        public float boostSeconds = 5f;
        float boostLeft;
        [Tooltip("After the first boost the speed keeps creeping up this slowly (m/s per s)...")]
        public float lateAcceleration = 0.01f;
        [Tooltip("...up to this cap (m/s).")]
        public float lateMaxSpeed = 38f;

        /// <summary>Raised when a speed boost happens (1 = first boost at boostEvery metres).</summary>
        public event Action<int> SpeedBoosted;
        public int BoostLevel { get; private set; }
        /// <summary>Speed cap that applies right now.</summary>
        public float CurrentCap => BoostLevel > 0 ? lateMaxSpeed : maxSpeed;
        public float CurrentAcceleration => BoostLevel > 0 ? lateAcceleration : acceleration;

        [Header("Flow")]
        [Tooltip("Start running as soon as the scene loads (Day 1). The main menu will turn this off later.")]
        public bool autoStart = true;

        public GameState State { get; private set; } = GameState.Ready;
        public float Speed { get; private set; }
        public float Distance { get; private set; }
        public float RunTime { get; private set; }

        public event Action<GameState> StateChanged;

        /// <summary>Set by "Run again": the next scene load skips the main menu and starts running.</summary>
        public static bool SkipMenuOnce;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Speed = startSpeed;
            Time.timeScale = 1f;
#if UNITY_ANDROID || UNITY_IOS
            Application.targetFrameRate = 60; // mobile defaults to 30
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
#endif
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            if (autoStart || SkipMenuOnce)
            {
                SkipMenuOnce = false;
                StartRun();
            }
        }

        public void StartRun()
        {
            if (State == GameState.Running) return;
            Speed = startSpeed;
            Distance = 0f;
            RunTime = 0f;
            BoostLevel = 0;
            boostLeft = 0f;
            SetState(GameState.Running);
        }

        /// <summary>Called when the player dies.</summary>
        public void EndRun()
        {
            if (State != GameState.Running) return;
            SetState(GameState.Dead);
        }

        public void Pause()
        {
            if (State != GameState.Running) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(GameState.Running);
        }

        /// <summary>Reloads the scene. skipMenu = true starts a new run straight away; false returns to the main menu.</summary>
        public void Restart(bool skipMenu = true)
        {
            SkipMenuOnce = skipMenu;
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else Debug.LogWarning("[Runner] Active scene is not in Build Settings; cannot reload.");
        }

        void Update()
        {
            if (State != GameState.Running) return;
            float dt = Time.deltaTime;
            Speed = Mathf.MoveTowards(Speed, CurrentCap, CurrentAcceleration * dt);
            if (boostLeft > 0f)
            {
                // A speed-up eases in over boostSeconds instead of jumping.
                float add = Mathf.Min(boostLeft, boostAmount / Mathf.Max(0.1f, boostSeconds) * dt);
                boostLeft -= add;
                Speed = Mathf.Min(lateMaxSpeed, Speed + add);
            }
            Distance += Speed * dt;
            if (boostEvery > 0f && Distance >= boostEvery * (BoostLevel + 1))
            {
                BoostLevel++;
                boostLeft += boostAmount;
                SpeedBoosted?.Invoke(BoostLevel);
            }
            RunTime += dt;
        }

        void SetState(GameState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }
    }
}
