using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Runner.Tests
{
    /// <summary>Day 2: collisions, jump/slide clearances, coins, scoring, saving and the fairness of generated rows.</summary>
    public class Day2PlayModeTests
    {
        readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            SaveData.Prefix = "runner.test.";
            SaveData.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var g in created) if (g) Object.DestroyImmediate(g);
            created.Clear();
            Obstacle.Active.Clear();
            Coin.Active.Clear();
            SaveData.ClearForTests();
            SaveData.Prefix = "runner.";
        }

        GameObject Make(string name, bool active = true)
        {
            var g = new GameObject(name);
            g.SetActive(active);
            created.Add(g);
            return g;
        }

        // Same collider sizes as the builder's prefabs.
        Obstacle MakeObstacle(ObstacleKind kind, float z, int lane = 0, bool active = true)
        {
            var g = Make("Ob_" + kind, active);
            g.transform.position = new Vector3(lane * 2.6f, 0f, z);
            var bc = g.AddComponent<BoxCollider>();
            switch (kind)
            {
                case ObstacleKind.LowBarrier: bc.center = new Vector3(0, 0.42f, 0); bc.size = new Vector3(2.0f, 0.84f, 0.4f); break;
                case ObstacleKind.HighBar: bc.center = new Vector3(0, 1.85f, 0); bc.size = new Vector3(2.4f, 1.4f, 0.3f); break;
                case ObstacleKind.Wall: bc.center = new Vector3(0, 1.55f, 0); bc.size = new Vector3(2.1f, 3.1f, 1.1f); break;
                default:
                    bc.center = new Vector3(0, 1.5f, 0); bc.size = new Vector3(2.0f, 2.2f, 4.4f);
                    g.AddComponent<MovingObstacle>();
                    var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true;
                    break;
            }
            var ob = g.AddComponent<Obstacle>();
            ob.kind = kind;
            ob.Lane = lane;
            return ob;
        }

        Coin MakeCoin(float z, int lane = 0, bool active = true)
        {
            var g = Make("Coin", active);
            g.transform.position = new Vector3(lane * 2.6f, 0.9f, z);
            var sc = g.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.55f;
            return g.AddComponent<Coin>();
        }

        (PlayerController, RunSession) MakeRunner(float speed)
        {
            var p = Make("Player").AddComponent<PlayerController>();
            p.useGameManagerSpeed = false;
            p.standaloneSpeed = speed;
            var s = Make("Session").AddComponent<RunSession>();
            s.Bind(p);
            return (p, s);
        }

        IEnumerator RunUntilZ(PlayerController p, float z, System.Action<float> eachFrame = null)
        {
            float t = 0f;
            while (p.IsAlive && p.transform.position.z < z && t < 10f)
            {
                eachFrame?.Invoke(p.transform.position.z);
                t += Time.deltaTime;
                yield return null;
            }
        }

        // ---------------- Collisions ----------------

        [UnityTest]
        public IEnumerator Wall_InLane_EndsTheRun()
        {
            var (p, s) = MakeRunner(14f);
            var wall = MakeObstacle(ObstacleKind.Wall, 10f);
            yield return RunUntilZ(p, 15f);
            Assert.IsFalse(p.IsAlive, "Running into a wall must crash");
            Assert.AreEqual(wall, s.LastHit);
        }

        [UnityTest]
        public IEnumerator Wall_InOtherLane_IsSafe()
        {
            var (p, _) = MakeRunner(14f);
            MakeObstacle(ObstacleKind.Wall, 10f, lane: 1);
            yield return RunUntilZ(p, 15f);
            Assert.IsTrue(p.IsAlive);
        }

        [UnityTest]
        public IEnumerator LowBarrier_Jumped_Survives_ButStandingCrashes()
        {
            var (p, _) = MakeRunner(14f);
            MakeObstacle(ObstacleKind.LowBarrier, 10f);
            bool jumped = false;
            yield return RunUntilZ(p, 14f, z => { if (!jumped && 10f - z < 0.3f * 14f + 1f) jumped = p.Jump(); });
            Assert.IsTrue(p.IsAlive, "A timed jump must clear the low barrier");

            var (p2, _) = MakeRunner(14f);
            p2.transform.position = new Vector3(0f, 0f, 20f);
            MakeObstacle(ObstacleKind.LowBarrier, 30f);
            yield return RunUntilZ(p2, 34f);
            Assert.IsFalse(p2.IsAlive, "Running into the low barrier must crash");
        }

        [UnityTest]
        public IEnumerator HighBar_Slid_Survives_ButStandingOrJumpingCrashes()
        {
            var (p, _) = MakeRunner(14f);
            MakeObstacle(ObstacleKind.HighBar, 10f);
            bool slid = false;
            yield return RunUntilZ(p, 14f, z => { if (!slid && 10f - z < 0.22f * 14f + 0.6f) slid = p.Slide(); });
            Assert.IsTrue(p.IsAlive, "A timed slide must pass under the bar");

            var (p2, _) = MakeRunner(14f);
            p2.transform.position = new Vector3(0f, 0f, 20f);
            MakeObstacle(ObstacleKind.HighBar, 30f);
            yield return RunUntilZ(p2, 34f);
            Assert.IsFalse(p2.IsAlive, "Standing must hit the bar");

            var (p3, _) = MakeRunner(14f);
            p3.transform.position = new Vector3(0f, 0f, 40f);
            MakeObstacle(ObstacleKind.HighBar, 50f);
            bool jumped = false;
            yield return RunUntilZ(p3, 54f, z => { if (!jumped && 50f - z < 0.3f * 14f + 1f) jumped = p3.Jump(); });
            Assert.IsFalse(p3.IsAlive, "Jumping must not get over the high bar");
        }

        [UnityTest]
        public IEnumerator MovingObstacle_DrivesTowardsPlayer()
        {
            var (p, _) = MakeRunner(0f);
            var van = MakeObstacle(ObstacleKind.Moving, 60f, lane: 1);
            float z0 = van.transform.position.z;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(van.transform.position.z, z0 - 3f, "Van should be moving towards the player");
            Assert.IsTrue(p.IsAlive);
        }

        // ---------------- Coins + score ----------------

        [UnityTest]
        public IEnumerator Coins_AreCollectedOnce_AndCounted()
        {
            var (p, s) = MakeRunner(14f);
            var a = MakeCoin(5f); var b = MakeCoin(7f); var c = MakeCoin(9f);
            MakeCoin(8f, lane: 1);
            yield return RunUntilZ(p, 12f);
            Assert.AreEqual(3, s.Coins);
            Assert.IsTrue(a.Collected && b.Collected && c.Collected);
            Assert.IsFalse(a.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Score_IsDistanceTimesMultiplier_AndBestIsSaved()
        {
            var gm = Make("GM").AddComponent<GameManager>();
            gm.startSpeed = 10f; gm.acceleration = 0f;
            var p = Make("Player").AddComponent<PlayerController>();
            var s = Make("Session").AddComponent<RunSession>();
            s.Bind(p);
            s.Multiplier = 2f;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(gm.Distance * 2f, s.Score, 2f);

            int score = s.Score;
            s.Crash(null);
            Assert.AreEqual(GameState.Dead, gm.State);
            Assert.IsFalse(p.IsAlive);
            Assert.IsTrue(s.IsNewBest);
            Assert.AreEqual(score, SaveData.HighScore);
        }

        // ---------------- Generation fairness ----------------

        [UnityTest]
        public IEnumerator Populator_RowsAreAlwaysPassable_AndPoolsStayBounded()
        {
            var player = Make("P").transform;
            var tplChunk = Make("Chunk", false).AddComponent<TrackChunk>();
            tplChunk.length = 30f;
            var sp = Make("Spawner").AddComponent<ChunkSpawner>();
            sp.player = player; sp.chunkPrefabs = new[] { tplChunk }; sp.seed = 7; sp.startChunkCount = 0;
            var pools = PoolManager.GetOrCreate();
            created.Add(pools.gameObject);

            var popGo = Make("Populator", false);
            var pop = popGo.AddComponent<TrackPopulator>();
            pop.spawner = sp; pop.player = player; pop.seed = 11;
            pop.lowBarrier = MakeObstacle(ObstacleKind.LowBarrier, 0f, 0, false);
            pop.highBar = MakeObstacle(ObstacleKind.HighBar, 0f, 0, false);
            pop.wall = MakeObstacle(ObstacleKind.Wall, 0f, 0, false);
            pop.movingObstacle = MakeObstacle(ObstacleKind.Moving, 0f, 0, false);
            pop.coin = MakeCoin(0f, 0, false);

            var rows = new List<(float z, ObstacleKind?[] lanes)>();
            pop.RowPlaced += (z, l) => rows.Add((z, (ObstacleKind?[])l.Clone()));
            popGo.SetActive(true); // Awake subscribes before the spawner's Start

            yield return null;
            for (int i = 0; i < 400; i++) // 4 km
            {
                player.position += Vector3.forward * 10f;
                yield return null;
            }

            Assert.Greater(rows.Count, 60, "Expected plenty of rows over 4 km");
            var kinds = new HashSet<ObstacleKind>();
            for (int r = 0; r < rows.Count; r++)
            {
                var l = rows[r].lanes;
                int blockers = 0, filled = 0;
                foreach (var k in l)
                {
                    if (!k.HasValue) continue;
                    filled++;
                    kinds.Add(k.Value);
                    if (k == ObstacleKind.Wall || k == ObstacleKind.Moving) blockers++;
                }
                Assert.Less(blockers, 3, $"Row {r} blocks every lane");
                if (filled == 3)
                {
                    Assert.IsTrue(l[0] == l[1] && l[1] == l[2] && blockers == 0, $"Full row {r} must be all-jump or all-slide");
                }
                if (r > 0) Assert.GreaterOrEqual(rows[r].z - rows[r - 1].z, pop.minGap - 0.01f, $"Rows {r - 1}/{r} too close");
            }
            Assert.AreEqual(4, kinds.Count, "All four obstacle types should appear");
            Assert.Greater(pop.CoinsPlaced, 100);
            Assert.Less(pools.Created, 400, "Pools must recycle obstacles/coins instead of growing");
        }
    }
}
