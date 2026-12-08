using System;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Keeps the player near the world origin so float precision never degrades on long runs.
    /// When the player passes <see cref="threshold"/> on Z, the player, track chunks and camera
    /// are all moved back by the same amount in one frame (before anything else updates).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class FloatingOrigin : MonoBehaviour
    {
        public Transform player;
        public ChunkSpawner spawner;
        [Tooltip("Shift the world when the player passes this Z.")]
        public float threshold = 400f;

        /// <summary>Raised after a shift. Argument = distance subtracted from Z.</summary>
        public static event Action<float> Shifted;

        public int ShiftCount { get; private set; }

        public static void ResetForNewSession() => Shifted = null;

        void Update()
        {
            if (!player) return;
            float z = player.position.z;
            if (z >= threshold) Shift(z);
        }

        public void Shift(float dz)
        {
            var offset = new Vector3(0f, 0f, dz);
            player.position -= offset;
            if (spawner) spawner.ShiftWorld(dz);

            var cam = Camera.main;
            if (cam && cam.transform != player && !cam.transform.IsChildOf(player))
                cam.transform.position -= offset;

            ShiftCount++;
            Shifted?.Invoke(dz);
            Physics.SyncTransforms();
        }
    }
}
