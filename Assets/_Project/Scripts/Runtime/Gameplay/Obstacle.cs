using System.Collections.Generic;
using UnityEngine;

namespace Runner
{
    public enum ObstacleKind
    {
        /// <summary>Knee-high barrier: jump over it.</summary>
        LowBarrier,
        /// <summary>Low-hanging sign: slide under it.</summary>
        HighBar,
        /// <summary>Full-height block: change lane.</summary>
        Wall,
        /// <summary>Oncoming hover van: change lane, and it closes in fast.</summary>
        Moving
    }

    public class Obstacle : MonoBehaviour, IPoolable
    {
        public ObstacleKind kind;
        [Tooltip("Half of the obstacle's length along Z (used by the autopilot).")]
        public float halfDepth = 0.25f;

        /// <summary>-1, 0 or 1.</summary>
        public int Lane { get; set; }

        /// <summary>All obstacles currently on the track.</summary>
        public static readonly List<Obstacle> Active = new List<Obstacle>();

        public bool BlocksLane => kind == ObstacleKind.Wall || kind == ObstacleKind.Moving;

        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        public virtual void OnSpawned() { }
    }
}
