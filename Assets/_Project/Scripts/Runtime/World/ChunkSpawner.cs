using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Runner
{
    /// <summary>A themed set of track chunks (Day 5).</summary>
    [System.Serializable]
    public class WorldSet
    {
        public string name = "WORLD";
        [Tooltip("Placed once where this world begins (gate / transition piece). Optional.")]
        public TrackChunk entryChunk;
        public TrackChunk[] chunks;

        public bool Valid => chunks != null && chunks.Length > 0;
    }

    /// <summary>
    /// Keeps the track filled <see cref="spawnAheadDistance"/> metres in front of the player and returns
    /// chunks to per-prefab object pools once they are <see cref="despawnBehindDistance"/> metres behind.
    /// No Instantiate/Destroy happens during a run once the pools are warm.
    /// Day 5: worlds. <see cref="chunkPrefabs"/> is the home world (0). At every <see cref="specialEvery"/>
    /// metre mark one of the <see cref="extraWorlds"/> (in turn) takes over for <see cref="specialLength"/>
    /// metres, then the run returns home. Each world is opened by its entry (gate) chunk.
    /// </summary>
    public class ChunkSpawner : MonoBehaviour
    {
        public Transform player;
        [Tooltip("Random pieces of world 0, used after the start section.")]
        public TrackChunk[] chunkPrefabs;
        [Tooltip("Calm piece used for the first chunks (no obstacles from Day 2 on). Optional.")]
        public TrackChunk startChunkPrefab;
        public int startChunkCount = 2;

        [Header("Worlds (Day 5)")]
        public string baseWorldName = "NEON CITY";
        [Tooltip("Gate piece placed when the run returns to world 0. Optional.")]
        public TrackChunk baseWorldEntryChunk;
        public WorldSet[] extraWorlds;
        [Tooltip("A special world starts at every multiple of this distance (m). 0 = never change.")]
        public float specialEvery = 1500f;
        [Tooltip("How long a special world lasts (m, random in this range).")]
        public Vector2 specialLength = new Vector2(500f, 700f);

        [Tooltip("Track is kept built this far ahead of the player (m). Keep it beyond the fog so pop-in is hidden.")]
        public float spawnAheadDistance = 220f;
        [Tooltip("A chunk is recycled when its end is this far behind the player (m).")]
        public float despawnBehindDistance = 30f;
        [Tooltip("Extra street kept behind the runner while the main menu is up: the menu camera looks back down it (m).")]
        public float menuTrackBehind = 0f;
        [Tooltip("0 = new random layout every run.")]
        public int seed = 0;

        readonly Queue<TrackChunk> active = new Queue<TrackChunk>();
        readonly List<ObjectPool<TrackChunk>[]> worldPools = new List<ObjectPool<TrackChunk>[]>();
        readonly List<ObjectPool<TrackChunk>> entryPools = new List<ObjectPool<TrackChunk>>();
        readonly List<string> worldNames = new List<string>();
        ObjectPool<TrackChunk> startPool;
        System.Random rng;
        float nextSpawnZ, startFromZ, nextMarkZ, specialEndZ;
        bool inSpecial;
        int nextSpecial = 1;
        int startSpawned;
        int lastIndex = -1, spawnWorld;
        bool initialised;

        public int ActiveCount => active.Count;
        public int InstancesCreated { get; private set; }
        public int SpawnedCount { get; private set; }
        public float FrontZ => nextSpawnZ;
        public IEnumerable<TrackChunk> ActiveChunks => active;
        public System.Random Rng => rng;

        public int WorldCount => worldPools.Count;
        /// <summary>World of the most recently spawned chunk (ahead of the player).</summary>
        public int SpawnWorld => spawnWorld;
        /// <summary>World of the chunk under the player.</summary>
        public int PlayerWorld { get; private set; }
        public string WorldName(int i) => i >= 0 && i < worldNames.Count ? worldNames[i] : (i == 0 ? baseWorldName : "WORLD " + (i + 1));

        /// <summary>Raised after a chunk is placed (the TrackPopulator fills it with obstacles and coins).</summary>
        public event System.Action<TrackChunk> ChunkSpawned;
        /// <summary>Raised when the player reaches the first chunk of another world.</summary>
        public event System.Action<int> PlayerWorldChanged;

        /// <summary>The active chunk that contains world Z, or null.</summary>
        public TrackChunk ChunkAt(float z)
        {
            foreach (var c in active)
                if (z >= c.StartZ && z < c.EndZ) return c;
            return null;
        }

        void Start() => Initialise();

        public void Initialise()
        {
            if (initialised) return;
            if (chunkPrefabs == null || chunkPrefabs.Length == 0)
            {
                Debug.LogError("[Runner] ChunkSpawner has no chunk prefabs.", this);
                enabled = false;
                return;
            }
            initialised = true;
            rng = new System.Random(seed != 0 ? seed : System.Environment.TickCount);

            AddWorld(baseWorldName, chunkPrefabs, baseWorldEntryChunk);
            if (extraWorlds != null)
                foreach (var w in extraWorlds)
                    if (w != null && w.Valid) AddWorld(w.name, w.chunks, w.entryChunk);
            if (startChunkPrefab) startPool = CreatePool(startChunkPrefab);

            float pz = player ? player.position.z : 0f;
            nextSpawnZ = pz - Mathf.Max(despawnBehindDistance, menuTrackBehind); // track also exists behind the camera
            nextMarkZ = pz + specialEvery;
            startFromZ = pz - despawnBehindDistance - 1f; // the calm start pieces begin where they always did
            Fill();
        }

        void AddWorld(string worldName, TrackChunk[] chunks, TrackChunk entry)
        {
            var pools = new ObjectPool<TrackChunk>[chunks.Length];
            for (int i = 0; i < chunks.Length; i++) pools[i] = CreatePool(chunks[i]);
            worldPools.Add(pools);
            entryPools.Add(entry ? CreatePool(entry) : null);
            worldNames.Add(worldName);
        }

        ObjectPool<TrackChunk> CreatePool(TrackChunk prefab)
        {
            ObjectPool<TrackChunk> pool = null;
            pool = new ObjectPool<TrackChunk>(
                createFunc: () =>
                {
                    var c = Instantiate(prefab, transform);
                    c.name = prefab.name;
                    c.OwnerPool = pool;
                    c.gameObject.SetActive(false);
                    InstancesCreated++;
                    return c;
                },
                actionOnGet: c => c.gameObject.SetActive(true),
                actionOnRelease: c =>
                {
                    c.OnDespawned();
                    c.gameObject.SetActive(false);
                },
                actionOnDestroy: c => { if (c) Destroy(c.gameObject); },
                collectionCheck: false,
                defaultCapacity: 4,
                maxSize: 32);
            return pool;
        }

        void Update()
        {
            if (!initialised || !player) return;
            Fill();
            Recycle();
            TrackPlayerWorld();
        }

        void TrackPlayerWorld()
        {
            var c = ChunkAt(player.position.z);
            if (!c || c.WorldIndex == PlayerWorld) return;
            PlayerWorld = c.WorldIndex;
            PlayerWorldChanged?.Invoke(PlayerWorld);
        }

        void Fill()
        {
            float target = (player ? player.position.z : 0f) + spawnAheadDistance;
            int guard = 0;
            while (nextSpawnZ < target && guard++ < 64) SpawnNext();
        }

        void Recycle()
        {
            float behind = despawnBehindDistance;
            var gm = GameManager.Instance;
            if (menuTrackBehind > behind && gm && gm.State == GameState.Ready) behind = menuTrackBehind;
            float limit = player.position.z - behind;
            while (active.Count > 0)
            {
                var c = active.Peek();
                if (c.EndZ >= limit) break;
                active.Dequeue();
                c.OwnerPool.Release(c);
            }
        }

        void SpawnNext()
        {
            ObjectPool<TrackChunk> pool = null;
            bool entry = false;
            if (startPool != null && startSpawned < startChunkCount && nextSpawnZ >= startFromZ)
            {
                pool = startPool;
                startSpawned++;
            }
            else
            {
                int next = NextWorldAt(nextSpawnZ);
                if (next >= 0)
                {
                    spawnWorld = next;
                    lastIndex = -1;
                    pool = entryPools[spawnWorld];
                    entry = pool != null;
                }
                if (pool == null)
                {
                    var pools = worldPools[spawnWorld];
                    pool = pools[PickIndex(pools.Length)];
                }
            }

            var c = pool.Get();
            c.transform.SetPositionAndRotation(new Vector3(0f, 0f, nextSpawnZ), Quaternion.identity);
            nextSpawnZ += c.length;
            c.WorldIndex = spawnWorld;
            c.IsWorldEntry = entry;
            c.OnSpawned(SpawnedCount, rng);
            SpawnedCount++;
            active.Enqueue(c);
            ChunkSpawned?.Invoke(c);
        }

        int PickIndex(int count)
        {
            if (count <= 1) return 0;
            int i;
            do i = rng.Next(count); while (i == lastIndex);
            lastIndex = i;
            return i;
        }

        /// <summary>World to switch to for a chunk starting at z, or -1 to stay.</summary>
        int NextWorldAt(float z)
        {
            if (specialEvery <= 0f || WorldCount < 2) return -1;
            if (!inSpecial && z >= nextMarkZ)
            {
                inSpecial = true;
                int w = nextSpecial;
                nextSpecial = nextSpecial % (WorldCount - 1) + 1;
                float len = Mathf.Lerp(specialLength.x, specialLength.y, (float)rng.NextDouble());
                specialEndZ = z + len;
                while (nextMarkZ <= specialEndZ + 100f) nextMarkZ += specialEvery;
                return w;
            }
            if (inSpecial && z >= specialEndZ)
            {
                inSpecial = false;
                return 0;
            }
            return -1;
        }

        public bool InSpecialWorld => inSpecial;

        /// <summary>Starts the next world change at the front of the track (debug / dev log / tests).</summary>
        public void ForceNextWorld()
        {
            if (inSpecial) specialEndZ = nextSpawnZ;
            else nextMarkZ = nextSpawnZ;
        }

        /// <summary>Called by <see cref="FloatingOrigin"/>.</summary>
        public void ShiftWorld(float dz)
        {
            foreach (var c in active)
            {
                var p = c.transform.position;
                p.z -= dz;
                c.transform.position = p;
            }
            nextSpawnZ -= dz;
            nextMarkZ -= dz;
            specialEndZ -= dz;
            startFromZ -= dz;
        }
    }
}
