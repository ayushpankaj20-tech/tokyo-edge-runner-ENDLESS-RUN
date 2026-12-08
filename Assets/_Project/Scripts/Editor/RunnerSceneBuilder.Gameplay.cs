using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>Day 2: obstacle + coin prefabs and gameplay wiring for the Game scene.</summary>
    public static partial class RunnerSceneBuilder
    {
        const string GameplayDir = Root + "/Prefabs/Gameplay";

        sealed class GameplayPrefabs
        {
            public Obstacle low, high, wall, mover;
            public Coin coin;
            public EffectPrefabs effects;
        }

        static GameplayPrefabs BuildGameplayPrefabs(Palette p)
        {
            RunnerProjectSetup.EnsureFolder(GameplayDir);
            var barrier = Lit("M_Barrier", new Color(0.2f, 0.2f, 0.22f), 0.35f);
            if (TexturesAvailable) ApplyPBR(barrier, "Concrete049", 1.5f, new Color(0.6f, 0.6f, 0.62f), 0.6f, 1f);
            var hazard = Unlit("N_Hazard", new Color(1f, 0.55f, 0.05f), 1.5f);
            var coinMat = Unlit("N_Coin", new Color(1f, 0.78f, 0.2f), 1.7f);
            var coinFace = Unlit("N_CoinFace", new Color(0.95f, 0.55f, 0.08f), 1.25f);
            var headlight = Unlit("N_Headlight", new Color(1f, 0.97f, 0.9f), 2.2f);
            var gp = new GameplayPrefabs();

            // --- Low barrier: jump over (collider top 0.84 m; the jump clears 2.1 m) ---
            var low = Prefab("Obstacle_LowBarrier", b =>
            {
                b.Box(barrier, new Vector3(0f, 0.42f, 0f), new Vector3(2.2f, 0.84f, 0.5f));
                b.Box(hazard, new Vector3(0f, 0.865f, 0f), new Vector3(2.2f, 0.05f, 0.52f));
                foreach (float x in new[] { -0.75f, 0f, 0.75f })
                    b.Box(hazard, new Vector3(x, 0.42f, -0.26f), new Vector3(0.3f, 0.4f, 0.02f));
            });
            AddBox(low, new Vector3(0f, 0.42f, 0f), new Vector3(2.0f, 0.84f, 0.4f));
            gp.low = SaveObstacle(low, ObstacleKind.LowBarrier, 0.25f);

            // --- High bar: hanging sign, slide under. Panel 1.15–2.55 m: a jump still hits it (head reaches 3.9 m),
            //     and it stays below the chase camera (3.9 m) so it never hides the track behind it. ---
            var high = Prefab("Obstacle_HighBar", b =>
            {
                foreach (float x in new[] { -1.2f, 1.2f })
                    b.Box(p.Metal, new Vector3(x, 1.35f, 0f), new Vector3(0.12f, 2.7f, 0.12f));
                b.Box(p.Metal, new Vector3(0f, 1.85f, 0f), new Vector3(2.5f, 1.4f, 0.25f));
                b.Box(p.Billboard, new Vector3(0f, 1.9f, -0.135f), new Vector3(2.2f, 1.05f, 0.02f));
                b.Box(p.NeonCyan, new Vector3(0f, 1.19f, -0.14f), new Vector3(2.5f, 0.07f, 0.03f));
                b.Box(p.NeonCyan, new Vector3(0f, 2.52f, -0.14f), new Vector3(2.5f, 0.05f, 0.03f));
            });
            AddBox(high, new Vector3(0f, 1.85f, 0f), new Vector3(2.4f, 1.4f, 0.3f));
            AddBox(high, new Vector3(-1.2f, 1.35f, 0f), new Vector3(0.12f, 2.7f, 0.12f));
            AddBox(high, new Vector3(1.2f, 1.35f, 0f), new Vector3(0.12f, 2.7f, 0.12f));
            gp.high = SaveObstacle(high, ObstacleKind.HighBar, 0.15f);

            // --- Wall: barricade block, change lane ---
            var wall = Prefab("Obstacle_Wall", b =>
            {
                b.Box(barrier, new Vector3(0f, 1.6f, 0f), new Vector3(2.3f, 3.2f, 1.2f));
                float fz = -0.61f;
                b.Box(p.NeonMagenta, new Vector3(0f, 3.17f, fz), new Vector3(2.3f, 0.06f, 0.02f));
                b.Box(p.NeonMagenta, new Vector3(0f, 0.05f, fz), new Vector3(2.3f, 0.06f, 0.02f));
                b.Box(p.NeonMagenta, new Vector3(-1.12f, 1.6f, fz), new Vector3(0.06f, 3.2f, 0.02f));
                b.Box(p.NeonMagenta, new Vector3(1.12f, 1.6f, fz), new Vector3(0.06f, 3.2f, 0.02f));
                b.Box(hazard, new Vector3(0f, 1.3f, fz), new Vector3(1.9f, 0.12f, 0.02f));
                b.Box(hazard, new Vector3(0f, 1.9f, fz), new Vector3(1.9f, 0.12f, 0.02f));
            });
            AddBox(wall, new Vector3(0f, 1.55f, 0f), new Vector3(2.1f, 3.1f, 1.1f));
            gp.wall = SaveObstacle(wall, ObstacleKind.Wall, 0.6f);

            // --- Moving: oncoming hover van (front faces -Z, towards the player) ---
            var van = Prefab("Obstacle_HoverVan", b =>
            {
                b.Box(p.Metal, new Vector3(0f, 1.5f, 0f), new Vector3(2.1f, 2.2f, 4.5f));
                b.Box(p.WindowCool, new Vector3(0f, 2.0f, -2.26f), new Vector3(1.8f, 0.6f, 0.02f));
                b.Box(headlight, new Vector3(-0.7f, 0.95f, -2.26f), new Vector3(0.45f, 0.14f, 0.02f));
                b.Box(headlight, new Vector3(0.7f, 0.95f, -2.26f), new Vector3(0.45f, 0.14f, 0.02f));
                b.Box(p.NeonCyan, new Vector3(-1.06f, 1.0f, 0f), new Vector3(0.02f, 0.08f, 4.3f));
                b.Box(p.NeonCyan, new Vector3(1.06f, 1.0f, 0f), new Vector3(0.02f, 0.08f, 4.3f));
                b.Box(p.NeonCyan, new Vector3(0f, 0.38f, 0f), new Vector3(1.9f, 0.04f, 4.2f));
                b.Box(p.NeonRed, new Vector3(0f, 2.63f, -1.8f), new Vector3(1.2f, 0.08f, 0.15f));
            });
            AddBox(van, new Vector3(0f, 1.5f, 0f), new Vector3(2.0f, 2.2f, 4.4f));
            van.AddComponent<MovingObstacle>();
            var rb = van.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            gp.mover = SaveObstacle(van, ObstacleKind.Moving, 2.25f);

            // --- Coin: spinning gold disc ---
            var coinRoot = new GameObject("Coin");
            var sc = coinRoot.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.72f;
            var vis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            vis.name = "Visual";
            Object.DestroyImmediate(vis.GetComponent<Collider>());
            vis.transform.SetParent(coinRoot.transform, false);
            vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            vis.transform.localScale = new Vector3(1.05f, 0.06f, 1.05f);
            var mr = vis.GetComponent<MeshRenderer>();
            mr.sharedMaterial = coinMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // Darker raised face so it reads as a coin, not a disc
            var face = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            face.name = "Face";
            Object.DestroyImmediate(face.GetComponent<Collider>());
            face.transform.SetParent(vis.transform, false);
            face.transform.localScale = new Vector3(0.7f, 1.25f, 0.7f);
            var fr = face.GetComponent<MeshRenderer>();
            fr.sharedMaterial = coinFace;
            fr.shadowCastingMode = ShadowCastingMode.Off;
            fr.receiveShadows = false;
            var coin = coinRoot.AddComponent<Coin>();
            coin.visual = vis.transform;
            coinRoot.AddComponent<PooledObject>();
            var coinPrefab = PrefabUtility.SaveAsPrefabAsset(coinRoot, $"{GameplayDir}/Coin.prefab");
            Object.DestroyImmediate(coinRoot);
            gp.coin = coinPrefab.GetComponent<Coin>();

            return gp;
        }

        static GameObject Prefab(string name, Action<MeshBatch> draw)
        {
            var root = new GameObject(name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var b = new MeshBatch();
            draw(b);
            b.Build(visual.transform, name);
            return root;
        }

        static void AddBox(GameObject go, Vector3 center, Vector3 size)
        {
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
        }

        static Obstacle SaveObstacle(GameObject root, ObstacleKind kind, float halfDepth)
        {
            AddNightGlow(root);
            var ob = root.AddComponent<Obstacle>();
            ob.kind = kind;
            ob.halfDepth = halfDepth;
            root.AddComponent<PooledObject>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{GameplayDir}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Obstacle>();
        }

        static void WireGameplay(GameObject game, PlayerController player, ChunkSpawner spawner, CameraFollow follow, GameplayPrefabs gp)
        {
            game.AddComponent<PoolManager>();

            var pop = game.AddComponent<TrackPopulator>();
            pop.spawner = spawner;
            pop.player = player.transform;
            pop.laneWidth = LaneWidth;
            pop.lowBarrier = gp.low;
            pop.highBar = gp.high;
            pop.wall = gp.wall;
            pop.movingObstacle = gp.mover;
            pop.coin = gp.coin;

            var session = game.AddComponent<RunSession>();
            session.player = player;
            session.cameraFollow = follow;

            game.AddComponent<ProtoHUD>();

            WireEffects(game, player, follow, gp.effects);
        }
    }
}
