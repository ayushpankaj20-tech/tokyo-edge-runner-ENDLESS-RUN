using UnityEngine;

namespace Runner
{
    /// <summary>
    /// The project uses "Enter Play Mode Options" with domain reload disabled (fast Play in the editor),
    /// so static fields keep their values between Play sessions. Reset them at the start of every session.
    /// (In builds this runs once at startup and changes nothing.)
    /// </summary>
    public static class StaticReset
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            GameManager.SkipMenuOnce = false;
            GameSettings.ResetForNewSession();
            SaveData.Prefix = "runner.";
            Obstacle.Active.Clear();
            Coin.Active.Clear();
            PowerUpPickup.Active.Clear();
            FloatingOrigin.ResetForNewSession();
            NightGlow.ResetForNewSession();
            Hologram.MenuLinesSaid = false;
            AudioManager.MenuChoice = 1; // main menu starts on MAIN MUSIC
            Time.timeScale = 1f;
        }
    }
}
