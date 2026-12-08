using System;
using UnityEngine;

namespace Runner
{
    /// <summary>Names shown in the game.</summary>
    public static class GameInfo
    {
        public const string Title = "TOKYO EDGE RUNNER";
        public const string Subtitle = "AN ENDLESS RUN THROUGH NEON TOKYO AT NIGHT";
        /// <summary>The little story line under the subtitle (she is the hologram at the end of the street).</summary>
        public const string Tagline = "...SEARCHING FOR HIS VIRTUAL GIRLFRIEND";
        /// <summary>Shown at the start of a run until the 300 m mark.</summary>
        public const string CheckpointLine = "AT THE CHECKPOINT, SHE COMES FOR YOU";
        public const string Author = "AYUSH PANKAJ";
    }

    /// <summary>Player options, saved with PlayerPrefs (Windows, Android and WebGL).</summary>
    public static class GameSettings
    {
        public static float Master = 1f;
        public static float Music = 0.8f;
        public static float Sfx = 0.9f;
        /// <summary>0 = Performance (mobile renderer), 1 = Quality (full PC renderer).</summary>
        public static int Quality;
        public static bool SpeedEffects = true;
        public static bool ShowFps;

        public static event Action Changed;

        static bool loaded;
        const string P = "runner.settings.";

        public static int DefaultQuality()
        {
            bool light = Application.isMobilePlatform || Application.platform == RuntimePlatform.WebGLPlayer;
            return light ? 0 : 1;
        }

        public static void Load(bool force = false)
        {
            if (loaded && !force) return;
            loaded = true;
            Master = PlayerPrefs.GetFloat(P + "master", 1f);
            Music = PlayerPrefs.GetFloat(P + "music", 0.8f);
            Sfx = PlayerPrefs.GetFloat(P + "sfx", 0.9f);
            Quality = PlayerPrefs.GetInt(P + "quality", DefaultQuality());
            SpeedEffects = PlayerPrefs.GetInt(P + "speedfx", 1) == 1;
            ShowFps = PlayerPrefs.GetInt(P + "fps", 0) == 1;
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat(P + "master", Master);
            PlayerPrefs.SetFloat(P + "music", Music);
            PlayerPrefs.SetFloat(P + "sfx", Sfx);
            PlayerPrefs.SetInt(P + "quality", Quality);
            PlayerPrefs.SetInt(P + "speedfx", SpeedEffects ? 1 : 0);
            PlayerPrefs.SetInt(P + "fps", ShowFps ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        public static void Apply()
        {
            AudioListener.volume = Mathf.Clamp01(Master);
            Quality = Mathf.Clamp(Quality, 0, 1);
            if (RenderQuality.Instance) RenderQuality.Instance.Apply(Quality);
        }

        public static void ResetForNewSession()
        {
            loaded = false;
            Changed = null;
        }

        public static string QualityName(int q) => q <= 0 ? "PERFORMANCE" : "QUALITY";
    }
}
