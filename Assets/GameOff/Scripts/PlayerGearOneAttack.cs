using SHIFT.Journal;
using UnityEngine;

namespace GameOff
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMoveRight), typeof(Animator), typeof(BoxCollider2D))]
    public sealed class PlayerGearOneAttack : MonoBehaviour
    {
        private static readonly int LeftPunch = Animator.StringToHash("Base Layer.PunchLeft");
        private static readonly int RightPunch = Animator.StringToHash("Base Layer.PunchRight");
        private static readonly int IdleRight = Animator.StringToHash("Base Layer.IdleRight");
        private static readonly int IdleLeft = Animator.StringToHash("Base Layer.IdleLeft");

        [SerializeField] private KeyCode attackKey = KeyCode.X;
        [SerializeField, Min(0.05f)] private float reachFromBody = 0.65f;
        [SerializeField, Min(0.05f)] private float strikeHeight = 0.50f;
        [SerializeField] private LayerMask solidLayers = ~0;

        private readonly RaycastHit2D[] hits = new RaycastHit2D[24];
        private Animator animator;
        private BoxCollider2D footprint;
        private PlayerMoveRight movement;
        private PlayerShiftState shift;
        private PlayerInvestigator2D investigator;
        private int attackState;
        private float attackStartedAt;
        private Vector2 strikeDirection;
        private bool impactPending;

        public bool IsAttacking => attackState != 0;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            footprint = GetComponent<BoxCollider2D>();
            movement = GetComponent<PlayerMoveRight>();
            shift = GetComponent<PlayerShiftState>();
            investigator = GetComponent<PlayerInvestigator2D>();
        }

        private void Update()
        {
            if (IsAttacking)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (!CanAttackNow() || Time.time - attackStartedAt > 0.65f ||
                    (state.fullPathHash == attackState && state.normalizedTime >= 1f))
                    FinishAttack();
                return;
            }

            if (Input.GetKeyDown(attackKey)) TryAttack();
        }

        public bool TryAttack()
        {
            if (!isActiveAndEnabled || IsAttacking || !CanAttackNow() || !animator.isActiveAndEnabled) return false;
            int state = movement.FacingLeft ? LeftPunch : RightPunch;
            if (!animator.HasState(0, state)) return false;

            strikeDirection = movement.FacingLeft ? Vector2.left : Vector2.right;
            attackState = state;
            attackStartedAt = Time.time;
            impactPending = true;
            movement.SetAttackLocked(true);
            animator.Play(state, 0, 0f);
            ExplorationAudio.Play(ExplorationSound.Punch);
            return true;
        }

        // Animation event on frame 4 of each imported six-frame punch.
        public void OnPunchImpact()
        {
            if (!impactPending || !IsAttacking) return;
            impactPending = false;
            if (!CanAttackNow()) return;

            var bodyBounds = footprint.bounds;
            const float probeWidth = 0.10f;
            Vector2 start = (Vector2)bodyBounds.center +
                strikeDirection * Mathf.Max(0, bodyBounds.extents.x - probeWidth * 0.5f);
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(solidLayers);
            int count = Physics2D.BoxCast(start, new Vector2(probeWidth, strikeHeight), 0f,
                strikeDirection, filter, hits, reachFromBody);

            Collider2D nearest = null;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance >= distance) continue;
                nearest = hit.collider;
                distance = hit.distance;
            }

            if (nearest != null && nearest.TryGetComponent<BreakableObstacle2D>(out var obstacle))
                obstacle.TakePunch(strikeDirection);
        }

        private bool CanAttackNow() => shift != null && shift.CurrentGear == ShiftGear.One &&
            !shift.IsRadiationFull && !movement.HasWorldInputLock &&
            (investigator == null || !investigator.BlocksGameplayInput);

        internal void FinishAttack()
        {
            if (!IsAttacking) return;
            attackState = 0;
            impactPending = false;
            if (animator.isActiveAndEnabled)
            {
                int idle = movement.FacingLeft && animator.HasState(0, IdleLeft) ? IdleLeft : IdleRight;
                if (animator.HasState(0, idle)) animator.Play(idle, 0, 0f);
            }
            movement.SetAttackLocked(false);
        }

        private void OnDisable() => FinishAttack();
    }
}
