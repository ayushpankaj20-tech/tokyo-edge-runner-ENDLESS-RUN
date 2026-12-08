using System.Collections.Generic;
using UnityEngine;

namespace Runner
{
    public class Coin : MonoBehaviour, IPoolable
    {
        public Transform visual;
        public float spinSpeed = 200f;
        public int value = 1;

        public bool Collected { get; private set; }

        /// <summary>All coins currently on the track (the magnet power-up uses this on Day 3).</summary>
        public static readonly List<Coin> Active = new List<Coin>();

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public void OnSpawned() => Collected = false;

        void Update()
        {
            if (visual) visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        }

        /// <summary>Returns false if it was already collected.</summary>
        public bool Collect()
        {
            if (Collected) return false;
            Collected = true;
            var po = GetComponent<PooledObject>();
            if (po) po.Release();
            else gameObject.SetActive(false);
            return true;
        }
    }
}
