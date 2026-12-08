using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Runner.EditorTools
{
    /// <summary>
    /// Development helper (editor only, never in a build): runs simple scripted jobs dropped as text files
    /// into &lt;project&gt;/Automation/requests/*.txt, one command per line, and writes a log to
    /// Automation/results/&lt;name&gt;.log. It lets the build, play-mode checks, screenshots and dev log
    /// recordings run without anyone clicking in the editor.
    /// Commands: build | play | stop | wait s | start | autopilot | skin i | world | jump | slide | left | right
    /// | timescale x | shot name [w h] | record name seconds [ui] | info | tests | log text
    /// </summary>
    [InitializeOnLoad]
    static class RunnerAutomation
    {
        static readonly string Dir = Path.GetFullPath("Automation");
        static string Requests => Path.Combine(Dir, "requests");
        static string Results => Path.Combine(Dir, "results");
        public static string Shots => Path.Combine(Dir, "shots");

        static Queue<string> queue;
        static StringBuilder log;
        static string jobName;
        static double nextPoll, waitUntil;
        static bool waitingPlay, waitingStop, waitingTests;
        static DevLogRecorder recorder;
        static int errorCount;

        static RunnerAutomation()
        {
            EditorApplication.update += Tick;
        }

        static double Now => EditorApplication.timeSinceStartup;

        static void Tick()
        {
            if (queue != null) { RunJob(); return; }
            if (Now < nextPoll) return;
            nextPoll = Now + 0.5;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying) WatchScripts();
            if (!Directory.Exists(Requests)) return;

            var file = Directory.GetFiles(Requests, "*.txt").OrderBy(f => f).FirstOrDefault();
            if (file == null) return;
            string[] lines;
            try { lines = File.ReadAllLines(file); File.Delete(file); }
            catch (IOException) { return; } // still being written

            jobName = Path.GetFileNameWithoutExtension(file);
            queue = new Queue<string>(lines.Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")));
            log = new StringBuilder();
            errorCount = 0;
            Application.logMessageReceived += OnLog;
            Write($"job {jobName} started {DateTime.Now:HH:mm:ss}");
        }

        static DateTime lastScriptWrite;
        static double nextScriptCheck;

        /// <summary>Script edits made outside the editor may not raise file events: refresh when one is newer than the last seen.</summary>
        static void WatchScripts()
        {
            if (Now < nextScriptCheck) return;
            nextScriptCheck = Now + 3.0;
            DateTime newest = DateTime.MinValue;
            foreach (var f in Directory.GetFiles(Path.GetFullPath("Assets/_Project/Scripts"), "*.*", SearchOption.AllDirectories))
            {
                if (!f.EndsWith(".cs") && !f.EndsWith(".asmdef")) continue;
                var t = File.GetLastWriteTimeUtc(f);
                if (t > newest) newest = t;
            }
            foreach (var f in Directory.GetFiles(Path.GetFullPath("Assets/_Project/Tests"), "*.cs", SearchOption.AllDirectories))
            {
                var t = File.GetLastWriteTimeUtc(f);
                if (t > newest) newest = t;
            }
            // Compare with the last successful compile (the editor assembly's write time), not with a
            // baseline taken after a reload: an edit saved during a compile must still be picked up.
            var dll = Path.GetFullPath("Library/ScriptAssemblies/Runner.Editor.dll");
            var compiled = File.Exists(dll) ? File.GetLastWriteTimeUtc(dll) : DateTime.MinValue;
            if (newest <= compiled || newest <= lastScriptWrite) return;
            lastScriptWrite = newest; // one refresh per edit, even if that compile fails
            AssetDatabase.Refresh();
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Log) { if (msg.StartsWith("[Runner]")) Write("  log: " + msg); return; }
            if (type == LogType.Warning) { Write("  WARNING: " + msg); return; }
            errorCount++;
            Write($"  {type.ToString().ToUpper()}: {msg}\n{stack}");
        }

        static void Write(string s)
        {
            log.AppendLine(s);
            try
            {
                Directory.CreateDirectory(Results);
                File.WriteAllText(Path.Combine(Results, jobName + ".log"), log.ToString());
            }
            catch (IOException) { }
        }

        static void Finish()
        {
            Write($"job done {DateTime.Now:HH:mm:ss} errors={errorCount}");
            Application.logMessageReceived -= OnLog;
            queue = null;
        }

        static void RunJob()
        {
            if (waitingTests) return;
            if (waitingPlay) { if (!EditorApplication.isPlaying) return; waitingPlay = false; waitUntil = Now + 1.0; }
            if (waitingStop) { if (EditorApplication.isPlaying) return; waitingStop = false; }
            if (Now < waitUntil) return;
            if (recorder || soaking) return;
            if (queue.Count == 0) { Finish(); return; }

            string line = queue.Dequeue();
            var a = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            Write("> " + line);
            try { Execute(a); }
            catch (Exception e) { errorCount++; Write("  EXCEPTION: " + e); }
        }

        static float F(string[] a, int i, float d) => a.Length > i ? float.Parse(a[i], CultureInfo.InvariantCulture) : d;
        static int I(string[] a, int i, int d) => a.Length > i ? int.Parse(a[i], CultureInfo.InvariantCulture) : d;

        static void Execute(string[] a)
        {
            var player = PlayerController.Current;
            switch (a[0].ToLowerInvariant())
            {
                case "build":
                    if (EditorApplication.isPlaying) { Write("  cannot build in play mode"); break; }
                    AssetDatabase.Refresh(); // pick up files added outside the editor
                    RunnerSceneBuilder.BuildGameScene();
                    Write("  built");
                    break;
                case "open":
                    EditorSceneManager.OpenScene(RunnerSceneBuilder.GameScenePath);
                    break;
                case "play":
                    if (!EditorApplication.isPlaying)
                    {
                        if (EditorSceneManager.GetActiveScene().path != RunnerSceneBuilder.GameScenePath)
                            EditorSceneManager.OpenScene(RunnerSceneBuilder.GameScenePath);
                        EditorApplication.isPlaying = true;
                    }
                    waitingPlay = true;
                    break;
                case "stop":
                    EditorApplication.isPlaying = false;
                    waitingStop = true;
                    break;
                case "wait":
                    waitUntil = Now + F(a, 1, 1f);
                    break;
                case "start":
                    if (GameManager.Instance) GameManager.Instance.StartRun();
                    break;
                case "autopilot":
                    if (player && !player.GetComponent<Autopilot>())
                    {
                        var ap = player.gameObject.AddComponent<Autopilot>();
                        ap.player = player;
                    }
                    break;
                case "skin":
                {
                    var app = player ? player.GetComponent<PlayerAppearance>() : null;
                    if (app) { app.Apply(I(a, 1, 0)); Write($"  skin = {app.NameOf(app.CurrentIndex)}"); }
                    break;
                }
                case "world":
                {
                    var sp = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
                    if (sp) sp.ForceNextWorld();
                    break;
                }
                case "boostsoon": if (GameManager.Instance) GameManager.Instance.boostEvery = GameManager.Instance.Distance + F(a, 1, 30f); break;
                case "pause": if (GameManager.Instance) GameManager.Instance.Pause(); break;
                case "resume": if (GameManager.Instance) GameManager.Instance.Resume(); break;
                case "nextmusic":
                    if (AudioManager.Instance) { AudioManager.Instance.NextRunTrack(); Write("  run music -> " + AudioManager.Instance.RunTrackLabel); }
                    break;
                case "credits":
                {
                    var ui = UnityEngine.Object.FindAnyObjectByType<RunnerUI>();
                    if (!ui) break;
                    var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    typeof(RunnerUI).GetMethod("ShowOnly", flags).Invoke(ui, new object[] { RunnerUI.Screen.Credits });
                    typeof(RunnerUI).GetMethod("ShowCreditPage", flags).Invoke(ui, new object[] { I(a, 1, 0) });
                    break;
                }
                case "settingsprobe": SettingsProbe(); break;
                case "musicseek":
                case "music":
                {
                    var am = AudioManager.Instance;
                    if (!am) break;
                    foreach (var src in am.GetComponents<AudioSource>())
                    {
                        if (!src.clip || src.clip.length < 20f) continue;
                        if (a[0] == "musicseek" && src.isPlaying) src.time = Mathf.Max(0f, src.clip.length - F(a, 1, 3f));
                        Write($"  music src: {src.clip.name} playing={src.isPlaying} t={src.time:0.0}/{src.clip.length:0.0} vol={src.volume:0.00} loop={src.loop}");
                    }
                    Write($"  menu label={am.MenuMusicLabel} run label={am.RunTrackLabel}");
                    break;
                }
                case "showfps": GameSettings.ShowFps = I(a, 1, 1) != 0; break;
                case "jump": if (player) player.Jump(); break;
                case "slide": if (player) player.Slide(); break;
                case "left": if (player) player.MoveLeft(); break;
                case "right": if (player) player.MoveRight(); break;
                case "die": if (player) player.Die(); break;
                case "timescale": Time.timeScale = F(a, 1, 1f); break;
                case "shot": Shot(a.Length > 1 ? a[1] : "shot", I(a, 2, 1600), I(a, 3, 900), false); break;
                case "shotui": Shot(a.Length > 1 ? a[1] : "shot", I(a, 2, 1600), I(a, 3, 900), true); break;
                case "record":
                {
                    var cam = Camera.main;
                    if (!cam) break;
                    recorder = cam.gameObject.AddComponent<DevLogRecorder>();
                    recorder.outputFolder = Path.GetFullPath(Path.Combine("DevLog", a.Length > 1 ? a[1] : "clip"));
                    recorder.seconds = F(a, 2, 8f);
                    recorder.sourceCamera = cam;
                    recorder.includeUI = a.Length > 3 && a[3] == "ui";
                    recorder.warmupSeconds = 0f;
                    EditorApplication.update += WatchRecorder;
                    break;
                }
                case "cam":
                {
                    var cam = Camera.main;
                    if (!cam) break;
                    var follow = cam.GetComponent<CameraFollow>();
                    if (follow) follow.enabled = false;
                    var origin = player ? player.transform.position : Vector3.zero;
                    cam.transform.position = origin + new Vector3(F(a, 1, 0f), F(a, 2, 3f), F(a, 3, -7f));
                    cam.transform.rotation = Quaternion.Euler(F(a, 5, 10f), F(a, 4, 0f), 0f);
                    break;
                }
                case "camchunk":
                {
                    var cam = Camera.main;
                    var sp = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
                    var ch = sp ? sp.ActiveChunks.FirstOrDefault(c => c.name == a[1]) : null;
                    if (!cam || !ch) { Write("  chunk not active: " + a[1]); break; }
                    var follow = cam.GetComponent<CameraFollow>();
                    if (follow) follow.enabled = false;
                    cam.transform.position = ch.transform.position + new Vector3(F(a, 2, 0f), F(a, 3, 3f), F(a, 4, 0f));
                    cam.transform.rotation = Quaternion.Euler(F(a, 6, 10f), F(a, 5, 0f), 0f);
                    break;
                }
                case "mat":
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{a[1]}.mat");
                    if (!m) { Write("  no material"); break; }
                    Write($"  {m.name} shader={m.shader.name} kw=[{string.Join(",", m.shaderKeywords)}] base={m.GetColor("_BaseColor")} emis={(m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")} map={(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "-")}");
                    break;
                }
                case "yaw":
                {
                    var model = player && player.visual ? player.visual.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Model") : null;
                    if (model) model.Rotate(0f, F(a, 1, 90f), 0f, Space.World);
                    break;
                }
                case "follow":
                {
                    var follow = Camera.main ? Camera.main.GetComponent<CameraFollow>() : null;
                    if (follow) follow.enabled = true;
                    break;
                }
                case "rend":
                {
                    var sp = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
                    var ch = sp ? sp.ActiveChunks.Skip(2).FirstOrDefault() : null;
                    if (!ch) break;
                    var mpb = new MaterialPropertyBlock();
                    foreach (var r in ch.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.GetPropertyBlock(mpb);
                        var m = r.sharedMaterial;
                        Write($"  {ch.name}/{r.name} mat={(m ? m.name : "-")} kwEm={(m && m.IsKeywordEnabled("_EMISSION"))} emis={(m && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "-")} mpb={r.HasPropertyBlock()} mpbEmis={mpb.GetColor("_EmissionColor")}");
                    }
                    break;
                }
                case "soak":
                {
                    soakUntil = Now + F(a, 1, 120f);
                    soakRuns = 0; soakBest = 0f; soakTotal = 0f;
                    soakKinds.Clear();
                    Time.timeScale = F(a, 2, 1f);
                    soakScale = Time.timeScale;
                    EditorApplication.update += WatchSoak;
                    SoakStart();
                    break;
                }
                case "platforms":
                    foreach (var t in new[] { BuildTarget.StandaloneWindows64, BuildTarget.WebGL, BuildTarget.Android })
                        Write($"  {t}: supported={BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(t), t)}");
                    break;
                case "buildplayer": BuildPlayer(a[1], a.Length > 2 ? string.Join(" ", a.Skip(2)) : null); break;
                case "info": Write(Info()); break;
                case "kit": foreach (var n in a.Skip(1)) Write("  " + RunnerSceneBuilder.KitInfo(n)); break;
                case "tests": RunTests(a.Length > 1 ? a[1] : "Runner.Tests.PlayMode"); break;
                case "log": Write("  " + string.Join(" ", a.Skip(1))); break;
                default: Write("  unknown command"); break;
            }
        }

        // ------------------------------------------------------------------ settings probe

        /// <summary>Opens Settings, then for every slider: what a click hits, and whether a simulated drag moves it.</summary>
        static void SettingsProbe()
        {
            var ui = UnityEngine.Object.FindAnyObjectByType<RunnerUI>();
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (!ui || !es) { Write("  no UI / EventSystem"); return; }
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(RunnerUI).GetMethod("OpenSettings", flags).Invoke(ui, new object[] { RunnerUI.Screen.Menu });
            Canvas.ForceUpdateCanvases();
            Write($"  screen {UnityEngine.Screen.width}x{UnityEngine.Screen.height}  master={GameSettings.Master:0.00} music={GameSettings.Music:0.00} sfx={GameSettings.Sfx:0.00} listener={AudioListener.volume:0.00}");
            foreach (var sl in ui.GetComponentsInChildren<UnityEngine.UI.Slider>(true))
            {
                var rt = (RectTransform)sl.transform;
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 Pt(float t) => RectTransformUtility.WorldToScreenPoint(null, Vector3.Lerp((c[0] + c[1]) * 0.5f, (c[2] + c[3]) * 0.5f, t));
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                var ped = new UnityEngine.EventSystems.PointerEventData(es) { position = Pt(0.5f), button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
                es.RaycastAll(ped, hits);
                string top = hits.Count > 0 ? hits[0].gameObject.name + " (" + hits[0].gameObject.transform.parent.name + ")" : "nothing";
                float before = sl.value;
                ped.position = Pt(0.15f);
                ped.pressPosition = ped.position;
                ped.pointerPressRaycast = hits.Count > 0 ? hits[0] : default;
                ped.pointerCurrentRaycast = ped.pointerPressRaycast;
                UnityEngine.EventSystems.ExecuteEvents.Execute(sl.gameObject, ped, UnityEngine.EventSystems.ExecuteEvents.pointerDownHandler);
                float afterDown = sl.value;
                ped.position = Pt(0.85f);
                UnityEngine.EventSystems.ExecuteEvents.Execute(sl.gameObject, ped, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
                float afterDrag = sl.value;
                UnityEngine.EventSystems.ExecuteEvents.Execute(sl.gameObject, ped, UnityEngine.EventSystems.ExecuteEvents.pointerUpHandler);
                sl.value = before;
                Write($"  {sl.name}: rect={rt.rect.size} hitTop={top} interactable={sl.interactable} value {before:0.00} -> down@15% {afterDown:0.00} -> drag@85% {afterDrag:0.00}");
            }
            int rc = 0;
            foreach (var gr in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.GraphicRaycaster>()) rc++;
            foreach (var btn in ui.GetComponentsInChildren<UnityEngine.UI.Button>(false).Take(3))
            {
                var c = new Vector3[4];
                ((RectTransform)btn.transform).GetWorldCorners(c);
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = (c[0] + c[2]) * 0.5f }, hits);
                Write($"  button {btn.GetComponentInChildren<UnityEngine.UI.Text>()?.text}: center={(Vector2)((c[0] + c[2]) * 0.5f)} hits={hits.Count} top={(hits.Count > 0 ? hits[0].gameObject.name : "-")}");
            }
            Write($"  raycasters={rc} canvases={UnityEngine.Object.FindObjectsByType<Canvas>().Length}");
            Write($"  after: master={GameSettings.Master:0.00} music={GameSettings.Music:0.00} sfx={GameSettings.Sfx:0.00} listener={AudioListener.volume:0.00}");
        }

        // ------------------------------------------------------------------ soak test

        static double soakUntil;
        static int soakRuns;
        static float soakBest, soakTotal, soakScale = 1f, soakDeadAt = -1f;
        static readonly Dictionary<string, int> soakKinds = new Dictionary<string, int>();
        static bool soaking;

        static void SoakStart()
        {
            soaking = true;
            soakDeadAt = -1f;
            var gm = GameManager.Instance;
            var p = PlayerController.Current;
            if (!gm || !p) return;
            if (!p.GetComponent<Autopilot>()) p.gameObject.AddComponent<Autopilot>().player = p;
            if (gm.State == GameState.Ready) gm.StartRun();
            Time.timeScale = soakScale;
        }

        static void WatchSoak()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= WatchSoak; soaking = false; return; }
            var gm = GameManager.Instance;
            if (!gm) return;
            if (gm.State == GameState.Ready) { SoakStart(); return; }
            var cur = PlayerController.Current;
            if (gm.State == GameState.Running && cur && !cur.GetComponent<Autopilot>()) { SoakStart(); return; } // after "run again"
            if (gm.State != GameState.Dead) return;
            if (soakDeadAt < 0f)
            {
                soakDeadAt = (float)Now;
                soakRuns++;
                soakTotal += gm.Distance;
                soakBest = Mathf.Max(soakBest, gm.Distance);
                var hit = RunSession.Instance ? RunSession.Instance.LastHit : null;
                var sp = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
                string key = (hit ? hit.kind.ToString() : "?") + "@" + (sp ? sp.WorldName(sp.PlayerWorld) : "?");
                soakKinds[key] = soakKinds.TryGetValue(key, out int n) ? n + 1 : 1;
                Write($"  run {soakRuns}: {gm.Distance:0} m, speed {gm.Speed:0.0}, hit {key}, boost {gm.BoostLevel}");
                return;
            }
            if (Now - soakDeadAt < 1.0) return;
            if (Now > soakUntil)
            {
                EditorApplication.update -= WatchSoak;
                soaking = false;
                Time.timeScale = 1f;
                Write($"  SOAK runs={soakRuns} best={soakBest:0} avg={(soakRuns > 0 ? soakTotal / soakRuns : 0f):0} hits: {string.Join(", ", soakKinds.Select(k => k.Key + " x" + k.Value))}");
                return;
            }
            soakDeadAt = -1f;
            gm.Restart(true);
        }

        static void WatchRecorder()
        {
            if (recorder && !recorder.Done) return;
            if (recorder) Write($"  recorded {recorder.FramesWritten} frames to {recorder.outputFolder}");
            if (recorder) UnityEngine.Object.Destroy(recorder);
            recorder = null;
            EditorApplication.update -= WatchRecorder;
        }

        static void Shot(string name, int w, int h, bool ui)
        {
            var cam = Camera.main;
            if (!cam) { Write("  no camera"); return; }
            Directory.CreateDirectory(Shots);
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            var prev = cam.targetTexture;
            cam.targetTexture = rt; // first, so the UI lays itself out for this size
            var switched = new List<Canvas>();
            if (ui)
                foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>())
                {
                    if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 0.5f;
                    switched.Add(c);
                }
            Canvas.ForceUpdateCanvases();
            cam.Render();
            cam.targetTexture = prev;
            foreach (var c in switched) c.renderMode = RenderMode.ScreenSpaceOverlay;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            bool png = w * h > 1600 * 900; // big shots (covers, store art) stay lossless
            string path = Path.Combine(Shots, name + (png ? ".png" : ".jpg"));
            File.WriteAllBytes(path, png ? tex.EncodeToPNG() : tex.EncodeToJPG(90));
            UnityEngine.Object.DestroyImmediate(tex);
            Write("  saved " + path);
        }

        static string Info()
        {
            var sb = new StringBuilder();
            var gm = GameManager.Instance;
            var p = PlayerController.Current;
            var sp = UnityEngine.Object.FindAnyObjectByType<ChunkSpawner>();
            sb.AppendLine($"  editor paused={EditorApplication.isPaused} timeScale={Time.timeScale} frame={Time.frameCount} fps={1f / Mathf.Max(1e-4f, Time.smoothDeltaTime / Mathf.Max(0.01f, Time.timeScale)):0}");
            if (gm) sb.AppendLine($"  state={gm.State} speed={gm.Speed:0.0} dist={gm.Distance:0} boost={gm.BoostLevel} nightGlow={NightGlow.On} overdrive={(PowerUpController.Instance ? PowerUpController.Instance.OverdriveRemaining : 0f):0.0}");
            if (p) sb.AppendLine($"  player z={p.transform.position.z:0.0} lane={p.Lane} grounded={p.IsGrounded} sliding={p.IsSliding} alive={p.IsAlive}");
            if (sp)
            {
                sb.AppendLine($"  worlds={sp.WorldCount} spawnWorld={sp.SpawnWorld} playerWorld={sp.PlayerWorld} created={sp.InstancesCreated}");
                sb.AppendLine("  chunks: " + string.Join(", ", sp.ActiveChunks.Select(c => $"{c.name}[w{c.WorldIndex}{(c.IsWorldEntry ? " gate" : "")}]")));
            }
            var skin = p ? p.GetComponentInChildren<PixelSpriteSkin>() : null;
            if (skin) sb.AppendLine($"  sprite strip={skin.CurrentStrip} frame={skin.CurrentFrame} tilt={skin.Tilt:0} squash={skin.Squash:0.00}");
            var anim = p ? p.animator : null;
            if (anim && anim.runtimeAnimatorController)
            {
                var st = anim.GetCurrentAnimatorStateInfo(0);
                sb.AppendLine($"  animator state hash={st.shortNameHash} idle={st.IsName("Idle")} run={st.IsName("Run")} jump={st.IsName("Jump")} slide={st.IsName("Slide")} dead={st.IsName("Dead")}");
            }
            sb.AppendLine($"  fog={RenderSettings.fogColor} density={RenderSettings.fogDensity:0.0000}");
            var holo = UnityEngine.Object.FindAnyObjectByType<Hologram>();
            if (holo) sb.AppendLine($"  hologram pos={holo.transform.position} visible={holo.Visible} cardOn={(holo.card && holo.card.enabled)} mat={(holo.card ? holo.card.sharedMaterial.shader.name : "-")} supported={(holo.card && holo.card.sharedMaterial.shader.isSupported)} enabled={holo.isActiveAndEnabled} phase={typeof(Hologram).GetField("phase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(holo)} timer={typeof(Hologram).GetField("timer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(holo)}");
            else sb.AppendLine("  hologram: none");
            return sb.ToString().TrimEnd();
        }

        // ------------------------------------------------------------------ player builds

        static void BuildPlayer(string target, string outPath)
        {
            BuildTarget t;
            string defaultPath;
            switch (target.ToLowerInvariant())
            {
                case "windows": t = BuildTarget.StandaloneWindows64; defaultPath = "Builds/Windows/TokyoEdgeRunner.exe"; break;
                case "webgl": t = BuildTarget.WebGL; defaultPath = "Builds/WebGL"; break;
                case "android": t = BuildTarget.Android; defaultPath = "Builds/Android/TokyoEdgeRunner.apk"; break;
                default: Write("  unknown target " + target); return;
            }
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { RunnerSceneBuilder.GameScenePath },
                target = t,
                targetGroup = BuildPipeline.GetBuildTargetGroup(t),
                locationPathName = Path.GetFullPath(outPath ?? defaultPath),
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var sum = report.summary;
            Write($"  {t}: {sum.result} size={sum.totalSize / 1048576f:0.0} MB time={sum.totalTime.TotalMinutes:0.0} min errors={sum.totalErrors} -> {opts.locationPathName}");
        }

        // ------------------------------------------------------------------ tests

        sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                Write($"  {result.TestStatus,-8} {result.Test.Name} ({result.Duration:0.0}s){(result.TestStatus == TestStatus.Failed ? "\n    " + result.Message : "")}");
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                Write($"  TESTS passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
                waitingTests = false;
            }
        }

        static TestRunnerApi api;
        static Callbacks callbacks;

        static void RunTests(string assembly)
        {
            if (!api) api = ScriptableObject.CreateInstance<TestRunnerApi>();
            if (callbacks == null) { callbacks = new Callbacks(); api.RegisterCallbacks(callbacks); }
            waitingTests = true;
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.PlayMode, assemblyNames = new[] { assembly } }));
        }
    }
}
