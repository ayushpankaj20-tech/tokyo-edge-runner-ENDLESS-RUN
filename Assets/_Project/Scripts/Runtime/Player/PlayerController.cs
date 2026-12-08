using System;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Three-lane runner movement. Fully kinematic and deterministic (no physics forces):
    /// forward speed comes from the GameManager, lanes are discrete, jump uses an analytic arc
    /// sized by <see cref="jumpHeight"/> and <see cref="jumpDuration"/>, slide shrinks the capsule.
    /// The track is flat at y = 0, so "grounded" simply means height == 0.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerController : MonoBehaviour
    {
        public const int MinLane = -1, MaxLane = 1;

        [Header("Lanes")]
        [Tooltip("Distance between lane centres (m).")]
        public float laneWidth = 2.6f;
        [Tooltip("Seconds to cross one lane.")]
        public float laneChangeDuration = 0.13f;

        [Header("Jump")]
        public float jumpHeight = 2.1f;
        [Tooltip("Total airtime of a normal jump (s).")]
        public float jumpDuration = 0.72f;
        [Tooltip("Gravity multiplier after pressing Down in the air.")]
        public float fastFallMultiplier = 4f;

        [Header("Slide")]
        public float slideDuration = 0.8f;
        public float standHeight = 1.8f;
        public float slideHeight = 0.75f;
        public float colliderRadius = 0.35f;

        [Header("Forward motion")]
        [Tooltip("Read forward speed from the GameManager when one exists.")]
        public bool useGameManagerSpeed = true;
        [Tooltip("Forward speed used when there is no GameManager (tests, sandbox).")]
        public float standaloneSpeed = 0f;

        [Header("Hook-ups (optional)")]
        public InputReader input;
        public Transform visual;
        public Animator animator;
        [Tooltip("Visual roll when changing lane (degrees).")]
        public float leanAngle = 12f;
        [Tooltip("Set by PlayerAppearance when the skin animates itself (pixel sprites): no grey-box squash or lean.")]
        public bool skinAnimatesItself;

        /// <summary>The player in the running scene (obstacles and power-ups look it up).</summary>
        public static PlayerController Current { get; private set; }

        public int Lane { get; private set; }
        public bool IsGrounded { get; private set; } = true;
        public bool IsSliding => slideTimer > 0f;
        public bool IsAlive { get; private set; } = true;
        public float Height => y;
        public float CurrentForwardSpeed { get; private set; }

        public event Action Jumped, SlideStarted, Landed, LaneChanged, LaneBlockedAtEdge, Died;
        /// <summary>Raised when the player's trigger capsule touches any collider (Day 2: obstacles, coins, power-ups).</summary>
        public event Action<Collider> Touched;

        static readonly int AnimSpeed = Animator.StringToHash("Speed");
        static readonly int AnimGrounded = Animator.StringToHash("Grounded");
        static readonly int AnimSliding = Animator.StringToHash("Sliding");
        static readonly int AnimJump = Animator.StringToHash("Jump");
        static readonly int AnimSlide = Animator.StringToHash("Slide");
        static readonly int AnimDead = Animator.StringToHash("Dead");

        Rigidbody body;
        CapsuleCollider capsule;
        float y, verticalVelocity, gravity, jumpVelocity, slideTimer, lean;
        bool fastFalling, slideQueued;
        Vector3 visualBaseScale = Vector3.one, visualBasePos;

        void Awake()
        {
            Current = this;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.None;

            capsule = GetComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.direction = 1; // Y axis
            ApplyColliderHeight(standHeight);

            if (visual)
            {
                visualBaseScale = visual.localScale;
                visualBasePos = visual.localPosition;
            }
            RecalculateJumpPhysics();
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        void OnEnable()
        {
            if (!input) return;
            input.Left += OnLeftInput;
            input.Right += OnRightInput;
            input.Up += OnUpInput;
            input.Down += OnDownInput;
        }

        void OnDisable()
        {
            if (!input) return;
            input.Left -= OnLeftInput;
            input.Right -= OnRightInput;
            input.Up -= OnUpInput;
            input.Down -= OnDownInput;
        }

        void OnValidate()
        {
            jumpDuration = Mathf.Max(0.1f, jumpDuration);
            jumpHeight = Mathf.Max(0.1f, jumpHeight);
            RecalculateJumpPhysics();
        }

        // Player input only counts during a run (not on menus, pause or game over); code/tests call the methods directly.
        static bool InputAllowed => !GameManager.Instance || GameManager.Instance.State == GameState.Running;
        void OnLeftInput() { if (InputAllowed) MoveLeft(); }
        void OnRightInput() { if (InputAllowed) MoveRight(); }
        void OnUpInput() { if (InputAllowed) Jump(); }
        void OnDownInput() { if (InputAllowed) Slide(); }

        /// <summary>Arc with apex <see cref="jumpHeight"/> reached after half of <see cref="jumpDuration"/>.</summary>
        public void RecalculateJumpPhysics()
        {
            float tUp = jumpDuration * 0.5f;
            gravity = 2f * jumpHeight / (tUp * tUp);
            jumpVelocity = gravity * tUp;
        }

        // ---------------- Commands ----------------

        public bool MoveLeft() => ChangeLane(-1);
        public bool MoveRight() => ChangeLane(+1);

        bool ChangeLane(int dir)
        {
            if (!IsAlive) return false;
            int target = Mathf.Clamp(Lane + dir, MinLane, MaxLane);
            if (target == Lane)
            {
                LaneBlockedAtEdge?.Invoke();
                return false;
            }
            Lane = target;
            LaneChanged?.Invoke();
            return true;
        }

        public bool Jump()
        {
            if (!IsAlive || !IsGrounded) return false;
            if (IsSliding) EndSlide();
            IsGrounded = false;
            verticalVelocity = jumpVelocity;
            fastFalling = false;
            slideQueued = false;
            Jumped?.Invoke();
            ResetTrigger(AnimSlide);
            Trigger(AnimJump);
            return true;
        }

        /// <summary>On the ground: slide. In the air: dive down fast and slide on landing.</summary>
        public bool Slide()
        {
            if (!IsAlive) return false;
            if (!IsGrounded)
            {
                fastFalling = true;
                slideQueued = true;
                return true;
            }
            BeginSlide();
            return true;
        }

        public void Die()
        {
            if (!IsAlive) return;
            IsAlive = false;
            if (IsSliding) EndSlide();
            Trigger(AnimDead);
            Died?.Invoke();
        }

        // ---------------- Simulation ----------------

        void Update()
        {
            if (!IsAlive) return;
            float dt = Time.deltaTime;

            var gm = GameManager.Instance;
            CurrentForwardSpeed = (useGameManagerSpeed && gm != null)
                ? (gm.State == GameState.Running ? gm.Speed : 0f)
                : standaloneSpeed;

            Vector3 p = transform.position;
            p.z += CurrentForwardSpeed * dt;

            float laneSpeed = laneWidth / Mathf.Max(0.01f, laneChangeDuration);
            float prevX = p.x;
            p.x = Mathf.MoveTowards(p.x, Lane * laneWidth, laneSpeed * dt);
            float xVel = dt > 0f ? (p.x - prevX) / dt : 0f;

            if (!IsGrounded)
            {
                verticalVelocity -= gravity * (fastFalling ? fastFallMultiplier : 1f) * dt;
                y += verticalVelocity * dt;
                if (y <= 0f) Land();
            }
            p.y = y;
            transform.position = p; // kinematic body: physics picks this up for trigger events

            if (slideTimer > 0f)
            {
                slideTimer -= dt;
                if (slideTimer <= 0f) EndSlide();
            }

            UpdatePresentation(xVel / laneSpeed, dt);
        }

        void Land()
        {
            y = 0f;
            verticalVelocity = 0f;
            IsGrounded = true;
            ResetTrigger(AnimJump); // never replay a stale jump after landing
            fastFalling = false;
            Landed?.Invoke();
            if (slideQueued)
            {
                slideQueued = false;
                BeginSlide();
            }
        }

        void BeginSlide()
        {
            slideTimer = slideDuration;
            ApplyColliderHeight(slideHeight);
            SlideStarted?.Invoke();
            Trigger(AnimSlide);
        }

        void EndSlide()
        {
            slideTimer = 0f;
            ResetTrigger(AnimSlide); // a press queued during the slide must not re-enter it after it ended
            ApplyColliderHeight(standHeight);
        }

        void ApplyColliderHeight(float h)
        {
            if (!capsule) return;
            capsule.radius = Mathf.Min(colliderRadius, h * 0.5f);
            capsule.height = h;
            capsule.center = new Vector3(0f, h * 0.5f, 0f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (IsAlive) Touched?.Invoke(other);
        }

        // ---------------- Presentation ----------------

        void UpdatePresentation(float lateral01, float dt)
        {
            if (visual && skinAnimatesItself)
            {
                visual.localRotation = Quaternion.identity;
                visual.localScale = visualBaseScale;
                visual.localPosition = visualBasePos;
            }
            else if (visual)
            {
                lean = Mathf.Lerp(lean, -lateral01 * leanAngle, 1f - Mathf.Exp(-14f * dt));
                visual.localRotation = Quaternion.Euler(0f, lateral01 * leanAngle * 0.5f, lean);

                // Grey-box squash while sliding; the animated character (Day 3) handles this itself.
                if (!HasAnimator)
                {
                    float targetY = IsSliding ? 0.45f : 1f;
                    var s = visual.localScale;
                    s.y = Mathf.Lerp(s.y, visualBaseScale.y * targetY, 1f - Mathf.Exp(-20f * dt));
                    visual.localScale = new Vector3(visualBaseScale.x, s.y, visualBaseScale.z);
                    visual.localPosition = visualBasePos;
                }
            }

            if (HasAnimator)
            {
                animator.SetFloat(AnimSpeed, CurrentForwardSpeed);
                animator.SetBool(AnimGrounded, IsGrounded);
                animator.SetBool(AnimSliding, IsSliding);
            }
        }

        bool HasAnimator => animator && animator.runtimeAnimatorController;

        void Trigger(int hash)
        {
            if (HasAnimator) animator.SetTrigger(hash);
        }

        void ResetTrigger(int hash)
        {
            if (HasAnimator) animator.ResetTrigger(hash);
        }
    }
}
