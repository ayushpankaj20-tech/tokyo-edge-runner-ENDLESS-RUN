using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Runner.EditorTools
{
    /// <summary>Dev-log helpers: a separate scene for the world-building shots (not part of the game build).</summary>
    public static partial class RunnerSceneBuilder
    {
        public const string ShowcaseScenePath = SceneDir + "/DevLogShowcase.unity";

        [MenuItem("Runner/DevLog/Build Showcase Scene", priority = 40)]
        public static void BuildShowcaseSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildShowcaseScene();
        }

        /// <summary>Needs the Game scene's prefabs: run Build Game Scene first.</summary>
        public static void BuildShowcaseScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RunnerProjectSetup.ApplyNightLighting();

            var moonGo = new GameObject("Moonlight");
            moonGo.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.62f, 1f);
            moon.intensity = 0.7f;
            moon.shadows = LightShadows.Soft;
            RenderSettings.sun = moon;

            var vol = new GameObject("PostFX Volume").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(RunnerProjectSetup.VolumePath);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 600f;
            cam.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = RunnerProjectSetup.FogColor;
            cam.allowHDR = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            AddHorizonCurtain(camGo.transform, cam.farClipPlane);
            camGo.transform.position = new Vector3(0f, 30f, -40f);
            camGo.transform.LookAt(new Vector3(0f, 0f, 15f));

            var sc = new GameObject("Showcase").AddComponent<DevLogShowcase>();
            sc.cam = cam;
            sc.laneWidth = LaneWidth;
            TrackChunk C(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ChunkDir}/Chunk_{n}.prefab").GetComponent<TrackChunk>();
            GameObject P(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{GameplayDir}/{n}.prefab");
            sc.riseChunk = C("NeonAlley");
            sc.lineupChunks = new[] { C("Start"), C("Avenue"), C("NeonAlley"), C("Overpass"), C("Plaza") };
            sc.lowBarrier = P("Obstacle_LowBarrier");
            sc.highBar = P("Obstacle_HighBar");
            sc.wall = P("Obstacle_Wall");
            sc.van = P("Obstacle_HoverVan");
            sc.coin = P("Coin");

            EditorSceneManager.SaveScene(scene, ShowcaseScenePath);
            Debug.Log("[Runner] Showcase scene built: " + ShowcaseScenePath);
        }
    }
}
