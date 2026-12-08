using System;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Fills freshly spawned track chunks with obstacle rows and coins.
    /// A single Z "cursor" runs across chunks, so spacing is continuous. The gap between rows is
    /// measured in seconds of travel at the predicted speed, and it shrinks as the run gets longer.
    /// Rules that keep every row fair:
    ///   • never three lane-blockers in one row (there is always a lane, a jump or a slide);
    ///   • a full-width row is all-jump or all-slide, never mixed;
    ///   • an oncoming van only appears when the stretch before it is empty, so it never drives through other obstacles;
    ///   • coin lines run in a lane that is open at the next row, so following coins is safe.
    /// </summary>
    public class TrackPopulator : MonoBehaviour
    {
        [Header("References")]
        public ChunkSpawner spawner;
        public Transform player;
        public float laneWidth = 2.6f;

        [Header("Prefabs")]
        public Obstacle lowBarrier;
        public Obstacle highBar;
        public Obstacle wall;
        public Obstacle movingObstacle;
        public Coin coin;

        [Header("Pacing")]
        [Tooltip("Z (relative to the player's start) of the first obstacle row.")]
        public float firstObstacleZ = 45f;
        public float minGap = 11f;
        [Tooltip("Seconds of travel between rows at the start of a run…")]
        public float gapSecondsEasy = 1.4f;
        [Tooltip("…and at full difficulty.")]
        public float gapSecondsHard = 0.9f;
        [Tooltip("Never closer than this many seconds, whatever the difficulty.")]
        public float minGapSeconds = 0.55f;
        public float distanceForMaxDifficulty = 8000f;
        [Range(0f, 1f)] public float breatherChance = 0.22f;
        public float movingFromDistance = 250f;
        [Tooltip("0 = random every run.")]
        public int seed = 0;

        [Header("Coins")]
        public float coinSpacing = 2.6f;
        public float coinHeight = 1.0f;
        public float coinArcHeight = 1.6f;
        [Range(0f, 1f)] public float coinLineChance = 0.65f;
        [Range(0f, 1f)] public float coinArcChance = 0.5f;

        [Header("Power-ups")]
        public PowerUpPickup magnetPickup;
        public PowerUpPickup shieldPickup;
        public PowerUpPickup doublePickup;
        public float firstPowerUpDistance = 200f;
        public float powerUpEveryMin = 250f;
        public float powerUpEveryMax = 450f;
        public float powerUpHeight = 1.1f;

        /// <summary>Raised for every row: Z and the obstacle (or null) in lanes -1, 0, 1.</summary>
        public event Action<float, ObstacleKind?[]> RowPlaced;

        public int RowsPlaced { get; private set; }
        public int CoinsPlaced { get; private set; }
        public int PowerUpsPlaced { get; private set; }

        System.Random rng;
        float cursor, prevRowZ;
        TrackChunk currentChunk;
        float nextPowerUp;

        void Awake()
        {
            rng = new System.Random(seed != 0 ? seed : Environment.TickCount ^ 0x5bd1e995);
            float pz = player ? player.position.z : 0f;
            cursor = pz + firstObstacleZ;
            prevRowZ = cursor - 20f;
            nextPowerUp = firstPowerUpDistance;
            if (spawner) spawner.ChunkSpawned += OnChunkSpawned;
        }

        void OnDestroy()
        {
            if (spawner) spawner.ChunkSpawned -= OnChunkSpawned;
        }

        void OnEnable() => FloatingOrigin.Shifted += OnShift;
        void OnDisable() => FloatingOrigin.Shifted -= OnShift;

        void OnShift(float dz)
        {
            cursor -= dz;
            prevRowZ -= dz;
        }

        // ------------------------------------------------------------------

        void OnChunkSpawned(TrackChunk chunk)
        {
            currentChunk = chunk;
            if (chunk.calm)
            {
                // World gate: leave it clear and pick up again just after it.
                if (cursor < chunk.EndZ + 4f) cursor = chunk.EndZ + 4f;
                return;
            }
            int guard = 0;
            while (cursor < chunk.EndZ && guard++ < 32)
            {
                if (cursor >= chunk.StartZ) PlaceRow(chunk, cursor);
                cursor += NextGap(cursor);
            }
        }

        float PlayerZ => player ? player.position.z : 0f;

        float DistanceAt(float z)
        {
            var gm = GameManager.Instance;
            return gm ? gm.Distance + (z - PlayerZ) : z; // no GameManager (tests): Z is the distance
        }

        float PredictedSpeed(float z)
        {
            var gm = GameManager.Instance;
            if (!gm) return 14f;
            float v = Mathf.Max(gm.Speed, 1f);
            float t = (z - PlayerZ) / v;
            return Mathf.Min(gm.CurrentCap, v + gm.CurrentAcceleration * t);
        }

        float Difficulty(float z) => Mathf.Clamp01(DistanceAt(z) / distanceForMaxDifficulty);

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        float NextGap(float z)
        {
            float v = PredictedSpeed(z);
            float secs = Mathf.Lerp(gapSecondsEasy, gapSecondsHard, Difficulty(z)) * R(0.9f, 1.35f);
            float gap = Mathf.Max(minGap, v * Mathf.Max(secs, minGapSeconds));
            if (rng.NextDouble() < breatherChance) gap += R(18f, 30f);
            return gap;
        }

        // ------------------------------------------------------------------

        void PlaceRow(TrackChunk chunk, float z)
        {
            var lanes = new ObstacleKind?[3];
            PickPattern(z, lanes);

            for (int i = 0; i < 3; i++)
            {
                if (!lanes[i].HasValue) continue;
                var prefab = PrefabFor(lanes[i].Value);
                if (!prefab) { lanes[i] = null; continue; }
                var po = PoolManager.GetOrCreate().Spawn(prefab.gameObject, new Vector3((i - 1) * laneWidth, 0f, z), Quaternion.identity, chunk.transform);
                chunk.Attach(po);
                po.GetComponent<Obstacle>().Lane = i - 1;
            }

            int coinLane = PlaceCoins(chunk, prevRowZ, z, lanes);
            TryPlacePowerUp(chunk, prevRowZ, z, lanes, coinLane);
            prevRowZ = z;
            RowsPlaced++;
            RowPlaced?.Invoke(z, lanes);
        }

        void PickPattern(float z, ObstacleKind?[] l)
        {
            float d = Difficulty(z);
            float dist = DistanceAt(z);
            float v = PredictedSpeed(z);

            bool moverAllowed = movingObstacle && dist > movingFromDistance;
            if (moverAllowed)
            {
                var mover = movingObstacle.GetComponent<MovingObstacle>();
                float vanSpeed = mover ? mover.speed : 9f;
                float activation = mover ? mover.activationDistance : 90f;
                float travel = vanSpeed * activation / (v + vanSpeed);
                moverAllowed = z - prevRowZ >= travel + 8f; // the van must not drive through the previous row
            }

            float wSingle = 1f - 0.5f * d;
            float wDouble = 0.35f + 0.6f * d;
            float wTriple = d > 0.08f ? 0.12f + 0.3f * d : 0f;
            float wMover = moverAllowed ? 0.6f : 0f; // only offered on long stretches, so weight it up
            float r = (float)rng.NextDouble() * (wSingle + wDouble + wTriple + wMover);

            if ((r -= wSingle) < 0f)
            {
                l[rng.Next(3)] = RandomStatic();
            }
            else if ((r -= wDouble) < 0f)
            {
                int free = rng.Next(3);
                for (int i = 0; i < 3; i++) if (i != free) l[i] = RandomStatic();
            }
            else if ((r -= wTriple) < 0f)
            {
                var k = rng.NextDouble() < 0.5 ? ObstacleKind.LowBarrier : ObstacleKind.HighBar;
                for (int i = 0; i < 3; i++) l[i] = k;
            }
            else
            {
                int lane = rng.Next(3);
                l[lane] = ObstacleKind.Moving;
                if (rng.NextDouble() < 0.2 + 0.4 * d)
                {
                    int other = (lane + 1 + rng.Next(2)) % 3;
                    l[other] = RandomStatic();
                }
            }
        }

        ObstacleKind RandomStatic()
        {
            switch (rng.Next(3))
            {
                case 0: return ObstacleKind.LowBarrier;
                case 1: return ObstacleKind.HighBar;
                default: return ObstacleKind.Wall;
            }
        }

        Obstacle PrefabFor(ObstacleKind k)
        {
            switch (k)
            {
                case ObstacleKind.LowBarrier: return lowBarrier;
                case ObstacleKind.HighBar: return highBar;
                case ObstacleKind.Wall: return wall;
                default: return movingObstacle;
            }
        }

        // ------------------------------------------------------------------

        /// <summary>Places coins; returns the lane (0..2) used by the straight coin line, or -1.</summary>
        int PlaceCoins(TrackChunk rowChunk, float fromZ, float toZ, ObstacleKind?[] row)
        {
            if (!coin) return -1;

            // Arc over one low barrier: rewards a well-timed jump.
            int arcLane = -1;
            for (int i = 0; i < 3; i++)
            {
                if (row[i] == ObstacleKind.LowBarrier && rng.NextDouble() < coinArcChance)
                {
                    arcLane = i;
                    for (int k = -3; k <= 3; k++)
                    {
                        float dz = k * 1.5f;
                        float t = dz / 4.5f;
                        float y = coinHeight + coinArcHeight * (1f - t * t);
                        SpawnCoin(rowChunk, new Vector3((i - 1) * laneWidth, y, toZ + dz));
                    }
                    break;
                }
            }

            // Straight line leading into a lane that is open at the next row.
            if (rng.NextDouble() >= coinLineChance) return -1;
            int open = 0;
            Span<int> candidates = stackalloc int[3];
            for (int i = 0; i < 3; i++) if (!row[i].HasValue) candidates[open++] = i;
            if (open == 0) return -1;
            int lane = candidates[rng.Next(open)];

            float start = fromZ + 4f;
            float end = toZ - 4f;
            for (float z = start; z <= end; z += coinSpacing)
                SpawnCoin(rowChunk, new Vector3((lane - 1) * laneWidth, coinHeight, z));
            return lane;
        }

        /// <summary>One power-up every few hundred metres, halfway between two rows, in a lane that is open (and not the coin line).</summary>
        void TryPlacePowerUp(TrackChunk rowChunk, float fromZ, float toZ, ObstacleKind?[] row, int coinLane)
        {
            if (!magnetPickup && !shieldPickup && !doublePickup) return; // none set up: leave the random sequence alone
            if (DistanceAt(toZ) < nextPowerUp || toZ - fromZ < 12f) return;
            double r = rng.NextDouble();
            var prefab = r < 0.4 ? magnetPickup : r < 0.7 ? shieldPickup : doublePickup;
            if (!prefab) return;

            int lane = -1;
            for (int i = 0, start = rng.Next(3); i < 3; i++)
            {
                int l = (start + i) % 3;
                if (row[l].HasValue) continue;
                if (l != coinLane) { lane = l; break; }
                if (lane < 0) lane = l;
            }
            if (lane < 0) return;

            float z = (fromZ + toZ) * 0.5f;
            var chunk = spawner ? spawner.ChunkAt(z) : null;
            if (!chunk) chunk = rowChunk;
            var po = PoolManager.GetOrCreate().Spawn(prefab.gameObject, new Vector3((lane - 1) * laneWidth, powerUpHeight, z), Quaternion.identity, chunk.transform);
            chunk.Attach(po);
            PowerUpsPlaced++;
            nextPowerUp = DistanceAt(toZ) + R(powerUpEveryMin, powerUpEveryMax);
        }

        void SpawnCoin(TrackChunk fallback, Vector3 pos)
        {
            var chunk = spawner ? spawner.ChunkAt(pos.z) : null;
            if (!chunk) chunk = fallback;
            var po = PoolManager.GetOrCreate().Spawn(coin.gameObject, pos, Quaternion.identity, chunk.transform);
            chunk.Attach(po);
            CoinsPlaced++;
        }
    }
}
