using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>
    /// One-click, repeatable scene build. Everything visible in the Game scene is generated here:
    /// materials, track-chunk prefabs (combined meshes, one draw per material), player, camera,
    /// lighting, post-processing and the game systems. Re-run after changing anything in this file.
    /// Menu: Runner > Build Game Scene.
    /// </summary>
    public static partial class RunnerSceneBuilder
    {
        const string Root = RunnerProjectSetup.Root;
        const string MaterialDir = Root + "/Materials";
        const string MeshDir = Root + "/Generated/Meshes";
        const string ChunkDir = Root + "/Prefabs/Chunks";
        const string SceneDir = Root + "/Scenes";
        public const string GameScenePath = SceneDir + "/Game.unity";

        public const float ChunkLength = 30f;
        public const float LaneWidth = 2.6f;

        [MenuItem("Runner/Build Game Scene", priority = 0)]
        public static void BuildGameSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildGameScene();
        }

        [MenuItem("Runner/Open Game Scene", priority = 1)]
        public static void OpenGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(GameScenePath);
        }

        /// <summary>No dialogs: safe to call from automation (Unity CLI / MCP).</summary>
        public static void BuildGameScene()
        {
            foreach (var d in new[] { MaterialDir, MeshDir, ChunkDir, SceneDir }) RunnerProjectSetup.EnsureFolder(d);
            RunnerProjectSetup.Apply();

            var pal = new Palette();
            var start = BuildChunk(pal, new ChunkStyle("Start", 101) { signChance = 0.3f });
            var variants = new[]
            {
                BuildChunk(pal, new ChunkStyle("Avenue", 202)),
                BuildChunk(pal, new ChunkStyle("NeonAlley", 303) { heightMul = 1.35f, signChance = 0.85f, windowLit = 0.6f }),
                BuildChunk(pal, new ChunkStyle("Overpass", 404) { overpass = true }),
                BuildChunk(pal, new ChunkStyle("Plaza", 505) { plaza = true, signChance = 0.55f }),
            };

            worldBuild = BuildWorlds(pal);
            var gameplay = BuildGameplayPrefabs(pal);
            gameplay.effects = BuildEffectPrefabs(pal);
            BuildScene(pal, start, variants, gameplay);
            ReassertEmission();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Runner] Game scene built: {GameScenePath} ({variants.Length} chunk variants + start chunk).");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        sealed class Palette
        {
            public readonly Material Road, Marking, Sidewalk, Curb, Metal, BuildingA, BuildingB, BuildingC, BuildingD;
            /// <summary>True when the ambientCG facades (with real lit windows) are in use.</summary>
            public readonly bool Facades;
            public readonly Material NeonCyan, NeonMagenta, NeonAmber, NeonPurple, NeonRed, WindowWarm, WindowCool, Billboard;
            public readonly Material PlayerSuit, PlayerVisor;
            public readonly Material[] Buildings, Neons;

            public static readonly Color Cyan = new Color(0.05f, 0.85f, 1f);
            public static readonly Color Magenta = new Color(1f, 0.12f, 0.75f);
            public static readonly Color Amber = new Color(1f, 0.55f, 0.1f);
            public static readonly Color Purple = new Color(0.55f, 0.2f, 1f);

            public Palette()
            {
                Road = Lit("M_Road_Wet", new Color(0.035f, 0.036f, 0.042f), 0.86f);
                Marking = Lit("M_RoadMarking", new Color(0.62f, 0.62f, 0.64f), 0.55f);
                Sidewalk = Lit("M_Sidewalk", new Color(0.11f, 0.11f, 0.12f), 0.45f);
                Curb = Lit("M_Curb", new Color(0.2f, 0.2f, 0.21f), 0.35f);
                Metal = Lit("M_DarkMetal", new Color(0.12f, 0.12f, 0.14f), 0.6f, 0.85f);
                BuildingA = Lit("M_Building_A", new Color(0.18f, 0.19f, 0.23f), 0.3f, 0.1f);
                BuildingB = Lit("M_Building_B", new Color(0.24f, 0.22f, 0.23f), 0.4f, 0.1f);
                BuildingC = Lit("M_Building_C", new Color(0.13f, 0.16f, 0.2f), 0.65f, 0.35f);

                NeonCyan = Unlit("N_Cyan", Cyan, 1.6f);
                NeonMagenta = Unlit("N_Magenta", Magenta, 1.6f);
                NeonAmber = Unlit("N_Amber", Amber, 1.35f);
                NeonPurple = Unlit("N_Purple", Purple, 1.6f);
                NeonRed = Unlit("N_BeaconRed", new Color(1f, 0.08f, 0.05f), 1.8f);
                WindowWarm = Unlit("N_WindowWarm", new Color(1f, 0.72f, 0.42f), 0.6f);
                WindowCool = Unlit("N_WindowCool", new Color(0.55f, 0.75f, 1f), 0.52f);
                Billboard = Unlit("N_Billboard", new Color(0.9f, 0.2f, 0.85f), 0.72f);

                PlayerSuit = Lit("M_PlayerSuit", new Color(0.16f, 0.17f, 0.2f), 0.7f, 0.6f);
                PlayerVisor = Unlit("N_PlayerVisor", Cyan, 2.2f);

                BuildingD = Lit("M_Building_D", new Color(0.12f, 0.13f, 0.16f), 0.3f, 0.1f);

                Facades = TexturesAvailable;
                if (Facades)
                {
                    ApplyPBR(Road, "Asphalt031", 5f, new Color(0.3f, 0.3f, 0.34f), 1f, 0.35f, smoothScale: 0.3f, smoothBias: 0.6f);
                    ApplyPBR(Sidewalk, "Concrete049", 3f, new Color(0.42f, 0.42f, 0.45f), 0.85f, 0.6f);
                    ApplyPBR(Curb, "Concrete049", 2f, new Color(0.55f, 0.55f, 0.58f), 0.7f, 1f);
                    // Facades: modest smoothness + soft normals, or the HDRI reflections glitter at distance.
                    ApplyPBR(BuildingA, "Facade009", 48f, new Color(0.85f, 0.88f, 0.95f), 0.5f, 0.5f, emission: 1.5f);
                    ApplyPBR(BuildingB, "Facade013", 70f, new Color(0.8f, 0.78f, 0.78f), 0.45f, 0.5f, emission: 0.75f);
                    ApplyPBR(BuildingC, "Facade017", 32f, new Color(0.8f, 0.82f, 0.88f), 0.5f, 0.5f, emission: 1.3f);
                    ApplyPBR(BuildingD, "Facade011", 50f, new Color(0.8f, 0.82f, 0.9f), 0.45f, 0.5f, emission: 1.1f);
                }

                Buildings = new[] { BuildingA, BuildingB, BuildingC };
                Neons = new[] { NeonCyan, NeonMagenta, NeonAmber, NeonPurple };
            }
        }

        static Material LoadOrCreate(string name, string shaderName)
        {
            string path = $"{MaterialDir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) Debug.LogError($"[Runner] Shader '{shaderName}' not found – is URP installed?");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (shader != null && m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            return m;
        }

        static Material Lit(string name, Color c, float smoothness, float metallic = 0f)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Unlit HDR colour (> 1) so URP bloom makes it glow. Cheap: no lighting maths.</summary>
        static Material Unlit(string name, Color c, float intensity)
        {
            var m = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
            m.SetColor("_BaseColor", new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        // =====================================================================
        // Mesh batching: every chunk becomes one mesh per material
        // =====================================================================

        sealed class MeshBatch
        {
            readonly Dictionary<Material, List<CombineInstance>> groups = new Dictionary<Material, List<CombineInstance>>();
            readonly List<Mesh> temp = new List<Mesh>();

            public void Box(Material m, Vector3 center, Vector3 size, float yaw = 0f)
            {
                var mesh = BoxMesh(size);
                temp.Add(mesh);
                if (!groups.TryGetValue(m, out var list)) groups[m] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(center, Quaternion.Euler(0f, yaw, 0f), Vector3.one) });
            }

            /// <summary>Adds one sub-mesh of an imported model (Day 5 kit props).</summary>
            public void Add(Material m, Mesh mesh, int subMesh, Matrix4x4 matrix)
            {
                if (!groups.TryGetValue(m, out var list)) groups[m] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = subMesh, transform = matrix });
            }

            public void Build(Transform parent, string prefix)
            {
                foreach (var kv in groups)
                {
                    var mesh = new Mesh { name = $"{prefix}_{kv.Key.name}", indexFormat = IndexFormat.UInt32 };
                    mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();

                    string path = $"{MeshDir}/{mesh.name}.asset";
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(mesh, path);

                    var go = new GameObject(kv.Key.name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = kv.Key;
                    bool emissive = kv.Key.shader != null && kv.Key.shader.name.Contains("Unlit");
                    r.shadowCastingMode = emissive ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = !emissive;
                    r.lightProbeUsage = LightProbeUsage.Off;
                }
                foreach (var m in temp) Object.DestroyImmediate(m);
                temp.Clear();
                groups.Clear();
            }
        }

        /// <summary>Box with UVs in metres (1 UV unit = 1 m) so tiling textures stay the right size on any box (Day 3).</summary>
        static Mesh BoxMesh(Vector3 s)
        {
            var h = s * 0.5f;
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var t = new List<int>(36);

            void Face(Vector3 normal, Vector3 u, Vector3 w)
            {
                // Cross(u, w) == normal  ->  clockwise winding seen from outside (Unity front face).
                Vector3 c = Vector3.Scale(normal, h), du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
                float uLen = Vector3.Scale(u, s).magnitude, wLen = Vector3.Scale(w, s).magnitude;
                int i = v.Count;
                v.Add(c - du - dw); v.Add(c + du - dw); v.Add(c + du + dw); v.Add(c - du + dw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(uLen, 0f)); uv.Add(new Vector2(uLen, wLen)); uv.Add(new Vector2(0f, wLen));
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            Face(Vector3.forward, Vector3.right, Vector3.up);
            Face(Vector3.back, Vector3.left, Vector3.up);
            Face(Vector3.right, Vector3.back, Vector3.up);
            Face(Vector3.left, Vector3.forward, Vector3.up);
            Face(Vector3.up, Vector3.forward, Vector3.right);
            Face(Vector3.down, Vector3.right, Vector3.forward);

            var mesh = new Mesh();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            return mesh;
        }

        // =====================================================================
        // Track chunks
        // =====================================================================

        sealed class ChunkStyle
        {
            public readonly string name;
            public readonly int seed;
            public float heightMul = 1f;
            public float signChance = 0.45f;
            public float windowLit = 0.5f;
            public bool overpass;
            public bool plaza;
            /// <summary>World gate (Day 5): neon arch, no obstacles.</summary>
            public bool gate;
            public ChunkStyle(string name, int seed) { this.name = name; this.seed = seed; }
        }

        static float R(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static TrackChunk BuildChunk(Palette p, ChunkStyle s)
        {
            var rng = new System.Random(s.seed);
            float L = ChunkLength;
            var root = new GameObject("Chunk_" + s.name);
            var chunk = root.AddComponent<TrackChunk>();
            chunk.length = L;

            var b = new MeshBatch();

            // --- Road (top surface at y = 0) ---
            b.Box(p.Road, new Vector3(0f, -0.15f, L * 0.5f), new Vector3(9.2f, 0.3f, L));
            for (int k = 0; k < 5; k++)
            {
                float zc = 3f + 6f * k;
                b.Box(p.Marking, new Vector3(-LaneWidth * 0.5f, 0.006f, zc), new Vector3(0.12f, 0.012f, 3f));
                b.Box(p.Marking, new Vector3(LaneWidth * 0.5f, 0.006f, zc), new Vector3(0.12f, 0.012f, 3f));
            }

            foreach (int sd in new[] { -1, 1 })
            {
                b.Box(p.Marking, new Vector3(sd * 4.15f, 0.006f, L * 0.5f), new Vector3(0.12f, 0.012f, L));
                b.Box(p.Curb, new Vector3(sd * 4.75f, 0.11f, L * 0.5f), new Vector3(0.3f, 0.22f, L));
                b.Box(p.Sidewalk, new Vector3(sd * 6.85f, 0.1f, L * 0.5f), new Vector3(3.9f, 0.2f, L));
                b.Box(sd < 0 ? p.NeonCyan : p.NeonMagenta, new Vector3(sd * 4.58f, 0.235f, L * 0.5f), new Vector3(0.05f, 0.03f, L));

                BuildFrontRow(b, p, rng, sd, s);
                BuildBackRow(b, p, rng, sd, s);
            }

            // --- Street lamps: one per side, staggered, coloured light pools on the wet road ---
            AddLamp(b, root.transform, p, -1, 7.5f, p.NeonCyan, Palette.Cyan);
            AddLamp(b, root.transform, p, +1, 22.5f, p.NeonMagenta, Palette.Magenta);

            if (s.overpass) BuildOverpass(b, root.transform, p, L * 0.5f);
            if (s.gate)
            {
                BuildGateArch(b, root.transform, p, 6f);
                chunk.calm = true;
            }

            b.Build(root.transform, "Chunk_" + s.name);

            string path = $"{ChunkDir}/Chunk_{s.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<TrackChunk>();
        }

        static void BuildFrontRow(MeshBatch b, Palette p, System.Random rng, int sd, ChunkStyle s)
        {
            float L = ChunkLength;
            float z = 0f;
            while (z < L - 0.5f)
            {
                float w = R(rng, 5f, 11f);
                if (L - (z + w) < 2.5f) w = L - z; // no tiny slivers at the chunk end
                if (rng.NextDouble() < 0.12 && w < L - z)
                {
                    z += R(rng, 2f, 4f); // alley gap
                    continue;
                }

                float depth = R(rng, 8f, 14f);
                float h = R(rng, 9f, 38f) * s.heightMul;
                if (s.plaza && sd > 0) h = R(rng, 5f, 8f);
                float inner = 9f + R(rng, 0f, 1.2f);
                float faceX = sd * inner;
                float cz = z + w * 0.5f;

                b.Box(p.Buildings[rng.Next(p.Buildings.Length)], new Vector3(sd * (inner + depth * 0.5f), h * 0.5f, cz), new Vector3(depth, h, w - 0.25f));

                // Lit window bands on the road-facing facade (grey-box only: facade textures have real windows)
                for (float fy = 2.8f; !p.Facades && fy < h - 1.5f; fy += 3.1f)
                {
                    if (rng.NextDouble() > s.windowLit) continue;
                    var wm = rng.NextDouble() < 0.6 ? p.WindowWarm : p.WindowCool;
                    int segs = 1 + rng.Next(3);
                    float segW = (w - 1.2f) / segs;
                    for (int i = 0; i < segs; i++)
                    {
                        if (rng.NextDouble() < 0.35) continue;
                        float sz = z + 0.6f + segW * (i + 0.5f);
                        b.Box(wm, new Vector3(faceX - sd * 0.03f, fy, sz), new Vector3(0.06f, 1.05f, segW * 0.8f));
                    }
                }

                // Plaza: big glowing shop front at street level
                if (s.plaza && sd > 0)
                    b.Box(p.NeonAmber, new Vector3(faceX - sd * 0.03f, 1.6f, cz), new Vector3(0.06f, 2.2f, (w - 1f) * 0.85f));

                // Vertical neon sign with a dark backing plate
                if (rng.NextDouble() < s.signChance)
                {
                    var nm = p.Neons[rng.Next(p.Neons.Length)];
                    float sy = R(rng, 3.5f, Mathf.Max(3.6f, Mathf.Min(10f, h - 2f)));
                    float sh = R(rng, 1.6f, 4.5f);
                    float sz = z + R(rng, 1f, Mathf.Max(1.1f, w - 1f));
                    b.Box(p.Metal, new Vector3(faceX - sd * 0.2f, sy, sz), new Vector3(0.12f, sh + 0.4f, 0.9f));
                    b.Box(nm, new Vector3(faceX - sd * 0.29f, sy, sz), new Vector3(0.06f, sh, 0.55f));
                }

                // Roof edge trim
                if (rng.NextDouble() < 0.35)
                    b.Box(p.Neons[rng.Next(p.Neons.Length)], new Vector3(faceX - sd * 0.04f, h - 0.25f, cz), new Vector3(0.08f, 0.1f, w - 0.5f));

                z += w;
            }
        }

        /// <summary>Tall skyline row behind the street for depth; sparse windows and red aircraft beacons.</summary>
        static void BuildBackRow(MeshBatch b, Palette p, System.Random rng, int sd, ChunkStyle s)
        {
            float L = ChunkLength;
            float z = 0f;
            while (z < L - 0.5f)
            {
                float w = Mathf.Min(R(rng, 8f, 15f), L - z);
                if (L - (z + w) < 3f) w = L - z;
                float x = sd * R(rng, 24f, 34f);
                float h = R(rng, 28f, 85f) * s.heightMul;
                float cz = z + w * 0.5f;
                b.Box(rng.NextDouble() < 0.5 ? p.BuildingD : p.BuildingA, new Vector3(x, h * 0.5f, cz), new Vector3(10f, h, w - 0.5f));

                for (float fy = 4f; !p.Facades && fy < h - 2f; fy += 4.5f)
                    if (rng.NextDouble() < 0.22)
                        b.Box(rng.NextDouble() < 0.5 ? p.WindowWarm : p.WindowCool,
                              new Vector3(x - sd * 5.03f, fy, cz), new Vector3(0.06f, 1.2f, (w - 2f) * R(rng, 0.3f, 0.9f)));

                if (rng.NextDouble() < 0.4)
                    b.Box(p.NeonRed, new Vector3(x, h + 0.25f, cz), new Vector3(0.4f, 0.5f, 0.4f));

                z += w;
            }
        }

        static void AddLamp(MeshBatch b, Transform parent, Palette p, int sd, float z, Material head, Color lightColor)
        {
            float x = sd * 5.3f;
            b.Box(p.Metal, new Vector3(x, 2.7f, z), new Vector3(0.16f, 5.4f, 0.16f));
            b.Box(p.Metal, new Vector3(x - sd * 0.85f, 5.3f, z), new Vector3(1.7f, 0.12f, 0.14f));
            b.Box(head, new Vector3(x - sd * 1.55f, 5.2f, z), new Vector3(0.7f, 0.07f, 0.28f));
            AddPointLight(parent, new Vector3(x - sd * 1.55f, 4.8f, z), lightColor, 28f, 16f);
        }

        static void BuildOverpass(MeshBatch b, Transform parent, Palette p, float zc)
        {
            foreach (int sd in new[] { -1, 1 })
                b.Box(p.Metal, new Vector3(sd * 7.6f, 4.3f, zc), new Vector3(1f, 8.6f, 1.4f));
            b.Box(p.Metal, new Vector3(0f, 9.2f, zc), new Vector3(17f, 1.3f, 3.2f));
            b.Box(p.NeonPurple, new Vector3(0f, 8.52f, zc - 1.45f), new Vector3(16.4f, 0.06f, 0.08f));
            b.Box(p.NeonCyan, new Vector3(0f, 8.52f, zc + 1.45f), new Vector3(16.4f, 0.06f, 0.08f));
            b.Box(p.Metal, new Vector3(0f, 11.4f, zc + 0.4f), new Vector3(7f, 3f, 0.25f));
            b.Box(p.Billboard, new Vector3(0f, 11.4f, zc + 0.25f), new Vector3(6.4f, 2.5f, 0.06f));
            AddPointLight(parent, new Vector3(0f, 7.6f, zc), Palette.Purple, 24f, 12f);
        }

        static Light AddPointLight(Transform parent, Vector3 localPos, Color c, float intensity, float range)
        {
            var go = new GameObject("PointLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // =====================================================================
        // Scene
        // =====================================================================

        static void BuildScene(Palette pal, TrackChunk start, TrackChunk[] variants, GameplayPrefabs gameplay)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RunnerProjectSetup.ApplyNightLighting();

            // Moonlight (cool, low) – the neon does the real lighting
            var moonGo = new GameObject("Moonlight");
            moonGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.62f, 1f);
            moon.intensity = 0.7f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.8f;
            RenderSettings.sun = moon;

            var volGo = new GameObject("PostFX Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = RunnerProjectSetup.EnsureVolumeProfile();

            var player = BuildPlayer(pal);

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 4.7f, -7.4f);
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 260f;
            cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = RunnerProjectSetup.FogColor;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.None; // MSAA 4x from the pipeline asset keeps thin neon lines clean
            camData.renderShadows = true;
            AddHorizonCurtain(camGo.transform, cam.farClipPlane);
            var follow = camGo.AddComponent<CameraFollow>();
            follow.target = player.transform;

            // Game systems
            var game = new GameObject("Game");
            game.AddComponent<GameManager>();
            var input = game.AddComponent<InputReader>();
            var spawner = game.AddComponent<ChunkSpawner>();
            spawner.player = player.transform;
            spawner.startChunkPrefab = start;
            spawner.chunkPrefabs = variants;
            spawner.startChunkCount = 2;
            spawner.menuTrackBehind = 170f; // the menu camera looks back down the street
            var origin = game.AddComponent<FloatingOrigin>();
            origin.player = player.transform;
            origin.spawner = spawner;
            var dbg = game.AddComponent<DebugOverlay>();
            dbg.player = player;
            dbg.spawner = spawner;

            WireGameplay(game, player, spawner, follow, gameplay);
            WireUI(game, player, pal);
            WireWorlds(game, spawner, moon, cam);

            player.input = input;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, GameScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(GameScenePath, true) };
        }

        /// <summary>
        /// Fog never covers the skybox, so the HDRI's lit buildings would show at the end of the street.
        /// A huge fog-coloured quad near the far plane, parented to the camera, is fully fogged out and
        /// blends the vanishing point into the fog; the sky still shows above the rooftops.
        /// </summary>
        static void AddHorizonCurtain(Transform cam, float far)
        {
            var mat = Unlit("N_HorizonCurtain", RunnerProjectSetup.FogColor, 1f);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "HorizonCurtain";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(cam, false);
            quad.transform.localPosition = new Vector3(0f, 8f, far - 20f);
            quad.transform.localScale = new Vector3(Mathf.Max(900f, far * 2.6f), Mathf.Max(600f, far * 1.7f), 1f);
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static PlayerController BuildPlayer(Palette pal)
        {
            var go = new GameObject("Player");
            var pc = go.AddComponent<PlayerController>(); // also adds Rigidbody + CapsuleCollider
            pc.laneWidth = LaneWidth;
            var cap = go.GetComponent<CapsuleCollider>();
            cap.isTrigger = true;
            cap.height = pc.standHeight;
            cap.radius = pc.colliderRadius;
            cap.center = new Vector3(0f, pc.standHeight * 0.5f, 0f);
            var rb = go.GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            // The runner's look is a skin prefab spawned under Visual at runtime (PlayerAppearance, see WireUI).
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            pc.visual = visual;

            return pc;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return g;
        }
    }
}
