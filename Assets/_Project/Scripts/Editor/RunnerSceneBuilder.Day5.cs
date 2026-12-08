using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>
    /// Day 5: a second world (SKYWAY: a glossy skybridge high above Tokyo, built from the Quaternius
    /// Cyberpunk Game Kit props, CC0) that alternates with the neon city mid-run, world gates, the
    /// atmosphere blend between them, and the playable runners (three CraftPix pixel characters,
    /// the Quaternius 3D character, and the original glowing capsule).
    /// </summary>
    public static partial class RunnerSceneBuilder
    {
        const string KitDir = Root + "/ThirdParty/Quaternius/CyberpunkGameKit";
        const string PixelDir = Root + "/ThirdParty/Characters/CyberpunkPixel";
        const string AnimDir = Root + "/Generated/Animation";

        /// <summary>Kit props are modelled for a 1.4 m character; ours is 1.8 m.</summary>
        const float KitScale = 1.3f;
        /// <summary>Metres per pixel-art pixel: the 34 px tall CraftPix runners come out ~1.84 m.</summary>
        const float PixelsPerMetre = 18.5f;

        // World names shown as "WELCOME TO ..." when the run crosses into them.
        public const string HomeName = "TOKYO";
        public const string SkywayName = "OSAKA";
        public const string NightName = "NIGHT EDGE";

        sealed class WorldBuild
        {
            public TrackChunk cityGate, skyGate;
            public TrackChunk[] sky;
        }

        static WorldBuild worldBuild;

        // =====================================================================
        // Kit props: FBX meshes merged into the chunk batches with our own materials
        // =====================================================================

        sealed class KitPart { public Mesh mesh; public int sub; public string mat; public Matrix4x4 m; }

        sealed class KitProp
        {
            public string name;
            public readonly List<KitPart> parts = new List<KitPart>();
            public Bounds bounds;
        }

        static readonly Dictionary<string, KitProp> kitCache = new Dictionary<string, KitProp>();
        static float kitUnit = 1f;

        static bool KitAvailable => AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/Platforms/Platform_4x4_Empty.fbx") != null;

        static void ConfigureKitImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { KitDir + "/Platforms" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
                bool dirty = false;
                if (!mi.isReadable) { mi.isReadable = true; dirty = true; } // CombineMeshes reads the vertices
                if (mi.importAnimation) { mi.importAnimation = false; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }

            if (AssetImporter.GetAtPath($"{KitDir}/Textures/Texture_Sign.png") is TextureImporter ti)
            {
                bool dirty = false;
                if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; dirty = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }

            kitCache.Clear();
            kitUnit = 1f;
            var probe = Kit("Platform_4x4_Empty");
            float measured = probe == null ? 0f : Mathf.Max(probe.bounds.size.x, probe.bounds.size.z);
            if (measured > 0.01f) kitUnit = 3.88f / measured;
            if (Mathf.Abs(kitUnit - 1f) > 0.05f) Debug.Log($"[Runner] Kit FBX unit corrected x{kitUnit:0.###}");
            kitCache.Clear();
        }

        /// <summary>Debug read-out of one kit prop (automation "kit" command).</summary>
        public static string KitInfo(string name)
        {
            if (kitCache.Count == 0) ConfigureKitImports();
            var k = Kit(name);
            if (k == null) return name + ": missing";
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/Platforms/{name}.fbx");
            var sb = new System.Text.StringBuilder();
            sb.Append($"{name}: unit={kitUnit:0.###} bounds c={k.bounds.center} s={k.bounds.size} parts={k.parts.Count} mats=[{string.Join(",", k.parts.Select(p => p.mat))}]");
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                sb.Append($"\n    {t.name} lp={t.localPosition} lr={t.localEulerAngles} ls={t.localScale}");
            return sb.ToString();
        }

        static KitProp Kit(string name)
        {
            if (kitCache.TryGetValue(name, out var k)) return k;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/Platforms/{name}.fbx");
            if (!go)
            {
                Debug.LogWarning($"[Runner] Kit prop '{name}' not found.");
                kitCache[name] = null;
                return null;
            }

            k = new KitProp { name = name };
            // The FBX root carries the Blender axis turn (-90 X) and x100 scale: keep both, drop only its position.
            var toRoot = Matrix4x4.Scale(Vector3.one * kitUnit) * Matrix4x4.Translate(-go.transform.position);
            bool first = true;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (!mesh) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                var mats = mr ? mr.sharedMaterials : new Material[0];
                var m = toRoot * mf.transform.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                    k.parts.Add(new KitPart { mesh = mesh, sub = s, mat = mat ? mat.name : "", m = m });
                }
                var b = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var w = m.MultiplyPoint3x4(corner);
                    if (first) { k.bounds = new Bounds(w, Vector3.zero); first = false; }
                    else k.bounds.Encapsulate(w);
                }
            }
            kitCache[name] = k;
            return k;
        }

        /// <summary>The kit's flat colours swapped for glossy PBR metal and real emissive neon (no cartoon look).</summary>
        sealed class KitPalette
        {
            public readonly Material Grey, LightGrey, DarkGrey, Black, MetalLight, Orange, Screen, Light, Signs, Deck;
            public readonly Material LaneNeon, EdgeA, EdgeB, Concrete;

            public KitPalette(Palette p)
            {
                Grey = Lit("K_Grey", new Color(0.22f, 0.225f, 0.245f), 0.55f, 0.45f);
                LightGrey = Lit("K_LightGrey", new Color(0.42f, 0.43f, 0.46f), 0.5f, 0.35f);
                DarkGrey = Lit("K_DarkGrey", new Color(0.1f, 0.1f, 0.11f), 0.55f, 0.45f);
                Black = Lit("K_Black", new Color(0.02f, 0.02f, 0.025f), 0.65f, 0.3f);
                MetalLight = Lit("K_MetalLight", new Color(0.55f, 0.57f, 0.6f), 0.72f, 0.95f);
                Orange = Lit("K_Orange", new Color(0.62f, 0.23f, 0.05f), 0.55f, 0.2f);
                Deck = Lit("K_DeckMetal", new Color(0.09f, 0.095f, 0.11f), 0.78f, 0.85f);
                Screen = Unlit("K_Screen", new Color(0.25f, 0.9f, 1f), 1.4f);
                Light = Unlit("K_Light", new Color(1f, 0.72f, 0.42f), 2.2f);
                LaneNeon = Unlit("N_SkyLane", Palette.Cyan, 1.1f);
                EdgeA = Unlit("N_SkyEdgeA", Palette.Magenta, 1.5f);
                EdgeB = Unlit("N_SkyEdgeB", Palette.Amber, 1.4f);
                Concrete = p.Sidewalk;

                Signs = Lit("K_Signs", new Color(0.35f, 0.35f, 0.35f), 0.45f);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{KitDir}/Textures/Texture_Sign.png");
                if (tex)
                {
                    Signs.SetTexture("_BaseMap", tex);
                    Signs.SetTexture("_EmissionMap", tex);
                    Signs.SetColor("_EmissionColor", new Color(2.2f, 2.2f, 2.2f));
                    Signs.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                    Signs.EnableKeyword("_EMISSION");
                    EditorUtility.SetDirty(Signs);
                }
            }

            public Material Map(string kitMaterial, bool deck)
            {
                string n = kitMaterial ?? "";
                int dot = n.IndexOf('.');
                if (dot > 0) n = n.Substring(0, dot);
                n = n.Replace(" (Instance)", "");
                switch (n)
                {
                    case "Grey": return deck ? Deck : Grey;
                    case "LightGrey": return deck ? Deck : LightGrey;
                    case "DarkGrey": return DarkGrey;
                    case "Black": return Black;
                    case "MetalLight": return MetalLight;
                    case "Orange": return Orange;
                    case "Screen": return Screen;
                    case "Light": return Light;
                    case "Texture_Signs":
                    case "Texture_Transparent": return Signs;
                    default: return Grey;
                }
            }
        }

        static void Prop(MeshBatch b, KitPalette kp, string name, Vector3 pos, float yaw = 0f, float scale = KitScale, bool deck = false)
            => Prop(b, kp, name, pos, yaw, Vector3.one * scale, deck);

        static void Prop(MeshBatch b, KitPalette kp, string name, Vector3 pos, float yaw, Vector3 scale, bool deck = false)
        {
            var k = Kit(name);
            if (k == null) return;
            var place = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), scale);
            foreach (var part in k.parts) b.Add(kp.Map(part.mat, deck), part.mesh, part.sub, place * part.m);
        }

        /// <summary>Stands a prop on a surface at height <paramref name="groundY"/> (uses its bounds, whatever its pivot).</summary>
        static void PropOn(MeshBatch b, KitPalette kp, string name, float x, float groundY, float z, float yaw, float scale)
        {
            var k = Kit(name);
            if (k == null) return;
            Prop(b, kp, name, new Vector3(x, groundY - k.bounds.min.y * scale, z), yaw, scale);
        }

        /// <summary>Two signs back to back: one textured face always looks at the camera, never mirrored.</summary>
        /// <remarks>The kit sign's lit face is its +Z side at z = 0: each copy steps out by one plate thickness,
        /// otherwise the two faces meet inside the pair and neither shows.</remarks>
        static void SignPair(MeshBatch b, KitPalette kp, string name, Vector3 pos, float scale, float yaw = 0f)
        {
            foreach (float y in new[] { yaw, yaw + 180f })
                Prop(b, kp, name, pos + Quaternion.Euler(0f, y, 0f) * Vector3.forward * (0.065f * scale), y, scale);
        }

        // =====================================================================
        // Worlds
        // =====================================================================

        static WorldBuild BuildWorlds(Palette p)
        {
            var wb = new WorldBuild
            {
                cityGate = BuildChunk(p, new ChunkStyle("CityGate", 606) { signChance = 0.9f, gate = true }),
            };
            if (!KitAvailable)
            {
                Debug.LogWarning("[Runner] Quaternius Cyberpunk Game Kit not found: the run stays in the neon city.");
                return wb;
            }
            ConfigureKitImports();
            var kp = new KitPalette(p);
            wb.skyGate = BuildSkyChunk(p, kp, new SkyStyle("SkyGate", 707) { gate = true, billboards = true });
            wb.sky = new[]
            {
                BuildSkyChunk(p, kp, new SkyStyle("SkyDeck", 717)),
                BuildSkyChunk(p, kp, new SkyStyle("SkyGantry", 727) { gantry = true }),
                BuildSkyChunk(p, kp, new SkyStyle("SkyBillboards", 737) { billboards = true }),
                BuildSkyChunk(p, kp, new SkyStyle("SkyOpen", 747) { open = true, fences = true }),
            };
            return wb;
        }

        static void WireWorlds(GameObject game, ChunkSpawner spawner, Light moon, Camera cam)
        {
            var wb = worldBuild;
            spawner.baseWorldName = HomeName;
            spawner.specialEvery = 1500f;
            spawner.specialLength = new Vector2(500f, 700f);
            spawner.baseWorldEntryChunk = wb != null ? wb.cityGate : null;
            var worlds = new List<WorldSet>();
            if (wb != null && wb.sky != null)
                worlds.Add(new WorldSet { name = SkywayName, entryChunk = wb.skyGate, chunks = wb.sky });
            // NIGHT EDGE: the city streets in a blackout. Only the buildings' lights and the obstacles glow.
            worlds.Add(new WorldSet { name = NightName, entryChunk = wb != null ? wb.cityGate : null, chunks = spawner.chunkPrefabs });
            spawner.extraWorlds = worlds.ToArray();

            // Overdrive shield (speed boosts): a gold bubble.
            var pu = game.GetComponent<PowerUpController>();
            if (pu && spawner.player)
            {
                var gold = Additive("M_OverdriveBubble", "Universal Render Pipeline/Unlit", new Color(1f, 0.7f, 0.15f, 0.16f));
                var od = Primitive(PrimitiveType.Sphere, "OverdriveBubble", spawner.player, new Vector3(0f, 0.95f, 0f), new Vector3(2.3f, 2.6f, 2.3f), gold);
                od.SetActive(false);
                pu.overdriveVisual = od;
            }

            var atmo = game.AddComponent<WorldAtmosphere>();
            atmo.spawner = spawner;
            atmo.moon = moon;
            var curtain = cam.transform.Find("HorizonCurtain");
            atmo.horizonCurtain = curtain ? curtain.GetComponent<Renderer>() : null;
            atmo.themes = new[]
            {
                new WorldTheme
                {
                    name = SkywayName,
                    // Warm smog lit from the city below: magenta-amber haze, see further across the drop.
                    fogColor = new Color(0.12f, 0.05f, 0.085f),
                    fogDensity = 0.0075f,
                    skyAmbient = new Color(0.38f, 0.24f, 0.40f),
                    equatorAmbient = new Color(0.26f, 0.14f, 0.19f),
                    groundAmbient = new Color(0.07f, 0.03f, 0.035f),
                    reflectionIntensity = 0.62f,
                    moonColor = new Color(1f, 0.62f, 0.55f),
                    moonIntensity = 0.85f,
                    colorFilter = new Color(1f, 0.94f, 0.9f),
                    temperature = 12f,
                    saturation = 8f,
                    postExposure = 0.05f,
                },
                new WorldTheme
                {
                    name = NightName,
                    // Blackout: no ambient, no moon, no reflections, sky and street lamps off, black fog.
                    // What is left: the windows and neon of the buildings, the coins and the glowing obstacles.
                    fogColor = new Color(0.004f, 0.003f, 0.008f),
                    fogDensity = 0.009f,
                    skyAmbient = Color.black,
                    equatorAmbient = Color.black,
                    groundAmbient = Color.black,
                    reflectionIntensity = 0.03f,
                    moonColor = new Color(0.55f, 0.62f, 1f),
                    moonIntensity = 0f,
                    pointLightScale = 0.05f,
                    buildingGlow = 3f,
                    skyExposure = 0f,
                    colorFilter = Color.white,
                    temperature = -6f,
                    saturation = 25f,
                    postExposure = 0.25f,
                    obstacleGlow = true,
                },
            };

            var audio = game.GetComponent<AudioManager>();
            if (audio) audio.worldEnter = Clip($"{SfxRoot}/SciFiSounds/forceField_000.ogg");

            BuildHologram(spawner.player);
        }

        /// <summary>The giant street hologram: the PUNK pixel character, ~21 m tall, at the end of the street.</summary>
        static void BuildHologram(Transform player)
        {
            var c = PixelChars.FirstOrDefault(pc => pc.prefix == "Punk");
            var idleTex = c != null ? PixelTexture(c, "idle") : null;
            var shader = Shader.Find("Runner/Hologram");
            if (!idleTex || !shader || !player)
            {
                Debug.LogWarning("[Runner] Hologram skipped (sprite or shader missing).");
                return;
            }
            var mat = LoadOrCreate("M_Hologram", "Runner/Hologram");
            mat.SetTexture("_BaseMap", idleTex);
            mat.SetColor("_Color", new Color(0.35f, 0.95f, 1.6f, 1f));
            mat.SetFloat("_Intensity", 2f);
            mat.SetFloat("_TintMix", 0.5f);
            EditorUtility.SetDirty(mat);

            const float frameM = 44f; // 48 px frame -> the 34 px figure stands ~31 m tall
            var root = new GameObject("Hologram");
            var holo = root.AddComponent<Hologram>();
            var card = Primitive(PrimitiveType.Quad, "Card", root.transform,
                new Vector3((idleTex.height * 0.5f - c.centerPx) / idleTex.height * frameM, frameM * 0.5f, 0f),
                new Vector3(frameM, frameM, 1f), mat);
            var r = card.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            holo.card = r;
            holo.player = player;
            holo.idle = Strip(c, "idle", 4f, true);
            holo.flourish = Strip(c, "attack3", 8f, false);
            // Her lines (your clips, cut by the builder notes in UserMusic/README.txt): optional.
            holo.appearVoice = OptionalClip($"{UserMusicRoot}/Hologram/holo_appear.ogg");
            holo.vanishVoice = OptionalClip($"{UserMusicRoot}/Hologram/holo_vanish.ogg");
            holo.runVoice = OptionalClip($"{UserMusicRoot}/Hologram/holo_run.ogg");
            root.transform.position = new Vector3(0f, holo.menuFeetHeight, -holo.menuDistanceBehind);
        }

        // =====================================================================
        // SKYWAY chunks
        // =====================================================================

        sealed class SkyStyle
        {
            public readonly string name;
            public readonly int seed;
            public bool gantry, billboards, open, fences, gate;
            public SkyStyle(string name, int seed) { this.name = name; this.seed = seed; }
        }

        static readonly string[] RoofProps = { "AC", "AC_Side", "AC_Stacked", "Antenna_1", "Antenna_2", "Computer", "Computer_Large", "Light_Square", "TV_3", "Pipe_1", "Pipe_Corner" };
        static readonly string[] HangingSigns = { "Sign_1", "Sign_2", "Sign_3" };
        static readonly string[] CornerSigns = { "Sign_Corner_1", "Sign_Corner_2", "Sign_Corner_3", "Sign_Corner_Small1", "Sign_Corner_Small2" };

        static TrackChunk BuildSkyChunk(Palette p, KitPalette kp, SkyStyle s)
        {
            var rng = new System.Random(s.seed);
            float L = ChunkLength;
            var root = new GameObject("Chunk_" + s.name);
            var chunk = root.AddComponent<TrackChunk>();
            chunk.length = L;
            chunk.calm = s.gate;
            var b = new MeshBatch();

            BuildSkyDeck(b, p, kp, rng, s);
            foreach (int sd in new[] { -1, 1 })
            {
                if (!s.open || sd > 0) BuildSkyRoofs(b, p, kp, rng, sd, s);
                BuildDeepCity(b, p, kp, rng, sd);
            }

            // Street lights on the deck edges with coloured pools on the glossy metal.
            AddSkyLamp(b, root.transform, kp, -1, 7.5f, Palette.Cyan);
            AddSkyLamp(b, root.transform, kp, +1, 22.5f, Palette.Amber);

            if (s.gantry) BuildGantry(b, root.transform, p, kp, rng, R(rng, 9f, 21f));
            if (s.gate)
            {
                BuildGateArch(b, root.transform, p, 6f);
                BuildGateArch(b, root.transform, p, 20f, 0.85f);
                foreach (int sd in new[] { -1, 1 })
                    SignPair(b, kp, HangingSigns[rng.Next(HangingSigns.Length)], new Vector3(sd * 2.4f, 8.2f, 6f), 2.4f);
            }

            b.Build(root.transform, "Chunk_" + s.name);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ChunkDir}/Chunk_{s.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<TrackChunk>();
        }

        static void BuildSkyDeck(MeshBatch b, Palette p, KitPalette kp, System.Random rng, SkyStyle s)
        {
            float L = ChunkLength;

            // Deck surface: 2 x 7 kit floor plates, glossy dark metal, top exactly at y = 0.
            var tile = Kit("Platform_4x4_Empty");
            if (tile != null)
            {
                const int rows = 7;
                var sz = new Vector3(4.65f / tile.bounds.size.x, 1.2f, (L / rows) / tile.bounds.size.z);
                foreach (int col in new[] { -1, 1 })
                    for (int i = 0; i < rows; i++)
                    {
                        var pos = new Vector3(col * 2.325f - tile.bounds.center.x * sz.x,
                                              -tile.bounds.max.y * sz.y,
                                              (i + 0.5f) * L / rows - tile.bounds.center.z * sz.z);
                        Prop(b, kp, "Platform_4x4_Empty", pos, 0f, sz, deck: true);
                    }
            }
            else b.Box(kp.Deck, new Vector3(0f, -0.15f, L * 0.5f), new Vector3(9.3f, 0.3f, L));

            // Structure: slab, two girders, cross beams, one pair of pylons into the haze.
            b.Box(p.Metal, new Vector3(0f, -0.6f, L * 0.5f), new Vector3(9.4f, 0.8f, L));
            foreach (int sd in new[] { -1, 1 })
            {
                b.Box(p.Metal, new Vector3(sd * 3.6f, -1.7f, L * 0.5f), new Vector3(0.5f, 1.6f, L));
                b.Box(sd < 0 ? kp.EdgeA : kp.EdgeB, new Vector3(sd * 4.66f, 0.05f, L * 0.5f), new Vector3(0.06f, 0.06f, L));
                b.Box(sd < 0 ? kp.EdgeA : kp.EdgeB, new Vector3(sd * 4.72f, -0.95f, L * 0.5f), new Vector3(0.05f, 0.05f, L));
                b.Box(p.Metal, new Vector3(sd * 3.6f, -42f, 15f), new Vector3(1.1f, 80f, 1.1f));
                b.Box(p.NeonRed, new Vector3(sd * 3.6f, -3.2f, 15f), new Vector3(1.18f, 0.08f, 1.18f));
            }
            for (int k = 0; k < 4; k++)
                b.Box(p.Metal, new Vector3(0f, -1.35f, 3.75f + 7.5f * k), new Vector3(7.6f, 0.35f, 0.35f));

            // Neon lane dividers.
            for (int k = 0; k < 5; k++)
            {
                float zc = 3f + 6f * k;
                b.Box(kp.LaneNeon, new Vector3(-LaneWidth * 0.5f, 0.008f, zc), new Vector3(0.09f, 0.016f, 3f));
                b.Box(kp.LaneNeon, new Vector3(LaneWidth * 0.5f, 0.008f, zc), new Vector3(0.09f, 0.016f, 3f));
            }

            // Edge rails (kit rail runs along X: turn it to run along the deck).
            var rail = Kit("Rail_Long");
            if (rail != null)
            {
                float len = rail.bounds.size.x * KitScale;
                int n = Mathf.Max(1, Mathf.RoundToInt(L / len));
                float sx = L / n / rail.bounds.size.x;
                foreach (int sd in new[] { -1, 1 })
                    for (int i = 0; i < n; i++)
                        Prop(b, kp, "Rail_Long", new Vector3(sd * 4.8f, 0f, (i + 0.5f) * L / n), 90f, new Vector3(sx, KitScale * 1.6f, KitScale));
            }

            // Fence runs.
            if (s.fences && Kit("Fence") != null)
            {
                var f = Kit("Fence");
                float seg = f.bounds.size.x * 1.45f;
                foreach (int sd in new[] { -1, 1 })
                {
                    float z = R(rng, 0.5f, 6f);
                    float end = Mathf.Min(L - 0.5f, z + R(rng, 10f, 22f));
                    for (; z + seg <= end; z += seg)
                        Prop(b, kp, "Fence", new Vector3(sd * 4.95f, -f.bounds.min.y * 1.45f, z + seg * 0.5f), 90f, 1.45f);
                }
            }
        }

        /// <summary>Rooftops just below the deck on one side: lit facades dropping into the haze, kit clutter on top.</summary>
        static void BuildSkyRoofs(MeshBatch b, Palette p, KitPalette kp, System.Random rng, int sd, SkyStyle s)
        {
            float L = ChunkLength;
            float z = 0f;
            while (z < L - 0.5f)
            {
                float w = R(rng, 6f, 11f);
                if (L - (z + w) < 2.5f) w = L - z;
                if (rng.NextDouble() < 0.18 && w < L - z)
                {
                    z += R(rng, 2f, 5f);
                    continue;
                }

                float top = -R(rng, 0.8f, 5.5f);
                float inner = R(rng, 6.4f, 8.5f);
                float depth = R(rng, 9f, 15f);
                float cx = sd * (inner + depth * 0.5f);
                float cz = z + w * 0.5f;
                const float bottom = -110f;

                b.Box(p.Buildings[rng.Next(p.Buildings.Length)], new Vector3(cx, (top + bottom) * 0.5f, cz), new Vector3(depth, top - bottom, w - 0.3f));
                b.Box(kp.Concrete, new Vector3(cx, top + 0.12f, cz), new Vector3(depth + 0.2f, 0.24f, w - 0.1f));
                b.Box(p.Curb, new Vector3(sd * (inner + 0.1f), top + 0.45f, cz), new Vector3(0.25f, 0.5f, w - 0.1f)); // parapet
                b.Box(p.Neons[rng.Next(p.Neons.Length)], new Vector3(sd * (inner - 0.02f), top - 0.25f, cz), new Vector3(0.06f, 0.1f, w - 0.6f));
                if (rng.NextDouble() < 0.5) // vertical neon tube down the facade corner
                    b.Box(p.Neons[rng.Next(p.Neons.Length)], new Vector3(sd * (inner - 0.02f), top - 9f, z + 0.4f), new Vector3(0.08f, 16f, 0.08f));

                float roofY = top + 0.24f;
                int props = 2 + rng.Next(3);
                for (int i = 0; i < props; i++)
                {
                    string name = RoofProps[rng.Next(RoofProps.Length)];
                    float px = sd * (inner + R(rng, 1.2f, depth - 1.5f));
                    float pz = z + R(rng, 1f, Mathf.Max(1.1f, w - 1f));
                    PropOn(b, kp, name, px, roofY, pz, rng.Next(4) * 90f, KitScale * R(rng, 1.1f, 1.6f));
                }

                // Vertical Japanese sign on a pole at the roof edge, readable from the deck.
                if (s.billboards || rng.NextDouble() < 0.45)
                {
                    float sz = z + R(rng, 1f, Mathf.Max(1.1f, w - 1f));
                    float sx = sd * (inner + 0.6f);
                    b.Box(p.Metal, new Vector3(sx, roofY + 2f, sz), new Vector3(0.18f, 4f, 0.18f));
                    SignPair(b, kp, "Sign_4", new Vector3(sx, roofY + 5.2f, sz), 3.2f);
                }
                if (s.billboards && rng.NextDouble() < 0.7)
                {
                    float sz = z + R(rng, 1.5f, Mathf.Max(1.6f, w - 1.5f));
                    PropOn(b, kp, CornerSigns[rng.Next(CornerSigns.Length)], sd * (inner + 1.2f), roofY + 1.6f, sz, sd < 0 ? 0f : 180f, 3.4f);
                    b.Box(p.Metal, new Vector3(sd * (inner + 1.2f), roofY + 0.8f, sz), new Vector3(0.25f, 1.6f, 0.25f));
                }

                z += w;
            }
        }

        /// <summary>The city far below and towers across the gap: depth and parallax for the bridge.</summary>
        static void BuildDeepCity(MeshBatch b, Palette p, KitPalette kp, System.Random rng, int sd)
        {
            float L = ChunkLength;
            const float bottom = -160f;

            // Mid layer: roofs 10-35 m below the deck.
            float z = 0f;
            while (z < L - 0.5f)
            {
                float w = Mathf.Min(R(rng, 7f, 13f), L - z);
                if (L - (z + w) < 3f) w = L - z;
                float top = -R(rng, 10f, 35f);
                float x = sd * R(rng, 22f, 30f);
                b.Box(p.Buildings[rng.Next(p.Buildings.Length)], new Vector3(x, (top + bottom) * 0.5f, z + w * 0.5f), new Vector3(10f, top - bottom, w - 0.6f));
                if (rng.NextDouble() < 0.5)
                    b.Box(p.Neons[rng.Next(p.Neons.Length)], new Vector3(x - sd * 5.02f, top - 0.4f, z + w * 0.5f), new Vector3(0.06f, 0.12f, w - 1.2f));
                // Rooftop billboard on legs, facing the bridge.
                if (rng.NextDouble() < 0.45)
                {
                    float bx = x - sd * 2.5f, bz = z + w * 0.5f, bs = R(rng, 5f, 6.5f);
                    b.Box(p.Metal, new Vector3(bx, top + 1.6f, bz - 2f), new Vector3(0.3f, 3.2f, 0.3f));
                    b.Box(p.Metal, new Vector3(bx, top + 1.6f, bz + 2f), new Vector3(0.3f, 3.2f, 0.3f));
                    var sign = HangingSigns[rng.Next(HangingSigns.Length)];
                    SignPair(b, kp, sign, new Vector3(bx, top + 3.2f + 0.23f * bs, bz), bs, 90f);
                }
                z += w;
            }

            // Far towers: some rise well above the bridge.
            z = 0f;
            while (z < L - 0.5f)
            {
                float w = Mathf.Min(R(rng, 9f, 16f), L - z);
                if (L - (z + w) < 3f) w = L - z;
                float top = R(rng, -15f, 70f);
                float x = sd * R(rng, 40f, 52f);
                b.Box(rng.NextDouble() < 0.5 ? p.BuildingD : p.BuildingA, new Vector3(x, (top + bottom) * 0.5f, z + w * 0.5f), new Vector3(12f, top - bottom, w - 0.6f));
                if (top > 10f && rng.NextDouble() < 0.5)
                    b.Box(p.NeonRed, new Vector3(x, top + 0.25f, z + w * 0.5f), new Vector3(0.4f, 0.5f, 0.4f));
                // Giant vertical Japanese sign on the tower face across the gap.
                if (top > 18f && rng.NextDouble() < 0.6)
                {
                    float ss = R(rng, 7f, 10f);
                    float sy = R(rng, 4f + 0.64f * ss, top - 0.64f * ss - 1f);
                    var pos = new Vector3(x - sd * 6.2f, sy, z + w * 0.5f);
                    SignPair(b, kp, "Sign_4", pos, ss, 90f);
                }
                z += w;
            }
        }

        static void AddSkyLamp(MeshBatch b, Transform parent, KitPalette kp, int sd, float z, Color c)
        {
            const float s = KitScale * 1.6f;
            // Light_Street_1's arm points along +Z: turn it to reach over the deck.
            PropOn(b, kp, "Light_Street_1", sd * 5.15f, 0f, z, sd < 0 ? 90f : -90f, s);
            AddPointLight(parent, new Vector3(sd * 4.0f, 5.2f, z), c, 26f, 15f);
        }

        static void BuildGantry(MeshBatch b, Transform parent, Palette p, KitPalette kp, System.Random rng, float z)
        {
            foreach (int sd in new[] { -1, 1 })
                b.Box(p.Metal, new Vector3(sd * 5.4f, 3.9f, z), new Vector3(0.35f, 7.8f, 0.35f));
            b.Box(p.Metal, new Vector3(0f, 7.7f, z), new Vector3(11.2f, 0.45f, 0.5f));
            b.Box(p.NeonCyan, new Vector3(0f, 7.43f, z), new Vector3(10.6f, 0.05f, 0.08f));

            int n = 1 + rng.Next(2);
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? R(rng, -1.5f, 1.5f) : (i == 0 ? -2.6f : 2.6f);
                SignPair(b, kp, HangingSigns[rng.Next(HangingSigns.Length)], new Vector3(x, 6.45f, z), 2.6f);
            }
            for (int i = 0; i < 3; i++)
                Prop(b, kp, rng.NextDouble() < 0.5 ? "Cable_Small" : "Cable_Long", new Vector3(R(rng, -4.8f, 4.8f), 7.5f, z + R(rng, -0.15f, 0.15f)), R(rng, 0f, 360f), KitScale * 0.9f);
            AddPointLight(parent, new Vector3(0f, 6.6f, z - 1f), Palette.Cyan, 20f, 11f);
        }

        /// <summary>Neon gate across the track: marks the start of a world (used by both worlds).</summary>
        static void BuildGateArch(MeshBatch b, Transform parent, Palette p, float z, float scale = 1f)
        {
            float hw = 5.7f * scale, h = 10f * scale;
            foreach (int sd in new[] { -1, 1 })
            {
                b.Box(p.Metal, new Vector3(sd * hw, h * 0.5f, z), new Vector3(1.2f, h, 1.6f));
                b.Box(p.NeonMagenta, new Vector3(sd * (hw - 0.62f), h * 0.48f, z - 0.62f), new Vector3(0.06f, h * 0.94f, 0.06f));
                b.Box(p.NeonCyan, new Vector3(sd * (hw - 0.62f), h * 0.48f, z + 0.62f), new Vector3(0.06f, h * 0.94f, 0.06f));
            }
            b.Box(p.Metal, new Vector3(0f, h + 0.6f, z), new Vector3(hw * 2f + 1.2f, 1.2f, 1.6f));
            b.Box(p.NeonAmber, new Vector3(0f, h - 0.03f, z - 0.62f), new Vector3(hw * 2f - 1.3f, 0.06f, 0.06f));
            b.Box(p.NeonPurple, new Vector3(0f, h - 0.03f, z + 0.62f), new Vector3(hw * 2f - 1.3f, 0.06f, 0.06f));
            b.Box(p.Billboard, new Vector3(0f, h + 0.6f, z - 0.82f), new Vector3(hw * 1.5f, 0.7f, 0.04f));
            AddPointLight(parent, new Vector3(-hw + 1f, h * 0.55f, z - 1.2f), Palette.Magenta, 26f, 13f);
            AddPointLight(parent, new Vector3(hw - 1f, h * 0.55f, z - 1.2f), Palette.Cyan, 26f, 13f);
        }

        // =====================================================================
        // Runners: pixel characters, the 3D kit character, the original capsule
        // =====================================================================

        // ------------------------------------------------------------------ night glow on obstacles

        /// <summary>Adds a hidden neon outline (12 glowing edges round the obstacle's bounds) for NIGHT EDGE.</summary>
        static void AddNightGlow(GameObject root)
        {
            var rends = root.GetComponentsInChildren<MeshRenderer>();
            if (rends.Length == 0) return;
            var bnd = rends[0].bounds;
            foreach (var r in rends) bnd.Encapsulate(r.bounds);
            var c = root.transform.InverseTransformPoint(bnd.center);
            var e = bnd.extents + Vector3.one * 0.04f;

            var mat = Unlit("N_NightGlow", new Color(1f, 0.16f, 0.42f), 3.2f);
            var glow = new GameObject("NightGlow");
            glow.transform.SetParent(root.transform, false);
            var b = new MeshBatch();
            const float t = 0.07f;
            foreach (int sy in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    b.Box(mat, c + new Vector3(0f, sy * e.y, sz * e.z), new Vector3(e.x * 2f + t, t, t));
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    b.Box(mat, c + new Vector3(sx * e.x, 0f, sz * e.z), new Vector3(t, e.y * 2f + t, t));
            foreach (int sx in new[] { -1, 1 })
                foreach (int sy in new[] { -1, 1 })
                    b.Box(mat, c + new Vector3(sx * e.x, sy * e.y, 0f), new Vector3(t, t, e.z * 2f + t));
            b.Build(glow.transform, "Glow_" + root.name);
            glow.SetActive(false);
            root.AddComponent<NightGlow>().outline = glow;
        }

        static AudioClip OptionalClip(string path) =>
            AssetImporter.GetAtPath(path) != null ? Clip(path) : null;

        sealed class PixelChar
        {
            public string folder, prefix, label;
            public Color glow;
            public float centerPx;
        }

        static readonly PixelChar[] PixelChars =
        {
            new PixelChar { folder = "1 Biker", prefix = "Biker", label = "YANAGI", glow = new Color(1f, 0.25f, 0.7f), centerPx = 13f },
            new PixelChar { folder = "2 Punk", prefix = "Punk", label = "PUNK", glow = new Color(0.2f, 0.85f, 1f), centerPx = 13f },
            new PixelChar { folder = "3 Cyborg", prefix = "Cyborg", label = "CYBORG", glow = new Color(0.3f, 1f, 0.65f), centerPx = 12f },
        };

        static void BuildRunnerSkins(Palette p, out GameObject[] skins, out string[] names)
        {
            RunnerProjectSetup.EnsureFolder(SkinDir);
            var list = new List<GameObject>();
            var labels = new List<string>();
            foreach (var c in PixelChars)
            {
                var skin = PixelSkin(c);
                if (!skin) continue;
                list.Add(skin);
                labels.Add(c.label);
            }
            var kai = KitCharacterSkin();
            if (kai) { list.Add(kai); labels.Add("KAI A-P"); }
            list.Add(Skin("Skin_NeonCyan", p.PlayerSuit, p.PlayerVisor, Palette.Cyan));
            labels.Add("MOG");
            skins = list.ToArray();
            names = labels.ToArray();
        }

        static Texture2D PixelTexture(PixelChar c, string anim)
        {
            string path = $"{PixelDir}/{c.folder}/{c.prefix}_{anim}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; dirty = true; }
                if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static SpriteStrip Strip(PixelChar c, string anim, float fps, bool loop)
        {
            var tex = PixelTexture(c, anim);
            return new SpriteStrip
            {
                texture = tex,
                frames = tex ? Mathf.Max(1, tex.width / Mathf.Max(1, tex.height)) : 1,
                fps = fps,
                loop = loop,
            };
        }

        static GameObject PixelSkin(PixelChar c)
        {
            var idleTex = PixelTexture(c, "idle");
            if (!idleTex) return null;

            var mat = LoadOrCreate($"M_Pixel_{c.prefix}", "Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", idleTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); // two-sided, so the back face also casts a shadow
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            // Self-lit enough to read against the night city; neon lights still tint it.
            mat.SetTexture("_EmissionMap", idleTex);
            mat.SetColor("_EmissionColor", new Color(0.6f, 0.6f, 0.6f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);

            var root = new GameObject($"Skin_{c.prefix}");
            var skin = root.AddComponent<PixelSpriteSkin>();
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            float frameM = idleTex.height / PixelsPerMetre;
            var card = Primitive(PrimitiveType.Quad, "Card", pivot, new Vector3((idleTex.height * 0.5f - c.centerPx) / PixelsPerMetre, frameM * 0.5f, 0f), new Vector3(frameM, frameM, 1f), mat);
            var r = card.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;

            skin.pivot = pivot;
            skin.card = r;
            skin.idle = Strip(c, "idle", 6f, true);
            skin.run = Strip(c, "run", 12f, true);
            skin.jump = Strip(c, "jump", 6f, false);
            skin.flip = Strip(c, "doublejump", 9f, false);
            skin.death = Strip(c, "death", 10f, false);
            skin.hurt = Strip(c, "hurt", 8f, false);
            skin.cheer = Strip(c, "run_attack", 14f, false);
            skin.flourish = Strip(c, "attack3", 12f, false);

            var lightGo = new GameObject("RimGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.1f, -0.9f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c.glow;
            l.intensity = 2.4f;
            l.range = 4.5f;
            l.shadows = LightShadows.None;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{SkinDir}/Skin_{c.prefix}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ 3D kit character

        const string KaiFbx = KitDir + "/Character/Character.fbx";

        static AnimationClip KaiClip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(KaiFbx))
                if (o is AnimationClip c && !c.name.StartsWith("__preview") &&
                    (c.name == name || c.name.EndsWith("|" + name)))
                    return c;
            return null;
        }

        /// <summary>
        /// Yaw (deg, 0 = +Z) the character runs towards in its Run clip. The clip runs in place, so the
        /// foot on the ground moves backwards; its velocity at the lowest point is the reverse of "forward".
        /// </summary>
        static float KaiRunFacing(GameObject inst, AnimationClip run)
        {
            var all = inst.GetComponentsInChildren<Transform>(true);
            var feet = new[] { "Foot.L", "Foot.R" }.Select(n => all.FirstOrDefault(t => t.name == n)).Where(t => t).ToArray();
            var hips = all.FirstOrDefault(t => t.name == "Hips");
            if (feet.Length == 0 || !run) return 0f;

            const int N = 48;
            var dir = Vector3.zero;
            var pos = new Vector3[feet.Length, N];
            for (int i = 0; i < N; i++)
            {
                run.SampleAnimation(inst, run.length * i / N);
                for (int f = 0; f < feet.Length; f++) pos[f, i] = feet[f].position - (hips ? hips.position : Vector3.zero);
            }
            for (int f = 0; f < feet.Length; f++)
            {
                int low = 0;
                for (int i = 1; i < N; i++) if (pos[f, i].y < pos[f, low].y) low = i;
                var v = pos[f, (low + 2) % N] - pos[f, (low - 2 + N) % N];
                dir -= new Vector3(v.x, 0f, v.z);
            }
            run.SampleAnimation(inst, 0f);
            if (dir.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        /// <summary>Yaw (deg) of the model's facing in the bind pose, from foot to toe bones (0 = +Z).</summary>
        static float KaiForwardYaw(Transform model)
        {
            var all = model.GetComponentsInChildren<Transform>(true);
            Transform Find(string part, string side) => all.FirstOrDefault(t =>
                t.name.ToLowerInvariant().Contains(part) &&
                (t.name.EndsWith("." + side) || t.name.EndsWith("_" + side) || t.name.EndsWith(side.ToUpperInvariant()) || t.name.ToLowerInvariant().Contains(side == "L" ? "left" : "right")));
            var dir = Vector3.zero;
            // Best cue: the IK knee pole targets (PT.L / PT.R) sit straight in front of the knees.
            foreach (var side in new[] { "L", "R" })
            {
                var pt = all.FirstOrDefault(t => t.name == "PT." + side);
                var leg = all.FirstOrDefault(t => t.name == "UpperLeg." + side);
                if (pt && leg) dir += pt.position - leg.position;
            }
            if (dir.sqrMagnitude > 1e-6f) { dir.y = 0f; if (dir.sqrMagnitude > 1e-6f) return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; }
            dir = Vector3.zero;
            foreach (var side in new[] { "L", "R" })
            {
                var foot = Find("foot", side);
                var toe = Find("toe", side);
                if (!toe && foot) toe = all.FirstOrDefault(t => t.name == foot.name + "_end"); // Quaternius: Foot.L -> Foot.L_end
                if (foot && toe) dir += toe.position - foot.position;
            }
            if (dir.sqrMagnitude < 1e-6f)
            {
                Debug.LogWarning("[Runner] KAI: no foot/toe bones found: " + string.Join(",", all.Take(40).Select(t => t.name)));
                return 0f;
            }
            dir.y = 0f;
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        static GameObject KitCharacterSkin()
        {
            if (!(AssetImporter.GetAtPath(KaiFbx) is ModelImporter mi)) return null;

            bool dirty = false;
            if (mi.animationType != ModelImporterAnimationType.Generic) { mi.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (!mi.importAnimation) { mi.importAnimation = true; dirty = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; dirty = true; }
            if (dirty) mi.SaveAndReimport();

            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            bool loopDirty = false;
            foreach (var c in clips)
            {
                bool loop = c.name.EndsWith("Run") || c.name.Contains("Idle");
                if (c.loopTime != loop) { c.loopTime = loop; loopDirty = true; }
            }
            if (loopDirty || mi.clipAnimations.Length == 0)
            {
                mi.clipAnimations = clips;
                mi.SaveAndReimport();
            }

            var run = KaiClip("Run");
            var idle = KaiClip("Idle_Neutral") ?? KaiClip("Idle");
            var roll = KaiClip("Roll");
            var death = KaiClip("Death");
            if (!run || !idle)
            {
                Debug.LogWarning("[Runner] Character.fbx has no Run/Idle clips: 3D runner skipped.");
                return null;
            }

            RunnerProjectSetup.EnsureFolder(AnimDir);
            string ctrlPath = $"{AnimDir}/AC_Kai.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Sliding", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Slide", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("Idle"); sIdle.motion = idle;
            var sRun = sm.AddState("Run"); sRun.motion = run; sRun.speed = 1.15f;
            var sJump = sm.AddState("Jump"); sJump.motion = roll ? roll : run;
            var sSlide = sm.AddState("Slide"); sSlide.motion = roll ? roll : run;
            var sDead = sm.AddState("Dead"); sDead.motion = death ? death : idle;
            if (roll)
            {
                sJump.speed = roll.length / 0.72f;   // a front flip over the whole jump
                sSlide.speed = roll.length / 0.8f;   // a tuck roll under the bar
            }
            sm.defaultState = sIdle;

            var t = sIdle.AddTransition(sRun); t.hasExitTime = false; t.duration = 0.15f;
            t.AddCondition(AnimatorConditionMode.Greater, 0.5f, "Speed");
            t = sRun.AddTransition(sIdle); t.hasExitTime = false; t.duration = 0.2f;
            t.AddCondition(AnimatorConditionMode.Less, 0.5f, "Speed");

            var any = sm.AddAnyStateTransition(sJump); any.hasExitTime = false; any.duration = 0.05f; any.canTransitionToSelf = false;
            any.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
            // A second Down while rolling restarts the roll (the slide timer restarts too), instead of
            // holding the roll's last frame until the longer slide ends.
            any = sm.AddAnyStateTransition(sSlide); any.hasExitTime = false; any.duration = 0.05f; any.canTransitionToSelf = true;
            any.AddCondition(AnimatorConditionMode.If, 0f, "Slide");
            any = sm.AddAnyStateTransition(sDead); any.hasExitTime = false; any.duration = 0.05f; any.canTransitionToSelf = false;
            any.AddCondition(AnimatorConditionMode.If, 0f, "Dead");

            t = sJump.AddTransition(sRun); t.hasExitTime = false; t.duration = 0.1f;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            t = sSlide.AddTransition(sRun); t.hasExitTime = false; t.duration = 0.12f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sliding");
            EditorUtility.SetDirty(ctrl);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(KaiFbx);
            var root = new GameObject("Skin_Kai");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            inst.transform.SetParent(root.transform, false);

            // Face +Z (the run direction): the rig's toes point forward from its feet.
            // Face +Z: measured from the Run clip itself (a planted foot slides backwards under the body).
            float facing = KaiRunFacing(inst, run);
            inst.transform.localRotation = Quaternion.Euler(0f, -facing, 0f) * inst.transform.localRotation;
            Debug.Log($"[Runner] KAI run direction {facing:0} deg -> turned {-facing:0} deg to face the track");

            // Normalise to a 1.8 m runner whatever the FBX unit is.
            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var bnd = rends[0].bounds;
                foreach (var rr in rends) bnd.Encapsulate(rr.bounds);
                if (bnd.size.y > 0.01f) inst.transform.localScale *= 1.8f / bnd.size.y;
            }
            foreach (var rr in rends)
            {
                rr.shadowCastingMode = ShadowCastingMode.On;
                if (rr is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            var anim = inst.GetComponent<Animator>();
            if (!anim) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var lightGo = new GameObject("RimGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.1f, -0.9f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Palette.Cyan;
            l.intensity = 2f;
            l.range = 4f;
            l.shadows = LightShadows.None;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{SkinDir}/Skin_Kai.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
