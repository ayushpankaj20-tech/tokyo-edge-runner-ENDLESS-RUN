using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>Day 3: power-up pickups, particle effects, shield bubble and speed effects.</summary>
    public static partial class RunnerSceneBuilder
    {
        const string FxDir = Root + "/Prefabs/Effects";

        sealed class EffectPrefabs
        {
            public PowerUpPickup magnet, shield, doubleScore;
            public GameObject coinBurst, pickupBurst, shieldBurst, crashBurst;
            public Material particles, bubble;
        }

        static Material Additive(string name, string shader, Color c, Texture tex = null)
        {
            var m = LoadOrCreate(name, shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f); // additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", c);
            if (tex) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static EffectPrefabs BuildEffectPrefabs(Palette p)
        {
            RunnerProjectSetup.EnsureFolder(FxDir);
            var fx = new EffectPrefabs();
            var dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            fx.particles = Additive("P_Additive", "Universal Render Pipeline/Particles/Unlit", Color.white, dot);
            fx.bubble = Additive("M_ShieldBubble", "Universal Render Pipeline/Unlit", new Color(0.1f, 0.6f, 1f, 0.11f));

            var gold = new Color(1.6f, 1.15f, 0.3f);
            var cyan = new Color(0.2f, 1.3f, 1.6f);
            var magenta = new Color(1.6f, 0.2f, 1.1f);
            fx.coinBurst = Burst("FX_CoinBurst", fx.particles, 14, new Vector2(2f, 6f), new Vector2(0.2f, 0.4f), new Vector2(0.05f, 0.12f), gold, new Color(1.6f, 1.5f, 0.9f), 0.6f);
            fx.pickupBurst = Burst("FX_PickupBurst", fx.particles, 40, new Vector2(4f, 9f), new Vector2(0.3f, 0.6f), new Vector2(0.06f, 0.16f), Color.white, Color.white, 0f);
            fx.shieldBurst = Burst("FX_ShieldBurst", fx.particles, 60, new Vector2(6f, 14f), new Vector2(0.3f, 0.7f), new Vector2(0.08f, 0.2f), cyan, Color.white, 0.4f);
            fx.crashBurst = Burst("FX_CrashBurst", fx.particles, 90, new Vector2(6f, 18f), new Vector2(0.4f, 1.0f), new Vector2(0.06f, 0.22f), magenta, cyan, 1.2f);

            // --- Magnet: magenta U with cyan pole tips ---
            fx.magnet = Pickup("PowerUp_Magnet", PowerUpKind.Magnet, b =>
            {
                b.Box(p.NeonMagenta, new Vector3(-0.25f, 0.02f, 0f), new Vector3(0.16f, 0.56f, 0.16f));
                b.Box(p.NeonMagenta, new Vector3(0.25f, 0.02f, 0f), new Vector3(0.16f, 0.56f, 0.16f));
                b.Box(p.NeonMagenta, new Vector3(0f, -0.3f, 0f), new Vector3(0.66f, 0.16f, 0.16f));
                b.Box(p.NeonCyan, new Vector3(-0.25f, 0.36f, 0f), new Vector3(0.18f, 0.12f, 0.18f));
                b.Box(p.NeonCyan, new Vector3(0.25f, 0.36f, 0f), new Vector3(0.18f, 0.12f, 0.18f));
            }, null);

            // --- Shield: bright cyan core inside a glowing bubble ---
            fx.shield = Pickup("PowerUp_Shield", PowerUpKind.Shield, null, vis =>
            {
                Primitive(PrimitiveType.Sphere, "Core", vis, Vector3.zero, Vector3.one * 0.42f, p.NeonCyan);
                Primitive(PrimitiveType.Sphere, "Bubble", vis, Vector3.zero, Vector3.one * 0.95f, fx.bubble);
            });

            // --- 2X: two gold coins on a purple disc ---
            var coinMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialDir}/N_Coin.mat");
            fx.doubleScore = Pickup("PowerUp_DoubleScore", PowerUpKind.DoubleScore, null, vis =>
            {
                var a = Primitive(PrimitiveType.Cylinder, "CoinA", vis, new Vector3(-0.2f, 0.05f, -0.05f), new Vector3(0.5f, 0.04f, 0.5f), coinMat);
                var c = Primitive(PrimitiveType.Cylinder, "CoinB", vis, new Vector3(0.2f, -0.05f, -0.05f), new Vector3(0.5f, 0.04f, 0.5f), coinMat);
                var d = Primitive(PrimitiveType.Cylinder, "Disc", vis, new Vector3(0f, 0f, 0.05f), new Vector3(0.95f, 0.02f, 0.95f), p.NeonPurple);
                foreach (var g in new[] { a, c, d }) g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            });

            return fx;
        }

        static PowerUpPickup Pickup(string name, PowerUpKind kind, Action<MeshBatch> boxes, Action<Transform> extra)
        {
            var root = Prefab(name, b => boxes?.Invoke(b));
            var vis = root.transform.Find("Visual");
            extra?.Invoke(vis);
            var sc = root.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.75f;
            var pu = root.AddComponent<PowerUpPickup>();
            pu.kind = kind;
            pu.visual = vis;
            root.AddComponent<PooledObject>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{FxDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<PowerUpPickup>();
        }

        static GameObject Burst(string name, Material mat, int count, Vector2 speed, Vector2 life, Vector2 size, Color a, Color b, float gravity)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.15f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 1.5f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            go.AddComponent<FxAutoRelease>();
            go.AddComponent<PooledObject>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{FxDir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static ParticleSystem BuildSpeedLines(Transform cam, Material mat)
        {
            var go = new GameObject("SpeedLines");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 0f, 45f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 0.7f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.2f, 1.4f, 2f, 1f), new Color(2f, 0.8f, 1.8f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 500;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(30f, 16f, 10f);

            var vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.Local;
            vol.x = new ParticleSystem.MinMaxCurve(0f);
            vol.y = new ParticleSystem.MinMaxCurve(0f);
            vol.z = new ParticleSystem.MinMaxCurve(-75f);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.08f;
            r.lengthScale = 1f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static void WireEffects(GameObject game, PlayerController player, CameraFollow follow, EffectPrefabs fx)
        {
            if (fx == null) return;
            var session = game.GetComponent<RunSession>();
            var pop = game.GetComponent<TrackPopulator>();
            pop.magnetPickup = fx.magnet;
            pop.shieldPickup = fx.shield;
            pop.doublePickup = fx.doubleScore;

            var bubble = Primitive(PrimitiveType.Sphere, "ShieldBubble", player.transform, new Vector3(0f, 0.95f, 0f), new Vector3(2.1f, 2.4f, 2.1f), fx.bubble);
            bubble.SetActive(false);

            var pu = game.AddComponent<PowerUpController>();
            pu.session = session;
            pu.player = player;
            pu.shieldVisual = bubble;

            var feel = game.AddComponent<GameFeel>();
            feel.session = session;
            feel.powerUps = pu;
            feel.player = player;
            feel.cameraFollow = follow;
            feel.coinBurst = fx.coinBurst;
            feel.pickupBurst = fx.pickupBurst;
            feel.shieldBurst = fx.shieldBurst;
            feel.crashBurst = fx.crashBurst;

            var cam = follow.GetComponent<Camera>();
            var speed = follow.gameObject.AddComponent<SpeedFx>();
            speed.cam = cam;
            speed.baseFov = cam.fieldOfView;
            speed.speedLines = BuildSpeedLines(cam.transform, fx.particles);
        }
    }
}
