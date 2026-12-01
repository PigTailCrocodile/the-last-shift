using SHIFT.Interaction;
using System.Collections.Generic;
using GameOff.Maps;
using Shift.Investigation;
using TMPro;
using UnityEngine;

namespace SHIFT.Journal
{
    /// <summary>
    /// 玩家交互输入：集中监听 F 键，在半径内选择最近的可交互目标（笔记调查 / 机器人等），
    /// 显示该目标自己的提示并触发交互。笔记打开时不响应 F。
    /// 目标通过 IPlayerInteractable 统一接入，避免多个组件各自监听 F 造成双触发。
    /// </summary>
    public sealed class PlayerInvestigator2D : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private JournalService journalService;
        [SerializeField] private JournalUIController journalUI;
        [SerializeField] private TMP_Text promptText;

        [Tooltip("可选：实现 IInteractionBlocker 的组件；其 BlocksInteraction 为 true 时屏蔽 F 与目标选择。")]
        [SerializeField] private MonoBehaviour interactionBlocker;

        [Header("Detection")]
        [SerializeField, Min(0.1f)] private float interactRadius = 1.8f;
        [SerializeField] private LayerMask interactableLayerMask = ~0;
        [SerializeField] private KeyCode interactKey = KeyCode.F;

        [Header("Prompt")]
        [SerializeField] private bool showPrompt = true;

        private readonly Collider2D[] overlaps = new Collider2D[16];
        private readonly InvestigationContext context = new InvestigationContext();
        private readonly Dictionary<MonoBehaviour, string> approachIds = new Dictionary<MonoBehaviour, string>();
        private IPlayerInteractable currentTarget;
        private SpriteRenderer playerVisual;
        private GameOff.PlayerMoveRight movement;
        private GameOff.PlayerShiftState shift;

        public IPlayerInteractable CurrentTarget => currentTarget;
        internal bool BlocksGameplayInput =>
            GameOff.Menus.ShiftMenuRuntime.BlocksGameplay ||
            (journalUI != null && (journalUI.IsOpen || journalUI.IsReadingDialogue)) ||
            journalUI?.Chapter?.IsReturning == true ||
            TimelineCinematicReplay.IsPlaying || (shift != null && shift.IsProjected && shift.CurrentGear == GameOff.ShiftGear.R) ||
            (movement != null && movement.IsRecoveringFromRadiation) || IsBlocked();

        private void Awake()
        {
            playerVisual = GetComponent<SpriteRenderer>();
            movement = GetComponent<GameOff.PlayerMoveRight>();
            if (TryGetComponent(out shift) &&
                TryGetComponent<GameOff.PlayerCircularVision>(out var vision))
                gameObject.AddComponent<GearTwoFacilityHints>().Initialize(this, shift, vision, interactableLayerMask);
        }

        private void Update()
        {
            RefreshTarget();
            bool canInteract = showPrompt && currentTarget != null && !BlocksGameplayInput;
            if (promptText != null && promptText.gameObject.activeSelf != canInteract)
                promptText.gameObject.SetActive(canInteract);
            if (Input.GetKeyDown(interactKey)) TryInteract();
        }

        /// <summary>重新选择最近的可交互目标；笔记打开或被条件否决时不选择目标。</summary>
        public void RefreshTarget()
        {
            currentTarget = null;
            if (BlocksGameplayInput) return;

            Vector2 origin = shift != null ? shift.InteractionPosition : (Vector2)transform.position;
            int count = Physics2D.OverlapCircleNonAlloc(origin, interactRadius, overlaps, interactableLayerMask);
            float best = float.MaxValue;
            float nearestDistance = float.MaxValue;
            MonoBehaviour nearest = null;
            for (int i = 0; i < count; i++)
            {
                var behaviour = ResolveTarget(overlaps[i]);
                if (behaviour == null) continue;
                var candidate = (IPlayerInteractable)behaviour;
                float sqrDistance = ((Vector2)behaviour.transform.position - origin).sqrMagnitude;
                if (sqrDistance < nearestDistance)
                {
                    nearestDistance = sqrDistance;
                    nearest = behaviour;
                }
                context.player = gameObject;
                context.target = behaviour.gameObject;
                if (!candidate.CanInteract(context)) continue;
                if (sqrDistance >= best) continue;
                best = sqrDistance;
                currentTarget = candidate;
            }
            if (nearest != null) TryShowApproachStory(nearest);

            if (promptText != null && currentTarget != null)
            {
                string text = currentTarget.GetInteractPrompt();
                if (GameOff.ShiftLanguage.Original(promptText) != text) GameOff.ShiftLanguage.Set(promptText, text);
            }
        }

        internal static MonoBehaviour ResolveTarget(Collider2D collider)
        {
            if (collider == null || collider.TryGetComponent<P0RadiationSource>(out _)) return null;
            var candidate = collider.GetComponentInParent<IPlayerInteractable>() as MonoBehaviour;
            return candidate != null && candidate.isActiveAndEnabled ? candidate : null;
        }

        private void TryShowApproachStory(MonoBehaviour target)
        {
            if (journalService == null || journalUI == null) return;
            if (approachIds.TryGetValue(target, out string knownId) && journalService.HasApproachNote(knownId)) return;
            context.player = gameObject;
            context.target = target.gameObject;
            var story = target is IApproachStory narrator ? narrator.GetApproachStory(context) :
                new ApproachStory(target.name, "这里有一处可以调查的装置。");
            if (story == null) return;
            string id = "APPROACH/" + (string.IsNullOrEmpty(story.Id) ? ApproachStory.InstanceId(target) : story.Id);
            approachIds[target] = id;
            if (journalService.HasApproachNote(id)) return;

            var room = target.GetComponentInParent<MapLayoutRoot>();
            var note = new ApproachNote
            {
                id = id,
                chapter = story.Chapter ?? room?.layout?.roomId ?? "F06",
                title = story.Title,
                text = story.Text
            };
            if (journalUI.Chapter != null)
            {
                journalService.RecordApproach(note);
                journalUI.Chapter.ShowDiscovery(story.Text);
            }
            else journalUI.PlayApproachStory(new[] { story.Text }, playerVisual != null ? playerVisual.sprite : null,
                GetComponent<GameOff.PlayerMoveRight>(), () => journalService.RecordApproach(note));
        }

        /// <summary>开始当前目标的交互。在有对话界面时，继续对话后才执行设备操作。</summary>
        public bool TryInteract()
        {
            if (BlocksGameplayInput) return false;
            var target = currentTarget;
            if (target is not MonoBehaviour behaviour || !behaviour) return false;
            var interaction = new InvestigationContext
            {
                player = gameObject,
                target = behaviour.gameObject,
                shiftId = context.shiftId,
                targetStateId = context.targetStateId
            };
            if (journalUI != null) return journalUI.PresentInteraction(target, interaction);
            if (!target.CanInteract(interaction)) return false;
            target.Interact(interaction);
            GameOff.ExplorationAudio.Play(GameOff.ExplorationSound.Mechanical);
            GetComponent<GearTwoFacilityHints>()?.RecordInteraction(behaviour);
            return true;
        }

        private bool IsBlocked()
        {
            if (Shift.F06.ScratchWorkbench.AnyOpen) return true;
            if (interactionBlocker == null) return false;
            var blocker = interactionBlocker as IInteractionBlocker;
            return blocker != null && blocker.BlocksInteraction;
        }
    }
}
