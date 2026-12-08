using System;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// NIGHT EDGE (Day 5): when the city blacks out, every obstacle lights up with a neon outline so the
    /// track stays readable. The outline child is built by the scene builder; this switches it on and off.
    /// </summary>
    public class NightGlow : MonoBehaviour
    {
        public GameObject outline;

        static bool on;
        static event Action Changed;

        /// <summary>True while obstacles glow (set by WorldAtmosphere for the blackout world).</summary>
        public static bool On
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                Changed?.Invoke();
            }
        }

        public static void ResetForNewSession() => on = false;

        void OnEnable()
        {
            Changed += Refresh;
            Refresh();
        }

        void OnDisable() => Changed -= Refresh;

        void Refresh()
        {
            if (outline && outline.activeSelf != on) outline.SetActive(on);
        }
    }
}
