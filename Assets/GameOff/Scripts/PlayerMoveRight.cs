using UnityEngine;

namespace GameOff
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Animator), typeof(SpriteRenderer))]
    [AddComponentMenu("GameOff/Player Movement 2D")]
    public sealed class PlayerMoveRight : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float moveSpeed = 3f;
        [Tooltip("Disable keyboard input when controlling the character through SetMoveInput.")]
        [SerializeField] private bool readKeyboard = true;
        private static readonly int IsMoving = Animator.StringToHash("IsMoving");
        private static readonly int Facing = Animator.StringToHash("FacingLeft");
        private Rigidbody2D body;
        private Animator animator;
        private SpriteRenderer spriteRenderer;
        private Vector2 moveInput;
        private bool hasDirectionalClips;
        private bool stairTransitionLocked;
        private bool dialogueLocked;
        private bool timelineLocked;
        private bool journalLocked;
        private bool programmingLocked;
        private bool attackLocked;
        private bool projectionLocked;
        internal bool IsRecoveringFromRadiation { get; private set; }
        internal bool HasWorldInputLock => stairTransitionLocked || dialogueLocked || timelineLocked || journalLocked ||
            programmingLocked || IsRecoveringFromRadiation || Cutscenes.CutscenePlayer.IsPlaying;
        internal bool FacingLeft { get; private set; }
        private bool MovementLocked => HasWorldInputLock || attackLocked || projectionLocked;
        internal float BaseMoveSpeed => moveSpeed;
        internal Vector2 MoveInput => moveInput;
        private PlayerShiftState shift;
        internal bool HasWalkInput => isActiveAndEnabled && !MovementLocked && moveSpeed > 0f && moveInput.sqrMagnitude > 0f;

        internal void SetProjectionLocked(bool locked)
        {
            projectionLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        internal void SetRecoveryLocked(bool locked)
        {
            IsRecoveringFromRadiation = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        internal void SetAttackLocked(bool locked)
        {
            attackLocked = locked;
            if (body != null && locked) body.velocity = Vector2.zero;
            ApplyFacing();
            UpdateMovingAnimation();
        }

        public void SetDialogueLocked(bool locked)
        {
            dialogueLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        public void SetStairTransitionLocked(bool locked)
        {
            stairTransitionLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        internal void SetTimelineLocked(bool locked)
        {
            timelineLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        internal void SetJournalLocked(bool locked)
        {
            journalLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        internal void SetProgrammingLocked(bool locked)
        {
            programmingLocked = locked;
            if (locked && body != null) body.velocity = Vector2.zero;
            UpdateMovingAnimation();
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            shift = GetComponent<PlayerShiftState>();
            animator = GetComponent<Animator>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            FacingLeft = spriteRenderer.flipX;
            foreach (var parameter in animator.parameters)
                if (parameter.nameHash == Facing && parameter.type == AnimatorControllerParameterType.Bool)
                {
                    hasDirectionalClips = true;
                    break;
                }
            ApplyFacing();
        }

        private void Update()
        {
            if (readKeyboard)
            {
                bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
                bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
                bool up = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
                bool down = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
                SetMoveInput(new Vector2((right ? 1f : 0f) - (left ? 1f : 0f),
                    (up ? 1f : 0f) - (down ? 1f : 0f)));
            }
        }

        // Keep the original class and method so existing prefabs and callers stay valid.
        public void SetMoveRight(bool pressed)
        {
            SetHorizontalInput(pressed ? 1f : 0f);
        }

        public void SetMoveLeft(bool pressed)
        {
            SetHorizontalInput(pressed ? -1f : 0f);
        }

        public void SetMoveUp(bool pressed)
        {
            SetVerticalInput(pressed ? 1f : 0f);
        }

        public void SetMoveDown(bool pressed)
        {
            SetVerticalInput(pressed ? -1f : 0f);
        }

        // Existing one-axis callers retain their previous stop/replace semantics.
        public void SetHorizontalInput(float input)
        {
            SetMoveInput(new Vector2(input, 0f));
        }

        public void SetVerticalInput(float input)
        {
            SetMoveInput(new Vector2(0f, input));
        }

        // Combine held buttons/axes before calling this method for diagonal movement.
        public void SetMoveInput(Vector2 input)
        {
            moveInput = Vector2.ClampMagnitude(input, 1f);
            if (IsRecoveringFromRadiation) return;
            // Zero input preserves the last direction for the idle animation.
            // Up/down currently reuse the side-facing walk clip, preserving lateral facing.
            if (!attackLocked && !projectionLocked && moveInput.x != 0f && FacingLeft != (moveInput.x < 0f))
            {
                FacingLeft = moveInput.x < 0f;
                ApplyFacing();
            }
            UpdateMovingAnimation();
        }

        private void ApplyFacing()
        {
            if (hasDirectionalClips)
                animator.SetBool(Facing, FacingLeft);
            if (spriteRenderer != null)
                spriteRenderer.flipX = !hasDirectionalClips && !attackLocked && FacingLeft;
        }

        private void UpdateMovingAnimation()
        {
            if (animator != null && animator.isActiveAndEnabled)
                animator.SetBool(IsMoving, !MovementLocked && moveInput.sqrMagnitude > 0f && moveSpeed > 0f);
        }

        private void FixedUpdate()
        {
            body.velocity = MovementLocked ? Vector2.zero : moveInput * (moveSpeed * (shift != null ? shift.BodySpeedMultiplier : 1f));
        }

        private void OnDisable()
        {
            moveInput = Vector2.zero;
            if (body != null) body.velocity = Vector2.zero;
            if (animator != null) animator.SetBool(IsMoving, false);
        }
    }
}
