using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Runner
{
    /// <summary>Fog, ambient light, moonlight and colour grading of one world.</summary>
    [System.Serializable]
    public class WorldTheme
    {
        public string name = "WORLD";
        public string subtitle = "";
        public Color fogColor = new Color(0.035f, 0.022f, 0.07f);
        public float fogDensity = 0.011f;
        public Color skyAmbient = new Color(0.1f, 0.08f, 0.2f);
        public Color equatorAmbient = new Color(0.06f, 0.05f, 0.1f);
        public Color groundAmbient = new Color(0.02f, 0.02f, 0.03f);
        public float reflectionIntensity = 0.55f;
        public Color moonColor = new Color(0.55f, 0.62f, 1f);
        public float moonIntensity = 0.7f;
        [Tooltip("Colour filter of the theme volume (white = none).")]
        public Color colorFilter = Color.white;
        public float temperature = 0f;
        public float saturation = 0f;
        public float postExposure = 0f;
        [Tooltip("Street lamps and other point lights are scaled by this.")]
        public float pointLightScale = 1f;
        [Tooltip("Skybox brightness (1 = as authored).")]
        public float skyExposure = 1f;
        [Tooltip("Building windows (emissive facades) are this many times brighter.")]
        public float buildingGlow = 1f;
        [Tooltip("Blackout world: obstacles get their neon outline (NightGlow).")]
        public bool obstacleGlow;

        public WorldTheme Copy() => (WorldTheme)MemberwiseClone();

        public static WorldTheme Lerp(WorldTheme a, WorldTheme b, float t)
        {
            var r = b.Copy();
            r.fogColor = Color.Lerp(a.fogColor, b.fogColor, t);
            r.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);
            r.skyAmbient = Color.Lerp(a.skyAmbient, b.skyAmbient, t);
            r.equatorAmbient = Color.Lerp(a.equatorAmbient, b.equatorAmbient, t);
            r.groundAmbient = Color.Lerp(a.groundAmbient, b.groundAmbient, t);
            r.reflectionIntensity = Mathf.Lerp(a.reflectionIntensity, b.reflectionIntensity, t);
            r.moonColor = Color.Lerp(a.moonColor, b.moonColor, t);
            r.moonIntensity = Mathf.Lerp(a.moonIntensity, b.moonIntensity, t);
            r.colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, t);
            r.temperature = Mathf.Lerp(a.temperature, b.temperature, t);
            r.saturation = Mathf.Lerp(a.saturation, b.saturation, t);
            r.postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t);
            r.pointLightScale = Mathf.Lerp(a.pointLightScale, b.pointLightScale, t);
            r.skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t);
            r.buildingGlow = Mathf.Lerp(a.buildingGlow, b.buildingGlow, t);
            return r;
        }
    }

    /// <summary>
    /// Day 5: blends the scene's look when the runner crosses into another world (ChunkSpawner.PlayerWorldChanged).
    /// Theme 0 is read from the scene as built, so the neon city stays exactly as tuned; the other themes come
    /// from <see cref="themes"/>. Fog, ambient, reflections, moon, the horizon curtain and the camera clear
    /// colour follow the fog; grading goes through a second, runtime-only volume so no asset is modified.
    /// </summary>
    public class WorldAtmosphere : MonoBehaviour
    {
        public ChunkSpawner spawner;
        public Light moon;
        public Renderer horizonCurtain;
        [Tooltip("Themes for worlds 1..n (world 0 is captured from the scene).")]
        public WorldTheme[] themes;
        public float blendSeconds = 2.2f;

        public int TargetWorld { get; private set; }
        public float Blend01 => blend;
        public WorldTheme Current => current;

        WorldTheme baseTheme, from, to, current;
        float blend = 1f;
        Material curtainMat, skyMat, sceneSky;
        float skyBaseExposure = 1f;
        readonly System.Collections.Generic.Dictionary<Light, float> lightBase = new System.Collections.Generic.Dictionary<Light, float>();
        readonly System.Collections.Generic.List<Light> lightScratch = new System.Collections.Generic.List<Light>();
        float appliedLightScale = 1f, appliedGlow = 1f;
        readonly System.Collections.Generic.List<MeshRenderer> rendScratch = new System.Collections.Generic.List<MeshRenderer>();
        MaterialPropertyBlock glowBlock;
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        [Tooltip("Renderers whose material name starts with this get the theme's buildingGlow.")]
        public string buildingMaterialPrefix = "M_Building";
        Camera cam;
        Volume volume;
        VolumeProfile profile;
        ColorAdjustments grade;
        WhiteBalance balance;

        // Scene values restored when this object goes away (edit-time safety: RenderSettings belong to the scene).
        Color savedFog, savedSky, savedEq, savedGround;
        float savedDensity, savedRefl;

        void Awake()
        {
            savedFog = RenderSettings.fogColor;
            savedDensity = RenderSettings.fogDensity;
            savedSky = RenderSettings.ambientSkyColor;
            savedEq = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor;
            savedRefl = RenderSettings.reflectionIntensity;

            baseTheme = new WorldTheme
            {
                name = spawner ? spawner.WorldName(0) : "NEON CITY",
                fogColor = savedFog,
                fogDensity = savedDensity,
                skyAmbient = savedSky,
                equatorAmbient = savedEq,
                groundAmbient = savedGround,
                reflectionIntensity = savedRefl,
                moonColor = moon ? moon.color : Color.white,
                moonIntensity = moon ? moon.intensity : 0.7f,
            };
            current = from = to = baseTheme.Copy();

            if (horizonCurtain) curtainMat = horizonCurtain.material; // instance: the shared asset stays untouched
            sceneSky = RenderSettings.skybox;
            if (sceneSky)
            {
                skyMat = new Material(sceneSky) { name = sceneSky.name + " (runtime)" };
                if (skyMat.HasProperty("_Exposure")) skyBaseExposure = skyMat.GetFloat("_Exposure");
                RenderSettings.skybox = skyMat;
            }
            cam = Camera.main;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "WorldTheme (runtime)";
            grade = profile.Add<ColorAdjustments>(false);
            balance = profile.Add<WhiteBalance>(false);
            grade.colorFilter.Override(Color.white);
            grade.saturation.Override(0f);
            grade.postExposure.Override(0f);
            balance.temperature.Override(0f);
            var go = new GameObject("WorldTheme Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
        }

        void OnEnable()
        {
            if (spawner) spawner.PlayerWorldChanged += OnWorld;
        }

        void OnDisable()
        {
            if (spawner) spawner.PlayerWorldChanged -= OnWorld;
        }

        void OnDestroy()
        {
            RenderSettings.fogColor = savedFog;
            RenderSettings.fogDensity = savedDensity;
            RenderSettings.ambientSkyColor = savedSky;
            RenderSettings.ambientEquatorColor = savedEq;
            RenderSettings.ambientGroundColor = savedGround;
            RenderSettings.reflectionIntensity = savedRefl;
            if (curtainMat) Destroy(curtainMat);
            if (sceneSky) RenderSettings.skybox = sceneSky;
            if (skyMat) Destroy(skyMat);
            NightGlow.On = false;
            if (profile) Destroy(profile);
        }

        public WorldTheme ThemeOf(int world)
        {
            if (world <= 0 || themes == null || themes.Length == 0) return baseTheme;
            return themes[Mathf.Min(world - 1, themes.Length - 1)];
        }

        void OnWorld(int world) => BlendTo(world, false);

        public void BlendTo(int world, bool instant)
        {
            TargetWorld = world;
            from = current.Copy();
            to = ThemeOf(world);
            NightGlow.On = to.obstacleGlow;
            blend = instant ? 1f : 0f;
            if (instant) Apply(to, world == 0 ? 0f : 1f);
        }

        void LateUpdate()
        {
            // Chunks keep arriving from the pool: their lamps follow the current theme too.
            if (spawner && (appliedLightScale != current.pointLightScale || appliedGlow != current.buildingGlow || Time.frameCount % 10 == 0))
            {
                ScaleLights(current.pointLightScale);
                GlowBuildings(current.buildingGlow);
            }
        }

        /// <summary>Brighter windows without touching the shared facade materials (a property block per renderer).</summary>
        void GlowBuildings(float k)
        {
            appliedGlow = k;
            if (glowBlock == null) glowBlock = new MaterialPropertyBlock();
            foreach (var c in spawner.ActiveChunks)
            {
                c.GetComponentsInChildren(false, rendScratch);
                foreach (var r in rendScratch)
                {
                    var m = r.sharedMaterial;
                    if (!m || !m.name.StartsWith(buildingMaterialPrefix) || !m.HasProperty(EmissionColor)) continue;
                    if (Mathf.Approximately(k, 1f)) { if (r.HasPropertyBlock()) r.SetPropertyBlock(null); continue; }
                    glowBlock.Clear();
                    glowBlock.SetColor(EmissionColor, m.GetColor(EmissionColor) * k);
                    r.SetPropertyBlock(glowBlock);
                }
            }
        }

        void ScaleLights(float scale)
        {
            appliedLightScale = scale;
            foreach (var c in spawner.ActiveChunks)
            {
                c.GetComponentsInChildren(false, lightScratch);
                foreach (var l in lightScratch)
                {
                    if (l.type == LightType.Directional) continue;
                    if (!lightBase.TryGetValue(l, out float b)) lightBase[l] = b = l.intensity;
                    l.intensity = b * scale;
                }
            }
        }

        void Update()
        {
            if (blend >= 1f) return;
            blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime / Mathf.Max(0.05f, blendSeconds));
            float t = Mathf.SmoothStep(0f, 1f, blend);
            current = WorldTheme.Lerp(from, to, t);
            float startWeight = volume ? volume.weight : 0f;
            Apply(current, Mathf.Lerp(startWeight, TargetWorld == 0 ? 0f : 1f, t));
        }

        void Apply(WorldTheme th, float gradeWeight)
        {
            current = th;
            RenderSettings.fogColor = th.fogColor;
            RenderSettings.fogDensity = th.fogDensity;
            RenderSettings.ambientSkyColor = th.skyAmbient;
            RenderSettings.ambientEquatorColor = th.equatorAmbient;
            RenderSettings.ambientGroundColor = th.groundAmbient;
            RenderSettings.reflectionIntensity = th.reflectionIntensity;
            if (moon)
            {
                moon.color = th.moonColor;
                moon.intensity = th.moonIntensity;
            }
            if (curtainMat) curtainMat.SetColor("_BaseColor", th.fogColor);
            if (cam) cam.backgroundColor = th.fogColor;
            if (skyMat && skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", skyBaseExposure * th.skyExposure);

            if (volume)
            {
                // The base world has no grading override; other worlds fade theirs in.
                var g = TargetWorld == 0 ? from : th;
                grade.colorFilter.value = g.colorFilter;
                grade.saturation.value = g.saturation;
                grade.postExposure.value = g.postExposure;
                balance.temperature.value = g.temperature;
                volume.weight = gradeWeight;
            }
        }
    }
}
