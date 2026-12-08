using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Runner
{
    /// <summary>
    /// Reads keyboard and swipe (mouse drag or touch) using the new Input System and
    /// turns them into four discrete commands. Polls devices directly, so no .inputactions
    /// asset is needed and it works the same on Windows and WebGL (desktop + mobile browsers).
    /// </summary>
    public class InputReader : MonoBehaviour
    {
        [Tooltip("Swipe distance in inches (converted with the screen DPI).")]
        public float swipeInches = 0.25f;
        [Tooltip("Swipe distance in pixels when the screen DPI is unknown (common on WebGL).")]
        public float swipeFallbackPixels = 60f;
        [Tooltip("A drag slower than this is not a swipe.")]
        public float swipeMaxSeconds = 0.6f;
        public bool inputEnabled = true;

        public event Action Left, Right, Up, Down;

        bool tracking, fired;
        Vector2 start;
        float startTime;

        void Update()
        {
            if (!inputEnabled)
            {
                tracking = false;
                return;
            }
            ReadKeyboard();
            ReadSwipe();
        }

        void ReadKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Left?.Invoke();
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Right?.Invoke();
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Up?.Invoke();
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Down?.Invoke();
        }

        void ReadSwipe()
        {
            var pointer = Pointer.current; // mouse, pen or primary touch
            if (pointer == null) return;

            var press = pointer.press;
            Vector2 pos = pointer.position.ReadValue();

            if (press.wasPressedThisFrame)
            {
                tracking = true;
                fired = false;
                start = pos;
                startTime = Time.unscaledTime;
            }
            if (!tracking) return;

            if (!fired && Time.unscaledTime - startTime <= swipeMaxSeconds)
            {
                Vector2 d = pos - start;
                float min = Screen.dpi > 1f ? Screen.dpi * swipeInches : swipeFallbackPixels;
                if (d.sqrMagnitude >= min * min)
                {
                    fired = true; // one command per swipe; fire while the finger is still down for snappy feel
                    if (Mathf.Abs(d.x) > Mathf.Abs(d.y))
                    {
                        if (d.x < 0f) Left?.Invoke(); else Right?.Invoke();
                    }
                    else
                    {
                        if (d.y > 0f) Up?.Invoke(); else Down?.Invoke();
                    }
                }
            }

            if (press.wasReleasedThisFrame || !press.isPressed) tracking = false;
        }

        // Used by automated tests / debug tools.
        public void SimulateLeft() => Left?.Invoke();
        public void SimulateRight() => Right?.Invoke();
        public void SimulateUp() => Up?.Invoke();
        public void SimulateDown() => Down?.Invoke();
    }
}
