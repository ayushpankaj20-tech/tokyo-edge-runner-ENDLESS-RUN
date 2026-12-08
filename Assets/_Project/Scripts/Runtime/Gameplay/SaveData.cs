using UnityEngine;

namespace Runner
{
    /// <summary>High score and coin bank. PlayerPrefs works on Windows, Android and WebGL (IndexedDB).</summary>
    public static class SaveData
    {
        /// <summary>Tests switch this so they never touch real save data.</summary>
        public static string Prefix = "runner.";

        static string HighKey => Prefix + "highscore";
        static string CoinsKey => Prefix + "totalcoins";

        public static int HighScore => PlayerPrefs.GetInt(HighKey, 0);
        public static int TotalCoins => PlayerPrefs.GetInt(CoinsKey, 0);

        /// <summary>Stores the run. Returns true if it is a new high score.</summary>
        public static bool SubmitRun(int score, int coins)
        {
            bool best = score > HighScore;
            if (best) PlayerPrefs.SetInt(HighKey, score);
            PlayerPrefs.SetInt(CoinsKey, TotalCoins + coins);
            PlayerPrefs.Save();
            return best;
        }

        public static void ClearForTests()
        {
            PlayerPrefs.DeleteKey(HighKey);
            PlayerPrefs.DeleteKey(CoinsKey);
        }
    }
}
