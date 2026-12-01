using System;
using System.Collections.Generic;
using GameOff.Maps;
using SHIFT.Journal;
using Shift.F06;
using Shift.Investigation;
using UnityEngine;

namespace GameOff
{
    [Serializable]
    internal sealed class PerceptionBalance
    {
        [Serializable] internal sealed class Gear
        {
            public float bodySpeedMultiplier, spiritSpeedMultiplier, extraRadiationPerSecond;
        }
        [Serializable] internal sealed class Recall { public float recallSpeedWorldUnitsPerSecond; }
        [Serializable] internal sealed class View { public float blendSeconds; }
        [Serializable] internal sealed class Radiation { public float warning, critical; }

        public Gear gear1 = new() { bodySpeedMultiplier = 1.15f, extraRadiationPerSecond = .4f };
        public Gear gear2 = new() { bodySpeedMultiplier = 1f, extraRadiationPerSecond = 1f };
        public Gear gear3 = new() { spiritSpeedMultiplier = 2.1f, extraRadiationPerSecond = 2.4f };
        public Recall reverseR = new() { recallSpeedWorldUnitsPerSecond = 14f };
        public View camera = new() { blendSeconds = .2f };
        public Radiation radiation = new() { warning = 60, critical = 85 };

        internal static PerceptionBalance Load()
        {
            var resource = Resources.Load<TextAsset>("ThirdGear/perception_gear_balance");
            return resource != null ? JsonUtility.FromJson<PerceptionBalance>(resource.text) : new PerceptionBalance();
        }
    }

    [DisallowMultipleComponent]
    internal sealed class ThirdGearProjection : MonoBehaviour
    {
        private const string PrefabPath = "ThirdGear/SpiritRoot";
        private static readonly int RecallState = Animator.StringToHash("Base Layer.Recall");
        private const float RecallPoseSeconds = .75f;
        private const float Skin = .018f;
        private readonly List<RaycastHit2D> hits = new(20);
        private readonly HashSet<string> notices = new();
        private readonly Queue<string> pendingNotices = new();
        private PlayerShiftState shift;
        private PlayerMoveRight movement;
        private PerceptionBalance balance;
        private Rigidbody2D body, spirit;
        private BoxCollider2D footprint;
        private SpriteRenderer visual, bodyVisual;
        private Animator animator;
        private PlayerCameraFollow cameraFollow;
        private PlayerCircularVision vision;
        private JournalUIController journal;
        private GameObject prefab, spiritRoot;
        private ContactFilter2D solidFilter;
        private RigidbodyConstraints2D originalConstraints;
        private Vector2 anchor;
        private bool recalling, recallPose;
        private float recallElapsed, nextNotice;

        internal bool IsProjected => spiritRoot != null && spiritRoot.activeSelf;
        internal Vector2 Position => spirit.position;
        internal bool FieldInterfaceOpen => (journal != null && (journal.IsOpen || journal.IsReadingDialogue)) ||
            ScratchWorkbench.AnyOpen || TimelineCinematicReplay.IsPlaying;
        internal bool FieldBlocked => movement == null || !movement.isActiveAndEnabled ||
            movement.HasWorldInputLock || FieldInterfaceOpen;
        internal bool CanEnter => isActiveAndEnabled && body != null && footprint != null && !FieldBlocked && prefab != null;

        internal void Initialize(PlayerShiftState state, PlayerMoveRight player, PerceptionBalance settings)
        {
            shift = state;
            movement = player;
            balance = settings;
            body = GetComponent<Rigidbody2D>();
            footprint = GetComponent<BoxCollider2D>();
            bodyVisual = GetComponent<SpriteRenderer>();
            vision = GetComponent<PlayerCircularVision>();
            journal = FindObjectOfType<JournalUIController>();
            prefab = Resources.Load<GameObject>(PrefabPath);
            solidFilter = new ContactFilter2D { useTriggers = false };
            solidFilter.SetLayerMask(Physics2D.GetLayerCollisionMask(gameObject.layer));
        }

        internal void ApplyGear(ShiftGear gear)
        {
            switch (gear)
            {
                case ShiftGear.Three:
                    if (CanEnter) BeginProjection();
                    break;
                case ShiftGear.R when IsProjected:
                    recalling = true;
                    break;
                default:
                    if (IsProjected) RestoreBody(0f);
                    if (gear == ShiftGear.One) Notify("one", "一档已启用。移动略微加快，辐射开始积累。");
                    if (gear == ShiftGear.Two) Notify("two", "二档已启用。感知增强，辐射积累加快。");
                    break;
            }
        }

        private void BeginProjection()
        {
            spiritRoot = Instantiate(prefab, transform.position, Quaternion.identity);
            spiritRoot.name = "ThirdGearSpirit";
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(spiritRoot, gameObject.scene);
            spiritRoot.transform.localScale = transform.lossyScale;
            spirit = spiritRoot.GetComponent<Rigidbody2D>();
            visual = spiritRoot.GetComponent<SpriteRenderer>();
            animator = spiritRoot.GetComponent<Animator>();
            visual.flipX = movement.FacingLeft;
            visual.sortingLayerID = bodyVisual.sortingLayerID;
            visual.sortingOrder = GroundOcclusion.DepthOrder(body.position.y) + 1;
            anchor = body.position;
            originalConstraints = body.constraints;
            GetComponent<PlayerGearOneAttack>()?.FinishAttack();
            movement.SetProjectionLocked(true);
            body.constraints |= RigidbodyConstraints2D.FreezePosition;
            cameraFollow = Camera.main != null ? Camera.main.GetComponent<PlayerCameraFollow>() : null;
            cameraFollow?.SetProjectionTarget(visual, balance.camera.blendSeconds);
            if (vision != null) vision.ProjectionFocus = spiritRoot.transform;
            Notify("three", "感知已离体。肉身留在原处，按 R 回收感知。");
        }

