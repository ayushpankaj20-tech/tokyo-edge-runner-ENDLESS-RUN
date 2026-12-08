using UnityEngine;
using UnityEngine.InputSystem;

namespace Runner
{
    /// <summary>
    /// Developer read-out (F1 toggles). Shows only in the Editor and development builds.
    /// Replaced by the real HUD on Day 3.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        public PlayerController player;
        public ChunkSpawner spawner;
        public bool show = true;

        float fps;
        GUIStyle style;

        void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.1f);
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) show = !show;
            var gm = GameManager.Instance;
            if (gm && gm.State == GameState.Dead && kb.rKey.wasPressedThisFrame) gm.Restart();
        }

        void OnGUI()
        {
            if (!Debug.isDebugBuild || !show) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                style.normal.textColor = new Color(0.75f, 1f, 1f);
            }

            var gm = GameManager.Instance;
            string text =
                $"FPS {fps:0}\n" +
                (gm ? $"State {gm.State}   Speed {gm.Speed:0.0} m/s   Distance {gm.Distance:0} m\n" : "No GameManager\n") +
                (player ? $"Lane {player.Lane}   Grounded {player.IsGrounded}   Sliding {player.IsSliding}   Z {player.transform.position.z:0.0}\n" : "") +
                (spawner ? $"Chunks active {spawner.ActiveCount}   pooled instances {spawner.InstancesCreated}   spawned {spawner.SpawnedCount}\n" : "") +
                "←/→ or A/D lane   ↑/W/Space jump   ↓/S slide   swipe with mouse/touch   F1 hide";
            GUI.Label(new Rect(12, 10, 900, 140), text, style);
        }
    }
}
