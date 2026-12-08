using System.Collections;
using System.IO;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Dev-log footage recorder: writes the Game view as a JPG sequence at a fixed frame rate
    /// (Time.captureFramerate), so clips are perfectly smooth whatever the real frame rate is.
    /// Frames are turned into MP4 with ffmpeg afterwards.
    /// </summary>
    public class DevLogRecorder : MonoBehaviour
    {
        public string outputFolder;
        public int fps = 30;
        public float seconds = 10f;
        [Range(1, 100)] public int jpgQuality = 92;
        [Tooltip("Real-time seconds to wait before recording starts.")]
        public float warmupSeconds = 1f;
        [Tooltip("Output size. The camera renders straight into this, independent of the Game view size.")]
        public int width = 1920, height = 1080;
        public Camera sourceCamera;
        [Tooltip("Include Screen Space - Overlay UI by switching canvases to camera space while recording.")]
        public bool includeUI;

        public bool Done { get; private set; }
        public int FramesWritten { get; private set; }

        IEnumerator Start()
        {
            Directory.CreateDirectory(outputFolder);
            yield return new WaitForSecondsRealtime(warmupSeconds);

            var cam = sourceCamera ? sourceCamera : Camera.main;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4 };
            var ldr = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previousTarget = cam.targetTexture;
            cam.targetTexture = rt;
            var switched = new System.Collections.Generic.List<Canvas>();
            if (includeUI)
            {
                foreach (var c in FindObjectsByType<Canvas>())
                {
                    if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 0.5f;
                    switched.Add(c);
                }
            }

            Time.captureFramerate = fps;
            int total = Mathf.RoundToInt(seconds * fps);
            for (int i = 0; i < total; i++)
            {
                yield return new WaitForEndOfFrame();
                Graphics.Blit(rt, ldr);
                var prev = RenderTexture.active;
                RenderTexture.active = ldr;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(outputFolder, $"f_{i:D5}.jpg"), tex.EncodeToJPG(jpgQuality));
                FramesWritten++;
            }
            Time.captureFramerate = 0;
            foreach (var c in switched) if (c) c.renderMode = RenderMode.ScreenSpaceOverlay;
            cam.targetTexture = previousTarget;
            Destroy(tex);
            if (RenderTexture.active == rt || RenderTexture.active == ldr) RenderTexture.active = null;
            rt.Release();
            ldr.Release();
            Done = true;
        }

        void OnDisable()
        {
            if (!Done) Time.captureFramerate = 0;
        }
    }
}
