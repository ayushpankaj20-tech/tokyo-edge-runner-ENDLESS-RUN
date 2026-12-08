using System;
using System.Collections.Generic;
using UnityEngine;

namespace Runner
{    /// <summary>
    /// Timed power-ups: magnet pulls nearby coins in, shield absorbs one crash (and smashes the obstacle),
    /// 2X doubles the score multiplier. Picking up an active one refreshes its timer.
    /// </summary>
    public class PowerUpController : MonoBehaviour
    {
        public static PowerUpController Instance { get; private set; }

        public RunSession session;
        public PlayerController player;
        [Tooltip("Bubble around the player, shown while the shield is up.")]
        public GameObject shieldVisual;
        [Tooltip("Gold bubble of the overdrive shield (speed boosts, Day 5).")]
        public GameObject overdriveVisual;
        [Tooltip("Seconds of overdrive shield given at each speed boost: smashes through everything.")]
        public float overdriveDuration = 6f;

        public float magnetDuration = 10f;
        public float shieldDuration = 12f;
        public float doubleDuration = 12f;
        [Tooltip("Coins this far ahead (and in any lane) are pulled in.")]
        public float magnetRange = 10f;
        public float magnetPullSpeed = 30f;
        [Tooltip("Grace time after the shield pops, so the rest of the same obstacle can't hit you.")]
        public float invulnerableAfterShieldHit = 0.6f;

        public event Action<PowerUpKind> Activated, Expired;
        public event Action<Obstacle> ShieldBroke;
        /// <summary>An obstacle smashed by the overdrive shield.</summary>
        public event Action<Obstacle> Smashed;
        public event Action OverdriveStarted;

        float overdrive;
        public float OverdriveRemaining => overdrive;
        public bool OverdriveActive => overdrive > 0f;
        GameManager boundGm;

        readonly float[] remaining = new float[3];
        float invulnerable;
        RunSession bound;

        public float Remaining(PowerUpKind k) => remaining[(int)k];
        public bool IsActive(PowerUpKind k) => remaining[(int)k] > 0f;
        public bool IsInvulnerable => invulnerable > 0f;

        public float Duration(PowerUpKind k)
        {
            switch (k)
            {
                case PowerUpKind.Magnet: return magnetDuration;
                case PowerUpKind.Shield: return shieldDuration;
                default: return doubleDuration;
            }
        }

        void Awake() => Instance = this;

        void Start()
        {
            Bind(session);
            if (shieldVisual) shieldVisual.SetActive(false);
            if (overdriveVisual) overdriveVisual.SetActive(false);
            boundGm = GameManager.Instance;
            if (boundGm) boundGm.SpeedBoosted += OnBoost;
        }

        void OnBoost(int level) => ActivateOverdrive(overdriveDuration);

        /// <summary>Gold shield: every obstacle touched is smashed, nothing is used up.</summary>
        public void ActivateOverdrive(float seconds)
        {
            overdrive = Mathf.Max(overdrive, seconds);
            if (overdriveVisual) overdriveVisual.SetActive(true);
            OverdriveStarted?.Invoke();
        }

        void OnDestroy()
        {
            if (boundGm) boundGm.SpeedBoosted -= OnBoost;
            Bind(null);
            if (Instance == this) Instance = null;
        }

        public void Bind(RunSession s)
        {
            if (bound)
            {
                bound.PowerUpCollected -= Activate;
                if (bound.HitInterceptor == (Func<Obstacle, bool>)Intercept) bound.HitInterceptor = null;
            }
            bound = s;
            session = s;
            if (bound)
            {
                bound.PowerUpCollected += Activate;
                bound.HitInterceptor = Intercept;
            }
        }

        public void Activate(PowerUpKind k)
        {
            remaining[(int)k] = Duration(k);
            if (k == PowerUpKind.DoubleScore && session) session.Multiplier = 2f;
            if (k == PowerUpKind.Shield && shieldVisual) shieldVisual.SetActive(true);
            Activated?.Invoke(k);
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm && gm.State != GameState.Running) return;
            float dt = Time.deltaTime;
            if (invulnerable > 0f) invulnerable -= dt;
            if (overdrive > 0f)
            {
                overdrive -= dt;
                if (overdrive <= 0f && overdriveVisual) overdriveVisual.SetActive(false);
            }

            for (int i = 0; i < remaining.Length; i++)
            {
                if (remaining[i] <= 0f) continue;
                remaining[i] -= dt;
                if (remaining[i] <= 0f) Expire((PowerUpKind)i);
            }

            if (IsActive(PowerUpKind.Magnet) && player) PullCoins(dt);
        }

        void Expire(PowerUpKind k)
        {
            remaining[(int)k] = 0f;
            if (k == PowerUpKind.DoubleScore && session) session.Multiplier = 1f;
            if (k == PowerUpKind.Shield && shieldVisual) shieldVisual.SetActive(false);
            Expired?.Invoke(k);
        }

        bool Intercept(Obstacle ob)
        {
            if (invulnerable > 0f) return true;
            if (overdrive > 0f)
            {
                Smashed?.Invoke(ob);
                if (ob)
                {
                    var po = ob.GetComponent<PooledObject>();
                    if (po) po.Release();
                    else ob.gameObject.SetActive(false);
                }
                return true;
            }
            if (!IsActive(PowerUpKind.Shield)) return false;

            invulnerable = invulnerableAfterShieldHit;
            ShieldBroke?.Invoke(ob);
            if (ob)
            {
                var po = ob.GetComponent<PooledObject>();
                if (po) po.Release();
                else ob.gameObject.SetActive(false);
            }
            Expire(PowerUpKind.Shield);
            return true;
        }

        void PullCoins(float dt)
        {
            Vector3 target = player.transform.position + Vector3.up * 0.9f;
            for (int i = Coin.Active.Count - 1; i >= 0; i--)
            {
                var c = Coin.Active[i];
                Vector3 cp = c.transform.position;
                float dz = cp.z - target.z;
                if (dz < -1.5f || dz > magnetRange) continue;
                c.transform.position = Vector3.MoveTowards(cp, target, magnetPullSpeed * dt);
            }
        }
    }
}
