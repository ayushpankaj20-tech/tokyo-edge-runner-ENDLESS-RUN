using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Third-person chase camera: locked on Z, smoothed on X/Y, looks slightly ahead.
    /// Trauma-based shake (AddTrauma) is used for hits and death from Day 2/3.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 4.7f, -7.4f);
        [Range(0f, 1f)] public float lateralFollow = 0.8f;
        [Range(0f, 1f)] public float verticalFollow = 0.5f;
        public float lateralSmoothTime = 0.12f;
        public float verticalSmoothTime = 0.25f;
        public float lookAhead = 6f;
        public float lookHeight = 0.5f;

        [Header("Main menu")]
        [Tooltip("While the game is in the Ready state the camera circles slowly in front of the runner.")]
        public Vector3 menuOffset = new Vector3(0f, 1.5f, 4.6f);
        public float menuYaw = 28f;
        public float menuBlendSeconds = 1.1f;
        [Tooltip("Frames the runner to the right of centre (menu buttons sit on the left).")]
        public float menuSideOffset = 1.5f;

        [Header("Shake")]
        public float maxShakeOffset = 0.35f;
        public float maxShakeAngle = 2.5f;
        public float shakeFrequency = 22f;
        public float traumaDecay = 1.6f;

        Vector3 basePos;
        float xVel, yVel, trauma, seed, menuBlend = -1f;
        bool initialised;

        public float Trauma => trauma;

        void Awake()
        {
            seed = Random.value * 100f;
        }

        void OnEnable() => FloatingOrigin.Shifted += OnOriginShift;
        void OnDisable() => FloatingOrigin.Shifted -= OnOriginShift;

        void OnOriginShift(float dz) => basePos.z -= dz;

        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        public void Snap()
        {
            if (!target) return;
            var t = target.position;
            basePos = new Vector3(t.x * lateralFollow + offset.x, offset.y + t.y * verticalFollow, t.z + offset.z);
            xVel = yVel = 0f;
            initialised = true;
        }

        void LateUpdate()
        {
            if (!target) return;
            if (!initialised) Snap();

            float dt = Time.deltaTime;
            Vector3 t = target.position;
            basePos.x = Mathf.SmoothDamp(basePos.x, t.x * lateralFollow + offset.x, ref xVel, lateralSmoothTime, Mathf.Infinity, dt);
            basePos.y = Mathf.SmoothDamp(basePos.y, offset.y + t.y * verticalFollow, ref yVel, verticalSmoothTime, Mathf.Infinity, dt);
            basePos.z = t.z + offset.z;

            Vector3 look = new Vector3(t.x * lateralFollow * 0.6f, t.y * verticalFollow + lookHeight, t.z + lookAhead);
            Quaternion rot = Quaternion.LookRotation(look - basePos, Vector3.up);
            Vector3 pos = basePos;

            if (trauma > 0f)
            {
                float s = trauma * trauma;
                float tt = Time.unscaledTime * shakeFrequency;
                pos += new Vector3(Noise(seed, tt), Noise(seed + 1f, tt), 0f) * (maxShakeOffset * s);
                rot *= Quaternion.Euler(0f, 0f, Noise(seed + 2f, tt) * maxShakeAngle * s);
                trauma = Mathf.Max(0f, trauma - traumaDecay * Time.unscaledDeltaTime);
            }

            // Main menu: blend to a slow orbit in front of the runner.
            var gm = GameManager.Instance;
            float menuTarget = gm && gm.State == GameState.Ready ? 1f : 0f;
            if (menuBlend < 0f) menuBlend = menuTarget;
            menuBlend = Mathf.MoveTowards(menuBlend, menuTarget, Time.unscaledDeltaTime / Mathf.Max(0.01f, menuBlendSeconds));
            if (menuBlend > 0f)
            {
                float yaw = menuYaw + Mathf.Sin(Time.unscaledTime * 0.25f) * 14f;
                Vector3 mPos = t + Quaternion.Euler(0f, yaw, 0f) * menuOffset;
                Vector3 focus = t + Vector3.up * 1.1f;
                Quaternion faceRunner = Quaternion.LookRotation(focus - mPos, Vector3.up);
                Quaternion mRot = Quaternion.LookRotation(focus + faceRunner * Vector3.left * menuSideOffset - mPos, Vector3.up);
                float k = Mathf.SmoothStep(0f, 1f, menuBlend);
                pos = Vector3.Lerp(pos, mPos, k);
                rot = Quaternion.Slerp(rot, mRot, k);
            }

            transform.SetPositionAndRotation(pos, rot);
        }

        static float Noise(float s, float t) => Mathf.PerlinNoise(s, t) * 2f - 1f;
    }
}
