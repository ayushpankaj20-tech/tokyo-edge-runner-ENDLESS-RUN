using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Runner
{
    /// <summary>
    /// One straight piece of track. Pivot is at the chunk's start; it extends <see cref="length"/> metres along +Z.
    /// Chunks are pooled: <see cref="OnSpawned"/> runs every time one is placed (Day 2 fills obstacles and coins here),
    /// <see cref="OnDespawned"/> when it is recycled behind the player.
    /// </summary>
    public class TrackChunk : MonoBehaviour
    {
        [Min(1f)] public float length = 30f;

        [Tooltip("No obstacles or coins on this piece (world gates: a breather while the look changes).")]
        public bool calm;

        public ObjectPool<TrackChunk> OwnerPool { get; set; }
        public int SequenceIndex { get; private set; }
        /// <summary>World this chunk belongs to (set by the ChunkSpawner, Day 5).</summary>
        public int WorldIndex { get; set; }
        /// <summary>True for the gate piece that opens a world.</summary>
        public bool IsWorldEntry { get; set; }

        public float StartZ => transform.position.z;
        public float EndZ => transform.position.z + length;

        public virtual void OnSpawned(int sequenceIndex, System.Random rng)
        {
            SequenceIndex = sequenceIndex;
        }

        readonly List<PooledObject> items = new List<PooledObject>();

        /// <summary>Obstacles/coins placed on this chunk; returned to their pools when the chunk is recycled.</summary>
        public void Attach(PooledObject item) => items.Add(item);

        public int AttachedCount => items.Count;

        public virtual void OnDespawned()
        {
            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                // Skip items already collected (back in the pool) or since re-used by another chunk.
                if (p && !p.InPool && p.transform.IsChildOf(transform)) p.Release();
            }
            items.Clear();
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.35f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0f, 0.05f, length * 0.5f), new Vector3(9f, 0.1f, length));
        }
    }
}
