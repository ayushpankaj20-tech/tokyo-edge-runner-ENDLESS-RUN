using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Runner.Tests
{
    /// <summary>Day 3: power-ups (shield, magnet, 2x), pickups and their placement on the track.</summary>
    public class Day3PlayModeTests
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
            PowerUpPickup.Active.Clear();
            SaveData.ClearForTests();
            SaveData.Prefix = "runner.";
            Time.timeScale = 1f;
        }

        GameObject Make(string name, bool active = true)
        {
            var g = new GameObject(name);
            g.SetActive(active);
            created.Add(g);
            return g;
        }

        Obstacle MakeWall(float z, int lane = 0, bool active = true)
        {
            var g = Make("Wall", active);
            g.transform.position = new Vector3(lane * 2.6f, 0f, z);
            var bc = g.AddComponent<BoxCollider>();
            bc.center = new Vector3(0, 1.55f, 0);
            bc.size = new Vector3(2.1f, 3.1f, 1.1f);
            var ob = g.AddComponent<Obstacle>();
            ob.kind = ObstacleKind.Wall;
            ob.Lane = lane;
            return ob;
        }

        Coin MakeCoin(Vector3 pos, bool active = true)
        {
            var g = Make("Coin", active);
            g.transform.position = pos;
            var sc = g.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.55f;
            return g.AddComponent<Coin>();
        }

        PowerUpPickup MakePickup(PowerUpKind kind, Vector3 pos, bool active = true)
        {
            var g = Make("Pickup", active);
            g.transform.position = pos;
            var sc = g.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.75f;
            var p = g.AddComponent<PowerUpPickup>();
            p.kind = kind;
            return p;
        }

        (PlayerController p, RunSession s, PowerUpController pu) MakeRunner(float speed)
        {
            var p = Make("Player").AddComponent<PlayerController>();
            p.useGameManagerSpeed = false;
            p.standaloneSpeed = speed;
            var s = Make("Session").AddComponent<RunSession>();
            s.Bind(p);
            var pu = Make("PowerUps").AddComponent<PowerUpController>();
            pu.player = p;
            pu.Bind(s);
            return (p, s, pu);
        }

        IEnumerator RunUntilZ(PlayerController p, float z)
        {
            float t = 0f;
            while (p.IsAlive && p.transform.position.z < z && t < 10f)
            {
                t += Time.deltaTime;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Pickup_ActivatesPowerUp()
        {
            var (p, s, pu) = MakeRunner(14f);
            var pickup = MakePickup(PowerUpKind.Magnet, new Vector3(0f, 1.1f, 6f));
            yield return RunUntilZ(p, 9f);
            Assert.IsTrue(pickup.Collected);
            Assert.IsTrue(pu.IsActive(PowerUpKind.Magnet));
            Assert.Greater(pu.Remaining(PowerUpKind.Magnet), pu.magnetDuration - 1f);
        }

        [UnityTest]
        public IEnumerator Shield_AbsorbsOneCrash_ThenTheNextOneCounts()
        {
            var (p, s, pu) = MakeRunner(14f);
            pu.Activate(PowerUpKind.Shield);
            var first = MakeWall(8f);
            yield return RunUntilZ(p, 12f);
            Assert.IsTrue(p.IsAlive, "Shield should absorb the first wall");
            Assert.IsFalse(pu.IsActive(PowerUpKind.Shield), "Shield is used up");
            Assert.IsFalse(first.gameObject.activeSelf, "The wall is smashed");

            MakeWall(20f);
            yield return RunUntilZ(p, 24f);
            Assert.IsFalse(p.IsAlive, "Without a shield the next wall crashes");
        }

        [UnityTest]
        public IEnumerator DoubleScore_DoublesMultiplier_ThenExpires()
        {
            var (p, s, pu) = MakeRunner(0f);
            pu.doubleDuration = 0.5f;
            pu.Activate(PowerUpKind.DoubleScore);
            Assert.AreEqual(2f, s.Multiplier);
            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(1f, s.Multiplier);
            Assert.IsFalse(pu.IsActive(PowerUpKind.DoubleScore));
        }

        [UnityTest]
        public IEnumerator Magnet_PullsCoinsFromOtherLanes()
        {
            var (p, s, pu) = MakeRunner(6f);
            var a = MakeCoin(new Vector3(2.6f, 0.9f, 6f));
            var b = MakeCoin(new Vector3(-2.6f, 0.9f, 8f));
            var far = MakeCoin(new Vector3(-2.6f, 0.9f, 60f));
            pu.Activate(PowerUpKind.Magnet);
            yield return RunUntilZ(p, 10f);
            Assert.AreEqual(2, s.Coins, "Both side-lane coins should be pulled in and collected");
            Assert.IsFalse(far.Collected, "Coins beyond the magnet range stay put");
        }

        [UnityTest]
        public IEnumerator Populator_PlacesPowerUps_InOpenLanes()
        {
            var player = Make("P").transform;
            var tplChunk = Make("Chunk", false).AddComponent<TrackChunk>();
            tplChunk.length = 30f;
            var sp = Make("Spawner").AddComponent<ChunkSpawner>();
            sp.player = player; sp.chunkPrefabs = new[] { tplChunk }; sp.seed = 3; sp.startChunkCount = 0;
            created.Add(PoolManager.GetOrCreate().gameObject);

            var popGo = Make("Populator", false);
            var pop = popGo.AddComponent<TrackPopulator>();
            pop.spawner = sp; pop.player = player; pop.seed = 5;
            pop.wall = MakeWall(0f, 0, false);
            pop.magnetPickup = MakePickup(PowerUpKind.Magnet, Vector3.zero, false);
            pop.shieldPickup = MakePickup(PowerUpKind.Shield, Vector3.zero, false);
            pop.doublePickup = MakePickup(PowerUpKind.DoubleScore, Vector3.zero, false);
            var rows = new List<(float z, ObstacleKind?[] l)>();
            pop.RowPlaced += (z, l) => rows.Add((z, (ObstacleKind?[])l.Clone()));
            popGo.SetActive(true);

            int maxSeen = 0;
            var seen = new HashSet<PowerUpPickup>();
            yield return null;
            for (int i = 0; i < 300; i++) // 3 km
            {
                player.position += Vector3.forward * 10f;
                foreach (var pk in PowerUpPickup.Active)
                {
                    if (!seen.Add(pk)) continue;
                    int lane = Mathf.RoundToInt(pk.transform.position.x / 2.6f);
                    // No obstacle row sits at the pickup's Z, and no wall shares its lane nearby.
                    foreach (var o in Obstacle.Active)
                        if (o.Lane == lane) Assert.Greater(Mathf.Abs(o.transform.position.z - pk.transform.position.z), 3f, "Pickup placed inside an obstacle");
                }
                maxSeen = Mathf.Max(maxSeen, PowerUpPickup.Active.Count);
                yield return null;
            }
            Assert.GreaterOrEqual(pop.PowerUpsPlaced, 3, "Expect a power-up every few hundred metres");
            Assert.LessOrEqual(pop.PowerUpsPlaced, 10, "…but not too many");
        }
    }
}
