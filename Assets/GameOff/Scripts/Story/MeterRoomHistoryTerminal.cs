using System;
using System.Collections.Generic;
using GameOff;
using SHIFT.Interaction;
using SHIFT.Journal;
using UnityEngine;

namespace Shift.Investigation
{
    public enum MeterHistoryChannel { Water, Electric }

    public interface IMeterRoomHistorySource
    {
        IReadOnlyList<string> ReadHistory(MeterHistoryChannel channel);
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class MeterRoomHistoryTerminal : MonoBehaviour, IPlayerInteractable, IApproachStory,
        IInteractionNarration, IInteractionHintAvailability
    {
        [SerializeField] private MeterHistoryChannel channel;
        [Tooltip("Optional component implementing IMeterRoomHistorySource.")]
        [SerializeField] private MonoBehaviour historySourceComponent;
        [SerializeField] private JournalSampleMeter stationInvestigation;

        private IMeterRoomHistorySource historySource;
        private IMeterRoomHistorySource HistorySource => historySource ?? historySourceComponent as IMeterRoomHistorySource;
        private BoxCollider2D interactionZone;

        public MeterHistoryChannel Channel => channel;
        private string DisplayName => channel == MeterHistoryChannel.Water ? "主水表历史终端" : "主电表历史终端";

        public void Configure(MeterHistoryChannel meterChannel) => channel = meterChannel;
        public void BindStationInvestigation(JournalSampleMeter investigation) => stationInvestigation = investigation;
        public void BindHistorySource(IMeterRoomHistorySource source) => historySource = source;
        public string GetInteractPrompt() => "F 查询 " + DisplayName;

        public bool CanShowInteractionHint
        {
            get
            {
                if (!isActiveAndEnabled) return false;
                if (interactionZone == null) interactionZone = GetComponent<BoxCollider2D>();
                return interactionZone != null && interactionZone.enabled && interactionZone.isTrigger;
            }
        }

        public bool CanInteract(InvestigationContext context) => CanShowInteractionHint && context?.player != null &&
            interactionZone.OverlapPoint(context.ActorPosition);

        public ApproachStory GetApproachStory(InvestigationContext context)
        {
            if (!CanInteract(context)) return null;
            if (stationInvestigation != null) return stationInvestigation.GetApproachStory(context);
            string id = channel == MeterHistoryChannel.Water ? "METER_ROOM_WATER" : "METER_ROOM_ELECTRIC";
            return new ApproachStory(DisplayName, "这台仪表带着一块历史数据查询屏。", "MeterRoom", id);
        }

        public void Interact(InvestigationContext context)
        {
            if (!CanInteract(context)) return;
            var journal = FindObjectOfType<JournalUIController>();
            if (journal == null) return;

            var source = HistorySource;
            if (source == null && stationInvestigation != null)
            {
                stationInvestigation.Interact(context);
                return;
            }
            var lines = source?.ReadHistory(channel);
            if (lines == null || lines.Count == 0)
                lines = new[] { "暂无可读取的历史记录。" };

            var speakers = new string[lines.Count];
            for (int i = 0; i < speakers.Length; i++) speakers[i] = DisplayName;
            journal.PlayChapterSpeech(lines, speakers, null, context.player.GetComponent<PlayerMoveRight>(), null, null);
        }

        public IReadOnlyList<string> GetInteractionLines(InvestigationContext context) =>
            HistorySource == null && stationInvestigation != null
                ? stationInvestigation.GetInteractionLines(context)
                : Array.Empty<string>();
    }
}
