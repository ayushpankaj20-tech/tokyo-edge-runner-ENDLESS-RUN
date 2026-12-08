using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Runner.Tests
{
    /// <summary>
    /// Day 1 behaviour checks, run in Play mode: lanes, jump arc, slide, air-dive,
    /// chunk spawning/recycling with pooling, floating origin and the speed ramp.
    /// Run: Window > General > Test Runner > PlayMode, or through the Unity CLI.
    /// </summary>
    public class Day1PlayModeTests
    {
        readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var g in created) if (g) Object.DestroyImmediate(g);
            created.Clear();
        }

        GameObject Make(string name)
        {
            var g = new GameObject(name);
            created.Add(g);
            return g;
        }

        PlayerController MakePlayer(float forwardSpeed = 0f)
        {
            var p = Make("TestPlayer").AddComponent<PlayerController>();
            p.useGameManagerSpeed = false;
            p.standaloneSpeed = forwardSpeed;
            return p;
        }

        TrackChunk MakeTemplateChunk(float length)
        {
            var g = Make("TemplateChunk");
            g.SetActive(false);
            var c = g.AddComponent<TrackChunk>();
            c.length = length;
            return c;
        }

        ChunkSpawner MakeSpawner(Transform player, TrackChunk template, float ahead, float behind)
        {
            var sp = Make("Spawner").AddComponent<ChunkSpawner>();
            sp.player = player;
            sp.chunkPrefabs = new[] { template };
            sp.spawnAheadDistance = ahead;
            sp.despawnBehindDistance = behind;
            sp.seed = 1;
            return sp;
        }

        static void AssertContinuous(ChunkSpawner sp)
        {
            float? prevEnd = null;
            foreach (var c in sp.ActiveChunks)
            {
                if (prevEnd.HasValue) Assert.AreEqual(prevEnd.Value, c.StartZ, 1e-3f, "Gap or overlap between chunks");
                prevEnd = c.EndZ;
            }
        }

        // ---------------- Player ----------------

        [UnityTest]
        public IEnumerator LaneChange_ReachesLaneCentre_AndStopsAtEdges()
        {
            var p = MakePlayer();
            yield return null;

            Assert.IsTrue(p.MoveLeft());
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(-1, p.Lane);
            Assert.AreEqual(-p.laneWidth, p.transform.position.x, 0.01f);
            Assert.IsFalse(p.MoveLeft(), "Should not leave the left edge");

            p.MoveRight();
            p.MoveRight();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(1, p.Lane);
            Assert.AreEqual(p.laneWidth, p.transform.position.x, 0.01f);
            Assert.IsFalse(p.MoveRight(), "Should not leave the right edge");
        }

        [UnityTest]
        public IEnumerator Jump_HitsTargetHeight_AndLandsOnTime()
        {
            var p = MakePlayer();
            yield return null;

            Assert.IsTrue(p.Jump());
            Assert.IsFalse(p.Jump(), "No double jump");

            float peak = 0f, t = 0f;
            while (!p.IsGrounded && t < 3f)
            {
                yield return null;
                t += Time.deltaTime;
                peak = Mathf.Max(peak, p.Height);
            }
            Assert.IsTrue(p.IsGrounded, "Never landed");
            Assert.AreEqual(p.jumpHeight, peak, 0.3f, "Apex height");
            Assert.AreEqual(p.jumpDuration, t, 0.15f, "Airtime");
            Assert.AreEqual(0f, p.transform.position.y, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Slide_ShrinksCollider_ThenRestores()
        {
            var p = MakePlayer();
            var cap = p.GetComponent<CapsuleCollider>();
            yield return null;
            Assert.AreEqual(p.standHeight, cap.height, 1e-3f);

            Assert.IsTrue(p.Slide());
            Assert.IsTrue(p.IsSliding);
            Assert.AreEqual(p.slideHeight, cap.height, 1e-3f);
            Assert.AreEqual(p.slideHeight * 0.5f, cap.center.y, 1e-3f);

            yield return new WaitForSeconds(p.slideDuration + 0.15f);
            Assert.IsFalse(p.IsSliding);
            Assert.AreEqual(p.standHeight, cap.height, 1e-3f);
        }

        [UnityTest]
        public IEnumerator Jump_CancelsSlide()
        {
            var p = MakePlayer();
            var cap = p.GetComponent<CapsuleCollider>();
            yield return null;
            p.Slide();
            yield return null;
            Assert.IsTrue(p.Jump());
            Assert.IsFalse(p.IsSliding);
            Assert.AreEqual(p.standHeight, cap.height, 1e-3f);
        }

        [UnityTest]
        public IEnumerator SlideInAir_DivesFast_ThenSlidesOnLanding()
        {
            var p = MakePlayer();
            yield return null;
            p.Jump();
            yield return new WaitForSeconds(0.15f);
            float normalRemaining = p.jumpDuration - 0.15f;

            p.Slide();
            float t = 0f;
            while (!p.IsGrounded && t < 3f)
            {
                yield return null;
                t += Time.deltaTime;
            }
            Assert.IsTrue(p.IsGrounded);
            Assert.Less(t, normalRemaining * 0.8f, "Fast-fall should land clearly sooner");
            Assert.IsTrue(p.IsSliding, "Queued slide should start on landing");
        }

        [UnityTest]
        public IEnumerator Player_MovesForward_WithGameManagerSpeedRamp()
        {
            var gm = Make("GM").AddComponent<GameManager>();
            gm.startSpeed = 10f;
            gm.acceleration = 5f;
            gm.maxSpeed = 100f;
            var p = Make("RunPlayer").AddComponent<PlayerController>();
            yield return null; // GameManager.Start -> StartRun

            Assert.AreEqual(GameState.Running, gm.State);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(15f, gm.Speed, 1.0f, "Speed ramp");
            Assert.Greater(gm.Distance, 10f);
            Assert.AreEqual(gm.Distance, p.transform.position.z, 1.0f, "Player Z should follow GameManager distance");
        }

        // ---------------- World ----------------

        [UnityTest]
        public IEnumerator Spawner_KeepsTrackAhead_AndRecyclesThroughPools()
        {
            var player = Make("P").transform;
            var tpl = MakeTemplateChunk(20f);
            var sp = MakeSpawner(player, tpl, 100f, 20f);
            yield return null; // Start

            Assert.GreaterOrEqual(sp.FrontZ, 100f);
            AssertContinuous(sp);

            for (int i = 0; i < 120; i++) // 600 m
            {
                player.position += Vector3.forward * 5f;
                yield return null;
            }

            Assert.GreaterOrEqual(sp.FrontZ, player.position.z + 100f - 0.01f, "Track must stay built ahead");
            foreach (var c in sp.ActiveChunks)
                Assert.GreaterOrEqual(c.EndZ, player.position.z - 20f - 5f - 0.01f, "Old chunks must be recycled");
            AssertContinuous(sp);

            int maxNeeded = Mathf.CeilToInt((100f + 20f) / 20f) + 3;
            Assert.LessOrEqual(sp.InstancesCreated, maxNeeded, "Pool should stop instantiating once warm");
            Assert.Greater(sp.SpawnedCount, sp.InstancesCreated * 2, "Chunks should be reused");
        }

        [UnityTest]
        public IEnumerator FloatingOrigin_ShiftsEverythingConsistently()
        {
            var player = Make("P").transform;
            var tpl = MakeTemplateChunk(20f);
            var sp = MakeSpawner(player, tpl, 100f, 20f);
            var fo = Make("Origin").AddComponent<FloatingOrigin>();
            fo.player = player;
            fo.spawner = sp;
            fo.threshold = 150f;
            yield return null;

            for (int i = 0; i < 60; i++) // 300 m
            {
                player.position += Vector3.forward * 5f;
                yield return null;
            }

            Assert.Greater(fo.ShiftCount, 0);
            Assert.Less(player.position.z, 150f);
            Assert.GreaterOrEqual(sp.FrontZ, player.position.z + 100f - 0.01f);
            AssertContinuous(sp);

            bool chunkUnderPlayer = false;
            foreach (var c in sp.ActiveChunks)
                if (c.StartZ <= player.position.z && c.EndZ > player.position.z) chunkUnderPlayer = true;
            Assert.IsTrue(chunkUnderPlayer, "There must be track under the player after a shift");
        }
    }
}
