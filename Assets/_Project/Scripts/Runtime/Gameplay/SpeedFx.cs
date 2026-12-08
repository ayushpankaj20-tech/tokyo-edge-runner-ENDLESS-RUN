using UnityEngine;

namespace Runner
{
    /// <summary>Speed feel: FOV widens and streaks fly past as the run speeds up.</summary>
    public class SpeedFx : MonoBehaviour
    {
        public Camera cam;
        public ParticleSystem speedLines;
        public float baseFov = 62f;
        public float maxExtraFov = 10f;
        public float minSpeed = 16f;
        public float maxSpeed = 36f;
        public float maxLineRate = 220f;

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            float v = gm && gm.State == GameState.Running ? gm.Speed : 0f;
            float k = GameSettings.SpeedEffects ? Mathf.InverseLerp(minSpeed, maxSpeed, v) : 0f;
            if (cam)
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov + maxExtraFov * k, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            if (speedLines)
            {
                var em = speedLines.emission;
                em.rateOverTime = maxLineRate * k;
            }
        }
    }
}