        private void Update()
        {
            if (IsProjected && (!movement.isActiveAndEnabled || movement.IsRecoveringFromRadiation ||
                (journal != null && journal.Timeline != null) || TimelineCinematicReplay.IsPlaying ||
                (Time.timeScale <= 0f && !Menus.ShiftMenuRuntime.BlocksGameplay) ||
                (body.position - anchor).sqrMagnitude > .01f))
                ForceReturn();

            if (pendingNotices.Count == 0 || Time.unscaledTime < nextNotice ||
                journal == null || journal.Chapter == null || FieldBlocked) return;
            journal.Chapter.ShowDiscovery(pendingNotices.Dequeue());
            nextNotice = Time.unscaledTime + 2.5f;
        }

        private void FixedUpdate()
        {
            if (!IsProjected || FieldBlocked) return;
            if (recalling)
            {
                RecallStep(Time.fixedDeltaTime);
                return;
            }
            Vector2 direction = movement.MoveInput;
            if (direction.sqrMagnitude <= 0f) return;
            if (Mathf.Abs(direction.x) > .01f) visual.flipX = direction.x < 0f;
            Vector2 current = spirit.position;
            float length = direction.magnitude * movement.BaseMoveSpeed * balance.gear3.spiritSpeedMultiplier * Time.fixedDeltaTime;
            if (length <= .0001f) return;
            direction.Normalize();
            float distance = Sweep(current, direction, length);
            if (distance <= .0001f) return;
            Vector2 destination = current + direction * distance;
            spirit.MovePosition(destination);
            visual.sortingOrder = GroundOcclusion.DepthOrder(destination.y) + 1;
            Notify("moving", "感知可以快速探索，但辐射积累正在加快。");
        }

        private float Sweep(Vector2 origin, Vector2 direction, float length)
        {
            var bounds = footprint.bounds;
            Vector2 offset = (Vector2)bounds.center - body.position;
            Vector2 size = (Vector2)bounds.size - Vector2.one * Skin;
            Physics2D.BoxCast(origin + offset, size, 0f, direction, solidFilter, hits, length + Skin);
            float distance = length;
            foreach (var hit in hits)
                if (hit.collider.attachedRigidbody != body && hit.distance < distance + Skin)
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - Skin));
            return distance;
        }

        private void RecallStep(float deltaTime)
        {
            Vector2 current = spirit.position;
            float speed = balance.reverseR.recallSpeedWorldUnitsPerSecond;
            if (!recallPose && Vector2.Distance(current, anchor) <= speed * RecallPoseSeconds)
            {
                recallPose = true;
                animator.Play(RecallState, 0, 0f);
            }
            if (recallPose) recallElapsed += deltaTime;
            Vector2 destination = Vector2.MoveTowards(current, anchor, speed * deltaTime);
            if (Mathf.Abs(destination.x - current.x) > .001f) visual.flipX = destination.x < current.x;
            spirit.MovePosition(destination);
            visual.sortingOrder = GroundOcclusion.DepthOrder(destination.y) + 1;
            if (current != anchor || recallElapsed < RecallPoseSeconds) return;
            RestoreBody(balance.camera.blendSeconds);
            shift.FinishProjection();
            Notify("returned", "感知回收完成。肉身控制恢复。");
        }

        internal void OnRadiationChanged(float previous, float current)
        {
            if (previous < balance.radiation.warning && current >= balance.radiation.warning)
                Notify("warning", "辐射警告：使用能力会继续积累辐射。");
            if (previous < balance.radiation.critical && current >= balance.radiation.critical)
                Notify("critical", "辐射危险：请尽快回收感知或退出当前挡位。");
            if (current >= PlayerShiftState.MaximumRadiation && IsProjected) ForceReturn();
        }

        internal void ShowReturnRequired() => Notify("need-r", "请先按 R 回收感知。");

        private void ForceReturn()
        {
            RestoreBody(0f);
            shift.FinishProjection();
            Notify("interrupted", "感知连接中断，已回收至肉身。");
        }

        private void RestoreBody(float blendSeconds)
        {
            if (vision != null) vision.ProjectionFocus = null;
            cameraFollow?.SetProjectionTarget(null, blendSeconds);
            body.constraints = originalConstraints;
            body.velocity = Vector2.zero;
            movement.SetProjectionLocked(false);
            spiritRoot.SetActive(false);
            Destroy(spiritRoot);
            spiritRoot = null;
            recalling = recallPose = false;
            recallElapsed = 0f;
        }

        private void Notify(string key, string text)
        {
            if (notices.Add(key)) pendingNotices.Enqueue(text);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && IsProjected) ForceReturn();
        }

        private void OnDisable()
        {
            if (IsProjected) ForceReturn();
        }
    }
}
