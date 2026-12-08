using System.Collections;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Juice: particle bursts for coins, power-ups, shield pops and crashes; hit-stop + shake on a crash.
    /// Listens to gameplay events only, so gameplay code never depends on effects.
    /// </summary>
    public class GameFeel : MonoBehaviour
    {
        public RunSession session;
        public PowerUpController powerUps;
        public PlayerController player;
        public CameraFollow cameraFollow;

        [Header("Effect prefabs")]
        public GameObject coinBurst;
        public GameObject pickupBurst;
        public GameObject shieldBurst;
        public GameObject crashBurst;

        [Header("Crash")]
        public float hitStopSeconds = 0.12f;
        [Range(0.01f, 1f)] public float hitStopTimeScale = 0.05f;
        public bool hidePlayerOnCrash = true;

        void Start()
        {
            if (session)
            {
                session.CoinCollected += OnCoin;
                session.PowerUpCollected += OnPowerUp;
                session.Crashed += OnCrash;
            }
            if (powerUps) { powerUps.ShieldBroke += OnShieldBroke; powerUps.Smashed += OnShieldBroke; }
        }

        void OnDestroy()
        {
            if (session)
            {
                session.CoinCollected -= OnCoin;
                session.PowerUpCollected -= OnPowerUp;
                session.Crashed -= OnCrash;
            }
            if (powerUps) { powerUps.ShieldBroke -= OnShieldBroke; powerUps.Smashed -= OnShieldBroke; }
            if (Time.timeScale != 1f) Time.timeScale = 1f;
        }

        Vector3 PlayerCenter => player ? player.transform.position + Vector3.up * 0.9f : Vector3.zero;

        void OnCoin(Coin c) => Spawn(coinBurst, c.transform.position, null);

        void OnPowerUp(PowerUpKind k)
        {
            Spawn(pickupBurst, PlayerCenter, PowerUpPickup.ColorOf(k));
            if (cameraFollow) cameraFollow.AddTrauma(0.15f);
        }

        void OnShieldBroke(Obstacle ob)
        {
            Spawn(shieldBurst, ob ? ob.transform.position + Vector3.up * 1.2f : PlayerCenter, null);
            if (cameraFollow) cameraFollow.AddTrauma(0.45f);
        }

        void OnCrash(Obstacle ob)
        {
            Spawn(crashBurst, PlayerCenter, null);
            if (hidePlayerOnCrash && player && player.visual) player.visual.gameObject.SetActive(false);
            if (hitStopSeconds > 0f) StartCoroutine(HitStop());
        }

        IEnumerator HitStop()
        {
            Time.timeScale = hitStopTimeScale;
            yield return new WaitForSecondsRealtime(hitStopSeconds);
            Time.timeScale = 1f;
        }

        static void Spawn(GameObject prefab, Vector3 pos, Color? tint)
        {
            if (!prefab) return;
            var po = PoolManager.GetOrCreate().Spawn(prefab, pos, Quaternion.identity, null);
            if (tint.HasValue)
            {
                var main = po.GetComponent<ParticleSystem>().main;
                main.startColor = tint.Value;
            }
        }
    }
}
