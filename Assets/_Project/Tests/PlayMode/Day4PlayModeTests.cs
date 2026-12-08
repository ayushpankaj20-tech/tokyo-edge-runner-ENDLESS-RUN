using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace Runner.Tests
{
    /// <summary>Day 4: pause, settings persistence, runner skins, UI screen flow and input gating.</summary>
    public class Day4PlayModeTests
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
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es) Object.DestroyImmediate(es.gameObject);
            Obstacle.Active.Clear();
            Coin.Active.Clear();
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

        GameManager MakeGM(bool autoStart)
        {
            var go = Make("GM", false);
            var gm = go.AddComponent<GameManager>();
            gm.autoStart = autoStart;
            go.SetActive(true);
            return gm;
        }

        [UnityTest]
        public IEnumerator Pause_FreezesTime_ResumeRestores()
        {
            var gm = MakeGM(true);
            yield return null;
            Assert.AreEqual(GameState.Running, gm.State);
            gm.Pause();
            Assert.AreEqual(GameState.Paused, gm.State);
            Assert.AreEqual(0f, Time.timeScale);
            float d = gm.Distance;
            yield return null;
            yield return null;
            Assert.AreEqual(d, gm.Distance, 1e-4f, "No progress while paused");
            gm.Resume();
            Assert.AreEqual(GameState.Running, gm.State);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void Settings_SaveAndLoad_RoundTrip()
        {
            GameSettings.Load(true);
            float m = GameSettings.Master, mu = GameSettings.Music, s = GameSettings.Sfx;
            int q = GameSettings.Quality;
            bool fx = GameSettings.SpeedEffects, fps = GameSettings.ShowFps;
            try
            {
                GameSettings.Master = 0.3f; GameSettings.Music = 0.2f; GameSettings.Sfx = 0.7f;
                GameSettings.SpeedEffects = false; GameSettings.ShowFps = true;
                GameSettings.Save();
                GameSettings.Master = 1f; GameSettings.SpeedEffects = true;
                GameSettings.Load(true);
                Assert.AreEqual(0.3f, GameSettings.Master, 1e-4f);
                Assert.AreEqual(0.2f, GameSettings.Music, 1e-4f);
                Assert.AreEqual(0.7f, GameSettings.Sfx, 1e-4f);
                Assert.IsFalse(GameSettings.SpeedEffects);
                Assert.IsTrue(GameSettings.ShowFps);
                Assert.AreEqual(0.3f, AudioListener.volume, 1e-4f, "Master volume applied");
            }
            finally
            {
                GameSettings.Master = m; GameSettings.Music = mu; GameSettings.Sfx = s;
                GameSettings.Quality = q; GameSettings.SpeedEffects = fx; GameSettings.ShowFps = fps;
                GameSettings.Save();
            }
        }

        [UnityTest]
        public IEnumerator Appearance_SwapsSkins_AndPicksUpAnimator()
        {
            int saved = PlayerAppearance.Selected;
            try
            {
                var skinA = Make("SkinA", false);
                var skinB = Make("SkinB", false);
                skinB.AddComponent<Animator>();
                var pGo = Make("Player", false);
                var p = pGo.AddComponent<PlayerController>();
                var visual = new GameObject("Visual").transform;
                visual.SetParent(pGo.transform, false);
                p.visual = visual;
                var app = pGo.AddComponent<PlayerAppearance>();
                app.player = p;
                app.skins = new[] { skinA, skinB };
                PlayerAppearance.Selected = 0;
                pGo.SetActive(true);
                yield return null;

                Assert.AreEqual("SkinA", app.Current.name);
                Assert.IsNull(p.animator);
                app.Next(1);
                yield return null;
                Assert.AreEqual("SkinB", app.Current.name);
                Assert.IsNotNull(p.animator, "Animator on the skin is wired to the controller");
                Assert.AreEqual(1, visual.childCount, "Old skin removed");
                app.Next(1);
                yield return null;
                Assert.AreEqual(0, app.CurrentIndex, "Wraps around");
            }
            finally
            {
                PlayerAppearance.Selected = saved;
            }
        }

        [UnityTest]
        public IEnumerator UI_FollowsGameFlow_MenuHudPauseGameOver()
        {
            var gm = MakeGM(false);
            var p = Make("Player").AddComponent<PlayerController>();
            var s = Make("Session").AddComponent<RunSession>();
            s.Bind(p);
            var ui = Make("UI").AddComponent<RunnerUI>();
            yield return null;

            Assert.AreEqual(RunnerUI.Screen.Menu, ui.Current);
            gm.StartRun();
            Assert.AreEqual(RunnerUI.Screen.Hud, ui.Current);
            gm.Pause();
            Assert.AreEqual(RunnerUI.Screen.Pause, ui.Current);
            gm.Resume();
            Assert.AreEqual(RunnerUI.Screen.Hud, ui.Current);
            s.Crash(null);
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.AreEqual(RunnerUI.Screen.GameOver, ui.Current);
        }

        [UnityTest]
        public IEnumerator PlayerInput_IsIgnored_OutsideARun()
        {
            var gm = MakeGM(false);
            var input = Make("Input").AddComponent<InputReader>();
            var pGo = Make("Player", false);
            var p = pGo.AddComponent<PlayerController>();
            p.input = input;
            pGo.SetActive(true);
            yield return null;

            input.SimulateLeft();
            input.SimulateUp();
            Assert.AreEqual(0, p.Lane, "Menu swipes must not move the runner");
            Assert.IsTrue(p.IsGrounded);

            gm.StartRun();
            input.SimulateLeft();
            Assert.AreEqual(-1, p.Lane);
        }
    }
}
