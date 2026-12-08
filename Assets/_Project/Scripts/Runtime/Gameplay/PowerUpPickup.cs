using System;
using System.Collections.Generic;
using UnityEngine;

namespace Runner
{
    public enum PowerUpKind { Magnet, Shield, DoubleScore }

    /// <summary>Floating, spinning pickup on the track.</summary>
    public class PowerUpPickup : MonoBehaviour, IPoolable
    {
        public PowerUpKind kind;
        public Transform visual;
        public float spinSpeed = 120f;
        public float bobHeight = 0.15f;
        public float bobSpeed = 3f;

        public bool Collected { get; private set; }
        public static readonly List<PowerUpPickup> Active = new List<PowerUpPickup>();

        float phase;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public void OnSpawned()
        {
            Collected = false;
            phase = UnityEngine.Random.value * 6f;
        }

        void Update()
        {
            if (!visual) return;
            visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
            var lp = visual.localPosition;
            lp.y = Mathf.Sin((Time.time + phase) * bobSpeed) * bobHeight;
            visual.localPosition = lp;
        }

        public bool Collect()
        {
            if (Collected) return false;
            Collected = true;
            var po = GetComponent<PooledObject>();
            if (po) po.Release();
            else gameObject.SetActive(false);
            return true;
        }

        public static Color ColorOf(PowerUpKind k)
        {
            switch (k)
            {
                case PowerUpKind.Magnet: return new Color(1f, 0.15f, 0.75f);
                case PowerUpKind.Shield: return new Color(0.1f, 0.85f, 1f);
                default: return new Color(1f, 0.78f, 0.2f);
            }
        }

        public static string NameOf(PowerUpKind k)
        {
            switch (k)
            {
                case PowerUpKind.Magnet: return "MAGNET";
                case PowerUpKind.Shield: return "SHIELD";
                default: return "2X SCORE";
            }
        }
    }
}
