using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Temporary on-screen score/coins/game-over read-out for Days 2–3.
    /// Replaced by the real uGUI HUD and menus on Day 4.
    /// </summary>
    public class ProtoHUD : MonoBehaviour
    {
        GUIStyle big, small, center;

        void OnGUI()
        {
            var s = RunSession.Instance;
            if (!s) return;
            float k = Screen.height / 1080f;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight };
                center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            big.fontSize = Mathf.RoundToInt(64 * k);
            small.fontSize = Mathf.RoundToInt(30 * k);
            center.fontSize = Mathf.RoundToInt(56 * k);
            big.normal.textColor = new Color(0.7f, 1f, 1f);
            small.normal.textColor = new Color(1f, 0.85f, 0.4f);
            center.normal.textColor = Color.white;

            float w = 600 * k, m = 30 * k;
            GUI.Label(new Rect(Screen.width - w - m, m, w, 80 * k), s.Score.ToString("N0"), big);
            GUI.Label(new Rect(Screen.width - w - m, m + 80 * k, w, 40 * k), $"◆ {s.Coins}    BEST {Mathf.Max(s.BestAtStart, s.Score):N0}", small);
            var pu = PowerUpController.Instance;
            if (pu)
            {
                float y = m + 125 * k;
                foreach (PowerUpKind kind in System.Enum.GetValues(typeof(PowerUpKind)))
                {
                    if (!pu.IsActive(kind)) continue;
                    var c = PowerUpPickup.ColorOf(kind);
                    float frac = pu.Remaining(kind) / pu.Duration(kind);
                    var bar = new Rect(Screen.width - m - 260 * k, y + 34 * k, 260 * k * frac, 6 * k);
                    var old = GUI.color;
                    GUI.color = c;
                    GUI.DrawTexture(bar, Texture2D.whiteTexture);
                    GUI.color = old;
                    small.normal.textColor = c;
                    GUI.Label(new Rect(Screen.width - w - m, y, w, 40 * k), $"{PowerUpPickup.NameOf(kind)}  {pu.Remaining(kind):0.0}s", small);
                    y += 50 * k;
                }
                small.normal.textColor = new Color(1f, 0.85f, 0.4f);
            }

            var gm = GameManager.Instance;
            if (gm && gm.State == GameState.Dead)
            {
                string best = s.IsNewBest ? "NEW BEST!" : $"Best {SaveData.HighScore:N0}";
                string again = s.DeadTime >= s.restartDelay ? "Space / tap to run again" : "";
                GUI.Label(new Rect(0, 0, Screen.width, Screen.height),
                    $"CRASHED\n<size={Mathf.RoundToInt(36 * k)}>{s.Score:N0} pts · {s.Coins} coins · {best}\n{again}</size>", center);
            }
        }
    }
}
